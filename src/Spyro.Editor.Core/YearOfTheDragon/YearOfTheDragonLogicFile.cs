using System.Buffers.Binary;

namespace Spyro.Editor.Core.YearOfTheDragon;

/// <summary>An area's object file of a Spyro: Year of the Dragon level (sub-file 3, or 3 + 2n for sub-area n; USA Rev 1),
/// split the way the game's loader walks it (measured on every area of the release):
/// <list type="bullet">
/// <item>a 0x30-byte header: Spyro's start (x, y, z words), four bytes whose third is his heading, camera words;</item>
/// <item>fifteen length-prefixed blocks. Block 12 is the object list (length, count, 0x58-byte records, then zeroed room the
/// game cuts into dynamic slots: 10,240 bytes in most areas); block 13 holds the objects' own data, which record word +0x00 points at (as an
/// offset from the sub-file's start); block 14 is a (length, count, offsets) list of object-number lists — the same
/// layout as Spyro 2's blocks 8-10, four blocks later;</item>
/// <item>the pointer fix-up list: a count, then sub-file offsets of words that hold sub-file offsets (every record's +0x00
/// and the pointers inside the own data); the loader adds the sub-file's address to each;</item>
/// <item>a trailer kept as stored: in the eight attract-mode areas the demo's recorded input (a count, then 8-byte
/// entries); zero padding to a whole number of 2,048-byte sectors.</item>
/// </list>
/// The game keeps room for the level's largest object file (of sub-files 3, 5, 7 and 9) plus 0x3004 bytes of work memory
/// (0x8002C170), so a file may grow only into the memory the level leaves free (<see cref="YearOfTheDragonMemory"/>).</summary>
internal sealed class YearOfTheDragonLogicFile
{
    public const int HeaderBytes = YearOfTheDragonAreaData.LogicHeaderBytes, BlockCount = 15, ObjectBlock = 12, OwnDataBlock = 13,
        IndexListBlock = 14, Sector = 0x800, SpareRoom = 10240;

    public byte[] Header { get; }
    /// <summary>Each block as stored, its length word first.</summary>
    public List<byte[]> Blocks { get; }
    /// <summary>The fix-up list's entries, in their stored order.</summary>
    public List<int> Fixups { get; }
    public byte[] Trailer { get; }
    /// <summary>The sub-file's size in the level entry (a multiple of 2,048).</summary>
    public int StoredSize { get; }

    private YearOfTheDragonLogicFile(byte[] header, List<byte[]> blocks, List<int> fixups, byte[] trailer, int storedSize)
    { Header = header; Blocks = blocks; Fixups = fixups; Trailer = trailer; StoredSize = storedSize; }

    /// <summary>The same file with other blocks and fix-ups, stored in the original size when it still fits, else in the
    /// next whole number of sectors.</summary>
    public YearOfTheDragonLogicFile With(byte[] header, List<byte[]> blocks, List<int> fixups)
    {
        var file = new YearOfTheDragonLogicFile(header, blocks, fixups, Trailer, 0);
        int used = file.UsedBytes;
        return new YearOfTheDragonLogicFile(header, blocks, fixups, Trailer, Math.Max(StoredSize, (used + Sector - 1) / Sector * Sector));
    }

    private static int I32(ReadOnlySpan<byte> b, int at) => BinaryPrimitives.ReadInt32LittleEndian(b[at..]);

    public static YearOfTheDragonLogicFile Parse(byte[] sub, string name)
    {
        string bad = $"{name}'s object file is not laid out as the game's.";
        if (sub.Length < HeaderBytes + 8 * BlockCount + 4) throw new InvalidDataException($"{name}'s object file is too short.");
        List<byte[]> blocks = new(BlockCount);
        int at = HeaderBytes;
        for (int k = 0; k < BlockCount; k++)
        {
            if (at + 4 > sub.Length) throw new InvalidDataException(bad);
            int length = I32(sub, at);
            if (length < 4 || length % 4 != 0 || (long)at + length > sub.Length) throw new InvalidDataException(bad);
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
        // A demo's input is kept whole even when it ends in zero bytes (a count, then 8 bytes per entry).
        if (at + 4 <= sub.Length) trailerEnd = Math.Max(trailerEnd, at + 4);
        if (at + 4 <= sub.Length && I32(sub, at) is int demo and > 0 && at + 4L + 8L * demo <= sub.Length) trailerEnd = Math.Max(trailerEnd, at + 4 + 8 * demo);
        byte[] trailer = trailerEnd > at ? sub.AsSpan(at, trailerEnd - at).ToArray() : [];
        var file = new YearOfTheDragonLogicFile(sub.AsSpan(0, HeaderBytes).ToArray(), blocks, fixups, trailer, sub.Length);
        var (objectsAt, objectBytes) = file.Block(ObjectBlock);
        int records = I32(sub, objectsAt + 4);
        if (records < 0 || 8L + (long)records * YotdAreaObject.RecordBytes > objectBytes) throw new InvalidDataException($"{name}'s object list is malformed.");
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

    /// <summary>Records placed (block 12's count).</summary>
    public int ObjectCount => I32(Blocks[ObjectBlock], 4);

    /// <summary>Block 12's zeroed room after the records (the game's dynamic slots).</summary>
    public int SpareBytes => Blocks[ObjectBlock].Length - 8 - ObjectCount * YotdAreaObject.RecordBytes;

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
