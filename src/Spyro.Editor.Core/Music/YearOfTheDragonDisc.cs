using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Workspace;

namespace Spyro.Editor.Core.Music;

/// <summary>A level song of Spyro: Year of the Dragon, by its level's index in the game's WAD order (Lost Fleet 20).</summary>
public sealed record YearOfTheDragonSong(int TrackId, string Name, int LevelIndex)
{
    /// <summary>Its number in the game's song table (0-36).</summary>
    public int Number { get; init; } = -1;
    /// <summary>Its length in sectors of its channel on the USA Rev 1 disc (lists and plans need no disc).</summary>
    public int Sectors { get; init; }
}

/// <summary>Read-only access to the user's Spyro: Year of the Dragon (USA, Rev 1) disc (SCUS-94467) for its music.
/// The game streams its music as XA in SPEECH.STR, the same format as Spyro the Dragon's (stereo, 37.8 kHz, 4-bit):
/// eight interleaved channels, each holding several songs back to back. The executable lists the 37 songs (start
/// sector in the file and a loop position) at 0x55B48 and, per level, its song at 0x5600C. A song is its start
/// sector's channel, every eighth sector from there, until the channel breaks off. Nothing is written to the disc.</summary>
public sealed class YearOfTheDragonDisc
{
    public const string BootName = "SCUS_944.67";
    public const int SongTableOffset = 0x55B48, LevelSongOffset = 0x5600C, Songs = 37, Levels = 37;
    /// <summary>SHA-256 of the two tables (37 eight-byte songs, then 37 level bytes) in the Rev 1 executable.</summary>
    public const string TablesSha256 = "2e237c6ab654c11364ccdf370ba009951bc996ff2407b35a4e0f02d27aa9818f";
    public static readonly YearOfTheDragonSong LostFleet = new(101, "Lost Fleet", 20) { Number = 36, Sectors = 3674 };

    /// <summary>Year of the Dragon's songs are tracks <see cref="TrackBase"/> + their number in the game's song table (Lost
    /// Fleet's stays track 101, as it was before the others came in).</summary>
    public const int TrackBase = 300;

    /// <summary>Every song a level of Year of the Dragon plays (34 of the table's 37: songs 0, 3 and 12 are short jingles no
    /// level plays), named by the first level that plays it, its length measured on the USA Rev 1 disc. Lost Fleet's first
    /// (track 101), then the others by their level.</summary>
    public static IReadOnlyList<YearOfTheDragonSong> LevelSongs { get; } =
    [
        LostFleet,
        .. new (int Number, int Level, string Name, int Sectors)[]
        {
            (4, 0, "Sunrise Spring", 3457), (17, 1, "Sunny Villa", 3793), (26, 2, "Cloud Spires", 3709), (23, 3, "Molten Crater", 3622),
            (8, 4, "Seashell Shore", 4306), (6, 5, "Mushroom Speedway", 3735), (9, 6, "Sheila's Alp", 3705), (16, 7, "Buzz's Dungeon", 3553),
            (24, 8, "Crawdad Farm (Sparx's levels)", 4100), (11, 9, "Midday Garden", 3431), (30, 10, "Icy Peak", 3921), (13, 11, "Enchanted Towers", 3555),
            (28, 12, "Spooky Swamp", 3272), (1, 13, "Bamboo Terrace", 3691), (14, 14, "Country Speedway", 3909), (2, 15, "Sgt. Byrd's Base", 3569),
            (7, 16, "Spike's Arena", 3217), (31, 18, "Evening Lake", 3271), (32, 19, "Frozen Altars", 3399), (10, 21, "Fireworks Factory", 4851),
            (22, 22, "Charmed Ridge", 4362), (19, 23, "Honey Speedway", 3637), (35, 24, "Bentley's Outpost", 3398), (15, 25, "Scorch's Pit", 3129),
            (18, 27, "Midnight Mountain", 3574), (20, 28, "Crystal Islands", 4019), (33, 29, "Desert Ruins", 3509), (21, 30, "Haunted Tomb", 4321),
            (25, 31, "Dino Mines", 4133), (34, 32, "Harbor Speedway", 3513), (29, 33, "Agent 9's Lab", 3948), (5, 34, "Sorceress's Lair", 2405),
            (27, 36, "Super Bonus Round", 5199),
        }.Select(s => new YearOfTheDragonSong(TrackBase + s.Number, s.Name, s.Level) { Number = s.Number, Sectors = s.Sectors }),
    ];

    /// <summary>The song of a track (null: not one of Year of the Dragon's).</summary>
    public static YearOfTheDragonSong? SongOf(int trackId) => LevelSongs.FirstOrDefault(s => s.TrackId == trackId);

    private const int Channels = 8, StereoCoding = 0x01, AudioBit = 0x04;
    private readonly DiscLayout _layout;
    private readonly (int Lba, int Size) _speech;
    private readonly byte[] _songs, _levels;
    private readonly Dictionary<string, (int Lba, int Size)> _files;

    public YearOfTheDragonDisc(string imagePath)
    {
        ImagePath = imagePath;
        using var fs = File.OpenRead(imagePath);
        _layout = DiscImage.DetectLayout(fs);
        if (_layout.SectorSize != 2352) throw new InvalidDataException("The Spyro: Year of the Dragon disc must be a raw MODE2/2352 image (.bin/.cue).");
        var files = _files = new Dictionary<string, (int Lba, int Size)>(StringComparer.OrdinalIgnoreCase);
        byte[] root = DiscImage.ReadFileBytes(fs, _layout, _layout.RootExtent, 0, _layout.RootLength);
        for (int o = 0; o < root.Length;)
        {
            int length = root[o];
            if (length == 0) { o = (o / 2048 + 1) * 2048; continue; }
            if (length < 34 || o + length > root.Length) break;
            int nameLength = root[o + 32];
            string name = System.Text.Encoding.Latin1.GetString(root, o + 33, nameLength).Split(';')[0];
            files[name] = (BinaryPrimitives.ReadInt32LittleEndian(root.AsSpan(o + 2)), BinaryPrimitives.ReadInt32LittleEndian(root.AsSpan(o + 10)));
            o += length;
        }
        if (!files.TryGetValue("SYSTEM.CNF", out var cnf) || !files.TryGetValue(BootName, out var exe) || !files.TryGetValue("SPEECH.STR", out _speech) ||
            !System.Text.Encoding.ASCII.GetString(DiscImage.ReadFileBytes(fs, _layout, cnf.Lba, 0, cnf.Size)).Contains(BootName, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("This is not the Spyro: Year of the Dragon (USA) disc (SCUS-94467).");
        byte[] tables = DiscImage.ReadFileBytes(fs, _layout, exe.Lba, SongTableOffset, LevelSongOffset + Levels - SongTableOffset);
        _songs = tables.AsSpan(0, Songs * 8).ToArray();
        _levels = tables.AsSpan(LevelSongOffset - SongTableOffset, Levels).ToArray();
        if (Convert.ToHexStringLower(SHA256.HashData([.. _songs, .. _levels])) != TablesSha256)
            throw new InvalidDataException("This Spyro: Year of the Dragon disc's music tables differ from the USA Rev 1 release.");
    }

    public string ImagePath { get; }

    /// <summary>The game's executable (SCUS_944.67), as stored.</summary>
    public byte[] Executable() => ReadFile(BootName);

    /// <summary>Whether WAD.WAD has something at entry <paramref name="index"/> (the release leaves some of its places empty).</summary>
    public bool HasWadEntry(int index) => index is >= 0 and < 0x100
        && BinaryPrimitives.ReadInt32LittleEndian(ReadFile("WAD.WAD", 0, 0x800).AsSpan(8 * index + 4)) > 0;

    /// <summary>Entry <paramref name="index"/> of WAD.WAD (the levels and their sub-files), as stored.</summary>
    public byte[] WadEntry(int index)
    {
        byte[] header = ReadFile("WAD.WAD", 0, 0x800);
        if (index < 0 || index >= 0x100) throw new ArgumentOutOfRangeException(nameof(index));
        int offset = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(8 * index)), size = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(8 * index + 4));
        if (offset <= 0 || size <= 0 || (long)offset + size > _files["WAD.WAD"].Size) throw new InvalidDataException($"WAD entry {index} is not on this disc.");
        return ReadFile("WAD.WAD", offset, size);
    }

    private byte[] ReadFile(string name, int offset = 0, int length = -1)
    {
        if (!_files.TryGetValue(name, out var file)) throw new InvalidDataException($"{name} is missing from the Spyro: Year of the Dragon disc.");
        using var fs = File.OpenRead(ImagePath);
        return DiscImage.ReadFileBytes(fs, _layout, file.Lba, offset, length < 0 ? file.Size - offset : length);
    }

    /// <summary>The song a level plays, as XA sector payloads (2,324 bytes each, Form 2 data without EDC).</summary>
    public byte[][] LevelSong(YearOfTheDragonSong song) => Song(_levels[song.LevelIndex], song.Name);

    /// <summary>The song number level <paramref name="levelIndex"/> plays (the executable's table).</summary>
    public int SongOfLevel(int levelIndex) => _levels[levelIndex];

    /// <summary>Song <paramref name="number"/> of the song table (0-36) as XA sector payloads: its start sector's channel,
    /// every eighth sector from there, until the channel breaks off or a sector ends the song.</summary>
    public byte[][] Song(int number, string? name = null)
    {
        byte[][] sectors = SongPart(number, 0, int.MaxValue);
        if (sectors.Length < 75) throw new InvalidDataException($"{name ?? $"Song {number}"}'s music is not where the game keeps it.");
        return sectors;
    }

    /// <summary>Sectors <paramref name="first"/> onwards of a song (as many of <paramref name="wanted"/> as it has).</summary>
    public byte[][] SongPart(int number, int first, int wanted)
    {
        if (number is < 0 or >= Songs) throw new ArgumentOutOfRangeException(nameof(number));
        int start = BinaryPrimitives.ReadInt32LittleEndian(_songs.AsSpan(8 * number));
        using var fs = File.OpenRead(ImagePath);
        byte[] raw = new byte[2352];
        fs.Seek((long)(_speech.Lba + start) * 2352, SeekOrigin.Begin);
        fs.ReadExactly(raw);
        int channel = raw[17];
        List<byte[]> sectors = [];
        for (int k = start + Channels * first; k < _speech.Size / 2048 && sectors.Count < wanted; k += Channels)
        {
            fs.Seek((long)(_speech.Lba + k) * 2352, SeekOrigin.Begin);
            fs.ReadExactly(raw);
            if (raw[17] != channel || (raw[18] & AudioBit) == 0 || raw[19] != StereoCoding) break;
            sectors.Add(raw.AsSpan(24, XaAudio.SectorDataBytes).ToArray());
            if ((raw[18] & 0x80) != 0) break;
        }
        return [.. sectors];
    }
}

public static class YearOfTheDragonDiscLocator
{
    private static readonly string[] Names = ["Spyro - Year of the Dragon (USA) (Rev 1).bin", "Spyro - Year of the Dragon (USA) (Rev 1) (Track 1).bin"];
    private static readonly Dictionary<(string, long, DateTime), bool> Verified = [];

    public static string ConfigPath(EditorWorkspace workspace) => Path.Combine(workspace.RootPath, "_local", "settings", "year-of-the-dragon-disc.json");

    public static bool IsUsable(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return false;
        var info = new FileInfo(path);
        var key = (info.FullName, info.Length, info.LastWriteTimeUtc);
        lock (Verified) if (Verified.TryGetValue(key, out bool hit)) return hit;
        bool ok;
        try { _ = new YearOfTheDragonDisc(path); ok = true; }
        catch (Exception e) when (e is InvalidDataException or IOException or FileNotFoundException or UnauthorizedAccessException) { ok = false; }
        lock (Verified) Verified[key] = ok;
        return ok;
    }

    /// <summary>Configured disc if still present, else a conventionally named disc near the workspace; "" if none.</summary>
    public static string Find(EditorWorkspace workspace)
    {
        try
        {
            string cfg = ConfigPath(workspace);
            if (File.Exists(cfg))
            {
                using var doc = JsonDocument.Parse(File.ReadAllBytes(cfg));
                if (doc.RootElement.TryGetProperty("imagePath", out var p) && p.GetString() is { } s && File.Exists(s)) return s;
            }
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { }
        foreach (string path in WorkspaceArtifactSearchPolicy.EnumerateCandidateRoots(workspace).SelectMany(r => Names.Select(n => Path.Combine(r, n))))
            if (File.Exists(path)) return path;
        return "";
    }

    public static void Configure(EditorWorkspace workspace, string path)
    {
        if (!IsUsable(path)) throw new InvalidDataException("That file is not the Spyro: Year of the Dragon (USA, Rev 1) disc image (SCUS-94467).");
        string cfg = ConfigPath(workspace);
        Directory.CreateDirectory(Path.GetDirectoryName(cfg)!);
        File.WriteAllText(cfg, JsonSerializer.Serialize(new { selectedAt = DateTime.Now.ToString("o"), imagePath = Path.GetFullPath(path) },
            new JsonSerializerOptions { WriteIndented = true }));
    }
}
