using System.Buffers.Binary;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Songs and skies from the other games, with no disc: Year of the Dragon's Look › Music (the song places a game has
/// for other games' songs, the entries its code plays kept, a shared song, the Sparx levels' song, the interleave positions and
/// channels, the 74-minute CD-R limit, refusals that change nothing, the executable's tables written and nothing in the
/// checksummed code), the look edits in the edits file.</summary>
static partial class SongsSkiesFree
{
    static int checks;
    static void Check(bool ok, string what) { if (!ok) throw new InvalidOperationException("check failed: " + what); checks++; }
    static bool Refused(Action a, string words)
    {
        try { a(); return false; }
        catch (InvalidDataException e)
        {
            if (!e.Message.Contains(words, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException($"refused with other words: {e.Message} (wanted: {words})");
            return true;
        }
    }

    static readonly IReadOnlyList<YearOfTheDragonLevel> L = YearOfTheDragonLevels.All;

    public static int Run()
    {
        SongPlaces();
        Executable();
        EditsFile();
        Skies();
        Spyro1Skies_();
        Console.WriteLine($"YOTD_SONGS_SKIES_FREE_OK checks={checks}");
        return 0;
    }

    static void SongPlaces()
    {
        var edits = new YotdEdits();
        Check(YearOfTheDragonSongs.Plan(edits) == (null, null), "no songs from the other games: no plan");
        Check(YearOfTheDragonSongs.SongName(2) == "Stone Hill (Spyro the Dragon)" && YearOfTheDragonSongs.SongName(MusicTrackCatalog.Spyro2TrackBase + 1) == "Glimmer (Spyro 2)", "song names say their game");
        Check(YearOfTheDragonSongs.IsOtherSong(0) && YearOfTheDragonSongs.IsOtherSong(47) && YearOfTheDragonSongs.IsOtherSong(237) && !YearOfTheDragonSongs.IsOtherSong(48) && !YearOfTheDragonSongs.IsOtherSong(301), "other games' songs: Spyro the Dragon 0-47, Spyro 2 200-237");
        Check(YearOfTheDragonSongs.PlayedByCode.SetEquals([0, 2, 3, 9, 12, 29, 35]) && YearOfTheDragonSongs.ReleaseLevelSongs.Count == 37, "the songs the game's code plays (sub-area themes, jingles) are known");

        // Sunny Villa plays Stone Hill: its own song (17) becomes the place.
        YearOfTheDragonSongs.SetOtherSong(edits, L[1], 2);
        var (plan, problem) = YearOfTheDragonSongs.Plan(edits);
        Check(problem == null && plan is { Songs.Count: 1 } && plan.Songs[0] is { Entry: 17, Position: 0, Channel: 0, Track: 2 } s && s.Lba == YearOfTheDragonSongs.ReleaseImageSectors
            && s.Levels.SequenceEqual([1]) && s.TableSectors == 8 * Spyro1Music.Sectors(2) + 12, "Sunny Villa's song place is its own song's entry (17), position 0, channel 0, after the disc's end");
        Check(plan!.RegionSectors == 8 * Spyro1Music.Sectors(2) + YearOfTheDragonSongs.TailSectors && plan.ImageSectors == plan.RegionLba + plan.RegionSectors + 150, "the stretch: eight interleave positions of the longest, a tail and a gap");

        // Sheila's Alp's song (9) is Sheila's theme in sub-areas: it is no place, but sharing Stone Hill needs none.
        Check(Refused(() => YearOfTheDragonSongs.SetOtherSong(edits, L[6], 3), "room for 1 song"), "Sheila's Alp alone gives no place (its song is played in sub-areas): a second song is refused");
        Check(edits.LookOf(6) == null && YearOfTheDragonSongs.Plan(edits).Plan!.Songs.Count == 1, "a refusal changes nothing");
        YearOfTheDragonSongs.SetOtherSong(edits, L[6], 2);
        plan = YearOfTheDragonSongs.Plan(edits).Plan!;
        Check(plan.Songs.Count == 1 && plan.Songs[0].Levels.SequenceEqual([1, 6]) && plan.Songs[0].Entry == 17, "two levels share one song and one place");

        // The Sparx levels share song 24: it is a place only once all four play something else.
        var sparx = new YotdEdits();
        Check(Refused(() => YearOfTheDragonSongs.SetOtherSong(sparx, L[8], 5), "room for 0 songs"), "one Sparx level alone frees no place (the other three still play song 24)");
        foreach (int i in new[] { 17, 26 }) YearOfTheDragonSongs.SetSong(sparx, L[i], 30);
        YearOfTheDragonSongs.SetSong(sparx, L[35], 31);
        YearOfTheDragonSongs.SetOtherSong(sparx, L[8], 5);
        Check(YearOfTheDragonSongs.Plan(sparx).Plan!.Songs[0].Entry == 24, "with the other three on Year of the Dragon songs, song 24's entry is the place");

        // Own songs: Midday Garden plays Icy Peak's: its own (11) is free for another game's song.
        var own = new YotdEdits();
        YearOfTheDragonSongs.SetSong(own, L[9], 30);
        Check(own.LookOf(9) is { Song: 30, OtherSong: null } && YearOfTheDragonSongs.SongOf(own, 9) == 30, "a level gets another of Year of the Dragon's songs");
        YearOfTheDragonSongs.SetOtherSong(own, L[6], MusicTrackCatalog.Spyro2TrackBase + 1);
        Check(YearOfTheDragonSongs.Plan(own).Plan!.Songs[0] is { Entry: 11, Track: 201 }, "Midday Garden's freed song (11) takes Sheila's Alp's Spyro 2 song");
        Check(Refused(() => YearOfTheDragonSongs.SetSong(own, L[9], null), "room for 0 songs") && own.LookOf(9)!.Song == 30,
            "Midday Garden can't take its own song back while Sheila's Alp's Spyro 2 song plays from its entry (nothing changes)");
        YearOfTheDragonSongs.SetSong(own, L[6], null);
        Check(own.LookOf(6) == null && YearOfTheDragonSongs.Plan(own).Plan == null, "choosing a level's own song drops its song from another game");
        YearOfTheDragonSongs.SetSong(own, L[9], 11);
        Check(own.LookOf(9) == null, "choosing the release's song is no edit");

        // Taking a place away is refused: Sunrise Spring's song (4) is the place; Sheila's Alp (song 9, kept) can't take song 4.
        var take = new YotdEdits();
        YearOfTheDragonSongs.SetOtherSong(take, L[0], 2);
        Check(Refused(() => YearOfTheDragonSongs.SetSong(take, L[6], 4), "room for 0 songs") && take.LookOf(6) == null, "a level given the song whose entry another game's song uses is refused, and nothing changes");

        // Positions: the longest first into the emptiest; channels position + 8 per song already there.
        var many = new YotdEdits();
        int[] lv = [0, 1, 2, 3, 4, 5, 7, 10, 11, 12, 13];
        for (int k = 0; k < 9; k++) YearOfTheDragonSongs.SetOtherSong(many, L[lv[k]], k);
        plan = YearOfTheDragonSongs.Plan(many).Plan!;
        Check(plan.Songs.Count == 9 && plan.Songs.Select(x => x.Position).Distinct().Count() == 8 && plan.Songs.GroupBy(x => x.Position).All(g => g.Select(x => x.Channel).Distinct().Count() == g.Count()),
            "nine songs: every position used, songs sharing one have their own channels");
        Check(plan.Songs.All(x => x.Channel % 8 == x.Position && (x.Lba - plan.RegionLba) % 8 == x.Position), "a song's channel and sectors are its position's");
        Check(plan.Songs.Select(x => x.Entry).Distinct().Count() == 9 && plan.Songs.All(x => !YearOfTheDragonSongs.PlayedByCode.Contains(x.Entry)), "every song its own entry, never one the code plays");
        Check(plan.ImageSectors <= YearOfTheDragonSongs.MaxImageSectors, $"nine short songs fit a 74-minute CD-R ({YearOfTheDragonSongs.Minutes(plan.ImageSectors)})");

        // The 74-minute CD-R: long songs refused, with the numbers.
        var tooMuch = new YotdEdits();
        int[] longest = [34, 33, 32, 31, 30, 29, 28, 27, 26, 25, 24, 23, 22, 21];
        string? limit = null;
        int[] hosts = [.. lv, 14, 16, 18];
        for (int k = 0; k < longest.Length && limit == null; k++)
            try { YearOfTheDragonSongs.SetOtherSong(tooMuch, L[hosts[k]], longest[k]); }
            catch (InvalidDataException e) { limit = e.Message; }
        Check(limit != null && limit.Contains("74-minute CD-R", StringComparison.Ordinal) && limit.Contains("62:48", StringComparison.Ordinal), "too many long songs: refused by the 74-minute CD-R, saying how long the game itself is");
        Check(YearOfTheDragonSongs.Plan(tooMuch).Problem == null, "the refused song is not kept (the songs before it still fit)");
        Check(Refused(() => YearOfTheDragonSongs.SetOtherSong(tooMuch, L[20], 48), "no song 48"), "an unknown track is refused");
        Check(Refused(() => YearOfTheDragonSongs.SetSong(tooMuch, L[20], 37), "no song 37"), "an unknown Year of the Dragon song is refused");
    }

    /// <summary>A made-up executable of the release's size with the release's level songs.</summary>
    static byte[] Exe()
    {
        byte[] exe = new byte[0x5C800 + 0x800];
        new Random(5).NextBytes(exe);
        int lv = YearOfTheDragonSongs.Offset(YearOfTheDragonSongs.LevelSongsAddress);
        for (int i = 0; i < 37; i++) exe[lv + i] = (byte)YearOfTheDragonSongs.ReleaseLevelSongs[i];
        return exe;
    }

    static void Executable()
    {
        byte[] exe = Exe();
        Check(YearOfTheDragonSongs.Offset(YearOfTheDragonSongs.SongTableAddress) == 0x55B48 && YearOfTheDragonSongs.Offset(YearOfTheDragonSongs.LevelSongsAddress) == 0x5600C, "the tables' places in the executable (0x55B48, 0x5600C)");
        Check(YearOfTheDragonSongs.SongTableAddress > YearOfTheDragonSongs.ChecksummedCodeEnd && YearOfTheDragonSongs.LevelSongsAddress > YearOfTheDragonSongs.ChecksummedCodeEnd, "both tables lie after the code the game checksums (ends 0x80065034)");
        Check(ReferenceEquals(YearOfTheDragonSongs.Executable(exe, new YotdEdits()), exe), "no song edits: the executable as it is");
        var edits = new YotdEdits();
        YearOfTheDragonSongs.SetOtherSong(edits, L[1], 2);
        YearOfTheDragonSongs.SetSong(edits, L[9], 30);
        byte[] made = YearOfTheDragonSongs.Executable(exe, edits);
        int table = 0x55B48, lv = 0x5600C;
        var changed = Enumerable.Range(0, exe.Length).Where(i => made[i] != exe[i]).ToList();
        var song = YearOfTheDragonSongs.Plan(edits).Plan!.Songs[0];
        Check(song.Entry == 11, "Midday Garden's freed song (11) is the first place, before Sunny Villa's (17)");
        Check(changed.All(i => i >= table + 8 * 11 && i < table + 8 * 12 || i == lv + 1 || i == lv + 9), "only entry 11 and the bytes of Sunny Villa and Midday Garden change");
        Check(BinaryPrimitives.ReadInt32LittleEndian(made.AsSpan(table + 8 * 11)) == YearOfTheDragonSongs.ReleaseImageSectors - 90000 && BinaryPrimitives.ReadUInt16LittleEndian(made.AsSpan(table + 8 * 11 + 4)) == song.TableSectors
            && BinaryPrimitives.ReadUInt16LittleEndian(made.AsSpan(table + 8 * 11 + 6)) == 0 && made[lv + 1] == 11 && made[lv + 9] == 30, "entry 11 starts past the disc's end (from SPEECH.STR), its length and channel; Sunny Villa plays it; Midday Garden song 30");
        byte[] other = (byte[])exe.Clone();
        other[lv + 5] ^= 1;
        Check(Refused(() => YearOfTheDragonSongs.Executable(other, edits), "differ from the USA Rev 1"), "an executable whose level songs differ from the release is refused");
    }

    static void EditsFile()
    {
        var edits = new YotdEdits();
        Check(edits.IsEmpty, "no edits: empty");
        YearOfTheDragonSongs.SetOtherSong(edits, L[1], 201);
        Check(!edits.IsEmpty && edits.Areas.Count == 0, "a song alone is an edit");
        string path = Path.Combine(Path.GetTempPath(), $"yotd-looks-{Environment.ProcessId}.json");
        try
        {
            edits.Write(path);
            var back = YotdEdits.Read(path);
            Check(back.LookOf(1) is { OtherSong: 201, LevelName: "Sunny Villa" } && back.Looks.Count == 1, "the edits file keeps the level's song (and its name for readers)");
            File.WriteAllText(path, File.ReadAllText(path).Replace("\"level\": 1", "\"level\": 99"));
            Check(Refused(() => YotdEdits.Read(path), "level 99"), "a look for a level the game hasn't got is refused");
            File.WriteAllText(path, "{\"version\":1,\"areas\":[]}");
            Check(YotdEdits.Read(path).Looks.Count == 0, "an edits file from before looks reads with none");
        }
        finally { File.Delete(path); }
        YearOfTheDragonSongs.SetOtherSong(edits, L[1], null);
        Check(edits.IsEmpty && edits.Looks.Count == 0, "back to its own song: no look edits left");
    }
}
