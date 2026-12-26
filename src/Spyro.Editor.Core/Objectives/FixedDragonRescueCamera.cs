using Spyro.Editor.Core.Exporting;

namespace Spyro.Editor.Core.Objectives;

/// <summary>Films the crystal break with the host game's native fixed-camera position and angles. The shot starts
/// at the gameplay camera, moves toward the rescue after the crack, and returns to the opening view.</summary>
internal static class FixedDragonRescueCamera
{
    internal readonly record struct Host(uint Camera, uint FixedFlag, uint FixedPose, uint Spyro, uint Angle, uint HorizontalLength,
        bool SubmitOnStart = false, uint Ray = 0, uint RayHit = 0, uint HatchPromptFlag = 0,
        uint ContactCooldown = 0, uint ModelTable = 0, uint SineTable = 0, uint ActorList = 0, uint SparxMoby = 0,
        bool CullCloseGameplaySpeaker = false, uint CrystalOpeningGameMode = 0, uint SpeechMode = 0, uint PendingSpeech = 0,
        SceneFacing.Host? Facing = null, bool FacingTurnsDragon = false);
    private const int Owner = 0, Origin = 4, Travel = 28, Saved = 52, Submitted = 72, Player = 92;
    private const int Adult = 100, Bytes = 104;
    private const int HatchKind = Bytes, PendingHatch = Bytes + 4, HatchEntry = Bytes + 8;
    private const int OpeningCut = 44;
    private const int PoseBytes = 20, AimHeight = 430, Lift = 210, MaximumTurn = 620;
    /// <summary>The shot ends when Spyro walks this far from where it began. The scene itself moves him back to his mark
    /// (<see cref="SceneFacing.DragonMark"/>), and a charge carries him on for a moment.</summary>
    private const int MaximumWalk = 2048;
    private const int AdultAim = 1660;
    private const int MinimumCameraDistance = 1200, WideOpeningDistance = 2816, MaximumGameplayDistance = 7200;
    internal const int AdultRadius = 56;
    internal const int AdultModel = 2, WideEntry = 1;
    internal const int OpeningSettled = DragonRescueAppearance.AppearAt + 29;

    internal static byte[] Weights()
    {
        const int returnAt = 60, last = DragonRescueAppearance.FinishAt - 1;
        static double Ease(double t) => t * t * (3 - 2 * t);
        return [.. Enumerable.Range(0, DragonRescueAppearance.FinishAt).Select(frame =>
        {
            double t = frame < DragonRescueAppearance.AppearAt ? 0
                : frame < OpeningSettled ? (double)(frame - DragonRescueAppearance.AppearAt) / (OpeningSettled - DragonRescueAppearance.AppearAt)
                : frame <= returnAt ? 1 : (double)(last - frame) / (last - returnAt);
            return (byte)Math.Round(255 * Ease(t));
        })];
    }

    internal static void Emit(NativeCaveAssembler.Block c, NativeCaveAssembler.Block d, Host host,
        bool voiced = false, bool hatch = false, bool conversationShots = true,
        (NativeCaveAssembler.Block Code, NativeCaveAssembler.Block Data)? shotStorage = null,
        NativeCaveAssembler.Block? actorStorage = null, ReadOnlySpan<byte> actorBounds = default)
    {
        bool shots = voiced && conversationShots;
        int gameplayModes = host.CrystalOpeningGameMode == 0 ? 2 : 3;
        uint cameraPosition = host.Camera + 0x2C, cameraAngles = host.Camera + 0x48, cameraMode = host.Camera + 0x50;
        // Start(a0 statue). An existing native camera or another rescue already owns the view.
        c.Label("RescueCameraStart");
        if (hatch)
        {
            c.B("RescueStartShared").Move("a1", "zero");
            c.Label("HatchCameraStart").Li("a1", 1).Label("RescueStartShared");
        }
        if (host.CrystalOpeningGameMode != 0)
        {
            c.LuiHi("t8", host.CrystalOpeningGameMode).LoLoad(0x23, "t0", "t8", host.CrystalOpeningGameMode);
            c.LuiHi("t9", "RescueCameraData").Bnez("t0", "RescueStartOut").LoLoad(0x09, "t9", "t9", "RescueCameraData");
        }
        else c.La("t9", "RescueCameraData");
        c.Lw("t0", Owner, "t9");
        if (shots)
        {
            c.LuiHi("t8", host.FixedFlag).Bnez("t0", "RescueStartOut").LoLoad(0x24, "t0", "t8", host.FixedFlag);
            c.LuiHi("t8", cameraMode).Bnez("t0", "RescueStartOut").LoLoad(0x09, "t8", "t8", cameraMode);
        }
        else
        {
            c.Nop().Bnez("t0", "RescueStartOut").Nop();
            c.LuiHi("t8", host.FixedFlag).LoLoad(0x24, "t0", "t8", host.FixedFlag).Nop().Bnez("t0", "RescueStartOut").La("t8", cameraMode);
        }
        c.Lw("t0", 0, "t8").Li("t1", 6).Beq("t0", "t1", "RescueStartView").Sltiu("t1", "t0", gameplayModes);
        c.Beqz("t1", "RescueStartOut").Nop();
        c.Label("RescueStartView").La("t8", cameraPosition);
        // A voiced rescue can cut to a checked wide shot when the gameplay eye is too close or still catching up.
        c.Lw("t0", 0, "t8").Lw("t1", 4, "t8").Lw("t2", 0x0C, "a0").Lw("t3", 0x10, "a0");
        if (!voiced) c.Nop(); // Keep earlier short-camera overlays readable at their recorded size.
        c.Subu("t2", "t2", "t0").Subu("t3", "t3", "t1");
        c.Sra("t4", "t2", 31).Xor("t2", "t2", "t4").Subu("t2", "t2", "t4");
        c.Sra("t4", "t3", 31).Xor("t3", "t3", "t4").Subu("t3", "t3", "t4");
        c.Addu("t2", "t2", "t3");
        if (shots)
        {
            if (hatch)
                c.Addiu("t0", "t2", -MinimumCameraDistance).Sltiu("t0", "t0", MaximumGameplayDistance - MinimumCameraDistance)
                    .Sltiu("t0", "t0", 1).And("t3", "t0", "a1").Bnez("t3", "RescueStartOut").Nop();
            c.Sltiu("t7", "t2", WideOpeningDistance).Sltiu("t0", "t2", MaximumGameplayDistance)
                .Sltiu("t0", "t0", 1).Or("t7", "t7", "t0");
        }
        else
            c.Sltiu("t0", "t2", MinimumCameraDistance).Bnez("t0", "RescueStartOut")
                .Sltiu("t0", "t2", MaximumGameplayDistance).Beqz("t0", "RescueStartOut").Nop();
        c.Addiu("sp", "sp", -48).Sw("ra", 40, "sp").Sw("a0", 36, "sp");
        if (shots) c.Sw("t7", OpeningCut, "sp");
        if (hatch)
            c.Sw("a1", 28, "sp");
        for (int i = 0; i < 3; i++)
        {
            c.Lw("t0", 4 * i, "t8").Lw("t1", 0x0C + 4 * i, "a0");
            if (!voiced) c.Nop();
            c.Sw("t0", Origin + 4 * i, "t9");
            if (i < 2) c.Subu("t2", "t1", "t0").Sra("t2", "t2", 3);
            else if (voiced) EmitAimHeight(c, host, hatch);
            else c.Li("t2", Lift).Addiu("t1", "t1", AimHeight);
            c.Sw("t2", Travel + 4 * i, "t9").Subu("t1", "t1", "t0").Subu("t1", "t1", "t2").Sw("t1", 16 + 4 * i, "sp");
        }
        if (hatch)
        {
            c.Beqz("a1", "RescueStartAngles").Move("a1", "t8");
            c.Addiu("a2", "t9", Travel).Jal("HatchCameraCandidate").Addiu("a3", "sp", 16);
            c.Beqz("v0", "RescueStartReturn").Nop().La("t9", "RescueCameraData");
            c.Sw("v1", 32, "sp");
            c.Label("RescueStartAngles");
        }
        if (shots && !hatch) c.Addiu("t8", "t8", (int)(cameraAngles - cameraPosition));
        else c.La("t8", cameraAngles);
        if (voiced)
        {
            c.Lhu("t0", 0, "t8").Lhu("t1", 2, "t8").Lhu("t2", 4, "t8");
            c.Sw("t0", Origin + 12, "t9").Sw("t1", Origin + 16, "t9").Sw("t2", Origin + 20, "t9");
        }
        else
            for (int i = 0; i < 3; i++) c.Lhu("t0", 2 * i, "t8").Nop().Sw("t0", Origin + 12 + 4 * i, "t9");
        if (hatch)
            c.Lw("t0", 28, "sp").Nop().Bnez("t0", "RescueStartPitch").Nop();
        c.Lw("a0", 16, "sp").Lw("a1", 20, "sp").Jal(host.Angle).Li("a2", 1);
        c.Sw("v0", 32, "sp");
        if (hatch) c.Label("RescueStartPitch");
        c.Addiu("a0", "sp", 16).Jal(host.HorizontalLength).Move("a1", "zero");
        // The native angle helper consumes its precision argument. Both calls need 4,096ths of a turn.
        c.Move("a0", "v0").Lw("a1", 24, "sp").Nop().Subu("a1", "zero", "a1").Jal(host.Angle).Li("a2", 1);
        c.La("t9", "RescueCameraData").Lw("t1", 32, "sp").Lw("t0", Origin + 16, "t9").Nop();
        c.Subu("t0", "v0", "t0").Sll("t0", "t0", 20).Sra("t0", "t0", 20).Sw("t0", Travel + 16, "t9");
        c.Lw("t0", Origin + 20, "t9").Nop().Subu("t0", "t1", "t0").Sll("t0", "t0", 20).Sra("t0", "t0", 20).Sw("t0", Travel + 20, "t9");
        if (hatch)
        {
            // The hatch planner already checked its wider yaw against the opening eye.
            c.Lw("t2", 28, "sp").Nop().Bnez("t2", "HatchSaveView").Nop();
        }
        c.Addiu("t0", "t0", MaximumTurn).Sltiu("t0", "t0", 2 * MaximumTurn + 1);
        if (shots)
        {
            c.Lw("t2", OpeningCut, "sp").Sltiu("t0", "t0", 1).Or("t2", "t2", "t0");
            c.Lw("t1", Adult, "t9").LuiHi("t8", host.FixedPose).Or("t2", "t2", "t1").Sw("t2", Adult, "t9");
            c.LoLoad(0x09, "t8", "t8", host.FixedPose);
        }
        else c.Beqz("t0", "RescueStartReturn").La("t8", host.FixedPose);
        if (hatch) c.Label("HatchSaveView").La("t8", host.FixedPose);
        c.Move("t3", "t8").Move("t4", "t9").Addiu("t5", "t8", PoseBytes);
        c.Label("RescueSaveFixedPose").Lw("t0", 0, "t3").Addiu("t3", "t3", 4);
        c.Sw("t0", Saved, "t4").Sw("t0", Submitted, "t4").Bne("t3", "t5", "RescueSaveFixedPose").Addiu("t4", "t4", 4);
        c.La("t8", host.Spyro).Lw("t0", 0, "t8").Lw("t1", 4, "t8").Lw("t2", 36, "sp");
        c.Sw("t0", Player, "t9").Sw("t1", Player + 4, "t9").Sw("t2", Owner, "t9");
        if (hatch)
        {
            c.Lw("t1", 28, "sp").Lw("t3", PendingHatch, "t9").Sw("t1", HatchKind, "t9");
            c.Bne("t2", "t3", "HatchEntrySet").Move("t0", "zero");
            c.Sw("zero", PendingHatch, "t9").Li("t0", -1);
            c.Label("HatchEntrySet").Sw("t0", HatchEntry, "t9");
            if (host.HatchPromptFlag != 0)
                c.LuiHi("t0", host.HatchPromptFlag).LoLoad(0x2B, "t1", "t0", host.HatchPromptFlag);
        }
        if (shots)
            c.La("t1", "RescueShotState").Sw("zero", 0, "t1");
        if (host.SubmitOnStart)
        {
            // The host's per-frame hook can run before its object updates, so submit the opening view here.
            c.Lw("ra", 40, "sp").Addiu("sp", "sp", 48).J("RescueCameraTick").Li("a0", 1);
        }
        else
            c.La("t8", host.FixedFlag).Li("t0", 1).Sb("t0", 0, "t8");
        c.Label("RescueStartReturn").Lw("ra", 40, "sp").Addiu("sp", "sp", 48);
        c.Label("RescueStartOut").Jr("ra").Nop();

        // Tick(a0: the placed objects are valid this update). Leave a camera taken over by a native scene alone.
        c.Label("RescueCameraTick").La("t9", "RescueCameraData").Lw("t6", Owner, "t9");
        if (shots) c.LuiHi("t0", host.FixedFlag); else c.Nop();
        c.Beqz("t6", hatch && host.HatchPromptFlag != 0 ? "RescueForget" : "RescueTickOut").La("t8", host.FixedPose);
        if (!shots) c.LuiHi("t0", host.FixedFlag);
        c.LoLoad(0x24, "t0", "t0", host.FixedFlag);
        if (shots) c.Move("t3", "t8"); else c.Nop();
        c.Sltiu("t0", "t0", 2).Beqz("t0", "RescueForget").Nop();
        if (!shots) c.Move("t3", "t8");
        c.Move("t4", "t9").Addiu("t5", "t8", PoseBytes);
        c.Label("RescueCheckSubmitted").Lw("t0", 0, "t3").Lw("t1", Submitted, "t4").Addiu("t3", "t3", 4);
        c.Bne("t0", "t1", "RescueForget").Addiu("t4", "t4", 4).Bne("t3", "t5", "RescueCheckSubmitted").Nop();
        c.Beqz("a0", "RescueRelease").La("t0", cameraMode);
        c.Lw("t0", 0, "t0").Li("t1", 6).Beq("t0", "t1", "RescueTickView").Sltiu("t1", "t0", gameplayModes);
        c.Beqz("t1", "RescueRelease").Nop();
        c.Label("RescueTickView").La("t0", host.Spyro);
        if (hatch)
            c.Lw("t1", HatchKind, "t9").Nop().Bnez("t1", "HatchCameraTime").Nop();
        c.Lbu("t6", 0x48, "t6").Nop().Addiu("t6", "t6", -DragonRescueAppearance.State);
        if (voiced)
        {
            c.Li("t1", DragonRescueVoiceRuntime.State - DragonRescueAppearance.State).Bne("t6", "t1", "RescueReadWeight").Nop();
            c.LuiHi("t7", "RescueVoiceData", DragonRescueVoiceRuntime.CameraTick)
                .LoLoad(0x23, "t6", "t7", "RescueVoiceData", DragonRescueVoiceRuntime.CameraTick).Nop();
            c.Label("RescueReadWeight");
        }
        c.Sltiu("t1", "t6", DragonRescueAppearance.FinishAt).Beqz("t1", "RescueRelease").La("t7", "RescueCameraWeights");
        if (hatch)
        {
            c.B("RescueCheckPlayer").Nop();
            // The host resumes tracking from the settled eye when the light closes.
            c.Label("HatchCameraTime");
            if (EggHatchAppearance.UsesLongClock)
            {
                c.Lbu("t2", 0x3C, "t6");
                EggHatchAppearance.ReadLongClock(c, "t6", "t1", "t7", "RescueRelease");
                c.Move("t6", "t1");
            }
            else
                c.Lbu("t1", 0x48, "t6").Lbu("t2", 0x3C, "t6").Addiu("t6", "t1", -EggHatchAppearance.State);
            c.Sltiu("t1", "t6", EggHatchAppearance.MaxPhaseTicks).Beqz("t1", "RescueRelease").Nop();
            c.Beqz("t2", "HatchCameraWeight").Nop().B("HatchCameraWeight").Addiu("t6", "t6", EggHatchAppearance.AppearAt);
            c.Label("HatchCameraWeight").La("t7", "HatchCameraWeights");
            c.Lw("t1", HatchEntry, "t9").Li("t2", -1).Beqz("t1", "RescueCheckPlayer").Nop();
            // A resumed view eases into the new shot with the short return curve in reverse.
            c.Bne("t1", "t2", "HatchResumeElapsed").Addiu("t2", "t6", 1);
            c.Move("t1", "t2").Sw("t1", HatchEntry, "t9");
            c.Label("HatchResumeElapsed").Subu("t2", "t2", "t1").Sltiu("t1", "t2", HatchCamera.ReturnTicks);
            c.Beqz("t1", "HatchResumeSettled").Li("t1", HatchCamera.End - 1);
            c.B("RescueCheckPlayer").Subu("t6", "t1", "t2");
            c.Label("HatchResumeSettled").Li("t6", HatchCamera.SettleTicks);
            c.Label("RescueCheckPlayer");
        }
        for (int i = 0; i < 2; i++)
        {
            c.Lw("t1", 4 * i, "t0").Lw("t2", Player + 4 * i, "t9").Addiu("t1", "t1", MaximumWalk);
            c.Subu("t1", "t1", "t2").Sltiu("t1", "t1", 2 * MaximumWalk + 1).Beqz("t1", "RescueRelease").Nop();
        }
        if (host.Facing is { } facing)
            EmitWatcherFacing(c, host, facing, faceSpyro: !hatch && host.FacingTurnsDragon);
        if (shots)
        {
            if (hatch)
                c.Lw("t1", HatchKind, "t9").Nop().Bnez("t1", "RescueUseTravel").Nop();
            c.Addiu("sp", "sp", -24).Sw("ra", 16, "sp").Jal("RescueConversationTravel").Sw("t6", 20, "sp");
            c.Move("t4", "v0").Lw("t6", 20, "sp").Lw("ra", 16, "sp").Addiu("sp", "sp", 24);
            c.La("t9", "RescueCameraData").La("t8", host.FixedPose).La("t7", "RescueCameraWeights");
            // A fast drive can deliver the first moving pose before the opening
            // move finishes. A close or off-axis entry cuts to the new eye immediately.
            c.Lw("t3", Adult, "t9").LuiHi("t1", "RescueVoiceData", DragonRescueVoiceRuntime.SawAudio).Addiu("t0", "t9", Travel);
            c.Beq("t4", "t0", "RescueWideUnavailable").Andi("t3", "t3", WideEntry);
            c.LoLoad(0x23, "t1", "t1", "RescueVoiceData", DragonRescueVoiceRuntime.SawAudio)
                .Sltiu("t0", "t6", OpeningSettled).Beqz("t0", "RescueBlend").Or("t1", "t1", "t3");
            c.Beqz("t1", "RescueBlend").Nop().Li("t6", OpeningSettled);
            if (hatch)
                c.B("RescueBlend").Nop();
        }
        if (hatch)
            c.Label("RescueUseTravel");
        if (!shots || hatch)
            c.Addiu("t4", "t9", Travel);
        if (shots || hatch)
            c.Label("RescueBlend");
        c.Addu("t7", "t7", "t6").Lbu("t7", 0, "t7").Move("t6", "zero");
        c.Label("RescueTranslate");
        c.Addu("t5", "t9", "t6").Addu("t2", "t4", "t6").Lw("t0", Origin, "t5").Lw("t1", 0, "t2").Addu("t5", "t8", "t6");
        c.Mult("t1", "t7").Mflo("t1").Sra("t1", "t1", 8).Addu("t0", "t0", "t1");
        c.Sw("t0", 0, "t5").Addiu("t6", "t6", 4).Sltiu("t1", "t6", 12).Bnez("t1", "RescueTranslate").Nop();
        // The interpolated angles use full words in the scene and packed halfwords in the host.
        c.Move("t2", "t9").Move("t3", "t4").Addiu("t5", "t8", 12).Addiu("t6", "t8", 18);
        c.Label("RescueRotate").Lw("t0", Origin + 12, "t2").Lw("t1", 12, "t3").Addiu("t2", "t2", 4);
        c.Mult("t1", "t7").Mflo("t1").Sra("t1", "t1", 8).Addu("t0", "t0", "t1").Andi("t0", "t0", 0xFFF);
        c.Sh("t0", 0, "t5").Addiu("t5", "t5", 2).Bne("t5", "t6", "RescueRotate").Addiu("t3", "t3", 4);
        c.Move("t3", "t8").Move("t4", "t9").Addiu("t5", "t8", PoseBytes);
        c.Label("RescueRememberSubmitted").Lw("t0", 0, "t3").Addiu("t3", "t3", 4);
        c.Sw("t0", Submitted, "t4").Bne("t3", "t5", "RescueRememberSubmitted").Addiu("t4", "t4", 4);
        // A transition between ordinary camera modes can clear the flag without changing the submitted pose.
        c.LuiHi("t0", host.FixedFlag).Li("t1", 1);
        if (host.ContactCooldown != 0)
        {
            // Year of the Dragon subtracts up to four ticks before checking queued contact hits.
            // Refresh a short floor while the shot owns the camera and let the native timer expire on release.
            const int contactFloor = 5;
            c.LoLoad(0x28, "t1", "t0", host.FixedFlag);
            c.LuiHi("t0", host.ContactCooldown).LoLoad(0x23, "t2", "t0", host.ContactCooldown).Li("t1", contactFloor);
            c.Sltiu("t2", "t2", contactFloor).Beqz("t2", "RescueTickOut").Nop();
            c.Jr("ra").LoLoad(0x2B, "t1", "t0", host.ContactCooldown);
        }
        else
            c.B("RescueTickOut").LoLoad(0x28, "t1", "t0", host.FixedFlag);
        if (shots)
        {
            // A failed wide cut leaves the native view in charge. The host that submits on
            // start first runs this tick before it has queued the dragon's voice.
            var fallback = actorStorage ?? shotStorage?.Code ?? c;
            fallback.Label("RescueWideUnavailable");
            if (host.SubmitOnStart && host.CrystalOpeningGameMode == 0)
            {
                fallback.Lw("t1", 0, "t1").Nop().Sltu("t1", "zero", "t1").And("t3", "t1", "t3");
            }
            fallback.Beqz("t3", "RescueBlend").Nop();
            if (fallback != c) fallback.B("RescueRelease").Nop();
        }
        c.Label("RescueRelease");
        c.Move("t3", "t8").Move("t4", "t9").Addiu("t5", "t8", 16);
        c.Label("RescueRestorePose").Lw("t0", Saved, "t4").Addiu("t4", "t4", 4);
        c.Sw("t0", 0, "t3").Addiu("t3", "t3", 4).Bne("t3", "t5", "RescueRestorePose").Nop();
        c.Lhu("t0", Saved + 16, "t9").LuiHi("t1", host.FixedFlag).Sh("t0", 16, "t8");
        c.LoLoad(0x28, "zero", "t1", host.FixedFlag);
        c.Label("RescueForget").Sw("zero", Owner, "t9");
        if (hatch && host.HatchPromptFlag != 0)
            c.LuiHi("t0", host.HatchPromptFlag).LoLoad(0x2B, "zero", "t0", host.HatchPromptFlag);
        if (shots && host.SparxMoby != 0)
            c.J("RescueSparxVisibility").Move("a0", "zero");
        c.Label("RescueTickOut").Jr("ra").Nop();

        d.Label("RescueCameraData").Bytes(new byte[hatch ? Bytes + 12 : voiced ? Bytes : Adult]);
        d.Label("RescueCameraWeights").Bytes(Weights());
        if (shots)
        {
            DragonRescueShots.Emit(shotStorage?.Code ?? c, shotStorage?.Data ?? d, host, Origin, Travel, Adult,
                actorCode: host.ActorList == 0 ? null : actorStorage ?? c,
                actorBounds: actorBounds, cameraCode: c);
            if (host.SparxMoby != 0)
                DragonRescueShots.EmitSparxVisibility(c, shotStorage?.Data ?? d, host.SparxMoby);
        }
        if (hatch)
        {
            // Frame the top of Miles's jump even from the closer view a native conversation leaves behind.
            HatchCamera.EmitCandidate(c, host, (int)(cameraAngles + 4 - cameraPosition), HatchCamera.WideViewTurn, focusHeight: 500);
            d.Label("HatchCameraWeights").Bytes(HatchCamera.Weights());
        }
        if (shots || hatch)
            DragonRescueShots.EmitRayScratchCopy(shotStorage?.Code ?? c);
    }

    /// <param name="faceSpyro">A dragon also turns to face Spyro where he stopped (a hatching egg keeps its own angle).</param>
    private static void EmitWatcherFacing(NativeCaveAssembler.Block c, Host host, SceneFacing.Host facing, bool faceSpyro)
    {
        const string done = "RescueWatcherFacingDone";
        if (facing.Spyro != host.Spyro || facing.StillStates != null) throw new ArgumentException("The shot turns Spyro by his speeds.", nameof(facing));
        // A scripted view can outlast the momentum that brought Spyro into it. Turn him toward the actor once he
        // stands still (no stick, only residual slide), as SceneFacing does, leaving native movement in charge. t0 is Spyro.
        c.Lw("t1", facing.TargetSpeed, "t0").Lw("t2", facing.Speed, "t0").Sltiu("t3", "t6", DragonRescueAppearance.AppearAt);
        c.Srl("t2", "t2", 8).Or("t1", "t1", "t2").Or("t1", "t1", "t3").Bnez("t1", done).Lw("t2", Owner, "t9");
        c.Lw("t1", 0, "t0").Lw("a0", 0x0C, "t2").Lw("a1", 0x10, "t2").Lw("t2", 4, "t0");
        c.Subu("a0", "a0", "t1").Subu("a1", "a1", "t2").Or("t2", "a0", "a1");
        c.Beqz("t2", done).Move("t5", "ra");
        // Both native angle routines preserve the temporary registers.
        c.Jal(host.Angle).Li("a2", 1);
        c.Lw("t1", facing.Heading, "t0").Move("ra", "t5");
        SceneFacing.EmitStep(c, "v0", "t1", "t2");
        c.Srl("t2", "t1", 4).Sb("t2", 0x0E, "t0").Sw("t1", facing.Heading, "t0").Sw("t1", facing.HeadingCopy, "t0");
        if (faceSpyro)
            c.Lw("t2", Owner, "t9").Addiu("t3", "v0", 2048).Srl("t3", "t3", 4).Sb("t3", 0x46, "t2");
        c.Label(done);
    }

    private static void EmitAimHeight(NativeCaveAssembler.Block c, Host host, bool hatch)
    {
        c.Li("t2", Lift);
        if (host.ModelTable != 0)
        {
            c.Sw("zero", Adult, "t9");
            if (hatch) c.Bnez("a1", "RescueAimHeight").Nop();
            BranchUnlessAdult(c, host.ModelTable, "RescueAimHeight");
            c.Li("t3", AdultModel).Sw("t3", Adult, "t9").Addiu("t1", "t1", AdultAim - AimHeight);
        }
        c.Label("RescueAimHeight").Addiu("t1", "t1", AimHeight);
    }

    // The second animation's view radius identifies the adult at the donor's scale.
    internal static void BranchUnlessAdult(NativeCaveAssembler.Block c, uint models, string smaller)
    {
        c.Lhu("t3", 0x36, "a0").LuiHi("t4", models).Sll("t3", "t3", 2).Addu("t4", "t4", "t3");
        c.LoLoad(0x23, "t3", "t4", models).Nop().Beqz("t3", smaller).Nop();
        c.Lw("t3", 0x40, "t3").Nop().Beqz("t3", smaller).Nop();
        c.Lbu("t3", 7, "t3").Nop().Sltiu("t3", "t3", AdultRadius).Bnez("t3", smaller).Nop();
    }

    internal static void EmitHatchInterruption(NativeCaveAssembler.Block c, string release)
    {
        // Dialogue can borrow the view. Loading, leaving the level or losing the object list cancels a pending shot.
        c.Label("HatchCameraInterrupt").La("t9", "RescueCameraData");
        c.Beqz("a0", "HatchCameraDiscard").Lw("t0", Owner, "t9").Lw("t1", HatchKind, "t9");
        c.Beqz("t0", "HatchCameraYield").Nop().Beqz("t1", "HatchCameraYield").Nop();
        c.B("HatchCameraYield").Sw("t0", PendingHatch, "t9");
        c.Label("HatchCameraDiscard").Sw("zero", PendingHatch, "t9");
        c.Label("HatchCameraYield").J(release).Move("a0", "zero");

        // Called with a saved egg from the validated level list. Wait for the native view to settle, then choose
        // the side again from the current eye and Spyro's new position. There is no time to reframe during departure.
        c.Label("HatchCameraResume").La("t9", "RescueCameraData").Lw("t0", PendingHatch, "t9").Nop();
        c.Bne("t0", "a0", "RescueStartOut").Nop();
        if (EggHatchAppearance.UsesLongClock)
        {
            c.Lbu("t1", 0x3C, "a0");
            EggHatchAppearance.ReadLongClock(c, "a0", "t2", "t0", "HatchResumeDiscard");
            c.Move("t0", "t2");
        }
        else
            c.Lbu("t0", 0x48, "a0").Lbu("t1", 0x3C, "a0").Addiu("t2", "t0", -EggHatchAppearance.State);
        c.Beqz("t1", "HatchResumeTry").Sltiu("t2", "t2", EggHatchAppearance.VisibleTicks - HatchCamera.ReturnTicks);
        c.Bnez("t2", "HatchResumeTry").Nop();
        c.Label("HatchResumeDiscard").Jr("ra").Sw("zero", PendingHatch, "t9");
        c.Label("HatchResumeTry").Andi("t0", "t0", 3).Bnez("t0", "RescueStartOut").Nop();
        c.J("HatchCameraStart").Nop();
    }
}
