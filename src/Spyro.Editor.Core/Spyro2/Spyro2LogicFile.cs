using System.Buffers.Binary;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>Sub-file 3 of a Spyro 2 level data entry, split the way the game's loader (0x8001C734, USA) walks it:
/// <list type="bullet">
/// <item>a 0x2C-byte header: Spyro's start (x, y, z words), four rotation bytes (the third is his heading), camera words;</item>
/// <item>eleven length-prefixed blocks. Blocks 0-6 are (length, count, offsets) lists whose offsets the loader turns into
/// pointers from the block itself; block 7 is kept by its address; block 8 is the object list (length, count, 0x58-byte
/// records, then zeroed room the game cuts into dynamic slots of 0x58 + 24 bytes: a record and 24 bytes of own data
/// each); block 9 holds the objects' own data, which record word +0x00 points at (as an offset from the sub-file's
/// start); block 10 is a (length, count, offsets) list of object-number lists (halfword object indices);</item>
/// <item>the pointer fix-up list: a count, then sub-file offsets of words that hold sub-file offsets; the loader adds
/// the sub-file's address to each. Every record's +0x00 has an entry, as do the pointers inside the own data;</item>
/// <item>a trailer kept as stored: in the six attract-mode levels the demo's recorded input (a count, then 8-byte
/// entries, copied to work memory when a demo plays), in Hurricos and Metropolis left-over bytes; zero padding to a
/// whole number of 2,048-byte sectors.</item>
/// </list>
/// After parsing, the loader clears 4,096 bytes from the fix-up list's start and uses them as work memory (the object
/// grid), so nothing after the fix-up list is needed once the level runs.</summary>
internal sealed class Spyro2LogicFile
{
    public const int HeaderBytes = 0x2C, BlockCount = 11, ObjectBlock = 8, OwnDataBlock = 9, IndexListBlock = 10, Sector = 0x800;
    public const int DynamicSlotBytes = Spyro2Object.RecordBytes + 24;

    public byte[] Header { get; }
    /// <summary>Each block as stored, its length word first.</summary>
    public List<byte[]> Blocks { get; }
    /// <summary>The fix-up list's entries, in their stored order.</summary>
    public List<int> Fixups { get; }
    public byte[] Trailer { get; }
    /// <summary>The sub-file's size in the level entry (a multiple of 2,048).</summary>
    public int StoredSize { get; }

    internal Spyro2LogicFile(byte[] header, List<byte[]> blocks, List<int> fixups, byte[] trailer, int storedSize)
    { Header = header; Blocks = blocks; Fixups = fixups; Trailer = trailer; StoredSize = storedSize; }

    /// <summary>The same file with other blocks and fix-ups, stored in the original size when it still fits, else in
    /// the next whole number of sectors.</summary>
    public Spyro2LogicFile With(byte[] header, List<byte[]> blocks, List<int> fixups)
    {
        var file = new Spyro2LogicFile(header, blocks, fixups, Trailer, 0);
        int used = file.UsedBytes;
        return new Spyro2LogicFile(header, blocks, fixups, Trailer, Math.Max(StoredSize, (used + Sector - 1) / Sector * Sector));
    }

    private static int I32(ReadOnlySpan<byte> b, int at) => BinaryPrimitives.ReadInt32LittleEndian(b[at..]);

    public static Spyro2LogicFile Parse(byte[] sub, string name)
    {
        string bad = $"{name}'s object file is not laid out as the game's.";
        if (sub.Length < HeaderBytes + 8 * BlockCount + 4) throw new InvalidDataException($"{name}'s object file is too short.");
        List<byte[]> blocks = new(BlockCount);
        int at = HeaderBytes;
        for (int k = 0; k < BlockCount; k++)
        {
            if (at + 8 > sub.Length) throw new InvalidDataException(bad);
            int length = I32(sub, at);
            if (length < 8 || length % 4 != 0 || (long)at + length > sub.Length) throw new InvalidDataException(bad);
            blocks.Add(sub.AsSpan(at, length).ToArray());
            at += length;
        }
        int count = at + 4 <= sub.Length ? I32(sub, at) : -1;
        if (count < 0 || (long)at + 4 + 4L * count > sub.Length) throw new InvalidDataException(bad);
        List<int> fixups = new(count);
        int fixupsAt = at;
        for (int i = 0; i < count; i++)
        {
            int offset = I32(sub, at + 4 + 4 * i);
            if (offset < 0 || offset % 4 != 0 || offset + 4 > fixupsAt) throw new InvalidDataException(bad);
            fixups.Add(offset);
        }
        at += 4 + 4 * count;
        int last = sub.Length - 1;
        while (last >= at && sub[last] == 0) last--;
        int trailerEnd = Math.Min(sub.Length, (last + 1 + 3) & ~3);
        // A demo's input is kept whole even when it ends in zero bytes (the loader copies 4 + 8 x count bytes).
        // (A level without a demo keeps its zero count word.)
        if (at + 4 <= sub.Length) trailerEnd = Math.Max(trailerEnd, at + 4);
        if (at + 4 <= sub.Length && I32(sub, at) is int demo and > 0 && at + 4L + 8L * demo <= sub.Length) trailerEnd = Math.Max(trailerEnd, at + 4 + 8 * demo);
        byte[] trailer = trailerEnd > at ? sub.AsSpan(at, trailerEnd - at).ToArray() : [];
        var file = new Spyro2LogicFile(sub.AsSpan(0, HeaderBytes).ToArray(), blocks, fixups, trailer, sub.Length);
        var (objectsAt, objectBytes) = file.Block(ObjectBlock);
        int records = I32(sub, objectsAt + 4);
        if (records < 0 || 8L + (long)records * Spyro2Object.RecordBytes > objectBytes) throw new InvalidDataException($"{name}'s object list is malformed.");
        return file;
    }

    /// <summary>Where block <paramref name="k"/> lies in the sub-file (its length word) and its length.</summary>
    public (int At, int Length) Block(int k)
    {
        int at = HeaderBytes;
        for (int i = 0; i < k; i++) at += Blocks[i].Length;
        return (at, Blocks[k].Length);
    }

    /// <summary>Where the fix-up list starts (its count word).</summary>
    public int FixupsAt => HeaderBytes + Blocks.Sum(b => b.Length);

    /// <summary>The bytes the sub-file holds before its zero padding.</summary>
    public int UsedBytes => FixupsAt + 4 + 4 * Fixups.Count + Trailer.Length;

    /// <summary>Records placed (block 8's count).</summary>
    public int ObjectCount => I32(Blocks[ObjectBlock], 4);

    /// <summary>Block 8's zeroed room after the records (the game's dynamic slots).</summary>
    public int SpareBytes => Blocks[ObjectBlock].Length - 8 - ObjectCount * Spyro2Object.RecordBytes;

    /// <summary>Dynamic slots the game makes from the spare room at load (0x8001CF04: room / 112).</summary>
    public int DynamicSlots => SpareBytes / DynamicSlotBytes;

    /// <summary>Bytes of memory the game uses from the sub-file's address once loaded: the sub-file as read, and the
    /// work memory from the fix-up list's start (4,096 bytes cleared; a demo's input copied 0x3004 bytes after it when
    /// one plays).</summary>
    public int MemoryBytes(bool demo) => Math.Max(StoredSize, FixupsAt + Math.Max(0x1000, demo ? 0x3004 + DemoBytes : 0));

    /// <summary>The demo input the loader would copy (4 + 8 x count bytes; 0 when the trailer holds no count).</summary>
    public int DemoBytes => Trailer.Length >= 4 && I32(Trailer, 0) is int n and >= 0 && 4L + 8L * n <= Trailer.Length ? 4 + 8 * n : 0;

    /// <summary>The sub-file as stored: header, blocks, fix-up list, trailer, zero padding to <see cref="StoredSize"/>.</summary>
    public byte[] Build()
    {
        int used = UsedBytes;
        if (StoredSize < used) throw new InvalidOperationException("The object file does not fit its size.");
        byte[] result = new byte[StoredSize];
        Header.CopyTo(result, 0);
        int at = HeaderBytes;
        foreach (var block in Blocks) { block.CopyTo(result, at); at += block.Length; }
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(at), Fixups.Count);
        at += 4;
        foreach (int f in Fixups) { BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(at), f); at += 4; }
        Trailer.CopyTo(result, at);
        return result;
    }
}
