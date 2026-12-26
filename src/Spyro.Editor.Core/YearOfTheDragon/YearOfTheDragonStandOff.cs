using System.Buffers.Binary;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Objectives;

namespace Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Spyro stands off from the dragon he frees (<see cref="SceneFacing.EmitStandOff"/>). A level's dragons go through this
/// routine before their own update (<see cref="YearOfTheDragonObjectiveCode"/>'s UpdateDragon). It lies in space the level's code has
/// left over, else in the sector every level shares (<see cref="YearOfTheDragonCompactRescueHud"/>), else, where that is taken and
/// the level's memory allows, in a sector of its own before its other scene code.</summary>
internal static class YearOfTheDragonStandOff
{
    private const uint Magic = 0x46464F53; // SOFF: a sector of its own

    internal static readonly int Bytes = 4 * Words(0x80100000).Length;

    /// <summary>The routine at <paramref name="address"/> (a0: the dragon; ra: the game's return address, as at
    /// UpdateDragon; t9: the level's Update, in words from its overlay's start).</summary>
    internal static uint[] Words(uint address)
    {
        const int stack = 32;
        var c = new NativeCaveAssembler().Code("DragonStandOff");
        c.Address = address;
        c.Addiu("sp", "sp", -stack).Sw("ra", 16, "sp").Sw("t9", 20, "sp").Sw("a0", 24, "sp");
        c.Lbu("t0", 0x48, "a0").Nop().Addiu("t0", "t0", -DragonRescueAppearance.State).Sltiu("t0", "t0", 0x80 - DragonRescueAppearance.State);
        c.Beqz("t0", "Update").Nop().Jal("StandOff").Li("a1", SceneFacing.DragonMark);
        // On to the level's own update, with the dragon's kind (t9 = 0).
        c.Label("Update").Lw("t9", 20, "sp").LuiHi("t8", YearOfTheDragonObjectiveCode.OverlayBase).Sll("t9", "t9", 2).Addu("t8", "t8", "t9");
        c.LoLoad(0x09, "t8", "t8", YearOfTheDragonObjectiveCode.OverlayBase).Lw("ra", 16, "sp").Lw("a0", 24, "sp").Move("t9", "zero");
        c.Jr("t8").Addiu("sp", "sp", stack);
        SceneFacing.EmitStandOff(c, SceneFacing.YearOfTheDragon, "StandOff");
        return c.Encode(c.Labels.ToDictionary(p => p.Key, p => address + 4u * (uint)p.Value));
    }

    internal static void Write(byte[] code, int at, uint address)
    {
        uint[] words = Words(address);
        for (int i = 0; i < words.Length; i++) BinaryPrimitives.WriteUInt32LittleEndian(code.AsSpan(at + 4 * i), words[i]);
    }

    /// <summary>The level's code with a sector more that holds the routine, and the routine's address.</summary>
    internal static (byte[] Overlay, uint Routine) AddSector(byte[] overlay)
    {
        byte[] result = new byte[overlay.Length + YearOfTheDragonObjectiveCode.Sector];
        overlay.CopyTo(result, 0);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(overlay.Length), Magic);
        uint routine = YearOfTheDragonObjectiveCode.OverlayBase + (uint)overlay.Length + 4;
        Write(result, overlay.Length + 4, routine);
        return (result, routine);
    }

    internal static byte[] StripSector(byte[] overlay, out bool carried)
    {
        int start = overlay.Length - YearOfTheDragonObjectiveCode.Sector;
        carried = start >= YearOfTheDragonObjectiveCode.Sector && BinaryPrimitives.ReadUInt32LittleEndian(overlay.AsSpan(start)) == Magic;
        return carried ? overlay.AsSpan(0, start).ToArray() : overlay;
    }

    /// <summary>The end of the first of an overlay's spare spaces that holds the routine (0: none). A space is what is left between
    /// two parts of the code: its bytes from the chosen place on are all unused.</summary>
    internal static int Place(byte[] overlay, IEnumerable<(int From, int To)> spaces)
    {
        foreach (var (from, to) in spaces)
        {
            int at = (Math.Min(to, overlay.Length) - Bytes) & ~3;
            if (from > 0 && at >= from && overlay.AsSpan(at, Bytes).IndexOfAnyExcept((byte)0) < 0) return at;
        }
        return 0;
    }

    /// <summary>Takes the routine out of a level's own padding again (the extra homeworld puts a level's code together anew).</summary>
    internal static void Clear(byte[] overlay)
    {
        int at = YearOfTheDragonRescueCamera.UncheckedTailAt(overlay, 4);
        if (at < 0) return;
        int end = (at + YearOfTheDragonObjectiveCode.Sector - 1) / YearOfTheDragonObjectiveCode.Sector * YearOfTheDragonObjectiveCode.Sector;
        for (; at + Bytes <= end; at += 4)
        {
            uint[] words = Words(YearOfTheDragonObjectiveCode.OverlayBase + (uint)at);
            if (BinaryPrimitives.ReadUInt32LittleEndian(overlay.AsSpan(at)) != words[0]) continue;
            bool same = true;
            for (int i = 1; same && i < words.Length; i++) same = BinaryPrimitives.ReadUInt32LittleEndian(overlay.AsSpan(at + 4 * i)) == words[i];
            if (same) { overlay.AsSpan(at, Bytes).Clear(); return; }
        }
    }
}
