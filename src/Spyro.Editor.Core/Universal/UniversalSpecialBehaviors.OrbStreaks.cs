using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Objectives;

namespace Spyro.Editor.Core.Universal;

public static partial class UniversalSpecialBehaviors
{
    private const uint ParticleArena = 0x80075824, FirstFreeParticle = 0x80075738;
    private const uint AllocateParticle = 0x80053570, ReleaseParticle = 0x80053608;
    private const int ParticleBytes = 32, ParticleArenaBytes = 0x2000, LineKind = 4;
    // Every certified native updater skips this type. The renderer dispatches on the kind byte.
    private const int OrbLine = (LineKind << 8) | 0xFE;
    private const int StreakTag = 0xA0, AgeMask = 0x1F;
    private const uint RotateStreakView = 0x80017110;
    private const int Fraction = 2, Head = 4, Tail = 10, HeadColour = 16, TailColour = 20,
        Origin = 24, Direction = 30, StreakAge = 31;
    private const uint HeadGold = 0x50000000 | Spyro2OrbLook.PickupGold, TailGold = 0x02105050;

    private static string OrbStreakTick(string tag) => tag + "_streak_tick";
    private static string OrbStreakSpawn(string tag) => tag + "_streak_spawn";

    private static UniversalAsmPart OrbStreaks(string tag)
    {
        var c = new NativeCaveAssembler.Block("Spyro 1 orb pickup trails", false);
        EmitOrbStreakSpawn(c, tag);
        EmitOrbStreakTick(c, tag);
        c.Label(tag + "_streak_count").Word(0);
        c.Label(tag + "_streak_directions").Bytes(Spyro2OrbLook.PickupVelocities());
        return OverlayPart(c);
    }

    private static void EmitOrbStreakSpawn(NativeCaveAssembler.Block c, string tag)
    {
        string next = tag + "_streak_spawn_next", done = tag + "_streak_spawn_done";
        c.Label(OrbStreakSpawn(tag)).Addiu("sp", "sp", -40).Sw("ra", 32, "sp").Sw("s0", 16, "sp")
            .Sw("s1", 20, "sp").Sw("s2", 24, "sp").Sw("s3", 28, "sp");
        c.Move("s0", "a0").La("s3", tag + "_streak_count").Li("s2", OrbGlowSparkles);
        // Include the orb record so stacked placements scatter in different directions without changing the game's RNG.
        c.Lw("t0", 0x0C, "s0").Lw("t1", 0x10, "s0").Lbu("s1", Spyro2OrbLook.StateOffset, "s0");
        c.Xor("t0", "t0", "t1").Srl("t0", "t0", 5).Sll("s1", "s1", 2).Addu("s1", "s1", "t0");
        c.Srl("t1", "s0", 3).Addu("s1", "s1", "t1");

        c.Label(next).Lw("t0", 0, "s3").LuiHi("t1", ParticleArena);
        c.Sltiu("t0", "t0", Spyro2OrbLook.PickupTrailSlots).Beqz("t0", done).LoLoad(0x23, "t2", "t1", ParticleArena);
        c.LoLoad(0x23, "t1", "t1", FirstFreeParticle).Beqz("t2", done).Nop();
        // At capacity the native allocator evicts a random particle. Leave those effects alone.
        c.Subu("t1", "t1", "t2").Sltiu("t1", "t1", ParticleArenaBytes).Beqz("t1", done).Nop();
        c.Jal(AllocateParticle).Li("a0", LineKind);
        c.Li("t0", OrbLine).Sw("t0", 0, "v0").Move("t2", "zero");
        // Keep the world centre in the line record's spare data. A new line has no length.
        c.Sw("zero", Head, "v0").Sw("zero", Head + 4, "v0").Sw("zero", Head + 8, "v0");
        for (int axis = 0; axis < 3; axis++)
        {
            c.Lw("t0", 0x0C + 4 * axis, "s0").Nop();
            if (axis == 2) c.Addiu("t0", "t0", Spyro2OrbLook.Centre);
            c.Andi("t1", "t0", 3).Sll("t1", "t1", 2 * axis).Or("t2", "t2", "t1").Sra("t0", "t0", 2);
            c.Sh("t0", Origin + 2 * axis, "v0");
        }
        c.Sb("t2", Fraction, "v0");
        c.Lui("t0", (int)(HeadGold >> 16)).Ori("t0", "t0", (int)(HeadGold & 0xFFFF)).Sw("t0", HeadColour, "v0");
        c.Lui("t0", (int)(TailGold >> 16)).Ori("t0", "t0", (int)(TailGold & 0xFFFF)).Sw("t0", TailColour, "v0");
        c.Andi("t0", "s1", Spyro2OrbLook.PickupDirections - 1).Sb("t0", Direction, "v0");
        c.Lw("t2", 0, "s3").Li("t0", StreakTag).Sb("t0", StreakAge, "v0");
        c.Addiu("t2", "t2", 1).Sw("t2", 0, "s3");
        c.Addiu("s2", "s2", -1).Bnez("s2", next).Addiu("s1", "s1", 1);

        c.Label(done).Lw("ra", 32, "sp").Lw("s0", 16, "sp").Lw("s1", 20, "sp").Lw("s2", 24, "sp")
            .Lw("s3", 28, "sp").Jr("ra").Addiu("sp", "sp", 40);
    }

    private static void EmitOrbStreakTick(NativeCaveAssembler.Block c, string tag)
    {
        string next = tag + "_streak_next", row = tag + "_streak_row", step = tag + "_streak_vertex",
            release = tag + "_streak_release", finish = tag + "_streak_finish", done = tag + "_streak_done",
            lost = tag + "_streak_reset", alive = tag + "_streak_alive", releaseRow = tag + "_streak_release_row";
        c.Label(OrbStreakTick(tag)).La("t0", tag + "_streak_count").Lw("t1", 0, "t0").LuiHi("t2", ParticleArena);
        c.Beqz("t1", done).LoLoad(0x23, "t2", "t2", ParticleArena);
        c.Nop().Beqz("t2", lost).Nop();
        c.Addiu("sp", "sp", -40).Sw("ra", 32, "sp").Sw("s0", 16, "sp").Sw("s1", 20, "sp")
            .Sw("s2", 24, "sp").Sw("s3", 28, "sp");
        c.Move("s0", "t2").Addiu("s1", "t2", ParticleArenaBytes).Move("s2", "zero");

        // Scan through holes to the native end marker. A stock effect may reclaim a row between updates.
        c.Label(row).Lhu("t0", 0, "s0").Li("t1", OrbLine).Srl("t2", "t0", 8).Li("t3", 0xFF);
        c.Beq("t2", "t3", finish).Nop();
        c.Bne("t0", "t1", next).Lbu("s3", StreakAge, "s0");
        c.Li("t1", StreakTag).Andi("t0", "s3", 0xFF ^ AgeMask).Bne("t0", "t1", next).Andi("s3", "s3", AgeMask);
        c.Addiu("s3", "s3", 1).Sltiu("t0", "s3", Spyro2OrbLook.PickupTrailLife + 1);
        c.Beqz("t0", release).Move("a0", "s0");
        c.Ori("t0", "s3", StreakTag).Sb("t0", StreakAge, "s0").Move("a2", "s3");
        c.Jal(step).Addiu("a1", "s0", Head);
        // The tail closes on the head in its final five updates, before the line slot retires.
        string taper = tag + "_streak_taper";
        c.Slti("t0", "s3", Spyro2OrbLook.PickupTrailLife + 1 - Spyro2OrbLook.PickupTrailSamples)
            .Bnez("t0", taper).Addiu("a2", "s3", 1 - Spyro2OrbLook.PickupTrailSamples);
        c.Sll("a2", "s3", 1).Addiu("a2", "a2", -Spyro2OrbLook.PickupTrailLife);
        c.Label(taper).Slti("t0", "a2", 0);
        c.Beqz("t0", alive).Move("a0", "s0");
        c.Move("a2", "zero");
        c.Label(alive).Jal(step).Addiu("a1", "s0", Tail);
        c.B(next).Addiu("s2", "s2", 1);
        // The native release can move the end marker behind this row. Remember whether this was its tail.
        c.Label(release).Addiu("t0", "s0", ParticleBytes).Beq("t0", "s1", releaseRow).Li("s3", 0xFF);
        c.Lbu("s3", 1, "t0").Nop();
        c.Label(releaseRow).Jal(ReleaseParticle).Nop();
        c.Li("t0", 0xFF).Beq("s3", "t0", finish).Nop();
        c.Label(next).Addiu("s0", "s0", ParticleBytes).Bne("s0", "s1", row).Nop();
        c.Label(finish).La("t0", tag + "_streak_count").Sw("s2", 0, "t0");
        c.Lw("ra", 32, "sp").Lw("s0", 16, "sp").Lw("s1", 20, "sp").Lw("s2", 24, "sp")
            .Lw("s3", 28, "sp").Jr("ra").Addiu("sp", "sp", 40);
        c.Label(lost).Sw("zero", 0, "t0");
        c.Label(done).Jr("ra").Nop();

        EmitOrbStreakVertex(c, tag, step);
    }

    private static void EmitOrbStreakVertex(NativeCaveAssembler.Block c, string tag, string step)
    {
        string clip = tag + "_streak_clip", done = tag + "_streak_vertex_done";
        const int vector = 16, target = 28, savedRa = 32;
        c.Label(step).Addiu("sp", "sp", -40).Sw("ra", savedRa, "sp").Sw("a1", target, "sp");
        c.Lbu("t0", Direction, "a0").Lbu("t4", Fraction, "a0").La("t1", tag + "_streak_directions");
        c.Sll("t0", "t0", 2).Addu("t6", "t1", "t0").La("t5", CameraEye);
        for (int axis = 0; axis < 3; axis++)
        {
            // Reconstruct the sample in world units before subtracting the eye.
            c.Lb("t0", axis, "t6").Lh("t1", Origin + 2 * axis, "a0").Mult("t0", "a2");
            c.Lw("t3", 4 * axis, "t5").Srl("t2", "t4", 2 * axis).Andi("t2", "t2", 3);
            c.Sll("t1", "t1", 2).Mflo("t0").Or("t1", "t1", "t2").Addu("t0", "t0", "t1").Subu("t0", "t0", "t3");
            // Inputs to the GTE's camera transform are signed halfwords.
            c.Sll("t3", "t0", 16).Sra("t3", "t3", 16).Bne("t3", "t0", clip).Sw("t0", vector + 4 * axis, "sp");
        }
        // Kind four expects camera-space vertices. Use the stock transform used by Terrace Village's egg burst.
        c.Addiu("a0", "sp", vector).Jal(RotateStreakView).Move("a1", "a0");
        c.Lw("t5", target, "sp");
        for (int axis = 0; axis < 3; axis++)
            c.Lw("t0", vector + 4 * axis, "sp").Nop().Sra("t0", "t0", 2).Sh("t0", 2 * axis, "t5");
        c.B(done).Nop();
        c.Label(clip).Sh("zero", Head + 4, "a0");
        c.Label(done).Lw("ra", savedRa, "sp").Addiu("sp", "sp", 40).Jr("ra").Nop();
    }
}
