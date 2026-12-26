using System.Buffers.Binary;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Music.NewSongs;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>A song of Spyro the Dragon in a Spyro 2 game: its track, the song-table entry it plays from, where it lies on
/// the disc (its first sector, the interleave position and XA channel it has there) and the levels that play it.</summary>
public sealed record Spyro2NewSong(int Track, int Entry, int Position, int Channel, int Lba, int Sectors, IReadOnlyList<int> Levels)
{
    /// <summary>A brand-new song written over its entry's own song in SPEECH.STR (<see cref="NewSongInPlace"/>), not after the
    /// disc's end.</summary>
    public bool Over { get; init; }
    /// <summary>The song table's first sector, from SPEECH.STR's start.</summary>
    public int StartSector => Lba - Spyro2Music.SpeechLba;
    /// <summary>The song table's length: the song's sectors of the interleaved stretch, and enough after its last for the
    /// game to loop just after it (it seeks back to the start once the drive is past end − 19).</summary>
    public int TableSectors => 8 * Sectors + Spyro2SongsFromSpyro1.LoopSlack;
}

/// <summary>Where Create BIN puts a game's songs from Spyro the Dragon: a stretch of disc after the image's end
/// (<see cref="RegionLba"/>, <see cref="RegionSectors"/> long, then a 150-sector gap).</summary>
public sealed record Spyro2NewSongPlan(int RegionLba, int RegionSectors, IReadOnlyList<Spyro2NewSong> Songs)
{
    /// <summary>(No stretch: every song is written over one of the game's own.)</summary>
    public int ImageSectors => RegionSectors == 0 ? RegionLba : RegionLba + RegionSectors + Spyro2SongsFromSpyro1.PostgapSectors;
}

/// <summary>Spyro the Dragon's songs in Spyro 2: Ripto's Rage!. Spyro 2 plays a level's song from its song table
/// (<see cref="Spyro2Music"/>: [first sector from SPEECH.STR's start, length, XA channel], always file 1) and reads the
/// drive's position until it is past end − 19, then seeks back to the start. SPEECH.STR is full (its music, then the
/// game's speech, every interleave position used to its end), and the only song nobody hears (17) lasts 1:19. So the
/// songs go after the end of the disc image, which grows (the drive reads any sector of the track; the ISO volume's size
/// is updated): eight interleave positions, each holding songs back to back, every song with its own channel among the
/// ones that play at the same time (file 1, as the game's filter asks). The table entry a song plays from is one no
/// level and no code plays any more: song 17, or the release song of a level that now plays something else (the songs
/// the game's code starts itself, the title's and the levels' second songs, are kept). The image stays within a
/// 74-minute CD-R. Brand-new songs (<see cref="NewSong"/>) are given the same way; being shorter, each is written over the song
/// whose entry it takes, so with every level given one the game holds 28 different ones: 27 over the levels' own songs, and one
/// after the disc's end through song 17's entry.</summary>
public static class Spyro2SongsFromSpyro1
{
    /// <summary>The USA disc image's length in sectors (the new songs start after it).</summary>
    public const int ReleaseImageSectors = 240379;
    /// <summary>A 74-minute CD-R holds 333,000 sectors from 00:00:00; the image starts at 00:02:00.</summary>
    public const int MaxImageSectors = 333000 - 150;
    public const int TailSectors = 8 * 24, PostgapSectors = 150, LoopSlack = 12, NeverPlayed = 17, NewSongRoomAfterEnd = 3000;
    private const int Positions = 8, FillerChannel = 255, Raw = 2352;

    /// <summary>Songs the game's code starts itself (the title screen's, the levels' second songs): their entries stay.</summary>
    public static readonly IReadOnlySet<int> PlayedByCode = new HashSet<int> { 1, 3, 5, 13, 14, 15, 19, 25, 26, 32 };

    /// <summary>A song from another game a Spyro 2 level can play: one of Spyro the Dragon's tracks (0-47) or one of Spyro:
    /// Year of the Dragon's level songs (its track number, <see cref="YearOfTheDragonDisc.LevelSongs"/>: both games stream
    /// the same XA, so its sectors are copied as they are, from the user's Year of the Dragon disc).</summary>
    public static bool IsSong(int track) => track is >= 0 and < Spyro1Music.Tracks || YearOfTheDragonDisc.SongOf(track) != null || NewSong.IsNew(track);

    /// <summary>True for one of Year of the Dragon's songs.</summary>
    public static bool IsYotd(int track) => YearOfTheDragonDisc.SongOf(track) != null;

    /// <summary>A song's length in sectors of its channel (the release's: no disc needed).</summary>
    public static int SongSectors(int track) => NewSong.Of(track) is { } made ? NewSongMaker.Sectors(made) : YearOfTheDragonDisc.SongOf(track) is { } y ? y.Sectors : Spyro1Music.Sectors(track);

    /// <summary>A song's name with its game ("Stone Hill (Spyro the Dragon)", "Sunny Villa (Year of the Dragon)").</summary>
    public static string SongName(int track) => NewSong.Of(track) is { } made ? made.Name : YearOfTheDragonDisc.SongOf(track) is { } y ? $"{y.Name} (Year of the Dragon)" : $"{Spyro1Music.Name(track)} (Spyro the Dragon)";

    /// <summary>"m:ss".</summary>
    public static string SongLength(int track) => CustomMusicSlots.Length(SongSectors(track));

    /// <summary>The disc an image of <paramref name="sectors"/> sectors needs, in minutes ("53:25").</summary>
    public static string Minutes(int sectors) => $"{sectors / 75 / 60}:{sectors / 75 % 60:00}";

    /// <summary>Where the edits' songs from Spyro the Dragon go (null: none chosen), or why they cannot.</summary>
    public static (Spyro2NewSongPlan? Plan, string? Problem) Plan(Spyro2Edits edits, int imageSectors = ReleaseImageSectors)
    {
        var wanted = Spyro2Levels.All.Select(l => (Level: l, Track: Spyro2LookEditing.Spyro1SongOf(edits, l))).Where(p => p.Track != null).ToList();
        if (wanted.Count == 0) return (null, null);
        var tracks = wanted.GroupBy(p => p.Track!.Value).OrderBy(g => g.Key).ToList();
        if (tracks.FirstOrDefault(t => !IsSong(t.Key)) is { } bad)
            return (null, $"{bad.First().Level.Name} is given Spyro the Dragon's track {bad.Key}, which the game does not have (0 to {Spyro1Music.Tracks - 1}, or one of Year of the Dragon's songs).");
        // Song places: 17 (never played) and each release level song no level plays any more, unless the game's code plays it.
        var stillPlayed = Spyro2Levels.All.Where(l => Spyro2LookEditing.Spyro1SongOf(edits, l) == null).Select(l => Spyro2LookEditing.SongOf(edits, l)).ToHashSet();
        var free = Spyro2Music.ReleaseLevelSongs.Where(n => !PlayedByCode.Contains(n) && !stillPlayed.Contains(n)).Append(NeverPlayed).Distinct().Order().ToList();
        if (tracks.Count > free.Count)
            return (null, $"Spyro 2's song list has room for {free.Count} song{(free.Count == 1 ? "" : "s")} from the other games in this game (its unused song 17 and the songs of the levels you gave other music), and you chose {tracks.Count}: {string.Join(", ", tracks.Select(t => SongName(t.Key)))}. Let some levels share a song.");
        // Brand-new songs go over the songs whose places they take; the others after the disc's end.
        Dictionary<int, int> entry = [];
        int k = 0;
        foreach (var t in tracks.Where(t => !NewSong.IsNew(t.Key))) entry[t.Key] = free[k++];
        var left = free[k..];
        var over = NewSongInPlace.Entries(tracks.Select(t => t.Key).Where(NewSong.IsNew), left, e => e == NeverPlayed ? 0 : Spyro2Music.SlotSectors(Spyro2Music.All[e]), SongSectors);
        foreach (var t in tracks.Where(t => NewSong.IsNew(t.Key)))
        {
            if (over.TryGetValue(t.Key, out int taken)) { entry[t.Key] = taken; continue; }
            entry[t.Key] = left[0];
            left.RemoveAt(0);
        }
        // A brand-new song after the disc's end goes round as often as one over the game's own songs does, unless the disc gets too full.
        var plan = Lay(NewSongRoomAfterEnd);
        if (plan.ImageSectors > MaxImageSectors) plan = Lay(0);
        if (plan.ImageSectors > MaxImageSectors)
            return (null, $"The songs from the other games would make the disc {Minutes(plan.ImageSectors)} long, more than a 74-minute CD-R holds ({Minutes(MaxImageSectors)} after the game's own {Minutes(imageSectors)}): choose fewer or shorter ones.");
        return (plan, null);

        Spyro2NewSongPlan Lay(int room)
        {
            int Sectors(int track) => NewSong.Of(track) is { } made ? NewSongMaker.Sectors(made, room) : SongSectors(track);
            // Interleave positions: the longest song first, each into the emptiest position.
            int[] fill = new int[Positions], count = new int[Positions];
            Dictionary<int, (int Position, int Offset, int Channel)> place = [];
            foreach (var t in tracks.Where(t => !over.ContainsKey(t.Key)).OrderByDescending(t => Sectors(t.Key)).ThenBy(t => t.Key))
            {
                int p = Enumerable.Range(0, Positions).MinBy(i => fill[i]);
                place[t.Key] = (p, fill[p], p + Positions * (count[p] % 4));
                fill[p] += Sectors(t.Key); count[p]++;
            }
            var songs = tracks.Select(t => over.TryGetValue(t.Key, out int e)
                ? new Spyro2NewSong(t.Key, e, Spyro2Music.All[e].StartSector % Positions, Spyro2Music.All[e].Channel, Spyro2Music.SpeechLba + Spyro2Music.All[e].StartSector,
                    NewSongMaker.Sectors(NewSong.Of(t.Key)!, Spyro2Music.SlotSectors(Spyro2Music.All[e])), [.. t.Select(p => p.Level.Index)]) { Over = true }
                : new Spyro2NewSong(t.Key, entry[t.Key], place[t.Key].Position, place[t.Key].Channel,
                    imageSectors + place[t.Key].Position + Positions * place[t.Key].Offset, Sectors(t.Key), [.. t.Select(p => p.Level.Index)])).ToList();
            return new(imageSectors, place.Count == 0 ? 0 : Positions * fill.Max() + TailSectors, songs);
        }
    }

    /// <summary>The executable with the plan's songs in the song table and the levels playing them.</summary>
    public static byte[] WriteTable(byte[] exe, Spyro2NewSongPlan plan)
    {
        byte[] result = (byte[])exe.Clone();
        int table = Spyro2Names.Offset(Spyro2Music.SongTableAddress), levels = Spyro2Names.Offset(Spyro2Music.LevelSongsAddress);
        foreach (var song in plan.Songs)
        {
            if (song.Entry is < 0 or >= Spyro2Music.Songs || song.TableSectors > ushort.MaxValue) throw new InvalidDataException("A song from Spyro the Dragon does not fit Spyro 2's song table.");
            BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(table + 8 * song.Entry), song.StartSector);
            BinaryPrimitives.WriteUInt16LittleEndian(result.AsSpan(table + 8 * song.Entry + 4), (ushort)song.TableSectors);
            BinaryPrimitives.WriteUInt16LittleEndian(result.AsSpan(table + 8 * song.Entry + 6), (ushort)song.Channel);
            foreach (int level in song.Levels) result[levels + level] = (byte)song.Entry;
        }
        return result;
    }

    /// <summary>Writes the songs after the end of the image being built (its length must be the plan's start), copied from
    /// the user's Spyro the Dragon (USA) disc (and Year of the Dragon's from <paramref name="yotdImage"/>), then the gap,
    /// and gives the ISO volume its new size. Brand-new songs are made with <paramref name="newSongs"/>'s discs; those written
    /// over the game's own songs go first. Returns the sectors written.</summary>
    public static int Append(FileStream image, Spyro2NewSongPlan plan, string usaImage, string? yotdImage = null, NewSongDiscs? newSongs = null)
    {
        if (image.Length != (long)plan.RegionLba * Raw) throw new InvalidDataException("The Spyro 2 image is not the size its songs from the other games were planned for.");
        YearOfTheDragonDisc? yotd = null;
        byte[][] Read(Spyro2NewSong s)
        {
            if (NewSong.Of(s.Track) is { } made)
                return newSongs == null ? throw new InvalidDataException($"{made.Name} is made from the music on your own discs, and none was given.")
                    : newSongs.Missing(made) is { } missing ? throw new InvalidDataException(missing) : NewSongMaker.Xa(made, newSongs, s.Sectors);
            if (YearOfTheDragonDisc.SongOf(s.Track) is not { } y) return Spyro1Music.Read(usaImage, s.Track);
            yotd ??= new YearOfTheDragonDisc(yotdImage ?? throw new InvalidDataException($"{SongName(s.Track)} is copied from your Spyro: Year of the Dragon disc: choose it first."));
            var read = yotd.Song(y.Number, y.Name);
            if (read.Length != s.Sectors) throw new InvalidDataException($"{SongName(s.Track)} on this Year of the Dragon disc differs from the USA Rev 1 release's.");
            return read;
        }
        int written = 0;
        foreach (var song in plan.Songs.Where(s => s.Over)) written += NewSongInPlace.Write(image, song.Lba, song.Channel, Read(song), SongName(song.Track));
        if (plan.RegionSectors == 0) return written;
        var sectors = plan.Songs.Where(s => !s.Over).ToDictionary(s => s.Track, Read);
        // Which song sits on each sector of the stretch.
        var owner = new (Spyro2NewSong? Song, int Index)[plan.RegionSectors];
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
        if (raw[24] != 1 || System.Text.Encoding.ASCII.GetString(raw, 25, 5) != "CD001") throw new InvalidDataException("The Spyro 2 image has no ISO volume descriptor where it should.");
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
