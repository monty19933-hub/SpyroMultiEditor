using System.Buffers.Binary;
using Spyro.Editor.Core.Exporting;

namespace Spyro.Editor.Core.YearOfTheDragon;

/// <summary>The editor's code that keeps a sub-area doorway's condition on a new ground (Year of the Dragon, USA Rev 1):
/// in the game a friend's doorway, or one Moneybags keeps, is shut by a piece of the old ground that the level's code
/// opens (a moving door), so on a new ground nothing would shut it. A doorway with a condition has it in its portal
/// record's byte +0x50 (<see cref="YearOfTheDragonSubDoorways.GateByte"/>; 0xFF, none, in every release portal): 0x80 |
/// row for Moneybags' price-table row paid (0x80066F84 + 4 x row: price, then the paid half-word), 0xC0 | level for that
/// friend's level's first egg (the egg bits 0x800703E0 + level, bit 0: what the friends' signs and door openers read).
/// The level's class table sends the portal class (0x3FE) to <see cref="Program"/>'s Gate, which goes on to the game's
/// own portal code unless the condition is unmet (then the portal does nothing this frame: Spyro walks through the frame,
/// and the sign or Moneybags beside it says why). The program lives at the end of the level's code overlay in one whole
/// sector added after the release's last (as the objectives' program: past the overlay's end word, unscrambled, outside
/// the code the game checks); the class table lies past the checked code too.</summary>
public static class YearOfTheDragonDoorGates
{
    public const uint OverlayBase = YearOfTheDragonObjectiveCode.OverlayBase;
    /// <summary>The program's first word ("GAT1").</summary>
    public const uint Magic = 0x31544147;
    public const uint EggBits = 0x800703E0, PriceTable = 0x80066F84;
    public const int Sector = 2048;

    private static uint U32(byte[] b, int at) => BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(at));

    /// <summary>The program put together to run at <paramref name="at"/>, going on to the game's portal code at
    /// <paramref name="portal"/>.</summary>
    internal static uint[] Program(uint at, uint portal)
    {
        var asm = new NativeCaveAssembler();
        var c = asm.Code("Gates");
        c.Word(Magic);
        c.Label("Gate");
        c.Lbu("t0", YearOfTheDragonSubDoorways.GateByte, "a0").Li("t1", YearOfTheDragonSubDoorways.NoGate);
        c.Beq("t0", "t1", "Portal").Andi("t2", "t0", 0xC0);
        c.Li("t3", YearOfTheDragonSubDoorways.PaidGate).Beq("t2", "t3", "Paid").Andi("t4", "t0", 0x3F);
        c.Li("t3", YearOfTheDragonSubDoorways.FriendGate).Bne("t2", "t3", "Portal").Nop();
        // A friend's level's first egg.
        c.La("t5", EggBits).Addu("t5", "t5", "t4").Lbu("t6", 0, "t5").Nop().Andi("t6", "t6", 1);
        c.Beqz("t6", "Shut").Nop().B("Portal").Nop();
        // Moneybags' row paid.
        c.Label("Paid").Sll("t5", "t4", 2).La("t6", PriceTable + 2).Addu("t6", "t6", "t5").Lhu("t7", 0, "t6").Nop();
        c.Beqz("t7", "Shut").Nop();
        c.Label("Portal").J(portal).Nop();
        c.Label("Shut").Jr("ra").Nop();
        c.Address = at;
        Dictionary<string, uint> labels = [];
        foreach (var b in asm.Blocks)
        {
            labels.Add(b.Name, b.Address);
            foreach (var (name, index) in b.Labels) labels.Add(name, b.Address + 4 * (uint)index);
        }
        return [.. c.Encode(labels)];
    }

    /// <summary>Whether the overlay already carries the program.</summary>
    public static bool Carries(byte[] overlay)
    {
        for (int start = overlay.Length - Sector; start >= Sector; start -= Sector)
            if (U32(overlay, start) == Magic) return true;
        return false;
    }

    /// <summary>A level's overlay (a whole number of sectors) with the program appended in one sector and the portal class's
    /// entry sent to it (the same overlay when it carries it already).</summary>
    public static byte[] AddToOverlay(byte[] overlay, string name)
    {
        if (Carries(overlay)) return overlay;
        if (overlay.Length % Sector != 0) throw new InvalidDataException($"{name}'s code is not a whole number of sectors.");
        uint portal = YearOfTheDragonForeignWriter.ClassTable(overlay, name, out _)[YearOfTheDragonSubDoorways.PortalClass];
        if (portal < OverlayBase || portal >= OverlayBase + (uint)overlay.Length)
            throw new InvalidDataException($"{name}'s code has no doorway code where the game keeps it.");
        uint at = OverlayBase + (uint)overlay.Length;
        var words = Program(at, portal);
        byte[] result = new byte[overlay.Length + Sector];
        overlay.CopyTo(result, 0);
        for (int i = 0; i < words.Length; i++) BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(overlay.Length + 4 * i), words[i]);
        return YearOfTheDragonForeignWriter.WithClassTable(result, name, new Dictionary<int, uint> { [YearOfTheDragonSubDoorways.PortalClass] = at + 4 });
    }

    /// <summary>Whether a new ground's doorways keep any condition (their overlay then needs the program).</summary>
    public static bool Needed(YotdNewGround? ground) => ground?.SubDoors?.Any(r => r.Length > 18 && r[18] != YearOfTheDragonSubDoorways.NoGate) == true;
}
