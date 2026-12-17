using System.Buffers.Binary;

namespace Spyro.Editor.Core.YearOfTheDragon;

/// <summary>How much memory a Spyro: Year of the Dragon level leaves free when it runs (USA Rev 1), worked out the way the
/// game lays a level out (read from its loader and checked against the memory of Sunny Villa, Icy Peak, Lost Fleet and
/// Crystal Islands in the emulator, where the computed end matched the game's own end pointer 0x800723AC to the byte):
/// <list type="bullet">
/// <item>the level's code overlay at 0x800743B0 (the whole entry), then sub-file 1 (the ground) straight after it, up to its
/// last non-zero byte rounded up to a word; the area's model file after that (sub-file 2, or 2 + 2n for sub-area n);</item>
/// <item>the object file loads over the picture the model file ends with (the game copies it to texture memory first,
/// 0x8002B340 / 0x80052CAC): the picture's record (x, y, w, h, then the offset of its pixels from the record's +0x10)
/// lies where a word names it — the main area's model file's first word, a sub-area's word after the four blocks that
/// follow its model registrations (sectors, drawing, two more); the object file loads at the pixels, or at the record when
/// the picture is empty (the main area: after the whole model file);</item>
/// <item>after it, room for the level's largest object file (of sub-files 3, 5, 7 and 9, as stored) and 0x3004 bytes of work
/// memory (0x8002C170);</item>
/// <item>from the top down: the end of the memory the game uses (0x801FF800 less the first word of WAD entry 0; 0x801DD110
/// on the release), 0x2C08 bytes of the game's own, then two drawing buffers whose size the executable keeps per level in
/// KB (byte table at 0x80065950: 112 for most levels, 124 Cloud Spires, 144 Spike's Arena and Sorceress's Lair, 149 Scorch's
/// Pit; 0x8002CDD4; in a sub-area each is 4 KB smaller).</item>
/// </list>
/// The room is what lies between the two in the tightest area: about 5 KB (Midnight Mountain) to 690 KB (Bugbot Factory).
/// Every release level fits; added objects may use the room.</summary>
public static class YearOfTheDragonMemory
{
    public const uint OverlayAddress = 0x800743B0, MemoryEnd = 0x801FF800;
    public const int SubAreaBufferSaving = 0x1000, GameReserve = 0x2C08, BufferTableOffset = 0x56150, WorkAfterObjects = 0x3004;
    /// <summary>Logic sub-files the game reserves room for (the largest of them).</summary>
    public static readonly int[] ReservedLogicSubfiles = [3, 5, 7, 9];

    /// <summary>Bytes free between the level's data and its lower drawing buffer in its tightest area, for the level data
    /// entry <paramref name="entry"/> as given (its object files as stored in it).</summary>
    public static int Room(byte[] executable, byte[] wadEntry0, int overlayBytes, YearOfTheDragonLevel level, byte[] entry)
    {
        var subs = YearOfTheDragonAreaData.Subfiles(entry, level.Name);
        int reserved = ReservedLogicSubfiles.Max(k => subs[k].Size);
        return (int)YearOfTheDragonAreas.Of(level).Min(a => LowerBuffer(executable, wadEntry0, level, a) - (LogicAddress(overlayBytes, entry, subs, a) + reserved + WorkAfterObjects));
    }

    // Generated ground has no authored visibility lists. On a long view the HUD can spill into the
    // actor list occupying the last 4 KiB of the same frame (Sunny Villa, Chaos 3379). Grow BOTH
    // frames together, in the loader's whole KiB units, up to a size used by the original game.
    // 'room' is the minimum spare space across the final main area and every side area.
    internal static byte DrawingSize(byte original, int room)
    {
        const int targetKiB = 144;
        int spare = Math.Max(0, room - YearOfTheDragonLevelWriter.MemoryMargin);
        return (byte)Math.Max(original, Math.Min(targetKiB, original + spare / (2 * 1024)));
    }

    /// <summary>Where the lower drawing buffer starts in an area (the address below which the level's data must end); in a
    /// sub-area both buffers are 4 KB smaller (0x8002CDE0).</summary>
    public static long LowerBuffer(byte[] executable, byte[] wadEntry0, YearOfTheDragonLevel level, YearOfTheDragonArea? area = null)
    {
        if (executable.Length <= BufferTableOffset + YearOfTheDragonLevels.Count || wadEntry0.Length < 4) throw new InvalidDataException("The Year of the Dragon executable or its shared data is too short.");
        long top = MemoryEnd - BinaryPrimitives.ReadUInt32LittleEndian(wadEntry0);
        return top - GameReserve - 2L * (executable[BufferTableOffset + level.Index] * 1024 - (area is { Main: false } ? SubAreaBufferSaving : 0));
    }

    /// <summary>Where an area's object file loads.</summary>
    internal static long LogicAddress(int overlayBytes, byte[] entry, (int Offset, int Size)[] subs, YearOfTheDragonArea area)
    {
        long at = OverlayAddress + overlayBytes + Kept(entry.AsSpan(subs[1].Offset, subs[1].Size));
        int models = area.Main ? 2 : 2 + 2 * area.Number;
        var (offset, size) = subs[models];
        if (size < 4) return at + size;
        byte[] file = entry.AsSpan(offset, size).ToArray();
        int I(int o) => BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(o));
        // Where the word naming the picture lies: the file's start (main area), or after the sub-area's four blocks.
        int word = 0;
        if (!area.Main)
        {
            word = I(0) + YearOfTheDragonAreaData.SubAreaRegistrationBytes;
            for (int k = 0; k < 4; k++)
            {
                if (word < 0 || word + 4 > size) return at + size;
                int length = I(word);
                if (length <= 0 || length % 4 != 0 || (long)word + length > size) return at + size;
                word += length;
            }
            if (word + 4 > size) return at + size;
        }
        int record = word + I(word);
        if (I(word) <= 0 || record + 0x14 > size) return at + size;
        int w = I(record + 8), h = I(record + 12), pixels = I(record + 16);
        if (w == 0 || h == 0) return area.Main ? at + size : at + record;
        return pixels >= 0 && record + 0x10L + pixels <= size ? at + record + 0x10 + pixels : at + size;
    }

    /// <summary>A sub-file's data as the game keeps it: up to its last non-zero byte, rounded up to a word.</summary>
    public static int Kept(ReadOnlySpan<byte> sub)
    {
        int last = sub.Length - 1;
        while (last >= 0 && sub[last] == 0) last--;
        return (last + 1 + 3) & ~3;
    }
}
