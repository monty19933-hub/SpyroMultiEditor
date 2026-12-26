using System.Buffers.Binary;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Music.NewSongs;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.YearOfTheDragon;

/// <summary>A song of another game in a Year of the Dragon game: its track (<see cref="YearOfTheDragonSongs.IsOtherSong"/>),
/// the song-table entry it plays from, where it lies on the disc (its first sector, the interleave position and XA channel
/// it has there) and the levels that play it.</summary>
public sealed record YotdNewSong(int Track, int Entry, int Position, int Channel, int Lba, int Sectors, IReadOnlyList<int> Levels)
{
    /// <summary>A brand-new song written over its entry's own song in SPEECH.STR (<see cref="NewSongInPlace"/>), not after the
    /// disc's end.</summary>
    public bool Over { get; init; }
    /// <summary>The song table's first sector, from SPEECH.STR's start.</summary>
    public int StartSector => Lba - YearOfTheDragonSongs.SpeechLba;
    /// <summary>The song table's length: the song's sectors of the interleaved stretch and enough after its last for the game
    /// to loop just after it (it seeks back to the start once the drive is past end − 19, as Spyro 2 does).</summary>
    public int TableSectors => 8 * Sectors + YearOfTheDragonSongs.LoopSlack;
}

/// <summary>Where Create BIN puts a Year of the Dragon game's songs from the other games: a stretch of disc after the
/// image's end (<see cref="RegionLba"/>, <see cref="RegionSectors"/> long, then a 150-sector gap).</summary>
public sealed record YotdNewSongPlan(int RegionLba, int RegionSectors, IReadOnlyList<YotdNewSong> Songs)
{
    /// <summary>(No stretch: every song is written over one of the game's own.)</summary>
    public int ImageSectors => RegionSectors == 0 ? RegionLba : RegionLba + RegionSectors + YearOfTheDragonSongs.PostgapSectors;
}

/// <summary>The user's other discs a Year of the Dragon game copies from at Create BIN (songs of Spyro the Dragon from its
/// USA disc, Spyro 2's from its USA disc). Set by the editor on the edits it builds; never saved.</summary>
public sealed record YotdOtherDiscs(string? Spyro1Image, string? Spyro2Image);

/// <summary>Year of the Dragon's level songs and songs from the other two games (Look › Music on the Year of the Dragon tab).
/// The game (USA Rev 1) plays a level's song from its song table at 0x80065348 (exe 0x55B48; 37 × [u32 first sector from
/// SPEECH.STR's start, u16 length, u16 XA channel], always file 1: 0x8004F9A8 keeps start, end = start + length and the
/// channel, the CD code sets the XA filter to file 1 and that channel and, once the drive is past end − 19, seeks back to the
/// start) through the level-to-song bytes at 0x8006580C (exe 0x5600C, one per level, read at 0x80053378, 0x80053DF8 and
/// 0x80054990 with the level number at 0x8006C66C). Both tables lie after the code the game checksums (0x80012021-0x80065034,
/// see <see cref="YearOfTheDragonExport"/>), so they can change without any balancing. SPEECH.STR is full, so songs of the
/// other games (both stream the same XA: stereo, 37.8 kHz, 4-bit, file 1) are copied byte for byte after the end of the disc
/// image, which grows (eight interleave positions, songs back to back in each, every song with its own channel), and play
/// from table entries no level and no code plays any more. The game's code starts 7 songs itself (the characters' themes in
/// the levels' sub-areas: 2, 9, 29, 35, and the jingles 0, 3 and 12), whose entries are always kept. The image stays within
/// a 74-minute CD-R. Brand-new songs (<see cref="NewSong"/>) are given the same way; being shorter than the game's, each is
/// written over the song whose entry it takes, so they never lengthen the disc and a game holds up to 30 different ones.</summary>
public static class YearOfTheDragonSongs
{
    public const uint SongTableAddress = 0x80065348, LevelSongsAddress = 0x8006580C, ChecksummedCodeEnd = 0x80065034;
    /// <summary>The first byte the game's code check covers (0x80012021-0x80065034; the level names below it are not checked).</summary>
    public const uint ChecksummedCodeStart = 0x80012021;
    public const int Songs = 37, Levels = 37, SpeechLba = 90000;
    /// <summary>The USA Rev 1 disc image's length in sectors (the new songs start after it).</summary>
    public const int ReleaseImageSectors = 282656;
    /// <summary>A 74-minute CD-R holds 333,000 sectors from 00:00:00; the image starts at 00:02:00.</summary>
    public const int MaxImageSectors = 333000 - 150;
    public const int TailSectors = 8 * 24, PostgapSectors = 150, LoopSlack = 12;
    private const int Positions = 8, FillerChannel = 255, Raw = 2352, ExeHeader = 0x800;
    private const uint LoadAddress = 0x80010000;

    /// <summary>The release's level songs (the byte table), for lists and plans without a disc.</summary>
    public static readonly IReadOnlyList<int> ReleaseLevelSongs =
        [4, 17, 26, 23, 8, 6, 9, 16, 24, 11, 30, 13, 28, 1, 14, 2, 7, 24, 31, 32, 36, 10, 22, 19, 35, 15, 24, 18, 20, 33, 21, 25, 34, 29, 5, 24, 27];

    /// <summary>Where each song of the table lies on the USA Rev 1 disc: its first sector from SPEECH.STR's start, its length in
    /// sectors of its channel, and the channel (measured; <see cref="Executable"/> checks the disc's table against it before a
    /// song is written over one of these).</summary>
    internal static readonly (int Start, int Sectors, int Channel)[] ReleaseSongPlaces =
    [
        (120778, 383, 8), (41592, 3691, 1), (64570, 3569, 7), (120583, 495, 7), (93122, 3457, 5), (120428, 2405, 4), (34571, 3735, 6), (99224, 3217, 3),
        (4, 4306, 4), (38809, 3705, 2), (1, 4851, 1), (93135, 3431, 9), (120454, 1312, 6), (64796, 3555, 6), (33069, 3909, 9), (119493, 3129, 2),
        (68449, 3553, 3), (34452, 3793, 5), (64451, 3574, 10), (64174, 3637, 4), (7, 4019, 7), (3, 4321, 3), (2, 4362, 2), (64341, 3622, 8),
        (6, 4100, 6), (5, 4133, 5), (34898, 3709, 3), (0, 5199, 0), (93317, 3272, 13), (32159, 3948, 8), (32806, 3921, 7), (96873, 3271, 0),
        (93236, 3399, 11), (93043, 3509, 1), (71120, 3513, 2), (93270, 3398, 12), (63743, 3674, 0),
    ];

    /// <summary>Songs the game's code starts itself (measured in the executable and all 37 level code overlays: the sub-area
    /// themes of Sheila (9), Sgt. Byrd (2), Bentley (35) and Agent 9 (29), and three short jingles (0, 3, 12)): their table
    /// entries are always kept as they are.</summary>
    public static readonly IReadOnlySet<int> PlayedByCode = new HashSet<int> { 0, 2, 3, 9, 12, 29, 35 };

    /// <summary>Executable offset of a RAM address.</summary>
    public static int Offset(uint address) => (int)(address - LoadAddress) + ExeHeader;

    /// <summary>A song of another game a Year of the Dragon level can play: one of Spyro the Dragon's tracks (0-47) or one of
    /// Spyro 2's songs (<see cref="MusicTrackCatalog.Spyro2TrackBase"/> + its number).</summary>
    public static bool IsOtherSong(int track) => track is >= 0 and < Spyro1Music.Tracks || MusicTrackCatalog.IsSpyro2(track) || NewSong.IsNew(track);

    /// <summary>A song's length in sectors of its channel (the release's: no disc needed).</summary>
    public static int SongSectors(int track) => NewSong.Of(track) is { } made ? NewSongMaker.Sectors(made) : MusicTrackCatalog.Spyro2SongOf(track) is { } s2 ? Spyro2Music.SlotSectors(s2) : Spyro1Music.Sectors(track);

    /// <summary>A song's name with its game ("Stone Hill (Spyro the Dragon)", "Glimmer (Spyro 2)").</summary>
    public static string SongName(int track) => NewSong.Of(track) is { } made ? made.Name : MusicTrackCatalog.Spyro2SongOf(track) is { } s2 ? $"{s2.Name} (Spyro 2)" : $"{Spyro1Music.Name(track)} (Spyro the Dragon)";

    /// <summary>"m:ss".</summary>
    public static string SongLength(int track) => CustomMusicSlots.Length(SongSectors(track));

    /// <summary>Year of the Dragon's own songs a level can be given (its 34 level songs, by their number in the song table).</summary>
    public static IReadOnlyList<YearOfTheDragonSong> OwnSongs => YearOfTheDragonDisc.LevelSongs;

    /// <summary>The name of song <paramref name="number"/> of Year of the Dragon's table.</summary>
    public static string OwnSongName(int number) => YearOfTheDragonDisc.LevelSongs.FirstOrDefault(s => s.Number == number)?.Name ?? number switch
    {
        0 or 3 or 12 => $"Jingle {number}",
        _ => $"Song {number}",
    };

    /// <summary>Where the edits' songs from the other games go (null: none chosen), or why they cannot.</summary>
    public static (YotdNewSongPlan? Plan, string? Problem) Plan(YotdEdits edits, int imageSectors = ReleaseImageSectors)
    {
        var wanted = YearOfTheDragonLevels.All.Select(l => (Level: l, Track: edits.LookOf(l.Index)?.OtherSong)).Where(p => p.Track != null).ToList();
        if (wanted.Count == 0) return (null, null);
        var tracks = wanted.GroupBy(p => p.Track!.Value).OrderBy(g => g.Key).ToList();
        if (tracks.FirstOrDefault(t => !IsOtherSong(t.Key)) is { } bad)
            return (null, $"{bad.First().Level.Name} is given song {bad.Key}, which is neither one of Spyro the Dragon's (0 to {Spyro1Music.Tracks - 1}) nor one of Spyro 2's.");
        // Song places: each table entry no level plays any more, unless the game's code plays it.
        var stillPlayed = YearOfTheDragonLevels.All.Where(l => edits.LookOf(l.Index)?.OtherSong == null).Select(l => SongOf(edits, l.Index)).ToHashSet();
        var free = Enumerable.Range(0, Songs).Where(n => !PlayedByCode.Contains(n) && !stillPlayed.Contains(n)).ToList();
        if (tracks.Count > free.Count)
            return (null, $"Year of the Dragon's song list has room for {free.Count} song{(free.Count == 1 ? "" : "s")} from the other games in this game (one for each of its songs no level plays any more: the songs of the levels you gave other music, except Sheila's, Sgt. Byrd's, Bentley's and Agent 9's themes, which their sub-areas still play, and the Sparx levels' song until all four play something else), and you chose {tracks.Count}: {string.Join(", ", tracks.Select(t => SongName(t.Key)))}. Let some levels share a song.");
        // Brand-new songs go over the songs whose places they take; the others after the disc's end.
        Dictionary<int, int> entry = [];
        int k = 0;
        foreach (var t in tracks.Where(t => !NewSong.IsNew(t.Key))) entry[t.Key] = free[k++];
        var left = free[k..];
        var over = NewSongInPlace.Entries(tracks.Select(t => t.Key).Where(NewSong.IsNew), left, e => ReleaseSongPlaces[e].Sectors, SongSectors);
        foreach (var t in tracks.Where(t => NewSong.IsNew(t.Key)))
        {
            if (over.TryGetValue(t.Key, out int taken)) { entry[t.Key] = taken; continue; }
            entry[t.Key] = left[0];
            left.RemoveAt(0);
        }
        // Interleave positions: the longest song first, each into the emptiest position.
        int[] fill = new int[Positions], count = new int[Positions];
        Dictionary<int, (int Position, int Offset, int Channel)> place = [];
        foreach (var t in tracks.Where(t => !over.ContainsKey(t.Key)).OrderByDescending(t => SongSectors(t.Key)).ThenBy(t => t.Key))
        {
            int p = Enumerable.Range(0, Positions).MinBy(i => fill[i]);
            place[t.Key] = (p, fill[p], p + Positions * (count[p] % 4));
            fill[p] += SongSectors(t.Key); count[p]++;
        }
        var songs = tracks.Select(t => over.TryGetValue(t.Key, out int e)
            ? new YotdNewSong(t.Key, e, ReleaseSongPlaces[e].Start % Positions, ReleaseSongPlaces[e].Channel, SpeechLba + ReleaseSongPlaces[e].Start,
                NewSongMaker.Sectors(NewSong.Of(t.Key)!, ReleaseSongPlaces[e].Sectors), [.. t.Select(p => p.Level.Index)]) { Over = true }
            : new YotdNewSong(t.Key, entry[t.Key], place[t.Key].Position, place[t.Key].Channel,
                imageSectors + place[t.Key].Position + Positions * place[t.Key].Offset, SongSectors(t.Key), [.. t.Select(p => p.Level.Index)])).ToList();
        var plan = new YotdNewSongPlan(imageSectors, place.Count == 0 ? 0 : Positions * fill.Max() + TailSectors, songs);
        if (plan.ImageSectors > MaxImageSectors)
            return (null, $"The songs from the other games would make the disc {Minutes(plan.ImageSectors)} long, more than a 74-minute CD-R holds ({Minutes(MaxImageSectors)}; Year of the Dragon itself is {Minutes(imageSectors)}, so about {Minutes(MaxImageSectors - imageSectors)} of songs fit, less when they are of very different lengths): choose fewer or shorter ones.");
        return (plan, null);
    }

    /// <summary>The disc an image of <paramref name="sectors"/> sectors needs, in minutes ("62:48").</summary>
    public static string Minutes(int sectors) => $"{sectors / 75 / 60}:{sectors / 75 % 60:00}";

    /// <summary>The Year of the Dragon song number level <paramref name="level"/> plays with the edits (its own, or another of
    /// the game's; for a song of another game, see <see cref="YotdLevelLook.OtherSong"/>).</summary>
    public static int SongOf(YotdEdits edits, int level) => edits.LookOf(level)?.Song ?? ReleaseLevelSongs[level];

    /// <summary>Gives the level Year of the Dragon's song <paramref name="number"/> (null or its own: back to the release's).
    /// Refused when the songs from the other games would then no longer have room (nothing changes then).</summary>
    public static void SetSong(YotdEdits edits, YearOfTheDragonLevel level, int? number)
    {
        if (number is { } n && n is < 0 or >= Songs) throw new InvalidDataException($"Year of the Dragon has songs 0 to {Songs - 1}; there is no song {n}.");
        var look = edits.Look(level);
        var (song, other) = (look.Song, look.OtherSong);
        look.Song = number == ReleaseLevelSongs[level.Index] ? null : number;
        look.OtherSong = null;
        if (Plan(edits).Problem is { } problem) { look.Song = song; look.OtherSong = other; edits.TidyLooks(); throw new InvalidDataException(problem); }
        edits.TidyLooks();
    }

    /// <summary>Gives the level a song of another game (<see cref="IsOtherSong"/>; null: back to its own). Refused when the
    /// game can't take it (<see cref="Plan"/>: no song place left, the disc too full); then nothing changes.</summary>
    public static void SetOtherSong(YotdEdits edits, YearOfTheDragonLevel level, int? track)
    {
        var look = edits.Look(level);
        if (track is null) { look.OtherSong = null; edits.TidyLooks(); return; }
        if (!IsOtherSong(track.Value)) throw new InvalidDataException($"There is no song {track} of Spyro the Dragon or Spyro 2.");
        var (song, other) = (look.Song, look.OtherSong);
        look.Song = null; look.OtherSong = track;
        if (Plan(edits).Problem is { } problem) { look.Song = song; look.OtherSong = other; edits.TidyLooks(); throw new InvalidDataException(problem); }
    }

    /// <summary>The executable with the edits' level songs and the plan's songs in the song table; the same array when nothing
    /// changes. Checks that the tables are the release's and that every byte written lies after the checksummed code.</summary>
    public static byte[] Executable(byte[] exe, YotdEdits edits, int imageSectors = ReleaseImageSectors)
    {
        int table = Offset(SongTableAddress), levels = Offset(LevelSongsAddress);
        if (exe.Length < levels + Levels) throw new InvalidDataException("The Year of the Dragon executable is too short.");
        if (!exe.AsSpan(levels, Levels).SequenceEqual(ReleaseLevelSongs.Select(b => (byte)b).ToArray()))
            throw new InvalidDataException("This Year of the Dragon executable's level songs differ from the USA Rev 1 release.");
        var (plan, problem) = Plan(edits, imageSectors);
        if (problem != null) throw new InvalidDataException(problem);
        bool any = plan != null || YearOfTheDragonLevels.All.Any(l => edits.LookOf(l.Index)?.Song is { } s && s != ReleaseLevelSongs[l.Index]);
        if (!any) return exe;
        if (SongTableAddress <= ChecksummedCodeEnd || LevelSongsAddress <= ChecksummedCodeEnd) throw new InvalidOperationException("The song tables must lie after the code the game checks.");
        byte[] result = (byte[])exe.Clone();
        foreach (var level in YearOfTheDragonLevels.All)
            if (edits.LookOf(level.Index)?.Song is { } s) result[levels + level.Index] = (byte)s;
        foreach (var song in plan?.Songs ?? [])
        {
            // (A brand-new song goes over the entry's own song: that must be where it was measured.)
            if (song.Over && (BinaryPrimitives.ReadInt32LittleEndian(exe.AsSpan(table + 8 * song.Entry)) != ReleaseSongPlaces[song.Entry].Start
                || BinaryPrimitives.ReadUInt16LittleEndian(exe.AsSpan(table + 8 * song.Entry + 6)) != ReleaseSongPlaces[song.Entry].Channel))
                throw new InvalidDataException("This Year of the Dragon executable's songs are not where the USA Rev 1 release keeps them.");
            if (song.Entry is < 0 or >= Songs || PlayedByCode.Contains(song.Entry) || song.TableSectors > ushort.MaxValue)
                throw new InvalidDataException("A song from another game does not fit Year of the Dragon's song table.");
            BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(table + 8 * song.Entry), song.StartSector);
            BinaryPrimitives.WriteUInt16LittleEndian(result.AsSpan(table + 8 * song.Entry + 4), (ushort)song.TableSectors);
            BinaryPrimitives.WriteUInt16LittleEndian(result.AsSpan(table + 8 * song.Entry + 6), (ushort)song.Channel);
            foreach (int level in song.Levels) result[levels + level] = (byte)song.Entry;
        }
        return result;
    }

    /// <summary>What writing the edits' songs would be refused with (empty: nothing).</summary>
    public static IReadOnlyList<string> Check(YearOfTheDragonDisc disc, YotdEdits edits)
    {
        List<string> problems = [];
        int image = ImageSectors(disc.ImagePath);
        try { _ = Executable(disc.Executable(), edits, image); }
        catch (InvalidDataException e) { problems.Add(e.Message); }
        if (Plan(edits, image).Plan is { } plan)
        {
            var games = NewSongGame.YearOfTheDragon | (Usable(edits.Discs?.Spyro1Image) ? NewSongGame.Spyro1 : 0) | (Usable(edits.Discs?.Spyro2Image) ? NewSongGame.Spyro2 : 0);
            foreach (var made in plan.Songs)
                if (NewSong.Of(made.Track) is { } song && NewSongDiscs.Missing(song, games) is { } missing)
                    problems.Add($"{YearOfTheDragonLevels.All[made.Levels[0]].Name}: {missing}");
            if (plan.Songs.FirstOrDefault(s => IsSpyro1(s.Track)) is { } s1 && !Usable(edits.Discs?.Spyro1Image))
                problems.Add($"{YearOfTheDragonLevels.All[s1.Levels[0]].Name} plays {SongName(s1.Track)}, copied from your Spyro the Dragon (USA) disc: open it on Spyro the Dragon's tab first.");
            if (plan.Songs.FirstOrDefault(s => MusicTrackCatalog.IsSpyro2(s.Track)) is { } s2 && !Usable(edits.Discs?.Spyro2Image))
                problems.Add($"{YearOfTheDragonLevels.All[s2.Levels[0]].Name} plays {SongName(s2.Track)}, copied from your Spyro 2: Ripto's Rage! (USA) disc: open it on the Spyro 2 tab first.");
        }
        return problems;
    }

    /// <summary>True for one of Spyro the Dragon's tracks.</summary>
    public static bool IsSpyro1(int track) => track is >= 0 and < Spyro1Music.Tracks;

    private static bool Usable(string? path) => !string.IsNullOrEmpty(path) && File.Exists(path);

    /// <summary>The image's length in sectors (new songs go after it).</summary>
    public static int ImageSectors(string image) => (int)(new FileInfo(image).Length / Raw);

    /// <summary>Writes the edits' songs into the image being built (a copy of the user's disc): the executable's tables over
    /// SCUS_944.67's own sectors (only sectors that change, Mode 2 Form 1 with fresh EDC/ECC), then the songs of the other
    /// games after the image's end. Returns the sectors written (0: no song edits).</summary>
    public static int Write(FileStream image, YearOfTheDragonDisc disc, YotdEdits edits, IReadOnlyList<YotdExportLevel>? levels = null)
    {
        int sectors = (int)(image.Length / Raw);
        // (A new homeworld ground's return places go into the same executable: YearOfTheDragonHomeworlds.)
        byte[] release = disc.Executable(), exe = YearOfTheDragonHomeworlds.Executable(Executable(release, edits, sectors), edits);
        // (A new ground's fall height under its deadly liquids too: YearOfTheDragonTerrainCompiler.FallHeights.)
        exe = YearOfTheDragonTerrainCompiler.FallHeights(exe, edits);
        if (levels != null)
            foreach (var level in levels)
            {
                int at = YearOfTheDragonMemory.BufferTableOffset + level.Level.Index;
                if (level.DrawingKiB <= exe[at]) continue;
                if (ReferenceEquals(exe, release)) exe = (byte[])release.Clone();
                exe[at] = level.DrawingKiB;
            }
        // (The extra homeworld's places in the tables last: they copy their sources' entries as written; YearOfTheDragonNewWorld.)
        // (The random levels' names before: the new places' names go after them.)
        exe = YearOfTheDragonNewWorld.WithLevelNames(exe, edits);
        if (edits.NewWorld is { IsEmpty: false } world) exe = YearOfTheDragonNewWorld.Executable(exe, world);
        int written = ReferenceEquals(exe, release) ? 0 : WriteExecutable(image, disc, release, exe);
        if (Plan(edits, sectors).Plan is { } plan)
        {
            if (plan.Songs.Any(s => IsSpyro1(s.Track)) && !Usable(edits.Discs?.Spyro1Image))
                throw new InvalidDataException("Songs of Spyro the Dragon are copied from your Spyro the Dragon (USA) disc: open it on Spyro the Dragon's tab first.");
            if (plan.Songs.Any(s => MusicTrackCatalog.IsSpyro2(s.Track)) && !Usable(edits.Discs?.Spyro2Image))
                throw new InvalidDataException("Songs of Spyro 2 are copied from your Spyro 2: Ripto's Rage! (USA) disc: open it on the Spyro 2 tab first.");
            written += Append(image, plan, edits.Discs?.Spyro1Image, edits.Discs?.Spyro2Image, plan.Songs.Any(s => NewSong.IsNew(s.Track))
                ? new NewSongDiscs(edits.Discs?.Spyro1Image, edits.Discs?.Spyro2Image, disc.ImagePath) : null);
        }
        return written;
    }

    /// <summary>Writes the edited executable over SCUS_944.67's sectors of the image (only sectors that change).</summary>
    private static int WriteExecutable(FileStream image, YearOfTheDragonDisc disc, byte[] release, byte[] exe)
    {
        const int user = 2048, userOffset = 24;
        image.Position = 0;
        var layout = Exporting.DiscImage.DetectLayout(image);
        var record = Exporting.DiscImage.FindRootFileRecord(image, layout, n => n.Equals(YearOfTheDragonDisc.BootName, StringComparison.OrdinalIgnoreCase));
        if (record.Size != release.Length) throw new InvalidDataException("The Year of the Dragon executable on the image is not the release's.");
        int written = 0;
        byte[] sector = new byte[Raw];
        for (int k = 0; k * user < exe.Length; k++)
        {
            int at = k * user, length = Math.Min(user, exe.Length - at);
            if (exe.AsSpan(at, length).SequenceEqual(release.AsSpan(at, length))) continue;
            // (Only the music tables, homeworld return places and fall heights change: every changed byte lies after the code the game checks.)
            for (int b = at; b < at + length; b++)
                if (exe[b] != release[b] && LoadAddress + (uint)(b - ExeHeader) is >= ChecksummedCodeStart and <= ChecksummedCodeEnd) throw new InvalidOperationException("A change reached the code the game checks.");
            image.Position = (long)(record.Lba + k) * Raw;
            image.ReadExactly(sector);
            if ((sector[18] & 0x20) != 0 || sector[15] != 2) throw new InvalidDataException("The Year of the Dragon executable's sectors are not laid out as the release's.");
            if (!sector.AsSpan(userOffset, length).SequenceEqual(release.AsSpan(at, length))) throw new InvalidDataException("The Year of the Dragon executable on the image differs from the release.");
            exe.AsSpan(at, length).CopyTo(sector.AsSpan(userOffset));
            UniversalDiscImage.Mode2Form1.Finish(sector);
            image.Position = (long)(record.Lba + k) * Raw;
            image.Write(sector);
            written++;
        }
        return written;
    }

    /// <summary>A song's sectors as they are copied (2,324 bytes each, Form 2 data without its EDC), from its own game's disc; a
    /// brand-new song as long as fits <paramref name="room"/> sectors (0: once through).</summary>
    public static byte[][] ReadSong(int track, string? spyro1Image, string? spyro2Image, NewSongDiscs? newSongs = null, int room = 0)
    {
        if (NewSong.Of(track) is { } made)
            return newSongs == null ? throw new InvalidDataException($"{made.Name} is made from the music on your own discs, and none was given.")
                : newSongs.Missing(made) is { } missing ? throw new InvalidDataException(missing) : NewSongMaker.Xa(made, newSongs, room);
        if (MusicTrackCatalog.Spyro2SongOf(track) is { } s2)
        {
            var disc = new Spyro2Disc(spyro2Image ?? throw new InvalidDataException($"{SongName(track)} is copied from your Spyro 2 disc: open it on the Spyro 2 tab first."));
            return Spyro2Music.SongSectors(disc, s2);
        }
        return Spyro1Music.Read(spyro1Image ?? throw new InvalidDataException($"{SongName(track)} is copied from your Spyro the Dragon disc: open it on Spyro the Dragon's tab first."), track);
    }

    /// <summary>Writes the songs after the end of the image being built (its length must be the plan's start), copied from the
    /// user's discs, then the gap, and gives the ISO volume its new size. Brand-new songs are made with
    /// <paramref name="newSongs"/>'s discs; those written over the game's own songs go first. Returns the sectors written.</summary>
    public static int Append(FileStream image, YotdNewSongPlan plan, string? spyro1Image, string? spyro2Image, NewSongDiscs? newSongs = null)
    {
        if (image.Length != (long)plan.RegionLba * Raw) throw new InvalidDataException("The Year of the Dragon image is not the size its songs from the other games were planned for.");
        int written = 0;
        foreach (var song in plan.Songs.Where(s => s.Over)) written += NewSongInPlace.Write(image, song.Lba, song.Channel, ReadSong(song.Track, spyro1Image, spyro2Image, newSongs, song.Sectors), SongName(song.Track));
        if (plan.RegionSectors == 0) return written;
        var sectors = plan.Songs.Where(s => !s.Over).ToDictionary(s => s.Track, s =>
        {
            var read = ReadSong(s.Track, spyro1Image, spyro2Image, newSongs);
            if (read.Length != s.Sectors) throw new InvalidDataException($"{SongName(s.Track)} on your disc differs from the release's.");
            return read;
        });
        var owner = new (YotdNewSong? Song, int Index)[plan.RegionSectors];
        foreach (var song in plan.Songs.Where(s => !s.Over))
            for (int i = 0; i < song.Sectors; i++) owner[song.Lba - plan.RegionLba + Positions * i] = (song, i);
        byte[] raw = new byte[Raw];
        image.Position = (long)plan.RegionLba * Raw;
        for (int j = 0; j < plan.RegionSectors; j++)
        {
            var (song, index) = owner[j];
            Sector(raw, plan.RegionLba + j, [1, (byte)(song?.Channel ?? FillerChannel), 0x64, 0x01], song == null ? null : sectors[song.Track][index]);
            image.Write(raw);
        }
        for (int j = 0; j < PostgapSectors; j++)
        {
            Sector(raw, plan.RegionLba + plan.RegionSectors + j, [0, 0, 0x20, 0], null);
            image.Write(raw);
        }
        // The ISO volume's size (primary volume descriptor, sector 16).
        image.Position = 16L * Raw;
        image.ReadExactly(raw);
        if (raw[24] != 1 || System.Text.Encoding.ASCII.GetString(raw, 25, 5) != "CD001") throw new InvalidDataException("The Year of the Dragon image has no ISO volume descriptor where it should.");
        BinaryPrimitives.WriteInt32LittleEndian(raw.AsSpan(24 + 80), plan.ImageSectors);
        BinaryPrimitives.WriteInt32BigEndian(raw.AsSpan(24 + 84), plan.ImageSectors);
        UniversalDiscImage.Mode2Form1.Finish(raw);
        image.Position = 16L * Raw;
        image.Write(raw);
        return written + plan.RegionSectors + PostgapSectors + 1;
    }

    /// <summary>A raw Mode 2 Form 2 sector: sync, its address, the subheader twice, the data (silence when null), EDC.</summary>
    private static void Sector(byte[] raw, int lba, byte[] subheader, byte[]? data)
    {
        Array.Clear(raw);
        for (int k = 1; k < 11; k++) raw[k] = 0xFF;
        int abs = lba + 150;
        raw[12] = Bcd(abs / 75 / 60); raw[13] = Bcd(abs / 75 % 60); raw[14] = Bcd(abs % 75); raw[15] = 2;
        subheader.CopyTo(raw, 16); subheader.CopyTo(raw, 20);
        data?.CopyTo(raw, 24);
        BinaryPrimitives.WriteUInt32LittleEndian(raw.AsSpan(24 + XaAudio.SectorDataBytes), XaAudio.Form2Edc(raw));
    }

    private static byte Bcd(int v) => (byte)(((v / 10) << 4) | (v % 10));
}
