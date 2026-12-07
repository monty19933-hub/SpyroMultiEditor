using System.Buffers.Binary;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>How much memory a Spyro 2 level leaves free when it runs (USA), worked out the way the game lays a level
/// out (checked in the emulator against Glimmer, Aquaria Towers and Colossus):
/// <list type="bullet">
/// <item>the level's code overlay at 0x8006D264, then sub-file 1 straight after it (at 0x8006D264 + the overlay
/// entry's size), sub-file 2 after sub-file 1's data and sub-file 3 after sub-file 2's data (the data ends at the last
/// non-zero byte, rounded up to a word: the zero padding is not kept);</item>
/// <item>after sub-file 3's fix-up list: 4,096 bytes of object grid and 0x2004 bytes of work memory (0x8001D3DC); in an
/// attract-mode demo the recorded input is copied after those;</item>
/// <item>from the top down: the end of memory the game uses (0x801FF800, less the first word of WAD entry 0 and 11,272
/// bytes; 0x801DA444 on the release), then two drawing buffers whose size the executable keeps per level in KB (table
/// at 0x80061BB8: 112 for most levels, 128 Autumn Plains, 144 Gulp's Overlook, 160 Ripto's Arena; 0x8004D158).</item>
/// </list>
/// The room is what lies between the two: 7 KB (Aquaria Towers, Mystic Marsh) to 468 KB (Crush's Dungeon). Every
/// release level fits; edits may use the room.</summary>
public static class Spyro2Memory
{
    public const uint OverlayAddress = 0x8006D264, MemoryEnd = 0x801FF800;
    public const int TopReserve = 11272, BufferTableOffset = 0x523B8, WorkAfterFixups = 0x3004;

    /// <summary>Bytes free between the level's data (with its object file's work memory and any demo input) and the
    /// lower drawing buffer, for the level's data entry <paramref name="entry"/> as given.</summary>
    public static int Room(byte[] executable, byte[] wadEntry0, int overlayBytes, Spyro2Level level, byte[] entry)
    {
        if (executable.Length <= BufferTableOffset + Spyro2Levels.Count || wadEntry0.Length < 4) throw new InvalidDataException("The Spyro 2 executable or its shared data is too short.");
        long top = MemoryEnd - BinaryPrimitives.ReadUInt32LittleEndian(wadEntry0) - TopReserve;
        long low = top - 2L * executable[BufferTableOffset + level.TemplateIndex] * 1024;
        return (int)(low - End(overlayBytes, level, entry));
    }

    /// <summary>The address after the level's data and its object file's work memory.</summary>
    public static long End(int overlayBytes, Spyro2Level level, byte[] entry)
    {
        var subs = Spyro2LevelData.Subfile(entry, level.Name);
        long at = OverlayAddress + overlayBytes;
        at += Kept(entry.AsSpan(subs[1].Offset, subs[1].Size));
        at += Kept(entry.AsSpan(subs[2].Offset, subs[2].Size));
        var logic = Spyro2LogicFile.Parse(entry.AsSpan(subs[3].Offset, subs[3].Size).ToArray(), level.Name);
        return at + logic.MemoryBytes(demo: true);
    }

    /// <summary>A sub-file's data as the game keeps it: up to its last non-zero byte, rounded up to a word.</summary>
    public static int Kept(ReadOnlySpan<byte> sub)
    {
        int last = sub.Length - 1;
        while (last >= 0 && sub[last] == 0) last--;
        return (last + 1 + 3) & ~3;
    }
}
