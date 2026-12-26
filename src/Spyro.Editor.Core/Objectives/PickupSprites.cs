using Spyro.Editor.Core.Exporting;

namespace Spyro.Editor.Core.Objectives;

/// <summary>The drawing code Spyro the Dragon and Year of the Dragon share for the pictures of <see cref="PickupPictures"/>:
/// Spyro 2's counter where that game puts it (its code at 0x80052F80), and one picture as a plain sprite. Both games keep the
/// next free packet at a pointer and take a finished packet through a routine of their own (AddPrim).</summary>
internal static class PickupSprites
{
    /// <summary>A sprite's packet: a link, the texture page, and the sprite's four words.</summary>
    internal const int PacketBytes = 24;

    internal static uint Pair(int high, int low) => unchecked((uint)((high << 16) + low));

    internal static NativeCaveAssembler.Block Const(NativeCaveAssembler.Block c, string register, uint value)
    {
        if (value <= 0x7FFF) return c.Li(register, (int)value);
        c.Lui(register, (int)(value >> 16));
        return (value & 0xFFFF) == 0 ? c : c.Ori(register, register, (int)(value & 0xFFFF));
    }

    /// <summary>The counter: s0 the orb's middle (its row in the high half, its column in the low one, as packets have them),
    /// s1 the count. Uses s2; moves the orb's turn (a byte <paramref name="yaw"/> after <paramref name="state"/>) one step on.</summary>
    internal static void EmitCounter(NativeCaveAssembler.Block c, string state, int yaw)
    {
        // ORBS, or its first three letters for one orb.
        c.Li("t0", 1).Lui("a1", Spyro2OrbPictures.LetterHeight).Bne("s1", "t0", "Word").Addiu("a1", "a1", PickupPictures.WordWidth);
        c.Addiu("a1", "a1", PickupPictures.OrbWordWidth - PickupPictures.WordWidth);
        c.Label("Word");
        Const(c, "a0", Pair(Spyro2OrbPictures.WordY, Spyro2OrbPictures.LetterX[0])).Addu("a0", "a0", "s0");
        Const(c, "a2", PickupPictures.Word.Corner).Jal("Sprite").Li("a3", PickupPictures.Word.Page);
        // The count, its last digit first.
        Const(c, "s2", Pair(Spyro2OrbPictures.DigitY, Spyro2OrbPictures.DigitX)).Addu("s2", "s2", "s0");
        c.Label("Digits").Li("t0", 10).Divu("s1", "t0").Mflo("s1").Mfhi("t1");
        c.Sll("t2", "t1", 3).Sll("t1", "t1", 4).Addu("t1", "t1", "t2");          // a digit's column: 24 each
        Const(c, "a2", PickupPictures.Digit(0).Corner).Addu("a2", "a2", "t1");
        Const(c, "a1", Pair(Spyro2OrbPictures.DigitHeight, Spyro2OrbPictures.DigitWidth)).Move("a0", "s2").Jal("Sprite").Li("a3", PickupPictures.Digit(0).Page);
        c.Bnez("s1", "Digits").Addiu("s2", "s2", Spyro2OrbPictures.DigitTensX);
        c.La("t0", state).Lbu("a1", yaw, "t0").Nop().Addiu("a1", "a1", Spyro2OrbLook.HudYawPerUpdate).Sb("a1", yaw, "t0");
        Const(c, "a0", Pair(Spyro2OrbPictures.OrbTop - Spyro2OrbPictures.MiddleY, Spyro2OrbPictures.OrbLeft - Spyro2OrbPictures.MiddleX)).Addu("a0", "a0", "s0");
        c.Jal("Orb").Andi("a1", "a1", 0xFF);
    }

    /// <summary>Orb: a0 its corner (row, column), a1 its turn (0-255). Sprite: a0 the corner, a1 the size, a2 the picture's
    /// corner and colours, a3 its page; the picture as it is, over everything drawn so far.</summary>
    internal static void EmitSprites(NativeCaveAssembler.Block c, uint packetPointer, uint addPrim)
    {
        if (PickupPictures.OrbTurns != 32 || Spyro2OrbPictures.OrbWidth != 50) throw new InvalidOperationException("The orb's pictures changed.");
        c.Label("Orb").Srl("a1", "a1", 3).Li("t0", PickupPictures.OrbsPerPage).Divu("a1", "t0").Sll("a2", "a1", 16);
        Const(c, "t1", PickupPictures.Orb(0).Corner).Addu("a2", "a2", "t1").Mfhi("t0").Mflo("a3");
        c.Sll("t1", "t0", 5).Addu("a2", "a2", "t1").Sll("t1", "t0", 4).Addu("a2", "a2", "t1").Sll("t1", "t0", 1).Addu("a2", "a2", "t1");
        c.Addiu("a3", "a3", PickupPictures.Orb(0).Page);
        Const(c, "a1", Pair(Spyro2OrbPictures.OrbHeight, Spyro2OrbPictures.OrbWidth));
        c.Label("Sprite").LuiHi("t0", packetPointer).LoLoad(0x23, "t1", "t0", packetPointer).Lui("t2", 0x0500).Sw("t2", 0, "t1");
        Const(c, "t2", 0xE1000600).Or("t2", "t2", "a3").Sw("t2", 4, "t1").Lui("t2", 0x6500).Sw("t2", 8, "t1");
        c.Sw("a0", 12, "t1").Sw("a2", 16, "t1").Sw("a1", 20, "t1").Addiu("t2", "t1", PacketBytes).LoLoad(0x2B, "t2", "t0", packetPointer);
        c.J(addPrim).Move("a0", "t1");
    }
}
