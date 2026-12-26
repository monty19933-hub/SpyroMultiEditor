using System.Buffers.Binary;
using System.Text;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Spyro2;

/// <summary>Checks that need no disc: names, songs and skies on synthetic executables and level entries laid out as
/// the release's, and the edits (file, rules, refusals).</summary>
internal static class LookFree
{
    private static int _checks;
    private static void Check(bool ok, string what)
    {
        _checks++;
        if (!ok) throw new InvalidOperationException("check failed: " + what);
    }

    private static string Refusal(Action action)
    {
        try { action(); }
        catch (InvalidDataException e) { return e.Message; }
        return "";
    }

    public static int Run()
    {
        try
        {
            Names();
            Music();
            SongsFromSpyro1();
            Skies();
            DoorwaySkyCases.Free(Check, SyntheticSky, (sky, table) => SyntheticEntry(sky, doorways: table));
            Edits();
            Colours();
            Console.WriteLine($"SPYRO2_LOOK_FREE_OK checks={_checks}");
            return 0;
        }
        catch (Exception e)
        {
            Console.WriteLine("FAILED: " + e.Message);
            return 1;
        }
    }

    /// <summary>Where the release keeps each name (the table's 29 pointers).</summary>
    private static readonly uint[] ReleaseNameAddresses =
    [
        0x800106E0, 0x80066EA0, 0x800106D0, 0x800106C4, 0x800106B8, 0x800106A8, 0x8001069C, 0x8001068C, 0x8001067C, 0x8001066C,
        0x8001065C, 0x8001064C, 0x8001063C, 0x80066E98, 0x8001062C, 0x80066E90, 0x80010620, 0x80010614, 0x80010604, 0x800105F4,
        0x800105E4, 0x800105D4, 0x800105C4, 0x800105B4, 0x800105A4, 0x80010594, 0x80010588, 0x80010578, 0x80010568,
    ];

    /// <summary>An executable-sized buffer with the release's name table, names, song table, level songs and SPEECH.STR
    /// sector at their places; other bytes are a pattern, so any stray write shows.</summary>
    internal static byte[] SyntheticExecutable()
    {
        byte[] exe = new byte[358400];
        for (int i = 0; i < exe.Length; i++) exe[i] = (byte)(0x40 + i % 31);
        foreach (var (address, bytes) in Spyro2Names.Pools) Array.Clear(exe, Spyro2Names.Offset(address), bytes);
        for (int i = 0; i < Spyro2Levels.Count; i++)
        {
            Encoding.ASCII.GetBytes(Spyro2Levels.All[i].Name).CopyTo(exe, Spyro2Names.Offset(ReleaseNameAddresses[i]));
            BinaryPrimitives.WriteUInt32LittleEndian(exe.AsSpan(Spyro2Levels.NameTableOffset + 4 * i), ReleaseNameAddresses[i]);
        }
        for (int n = 0; n < Spyro2Music.Songs; n++)
        {
            int at = Spyro2Names.Offset(Spyro2Music.SongTableAddress) + 8 * n;
            var (start, sectors, channel) = SongEntry(n);
            BinaryPrimitives.WriteInt32LittleEndian(exe.AsSpan(at), start);
            BinaryPrimitives.WriteUInt16LittleEndian(exe.AsSpan(at + 4), (ushort)sectors);
            BinaryPrimitives.WriteUInt16LittleEndian(exe.AsSpan(at + 6), (ushort)channel);
        }
        for (int i = 0; i < Spyro2Levels.Count; i++) exe[Spyro2Names.Offset(Spyro2Music.LevelSongsAddress) + i] = (byte)Spyro2Music.ReleaseLevelSongs[i];
        BinaryPrimitives.WriteInt32LittleEndian(exe.AsSpan(Spyro2Names.Offset(Spyro2Music.SpeechSectorAddress)), Spyro2Music.SpeechLba);
        return exe;
    }

    private static (int, int, int) SongEntry(int n) { var s = Spyro2Music.All[n]; return (s.StartSector, s.Sectors, s.Channel); }

    private static void Names()
    {
        byte[] exe = SyntheticExecutable();
        Check(Spyro2Names.Read(exe).SequenceEqual(Spyro2Levels.All.Select(l => l.Name)), "names: the synthetic table reads as the release's");
        Check(Spyro2Levels.All.Sum(l => l.Name.Length + 1) <= Spyro2Names.PoolBytes && Spyro2Names.PoolBytes == 416, "names: the release's fit the 416-byte pools");
        Check(Spyro2Names.Width("Canyon Speedway") == 151 && Spyro2Names.MaxWidth == 151 && Spyro2Names.Width("Glimmer") == 69, "names: widths in the game's font");
        Check(Spyro2Levels.All.All(l => Spyro2Names.Problem(l.Name) is null), "names: every release name is allowed");
        Check(Spyro2Names.Problem("Shimmer Hollow") is null && Spyro2Names.Problem("Up/Down: 9?") is null && Spyro2Names.Problem("Spyro's 100%!") is null, "names: letters, digits, spaces and punctuation the font has");
        Check(Spyro2Names.Problem("")!.Contains("needs a name", StringComparison.Ordinal) && Spyro2Names.Problem("   ")!.Contains("needs a name", StringComparison.Ordinal), "names: an empty name is refused");
        Check(Spyro2Names.Problem(" Glimmer")!.Contains("start or end with a space", StringComparison.Ordinal), "names: a leading space is refused");
        Check(Spyro2Names.Problem("Big  Rock")!.Contains("two spaces", StringComparison.Ordinal), "names: two spaces in a row are refused");
        Check(Spyro2Names.Problem("Rock & Roll")!.Contains("no '&'", StringComparison.Ordinal) && Spyro2Names.Problem("Café")!.Contains("'é'", StringComparison.Ordinal) && Spyro2Names.Problem("A@B") is not null && Spyro2Names.Problem("<Cave>") is not null, "names: characters the font lacks (or button pictures) are refused");
        Check(Spyro2Names.Problem("WWWWWWWWWWWW")!.Contains("too wide", StringComparison.Ordinal) && Spyro2Names.Problem("Canyon Speedway!") is not null && Spyro2Names.Problem("Canyon Speedwa") is null, "names: wider than Canyon Speedway is refused");
        Check(ReferenceEquals(Spyro2Names.Write(exe, new string?[29]), exe), "names: nothing to change leaves the executable as it is");

        string?[] wanted = new string?[29];
        wanted[1] = "Shimmer Hollow"; wanted[28] = "Ripto's Finale";
        byte[] written = Spyro2Names.Write(exe, wanted);
        var read = Spyro2Names.Read(written);
        Check(read[1] == "Shimmer Hollow" && read[28] == "Ripto's Finale" && read.Where((_, i) => i is not 1 and not 28).SequenceEqual(Spyro2Levels.All.Where(l => l.Index is not 1 and not 28).Select(l => l.Name)), "names: two renamed, the rest kept");
        var pointers = Enumerable.Range(0, 29).Select(i => BinaryPrimitives.ReadUInt32LittleEndian(written.AsSpan(Spyro2Levels.NameTableOffset + 4 * i))).ToList();
        Check(pointers.All(p => Spyro2Names.Pools.Any(pool => p >= pool.Address && p + Encoding.ASCII.GetByteCount(read[pointers.IndexOf(p)]) < pool.Address + pool.Bytes)), "names: every name lies inside a pool");
        Check(pointers.Distinct().Count() == 29, "names: one string each");
        int tableAt = Spyro2Levels.NameTableOffset;
        bool outside = Enumerable.Range(0, exe.Length).Any(i => exe[i] != written[i] && !(i >= tableAt && i < tableAt + 4 * 29) && !Spyro2Names.Pools.Any(p => i >= Spyro2Names.Offset(p.Address) && i < Spyro2Names.Offset(p.Address) + p.Bytes));
        Check(!outside, "names: nothing outside the table and the pools changes");
        Check(BinaryPrimitives.ReadUInt32LittleEndian(written.AsSpan(tableAt + 4 * 29)) == BinaryPrimitives.ReadUInt32LittleEndian(exe.AsSpan(tableAt + 4 * 29)), "names: the table's three spare entries are kept");
        Check(Spyro2Names.Read(Spyro2Names.Write(written, [.. Spyro2Levels.All.Select(l => (string?)l.Name)])).SequenceEqual(Spyro2Levels.All.Select(l => l.Name)), "names: writing the release names back restores them");

        var tooLong = Enumerable.Repeat<string?>("iiiiiiiiiiiiiiiiiiiiiiiii", 29).ToArray();
        Check(Spyro2Names.Problem(tooLong[0]) is null && Refusal(() => Spyro2Names.Write(exe, tooLong)).Contains("too long all together", StringComparison.Ordinal), "names: 29 long names that each fit are refused all together");
        string?[] bad = new string?[29]; bad[3] = "Rock & Roll";
        Check(Refusal(() => Spyro2Names.Write(exe, bad)).StartsWith("Colossus: Spyro 2's font has no '&'", StringComparison.Ordinal), "names: the writer refuses a name the rules refuse, naming the level");
        RandomLevelNames(exe);
    }

    /// <summary>A random level is called in the game what the editor calls it, while the game's list of names has room.</summary>
    private static void RandomLevelNames(byte[] exe)
    {
        Check(GeneratedNames.Of("a random level (SOGGY FEN, seed 24898839)") == "Soggy Fen" && GeneratedNames.Of("a random level (OLD KING'S-ROW, seed -5)") == "Old King's-Row"
            && GeneratedNames.Of("Stone Hill") == null && GeneratedNames.Of("a blank ground") == null && GeneratedNames.Of(null) == null, "names: a random level's own name read from its ground");
        var edits = new Spyro2Edits();
        void Made(int level, string name) => edits.For(Spyro2Levels.All[level]).NewGround = new Spyro2NewGround { Name = $"a random level ({name}, seed 5)", Sectors = [1], Collision = [1] };
        Made(1, "SOGGY FEN"); Made(3, "RUSTY HARBOR");
        edits.For(Spyro2Levels.All[4]).NewGround = new Spyro2NewGround { Name = "Stone Hill", Sectors = [1], Collision = [1] };
        var names = Spyro2Names.Read(Spyro2Names.Write(exe, [.. Spyro2LookEditing.GameNames(edits)]));
        Check(names[1] == "Soggy Fen" && names[3] == "Rusty Harbor" && names[4] == "Hurricos" && names[2] == "Idol Springs", "names: random levels are called by their own names in the game, the others as before");
        Check(Spyro2LookEditing.NameOf(edits, Spyro2Levels.All[1]) == "Glimmer" && Spyro2LookEditing.GameNameOf(edits, Spyro2Levels.All[1]) == "Soggy Fen", "names: the place keeps its name in the editor");
        Spyro2LookEditing.SetName(edits, Spyro2Levels.All[3], "Colossus");
        Spyro2LookEditing.SetName(edits, Spyro2Levels.All[1], "My Swamp");
        names = Spyro2LookEditing.GameNames(edits);
        Check(names[1] == "My Swamp" && names[3] == "Colossus", "names: a name the user chose, the game's own included, comes first");
        // More long names than the list holds: the first ones, and the rest keep theirs; two alike never.
        foreach (var l in Spyro2Levels.All) Made(l.Index, l.Index % 2 == 0 ? "SHADOWY THICKET" : $"SHADOWY COURT {(char)('A' + l.Index)}");
        names = Spyro2Names.Read(Spyro2Names.Write(exe, [.. Spyro2LookEditing.GameNames(edits)]));
        int renamed = names.Where((n, i) => n != Spyro2Levels.All[i].Name).Count();
        Check(renamed is > 3 and < 29 && names.Distinct().Count() == 29 && Spyro2Names.HasRoom(names), $"names: what does not fit keeps the game's name ({renamed} renamed)");
    }

    private static void Music()
    {
        byte[] exe = SyntheticExecutable();
        var (songs, levelSongs) = Spyro2Music.Read(exe);
        Check(songs.Count == 38 && levelSongs.SequenceEqual(Spyro2Music.ReleaseLevelSongs), "music: 38 songs, the release's level songs");
        Check(songs[1].Name == "Glimmer" && songs[2].Name == "Idol Springs and Fracture Hills" && songs[17].Name.Contains("not played", StringComparison.Ordinal) && songs[25].Name.StartsWith("Magma Cone (its second", StringComparison.Ordinal), "music: songs named by the levels that play them");
        Check(songs[20].StartSector == 37353 && songs[20].Channel == 3 && Math.Abs(songs[20].Seconds - 225.6) < 0.1, "music: Zephyr's song: sector, channel, length");
        Check(songs.All(s => s.Channel is >= 0 and <= 8) && songs.Sum(s => s.Levels.Count) == 29, "music: channels 0-8, every level has a song");
        Check(ReferenceEquals(Spyro2Music.Write(exe, new int?[29]), exe), "music: no change leaves the executable as it is");
        int?[] wanted = new int?[29]; wanted[1] = 20; wanted[3] = 17;
        byte[] written = Spyro2Music.Write(exe, wanted);
        var after = Spyro2Music.LevelSongs(written);
        Check(after[1] == 20 && after[3] == 17 && after.Where((_, i) => i is not 1 and not 3).SequenceEqual(Spyro2Music.ReleaseLevelSongs.Where((_, i) => i is not 1 and not 3)), "music: Glimmer plays Zephyr's song, Colossus the unused one, the rest keep theirs");
        int at = Spyro2Names.Offset(Spyro2Music.LevelSongsAddress);
        Check(Enumerable.Range(0, exe.Length).Where(i => exe[i] != written[i]).SequenceEqual([at + 1, at + 3]), "music: only the two song bytes change");
        Check(Spyro2Music.Problem(38)!.Contains("no song 38", StringComparison.Ordinal) && Spyro2Music.Problem(-1) is not null && Spyro2Music.Problem(37) is null, "music: songs 0-37 only");
        byte[] moved = (byte[])exe.Clone(); moved[Spyro2Names.Offset(Spyro2Music.SongTableAddress) + 8 * 5] ^= 1;
        Check(Refusal(() => Spyro2Music.Read(moved)).Contains("song table differs", StringComparison.Ordinal), "music: a song table not the release's is refused");
    }

    /// <summary>Spyro the Dragon's songs in Spyro 2: the edit, its song place in the table, the stretch after the image's
    /// end it is copied to (interleave position, channel, loop length), and the refusals.</summary>
    private static void SongsFromSpyro1()
    {
        var all = Spyro2Levels.All;
        Spyro2Level Lv(string name) => all.Single(l => l.Name == name);
        var edits = new Spyro2Edits();
        Check(Spyro2SongsFromSpyro1.Plan(edits) == (null, null), "Spyro 1 songs: none chosen, nothing planned");
        Spyro2LookEditing.SetSpyro1Song(edits, Lv("Glimmer"), 2);
        Spyro2LookEditing.SetSpyro1Song(edits, Lv("Summer Forest"), 2);
        Spyro2LookEditing.SetSpyro1Song(edits, Lv("Crush's Dungeon"), 9);
        Check(Spyro2LookEditing.Spyro1SongOf(edits, Lv("Glimmer")) == 2 && Spyro2Look.Of(edits, Lv("Glimmer")) is { Spyro1Song: 2, SongChanged: true } &&
            edits.Find(Lv("Glimmer").Index)!.Look!.Song == null, "Spyro 1 songs: Glimmer plays Stone Hill's (track 2)");
        var (plan, problem) = Spyro2SongsFromSpyro1.Plan(edits);
        Check(problem == null && plan != null && plan.RegionLba == Spyro2SongsFromSpyro1.ReleaseImageSectors && plan.Songs.Count == 2, "Spyro 1 songs: two songs (one shared by two levels) after the image's end");
        var stone = plan!.Songs.Single(s => s.Track == 2); var beast = plan.Songs.Single(s => s.Track == 9);
        // Song places: 17 never played; Glimmer's 1 is the title's (kept); Summer Forest's 0 and Crush's own free once theirs change.
        int crush = Spyro2Music.ReleaseLevelSongs[Lv("Crush's Dungeon").Index];
        Check(new[] { stone.Entry, beast.Entry }.Order().SequenceEqual(new[] { 0, crush, 17 }.Order().Take(2)) && stone.Levels.Order().SequenceEqual([Lv("Summer Forest").Index, Lv("Glimmer").Index]),
            $"Spyro 1 songs: they play from free song places (entries {stone.Entry} and {beast.Entry}), never the title's");
        Check(stone.Sectors == Spyro1Music.Sectors(2) && beast.Sectors == Spyro1Music.Sectors(9) && stone.Position != beast.Position && stone.Channel != beast.Channel &&
            beast.Lba == plan.RegionLba + beast.Position && stone.Lba == plan.RegionLba + stone.Position && plan.RegionSectors == 8 * Math.Max(stone.Sectors, beast.Sectors) + Spyro2SongsFromSpyro1.TailSectors,
            "Spyro 1 songs: each on its own interleave position and channel, the stretch as long as the longest");
        Check(stone.StartSector == stone.Lba - 90000 && stone.TableSectors == 8 * stone.Sectors + 12, "Spyro 1 songs: the table's start from SPEECH.STR and a length that loops right after the song");
        byte[] exe = SyntheticExecutable();
        byte[] written = Spyro2LookWriter.Executable(exe, edits);
        int table = Spyro2Names.Offset(Spyro2Music.SongTableAddress), level = Spyro2Names.Offset(Spyro2Music.LevelSongsAddress);
        Check(BinaryPrimitives.ReadInt32LittleEndian(written.AsSpan(table + 8 * stone.Entry)) == stone.StartSector && BinaryPrimitives.ReadUInt16LittleEndian(written.AsSpan(table + 8 * stone.Entry + 4)) == stone.TableSectors &&
            BinaryPrimitives.ReadUInt16LittleEndian(written.AsSpan(table + 8 * stone.Entry + 6)) == stone.Channel && written[level + Lv("Glimmer").Index] == stone.Entry &&
            written[level + Lv("Summer Forest").Index] == stone.Entry && written[level + Lv("Crush's Dungeon").Index] == beast.Entry, "Spyro 1 songs: the executable's song table and level bytes");
        Check(Enumerable.Range(0, exe.Length).Where(i => exe[i] != written[i]).All(i => i >= table && i < table + 8 * 38 || i >= level && i < level + 29), "Spyro 1 songs: only the song table and level bytes change");
        // Kept in the project file, and through Find (as the game-wide colours link the look in).
        var round = Spyro2Edits.FromJson(edits.ToJson());
        Check(Spyro2LookEditing.Spyro1SongOf(round, Lv("Glimmer")) == 2 && round.ToJson().Contains("\"spyro1Song\": 2", StringComparison.Ordinal), "Spyro 1 songs: kept in spyro2-edits.json");
        Spyro2SpyroColours.Set(round, Spyro2SpyroColours.Parts[0].Key, new ColorRgba(10, 200, 30));
        Check(Spyro2LookWriter.Find(round, Lv("Glimmer"))?.Look?.Spyro1Song == 2, "Spyro 1 songs: carried through Find with Spyro's colours");
        // Back to a Spyro 2 song, and back to its own.
        Spyro2LookEditing.SetSong(edits, Lv("Summer Forest"), 20);
        Check(Spyro2LookEditing.Spyro1SongOf(edits, Lv("Summer Forest")) == null && Spyro2LookEditing.SongOf(edits, Lv("Summer Forest")) == 20, "Spyro 1 songs: a Spyro 2 song chosen replaces it");
        Spyro2LookEditing.SetSpyro1Song(edits, Lv("Crush's Dungeon"), null);
        Check(Spyro2LookEditing.Spyro1SongOf(edits, Lv("Crush's Dungeon")) == null && edits.Find(Lv("Crush's Dungeon").Index) == null, "Spyro 1 songs: none again leaves no edit");
        // Refusals: the disc too full (29 levels, 29 different tracks: a choice past 74 minutes is refused, saying why, and not
        // kept); no song place left (only 28 places: Glimmer's song is the title's).
        var many = new Spyro2Edits();
        string full = "";
        foreach (var (l, i) in all.Select((l, i) => (l, i)))
        {
            try { Spyro2LookEditing.SetSpyro1Song(many, l, i); }
            catch (InvalidDataException e) { full = e.Message; }
        }
        Check(full.Contains("74-minute CD-R", StringComparison.Ordinal) && Spyro2SongsFromSpyro1.Plan(many).Problem == null, "Spyro 1 songs: a song that would make the disc too long is refused, saying why, and not kept: " + full);
        var direct = new Spyro2Edits();
        foreach (var (l, i) in all.Select((l, i) => (l, i))) direct.For(l).EnsureLook().Spyro1Song = i;
        Check(Spyro2SongsFromSpyro1.Plan(direct, 1000).Problem is { } noRoom && noRoom.Contains("room for 28 songs", StringComparison.Ordinal),
            "Spyro 1 songs: refused when the song list has no place left");
        Check(Refusal(() => Spyro2LookEditing.SetSpyro1Song(edits, Lv("Glimmer"), 48)).Contains("no track 48", StringComparison.Ordinal), "Spyro 1 songs: tracks 0-47 only");
        // Year of the Dragon's songs come in the same way (copied from its disc, after the image's end).
        var third = new Spyro2Edits();
        var villa = YearOfTheDragonDisc.SongOf(YearOfTheDragonDisc.TrackBase + 17)!;
        Spyro2LookEditing.SetSpyro1Song(third, Lv("Glimmer"), villa.TrackId);
        Spyro2LookEditing.SetSpyro1Song(third, Lv("Summer Forest"), 2);
        var (yplan, yproblem) = Spyro2SongsFromSpyro1.Plan(third);
        Check(yproblem == null && yplan!.Songs.Count == 2 && yplan.Songs.Single(s => s.Track == villa.TrackId) is { } ys && ys.Sectors == villa.Sectors && ys.Sectors == 3793
            && yplan.Songs.Single(s => s.Track == 2).Sectors == Spyro1Music.Sectors(2) && Spyro2SongsFromSpyro1.IsYotd(villa.TrackId) && !Spyro2SongsFromSpyro1.IsYotd(2),
            "Year of the Dragon songs: Sunny Villa's plays in Glimmer beside Stone Hill's in Summer Forest, each its own length, after the image's end");
        Check(Spyro2SongsFromSpyro1.SongName(villa.TrackId) == "Sunny Villa (Year of the Dragon)" && Spyro2SongsFromSpyro1.SongName(2) == "Stone Hill (Spyro the Dragon)"
            && Refusal(() => Spyro2LookEditing.SetSpyro1Song(third, Lv("Glimmer"), YearOfTheDragonDisc.TrackBase + 12)).Contains("no track", StringComparison.Ordinal),
            "Year of the Dragon songs: named with their game; its unused jingles are not songs a level can play");
        Check(Spyro1Music.Name(30).StartsWith("Unused song A", StringComparison.Ordinal) && Spyro1Music.Name(2) == "Stone Hill" && Spyro2Look.Spyro1Songs.Count == 48, "Spyro 1 songs: all 48 listed, the two the game never plays named so");
    }

    private sealed class Writer
    {
        private readonly MemoryStream _s = new();
        public Writer W(params int[] words) { foreach (int w in words) { Span<byte> b = stackalloc byte[4]; BinaryPrimitives.WriteInt32LittleEndian(b, w); _s.Write(b); } return this; }
        public Writer U(params uint[] words) { foreach (uint w in words) { Span<byte> b = stackalloc byte[4]; BinaryPrimitives.WriteUInt32LittleEndian(b, w); _s.Write(b); } return this; }
        public Writer H(params int[] halves) { foreach (int h in halves) { Span<byte> b = stackalloc byte[2]; BinaryPrimitives.WriteInt16LittleEndian(b, (short)h); _s.Write(b); } return this; }
        public Writer B(params byte[] bytes) { _s.Write(bytes); return this; }
        public Writer Pad(int n) { _s.Write(new byte[n]); return this; }
        public int Length => (int)_s.Length;
        public byte[] Bytes => _s.ToArray();
    }

    private static byte[] Block(byte[] body) => new Writer().W(4 + body.Length).B(body).Bytes;

    private static uint Vertex(int x, int y, int z) => (uint)(x << 21 | y << 10 | z);

    /// <summary>A sky block: part 0 a strip of two triangles (up, east, north, then west), part 1 one triangle low in the
    /// south; <paramref name="extraParts"/> more copies of part 1 make it larger.</summary>
    internal static byte[] SyntheticSky(uint background, int extraParts = 0)
    {
        List<byte[]> parts = [];
        // Part 0: offsets x 0, y 0, z -1 (z - offset z = z + 1). Vertices: up (0,0,1024) = (0, 0, 1023);
        // east (1024,0,0): x 1024 (z 0 -> 1); north (0,1024,0); west needs negative x: offset x -1024, x 0.
        var p0 = new Writer().H(0, 0, 0, 0).H(0, -1).B(4, 3).H(-1024).H(4, 4);
        p0.U(Vertex(1024, 0, 1023), Vertex(2047, 0, 0), Vertex(1024, 1024, 0), Vertex(0, 0, 0));
        p0.B(200, 50, 50, 0x30).B(50, 200, 50, 0x30).B(50, 50, 200, 0x30);
        // Head: 1 extra triangle, colours 0,1,2, first vertex 0; stream: v1=1, v2=2 | extra: v3 (west), colour 2, no fan.
        p0.U(1u | 0u << 3 | 1u << 10 | 2u << 17 | 0u << 24);
        p0.H(1 | 2 << 8, 3 | 2 << 8);
        parts.Add(p0.Bytes);
        for (int k = 0; k <= extraParts; k++)
        {
            // Part 1: one triangle below the horizon in the south (y negative): offset y 1024 (y - offset y = y - 1024).
            var p1 = new Writer().H(0, 0, 0, 0).H(1024, 0).B(3, 1).H(-1024).H(2, 4);
            p1.U(Vertex(1024, 0, 0), Vertex(1124, 100, 0), Vertex(924, 100, 0)).B(10, 20, 30, 0x30);
            p1.U(0u | 0u << 3 | 0u << 10 | 0u << 17 | 0u << 24).H(1 | 2 << 8);
            byte[] bytes = p1.Bytes; Array.Resize(ref bytes, (bytes.Length + 3) & ~3);
            parts.Add(bytes);
        }
        var sky = new Writer().U(background).W(parts.Count);
        int offset = 8 + 4 * parts.Count;
        foreach (var p in parts) { sky.W(offset); offset += p.Length; }
        foreach (var p in parts) sky.B(p);
        return Block(sky.Bytes);
    }

    /// <summary>A level data entry laid out as the game's (as the reader's own synthetic level, with a real sky and two
    /// blocks after it, as the release has).</summary>
    internal static byte[] SyntheticEntry(byte[] sky, int terrainRoom = 0x800, byte[]? skyParts = null, byte[]? doorways = null)
    {
        var textures = new Writer().W(1);
        for (int k = 0; k < 6; k++) textures.B(0, 0, 0, 0, 31, 31, 0x08, 0);
        var sector = new Writer().Pad(4).W(0).B(100, 0).B(200, 0).Pad(2).B(50, 0).B(0, 0, 0, 0).B(3, 1, 1, 0).Pad(4);
        foreach (var (x, y, z) in new[] { (0, 0, 0), (64, 0, 0), (0, 64, 0) }) sector.U((uint)(x << 21 | y << 10 | z / 2));
        sector.B(128, 128, 128, 0).B(100, 100, 100, 0);
        sector.B(0, 0, 1, 2).B(0, 0, 0, 0).W(0).B(0, 0, 0, 0);
        var sectors = new Writer().W(4).W(1).W(12).B(sector.Bytes);
        var kinds = new Writer().W(1).W(8).W(0, 0, 0);
        var coll = new Writer().W(1, 1, 0, 0x24, 0x28, 0x2C, 0x38);
        coll.Pad(0x24 - 0x1C + 4).Pad(4);
        coll.W(200 * 1 | 0, 100, 50).B(0x00).Pad(3);
        var terrain = new Writer().B(Block(textures.Bytes)).B(Block(sectors.Bytes)).W(4).B(skyParts is { } parts ? Block(parts) : new Writer().W(4).Bytes).B(Block(kinds.Bytes)).W(4)
            .W(0x100, 0x100, 0x500).B(Block(coll.Bytes)).B(sky).B(doorways ?? Block(new Writer().W(7, 8, 9).Bytes)).B(Block(new Writer().W(0x55AA).Bytes));
        byte[] terrainBytes = terrain.Bytes;
        Array.Resize(ref terrainBytes, (terrainBytes.Length + terrainRoom + 0x7FF) & ~0x7FF);
        var logic = new Writer().W(1600, 3200, 480).B(0, 0, 64, 0).Pad(0x2C - 16);
        for (int b = 0; b < 8; b++) logic.W(8, 0);
        var objects = new Writer().W(1);
        byte[] r = new byte[Spyro2Object.RecordBytes];
        BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(0x0C), 1600); BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(0x10), 1616); BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(0x14), 480);
        BinaryPrimitives.WriteUInt16LittleEndian(r.AsSpan(0x36), 1); r[0x50] = 5;
        objects.B(r).Pad(Spyro2Object.RecordBytes);
        logic.B(Block(objects.Bytes)).W(8, 0);
        var models = new Writer().W(0).W(-1);
        byte[] vram = new byte[0x80000];
        vram[5] = 0x77;
        byte[][] subs = [vram, terrainBytes, models.Bytes, logic.Bytes];
        var entry = new Writer();
        int at = 0x800;
        foreach (var s in subs) { entry.W(at, s.Length); at += (s.Length + 0x7FF) & ~0x7FF; }
        // Model registrations as the release's: slot 0 (class 0) at sub-file 2's start, the end marker after it.
        int modelsAt = 0x800 + vram.Length + terrainBytes.Length;
        entry.Pad(8 * 4).W(modelsAt, modelsAt + 4).Pad(0x140 - 0x48).B(0, 0, 0, 0).Pad(0x800 - 0x144);
        foreach (var s in subs) { entry.B(s); entry.Pad(((s.Length + 0x7FF) & ~0x7FF) - s.Length); }
        byte[] e = entry.Bytes;
        // The object file is the last sub-file and ends the entry (as the release's); its stored size is whole sectors.
        return e;
    }

    private static void Skies()
    {
        var level = Spyro2Levels.All[1];
        byte[] skyA = SyntheticSky(0x00302010), skyB = SyntheticSky(0x00605040, extraParts: 100);
        var a = Spyro2Sky.Decode(skyA);
        Check(a.Parts == 2 && a.Triangles.Count == 3 && a.Background == new ColorRgba(0x10, 0x20, 0x30), "sky: two parts, a two-triangle strip and one more triangle, the background colour");
        var t0 = a.Triangles[0];
        Check(t0.A == new Spyro.Editor.Core.Sky.SkyVector(0, 0, 1024) && t0.B == new Spyro.Editor.Core.Sky.SkyVector(1023, 0, 1) && t0.C == new Spyro.Editor.Core.Sky.SkyVector(0, 1024, 1), "sky: corners (offset x + x, y - offset y, z - offset z), Z up");
        Check(t0.ColorA.R == 200 && t0.ColorB.G == 200 && t0.ColorC.B == 200 && t0.Part == 0, "sky: corner colours");
        var t1 = a.Triangles[1];
        Check(t1.A == t0.A && t1.B == t0.B && t1.C == new Spyro.Editor.Core.Sky.SkyVector(-1024, 0, 1) && t1.ColorC.B == 200, "sky: a strip's next triangle (the stream's extra corner and colour in the third place)");
        Check(a.Triangles[2].Part == 1 && a.Triangles[2].A.Y < 0, "sky: the second part's triangle lies south");
        var picture = Spyro2Sky.Render(a, 256);
        Check(picture.Width == 256 && picture.Height == 128, "sky: a 2:1 panorama");
        var top = picture.Pixels[10 * 256 + 96];
        Check(top.A == 255 && top.R > 60 && top.G > 60 && top.B > 60, "sky: high in the north-east is painted by the strip");
        var below = picture.Pixels[127 * 256 + 10];
        Check(below.R == 0x10 && below.G == 0x20 && below.B == 0x30, "sky: the background colour where no triangle reaches");
        byte[] broken = (byte[])skyA.Clone(); broken[4 + 8 + 4 * 2 + 0x14 + 4 * 4 + 4 * 3 + 3] = 0x30;  // the head's first vertex: 48, outside the part
        Check(Refusal(() => Spyro2Sky.Decode(broken)).Contains("not a Spyro 2 sky", StringComparison.Ordinal), "sky: a corner outside its part is refused");

        byte[] entry = SyntheticEntry(skyA);
        var read = Spyro2Sky.Read(level, entry);
        Check(read.Block.AsSpan().SequenceEqual(skyA), "sky: found after the collision in a level entry");
        Check(Spyro2LevelData.Parse(level, entry).SkyBackground == read.Background, "sky: the level reader agrees on the background");
        var subs = Spyro2LevelData.Subfile(entry, level.Name);
        // Larger: the terrain grows by whole sectors, later sub-files move, everything else stays.
        byte[] larger = Spyro2Sky.Replace(level, entry, skyB);
        var ls = Spyro2LevelData.Subfile(larger, level.Name);
        Check(Spyro2Sky.Read(level, larger).Block.AsSpan().SequenceEqual(skyB) && Spyro2LevelData.Parse(level, larger).SkyBackground == new ColorRgba(0x40, 0x50, 0x60), "sky: a larger sky replaces the level's");
        Check(ls[1].Size > subs[1].Size && ls[1].Size % 2048 == 0 && ls[2].Offset == subs[2].Offset + (ls[1].Size - subs[1].Size) && ls[3].Offset == subs[3].Offset + (ls[1].Size - subs[1].Size), "sky: a larger sky grows the terrain file by whole sectors and moves the later files");
        Check(larger.Length == entry.Length + ls[1].Size - subs[1].Size, "sky: the entry grows by the same");
        var models = Spyro2Models.Registered(entry);
        Check(models.Count == 2 && models[0].EntryOffset == subs[2].Offset && Spyro2Models.Registered(larger).Select(m => m.EntryOffset).SequenceEqual(models.Select(m => m.EntryOffset + ls[2].Offset - subs[2].Offset)), "sky: the model registrations move with sub-file 2");
        foreach (int k in new[] { 0, 2, 3 })
            Check(larger.AsSpan(ls[k].Offset, ls[k].Size).SequenceEqual(entry.AsSpan(subs[k].Offset, subs[k].Size)), $"sky: sub-file {k} is kept");
        byte[] oldTerrain = entry.AsSpan(subs[1].Offset, subs[1].Size).ToArray(), newTerrain = larger.AsSpan(ls[1].Offset, ls[1].Size).ToArray();
        var (skyAt, skyLength) = Spyro2Sky.Locate(oldTerrain, level.Name);
        int kept = Spyro2Memory.Kept(oldTerrain);
        Check(newTerrain.AsSpan(0, skyAt).SequenceEqual(oldTerrain.AsSpan(0, skyAt)) && newTerrain.AsSpan(skyAt + skyB.Length, kept - skyAt - skyLength).SequenceEqual(oldTerrain.AsSpan(skyAt + skyLength, kept - skyAt - skyLength)), "sky: the blocks before and after the sky are kept, those after moved with it");
        Check(Spyro2Memory.Kept(newTerrain) - kept == skyB.Length - skyA.Length, "sky: the terrain the game keeps in memory grows by the size difference");
        // Smaller (back to the first): the terrain keeps its new stored size, zeros after the data.
        byte[] back = Spyro2Sky.Replace(level, larger, skyA);
        var bs = Spyro2LevelData.Subfile(back, level.Name);
        Check(bs[1].Size == ls[1].Size && back.Length == larger.Length && Spyro2Sky.Read(level, back).Block.AsSpan().SequenceEqual(skyA), "sky: a smaller sky keeps the stored size (the entry never shrinks)");
        Check(back.AsSpan(bs[1].Offset, Spyro2Memory.Kept(oldTerrain)).SequenceEqual(oldTerrain.AsSpan(0, Spyro2Memory.Kept(oldTerrain))) && Spyro2Memory.Kept(back.AsSpan(bs[1].Offset, bs[1].Size)) == Spyro2Memory.Kept(oldTerrain), "sky: putting the sky back gives the original terrain data");
        Check(ReferenceEquals(Spyro2Sky.Replace(level, entry, skyA), entry), "sky: the same sky changes nothing");
        // Fits in the zero room: the stored size stays.
        byte[] roomy = SyntheticEntry(skyA, terrainRoom: 0x4000);
        var rs = Spyro2LevelData.Subfile(roomy, level.Name);
        byte[] roomyLarger = Spyro2Sky.Replace(level, roomy, skyB);
        Check(Spyro2LevelData.Subfile(roomyLarger, level.Name)[1].Size == rs[1].Size && roomyLarger.Length == roomy.Length, "sky: a larger sky that fits the terrain file's zero room keeps the entry's size");
        Check(Refusal(() => Spyro2Sky.Replace(level, entry, [1, 2, 3, 4])).Contains("not a Spyro 2 sky", StringComparison.Ordinal), "sky: only a sky block replaces a sky");

        // A level that lists which sky parts it draws from where (block 3: a tree of cells, each listing parts hidden, 0xFF, parts
        // drawn): another sky's parts are all drawn from everywhere, the block keeping its length (what follows stays put).
        byte[] own = [6, 0, 1, 0xFF, 0, 2, .. new byte[90]];                  // the root: part 1 hidden, parts 0 and 2 drawn
        byte[] listing = SyntheticEntry(skyA, skyParts: own);
        var (at3, length3) = Spyro2Sky.SkyPartsBlock(listing.AsSpan(subs[1].Offset, subs[1].Size).ToArray(), level.Name);
        Check(length3 == 4 + own.Length && listing.AsSpan(subs[1].Offset + at3 + 4, own.Length).SequenceEqual(own), "sky: block 3 (the sky parts drawn from where) is found after the drawing tree");
        byte[] given = Spyro2Sky.Replace(level, listing, skyB);
        var gs = Spyro2LevelData.Subfile(given, level.Name);
        byte[] givenTerrain = given.AsSpan(gs[1].Offset, gs[1].Size).ToArray();
        var (gAt, gLength) = Spyro2Sky.SkyPartsBlock(givenTerrain, level.Name);
        byte[] drawn = [67, 0, 0xFF, .. Enumerable.Range(0, 64).Select(i => (byte)i)];
        Check(gAt == at3 && gLength == length3 && givenTerrain.AsSpan(gAt + 4, drawn.Length).SequenceEqual(drawn) && givenTerrain.AsSpan(gAt + 4 + drawn.Length, gLength - 4 - drawn.Length).IndexOfAnyExcept((byte)0) < 0,
            "sky: with another sky, block 3 draws all 64 parts from everywhere (one root with no children), at its own length");
        Check(Spyro2Sky.Read(level, given).Block.AsSpan().SequenceEqual(skyB) && Spyro2Sky.Locate(givenTerrain, level.Name).At == Spyro2Sky.Locate(listing.AsSpan(subs[1].Offset, subs[1].Size).ToArray(), level.Name).At,
            "sky: the new sky lies where the old one did");
        Check(ReferenceEquals(Spyro2Sky.Replace(level, listing, skyA), listing), "sky: the level's own sky again keeps its own list");
        Check(Spyro2Sky.SkyPartsBlock(newTerrain, level.Name).Length == 4, "sky: a level with no list (draws every part) is left without one");
    }

    private static void Colours()
    {
        Check(Spyro2SpyroColours.Parts.Select(p => p.Key).SequenceEqual(Spyro.Editor.Core.Exporting.NativeSpyroColours.Parts.Select(p => p.Key)), "colours: the same parts as Spyro the Dragon's (keys)");
        Check(Spyro2SpyroColours.PaletteCount == 24 && Spyro2SpyroColours.Clut(0) == 0x407C && Spyro2SpyroColours.Clut(23) == 0x41BF && Spyro2SpyroColours.VramOffset(0) == (257 * 512 + 448) * 2, "colours: 24 palettes at VRAM (960-1023, 257-262)");
        // Synthetic palettes: every colour a different purple-ish shade, colour 0 see-through.
        byte[] palettes = new byte[24 * 32];
        for (int k = 0; k < 24; k++)
            for (int i = 1; i < 16; i++)
                BinaryPrimitives.WriteUInt16LittleEndian(palettes.AsSpan(k * 32 + 2 * i), (ushort)((8 + i % 8) | (4 + k % 6) << 5 | (12 + i % 12) << 10));
        var body = Spyro2SpyroColours.Recolour(palettes, new Dictionary<string, ColorRgba> { ["body"] = new(40, 200, 60) });
        var wings = Spyro2SpyroColours.Recolour(palettes, new Dictionary<string, ColorRgba> { ["wingSkin"] = new(40, 90, 230) });
        var changedBody = Enumerable.Range(0, 24 * 16).Where(n => BinaryPrimitives.ReadUInt16LittleEndian(body.AsSpan(2 * n)) != BinaryPrimitives.ReadUInt16LittleEndian(palettes.AsSpan(2 * n))).ToList();
        var changedWings = Enumerable.Range(0, 24 * 16).Where(n => BinaryPrimitives.ReadUInt16LittleEndian(wings.AsSpan(2 * n)) != BinaryPrimitives.ReadUInt16LittleEndian(palettes.AsSpan(2 * n))).ToList();
        Check(changedBody.Count == 100 && changedWings.Count == 75 && !changedBody.Intersect(changedWings).Any(), $"colours: body and wing skin are different colours of the palettes ({changedBody.Count}, {changedWings.Count}, {changedBody.Intersect(changedWings).Count()})");
        Check(changedBody.All(n => n % 16 != 0) && changedWings.All(n => n % 16 != 0), "colours: colour 0 (see-through) never changes");
        Check(!changedBody.Any(n => n / 16 is 17 or 18 or 20), "colours: the mouth's and the grey palettes are left alone");
        var greens = changedBody.Select(n => BinaryPrimitives.ReadUInt16LittleEndian(body.AsSpan(2 * n))).ToList();
        Check(greens.All(w => (w >> 5 & 31) >= (w & 31) && (w >> 5 & 31) >= (w >> 10 & 31)), "colours: a green body is green everywhere");
        Check(Refusal(() => Spyro2SpyroColours.Recolour(palettes, new Dictionary<string, ColorRgba> { ["tail"] = new(1, 2, 3) })).Contains("no part called \"tail\"", StringComparison.Ordinal), "colours: an unknown part is refused");
        Check(Spyro2SpyroColours.ParseColour("#28C83C") == new ColorRgba(0x28, 0xC8, 0x3C) && Spyro2SpyroColours.Format(new(1, 2, 255)) == "#0102FF", "colours: #RRGGBB both ways");
        Check(Refusal(() => Spyro2SpyroColours.ParseColour("green")).Contains("is not a colour", StringComparison.Ordinal), "colours: a colour must be #RRGGBB");
        Check(!Spyro2SpyroColours.IsRelease(palettes), "colours: synthetic palettes are not the release's");
        byte[] entry = SyntheticEntry(SyntheticSky(0x00302010));
        Check(Refusal(() => Spyro2SpyroColours.Apply(entry, palettes, new Dictionary<string, ColorRgba> { ["body"] = new(1, 2, 3) }, "Glimmer")).Contains("not the release's", StringComparison.Ordinal), "colours: palettes that are not the release's are refused");
        Check(ReferenceEquals(Spyro2SpyroColours.Apply(entry, palettes, new Dictionary<string, ColorRgba>(), "Glimmer"), entry), "colours: no colours change nothing");
        // In the edits: set, read back, cleared.
        var edits = new Spyro2Edits();
        Spyro2SpyroColours.Set(edits, "body", new(40, 200, 60));
        Spyro2SpyroColours.Set(edits, "horns", new(230, 40, 40));
        Check(!edits.IsEmpty && edits.WholeGame?.SpyroColours?["body"] == "#28C83C" && Spyro2SpyroColours.Colours(edits.WholeGame)["horns"] == new ColorRgba(230, 40, 40), "colours: kept in the whole-game edits");
        string json = edits.ToJson();
        Check(json.Contains("\"wholeGame\"", StringComparison.Ordinal) && Spyro2Edits.FromJson(json).WholeGame?.SpyroColours?.Count == 2, "colours: the file keeps them");
        Check(Spyro2Levels.All.All(l => Spyro2LookWriter.Find(edits, l) is { Look: not null, Level: var n } && n == l.Index), "colours: every level is written when Spyro has colours");
        Check(Refusal(() => Spyro2SpyroColours.Set(edits, "tail", new(1, 1, 1))).Contains("no part", StringComparison.Ordinal), "colours: setting an unknown part is refused");
        Spyro2SpyroColours.Set(edits, "body", null);
        Spyro2SpyroColours.Set(edits, "horns", null);
        Check(edits.IsEmpty && edits.WholeGame is null && Spyro2LookWriter.Find(edits, Spyro2Levels.All[1]) is null, "colours: clearing every part leaves no change");
        var bad = new Spyro2Edits(); bad.EnsureWholeGame().SpyroColours = new() { ["body"] = "green" };
        Check(Refusal(() => Spyro2SpyroColours.Colours(bad.WholeGame)).Contains("is not a colour", StringComparison.Ordinal) && Spyro2LookWriter.Find(bad, Spyro2Levels.All[1]) is null, "colours: a colour that cannot be read is refused (not written per level)");
    }

    private static void Edits()
    {
        var edits = new Spyro2Edits();
        var glimmer = Spyro2Levels.All[1];
        Check(edits.IsEmpty && Spyro2LookEditing.NameOf(edits, glimmer) == "Glimmer" && Spyro2LookEditing.SongOf(edits, glimmer) == 1 && Spyro2LookEditing.SkyOf(edits, glimmer) == glimmer, "edits: the release's look when nothing is changed");
        Spyro2LookEditing.SetName(edits, glimmer, "  Shimmer Hollow ");
        Spyro2LookEditing.SetSong(edits, glimmer, 20);
        Spyro2LookEditing.SetSky(edits, glimmer, Spyro2Levels.All[16]);
        Check(!edits.IsEmpty && edits.Find(1) is { } found && found.Look is { Name: "Shimmer Hollow", Song: 20, SkyFrom: 16 }, "edits: name (trimmed), song and sky kept on the level");
        Check(Spyro2LookEditing.NameOf(edits, glimmer) == "Shimmer Hollow" && Spyro2LookEditing.SongOf(edits, glimmer) == 20 && Spyro2LookEditing.SkyOf(edits, glimmer).Name == "Shady Oasis", "edits: the look read back");
        Check(Refusal(() => Spyro2LookEditing.SetName(edits, glimmer, "Rock & Roll")).Contains("no '&'", StringComparison.Ordinal) && Spyro2LookEditing.NameOf(edits, glimmer) == "Shimmer Hollow", "edits: a refused name keeps the old one");
        Check(Refusal(() => Spyro2LookEditing.SetSong(edits, glimmer, 40)).Contains("no song 40", StringComparison.Ordinal), "edits: a song the game lacks is refused");
        var many = new Spyro2Edits();
        string overfill = ""; int renamed = 0;
        foreach (var l in Spyro2Levels.All)
        {
            overfill = Refusal(() => Spyro2LookEditing.SetName(many, l, "iiiiiiiiiiiiiiiiiiiiiiiii"));
            if (overfill.Length > 0) { Check(Spyro2LookEditing.NameOf(many, l) == l.Name, "edits: the refused name is not kept"); break; }
            renamed++;
        }
        Check(overfill.Contains("too long all together", StringComparison.Ordinal) && renamed is > 0 and < 29, $"edits: a name that overfills the pools is refused when set (after {renamed})");

        string json = edits.ToJson();
        Check(json.Contains("\"look\"", StringComparison.Ordinal) && json.Contains("\"skyFrom\": 16", StringComparison.Ordinal) && json.Contains("\"name\": \"Shimmer Hollow\"", StringComparison.Ordinal), "edits: the file keeps the look");
        var again = Spyro2Edits.FromJson(json);
        Check(again.Find(1)?.Look is { Name: "Shimmer Hollow", Song: 20, SkyFrom: 16 }, "edits: the file reads back");
        // Setting everything back empties the level, and the file drops it.
        Spyro2LookEditing.SetName(edits, glimmer, "Glimmer");
        Spyro2LookEditing.SetSong(edits, glimmer, 1);
        Spyro2LookEditing.SetSky(edits, glimmer, glimmer);
        Check(edits.IsEmpty && edits.For(glimmer).Look is null, "edits: setting the release's look back leaves no change");
        string path = Path.Combine(Path.GetTempPath(), "spyro2-look-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            var file = new Spyro2Edits();
            Spyro2LookEditing.SetSong(file, Spyro2Levels.All[3], 17);
            file.For(Spyro2Levels.All[5]).EnsureLook();
            file.EnsureWholeGame();
            file.Write(path);
            var reread = Spyro2Edits.Read(path);
            Check(reread.Levels.Count == 1 && reread.Levels[0].Level == 3 && reread.Levels[0].Look?.Song == 17 && reread.WholeGame is null, "edits: the file drops empty looks and an empty whole-game part");
        }
        finally { File.Delete(path); }
        // The executable the export writes: names and songs together.
        byte[] exe = SyntheticExecutable();
        var both = new Spyro2Edits();
        Spyro2LookEditing.SetName(both, Spyro2Levels.All[21], "Frost Hollow");
        Spyro2LookEditing.SetSong(both, Spyro2Levels.All[21], 0);
        byte[] written = Spyro2LookWriter.Executable(exe, both);
        Check(Spyro2Names.Read(written)[21] == "Frost Hollow" && Spyro2Music.LevelSongs(written)[21] == 0, "export: the executable gets the name and the song");
        Check(ReferenceEquals(Spyro2LookWriter.Executable(exe, new Spyro2Edits()), exe), "export: no look edits leave the executable");
        Check(Spyro2LookWriter.Possessive("Glimmer") == "Glimmer's" && Spyro2LookWriter.Possessive("Fracture Hills") == "Fracture Hills'", "export: possessives in messages");
    }
}
