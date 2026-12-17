using System.Buffers.Binary;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.Core.Objectives;

/// <summary>The Artisans conversation cuts, framed relative to the actors in the current level.</summary>
internal static class DragonRescueShots
{
    internal const int Portrait = 384, Reaction = 588, ReturnToDragon = 784;
    private const int UseSpyro = 1, CentreAdult = 4, SpeakerEye = 8;
    private const int AdultPortraitShot = 4, WideShot = 5, AdultReturnShot = 6, AdultReactionShot = 7;
    private const int Selected = 0, Ready = 4, Delta = 8, Wide = 32, WideReady = 56;
    private const int HiddenSpeaker = 60, SavedDrawDistance = 64, HeldSide = 65, SpeakerYaw = 66, DrawDistance = 0x4C;
    private const int Camera = 16, Focus = 28, Attempt = 44, RaySave = 48, PlayerFocus = 104, StackSize = 128;
    private const int Candidate = 116, Order = 120;
    private const int SavedReturn = StackSize - 4;
    private const int PlayerEye = 210;
    private const int ProbeTick = 68, ShotRay = 72, WideRay = 96, RayBytes = 24;
    private const string ActorRay = "RescueActorSight";

    internal static void Emit(NativeCaveAssembler.Block c, NativeCaveAssembler.Block d, FixedDragonRescueCamera.Host host,
        int origin, int travel, int adult, NativeCaveAssembler.Block? actorCode,
        ReadOnlySpan<byte> actorBounds, NativeCaveAssembler.Block cameraCode)
    {
        bool meshSight = !actorBounds.IsEmpty;
        string noVoice = host.SparxMoby != 0 ? "RescueShotNoVoice" : "RescueShotOut";
        // The wide view can frame the crystal and short rescue even without a speech owner.
        c.Label("RescueConversationTravel").La("t9", "RescueCameraData").La("t0", "RescueVoiceData");
        c.Lw("t1", 0, "t0").Lw("t2", 0, "t9").Addiu("v0", "t9", travel);
        c.Beqz("t1", "RescueQuietShot").Lbu("t4", 0x48, "t2");
        c.Bne("t1", "t2", noVoice).Lw("t4", DragonRescueVoiceRuntime.SceneTick, "t0");
        c.Lw("t3", DragonRescueVoiceRuntime.TailSector, "t0").Lw("t6", DragonRescueVoiceRuntime.Exit, "t0").Lw("t7", adult, "t9");
        c.Or("t5", "t3", "t6").Beqz("t5", "RescueShotAtAge").Nop().Li("t4", ReturnToDragon);
        c.Label("RescueShotAtAge").Andi("t8", "t7", FixedDragonRescueCamera.WideEntry)
            .Andi("t7", "t7", FixedDragonRescueCamera.AdultModel);
        // Keep both actors in frame at the opening and when a close gameplay eye would
        // spoil Spyro's reaction. The adult portraits have their own actor-relative eyes.
        c.Sltiu("t5", "t4", Portrait).Bnez("t5", "RescueOpeningShot").Li("t6", 1);
        c.Sltiu("t5", "t4", Reaction).Bnez("t5", "RescueAdultShot").Li("t6", 1);
        c.Sltiu("t5", "t4", ReturnToDragon).Bnez("t5", "RescueReactionShot").Li("t6", 2);
        c.Li("t6", 3);
        c.Label("RescueAdultShot").Beqz("t7", "RescueShotNumber").Nop();
        c.B("RescueShotNumber").Addiu("t6", "t6", 3);
        // Shoot toward Spyro along the approach to keep the original-size adult out of the foreground.
        c.Label("RescueReactionShot").Bnez("t8", "RescueWideOpening").Nop();
        c.Beqz("t7", "RescueShotNumber").Nop();
        c.B("RescueShotNumber").Li("t6", AdultReactionShot);
        c.Label("RescueOpeningShot").Or("t7", "t7", "t8").Beqz("t7", "RescueShotOut").Nop();
        c.Label("RescueWideOpening").Li("t6", WideShot);
        c.Label("RescueShotNumber").La("t3", "RescueShotState");
        // The crystal and the speaker share a record. When the adult turns to
        // Spyro, an eye cached against the statue can face the dragon's back.
        c.Lbu("t7", 0x46, "t2").Lbu("t8", SpeakerYaw, "t3").Lw("t4", Selected, "t3");
        c.Beq("t7", "t8", "RescueShotFacingReady").Sb("t7", SpeakerYaw, "t3");
        c.Move("t4", "zero").Label("RescueShotFacingReady");
        if (actorCode == null) c.Beq("t4", "t6", "RescueShotUse").Nop();
        else
        {
            c.Beq("t4", "t6", "RescueCheckActors").Lw("t5", DragonRescueVoiceRuntime.SceneTick, "t0");
            c.Nop().Sw("t5", ProbeTick, "t3");
        }
        c.Sw("t6", Selected, "t3").Bnez("t4", "RescueShotPlan").Sw("zero", Ready, "t3");
        c.Sw("zero", WideReady, "t3");

        // Give each conversation cut its usual framing first. When a moving mesh
        // enters a held portrait, try the raised angles before returning to this order.
        c.Label("RescueShotPlan");
        if (meshSight) c.Move("t8", "zero").Label("RescueShotPlanOrder");
        c.Addiu("sp", "sp", -StackSize).Sw("ra", SavedReturn, "sp");
        if (meshSight) c.Sw("t8", Order, "sp");
        c.Sw("zero", Attempt, "sp");
        c.Label("RescueShotCandidate").La("t9", "RescueCameraData").La("t3", "RescueShotState");
        c.Lw("t2", 0, "t9").Lw("t6", Selected, "t3").La("t1", "RescueShotSettings");
        c.Addiu("t6", "t6", -1).Sll("t6", "t6", 3).Addu("t1", "t1", "t6");
        if (meshSight)
        {
            c.J("RescueOrderCandidate").Nop().Label("RescueShotStandard");
        }
        c.Lw("t8", adult, "t9").Li("t0", (WideShot - 1) * 8);
        c.Bne("t6", "t0", "RescueShotGeometry").Andi("t8", "t8", FixedDragonRescueCamera.AdultModel);
        c.Bnez("t8", "RescueShotGeometry").Nop().La("t1", "RescueShotSmallWide");
        c.Label("RescueShotGeometry");
        c.Addiu("t2", "t2", 0x0C).Lhu("t5", 6, "t1").Addiu("t3", "t9", origin);
        c.Andi("t8", "t5", UseSpyro).Beqz("t8", "RescueShotAnchors").Andi("t0", "t5", CentreAdult | SpeakerEye);
        c.La("t2", host.Spyro).Move("t3", "t2");
        c.Label("RescueShotAnchors").Bnez("t0", "RescueShotWideEye").Nop();
        c.Lw("t4", travel, "t9").Lw("t5", travel + 4, "t9").Lb("t6", 0, "t1").Lb("t7", 1, "t1").Nop();
        if (actorCode != null)
            c.Lw("t0", Attempt, "sp").Nop().Beqz("t0", "RescuePreferredSide").Nop()
                .Subu("t7", "zero", "t7").Label("RescuePreferredSide");
        c.Mult("t4", "t6").Mflo("t0").Mult("t5", "t7").Mflo("t8").Subu("t0", "t0", "t8");
        c.Lw("t8", 0, "t3").Sra("t0", "t0", 2).Addu("t0", "t0", "t8").Sw("t0", Camera, "sp");
        c.Mult("t5", "t6").Mflo("t0").Mult("t4", "t7").Mflo("t8").Addu("t0", "t0", "t8");
        c.Lw("t8", 4, "t3").Sra("t0", "t0", 2).Addu("t0", "t0", "t8").Sw("t0", Camera + 4, "sp");
        c.Lw("t0", 8, "t3").Lh("t8", 2, "t1").Nop().Addu("t0", "t0", "t8");
        c.B("RescueShotLook").Sw("t0", Camera + 8, "sp");

        // Start on the side of the adult's face nearest the gameplay view.
        // Distance and height follow the actor so close approaches keep the
        // unfurling wings and Spyro inside the shot.
        c.Label("RescueShotWideEye").Lbu("t4", 0x46 - 0x0C, "t2").Lw("t0", 20, "t3")
            .Lw("t5", meshSight ? Candidate : Attempt, "sp");
        c.Sll("t7", "t4", 4).Subu("t0", "t0", "t7").Addiu("t0", "t0", 2048).Srl("t0", "t0", 11);
        c.Xor("t0", "t0", "t5").Andi("t0", "t0", 1).Sll("t0", "t0", 5).Addiu("t0", "t0", -16);
        // After checking both sides at 22.5 degrees, try again at 45 degrees.
        if (meshSight) c.Andi("t5", "t5", 3);
        c.Srl("t5", "t5", 1).YSllv("t0", "t0", "t5");
        // The native sine table's 4096-unit scale is the opening shot's radius.
        c.Subu("t4", "t4", "t0").Andi("t4", "t4", 0xFF).Sll("t4", "t4", 1);
        c.LuiHi("t0", host.SineTable).Addu("t0", "t0", "t4");
        c.LoLoad(0x21, "t4", "t0", host.SineTable + 128).LoLoad(0x21, "t5", "t0", host.SineTable);
        if (meshSight)
        {
            c.Lbu("t0", 0, "t1").Nop().Mult("t4", "t0").Mflo("t4");
            c.Sra("t4", "t4", 5).Nop().Mult("t5", "t0").Mflo("t5").Sra("t5", "t5", 5);
        }
        else
        {
            // Keep both portrait candidates in front of the speaker, even when the
            // gameplay camera started behind one wing. A close-up uses 3/4 of the wide radius.
            c.Li("t0", (WideShot - 1) * 8).Beq("t6", "t0", "RescueFacingOffset").Sra("t0", "t4", 2);
            c.Sra("t8", "t5", 2).Subu("t4", "t4", "t0").Subu("t5", "t5", "t8");
            c.Label("RescueFacingOffset");
        }
        c.Lw("t6", 0, "t2").Lw("t7", 4, "t2").Lw("t8", 8, "t2");
        c.Lh("t0", 2, "t1").Addu("t6", "t6", "t4").Addu("t7", "t7", "t5").Addu("t8", "t8", "t0");
        c.Sw("t6", Camera, "sp").Sw("t7", Camera + 4, "sp").Sw("t8", Camera + 8, "sp");
        c.Label("RescueShotLook");
        c.Lw("t0", 0, "t2").Lw("t6", 4, "t2").Lw("t7", 8, "t2").Lhu("t4", 6, "t1");
        c.Lhu("t8", 4, "t1").Andi("t4", "t4", CentreAdult).Beqz("t4", "RescueShotFocus").Nop();
        // The native adult's chest is behind its statue origin, on the side away from Spyro.
        c.LuiHi("t2", host.Spyro).LoLoad(0x23, "t3", "t2", host.Spyro).LoLoad(0x23, "t5", "t2", host.Spyro + 4);
        // Only a half-offset. A player coasting to a stop must not push the focus through the far wing.
        c.Subu("t3", "t0", "t3").Subu("t5", "t6", "t5").Sra("t3", "t3", 1).Sra("t5", "t5", 1).Addu("t0", "t0", "t3").Addu("t6", "t6", "t5");
        c.Label("RescueShotFocus");
        c.Sw("t0", Focus, "sp").Sw("t6", Focus + 4, "sp").Addu("t7", "t7", "t8").Sw("t7", Focus + 8, "sp");
        // The CD games' terrain ray expects nonnegative world points.
        c.Move("t2", "zero");
        for (int i = Camera; i < Focus + 12; i += 8)
            c.Lw("t0", i, "sp").Lw("t1", i + 4, "sp").Or("t2", "t2", "t0").Or("t2", "t2", "t1");
        c.Sra("t2", "t2", 19).Bnez("t2", "RescueShotRejected").Nop();

        // The normal terrain query also publishes the hit point. Preserve those scratch results for
        // the host's actor update while checking the line of sight in both directions.
        c.La("t0", host.RayHit).Addiu("t1", "sp", RaySave).Jal("RescueShotCopyRay").Nop();
        c.Addiu("a0", "sp", Camera).Jal(host.Ray).Addiu("a1", "sp", Focus);
        c.Bnez("v0", "RescueShotRestoreRay").Addiu("a0", "sp", Focus);
        c.Jal(host.Ray).Addiu("a1", "sp", Camera);
        c.Bnez("v0", "RescueShotRestoreRay").La("t3", "RescueShotState");
        c.Lw("t0", Selected, "t3").Li("t1", WideShot).Bne("t0", "t1", "RescueShotRestoreRay").Nop();
        // Keep the lower subject visible, including across one-sided terrain.
        c.LuiHi("t3", host.Spyro).LoLoad(0x23, "t0", "t3", host.Spyro)
            .LoLoad(0x23, "t1", "t3", host.Spyro + 4).LoLoad(0x23, "t2", "t3", host.Spyro + 8);
        c.Sw("t0", PlayerFocus, "sp").Sw("t1", PlayerFocus + 4, "sp").Addiu("t2", "t2", PlayerEye).Sw("t2", PlayerFocus + 8, "sp");
        c.Or("t0", "t0", "t1").Or("t0", "t0", "t2").Sra("t0", "t0", 19);
        c.Bnez("t0", "RescueShotRestoreRay").Move("v0", "t0");
        c.Addiu("a0", "sp", Camera).Jal(host.Ray).Addiu("a1", "sp", PlayerFocus);
        c.Bnez("v0", "RescueShotRestoreRay").Nop();
        c.Addiu("a0", "sp", PlayerFocus).Jal(host.Ray).Addiu("a1", "sp", Camera);
        c.Label("RescueShotRestoreRay").Addiu("t0", "sp", RaySave).La("t1", host.RayHit).Jal("RescueShotCopyRay").Nop();
        c.Bnez("v0", "RescueShotRejected").Nop();
        if (actorCode != null)
            c.J("RescueCheckCandidateActors").Nop().Label("RescueActorsClear");

        // Convert the validated shot to the same position and wrapped-angle deltas the wide shot uses.
        for (int i = 0; i < 3; i++)
        {
            c.Lw("t0", Focus + 4 * i, "sp").Lw("t1", Camera + 4 * i, "sp").Nop()
                .Subu("t0", "t0", "t1").Sw("t0", Focus + 4 * i, "sp");
        }
        c.Lw("a0", Focus, "sp").Lw("a1", Focus + 4, "sp").Jal(host.Angle).Li("a2", 1);
        c.Sw("v0", 40, "sp").Addiu("a0", "sp", Focus).Jal(host.HorizontalLength).Move("a1", "zero");
        c.Move("a0", "v0").Lw("a1", Focus + 8, "sp").Nop().Subu("a1", "zero", "a1").Jal(host.Angle).Li("a2", 1);
        c.Sw("v0", 44, "sp").La("t9", "RescueCameraData").La("t3", "RescueShotState");
        for (int i = 0; i < 3; i++)
        {
            c.Lw("t0", Camera + 4 * i, "sp").Lw("t1", origin + 4 * i, "t9").Nop()
                .Subu("t0", "t0", "t1").Sw("t0", Delta + 4 * i, "t3");
        }
        c.Sw("zero", Delta + 12, "t3");
        for (int i = 0; i < 2; i++)
        {
            c.Lw("t0", 44 - 4 * i, "sp").Lw("t1", origin + 16 + 4 * i, "t9").Nop()
                .Subu("t0", "t0", "t1").Sll("t0", "t0", 20).Sra("t0", "t0", 20).Sw("t0", Delta + 16 + 4 * i, "t3");
        }
        c.Li("t1", 1).Sw("t1", Ready, "t3");
        c.Lw("t0", Selected, "t3").Li("t1", WideShot).Bne("t0", "t1", "RescueShotReturn").Addiu("t0", "t3", Delta);
        c.Addiu("t2", "t3", Wide).Move("t4", "t2");
        c.Label("RescueShotSaveWide").Lw("t5", 0, "t0").Addiu("t0", "t0", 4).Addiu("t2", "t2", 4);
        c.Bne("t0", "t4", "RescueShotSaveWide").Sw("t5", -4, "t2");
        c.Li("t1", 1).B("RescueShotReturn").Sw("t1", WideReady, "t3");
        c.Label("RescueShotRejected").La("t3", "RescueShotState").Lw("t0", Selected, "t3");
        if (actorCode == null)
            c.Lw("t1", Attempt, "sp").Addiu("t0", "t0", -AdultPortraitShot).Sltiu("t0", "t0", AdultReturnShot - AdultPortraitShot + 1)
                .Beqz("t0", "RescueShotReturn").Addiu("t1", "t1", 1)
                .Sltiu("t0", "t1", 4).Bnez("t0", "RescueShotCandidate").Sw("t1", Attempt, "sp");
        else
        {
            c.Lw("t4", Attempt, "sp").Li("t1", WideShot).Beq("t0", "t1", "RescueRetryLimit").Li("t2", 4).Li("t2", 2);
            if (meshSight)
            {
                // The portrait and return can move closer and above a broad moving actor.
                c.Addiu("t1", "t0", -AdultPortraitShot).Sltiu("t1", "t1", AdultReturnShot - AdultPortraitShot + 1)
                    .Beqz("t1", "RescueRetryLimit").Nop().Li("t2", 8);
            }
            c.Label("RescueRetryLimit").Addiu("t0", "t4", 1);
            c.Sltu("t1", "t0", "t2").Bnez("t1", "RescueShotCandidate").Sw("t0", Attempt, "sp");
            c.J("RescueCheckWideFallback").Nop();
        }
        c.Label("RescueShotReturn").Lw("ra", SavedReturn, "sp").Addiu("sp", "sp", StackSize)
            .La("v0", "RescueCameraData", travel).La("t3", "RescueShotState");
        c.Label("RescueShotUse").Lw("t0", Ready, "t3").Lw("t1", WideReady, "t3").Bnez("t0", "RescueShotAccepted").Nop();
        c.Beqz("t1", "RescueShotOut").Nop().B("RescueShotOut").Addiu("v0", "t3", Wide);
        c.Label("RescueShotAccepted").Lw("t0", Selected, "t3").Li("t2", AdultReactionShot);
        c.Bne("t0", "t2", "RescueShotOut").Addiu("v0", "t3", Delta);
        // A zero draw distance keeps the speaker's mesh out of Spyro's close-up in both renderers.
        // The voice update restores the same byte before advancing the actor or yielding the view.
        c.LuiHi("t1", "RescueCameraData").LoLoad(0x23, "t1", "t1", "RescueCameraData").Nop();
        HideSpeaker(c, "RescueShotOut");
        c.Label("RescueShotOut");
        if (host.SparxMoby != 0)
        {
            c.J("RescueSparxVisibility").Li("a0", 1);
            c.Label(noVoice).J("RescueSparxVisibility").Move("a0", "zero");
        }
        else c.Jr("ra").Nop();

        cameraCode.Label("RescueQuietShot");
        if (host.SpeechMode != 0)
        {
            // A short rescue can keep its wide shot while the disc speech player is idle.
            cameraCode.LuiHi("t5", host.SpeechMode).LoLoad(0x23, "t6", "t5", host.SpeechMode);
            cameraCode.LoLoad(0x23, "t5", "t5", host.PendingSpeech).Sltiu("t6", "t6", 2);
            cameraCode.Beqz("t6", noVoice).Addiu("t4", "t4", -DragonRescueAppearance.State);
            cameraCode.Bnez("t5", noVoice).Lw("t7", adult, "t9");
        }
        else
            cameraCode.Lw("t7", adult, "t9").Addiu("t4", "t4", -DragonRescueAppearance.State);
        cameraCode.Sltiu("t4", "t4", DragonRescueAppearance.FinishAt).Beqz("t4", noVoice).Nop();
        cameraCode.B("RescueShotAtAge").Move("t4", "zero");

        // Entered only with a live voice owner in t1. The owner can change after an interrupted level update.
        c.Label("RescueShotRestoreSpeaker").La("t3", "RescueShotState").Lw("t4", HiddenSpeaker, "t3");
        c.Sw("zero", HiddenSpeaker, "t3").Bne("t1", "t4", "RescueShotRestored").Lbu("t5", SavedDrawDistance, "t3");
        c.Nop().Sb("t5", DrawDistance, "t1");
        c.Label("RescueShotRestored").J("RescueSpeakerRestored").Nop();

        if (host.CullCloseGameplaySpeaker)
            EmitGameplayVisibility(c, host.Camera + 0x2C);
        if (actorCode != null) EmitActorChecks(actorCode, host, actorBounds);
        d.Label("RescueShotState").Bytes(new byte[actorCode == null ? SavedDrawDistance + 4 : WideRay + RayBytes]);
        // Travel uses quarters of the approach for Spyro's shots. In the mesh-aware adult shots,
        // the first byte is the radius in thirty-seconds of the native sine table's scale.
        // The next fields give the camera and eye heights and the shot's anchor.
        var settings = meshSight ? actorCode! : d;
        settings.Label("RescueShotSettings")
            .Bytes(Shot(forward: 12, side: 2, lift: 160, eyeLevel: 700))
            .Bytes(Shot(forward: 8, side: 12, lift: 280, eyeLevel: 190, flags: UseSpyro))
            .Bytes(Shot(forward: 8, side: -4, lift: 180, eyeLevel: 600))
            .Bytes(Shot(forward: 28, side: 0, lift: 1720, eyeLevel: 2080, flags: CentreAdult))
            .Bytes(Shot(forward: meshSight ? (sbyte)36 : (sbyte)0, side: 0, lift: 2020, eyeLevel: 1460, flags: SpeakerEye))
            .Bytes(Shot(forward: 26, side: 0, lift: 1510, eyeLevel: 1820, flags: CentreAdult))
            .Bytes(Shot(forward: 14, side: 5, lift: 420, eyeLevel: 270, flags: UseSpyro));
        settings.Label("RescueShotSmallWide").Bytes(Shot(forward: 24, side: 0, lift: 850, eyeLevel: 550, flags: SpeakerEye));
        if (meshSight)
            settings.Label("RescueShotRaised").Bytes(Shot(forward: 20, side: 0, lift: 2752, eyeLevel: 2640, flags: CentreAdult))
                .Label("ActorMeshBounds").Bytes(actorBounds);
    }

    private static void HideSpeaker(NativeCaveAssembler.Block c, string end)
    {
        c.Lbu("t2", DrawDistance, "t1").Nop().Beqz("t2", end).Nop();
        c.Sw("t1", HiddenSpeaker, "t3").Sb("t2", SavedDrawDistance, "t3").Sb("zero", DrawDistance, "t1");
    }

    private static void EmitGameplayVisibility(NativeCaveAssembler.Block c, uint eye)
    {
        const int near = 960, below = 384, above = 3200;
        const string end = "RescueGameplayViewOut";
        // The host does not collide its gameplay eye with this imported mesh. Mask the
        // speaker only inside its near-camera bounds and restore it on the next update.
        c.Label("RescueGameplayView").La("t4", "RescueCameraData").Lw("t4", 0, "t4").La("t3", eye);
        c.Beq("t4", "t1", end).Addiu("t2", "t1", 0x0C).Addiu("t8", "t3", 8);
        c.Label("RescueGameplayEyeAxis").Lw("t4", 0, "t3").Lw("t5", 0, "t2").Addiu("t3", "t3", 4);
        c.Subu("t4", "t4", "t5").Addiu("t4", "t4", near).Sltiu("t4", "t4", 2 * near + 1);
        c.Beqz("t4", end).Addiu("t2", "t2", 4).Bne("t3", "t8", "RescueGameplayEyeAxis").Nop();
        c.Lw("t4", 0, "t3").Lw("t5", 0, "t2").Nop().Subu("t4", "t4", "t5");
        c.Addiu("t4", "t4", below).Sltiu("t4", "t4", below + above + 1).Beqz("t4", end).Nop();
        c.La("t3", "RescueShotState");
        HideSpeaker(c, end);
        c.Label(end).Jr("ra").Nop();
    }

    internal static void EmitSparxVisibility(NativeCaveAssembler.Block c, NativeCaveAssembler.Block d, uint sparxMoby)
    {
        // In the Artisans conversation, Sparx stays behind when Spyro approaches the dragon.
        // Keep the host follower simulating and mask its mesh while the voiced shot owns the eye.
        const int sparxClass = 0x78, savedDistance = 4;
        c.Label("RescueSparxVisibility").La("t3", "RescueSparxState").LuiHi("t0", sparxMoby);
        c.LoLoad(0x23, "t0", "t0", sparxMoby).Lw("t4", 0, "t3");
        c.Beqz("t0", "RescueSparxReset").Lbu("t5", savedDistance, "t3");
        c.Lhu("t1", 0x36, "t0").Li("t2", sparxClass);
        c.Bne("t1", "t2", "RescueSparxReset").Lbu("t1", DrawDistance, "t0");
        c.Beqz("a0", "RescueSparxRestore").Xor("t2", "t0", "t4");
        c.Beqz("t1", "RescueSparxOut").Nop();
        c.Sw("t0", 0, "t3").Sb("t1", savedDistance, "t3").Jr("ra").Sb("zero", DrawDistance, "t0");
        // If the follower was replaced or the engine supplied a new range, that value belongs to the host.
        c.Label("RescueSparxRestore").Or("t2", "t2", "t1");
        c.Bnez("t2", "RescueSparxReset").Nop().Sb("t5", DrawDistance, "t0");
        c.Label("RescueSparxReset").Sw("zero", 0, "t3");
        c.Label("RescueSparxOut").Jr("ra").Nop();
        d.Label("RescueSparxState").Word(0).Word(0);
    }

    private static void EmitActorChecks(NativeCaveAssembler.Block c, FixedDragonRescueCamera.Host host, ReadOnlySpan<byte> actorBounds)
    {
        // The XA clock can repeat or skip updates. The wider moving silhouettes need
        // more frequent checks as they sweep past a held shot.
        int checkInterval = actorBounds.IsEmpty ? 8 : 2;
        const int checkFrame = 24;
        c.Label("RescueCheckActors").Lw("t0", ProbeTick, "t3").Lw("t1", Ready, "t3");
        c.Subu("t0", "t5", "t0").Sltiu("t0", "t0", checkInterval).Bnez("t0", "RescueShotUse").Nop();
        c.Beqz("t1", "RescueRetryActors").Sw("t5", ProbeTick, "t3");
        c.Addiu("sp", "sp", -checkFrame).Sw("ra", 20, "sp").Li("t1", WideShot);
        c.Bne("t6", "t1", "RescueHeldEye").Addiu("a0", "t3", ShotRay).Addiu("a0", "t3", WideRay);
        c.Label("RescueHeldEye").Addiu("a1", "a0", 12).Jal(ActorRay).Lw("a2", 0, "t9");
        c.Lw("ra", 20, "sp").Addiu("sp", "sp", checkFrame).La("t3", "RescueShotState");
        c.Beqz("v0", "RescueShotUse").Nop();
        if (!actorBounds.IsEmpty)
        {
            c.Li("t0", CinematicActorSight.MeshObstruction).Bne("v0", "t0", "RescueRetryActors").Lw("t1", Selected, "t3");
            c.Li("t0", AdultPortraitShot).Beq("t1", "t0", "RescueSwapSides").Li("t0", AdultReturnShot);
            c.Bne("t1", "t0", "RescueRetryActors").Nop();
            c.Label("RescueSwapSides").Lbu("t8", HeldSide, "t3").Li("t0", 7).Xor("t8", "t8", "t0");
            c.B("RescueShotPlanOrder").Sw("zero", Ready, "t3");
        }
        c.Label("RescueRetryActors").B("RescueShotPlan").Sw("zero", Ready, "t3");

        if (!actorBounds.IsEmpty)
        {
            // The variant combines the side, the wider angle and the raised view.
            // Begin on the other side at 45 degrees, then use the other valid terrain angles.
            c.Label("RescueOrderCandidate").Lw("t0", Attempt, "sp").Lw("t8", Order, "sp").Nop();
            c.Xor("t0", "t0", "t8").Sw("t0", Candidate, "sp").Sltiu("t0", "t0", 4);
            c.Bnez("t0", "RescueShotStandard").Nop().La("t1", "RescueShotRaised").J("RescueShotStandard").Nop();
        }

        c.Label("RescueCheckCandidateActors").La("t9", "RescueCameraData").Addiu("a0", "sp", Camera).Addiu("a1", "sp", Focus);
        c.Jal(ActorRay).Lw("a2", 0, "t9").Bnez("v0", "RescueShotRejected").La("t3", "RescueShotState");
        if (!actorBounds.IsEmpty)
            c.Lw("t2", Candidate, "sp").Nop().Andi("t2", "t2", 1).Sb("t2", HeldSide, "t3");
        c.Lw("t0", Selected, "t3").Li("t1", WideShot).Bne("t0", "t1", "RescueSaveSight").Addiu("t1", "t3", ShotRay);
        c.Addiu("t1", "t3", WideRay);
        c.Label("RescueSaveSight").Addiu("t0", "sp", Camera).Addiu("t2", "sp", Camera + RayBytes);
        c.Label("RescueSaveSightWord").Lw("t3", 0, "t0").Addiu("t0", "t0", 4).Addiu("t1", "t1", 4);
        c.Bne("t0", "t2", "RescueSaveSightWord").Sw("t3", -4, "t1").J("RescueActorsClear").Nop();

        c.Label("RescueCheckWideFallback").Lw("t0", WideReady, "t3").Nop().Beqz("t0", "RescueShotReturn").La("t9", "RescueCameraData");
        c.Addiu("a0", "t3", WideRay).Addiu("a1", "a0", 12).Jal(ActorRay).Lw("a2", 0, "t9");
        c.Beqz("v0", "RescueShotReturn").La("t3", "RescueShotState");
        c.J("RescueShotReturn").Sw("zero", WideReady, "t3");

        CinematicActorSight.Emit(c, ActorRay, host.ActorList, sequel: true, sineTable: host.SineTable, meshBounds: actorBounds);
    }

    internal static void EmitRayScratchCopy(NativeCaveAssembler.Block c)
    {
        c.Label("RescueShotCopyRay").Addiu("t2", "t0", 0x38);
        c.Label("RescueShotCopyWord").Lw("t3", 0, "t0").Addiu("t0", "t0", 4).Addiu("t1", "t1", 4)
            .Bne("t0", "t2", "RescueShotCopyWord").Sw("t3", -4, "t1");
        c.Jr("ra").Nop();
    }

    private static byte[] Shot(sbyte forward, sbyte side, short lift, ushort eyeLevel, byte flags = 0)
    {
        byte[] data = [unchecked((byte)forward), unchecked((byte)side), 0, 0, 0, 0, flags, 0];
        BinaryPrimitives.WriteInt16LittleEndian(data.AsSpan(2), lift);
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(4), eyeLevel);
        return data;
    }
}
