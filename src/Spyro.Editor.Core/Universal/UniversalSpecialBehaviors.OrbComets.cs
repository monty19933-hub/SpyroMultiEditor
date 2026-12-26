using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Objectives;

namespace Spyro.Editor.Core.Universal;

/// <summary>The burst when an orb is picked up, as Spyro 2 draws it: comets that fly out from the orb, each a star of light
/// with a glowing tail (<see cref="Spyro2OrbLook.CometCount"/> of them, four more every update). Spyro 2's pictures of the
/// star and the glow lie on the strip with the counter's (<see cref="PickupPictures"/>). The level's code keeps only where
/// the orb was: the counter's own age says how far the comets have come, so they take none of the game's particles.</summary>
public static partial class UniversalSpecialBehaviors
{
    // The camera: its turn (five words) and, further on, where it is.
    private const uint CameraTurn = 0x80076DD0;
    private const int CameraPlace = 0x28;
    // The packets' next place and their end; the lists the things in the level are drawn from, by how far away they are.
    private const uint ScenePackets = 0x800757B0, ScenePacketsEnd = 0x80075780, SceneDepths = 0x80075820;
    /// <summary>The nearest and furthest a comet is drawn, in the level's units.</summary>
    internal const int CometNear = 512, CometFar = 0x7F00;
    /// <summary>A comet's packets, and what must still be free for the rest of the picture before one is drawn.</summary>
    internal const int StarPacket = 40, TailPacket = 52, CometBytes = 4 * StarPacket + (Spyro2OrbLook.CometSamples - 1) * TailPacket, CometSpare = 0x1000;
    // The list a packet goes in: 128 units each, and two nearer than the comet (as the game's own sparks).
    private const int CometDepthShift = 7, CometNearer = 2;

    internal static string OrbCometsDraw(string tag) => tag + "_comets";
    private static string OrbCometsOrigin(string tag) => tag + "_comet_origin";

    /// <summary>The pickup's part: where the comets come from.</summary>
    private static void StartOrbComets(Asm a, string tag)
    {
        a.La(T3, OrbCometsOrigin(tag));
        a.I(35, S1, T0, 0x0C); a.I(35, S1, T1, 0x10); a.I(35, S1, T2, 0x14);
        a.I(43, T3, T0, 0); a.I(43, T3, T1, 4); a.I(9, T2, T2, Spyro2OrbLook.Centre); a.I(43, T3, T2, 8);
    }

    private static UniversalAsmPart OrbComets(string tag)
    {
        var c = new NativeCaveAssembler.Block("Spyro 2's orb pickup comets", false);
        uint Number(string register) => (uint)NativeCaveAssembler.Reg[register];
        void Camera(string from, int control) => c.Word(0x48C00000 | Number(from) << 16 | (uint)control << 11);
        // The point in s3 (across and down) and s4 (ahead) as the screen has it: t1 its place, t2 how far away it is.
        void Project()
        {
            c.Word(0x48800000 | Number("s3") << 16).Word(0x48800000 | Number("s4") << 16 | 1 << 11);
            c.Nop().Nop().Word(0x4A180001);
            c.Word(0x48000000 | Number("t1") << 16 | 14 << 11).Word(0x48000000 | Number("t2") << 16 | 19 << 11).Nop();
        }
        string next = tag + "_comet_next", skip = tag + "_comet_skip", star = tag + "_comet_star", side = tag + "_comet_side",
            tail = tag + "_comet_tail", done = tag + "_comets_done", idle = tag + "_comets_idle", link = tag + "_comet_link", first = tag + "_comet_first",
            whole = tag + "_comet_whole";
        var starAt = PickupPictures.Star;
        var glowAt = PickupPictures.Glow;
        const int Additive = 1 << 5;

        // t9: updates since the pickup. The counter has moved its age on by the time this draws.
        c.Label(OrbCometsDraw(tag)).LuiHi("t9", OrbPickupHud.State).LoLoad(0x23, "t9", "t9", OrbPickupHud.State);
        c.Nop().Addiu("t9", "t9", -2).Sltiu("t0", "t9", Spyro2OrbLook.CometUpdates).Beqz("t0", idle).Addiu("sp", "sp", -40);
        for (int k = 0; k < 8; k++) c.Sw("s" + k, 4 * k, "sp");
        c.Sw("ra", 32, "sp");
        c.La("t0", CameraTurn);
        for (int k = 0; k < 5; k++) c.Lw("t" + (k + 1), 4 * k, "t0");
        for (int k = 0; k < 5; k++) Camera("t" + (k + 1), k);
        for (int k = 5; k < 8; k++) Camera("zero", k);
        // s0, s1: from the camera to the orb, in the camera matrix's order (left and up in one word, and ahead).
        c.Lw("t1", CameraPlace, "t0").Lw("t2", CameraPlace + 4, "t0").Lw("t3", CameraPlace + 8, "t0").La("t0", OrbCometsOrigin(tag));
        c.Lw("t4", 0, "t0").Lw("t5", 4, "t0").Lw("t6", 8, "t0").Subu("s1", "t4", "t1");
        c.Subu("s0", "t2", "t5").Subu("t3", "t3", "t6").Sll("t3", "t3", 16).Addu("s0", "s0", "t3");
        c.LuiHi("a0", ScenePackets).LoLoad(0x23, "a0", "a0", ScenePackets).LuiHi("a1", SceneDepths).LoLoad(0x23, "a1", "a1", SceneDepths);
        c.Li("s2", Spyro2OrbLook.CometCount - 1);

        // s6: the comet's age.
        c.Label(next).Srl("t0", "s2", 2).Subu("s6", "t9", "t0").Sltiu("t0", "s6", Spyro2OrbLook.CometLife + 1).Beqz("t0", skip);
        c.LuiHi("t0", ScenePacketsEnd).LoLoad(0x23, "t0", "t0", ScenePacketsEnd);
        c.Nop().Subu("t0", "t0", "a0").Slti("t0", "t0", CometBytes + CometSpare).Bnez("t0", done);
        // t7, t8: what one update moves it by.
        c.La("t0", tag + "_comet_directions").Sll("t1", "s2", 2).Addu("t0", "t0", "t1");
        c.Lb("t8", 0, "t0").Lb("t7", 1, "t0").Lb("t1", 2, "t0").Nop().Sll("t1", "t1", 16).Addu("t7", "t7", "t1");
        c.Mult("t7", "s6").Mflo("s3").Subu("s3", "s0", "s3").Nop().Mult("t8", "s6").Mflo("s4").Addu("s4", "s1", "s4");
        Project();
        // s5: a sixth of the glow's half height, in 256ths of a pixel.
        c.Addiu("t0", "t2", -CometNear).Sltiu("t0", "t0", CometFar - CometNear).Beqz("t0", skip).Lui("t0", Spyro2OrbLook.CometGlow >> 16);
        c.Divu("t0", "t2").Mflo("s5");

        // The star: a quarter, four times over. a2, a3: how far its corners are from its middle.
        c.Sll("a2", "s5", 4).Sll("t0", "s5", 1).Subu("a2", "a2", "t0");
        c.Sll("a3", "a2", 2).Addu("a3", "a3", "a2").Srl("a3", "a3", 11).Sll("a3", "a3", 16).Srl("a2", "a2", 8).Li("t6", 3);
        c.Label(star).Addu("t3", "t1", "a3").Addu("t4", "t1", "a2").Addu("t5", "t3", "a2");
        c.Lui("t0", (int)(StarLight >> 16)).Ori("t0", "t0", (int)(StarLight & 0xFFFF)).Sw("t0", 4, "a0").Sw("t5", 8, "a0");
        c.Lui("t0", starAt.Clut).Ori("t0", "t0", starAt.V << 8 | starAt.U).Sw("t0", 12, "a0").Sw("t3", 16, "a0");
        c.Lui("t0", starAt.Page | Additive).Ori("t0", "t0", starAt.V << 8 | starAt.U + PickupPictures.StarWidth - 1).Sw("t0", 20, "a0").Sw("t4", 24, "a0");
        c.Li("t0", starAt.V + PickupPictures.StarHeight - 1 << 8 | starAt.U).Sw("t0", 28, "a0").Sw("t1", 32, "a0");
        c.Addiu("t0", "t0", PickupPictures.StarWidth - 1).Sw("t0", 36, "a0");
        c.Li("v0", StarPacket).Jal(link).Lui("v1", (StarPacket / 4 - 1) << 8);
        c.Andi("t0", "t6", 1).Bnez("t0", side).Subu("a2", "zero", "a2");
        c.Subu("a3", "zero", "a3");
        c.Label(side).Bnez("t6", star).Addiu("t6", "t6", -1);

        // The tail: from the head back to where the comet was five updates ago, or to where the orb was.
        // s6: how many pieces; s5: a sixth of the height at the head; s7: the colour, one step darker each piece.
        c.Beqz("s6", skip).Sltiu("t0", "s6", Spyro2OrbLook.CometSamples).Bnez("t0", whole).Sll("a2", "s5", 2).Li("s6", Spyro2OrbLook.CometSamples - 1);
        c.Label(whole).Sll("t0", "s5", 1).Addu("a2", "a2", "t0");
        c.Srl("t0", "a2", 8).Sll("t0", "t0", 16).Subu("t3", "t1", "t0").Addu("t4", "t1", "t0");
        c.Lui("s7", (int)(TailLight >> 16)).Ori("s7", "s7", (int)(TailLight & 0xFFFF));
        c.Label(tail).Addu("s3", "s3", "t7").Subu("s4", "s4", "t8").Subu("a2", "a2", "s5");
        c.Sw("s7", 4, "a0").Sw("t3", 8, "a0").Sw("s7", 28, "a0").Sw("t4", 32, "a0");
        c.Lui("t0", (int)(TailFade >> 16)).Ori("t0", "t0", (int)(TailFade & 0xFFFF)).Subu("s7", "s7", "t0");
        Project();
        c.Srl("t0", "a2", 8).Sll("t0", "t0", 16).Subu("t3", "t1", "t0").Addu("t4", "t1", "t0");
        c.Sw("s7", 16, "a0").Sw("t3", 20, "a0").Sw("s7", 40, "a0").Sw("t4", 44, "a0");
        c.Lui("t0", glowAt.Clut).Ori("t0", "t0", glowAt.V << 8 | glowAt.U).Sw("t0", 12, "a0");
        c.Lui("t0", glowAt.Page | Additive).Ori("t0", "t0", glowAt.V << 8 | glowAt.U).Sw("t0", 24, "a0");
        c.Li("t0", glowAt.V + PickupPictures.GlowHeight - 1 << 8 | glowAt.U).Sw("t0", 36, "a0").Sw("t0", 48, "a0");
        c.Li("v0", TailPacket).Jal(link).Lui("v1", (TailPacket / 4 - 1) << 8);
        c.Addiu("s6", "s6", -1).Bnez("s6", tail).Nop();

        c.Label(skip).Bnez("s2", next).Addiu("s2", "s2", -1);
        c.Label(done).LuiHi("t0", ScenePackets).LoLoad(0x2B, "a0", "t0", ScenePackets);
        for (int k = 0; k < 8; k++) c.Lw("s" + k, 4 * k, "sp");
        c.Lw("ra", 32, "sp");
        c.Label(idle).Nop().Jr("ra").Addiu("sp", "sp", 40);

        // Hangs the packet at a0 (v1: its length word, v0: its bytes) in the list for the distance t2, as the game does.
        c.Label(link).Srl("t0", "t2", CometDepthShift).Sltiu("t5", "t0", CometNearer + 1).Beqz("t5", link + "_ahead").Addiu("t0", "t0", -CometNearer).Li("t0", 1);
        c.Label(link + "_ahead").Sll("t0", "t0", 3).Addu("t0", "t0", "a1").Lw("t5", 0, "t0").Sw("v1", 0, "a0");
        c.Beqz("t5", first).Sw("a0", 0, "t0");
        c.Sh("a0", 0, "t5").Srl("t0", "a0", 16).Sb("t0", 2, "t5").Jr("ra").Addu("a0", "a0", "v0");
        c.Label(first).Sw("a0", 4, "t0").Jr("ra").Addu("a0", "a0", "v0");

        c.Label(OrbCometsOrigin(tag)).Word(0).Word(0).Word(0);
        c.Label(tag + "_comet_directions").Bytes(Spyro2OrbLook.PickupVelocities());
        return OverlayPart(c);
    }

    // Colours with the packet's kind in the top byte: a see-through textured four-cornered piece, plain or shaded.
    private const uint StarLight = 0x2E000000 | Spyro2OrbLook.CometStar, TailLight = 0x3E000000 | Spyro2OrbLook.CometTail,
        TailFade = Spyro2OrbLook.CometTail / (Spyro2OrbLook.CometSamples - 1);

    /// <summary>What a level draws each frame once the counters are drawn: its signs, then the comets.</summary>
    internal static UniversalAsmPart SignsAndComets(string label, string signs, string tag)
    {
        var c = new NativeCaveAssembler.Block("signs and comets", false);
        c.Label(label).Addiu("sp", "sp", -24).Sw("ra", 16, "sp").Jal(signs).Nop();
        c.Lw("ra", 16, "sp").Nop().J(OrbCometsDraw(tag)).Addiu("sp", "sp", 24);
        return OverlayPart(c);
    }
}
