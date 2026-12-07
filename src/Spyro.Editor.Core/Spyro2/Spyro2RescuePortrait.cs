using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Objectives;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>A single eased shot for levels that can hold the voiced rescue but lack room for the full Artisans camera.</summary>
internal static class Spyro2RescuePortrait
{
    private const int Tried = 0, OwnsView = 4, Origin = 8, Travel = 28, Saved = 48, Submitted = 68, Bytes = 88;
    private const int Focus = 16, Difference = 28, RaySave = 44, Candidate = 100, Stack = 120;
    private const int LastFrame = DragonRescueAppearance.FinishAt - 1;
    private const uint CameraPosition = Spyro2FlyIn.Camera + 0x2C, CameraAngles = Spyro2FlyIn.Camera + 0x48;
    private const uint CameraMode = Spyro2FlyIn.Camera + 0x50, RayHit = 0x8006AB70, TerrainRay = 0x8003CE94;

    internal static void Emit(NativeCaveAssembler.Block c, NativeCaveAssembler.Block d, bool maskSparx)
    {
        c.Label("RescuePortraitTick").Addiu("sp", "sp", -Stack).Sw("ra", Stack - 4, "sp");
        c.Jal("RescueVoiceTick").Nop();
        c.La("t9", "RescuePortraitData").La("t7", "RescueVoiceData").La("t8", Spyro2RescueCamera.FixedPose);
        c.Lw("a0", 0, "t7").Lw("t0", OwnsView, "t9").Lw("t6", DragonRescueVoiceRuntime.CameraTick, "t7");
        c.Bnez("t0", "PortraitValidate").Lw("t3", Tried, "t9");
        // Give the gameplay camera a few animation updates to settle before taking its view.
        c.Beqz("a0", "PortraitForget").Sltiu("t1", "t6", DragonRescueAppearance.AppearAt + 4);
        c.Or("t0", "t3", "t1").Bnez("t0", "PortraitOut").LuiHi("t0", Spyro2RescueCamera.FixedFlag);
        c.Sw("a0", Tried, "t9").LoLoad(0x24, "t0", "t0", Spyro2RescueCamera.FixedFlag).LuiHi("t1", CameraMode);
        c.Bnez("t0", "PortraitOut").LoLoad(0x23, "t0", "t1", CameraMode);
        c.Li("t1", 6).Beq("t0", "t1", "PortraitPlan").Sltiu("t1", "t0", 2);
        c.Beqz("t1", "PortraitOut").Nop();
        c.Label("PortraitPlan").Li("t6", 610).Move("a2", "zero");
        FixedDragonRescueCamera.BranchUnlessAdult(c, Spyro2ObjectiveExe.ModelTable, "PortraitOrigin");
        c.Li("t6", 1740).Li("a2", 1);
        c.Label("PortraitOrigin").La("t0", CameraPosition).Move("t1", "zero").Move("t4", "zero");
        c.Label("PortraitAxes").Addu("t2", "t0", "t1").Addu("t3", "a0", "t1").Lw("t2", 0, "t2").Lw("t3", 0x0C, "t3");
        c.Li("t5", 8).Bne("t1", "t5", "PortraitAxis").Or("t4", "t4", "t2").Addu("t3", "t3", "t6");
        c.Label("PortraitAxis").Or("t4", "t4", "t3").Subu("t5", "t3", "t2");
        c.Addu("t7", "sp", "t1").Sw("t3", Focus, "t7");
        c.Beqz("a2", "PortraitNearAxis").Sra("a3", "t5", 1).Li("t5", 8);
        c.Bne("t1", "t5", "PortraitBackAxis").Subu("a3", "zero", "a3").Li("a3", 430);
        c.Label("PortraitBackAxis").B("PortraitEyeAxis").Addu("t5", "t2", "a3");
        c.Label("PortraitNearAxis").Sra("a3", "t5", 2).Move("t5", "t2");
        c.Label("PortraitEyeAxis").Sw("t5", Candidate, "t7").Or("t4", "t4", "t5");
        c.Subu("t5", "t3", "t5").Sw("t5", Difference, "t7");
        c.Addu("t7", "t9", "t1").Sw("t2", Origin, "t7").Sw("a3", Travel, "t7");
        c.Addiu("t1", "t1", 4).Sltiu("t2", "t1", 12).Bnez("t2", "PortraitAxes").Sra("t2", "t4", 19);
        c.Bnez("t2", "PortraitOut").Addiu("a0", "sp", Difference).Jal(0x8001BA20).Move("a1", "zero");
        c.Addiu("t0", "v0", -1500).Sltiu("t0", "t0", 5201).Beqz("t0", "PortraitOut").Sw("v0", 40, "sp");

        // Check the proposed view in both directions and leave the host's terrain scratch intact.
        c.La("t0", RayHit).Addiu("t1", "sp", RaySave).Jal("PortraitCopy").Li("t2", 0x38);
        c.Addiu("a0", "sp", Candidate).Jal(TerrainRay).Addiu("a1", "sp", Focus);
        c.Bnez("v0", "PortraitRestoreRay").Addiu("a0", "sp", Focus);
        c.Jal(TerrainRay).Addiu("a1", "sp", Candidate);
        c.Label("PortraitRestoreRay").Addiu("t0", "sp", RaySave).La("t1", RayHit).Jal("PortraitCopy").Li("t2", 0x38);
        c.Bnez("v0", "PortraitOut").Lw("a0", Difference, "sp");
        c.Lw("a1", Difference + 4, "sp").Jal(Spyro2RescueCamera.WorldAngle).Li("a2", 1);
        // The rays have finished, so their focus storage can now hold the yaw.
        c.Lw("a1", Difference + 8, "sp").Lw("a0", 40, "sp").Sw("v0", Focus, "sp");
        c.Subu("a1", "zero", "a1").Jal(Spyro2RescueCamera.WorldAngle).Li("a2", 1);
        c.La("t9", "RescuePortraitData").La("t7", CameraAngles).Lhu("t0", 2, "t7").Lhu("t1", 4, "t7").Lw("t2", Focus, "sp");
        c.Lhu("t4", 0, "t7").Sw("t0", Origin + 12, "t9").Sw("t1", Origin + 16, "t9").Sh("t4", Submitted + 12, "t9");
        c.Subu("v0", "v0", "t0").Sll("v0", "v0", 20).Sra("v0", "v0", 20).Sw("v0", Travel + 12, "t9");
        c.Subu("t2", "t2", "t1").Sll("t2", "t2", 20).Sra("t2", "t2", 20).Addiu("t3", "t2", 620);
        c.Sltiu("t3", "t3", 1241).Beqz("t3", "PortraitOut").Sw("t2", Travel + 16, "t9");
        c.La("t8", Spyro2RescueCamera.FixedPose).Move("t0", "t8").Addiu("t1", "t9", Saved).Jal("PortraitCopy").Li("t2", 20);
        c.Lw("t0", 16, "t8").Li("t1", 1).Sw("t1", OwnsView, "t9").Sw("t0", Submitted + 16, "t9");
        c.La("t0", "RescueVoiceData").Lw("t6", DragonRescueVoiceRuntime.CameraTick, "t0").B("PortraitBlend").Nop();

        // Yield to any native view that replaced ours, even if both use the same fixed-camera flag.
        c.Label("PortraitValidate").La("t0", Spyro2RescueCamera.FixedFlag).Lbu("t0", 0, "t0").Addiu("t2", "t8", 20);
        c.Sltiu("t0", "t0", 2).Beqz("t0", "PortraitYield").Addiu("t1", "t9", Submitted);
        c.Move("t0", "t8");
        c.Label("PortraitCompare").Lw("t3", 0, "t0").Lw("t4", 0, "t1").Addiu("t0", "t0", 4);
        c.Bne("t3", "t4", "PortraitYield").Addiu("t1", "t1", 4).Bne("t0", "t2", "PortraitCompare").LuiHi("t5", CameraMode);
        c.Beqz("a0", "PortraitRelease").LoLoad(0x23, "t4", "t5", CameraMode);
        c.Li("t1", 6).Beq("t4", "t1", "PortraitBlend").Sltiu("t1", "t4", 2);
        c.Beqz("t1", "PortraitRelease").Nop();
        c.Label("PortraitBlend").Addiu("t0", "t6", -DragonRescueAppearance.AppearAt).Sra("t0", "t0", 1);
        c.Sltiu("t1", "t0", 17).Bnez("t1", "PortraitReturnWeight").Li("t1", LastFrame);
        c.Li("t0", 16);
        c.Label("PortraitReturnWeight").Subu("t1", "t1", "t6").Subu("t2", "t1", "t0");
        c.Slti("t2", "t2", 0).Beqz("t2", "PortraitEase").Li("t2", 48).Move("t0", "t1");
        c.Label("PortraitEase").Sll("t1", "t0", 1).Subu("t1", "t2", "t1");
        c.Mult("t0", "t0").Mflo("t0").Mult("t0", "t1").Mflo("t0").Sra("t0", "t0", 4);
        c.Move("t1", "zero");
        c.Label("PortraitComponents").Addu("t2", "t9", "t1").Lw("t3", Origin, "t2").Lw("t4", Travel, "t2").Nop();
        c.Mult("t4", "t0").Mflo("t4").Sra("t4", "t4", 8).Addu("t3", "t3", "t4");
        c.Sltiu("t4", "t1", 12).Beqz("t4", "PortraitAngle").Sra("t4", "t1", 1).Sw("t3", Submitted, "t2").B("PortraitNext").Nop();
        // XYZ is followed by roll, pitch, and yaw in the host's packed pose.
        c.Label("PortraitAngle").Addu("t2", "t4", "t9").Andi("t3", "t3", 0xFFF).Sh("t3", Submitted + 8, "t2");
        c.Label("PortraitNext").Addiu("t1", "t1", 4).Sltiu("t2", "t1", 20).Bnez("t2", "PortraitComponents").Nop();
        c.Addiu("t0", "t9", Submitted).Move("t1", "t8").Jal("PortraitCopy").Li("t2", 20);
        c.La("t0", Spyro2RescueCamera.FixedFlag).Li("t1", 1).B("PortraitOut").Sb("t1", 0, "t0");

        c.Label("PortraitRelease").Addiu("t0", "t9", Saved).Move("t1", "t8").Jal("PortraitCopy").Li("t2", 20);
        c.La("t0", Spyro2RescueCamera.FixedFlag).Sb("zero", 0, "t0");
        c.Label("PortraitYield").Sw("zero", OwnsView, "t9").Bnez("a0", "PortraitOut").Nop();
        c.Label("PortraitForget").Sw("zero", Tried, "t9");
        c.Label("PortraitOut");
        if (maskSparx)
        {
            c.La("t9", "RescuePortraitData").Lw("a0", OwnsView, "t9");
            c.Lw("ra", Stack - 4, "sp").J("RescueSparxVisibility").Addiu("sp", "sp", Stack);
        }
        else c.Lw("ra", Stack - 4, "sp").Nop().Jr("ra").Addiu("sp", "sp", Stack);

        c.Label("PortraitCopy").Addu("t2", "t0", "t2");
        c.Label("PortraitCopyWord").Lw("t3", 0, "t0").Addiu("t0", "t0", 4).Addiu("t1", "t1", 4);
        c.Bne("t0", "t2", "PortraitCopyWord").Sw("t3", -4, "t1").Jr("ra").Nop();
        d.Label("RescuePortraitData").Bytes(new byte[Bytes]);
        if (maskSparx) DragonRescueShots.EmitSparxVisibility(c, d, Spyro2RescueCamera.SparxMoby);
    }
}
