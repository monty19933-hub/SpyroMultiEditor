using System.Buffers.Binary;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>A song on the Spyro 2 disc: its number in the executable's song table, a name (the levels that play it, or
/// where else the game plays it), where it lies in SPEECH.STR (first sector from the file's start, its length in
/// sectors of the interleaved file, its XA channel), its length in seconds, and the levels that play it as their own
/// song in the release.</summary>
public sealed record Spyro2Song(int Number, string Name, int StartSector, int Sectors, int Channel, double Seconds, IReadOnlyList<int> Levels)
{
    public override string ToString() => $"{Name} (song {Number}, {Seconds:0} s)";
}

/// <summary>Spyro 2: Ripto's Rage! (USA) music. The music is XA audio in SPEECH.STR (sector 90,000, file number 1, nine
/// channels 0-8, stereo 37.8 kHz, interleaved one sector in eight). The executable keeps:
/// <list type="bullet">
/// <item>the song table at 0x80064DE4 (file offset 0x555E4): 38 songs of 8 bytes, [first sector from SPEECH.STR's
/// start (32 bits), length in sectors (16 bits), XA channel (16 bits)]; then two unused entries;</item>
/// <item>the level songs at 0x80060140 (file offset 0x50940): one byte per level (WAD order), the song the level
/// plays. Read when a level starts (0x8001745C, 0x8001A0C8, 0x8001A5B8, 0x8001ACB8) and by the level overlays that
/// switch back to the level's song after one of their own (Idol Springs, Colossus, Skelos Badlands, Breeze Harbor,
/// Magma Cone, Fracture Hills, Cloud Temples).</item>
/// </list>
/// Starting a song (0x80012C1C, with SPEECH.STR's sector 90,000 kept at 0x80066D44 added) stores the request
/// [start, current, end, channel] at 0x80068334; the music code copies it to 0x80068320, sets the drive's XA filter
/// (CdlSetfilter, 0x8001322C: file 1, the song's channel), seeks to the start and plays to the end, then loops.
/// So a level plays another song when its byte names that song; nothing else changes. The title screen plays song 1
/// (Glimmer's), from its own code.</summary>
public static class Spyro2Music
{
    public const uint SongTableAddress = 0x80064DE4, LevelSongsAddress = 0x80060140, SpeechSectorAddress = 0x80066D44;
    public const int Songs = 38, SpeechLba = 90000;
    /// <summary>Seconds per sector of the interleaved file: each channel gets one sector in eight, and a stereo 37.8 kHz
    /// XA sector holds 2,016 samples.</summary>
    public const double SecondsPerSector = 2016.0 / 37800 / 8;

    /// <summary>Songs the release plays in a level besides the level's own (from the level overlays' code), and the one
    /// the game never plays.</summary>
    private static readonly IReadOnlyDictionary<int, string> Others = new Dictionary<int, string>
    {
        [3] = "Idol Springs (its second song)",
        [5] = "Colossus (its second song)",
        [13] = "Skelos Badlands (its second song)",
        [14] = "Skelos Badlands (its third song)",
        [15] = "Skelos Badlands (its fourth song)",
        [17] = "Song 17 (not played in the release)",
        [19] = "Breeze Harbor (its second song)",
        [25] = "Magma Cone (its second song)",
        [26] = "Fracture Hills (its second song)",
        [32] = "Cloud Temples (its second song)",
    };

    /// <summary>The release's level songs (the byte table), for lists without a disc; <see cref="Read"/> checks a
    /// disc against it.</summary>
    public static readonly IReadOnlyList<int> ReleaseLevelSongs = [0, 1, 2, 4, 6, 7, 8, 9, 10, 11, 12, 16, 18, 20, 21, 22, 23, 24, 2, 27, 28, 29, 30, 31, 33, 34, 35, 36, 37];

    /// <summary>The release's song table: (first sector, sectors, channel) per song.</summary>
    internal static readonly (int Start, int Sectors, int Channel)[] ReleaseTable =
    [
        (0, 22968, 0), (1, 30448, 1), (2, 32344, 2), (3, 2688, 3), (4, 32984, 4), (5, 17968, 5), (6, 28680, 6), (7, 24528, 7),
        (2699, 24432, 8), (17981, 19008, 3), (22976, 18776, 5), (24543, 22872, 0), (27139, 21608, 7), (28694, 5056, 8),
        (30457, 6888, 6), (32354, 3704, 1), (32996, 30704, 2), (33758, 11824, 4), (36066, 28576, 8), (36997, 26136, 1),
        (37353, 33840, 3), (41760, 22368, 6), (45590, 30552, 5), (47423, 35600, 4), (48755, 31288, 0), (63141, 11520, 7),
        (63708, 1456, 1), (64136, 20824, 2), (64650, 25104, 6), (65172, 22880, 8), (71201, 34008, 1), (74669, 28168, 3),
        (76150, 17880, 7), (80051, 26384, 5), (83031, 33768, 0), (84968, 32552, 4), (88060, 34288, 2), (89762, 19888, 8),
    ];

    private static int Offset(uint address) => Spyro2Names.Offset(address);

    /// <summary>SPEECH.STR's XA file number, and the coding byte of its music (stereo, 37.8 kHz, 4-bit).</summary>
    public const int FileNumber = 1, StereoCoding = 0x01;

    /// <summary>How many sectors of its own channel a song has (the game plays one sector in eight of the file from its
    /// start to its end).</summary>
    public static int SlotSectors(Spyro2Song song) => song.Sectors / 8;

    /// <summary>A song's XA sectors as the game plays them, from the user's disc: the data of every eighth sector from its
    /// start (2,324 bytes each, Mode 2 Form 2 without the EDC), checked to be the song's (file 1, its channel, stereo
    /// audio). Nothing is written to the disc.</summary>
    public static byte[][] SongSectors(Spyro2Disc disc, Spyro2Song song) => SongPart(disc, song, 0, SlotSectors(song));

    /// <summary>Sectors <paramref name="first"/> onwards of a song (as many of <paramref name="wanted"/> as it has).</summary>
    public static byte[][] SongPart(Spyro2Disc disc, Spyro2Song song, int first, int wanted)
    {
        const int raw = 2352, data = 2324;
        int count = Math.Clamp(SlotSectors(song) - first, 0, wanted);
        using var fs = File.OpenRead(disc.ImagePath);
        byte[] sector = new byte[raw];
        var result = new byte[count][];
        for (int i = 0; i < count; i++)
        {
            long at = (long)(SpeechLba + song.StartSector + 8 * (first + i)) * raw;
            if (at + raw > fs.Length) throw new InvalidDataException($"{song.Name}'s music is missing from this Spyro 2 disc image (it is too short).");
            fs.Position = at;
            fs.ReadExactly(sector);
            if (sector[16] != FileNumber || sector[17] != song.Channel || (sector[18] & 0x04) == 0 || sector[19] != StereoCoding)
                throw new InvalidDataException($"{song.Name}'s music is not where Spyro 2: Ripto's Rage! (USA) keeps it on this disc.");
            result[i] = sector.AsSpan(24, data).ToArray();
        }
        return result;
    }

    /// <summary>The songs as the release has them (no disc needed).</summary>
    public static IReadOnlyList<Spyro2Song> All { get; } = Build(ReleaseTable, ReleaseLevelSongs);

    private static List<Spyro2Song> Build((int Start, int Sectors, int Channel)[] table, IReadOnlyList<int> levelSongs)
    {
        List<Spyro2Song> songs = [];
        for (int n = 0; n < table.Length; n++)
        {
            var levels = Enumerable.Range(0, levelSongs.Count).Where(l => levelSongs[l] == n).ToList();
            string name = levels.Count > 0 ? string.Join(" and ", levels.Select(l => Spyro2Levels.All[l].Name)) : Others.GetValueOrDefault(n, $"Song {n}");
            songs.Add(new(n, name, table[n].Start, table[n].Sectors, table[n].Channel, table[n].Sectors * SecondsPerSector, levels));
        }
        return songs;
    }

    /// <summary>The song table and level songs of an executable; throws when the song table differs from the release
    /// (the songs' places on the disc are the release's).</summary>
    public static (IReadOnlyList<Spyro2Song> Songs, IReadOnlyList<int> LevelSongs) Read(byte[] exe)
    {
        if (exe.Length < Offset(SongTableAddress) + 8 * Songs) throw new InvalidDataException("The Spyro 2 executable is too short.");
        for (int n = 0; n < Songs; n++)
        {
            int at = Offset(SongTableAddress) + 8 * n;
            var entry = (BinaryPrimitives.ReadInt32LittleEndian(exe.AsSpan(at)), (int)BinaryPrimitives.ReadUInt16LittleEndian(exe.AsSpan(at + 4)), (int)BinaryPrimitives.ReadUInt16LittleEndian(exe.AsSpan(at + 6)));
            if (entry != ReleaseTable[n]) throw new InvalidDataException("This Spyro 2 executable's song table differs from the USA release.");
        }
        if (BinaryPrimitives.ReadUInt32LittleEndian(exe.AsSpan(Offset(SpeechSectorAddress))) != SpeechLba) throw new InvalidDataException("This Spyro 2 executable does not play music from where the USA release keeps it.");
        return (All, LevelSongs(exe));
    }

    /// <summary>The song each level plays (the byte table at 0x80060140).</summary>
    public static IReadOnlyList<int> LevelSongs(byte[] exe) => [.. exe.AsSpan(Offset(LevelSongsAddress), Spyro2Levels.Count).ToArray().Select(b => (int)b)];

    /// <summary>Why a level cannot play song <paramref name="song"/>; null when it can.</summary>
    public static string? Problem(int song) =>
        song is >= 0 and < Songs ? null : $"Spyro 2 has songs 0 to {Songs - 1}; there is no song {song}.";

    /// <summary>The executable with the given level songs (null keeps a level's song); unchanged when nothing changes.</summary>
    public static byte[] Write(byte[] exe, IReadOnlyList<int?> songs)
    {
        if (songs.Count != Spyro2Levels.Count) throw new ArgumentException($"Give {Spyro2Levels.Count} songs.", nameof(songs));
        _ = Read(exe);
        var current = LevelSongs(exe);
        if (songs.Select((s, i) => s ?? current[i]).SequenceEqual(current)) return exe;
        byte[] result = (byte[])exe.Clone();
        for (int i = 0; i < songs.Count; i++)
        {
            if (songs[i] is not { } song) continue;
            if (Problem(song) is { } problem) throw new InvalidDataException($"{Spyro2Levels.All[i].Name}: {problem}");
            result[Offset(LevelSongsAddress) + i] = (byte)song;
        }
        return result;
    }
}
