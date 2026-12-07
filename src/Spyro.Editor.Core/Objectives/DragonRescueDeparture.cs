using System.Buffers.Binary;
using Spyro.Editor.Core.Exporting;

namespace Spyro.Editor.Core.Objectives;

internal static class DragonRescueDeparture
{
    internal const int FinalCueDelay = 106;
    internal const int FlashAt = DragonRescueVoiceRuntime.DepartureAt + FinalCueDelay;
    private const int FlashTicks = 32, Peak = FlashTicks / 2;
    private const int StarsAt = DragonRescueVoiceRuntime.DepartureAt + DragonRescueVoiceRuntime.CollapseTicks;
    private const int StarsUntil = DragonRescueVoiceRuntime.DepartureAt + 96;
    private const int StarCount = 32, Angles = 16;

    internal readonly record struct Host(uint Particles, uint AdditiveFlash, uint SineTable = 0,
        bool SuppressRideFlash = false, bool FixedCameraFlash = false);

    internal static void Emit(NativeCaveAssembler.Block c, NativeCaveAssembler.Block d, Host host)
    {
        // Let the host submit its additive primitive at the normal rendering point. The saved
        // value lets an interrupted rescue clear its flash while leaving other effects alone.
        c.Label("RescueDepartureDraw").La("t3", "DepartureBlend").Lw("t4", 0, "t3");
        c.La("t5", host.AdditiveFlash).Lw("t6", 0, "t5").Sw("zero", 0, "t3").La("t0", "RescueVoiceData");
        c.Bne("t4", "t6", "DepartureDraw").Lw("t1", 0, "t0").Sw("zero", 0, "t5").Move("t6", "zero");
        c.Label("DepartureDraw").Lw("t2", DragonRescueVoiceRuntime.Exit, "t0");
        if (host.SuppressRideFlash) c.Lw("t4", DragonRescueVoiceRuntime.Ride, "t0");
        c.Beqz("t1", "DepartureDrawOut").Addiu("t0", "t2", -StarsAt);
        c.Sltiu("t0", "t0", StarsUntil - StarsAt).Bnez("t0", "DepartureStars").Addiu("t0", "t2", -FlashAt - 1);
        c.Sltiu("t0", "t0", FlashTicks - 1).Beqz("t0", "DepartureDrawOut").Addiu("t2", "t2", -FlashAt);
        c.Sltiu("t0", "t2", Peak + 1).Bnez("t0", "DepartureIntensity").Li("t0", FlashTicks);
        c.Subu("t2", "t0", "t2");
        c.Label("DepartureIntensity");
        if (host.SuppressRideFlash) c.Or("t6", "t6", "t4");
        c.Bnez("t6", "DepartureDrawOut").Sll("t2", "t2", 4);
        if (host.FixedCameraFlash)
            c.La("t0", "RescueCameraData").Lw("t0", 0, "t0").Nop().Bne("t0", "t1", "DepartureDrawOut").Nop();
        c.Addiu("t2", "t2", -1).Sw("t2", 0, "t3").Sw("t2", 0, "t5");
        c.Label("DepartureDrawOut").Jr("ra").Nop();

        EmitStars(c, host);
        d.Label("DepartureBlend").Word(0);
        d.Label("DepartureStationary").Word(0).Word(0).Word(0);
        if (host.SineTable == 0) d.Label("DepartureAngles").Bytes(Orbit());
    }

    private static void EmitStars(NativeCaveAssembler.Block c, Host host)
    {
        // A native spark lasts through the next render. Allocating this frame's positions keeps the
        // scene from retaining particle pointers after the engine recycles their slots.
        c.Label("DepartureStars").La("t3", host.Particles).Lw("t3", 0, "t3").Addiu("t2", "t2", -DragonRescueVoiceRuntime.DepartureAt);
        c.Beqz("t3", "DepartureDrawOut").Sra("t4", "t2", 1);
        c.Sltiu("t0", "t2", 64);
        c.Bnez("t0", "DepartureStarStart").Addiu("sp", "sp", -64).Li("t2", 63);
        c.Label("DepartureStarStart").Sw("ra", 60, "sp");
        c.Sw("s0", 56, "sp").Sw("s1", 52, "sp").Sw("s2", 48, "sp").Sw("s3", 44, "sp").Sw("s4", 40, "sp");
        c.Addiu("s0", "t1", 0x0C).Move("s1", "zero").Move("s2", "t2").Move("s3", "t3").Move("s4", "t4");

        // Artisans uses the same spiral twice, once for each half of the 32 stars.
        // Its particle positions are in quarter-world units, and the native factory takes world units.
        c.Label("DepartureStar").Addu("t0", "s4", "s1").Andi("t0", "t0", Angles - 1);
        if (host.SineTable != 0)
            c.Sll("t0", "t0", 5).La("t5", host.SineTable);
        else
            c.Sll("t0", "t0", 2).La("t5", "DepartureAngles");
        c.Addu("t5", "t5", "t0");
        c.Li("t1", StarCount).Subu("t1", "t1", "s1").Mult("t1", "s2");
        c.Mflo("t1").Sra("t1", "t1", 4).Addiu("t1", "t1", 8).Sll("t1", "t1", 2);
        for (int axis = 0; axis < 2; axis++)
        {
            int sample = axis * (host.SineTable != 0 ? 128 : 2);
            c.Lh("t2", sample, "t5").Lw("t4", 4 * axis, "s0").Mult("t1", "t2").Mflo("t2");
            c.Sra("t2", "t2", 12).Addu("t2", "t2", "t4").Sw("t2", 24 + 4 * axis, "sp");
        }
        c.Li("t2", 72).Subu("t2", "t2", "s2").Mult("t2", "s1").Lw("t4", 8, "s0");
        c.Mflo("t2").Sra("t2", "t2", 3).Sll("t2", "t2", 2).Addiu("t2", "t2", 64 + 32 * 4);
        c.Addu("t2", "t2", "t4").Sw("t2", 32, "sp");
        c.Li("a0", 1).Move("a1", "zero").Addiu("a2", "sp", 24).La("a3", "DepartureStationary").Jalr("s3").Nop();
        // Type 0 retires at age 32. Start it with the native sprite extent, late enough to
        // leave only a short trace as new points replace the spiral on each update.
        c.Beqz("v0", "DepartureStarNext").Li("t0", 28);
        c.Sb("t0", 0x02, "v0");
        c.Label("DepartureStarNext").Addiu("s1", "s1", 1).Sltiu("t0", "s1", StarCount).Bnez("t0", "DepartureStar").Nop();
        c.Lw("ra", 60, "sp").Lw("s0", 56, "sp").Lw("s1", 52, "sp").Lw("s2", 48, "sp").Lw("s3", 44, "sp").Lw("s4", 40, "sp");
        c.Jr("ra").Addiu("sp", "sp", 64);
    }

    private static byte[] Orbit()
    {
        byte[] table = new byte[Angles * 4];
        for (int i = 0; i < Angles; i++)
        {
            double angle = 2 * Math.PI * i / Angles;
            BinaryPrimitives.WriteInt16LittleEndian(table.AsSpan(4 * i), (short)Math.Round(4096 * Math.Sin(angle)));
            BinaryPrimitives.WriteInt16LittleEndian(table.AsSpan(4 * i + 2), (short)Math.Round(4096 * Math.Cos(angle)));
        }
        return table;
    }
}
