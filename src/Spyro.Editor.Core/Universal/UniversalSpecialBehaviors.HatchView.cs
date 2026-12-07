using System.Text;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Objectives;

namespace Spyro.Editor.Core.Universal;

public static partial class UniversalSpecialBehaviors
{
    private const string HatchStart = "native_hatch_start", HatchTick = "native_hatch_tick";
    private const string HatchData = "native_hatch_view_data", DrawHatch = "native_hatch_draw", HatchRay = "native_hatch_ray";
    private const uint CameraEye = 0x80076DF8, Angle = 0x80016AB4, Horizontal = 0x800171FC;
    internal const uint HatchBars = 0x800756C0, HatchBarStep = 0x800756CC, NativeBarsEnabled = 0x8007570C;
    internal const int HatchBarOverscan = 8;
    private const int ViewMode = 0x30, ViewAngles = 0x24;
    private const int Egg = 0, Age = 4, Player = 8, Shot = 20, Target = 24;
    private const int Aim = 48, ShotStart = 60, ObstructedAt = 64, StateBytes = 68;
    private const int HatchOpeningDelay = 12, HatchMaxTurn = 880;
    private const int FacingField = (int)(SpyroFacing - SpyroPosition), MoveStateField = (int)(MovementState - SpyroPosition);

    /// <summary>Spyro 1 keeps its gameplay eye. Install the side view for the duration of a draw and restore the eye
    /// before returning to the game loop, so steering and native cameras continue to use the gameplay pose.</summary>
    internal static UniversalAsmPart HatchView()
    {
        var c = new NativeCaveAssembler.Block("Spyro 1 hatch view", false);
        c.Label(HatchStart).La("t9", HatchData).Lw("t0", Egg, "t9").La("t1", SpyroPosition);
        c.Bnez("t0", "HatchStartDone").Nop();
        for (int i = 0; i < 12; i += 4)
            c.Lw("t0", i, "t1").Nop().Sw("t0", Player + i, "t9");
        c.Li("t0", -1).Sw("t0", Age, "t9").Sw("zero", Shot, "t9").Sw("zero", ObstructedAt, "t9").Sw("a0", Egg, "t9");
        c.Label("HatchStartDone").Jr("ra").Nop();

        c.Label(HatchTick).La("t9", HatchData).Lw("t0", Egg, "t9").Lw("t1", Age, "t9");
        c.Beqz("t0", "HatchTickDone").Addiu("t1", "t1", 1);
        c.Sltiu("t0", "t1", HatchCamera.End).Beqz("t0", "HatchRelease").LuiHi("t0", CameraEye);
        c.LoLoad(0x23, "t0", "t0", CameraEye + ViewMode).LuiHi("t2", NativeHatchView.GameState);
        // Walking and idle alternate among 0, 1, and their manual camera forms 0x80000010/11.
        c.Sll("t0", "t0", 1).Andi("t3", "t0", 0x22).Xor("t0", "t0", "t3");
        c.Bnez("t0", "HatchRelease").LoLoad(0x23, "t2", "t2", NativeHatchView.GameState);
        c.La("t0", SpyroPosition).Bnez("t2", "HatchRelease").Nop();
        // A run still coasts just over 1,056 units after pickup in the first game.
        const int maxWalk = 1536;
        c.Addiu("t2", "t9", Player).Addiu("t4", "t0", 12);
        c.Label("HatchCheckWalk").Lw("t3", 0, "t0").Lw("t5", 0, "t2").Addiu("t0", "t0", 4);
        c.Subu("t3", "t3", "t5").Addiu("t3", "t3", maxWalk).Sltiu("t3", "t3", 2 * maxWalk + 1);
        c.Beqz("t3", "HatchRelease").Addiu("t2", "t2", 4).Bne("t0", "t4", "HatchCheckWalk").Nop();
        c.Sw("t1", Age, "t9").La("t0", NativeHatchView.Request).La("t1", DrawHatch);
        c.LuiHi("t2", NativeHatchView.Frame).LoLoad(0x23, "t2", "t2", NativeHatchView.Frame).Sw("t1", 0, "t0");
        c.Jr("ra").Sw("t2", 4, "t0");
        c.Label("HatchRelease").Sw("zero", Egg, "t9");
        c.Label("HatchTickDone").Jr("ra").Nop();

        const int savedEye = 16, savedAngles = 28, sight = 36, savedS0 = 48, savedS1 = 52, savedFacing = 56, savedRa = 60;
        c.Label(DrawHatch).Addiu("sp", "sp", -64).Sw("ra", savedRa, "sp").Sw("s0", savedS0, "sp").Sw("s1", savedS1, "sp");
        c.La("s0", HatchData).La("s1", CameraEye).Lw("t0", Age, "s0").Nop();
        c.Sltiu("t0", "t0", EggHatchAppearance.FinishAt).Beqz("t0", "HatchTryView").Nop();
        c.La("t0", NativeHatchView.CaptionRequest).La("t1", "HatchCaptionDraw").Sw("t1", 0, "t0");
        c.Label("HatchTryView").Lw("t1", Age, "s0").Lw("t0", Shot, "s0");
        c.Sltiu("t1", "t1", HatchOpeningDelay).Bnez("t1", "HatchNormalView").Lw("a0", Egg, "s0");
        c.Slti("t1", "t0", 0).Bnez("t1", "HatchNormalView").Move("a1", "s1");
        c.Bnez("t0", "HatchBlend").Nop();
        c.Move("t2", "zero");
        for (int i = 0; i < 8; i += 4)
        {
            c.Lw("t0", i, "s1").Lw("t1", 0x0C + i, "a0").Nop().Subu("t0", "t0", "t1");
            c.Sra("t1", "t0", 31).Xor("t0", "t0", "t1").Subu("t0", "t0", "t1").Addu("t2", "t2", "t0");
        }
        c.Addiu("t2", "t2", -1200).Sltiu("t2", "t2", 6000).Beqz("t2", "HatchBlocked").Nop();
        c.Addiu("a2", "s0", Target).Jal("HatchCameraCandidate").Addiu("a3", "sp", sight);
        c.Beqz("v0", "HatchBlocked").Nop();
        c.Sh("v1", Target + 16, "s0").Addiu("a0", "sp", sight).Jal(Horizontal).Move("a1", "zero");
        c.Lw("a1", sight + 8, "sp").Move("a0", "v0").Subu("a1", "zero", "a1").Jal(Angle).Li("a2", 1);
        c.Sh("v0", Target + 14, "s0").Sh("zero", Target + 12, "s0");
        for (int i = 0; i < 12; i += 4)
        {
            c.Lw("t0", Target + i, "s0").Lw("t1", i, "s1").Lw("t2", sight + i, "sp");
            c.Addu("t0", "t0", "t1").Sw("t0", Target + i, "s0").Addu("t2", "t2", "t0").Sw("t2", Aim + i, "s0");
        }
        c.Lw("t1", Age, "s0").Li("t0", 1);
        c.Sw("t0", Shot, "s0").Sw("t1", ShotStart, "s0");

        // Keep a settled view stable. If a moving actor enters it, ease back to gameplay
        // and try another angle while the shell is still opening.
        c.Label("HatchBlend").Lw("t1", Age, "s0").Lw("t3", ObstructedAt, "s0").Andi("t0", "t1", 3);
        c.Or("t0", "t0", "t3").Bnez("t0", "HatchBlendWeight").Sltiu("t0", "t1", EggHatchAppearance.FinishAt);
        c.Beqz("t0", "HatchBlendWeight").Addiu("a0", "s0", Target);
        c.Addiu("a1", "s0", Aim).Jal(HatchActorRay).Lw("a2", Egg, "s0");
        c.Beqz("v0", "HatchBlendWeight").Lw("t1", Age, "s0").Nop().Sw("t1", ObstructedAt, "s0");

        c.Label("HatchBlendWeight").La("t0", "HatchViewWeights").Lw("t1", Age, "s0").Lw("t3", ShotStart, "s0");
        c.Addu("t2", "t0", "t1").Lbu("t2", 0, "t2").Subu("t3", "t1", "t3");
        c.Sltiu("t4", "t3", HatchCamera.SettleTicks).Beqz("t4", "HatchReturnWeight").Addiu("t3", "t3", HatchOpeningDelay);
        c.Addu("t3", "t0", "t3").Lbu("t3", 0, "t3").Nop().Sltu("t4", "t3", "t2");
        c.Beqz("t4", "HatchReturnWeight").Nop().Move("t2", "t3");

        c.Label("HatchReturnWeight").Lw("t3", ObstructedAt, "s0").Nop().Beqz("t3", "HatchApplyWeight").Subu("t3", "t1", "t3");
        c.Sltiu("t4", "t3", HatchCamera.ReturnTicks).Beqz("t4", "HatchRetryView").Addiu("t3", "t3", EggHatchAppearance.FinishAt);
        c.Addu("t3", "t0", "t3").Lbu("t3", 0, "t3").Nop().Sltu("t4", "t3", "t2");
        c.Beqz("t4", "HatchApplyWeight").Nop().Move("t2", "t3");
        c.Label("HatchApplyWeight").Move("a0", "s1").Addiu("a1", "s0", Target).Addiu("a2", "sp", savedEye);
        c.Addiu("t7", "a0", 12).Label("HatchBlendPosition");
        c.Lw("t0", 0, "a0").Lw("t1", 0, "a1").Sw("t0", 0, "a2");
        c.Subu("t1", "t1", "t0").Mult("t1", "t2").Mflo("t1").Sra("t1", "t1", 8);
        c.Addu("t0", "t0", "t1").Sw("t0", 0, "a0");
        c.Addiu("a0", "a0", 4).Addiu("a1", "a1", 4).Bne("a0", "t7", "HatchBlendPosition").Addiu("a2", "a2", 4);
        c.Addiu("a0", "s1", ViewAngles).Addiu("a2", "sp", savedAngles).Addiu("t7", "a0", 6);
        c.Label("HatchBlendAngle").Lhu("t0", 0, "a0").Lhu("t1", 0, "a1").Sh("t0", 0, "a2");
        c.Subu("t1", "t1", "t0").Sll("t1", "t1", 20).Sra("t1", "t1", 20);
        c.Mult("t1", "t2").Mflo("t1").Sra("t1", "t1", 8).Addu("t0", "t0", "t1").Sh("t0", 0, "a0");
        c.Addiu("a0", "a0", 2).Addiu("a1", "a1", 2).Bne("a0", "t7", "HatchBlendAngle").Addiu("a2", "a2", 2);
        // Render the settled player looking at the egg and restore the heading before the game handles input.
        c.La("t3", SpyroPosition).Lw("t4", MoveStateField, "t3").Lbu("t0", FacingField, "t3").Nop();
        c.Sw("t0", savedFacing, "sp");
        foreach (int state in NativeSwimming.StillStates) c.Li("t5", state).Beq("t4", "t5", "HatchWatch").Nop();
        c.B("HatchRender").Nop();
        // Spyro can coast past the pickup after the side view is chosen. Use the
        // current position when he stops, and apply the turn only to this draw.
        c.Label("HatchWatch").Lw("t4", Egg, "s0").Lw("t5", 0, "t3").Lw("t6", 4, "t3");
        c.Lw("a0", 0x0C, "t4").Lw("a1", 0x10, "t4").Subu("a0", "a0", "t5").Subu("a1", "a1", "t6");
        c.Or("t4", "a0", "a1").Beqz("t4", "HatchRender").Sw("t2", sight, "sp");
        c.Jal(Angle).Li("a2", 1);
        c.Lw("t0", savedFacing, "sp").Lw("t2", sight, "sp").La("t3", SpyroPosition);
        c.Sra("t1", "v0", 4).Subu("t1", "t1", "t0").Sll("t1", "t1", 24).Sra("t1", "t1", 24);
        c.Mult("t1", "t2").Mflo("t1").Sra("t1", "t1", 8).Addu("t0", "t0", "t1").Sb("t0", FacingField, "t3");
        c.Label("HatchRender").Jal("HatchRenderFramed").Nop();
        c.La("t3", SpyroPosition).Lw("t0", savedFacing, "sp").Nop().Sb("t0", FacingField, "t3");
        for (int i = 0; i < 3; i++)
            c.Lw("t0", savedEye + i * 4, "sp").Lhu("t1", savedAngles + i * 2, "sp")
                .Sw("t0", i * 4, "s1").Sh("t1", ViewAngles + i * 2, "s1");
        c.Lw("ra", savedRa, "sp").Lw("s0", savedS0, "sp").Lw("s1", savedS1, "sp").Jr("ra").Addiu("sp", "sp", 64);
        c.Label("HatchRetryView").Sltiu("t0", "t1", EggHatchAppearance.AppearAt - HatchCamera.ReturnTicks);
        c.Beqz("t0", "HatchBlocked").Sw("zero", ObstructedAt, "s0");
        c.B("HatchNormalView").Sw("zero", Shot, "s0");
        // A tight corridor can block the view and still have a visible hatch in the gameplay camera.
        c.Label("HatchBlocked").Li("t0", -1).Sw("t0", Shot, "s0");
        c.Label("HatchNormalView").Lw("ra", savedRa, "sp").Lw("s0", savedS0, "sp").Lw("s1", savedS1, "sp");
        c.J("HatchRenderFramed").Addiu("sp", "sp", 64);

        // Let the host queue its ordinary foreground bars. The scoped thickness and step never
        // reach a gameplay update or replace a letterbox that the game already owns.
        c.Label("HatchRenderFramed").La("t0", HatchBars).Lw("t1", 0, "t0");
        c.LuiHi("t2", NativeBarsEnabled).LoLoad(0x23, "t2", "t2", NativeBarsEnabled).Nop();
        c.Or("t2", "t1", "t2").Bnez("t2", "HatchNativeRender").Nop();
        c.Addiu("sp", "sp", -24).Sw("ra", 20, "sp").Lw("t1", (int)(HatchBarStep - HatchBars), "t0");
        c.La("t2", HatchData).Lw("t3", Age, "t2").Sw("t1", 16, "sp");
        HatchCamera.EmitBarHeight(c, HatchCamera.End, "HatchBars");
        // The gameplay viewport crops eight lines at each edge of the native 240-line draw area.
        c.Beqz("t3", "HatchBarsSet").Nop().Addiu("t3", "t3", HatchBarOverscan);
        c.Label("HatchBarsSet").Sw("t3", 0, "t0").Jal(NativeHatchView.Render).Sw("zero", (int)(HatchBarStep - HatchBars), "t0");
        c.La("t0", HatchBars).Lw("t1", 16, "sp").Sw("zero", 0, "t0");
        c.Sw("t1", (int)(HatchBarStep - HatchBars), "t0").Lw("ra", 20, "sp").Nop().Jr("ra").Addiu("sp", "sp", 24);
        c.Label("HatchNativeRender").J(NativeHatchView.Render).Nop();

        // At this call the renderer has reset its glyph cursor and is about to draw the visible Moby list.
        c.Label("HatchCaptionDraw").Addiu("sp", "sp", -40).Sw("ra", 36, "sp");
        int nameLeft = 220 - 7 * (EggHatchAppearance.HatchlingName.Length - 5);
        c.La("a0", "HatchlingName").Li("t0", nameLeft).Sw("t0", 16, "sp");
        c.Li("t0", HatchCamera.NameY).Sw("t0", 20, "sp").Li("t0", 0x1000).Sw("t0", 24, "sp");
        c.Addiu("a1", "sp", 16).Li("a2", 18).Jal(DrawStatText).Li("a3", 2);
        c.Jal(0x80018880).Nop(); // Queue the temporary letter models in the host HUD list.
        c.Lw("ra", 36, "sp").Nop().J(NativeHatchView.DrawWorldAndHud).Addiu("sp", "sp", 40);

        HatchCamera.EmitCandidate(c, new(0, 0, 0, SpyroPosition, Angle, Horizontal), ViewAngles + 4, HatchMaxTurn,
            HatchRay, focusHeight: 480, closeSideView: true, actorRay: HatchActorRay);
        EmitHatchTerrainRay(c);
        CinematicActorSight.Emit(c, HatchActorRay, ActiveList);
        c.Label(HatchData).Bytes(new byte[StateBytes]);
        c.Label("HatchViewWeights").Bytes(HatchCamera.Weights(HatchOpeningDelay));
        c.Label("HatchlingName").Bytes(Encoding.ASCII.GetBytes(EggHatchAppearance.HatchlingName.ToUpperInvariant() + "\0"));
        return OverlayPart(c);
    }

    private const string HatchActorRay = "native_hatch_actor_ray";

    /// <summary>Spyro 1's native terrain trace sees the cells around the ray's start. Sample consecutive segments
    /// no longer than its own camera's 1024-unit segments, including the far endpoint, and preserve the hit fields.</summary>
    private static void EmitHatchTerrainRay(NativeCaveAssembler.Block c)
    {
        const int from = 16, to = 28, step = 40, end = 52, count = 56, save = 60, ra = 92, size = 96;
        int[] scratch = [0x6B80, 0x6B84, 0x6B88, 0x7368, 0x736C, 0x7370, 0x57E4, 0x5808];
        c.Label(HatchRay).Move("t2", "zero");
        for (int i = 0; i < 12; i += 4)
            c.Lw("t0", i, "a0").Lw("t1", i, "a1").Or("t2", "t2", "t0").Or("t2", "t2", "t1");
        c.Sra("t2", "t2", 18).Bnez("t2", "HatchRayOut").Li("v0", 1);
        c.Addiu("sp", "sp", -size).Sw("ra", ra, "sp").Sw("a1", end, "sp").Li("t3", 8).Sw("t3", count, "sp");
        for (int i = 0; i < 12; i += 4)
        {
            c.Lw("t0", i, "a0").Lw("t1", i, "a1").Sw("t0", from + i, "sp").Subu("t1", "t1", "t0");
            c.Sra("t1", "t1", 3).Sw("t1", step + i, "sp");
        }
        c.Lui("t0", 0x8007);
        CopyScratch(restore: false);
        c.Label("HatchRaySegment").Lw("t0", count, "sp").Li("t1", 1);
        c.Beq("t0", "t1", "HatchRayLast").Addiu("a1", "sp", to);
        for (int i = 0; i < 12; i += 4)
        {
            c.Lw("t0", from + i, "sp").Lw("t1", step + i, "sp").Nop().Addu("t0", "t0", "t1").Sw("t0", to + i, "sp");
        }
        c.B("HatchRayTrace").Nop();
        c.Label("HatchRayLast").Lw("a1", end, "sp").Nop();
        c.Label("HatchRayTrace").Jal(0x8004AE38).Addiu("a0", "sp", from);
        c.Bnez("v0", "HatchRayRestore").Lw("t0", count, "sp");
        c.Nop().Addiu("t0", "t0", -1).Beqz("t0", "HatchRayRestore").Sw("t0", count, "sp");
        for (int i = 0; i < 12; i += 4)
            c.Lw("t0", to + i, "sp").Nop().Sw("t0", from + i, "sp");
        c.B("HatchRaySegment").Nop();
        c.Label("HatchRayRestore").Lui("t0", 0x8007);
        CopyScratch(restore: true);
        c.Lw("ra", ra, "sp").Addiu("sp", "sp", size);
        c.Label("HatchRayOut").Jr("ra").Nop();

        void CopyScratch(bool restore)
        {
            void Load(int i, string value) => c.Lw(value, restore ? save + 4 * i : scratch[i], restore ? "sp" : "t0");
            void Store(int i, string value) => c.Sw(value, restore ? scratch[i] : save + 4 * i, restore ? "t0" : "sp");
            string current = "t1", next = "t2";
            Load(0, current);
            for (int i = 1; i < scratch.Length; i++)
            {
                Load(i, next);
                Store(i - 1, current);
                (current, next) = (next, current);
            }
            Store(scratch.Length - 1, current);
        }
    }
}
