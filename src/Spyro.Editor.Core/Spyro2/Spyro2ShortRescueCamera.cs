using System.Buffers.Binary;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Objectives;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>A single wide shot for the short, unvoiced rescue. Start on the shatter
/// frame and give the view back as soon as Spyro leaves or the host changes cameras.</summary>
internal static class Spyro2ShortRescueCamera
{
    private const int Owner = 0, Saved = 4, Submitted = 24, StorageBytes = 44, PoseBytes = 20;
    private const int Focus = 16, Eye = 28, Direction = 48, RaySave = 60, Stack = 120;
    private const int FocusHeight = 1536, EyeHeight = 1856, WideDistance = 5568, MinimumDistance = 1024, MaximumDistance = 7600;
    private const int DirectionRange = 8192, MaximumTurn = 620, PlayerRange = 1024;
    private static readonly int Pitch = (int)Math.Round(Math.Atan2(EyeHeight - FocusHeight, WideDistance) * 4096 / Math.Tau);
    private const uint FixedPose = Spyro2RescueCamera.FixedPose;
    private const int Flag = (int)((long)Spyro2RescueCamera.FixedFlag - FixedPose);
    private const int CameraPosition = (int)((long)Spyro2FlyIn.Camera + 0x2C - FixedPose);
    private const int CameraAngles = (int)((long)Spyro2FlyIn.Camera + 0x48 - FixedPose);
    private const int CameraMode = (int)((long)Spyro2FlyIn.Camera + 0x50 - FixedPose);
    private const uint Ray = 0x8003CE94, RayHit = 0x8006AB70, HorizontalLength = 0x8001BA20;

    internal static bool CanFrame(ReadOnlySpan<byte> model)
    {
        if (model.Length < 0x44 || BinaryPrimitives.ReadInt32LittleEndian(model) < 2) return false;
        int animation = BinaryPrimitives.ReadInt32LittleEndian(model[0x40..]);
        return (uint)animation <= (uint)(model.Length - 8) && animation >= 0x44
            && model[animation + 7] >= FixedDragonRescueCamera.AdultRadius;
    }

    internal static void Emit(NativeCaveAssembler.Block c, NativeCaveAssembler.Block d)
    {
        // Start(s0: statue). An already active fixed camera belongs to the game or another shot.
        c.Label("ShortRescueStart").La("t9", "ShortRescueData").Lw("t0", Owner, "t9").La("t8", FixedPose);
        c.Bnez("t0", "ShortStartOut").Lbu("t0", Flag, "t8").Lw("t2", CameraMode, "t8");
        c.Bnez("t0", "ShortStartOut").Li("t0", 6);
        c.Beq("t2", "t0", "ShortPlan").Sltiu("t1", "t2", 2).Beqz("t1", "ShortStartOut").Nop();
        c.Label("ShortPlan").Addiu("sp", "sp", -Stack).Sw("ra", Stack - 4, "sp");
        c.Lw("t1", 0x0C, "s0").Lw("t2", CameraPosition, "t8").Lw("t3", 0x10, "s0").Lw("t4", CameraPosition + 4, "t8");
        c.Sw("t1", Focus, "sp").Sw("t3", Focus + 4, "sp").Subu("t1", "t1", "t2").Subu("t3", "t3", "t4");
        c.Sw("t1", Direction, "sp").Sw("t3", Direction + 4, "sp");
        // With a power-of-two range, the same unsigned comparison bounds both axes.
        c.Addiu("t1", "t1", DirectionRange).Addiu("t3", "t3", DirectionRange).Or("t1", "t1", "t3").Sltiu("t1", "t1", 2 * DirectionRange);
        c.Beqz("t1", "ShortStartDone").Lw("t1", 0x14, "s0").Addiu("a0", "sp", Direction);
        c.Addiu("t3", "t1", FocusHeight).Addiu("t1", "t1", EyeHeight).Sw("t3", Focus + 8, "sp");
        c.Sw("t1", Eye + 8, "sp");

        // Stay on the same side of the dragon and widen the shot when the chase camera is close.
        c.Jal(HorizontalLength).Move("a1", "zero");
        c.Addiu("t1", "v0", -MinimumDistance).Sltiu("t1", "t1", MaximumDistance - MinimumDistance + 1);
        c.Beqz("t1", "ShortStartDone").Lui("t3", (WideDistance << 12) >> 16).Divu("t3", "v0").Mflo("t3");
        for (int axis = 0; axis < 8; axis += 4)
        {
            c.Lw("t1", Direction + axis, "sp").Lw("t2", Focus + axis, "sp").Mult("t1", "t3").Mflo("t4");
            c.Sra("t4", "t4", 12).Subu("t2", "t2", "t4").Sw("t2", Eye + axis, "sp");
        }

        // Native collision triangles can be one-sided. The host keeps the ray's result in shared scratch.
        c.La("t0", RayHit).Addiu("t1", "sp", RaySave).Jal("ShortCopy").Li("t2", 0x38);
        c.Addiu("a0", "sp", Eye).Jal(Ray).Addiu("a1", "sp", Focus);
        c.Bnez("v0", "ShortRayResult").Addiu("a0", "sp", Focus).Jal(Ray).Addiu("a1", "sp", Eye);
        c.Label("ShortRayResult").Addiu("t0", "sp", RaySave).La("t1", RayHit).Jal("ShortCopy").Li("t2", 0x38);
        c.Bnez("v0", "ShortStartDone").Lw("a0", Direction, "sp");
        c.Lw("a1", Direction + 4, "sp").Jal(Spyro2RescueCamera.WorldAngle).Li("a2", 1);
        c.La("t8", FixedPose).Lhu("t1", CameraAngles + 4, "t8").Lhu("t2", CameraAngles, "t8");
        c.Subu("t1", "v0", "t1").Addiu("t1", "t1", MaximumTurn).Andi("t1", "t1", 0xFFF);
        c.Sltiu("t1", "t1", 2 * MaximumTurn + 1).Beqz("t1", "ShortStartDone").Sh("t2", Eye + 12, "sp");
        // The new eye has fixed distance and height relative to the focus, so its pitch is constant.
        c.Sh("v0", Eye + 16, "sp").Li("t1", Pitch).Sh("t1", Eye + 14, "sp").La("t9", "ShortRescueData");
        c.Lhu("t0", 18, "t8").Move("t1", "t8").Sh("t0", Eye + 18, "sp");
        c.Addiu("t0", "sp", Eye).Move("t2", "t9").Addiu("t3", "t8", PoseBytes);
        c.Label("ShortSubmitPose").Lw("t4", 0, "t1").Lw("t5", 0, "t0").Addiu("t0", "t0", 4);
        c.Sw("t4", Saved, "t2").Sw("t5", Submitted, "t2").Sw("t5", 0, "t1");
        c.Addiu("t1", "t1", 4).Bne("t1", "t3", "ShortSubmitPose").Addiu("t2", "t2", 4);
        c.Li("t1", 1).Sw("s0", Owner, "t9").Sb("t1", Flag, "t8");
        c.Label("ShortStartDone").Lw("ra", Stack - 4, "sp").Addiu("sp", "sp", Stack);
        c.Label("ShortStartOut").Jr("ra").Nop();

        // Tick(a0: the caller has verified the current level's object list).
        c.Label("ShortRescueTick").La("t9", "ShortRescueData").Lw("t6", Owner, "t9").La("t8", FixedPose);
        c.Beqz("t6", "ShortTickOut").Lbu("t1", Flag, "t8").Move("t0", "t8");
        c.Sltiu("t1", "t1", 2).Beqz("t1", "ShortForget").Addiu("t1", "t9", Submitted);
        c.Addiu("t2", "t8", PoseBytes);
        c.Label("ShortCheckPose").Lw("t3", 0, "t0").Lw("t4", 0, "t1").Addiu("t0", "t0", 4);
        c.Bne("t3", "t4", "ShortForget").Addiu("t1", "t1", 4).Bne("t0", "t2", "ShortCheckPose").Nop();
        c.Beqz("a0", "ShortRelease").Lw("t0", CameraMode, "t8");
        c.Li("t1", 6).Beq("t0", "t1", "ShortCheckAge").Sltiu("t1", "t0", 2).Beqz("t1", "ShortRelease").Nop();
        c.Label("ShortCheckAge").Lbu("t0", 0x48, "t6").LuiHi("t1", Spyro2ObjectiveExe.Spyro);
        c.Addiu("t0", "t0", -DragonRescueAppearance.State - DragonRescueAppearance.AppearAt);
        c.Sltiu("t0", "t0", DragonRescueAppearance.FinishAt - DragonRescueAppearance.AppearAt).Beqz("t0", "ShortRelease");
        c.LoLoad(0x09, "t1", "t1", Spyro2ObjectiveExe.Spyro);
        c.Lw("t0", 0, "t1").Lw("t2", 0x0C, "t6").Lw("t3", 4, "t1").Lw("t4", 0x10, "t6");
        c.Subu("t0", "t0", "t2").Subu("t3", "t3", "t4").Addiu("t0", "t0", PlayerRange).Addiu("t3", "t3", PlayerRange);
        c.Or("t0", "t0", "t3").Sltiu("t0", "t0", 2 * PlayerRange).Beqz("t0", "ShortRelease").Li("t0", 1);
        c.Jr("ra").Sb("t0", Flag, "t8");
        c.Label("ShortRelease").Sb("zero", Flag, "t8").Sw("zero", Owner, "t9");
        c.Addiu("t0", "t9", Saved).Move("t1", "t8").J("ShortCopy").Li("t2", PoseBytes);
        c.Label("ShortForget").Sw("zero", Owner, "t9");
        c.Label("ShortTickOut").Jr("ra").Nop();

        c.Label("ShortCopy").Addu("t2", "t0", "t2");
        c.Label("ShortCopyWord").Lw("t3", 0, "t0").Addiu("t0", "t0", 4).Addiu("t1", "t1", 4);
        c.Bne("t0", "t2", "ShortCopyWord").Sw("t3", -4, "t1").Jr("ra").Nop();
        d.Label("ShortRescueData").Bytes(new byte[StorageBytes]);
    }
}
