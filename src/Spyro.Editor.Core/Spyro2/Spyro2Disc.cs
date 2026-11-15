using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Workspace;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>Read-only access to the user's Spyro 2: Ripto's Rage! (USA) disc (SCUS-94425): a single MODE2/2352 data
/// track whose ISO 9660 root holds SYSTEM.CNF, the executable SCUS_944.25 (358,400 bytes at sector 24), WAD.WAD (the
/// game's data: a table of 197 (offset, size) pairs at its start, then the entries), SPEECH.STR (music and speech),
/// SPYRO2.TRD and a KART folder (a Crash Team Racing demo, not used). The executable and the WAD table are checked
/// against the release by their SHA-256 when the disc is opened; each level entry is checked when it is read
/// (<see cref="Spyro2Levels.ReadEntry"/>). Nothing is ever written to the disc.</summary>
public sealed class Spyro2Disc
{
    public const string BootName = "SCUS_944.25";
    public const int ExecutableBytes = 358400, WadEntries = 197, WadTableBytes = 8 * WadEntries;
    /// <summary>SHA-256 of SCUS_944.25 as stored on the USA disc.</summary>
    public const string ExecutableSha256 = "7b54002789ab379e0d3a6b49d7b50078b9c9c2fed589f41ff9878ebb68fe0bc1";
    /// <summary>SHA-256 of WAD.WAD's table (197 eight-byte (offset, size) pairs).</summary>
    public const string WadTableSha256 = "a84a9d5d865c8a0dc82e4be6ea6e31919f1fd5e817d858147a9685c15cbeb384";

    private readonly DiscLayout _layout;
    private readonly Dictionary<string, (int Lba, int Size)> _files;
    private readonly (int Offset, int Size)[] _wad;
    private byte[]? _exe;

    /// <summary>Opens and checks the disc image (throws <see cref="InvalidDataException"/> when it is not the USA
    /// release).</summary>
    public Spyro2Disc(string imagePath) : this(imagePath, verifyRelease: true) { }

    /// <summary>Opens a disc image; without <paramref name="verifyRelease"/> an image the editor built (its WAD table and
    /// level entries differ from the release) opens too, for checking what was written.</summary>
    internal Spyro2Disc(string imagePath, bool verifyRelease)
    {
        ImagePath = imagePath;
        using var fs = File.OpenRead(imagePath);
        try { _layout = DiscImage.DetectLayout(fs); }
        catch (InvalidOperationException) { throw new InvalidDataException("This is not a PlayStation disc image."); }
        if (_layout.SectorSize != 2352) throw new InvalidDataException("The Spyro 2: Ripto's Rage! disc must be a raw MODE2/2352 image (.bin/.cue).");
        var files = _files = new Dictionary<string, (int Lba, int Size)>(StringComparer.OrdinalIgnoreCase);
        if (_layout.RootLength is <= 0 or > 0x10000) throw new InvalidDataException("This is not the Spyro 2: Ripto's Rage! (USA) disc (SCUS-94425).");
        byte[] root = DiscImage.ReadFileBytes(fs, _layout, _layout.RootExtent, 0, _layout.RootLength);
        for (int o = 0; o < root.Length;)
        {
            int length = root[o];
            if (length == 0) { o = (o / 2048 + 1) * 2048; continue; }
            if (length < 34 || o + length > root.Length) break;
            int nameLength = root[o + 32];
            if (o + 33 + nameLength > root.Length) break;
            string name = System.Text.Encoding.Latin1.GetString(root, o + 33, nameLength).Split(';')[0];
            files[name] = (BinaryPrimitives.ReadInt32LittleEndian(root.AsSpan(o + 2)), BinaryPrimitives.ReadInt32LittleEndian(root.AsSpan(o + 10)));
            o += length;
        }
        if (!files.TryGetValue("SYSTEM.CNF", out var cnf) || cnf.Size is <= 0 or > 2048 || !files.TryGetValue(BootName, out var exe) || exe.Size != ExecutableBytes ||
            !files.TryGetValue("WAD.WAD", out var wad) || wad.Size < WadTableBytes ||
            !System.Text.Encoding.ASCII.GetString(DiscImage.ReadFileBytes(fs, _layout, cnf.Lba, 0, cnf.Size)).Contains(BootName, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("This is not the Spyro 2: Ripto's Rage! (USA) disc (SCUS-94425).");
        byte[] table = DiscImage.ReadFileBytes(fs, _layout, wad.Lba, 0, WadTableBytes);
        if (verifyRelease && Hash(table) != WadTableSha256) throw new InvalidDataException("This Spyro 2: Ripto's Rage! disc's WAD.WAD differs from the USA release.");
        _wad = new (int, int)[WadEntries];
        for (int i = 0; i < WadEntries; i++)
        {
            _wad[i] = (BinaryPrimitives.ReadInt32LittleEndian(table.AsSpan(8 * i)), BinaryPrimitives.ReadInt32LittleEndian(table.AsSpan(8 * i + 4)));
            if (_wad[i].Offset < 0 || _wad[i].Size < 0 || (long)_wad[i].Offset + _wad[i].Size > wad.Size) throw new InvalidDataException($"WAD entry {i} lies outside WAD.WAD.");
        }
        byte[] program = DiscImage.ReadFileBytes(fs, _layout, exe.Lba, 0, exe.Size);
        if (verifyRelease && Hash(program) != ExecutableSha256) throw new InvalidDataException("This Spyro 2: Ripto's Rage! disc's executable differs from the USA release (SCUS-94425).");
        _exe = program;
    }

    public string ImagePath { get; }

    internal static string Hash(byte[] b) => Convert.ToHexStringLower(SHA256.HashData(b));

    /// <summary>The game's executable (SCUS_944.25, loaded at 0x80010000 after its 0x800-byte header), as stored.</summary>
    public byte[] Executable() => (byte[])(_exe ??= ReadFile(BootName)).Clone();

    /// <summary>The size of WAD entry <paramref name="index"/> (0: an empty entry).</summary>
    public int WadEntrySize(int index) => index is >= 0 and < WadEntries ? _wad[index].Size : throw new ArgumentOutOfRangeException(nameof(index));

    /// <summary>Entry <paramref name="index"/> of WAD.WAD, as stored.</summary>
    public byte[] WadEntry(int index)
    {
        if (index is < 0 or >= WadEntries) throw new ArgumentOutOfRangeException(nameof(index));
        var (offset, size) = _wad[index];
        return size == 0 ? [] : ReadFile("WAD.WAD", offset, size);
    }

    private byte[] ReadFile(string name, int offset = 0, int length = -1)
    {
        if (!_files.TryGetValue(name, out var file)) throw new InvalidDataException($"{name} is missing from the Spyro 2: Ripto's Rage! disc.");
        using var fs = File.OpenRead(ImagePath);
        return DiscImage.ReadFileBytes(fs, _layout, file.Lba, offset, length < 0 ? file.Size - offset : length);
    }
}

/// <summary>Where the user's Spyro 2: Ripto's Rage! (USA) disc image is: the one chosen in the editor (stored in the
/// workspace's _local/settings/spyro2-disc.json), else a conventionally named image near the workspace.</summary>
public static class Spyro2DiscLocator
{
    public const string WrongDisc = "That file is not the Spyro 2: Ripto's Rage! (USA) disc image (SCUS-94425).";
    private static readonly string[] Names = ["Spyro 2 - Ripto's Rage! (USA).bin", "Spyro 2 - Ripto's Rage! (USA) (Track 1).bin"];
    private static readonly Dictionary<(string, long, DateTime), bool> Verified = [];

    public static string ConfigPath(EditorWorkspace workspace) => Path.Combine(workspace.RootPath, "_local", "settings", "spyro2-disc.json");

    /// <summary>True when the file is the USA disc (checked once per file version).</summary>
    public static bool IsUsable(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return false;
        var info = new FileInfo(path);
        var key = (info.FullName, info.Length, info.LastWriteTimeUtc);
        lock (Verified) if (Verified.TryGetValue(key, out bool hit)) return hit;
        bool ok;
        try { _ = new Spyro2Disc(path); ok = true; }
        catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException or ArgumentException) { ok = false; }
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

    /// <summary>Remembers the disc for the workspace (refused with <see cref="WrongDisc"/> when it is not the USA disc).</summary>
    public static void Configure(EditorWorkspace workspace, string path)
    {
        if (!IsUsable(path)) throw new InvalidDataException(WrongDisc);
        string cfg = ConfigPath(workspace);
        Directory.CreateDirectory(Path.GetDirectoryName(cfg)!);
        File.WriteAllText(cfg, JsonSerializer.Serialize(new { selectedAt = DateTime.Now.ToString("o"), imagePath = Path.GetFullPath(path) },
            new JsonSerializerOptions { WriteIndented = true }));
    }
}
