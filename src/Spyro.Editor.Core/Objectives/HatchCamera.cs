using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.Core.Objectives;

/// <summary>The side view of an egg from pickup through the rising departure light.</summary>
internal static class HatchCamera
{
    internal const int SettleTicks = 38, ReturnTicks = 16;
    // The original Sunny Villa hatch adds 12 pixels at each edge of its 240-line view.
    internal const int BarHeight = 12, NameY = 207, Spyro2NameY = NameY - 12;
    internal static int End => EggHatchAppearance.FinishAt + ReturnTicks;
    internal const int WideViewTurn = 830;
    private const int CameraLift = 340, WideCameraLift = 480, CloseViewDistance = 2400;
    private const int CollectorRange = 1280, CollectorSpacing = 12, SpacingShift = 7;
    private const int CloseCollectorRadius = 320, CloseCollectorSpacing = 22, HatchlingInFrontShift = 5;
    private const int Camera = 16, Focus = 28, Origin = 40, Destination = 44, Side = 48;
    private const int RaySave = 52;

    internal static byte[] Weights(int openingDelay = 0)
    {
        static byte Smooth(double t) => (byte)Math.Round(255 * t * t * (3 - 2 * t));
        return [.. Enumerable.Range(0, End).Select(t =>
            Smooth(t < SettleTicks + openingDelay ? Math.Max(0, t - openingDelay) / (double)SettleTicks :
                t < EggHatchAppearance.FinishAt ? 1 : (End - t - 1) / (double)(ReturnTicks - 1)))];
    }

    // t3 is the age of the presentation. Leave the eased-in and eased-out height in t3.
    internal static void EmitBarHeight(NativeCaveAssembler.Block c, int end, string label)
    {
        c.Li("t1", end - 1).Subu("t1", "t1", "t3").Addiu("t3", "t3", 1);
        c.Sltu("t2", "t3", "t1").Bnez("t2", label + "Limit").Nop().Move("t3", "t1");
        c.Label(label + "Limit").Sltiu("t2", "t3", BarHeight).Bnez("t2", label + "Ready").Nop();
        c.Li("t3", BarHeight).Label(label + "Ready");
    }

    /// <summary>Choose a side with a clear path from the current eye. Return its displacement and sight
    /// through the two caller-provided buffers, with the shot's yaw in v1.</summary>
    internal static void EmitCandidate(NativeCaveAssembler.Block c, FixedDragonRescueCamera.Host host,
        int yawField, int maximumTurn, string? rayAdapter = null, int focusHeight = 360, bool closeSideView = false,
        string? actorRay = null)
    {
        NativeCaveAssembler.Block Ray() => rayAdapter == null ? c.Jal(host.Ray) : c.Jal(rayAdapter);
        void RayTo(int to) => Ray().Addiu("a1", "sp", to);
        // a0 the egg, a1 the opening eye, a2 the outgoing camera displacement, a3 the outgoing sight vector.
        const int Sight = 108, EggActor = 112, Attempt = 116, Opening = 120, Collector = 124;
        const int BestSpacing = 132, BestYaw = 136, returnAddress = 140, stackSize = 144;
        c.Label("HatchCameraCandidate").Addiu("sp", "sp", -stackSize).Sw("ra", returnAddress, "sp");
        c.Sw("a1", Origin, "sp").Sw("a2", Destination, "sp").Sw("a3", Sight, "sp").Sw("a0", EggActor, "sp");
        c.La("t8", host.Spyro).Lw("t0", 0x0C, "a0").Lw("t1", 0x10, "a0").Lw("t2", 0x14, "a0");
        c.Lw("t3", 0, "t8").Lw("t4", 4, "t8").Addiu("t2", "t2", focusHeight).Sw("t2", Focus + 8, "sp");
        c.Subu("t3", "t3", "t0").Subu("t4", "t4", "t1");
        // Miles turns toward Spyro on reveal and holds the shell to one side. Prefer the eye offset
        // on the open side of that facing, regardless of which way the opening eye approaches.
        c.Lw("t5", 0, "a1").Lw("t6", 4, "a1").Subu("t5", "t0", "t5").Subu("t6", "t1", "t6");
        if (!closeSideView)
        {
            // A close gameplay eye, such as the one left by dialogue, gives the hatch less room to move forward.
            c.Sra("t7", "t5", 31).Xor("t8", "t5", "t7").Subu("t8", "t8", "t7");
            c.Sra("t7", "t6", 31).Xor("v0", "t6", "t7").Subu("v0", "v0", "t7");
            c.Addu("t7", "t8", "v0").Sltiu("t7", "t7", CloseViewDistance).Sw("t7", Opening, "sp");
            c.Mult("t3", "t6").Mflo("t7").Mult("t4", "t5").Mflo("t8").Subu("t7", "t7", "t8");
        }
        else
        {
            // Once Spyro coasts to a stop beside the egg, two nearby silhouettes can
            // overlap even when their projected centers pass the usual spacing check.
            c.Mult("t3", "t3").Mflo("t7").Mult("t4", "t4").Mflo("t8").Addu("t7", "t7", "t8");
            c.Srl("t7", "t7", 8).Sltiu("t7", "t7", CloseCollectorRadius * CloseCollectorRadius / 256).Sw("t7", Opening, "sp");
        }
        c.Mult("t3", "t5").Mflo("t5").Mult("t4", "t6").Mflo("t6").Addu("t5", "t5", "t6");
        c.Sra("t8", "t5", 31);
        if (!closeSideView)
        {
            // Preserve Miles's usual open side when Spyro is near the line of sight.
            // For an offset approach, turn away from that offset to separate the two silhouettes.
            c.Xor("v0", "t5", "t8").Subu("v0", "v0", "t8");
            // The cross product is already large when the opening eye sees the two characters
            // alongside each other. Try a gentler turn first for that approach.
            c.Sra("v1", "t7", 31).Xor("t2", "t7", "v1").Subu("t2", "t2", "v1");
            c.Srl("t2", "t2", 1).Sltu("t2", "v0", "t2").Lw("v1", Opening, "sp").Nop();
            c.Bnez("v1", "HatchOpeningChosen").Sll("t2", "t2", 1).Sw("t2", Opening, "sp");
            c.Label("HatchOpeningChosen").Sra("v0", "v0", 2);
            c.Slt("v0", "v0", "t7").Subu("v0", "zero", "v0").Xor("t8", "t8", "v0");
        }
        c.Ori("t5", "t8", 1).Sw("t5", Side, "sp");
        if (closeSideView)
        {
            // Try the existing approach before the wider turns on very close pickups.
            c.Lw("t6", Opening, "sp").Nop().Subu("t6", "zero", "t6").Sw("t6", Attempt, "sp");
        }
        else c.Sw("zero", Attempt, "sp");
        c.Sw("t3", Collector, "sp").Sw("t4", Collector + 4, "sp").Li("t5", -1).Sw("t5", BestSpacing, "sp");
        int focusBias = closeSideView ? 3 : 1;
        c.Sra("t3", "t3", focusBias).Sra("t4", "t4", focusBias);
        c.Addu("t3", "t3", "t0").Addu("t4", "t4", "t1").Sw("t3", Focus, "sp").Sw("t4", Focus + 4, "sp");

        c.Label("HatchTrySide").Lw("t8", Origin, "sp").Lw("t5", Side, "sp").Lw("t6", Attempt, "sp").Lw("a0", EggActor, "sp");
        c.Andi("t7", "t6", 1).Subu("t7", "zero", "t7").Xor("t5", "t5", "t7").Subu("t5", "t5", "t7");
        c.Lw("t0", 0, "t8").Lw("t1", 4, "t8").Lw("t2", 0x0C, "a0").Lw("t3", 0x10, "a0").Nop();
        c.Subu("t2", "t2", "t0").Subu("t3", "t3", "t1");
        if (closeSideView)
        {
            c.Srl("t7", "t6", 31).Bnez("t7", "HatchApproachEye").Nop();
            if (actorRay != null)
                c.Andi("t7", "t6", 4).Bnez("t7", "HatchBeyondEgg").Nop();
            c.Andi("t6", "t6", 2).Bnez("t6", "HatchWideSide").Nop();
            // Move three quarters of the way to the hatch, then offset sideways by five eighths of the approach.
            c.Sra("t6", "t2", 1).Sra("t7", "t2", 2).Addu("t0", "t0", "t6").Addu("t0", "t0", "t7");
            c.Sra("t6", "t3", 1).Sra("t7", "t3", 2).Addu("t1", "t1", "t6").Addu("t1", "t1", "t7");
            c.Sra("t6", "t2", 3).Sra("t2", "t2", 1).Addu("t2", "t2", "t6");
            c.Sra("t6", "t3", 3).Sra("t3", "t3", 1).B("HatchOffsetSide").Addu("t3", "t3", "t6");
            c.Label("HatchWideSide").Sra("t2", "t2", 1).Sra("t3", "t3", 1);
            c.Addu("t0", "t0", "t2").Addu("t1", "t1", "t3");
            if (actorRay != null)
            {
                // If the near side is occupied, look back from just beyond the egg.
                c.B("HatchOffsetSide").Nop();
                c.Label("HatchBeyondEgg").Sra("t6", "t2", 3).Sra("t7", "t3", 3);
                c.Addu("t0", "t0", "t2").Addu("t1", "t1", "t3").Addu("t0", "t0", "t6").Addu("t1", "t1", "t7");
                c.Subu("t2", "t2", "t6").Subu("t3", "t3", "t7");
            }
            c.Label("HatchOffsetSide");
        }
        else
        {
            // Each pair tries both sides of an approach. Fractions are eighths of the opening
            // distance, stored as signed nibbles. Keep the shallower diagonal for narrow spaces.
            const int sideViews = 0x245, shallowFirst = 0x542, closeForward = 0x2C0, closeLateral = 0x226;
            c.Andi("a3", "t6", 6).Sll("a3", "a3", 1).Lw("v0", Opening, "sp").Li("t6", sideViews);
            c.Beqz("v0", "HatchViewScale").Li("t7", sideViews);
            c.Li("t6", 1).Beq("v0", "t6", "HatchCloseScale").Li("t6", shallowFirst);
            c.B("HatchViewScale").Li("t7", shallowFirst);
            c.Label("HatchCloseScale").Li("t6", closeForward).Li("t7", closeLateral);
            c.Label("HatchViewScale").Srlv("t6", "t6", "a3").Srlv("t7", "t7", "a3");
            c.Sll("t6", "t6", 28).Sra("t6", "t6", 28).Andi("t7", "t7", 15);
            c.Mult("t2", "t6").Mflo("a3").Mult("t3", "t6").Mflo("v1");
            c.Sra("a3", "a3", 3).Sra("v1", "v1", 3).Addu("t0", "t0", "a3").Addu("t1", "t1", "v1");
            c.Mult("t2", "t7").Mflo("t2").Mult("t3", "t7").Mflo("t3").Sra("t2", "t2", 3).Sra("t3", "t3", 3);
        }
        c.Mult("t3", "t5").Mflo("t3").Mult("t2", "t5").Mflo("t2");
        c.Subu("t0", "t0", "t3").Addu("t1", "t1", "t2");
        if (closeSideView)
        {
            c.B("HatchStoreEye").Nop();
            c.Label("HatchApproachEye").Sra("t2", "t2", 2).Sra("t3", "t3", 2);
            c.Addu("t0", "t0", "t2").Addu("t1", "t1", "t3");
            c.Label("HatchStoreEye");
        }
        c.Sw("t0", Camera, "sp").Sw("t1", Camera + 4, "sp");
        c.Lw("t0", 8, "t8").Lw("t1", 0x14, "a0").Nop();
        c.Subu("t0", "t0", "t1").Sra("t0", "t0", 1).Addu("t0", "t0", "t1").Addiu("t0", "t0", closeSideView ? CameraLift : WideCameraLift).Sw("t0", Camera + 8, "sp");
        // Terrain rays expect nonnegative world points. Check the path as well as the view of the egg.
        c.Move("t2", "zero");
        for (int offset = Camera; offset < Focus + 12; offset += 4)
            c.Lw("t0", offset, "sp").Nop().Or("t2", "t2", "t0");
        c.Sra("t2", "t2", 19).Bnez("t2", "HatchSideBlocked").Nop();
        if (host.RayHit != 0)
            c.La("t0", host.RayHit).Addiu("t1", "sp", RaySave).Jal("RescueShotCopyRay").Nop();
        c.Lw("a0", Origin, "sp");
        RayTo(Camera);
        c.Bnez("v0", "HatchRayDone").Nop();
        if (!closeSideView)
        {
            // Ground polygons can be one-sided. Check the eye's travel in both directions.
            c.Lw("a1", Origin, "sp").Addiu("a0", "sp", Camera);
            Ray().Nop().Bnez("v0", "HatchRayDone").Nop();
        }
        c.Addiu("a0", "sp", Camera);
        RayTo(Focus);
        c.Bnez("v0", "HatchRayDone").Nop();
        c.Addiu("a0", "sp", Focus);
        RayTo(Camera);
        c.Label("HatchRayDone");
        if (host.RayHit != 0)
            c.Addiu("t0", "sp", RaySave).La("t1", host.RayHit).Jal("RescueShotCopyRay").Nop();
        c.Bnez("v0", "HatchSideBlocked").Nop();
        if (actorRay != null)
        {
            c.Addiu("a0", "sp", Camera).Addiu("a1", "sp", Focus).Jal(actorRay).Lw("a2", EggActor, "sp");
            c.Bnez("v0", "HatchSideBlocked").Nop();
        }
        c.Lw("a0", Focus, "sp").Lw("a1", Focus + 4, "sp").Lw("t0", Camera, "sp").Lw("t1", Camera + 4, "sp");
        c.Subu("a0", "a0", "t0").Subu("a1", "a1", "t1").Jal(host.Angle).Li("a2", 1);
        c.Lw("t8", Origin, "sp").Nop().Lhu("t0", yawField, "t8").Nop();
        c.Subu("t0", "v0", "t0").Sll("t0", "t0", 20).Sra("t0", "t0", 20);
        if (actorRay != null)
        {
            const int turnBeyondEgg = 1280;
            c.Lw("t6", Attempt, "sp").Li("t1", maximumTurn).Andi("t6", "t6", 4);
            c.Beqz("t6", "HatchYawLimit").Nop().Li("t1", turnBeyondEgg);
            c.Label("HatchYawLimit").Addu("t0", "t0", "t1").Sll("t1", "t1", 1).Addiu("t1", "t1", 1).Sltu("t0", "t0", "t1");
        }
        else c.Addiu("t0", "t0", maximumTurn).Sltiu("t0", "t0", 2 * maximumTurn + 1);
        c.Beqz("t0", "HatchSideBlocked").Move("v1", "v0");

        // A clear terrain ray can still place Spyro directly over the hatchling in the picture.
        // The cross product divided by squared viewing distance estimates their horizontal separation
        // on screen. A wide shot can have good separation in world space but show both in one spot.
        c.Lw("t3", Collector, "sp").Lw("t4", Collector + 4, "sp");
        c.Addiu("t0", "t3", CollectorRange).Sltiu("t0", "t0", 2 * CollectorRange + 1);
        c.Beqz("t0", "HatchSideClear").Addiu("t0", "t4", CollectorRange);
        c.Sltiu("t0", "t0", 2 * CollectorRange + 1).Beqz("t0", "HatchSideClear").Lw("t2", EggActor, "sp");
        c.Lw("t0", Camera, "sp").Lw("t1", Camera + 4, "sp").Lw("t5", 0x0C, "t2").Lw("t6", 0x10, "t2");
        c.Subu("t0", "t0", "t5").Subu("t1", "t1", "t6");
        if (closeSideView)
        {
            // A negative dot product places Spyro behind the egg from this eye.
            c.Mult("t3", "t0").Mflo("a3").Mult("t4", "t1").Mflo("t7").Addu("a3", "a3", "t7");
        }
        c.Mult("t3", "t1").Mflo("t3").Mult("t4", "t0").Mflo("t4").Subu("t2", "t3", "t4");
        c.Sra("t5", "t2", 31).Xor("t2", "t2", "t5").Subu("t2", "t2", "t5");
        c.Mult("t0", "t0").Mflo("t0").Mult("t1", "t1").Mflo("t1").Addu("t0", "t0", "t1");
        c.Beqz("t0", "HatchSideBlocked").Sll("t2", "t2", SpacingShift).Divu("t2", "t0").Mflo("t2");
        if (closeSideView)
        {
            c.Lw("t7", Opening, "sp").Nop().Beqz("t7", "HatchUsualSpacing").Sltiu("t1", "t2", CloseCollectorSpacing);
            c.Beqz("t1", "HatchSideClear").Srl("a3", "a3", 31);
            // With overlapping subjects, favour a clear angle that shows the hatchling in front.
            c.Sll("a3", "a3", HatchlingInFrontShift).Addu("t2", "t2", "a3").B("HatchRankSide").Lw("t0", BestSpacing, "sp");
            c.Label("HatchUsualSpacing");
        }
        c.Sltiu("t1", "t2", CollectorSpacing).Beqz("t1", "HatchSideClear").Lw("t0", BestSpacing, "sp");
        // Very close pickups can crowd every angle. Keep the best validated view while trying the others.
        if (closeSideView) c.Label("HatchRankSide");
        c.Nop().Slt("t0", "t0", "t2").Beqz("t0", "HatchSideBlocked").Nop();
        c.Sw("v1", BestYaw, "sp").Sw("t2", BestSpacing, "sp").B("HatchCommitCandidate").Li("a3", 1);

        c.Label("HatchSideBlocked").Lw("t0", Attempt, "sp");
        c.Li("t1", closeSideView && actorRay == null ? 4 : 6);
        c.Addiu("t0", "t0", 1).Sltu("t1", "t0", "t1").Bnez("t1", "HatchTrySide").Sw("t0", Attempt, "sp");
        c.Lw("v1", BestYaw, "sp").Lw("v0", BestSpacing, "sp").Nop().Addiu("v0", "v0", 1);
        c.B("HatchCandidateReturn").Sltu("v0", "zero", "v0");

        c.Label("HatchSideClear").Move("a3", "zero");
        c.Label("HatchCommitCandidate").Lw("t8", Origin, "sp").Lw("t7", Destination, "sp").Lw("t6", Sight, "sp");
        for (int i = 0; i < 12; i += 4)
        {
            c.Lw("t0", Camera + i, "sp").Lw("t1", i, "t8").Lw("t2", Focus + i, "sp");
            c.Subu("t1", "t0", "t1").Subu("t2", "t2", "t0").Sw("t1", i, "t7").Sw("t2", i, "t6");
        }
        c.Bnez("a3", "HatchSideBlocked").Li("v0", 1);
        c.Label("HatchCandidateReturn").Lw("ra", returnAddress, "sp").Nop().Jr("ra").Addiu("sp", "sp", stackSize);
    }
}
