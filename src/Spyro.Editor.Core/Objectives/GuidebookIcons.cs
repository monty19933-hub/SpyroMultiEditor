using System.Buffers.Binary;
using Spyro.Editor.Core.Exporting;

namespace Spyro.Editor.Core.Objectives;

/// <summary>Small coloured badges beside the imported reward counts. The menu still sets the
/// text, its position, and its completion colour. Only use verified spare overlay bytes and
/// the active frame's own primitive pool. A full overlay or a busy frame keeps its text.</summary>
internal static class GuidebookIcons
{
    private const int Tiles = 8, Step = 14;
    internal const uint SecondLink = 0x8001B390, ThirdLink = 0x8004E77C;

    internal static bool Install(byte[] overlay, uint origin, uint draw, int start, int limit, bool third)
    {
        if (start < 0 || start >= limit || limit > overlay.Length || start % 4 != 0) return false;
        uint at = origin + (uint)start;
        var code = Program(at, third);
        if (start + 4 * code.Length > limit || overlay.AsSpan(start, code.Length * 4).IndexOfAnyExcept((byte)0) >= 0) return false;
        var call = overlay.AsSpan((int)(draw - origin), 4);
        uint opcode = third ? 0x08000000u : 0x0c000000u;
        if (BinaryPrimitives.ReadUInt32LittleEndian(call) != (opcode | ((third ? YearOfTheDragon.YearOfTheDragonObjectiveCode.DrawText :
            Spyro2.Spyro2ObjectiveExe.DrawText) >> 2 & 0x03ffffff))) return false;
        for (int i = 0; i < code.Length; i++) BinaryPrimitives.WriteUInt32LittleEndian(overlay.AsSpan(start + i * 4), code[i]);
        BinaryPrimitives.WriteUInt32LittleEndian(call, opcode | (at >> 2 & 0x03ffffff));
        return true;
    }

    // Same ABI as the native draw. A combined line gets both badges, in the order of the labels.
    internal static uint[] Program(uint address, bool third)
    {
        var c = new NativeCaveAssembler().Code("GuidebookBadges");
        uint cursor = third ? 0x8006C744 : Spyro2.Spyro2FlyIn.PrimitivePointer;
        uint draw = third ? YearOfTheDragon.YearOfTheDragonObjectiveCode.DrawText : Spyro2.Spyro2ObjectiveExe.DrawText;
        c.La("t0", cursor).Lw("t1", 0, "t0").Lw("t2", 4, "t0");
        c.Beqz("t1", "TextOnly").Addiu("t3", "t1", 48 * Tiles + 512);
        c.Sltu("t2", "t2", "t3").Bnez("t2", "TextOnly").Lbu("t2", 0, "a0");
        c.Li("t3", 'D').Li("t4", Tiles).La("t5", "Badges").Addiu("t6", "a1", -2 * Step);
        c.Bne("t2", "t3", "Position").Addiu("t7", "t5", Tiles * 8);
        c.Move("t7", "t5").Move("t8", "a0").Li("t3", third ? 'O' : 'E');
        c.Label("More").Lbu("t2", 0, "t8").Addiu("t8", "t8", 1);
        c.Beq("t2", "t3", "Both").Nop().Bnez("t2", "More").Nop();
        c.B("Position").Addiu("t6", "t6", Step);
        c.Label("Both").Li("t4", 2 * Tiles);
        c.Label("Position").Sll("t2", "a2", 16).Addu("t6", "t6", "t2");
        // The Guidebook animates page turns by walking the primitive buffer (0x8004BFC0).
        // It steps 24 bytes for 5-word primitives and 40 for all others. A batch of tiles
        // would strand this loop past the end of the buffer. Use separate flat quads.
        // The two US link functions have the same leaf code. Only at, v1 and a0 change.
        c.Addiu("sp", "sp", -24).Sw("ra", 20, "sp").Sw("a0", 16, "sp");
        c.Lui("t5", 0xff).Ori("t5", "t5", 0xff).Lui("t9", 0x0500);
        c.Label("Quad").Lw("t3", 0, "t7").Lw("t8", 4, "t7").Sw("t3", 4, "t1").Sw("t9", 0, "t1");
        c.And("t3", "t8", "t5").Addu("t3", "t3", "t6").Sw("t3", 8, "t1");
        c.Srl("t8", "t8", 8).And("t8", "t8", "t5").Andi("t2", "t8", 255);
        c.Addu("t8", "t3", "t8").Addu("t3", "t3", "t2").Sw("t3", 12, "t1");
        c.Subu("t3", "t8", "t2").Sw("t3", 16, "t1").Sw("t8", 20, "t1");
        c.Jal(third ? ThirdLink : SecondLink).Move("a0", "t1");
        c.Addiu("t7", "t7", 8).Addiu("t4", "t4", -1).Bnez("t4", "Quad").Addiu("t1", "t1", 24);
        c.Sw("t1", 0, "t0").Lw("ra", 20, "sp").Lw("a0", 16, "sp").Addiu("sp", "sp", 24);
        c.Label("TextOnly").J(draw).Nop();
        c.Label("Badges");
        int shift = 0;
        void Tile(int x, int y, int w, int h, uint rgb) =>
            c.Word(0x28000000u | (rgb & 255) << 16 | (rgb & 0xff00) | rgb >> 16)
             .Word((uint)(x + shift | w << 8 | y << 16 | h << 24));
        // Crystal dragon in profile, with raised wing, gold horn and a bright eye.
        Tile(2, 5, 7, 5, 0x146956); Tile(0, 2, 3, 5, 0x268672); Tile(2, 4, 3, 4, 0x58c5a0);
        Tile(6, 2, 4, 6, 0x279778); Tile(8, 4, 4, 3, 0x68dbac); Tile(5, 0, 2, 3, 0xf3b636);
        Tile(8, 3, 1, 1, 0xffffff); Tile(3, 9, 7, 2, 0x734927);
        shift = Step;
        if (third)
        {
            Tile(3, 0, 6, 11, 0x136241); Tile(1, 2, 10, 7, 0x166946); Tile(2, 1, 8, 8, 0x32ab54);
            Tile(3, 2, 5, 5, 0x70e667); Tile(1, 5, 10, 2, 0xf4ad31); Tile(6, 0, 2, 11, 0xe39824);
            Tile(3, 2, 2, 2, 0xffffcd); Tile(6, 5, 2, 1, 0xffed91);
        }
        else
        {
            Tile(4, 0, 4, 11, 0x9a6696); Tile(2, 3, 8, 7, 0xa775b3); Tile(3, 2, 6, 7, 0xffe9cc);
            Tile(4, 1, 4, 5, 0xfff9db); Tile(2, 5, 7, 3, 0xffebde); Tile(4, 3, 2, 2, 0xad58b2);
            Tile(7, 6, 2, 2, 0xbc69be); Tile(3, 7, 2, 2, 0x9b4c9a);
        }
        if (c.Length != 4 * c.Labels["Badges"] + 2 * Tiles * 8) throw new InvalidOperationException("Guidebook tile count changed.");
        c.Address = address;
        return c.Encode(c.Labels.ToDictionary(e => e.Key, e => address + (uint)(4 * e.Value)));
    }
}
