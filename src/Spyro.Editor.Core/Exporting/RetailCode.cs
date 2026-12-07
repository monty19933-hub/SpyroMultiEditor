using System.Buffers.Binary;
using System.Security.Cryptography;

namespace Spyro.Editor.Core.Exporting;

/// <summary>A piece of a game's own code the editor knows only by its length and hash (FNV-1a 64 over its bytes, as
/// Spyro2Talk keeps the games' lines): the editor checks that a disc holds it without carrying it.</summary>
public readonly record struct RetailBytes(int Length, ulong Hash)
{
    public bool Matches(ReadOnlySpan<byte> bytes) => bytes.Length == Length &&
        (RetailCode.Hash(bytes) == Hash || RetailCode.TestStandIns && bytes.SequenceEqual(StandIn()));
    public bool Matches(ReadOnlySpan<uint> words)
    {
        if (words.Length * 4 != Length) return false;
        if (RetailCode.Hash(words) == Hash) return true;
        if (!RetailCode.TestStandIns) return false;
        byte[] bytes = new byte[Length];
        for (int i = 0; i < words.Length; i++) BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4 * i), words[i]);
        return bytes.AsSpan().SequenceEqual(StandIn());
    }

    /// <summary>What checks run without a disc are given in place of these bytes (<see cref="RetailCode.TestStandIns"/>):
    /// words made from the hash under 0xFC, an opcode the PlayStation does not have, so no stand-in is ever code.</summary>
    public byte[] StandIn()
    {
        byte[] bytes = new byte[Length];
        for (int i = 0; i < Length; i += 4)
        {
            uint word = 0xFC000000u | (uint)(((Hash ^ (ulong)(i / 4) * 0x9E3779B97F4A7C15UL) >> 20) & 0x03FFFFFF);
            for (int k = 0; k < 4 && i + k < Length; k++) bytes[i + k] = (byte)(word >> (8 * k));
        }
        return bytes;
    }

    /// <summary>Whether <paramref name="image"/> holds these bytes at <paramref name="offset"/>.</summary>
    public bool MatchesAt(ReadOnlySpan<byte> image, int offset) =>
        offset >= 0 && offset <= image.Length - Length && Matches(image.Slice(offset, Length));

    /// <summary>The same as Spyro the Dragon (USA)'s executable holds them at <paramref name="address"/>, read from the
    /// user's disc (<see cref="RetailCode.Spyro1"/>).</summary>
    public byte[] Spyro1At(uint address) => RetailCode.Spyro1(address, this);

    public static RetailBytes Of(ReadOnlySpan<byte> bytes) => new(bytes.Length, RetailCode.Hash(bytes));
    public static RetailBytes Of(ReadOnlySpan<uint> words) => new(words.Length * 4, RetailCode.Hash(words));
}

/// <summary>The three games' machine code is not part of the editor or its source (the owner's decision for 1.0). Where
/// the editor checks a game routine it keeps only that routine's length and hash (<see cref="RetailBytes"/>); where it
/// needs the routine itself (to copy it into a level, or to see an original routine under one the editor rewrote) it
/// reads it from the user's own disc. Every time the editor reads Spyro the Dragon (USA)'s executable from a disc image
/// and finds the unchanged retail one, it keeps it here for that.</summary>
public static class RetailCode
{
    public const string Spyro1UsaExecutableSha256 = "a533d75cab8afaae6107ec35a02a9a5fe979a92c7c955f9cf1ee50f693a1b998";
    public const int Spyro1UsaExecutableLength = 417792;
    /// <summary>Address of the executable's first byte (its 2 KB header), as UniversalExeBindings.ExeBase.</summary>
    public const uint Spyro1ExeBase = 0x8000F800;

    /// <summary>What the editor says when a feature needs the game's own code and no Spyro the Dragon disc gave it.</summary>
    public const string NeedsSpyro1Disc = "This needs the game's own code, which the editor reads from your unchanged Spyro the Dragon (USA) disc " +
        "(it does not carry any of the games' code). Choose that disc as the source image, then try again.";

    private static byte[]? _spyro1;
    private static string? _spyro1Image;

    /// <summary>Spyro the Dragon (USA)'s unchanged executable, when the editor has read it from a disc in this run.</summary>
    public static bool HasSpyro1 => Volatile.Read(ref _spyro1) != null;

    /// <summary>Keeps <paramref name="file"/> when it is Spyro the Dragon (USA)'s unchanged executable (any other file is
    /// left alone). DiscImage.ReadFileBytes calls this for every whole file of the executable's length it reads.</summary>
    public static void Notice(ReadOnlySpan<byte> file)
    {
        if (file.Length != Spyro1UsaExecutableLength || Volatile.Read(ref _spyro1) != null) return;
        if (Convert.ToHexStringLower(SHA256.HashData(file)) != Spyro1UsaExecutableSha256) return;
        Interlocked.CompareExchange(ref _spyro1, file.ToArray(), null);
    }

    /// <summary>The environment variable that names a Spyro the Dragon (USA) disc image for the checks that run the
    /// game's own routines (the regression gate sets it only when it is given the owner's disc).</summary>
    public const string ImageVariable = "SPYRO_EDITOR_RETAIL_IMAGE";

    /// <summary>Reads Spyro the Dragon (USA)'s executable from the disc image named by <see cref="ImageVariable"/>, when
    /// it is set; whether the game's code is now at hand.</summary>
    public static bool LoadFromEnvironment()
    {
        string? path = Environment.GetEnvironmentVariable(ImageVariable);
        if (!HasSpyro1 && !string.IsNullOrWhiteSpace(path)) Read(path);
        return HasSpyro1;
    }

    /// <summary>Reads Spyro the Dragon (USA)'s executable from the disc image at <paramref name="imagePath"/>.</summary>
    public static void Read(string imagePath)
    {
        using var stream = File.OpenRead(imagePath);
        var layout = DiscImage.DetectLayout(stream);
        var exe = DiscImage.FindRootFileRecord(stream, layout, name => name.StartsWith("SCUS_942.28", StringComparison.OrdinalIgnoreCase));
        DiscImage.ReadFileBytes(stream, layout, exe.Lba, 0, exe.Size);
        if (!HasSpyro1) throw new InvalidDataException(NeedsSpyro1Disc);
        Volatile.Write(ref _spyro1Image, imagePath);
    }

    /// <summary>For checks only: <paramref name="expected"/>.Length bytes at <paramref name="offset"/> of the file
    /// <paramref name="name"/> (as WAD.WAD) on the Spyro the Dragon disc read by <see cref="Read"/>.</summary>
    public static byte[] Spyro1File(string name, long offset, RetailBytes expected)
    {
        string image = Volatile.Read(ref _spyro1Image) ?? throw new InvalidDataException(NeedsSpyro1Disc);
        using var stream = File.OpenRead(image);
        var layout = DiscImage.DetectLayout(stream);
        var file = DiscImage.FindRootFileRecord(stream, layout, n => n.Split(';')[0].Equals(name, StringComparison.OrdinalIgnoreCase));
        byte[] bytes = DiscImage.ReadFileBytes(stream, layout, file.Lba, offset, expected.Length);
        if (!expected.Matches(bytes))
            throw new InvalidDataException($"Spyro the Dragon's {name} at 0x{offset:X} is not the one the editor knows.");
        return bytes;
    }

    /// <summary>Bytes of Spyro the Dragon (USA)'s executable at <paramref name="address"/>, read from the user's disc.</summary>
    public static byte[] Spyro1(uint address, int length)
    {
        byte[] exe = Volatile.Read(ref _spyro1) ?? throw new InvalidDataException(NeedsSpyro1Disc);
        long at = (long)address - Spyro1ExeBase;
        if (length < 0 || at < 0x800 || at + length > exe.Length)
            throw new InvalidDataException($"0x{address:X8}+{length} is outside Spyro the Dragon's executable.");
        return exe.AsSpan((int)at, length).ToArray();
    }

    /// <summary>For checks run without a disc (the source-free gate) that only need the game's bytes to be the same each
    /// time they are asked for, not the game's own: <see cref="Spyro1(uint,RetailBytes)"/> then gives each piece's
    /// stand-in (<see cref="RetailBytes.StandIn"/>) while no disc was read, and a piece's check takes its stand-in as
    /// well. The editor never sets it.</summary>
    public static bool TestStandIns { get; set; }

    /// <summary>As <see cref="Spyro1(uint,int)"/>, checked against what the editor knows of those bytes.</summary>
    public static byte[] Spyro1(uint address, RetailBytes expected)
    {
        if (TestStandIns && !HasSpyro1) return expected.StandIn();
        byte[] bytes = Spyro1(address, expected.Length);
        if (!expected.Matches(bytes))
            throw new InvalidDataException($"Spyro the Dragon's own code at 0x{address:X8} is not the one the editor knows.");
        return bytes;
    }

    /// <summary>Words of Spyro the Dragon (USA)'s executable from <paramref name="entry"/> up to <paramref name="end"/>.</summary>
    public static uint[] Spyro1Words(uint entry, uint end)
    {
        if (end < entry || ((end - entry) & 3) != 0) throw new ArgumentException("A whole number of words is needed.");
        byte[] bytes = Spyro1(entry, checked((int)(end - entry)));
        uint[] words = new uint[bytes.Length / 4];
        for (int i = 0; i < words.Length; i++) words[i] = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(i * 4));
        return words;
    }

    /// <summary>FNV-1a 64 over <paramref name="bytes"/>.</summary>
    public static ulong Hash(ReadOnlySpan<byte> bytes)
    {
        ulong h = 14695981039346656037UL;
        foreach (byte b in bytes) { h ^= b; h *= 1099511628211UL; }
        return h;
    }

    /// <summary>FNV-1a 64 over the little-endian bytes of <paramref name="words"/>.</summary>
    public static ulong Hash(ReadOnlySpan<uint> words)
    {
        ulong h = 14695981039346656037UL;
        foreach (uint w in words)
            for (int k = 0; k < 32; k += 8) { h ^= (byte)(w >> k); h *= 1099511628211UL; }
        return h;
    }

    /// <summary>Whether <paramref name="words"/> are the <paramref name="expected"/> game words.</summary>
    public static bool Matches(ReadOnlySpan<uint> words, RetailBytes expected) => expected.Matches(words);
}
