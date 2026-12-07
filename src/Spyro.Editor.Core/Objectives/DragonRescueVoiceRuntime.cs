using Spyro.Editor.Core.Exporting;

namespace Spyro.Editor.Core.Objectives;

/// <summary>Uses the level's native speech player and keeps the dragon in its scene until the disc reaches the end.</summary>
internal static class DragonRescueVoiceRuntime
{
    internal const int State = 0x71;
    internal const int DepartureAt = 24, CollapseTicks = 32, ExitTicks = 164;
    private const int CameraReturnAt = 144;
    private const int Owner = 0, Keys = 4, KeyCount = 8, Lead = 16;
    internal const int SawAudio = 12;
    internal const int Exit = 20, CameraTick = 24, SceneTick = 28, TailSector = 32;
    internal const int Ride = 36;
    private const int Cross = 0x40;
    private const int LastCameraHold = 60, SeekTimeout = 260, ExitClockStall = 30;

    internal readonly record struct Host(uint Queue, uint Mode, uint Active, uint Pending, uint Models, uint Player,
        uint Pressed, uint Angle, uint Retire = 0, uint PlaySound = 0, uint FrameTicks = 0, byte? LocalDeparture = null,
        uint SpatialSoundChannels = 0, uint CameraMode = 0,
        uint PlayerMoving = 0, uint PlayerHeading = 0, uint PlayerHeadingCopy = 0);

    // The two native angle functions preserve the temporary registers and return
    // a byte yaw at precision zero. The compact scene stores this in camera padding.
    internal static void EmitDirection(NativeCaveAssembler.Block c, Host host, bool separate)
    {
        if (separate) c.Label("RescueVoiceDirection");
        c.LoLoad(0x23, "a1", "t4", host.Player + 4);
        c.Subu("a0", "a0", "t6").Subu("a1", "a1", "t7");
        c.Jal(host.Angle).Move("a2", "zero");
        if (!separate && host.PlayerHeading != 0)
        {
            // Spyro's settled pose should face the speaker during the cut to dialogue.
            // The native angle above already gives the reverse sightline.
            c.LoLoad(0x23, "t5", "t4", host.PlayerMoving).Addiu("t6", "v0", 128);
            c.Bnez("t5", "RescueVoiceHeadingReady").Andi("t6", "t6", 0xFF);
            c.LoLoad(0x28, "t6", "t4", host.Player + 0x0E).Sll("t6", "t6", 4);
            c.LoLoad(0x2B, "t6", "t4", host.PlayerHeading);
            if (host.PlayerHeadingCopy != 0)
                c.LoLoad(0x2B, "t6", "t4", host.PlayerHeadingCopy);
            c.Label("RescueVoiceHeadingReady");
        }
        if (separate) c.J("RescueVoiceQueue");
        c.Move("ra", "t9");
    }

    internal static void Emit(NativeCaveAssembler.Block c, NativeCaveAssembler.Block d, Host host, bool cinematicControls = false,
        bool conversationShots = false, NativeCaveAssembler.Block? expandedPoseData = null, bool cullCloseGameplaySpeaker = false,
        bool separateDirection = false)
    {
        // The three stream records share the same signed-offset base in both host engines.
        static uint LoadBase(uint address) => (address + 0x8000) >> 16;
        if (LoadBase(host.Mode) != LoadBase(host.Active) || LoadBase(host.Mode) != LoadBase(host.Pending))
            throw new ArgumentException("The rescue audio records must share a native load base.", nameof(host));
        c.Label("RescueVoiceStart");
        c.La("t0", "RescueVoiceData").Lw("t1", Owner, "t0").La("t2", "RescueVoiceAddress");
        c.Bnez("t1", "VoiceStartOut").Lw("t3", 8, "t2").LuiHi("t4", host.Mode);
        c.Beqz("t3", "VoiceStartOut").LoLoad(0x23, "t3", "t4", host.Mode).Li("t5", 1);
        c.Bne("t3", "t5", "VoiceStartOut").LoLoad(0x23, "t4", "t4", host.Pending);
        c.Lhu("t3", 0x36, "a0").Bnez("t4", "VoiceStartOut").LuiHi("t4", host.Models);
        c.LoLoad(0x09, "t4", "t4", host.Models).Sll("t3", "t3", 2).Addu("t4", "t4", "t3").Lw("t4", 0, "t4").Nop();
        // The host's model loader has relocated the animation-header pointer.
        c.Beqz("t4", "VoiceStartOut").Nop().Lw("t3", 0x40, "t4").Nop().Lbu("t5", 0, "t3");
        byte[][] profiles = expandedPoseData == null ? DragonRescueAppearance.DialoguePoses
            : [.. DragonRescueAppearance.DialoguePoses, DragonRescueAppearance.ExpandedCompactPoses];
        c.La("t6", "VoicePoseIndices").Li("t4", DragonRescueAppearance.DialogueFrameCount(profiles[0]));
        for (int i = 0; i < profiles.Length - 1; i++)
        {
            c.Beq("t5", "t4", "VoiceQueue").Li("t4", DragonRescueAppearance.DialogueFrameCount(profiles[i + 1])).Addiu("t6", "t6", profiles[i].Length);
        }
        // The complete clip has a fixed six-tick interval, so it needs no pose table.
        c.Beq("t5", "t4", "VoiceQueue").Li("t4", DragonRescueAppearance.FullDialogueFrameCount);
        c.Bne("t5", "t4", "VoiceStartOut").Move("t6", "zero");
        c.Label("VoiceQueue").Sw("a0", Owner, "t0").Sw("t6", Keys, "t0").Sw("t5", KeyCount, "t0");
        c.Sw("zero", SawAudio, "t0").Sw("zero", Lead, "t0").Sw("zero", Exit, "t0").Sw("zero", SceneTick, "t0");
        c.Sw("zero", TailSector, "t0");
        if (host.CameraMode != 0) c.Sw("zero", Ride, "t0");
        c.Li("t1", DragonRescueAppearance.AppearAt).Sw("t1", CameraTick, "t0");
        c.Move("t8", "a0").Move("t9", "ra").LuiHi("t4", host.Player);
        c.Lw("t6", 0x0C, "t8").Lw("t7", 0x10, "t8");
        if (separateDirection) c.J("RescueVoiceDirection");
        c.LoLoad(0x23, "a0", "t4", host.Player);
        if (!separateDirection) EmitDirection(c, host, separate: false);
        c.Label("RescueVoiceQueue").Li("t4", State).Sb("t4", 0x48, "t8").Sb("v0", 0x46, "t8");
        c.Lw("a0", 8, "t2").Lw("a1", 12, "t2").J(host.Queue).Li("a2", DragonRescueDialogue.Channel);
        c.Label("VoiceStartOut").Jr("ra").Nop();

        // The voice stream includes the quiet lead-in and the departure cues. Use its sector
        // position throughout the rescue so a slow drawing frame cannot delay the visible exit.
        c.Label("RescueVoiceTick").La("t0", "RescueVoiceData").Lw("t1", Owner, "t0").La("t2", "RescueVoiceAddress");
        c.Beqz("t1", "VoiceTickOut").Lw("t2", 8, "t2");
        c.Beqz("a0", "VoiceCancel").Nop();
        if (conversationShots)
            c.J("RescueShotRestoreSpeaker").Nop().Label("RescueSpeakerRestored");
        // A fixed rescue keeps the dialogue through its own shot. If terrain or a native
        // camera takes the view, keep the same spoken poses while Spyro is nearby.
        int range = cinematicControls && host.CameraMode == 0 ? 2600 : 1800;
        if (host.CameraMode != 0)
        {
            // The native lift and throw cameras (11 and 9) can carry Spyro past the
            // listening range. Keep the original line running after that trip.
            c.Lw("t4", Ride, "t0").LuiHi("t3", host.CameraMode);
            c.Bnez("t4", "VoiceInRange").LoLoad(0x23, "t4", "t3", host.CameraMode);
            c.Li("t5", 9).Andi("t4", "t4", 0xFFFD);
            c.Bne("t4", "t5", "VoiceCheckRange").LuiHi("t3", host.Player);
            c.B("VoiceInRange").Sw("t4", Ride, "t0");
            c.Label("VoiceCheckRange");
        }
        else c.LuiHi("t3", host.Player);
        if (cinematicControls)
            c.LuiHi("t4", "RescueCameraData").LoLoad(0x23, "t4", "t4", "RescueCameraData");
        c.LoLoad(0x09, "t3", "t3", host.Player);
        if (cinematicControls) c.Beq("t1", "t4", "VoiceInRange");
        c.Addiu("t8", "t1", 0x0C).Addiu("t9", "t3", 12);
        c.Label("VoiceRange").Lw("t4", 0, "t3").Lw("t5", 0, "t8").Addiu("t3", "t3", 4);
        c.Subu("t4", "t4", "t5").Addiu("t4", "t4", range).Sltiu("t4", "t4", 2 * range + 1);
        c.Beqz("t4", "VoiceRetire").Addiu("t8", "t8", 4).Bne("t3", "t9", "VoiceRange").Nop();
        if (cinematicControls || host.CameraMode != 0) c.Label("VoiceInRange");
        c.Lw("t7", Exit, "t0").Lw("t8", TailSector, "t0");
        if (host.LocalDeparture != null)
            c.La("t3", host.FrameTicks).Bnez("t8", "VoiceLocalClock").Lw("t5", 0, "t3");
        c.LuiHi("t3", host.Mode).LoLoad(0x23, "t4", "t3", host.Mode).Li("t5", 2);
        c.Bne("t4", "t5", "VoiceBeforeAudio").LoLoad(0x23, "t4", "t3", host.Active);
        c.LoLoad(0x23, "t5", "t3", host.Active + 4);
        if (host.LocalDeparture == null)
        {
            c.Beqz("t8", "VoiceOriginalStream").Nop();
            c.Beq("t4", "t8", "VoiceReadSector").Nop();
            c.Beq("t4", "t2", "VoiceWaitForTail").Nop();
            c.Label("VoiceOriginalStream");
        }
        c.Bne("t4", "t2", "VoiceRetire").Nop();
        c.Label("VoiceReadSector").Subu("t5", "t5", "t2").Beqz("t5", "VoiceLead").Li("t6", 1);
        c.Sw("t6", SawAudio, "t0");
        c.Sll("t5", "t5", 1).Li("t6", 5).Word(Divide(13, 14)).Mflo("t5");
        c.Sltiu("t6", "t5", DragonRescueDialogue.SceneTicks);
        c.Bnez("t6", "VoiceDuringSpeech").Addiu("t5", "t5", -DragonRescueDialogue.SceneTicks);
        c.Andi("t5", "t5", 0xFFFE).Word(Compare(15, 13, 14));
        c.Bnez("t6", "VoiceUseClock").Lw("t6", Lead, "t0").Nop();
        // A stalled disc leaves a short grace period, then the ending completes on the game clock.
        c.Addiu("t6", "t6", 2).Sltiu("t5", "t6", ExitClockStall);
        c.Beqz("t5", "VoiceFinish").Sw("t6", Lead, "t0").B("VoiceStoreExit").Nop();
        c.Label("VoiceUseClock").Move("t7", "t5").B("VoiceStoreExit").Sw("zero", Lead, "t0");
        c.Label("VoiceDuringSpeech").Bnez("t7", "VoiceFinish").Sw("zero", Lead, "t0");
        c.B("VoicePose").Addiu("t5", "t5", DragonRescueDialogue.SceneTicks);

        c.Label("VoiceBeforeAudio").Bnez("t7", "VoiceFinish").Lw("t6", SawAudio, "t0");
        if (host.LocalDeparture == null)
            c.Bnez("t8", "VoiceWaitForTail").Nop();
        // Load the request while the previous load of SawAudio completes.
        c.LoLoad(0x23, "t4", "t3", host.Pending).Bnez("t6", "VoiceFinish").Nop();
        c.Bne("t4", "t2", "VoiceRetire").Nop();
        c.Label("VoiceLead").Bnez("t7", "VoiceFinish").Lw("t5", Lead, "t0").Nop().Addiu("t5", "t5", 2);
        c.Sltiu("t6", "t5", SeekTimeout).Beqz("t6", "VoiceRetire").Sw("t5", Lead, "t0");
        c.B("VoicePose").Move("t5", "zero");
        if (host.LocalDeparture == null)
        {
            // Keep the pose and camera steady while the host seeks to the farewell.
            c.Label("VoiceWaitForTail").LoLoad(0x23, "t4", "t3", host.Pending).Lw("t5", Lead, "t0");
            c.Bne("t4", "t8", "VoiceRetire").Addiu("t5", "t5", 2);
            c.Sltiu("t6", "t5", SeekTimeout).Beqz("t6", "VoiceRetire").Sw("t5", Lead, "t0");
            c.Jr("ra").Nop();
        }

        if (host.LocalDeparture != null)
        {
            // The native sound plays in real time. Use elapsed video ticks even on a slow drawing frame.
            c.Label("VoiceLocalClock").B("VoiceStoreExit").Addu("t7", "t7", "t5");
        }
        c.Label("VoiceFinish").Addiu("t7", "t7", 2);
        c.Label("VoiceStoreExit").Sw("t7", Exit, "t0");
        c.Sltiu("t5", "t7", ExitTicks).Beqz("t5", "VoiceComplete").Li("t6", LastCameraHold);
        c.Sltiu("t5", "t7", CameraReturnAt).Bnez("t5", "VoiceExitPose").Nop();
        c.Addiu("t6", "t7", LastCameraHold - CameraReturnAt);
        c.Label("VoiceExitPose").Sw("t6", CameraTick, "t0").Lw("t8", KeyCount, "t0").Addiu("t5", "t7", -DepartureAt);
        c.Sltiu("t6", "t5", CollapseTicks).Addiu("t8", "t8", -1).Addiu("t7", "t8", -1);
        c.Bnez("t6", "VoiceDrawPose").Sra("t5", "t5", 1);
        c.Slti("t6", "t5", 0).Bnez("t6", "VoiceDrawPose").Move("t5", "zero");
        c.B("VoiceDrawPose").Move("t7", "t8");

        c.Label("VoicePose");
        if (host.SpatialSoundChannels != 0)
            EmitSpatialMix(c, host.SpatialSoundChannels);
        // The camera can move while the drive seeks. Only the advancing stream
        // can replace the crystal with the animated dragon.
        c.Lw("t4", Lead, "t0").Sra("t6", "t5", 2);
        c.Sra("t4", "t4", 1).Or("t6", "t6", "t4").Addiu("t6", "t6", DragonRescueAppearance.AppearAt);
        c.Sltiu("t7", "t6", LastCameraHold).Bnez("t7", "VoiceWeight").Lw("t3", CameraTick, "t0").Li("t6", LastCameraHold);
        // The first XA update clears the seek timer. Keep the camera's progress
        // until the source clock catches up, without advancing the pose clock.
        c.Label("VoiceWeight").Sw("t5", SceneTick, "t0").Sltu("t7", "t6", "t3").Bnez("t7", "VoiceKeysAtTick").Lw("t3", Keys, "t0");
        c.Sw("t6", CameraTick, "t0");
        c.Label("VoiceKeysAtTick").Bnez("t4", cullCloseGameplaySpeaker ? "RescueGameplayView" : "VoiceTickOut")
            .Li("t8", DragonRescueAppearance.NativePoseTicks);
        c.Word(Divide(13, 24)).Mflo("t9");
        c.Beqz("t3", "VoiceFullPoses").Li("t7", DragonRescueAppearance.ShortFrameCount);
        // Compact profiles use source pose numbers. The departure sentinel lies beyond every speech tick.
        c.Label("VoiceFindFrame").Lbu("t8", 1, "t3").Lbu("t6", 0, "t3");
        c.Word(Compare(25, 24, 12)).Bnez("t4", "VoiceBetweenPoses").Addiu("t3", "t3", 1);
        c.B("VoiceFindFrame").Addiu("t7", "t7", 1);
        c.Label("VoiceBetweenPoses").Li("t9", DragonRescueAppearance.NativePoseTicks).Subu("t8", "t8", "t6");
        c.Mult("t6", "t9").Mflo("t6").Subu("t5", "t5", "t6").Addiu("t4", "t7", 1);
        c.Mult("t8", "t9").Mflo("t6").B("VoiceBlend").Move("t8", "t4");
        c.Label("VoiceFullPoses").Addiu("t7", "t9", DragonRescueAppearance.FullSpeechStart);
        c.Sltiu("t4", "t9", DragonRescueAppearance.LastSpeechPose);
        c.Beqz("t4", "VoiceLastPose").Mfhi("t5");
        c.Addiu("t8", "t7", 1).Li("t6", DragonRescueAppearance.NativePoseTicks);
        c.Label("VoiceBlend").Sll("t5", "t5", 4).Word(Divide(13, 14)).B("VoiceDrawPose").Mflo("t5");
        c.Label("VoiceLastPose").Move("t8", "t7").Move("t5", "zero");
        c.Label("VoiceDrawPose").Li("t6", DragonRescueAppearance.Animation * 0x101).Sh("t6", 0x3C, "t1");
        c.Sb("t7", 0x3E, "t1").Sb("t8", 0x3F, "t1").Sb("zero", 0x41, "t1");
        if (cullCloseGameplaySpeaker) c.J("RescueGameplayView"); else c.Jr("ra");
        c.Sb("t5", 0x40, "t1");

        // The last sound continues under the opening gameplay camera as in Artisans.
        // An interruption still releases its own speech immediately below.
        c.Label("VoiceComplete").Sw("zero", Owner, "t0");
        if (host.Retire == 0)
            c.Li("t4", 0xFD).Jr("ra").Sb("t4", 0x48, "t1");
        else
            c.J(host.Retire).Move("a0", "t1");

        c.Label("VoiceRetire");
        if (host.Retire == 0)
            c.Li("t4", 0xFD).Sb("t4", 0x48, "t1");
        else
            c.Move("a0", "t1");
        // If a menu, a doorway, or another scene took over, only release this rescue's request.
        c.Label("VoiceCancel").Sw("zero", Owner, "t0").LuiHi("t3", host.Pending);
        c.LoLoad(0x23, "t4", "t3", host.Pending).Lw("t6", TailSector, "t0");
        c.Beq("t4", "t2", "VoiceClearPending").Nop().Bne("t4", "t6", "VoiceCancelActive").Nop();
        c.Label("VoiceClearPending").LoLoad(0x2B, "zero", "t3", host.Pending);
        c.Label("VoiceCancelActive").LoLoad(0x23, "t4", "t3", host.Mode).Li("t5", 2);
        c.Bne("t4", "t5", "VoiceRetireOut").LoLoad(0x23, "t4", "t3", host.Active);
        c.Nop().Beq("t4", "t2", "VoiceStopAudio").Nop().Bne("t4", "t6", "VoiceRetireOut").Nop();
        c.Label("VoiceStopAudio").LoLoad(0x2B, "t4", "t3", host.Active + 8);
        c.Label("VoiceRetireOut");
        if (host.Retire != 0)
            c.Beqz("a0", "VoiceTickOut").Nop().J(host.Retire).Nop();
        c.Label("VoiceTickOut").Jr("ra").Nop();

        if (host.Retire != 0)
        {
            // The existing end-of-animation call can still retire other objectives or a short rescue.
            c.Label("RescueVoicePutAway").La("t0", "RescueVoiceData").Lw("t1", Owner, "t0").Lw("t5", SceneTick, "t0");
            c.Beq("a0", "t1", "VoiceSkipIfSpeaking").Lw("t7", TailSector, "t0").J(host.Retire).Nop();
        }

        // The host's object update gets Cross before Spyro's movement reads it. Camera and speech timing
        // stay in the frame hook so they can still finish when the actor is outside the update list.
        if (host.Retire == 0)
        {
            c.Label("RescueVoiceSkip").La("t0", "RescueVoiceData").Lw("t1", Owner, "t0").Lw("t5", SceneTick, "t0");
            c.Bne("a0", "t1", "VoiceTickOut").Lw("t7", TailSector, "t0");
        }
        c.Label("VoiceSkipIfSpeaking").Sltiu("t5", "t5", DragonRescueDialogue.VoiceStartTick)
            .Or("t7", "t7", "t5").Lw("t5", Exit, "t0");
        c.LuiHi("t6", host.Pressed).Or("t7", "t7", "t5").Bnez("t7", "VoiceTickOut")
            .LoLoad(0x24, "t9", "t6", host.Pressed);
        if (host.CameraMode != 0)
        {
            // The host can take Spyro through a scripted action while the dragon continues speaking.
            string modeBase = LoadBase(host.CameraMode) == LoadBase(host.Pressed) ? "t6" : "t8";
            if (cinematicControls)
                c.LuiHi("t7", "RescueCameraData").LoLoad(0x23, "t7", "t7", "RescueCameraData");
            if (modeBase != "t6") c.LuiHi(modeBase, host.CameraMode);
            c.LoLoad(0x23, "t4", modeBase, host.CameraMode);
            if (cinematicControls) c.Bne("t1", "t7", "VoiceTickOut");
            c.Li("t8", 6);
            c.Beq("t4", "t8", "VoiceReadCross").Sltiu("t4", "t4", 2);
            c.Beqz("t4", "VoiceTickOut").Nop();
            c.Label("VoiceReadCross");
        }
        c.LuiHi("t3", host.Pending).Andi("t4", "t9", Cross).Beqz("t4", "VoiceTickOut").LoLoad(0x23, "t5", "t3", host.Pending);
        // Under the gameplay camera Cross still belongs to Spyro's jump.
        if (cinematicControls && host.CameraMode == 0)
            c.La("t7", "RescueCameraData").Lw("t7", 0, "t7").Nop().Bne("t1", "t7", "VoiceTickOut").Nop();
        c.La("t2", "RescueVoiceAddress").Bnez("t5", "VoiceTickOut").Lw("a0", 8, "t2");
        if (host.LocalDeparture is byte sound)
        {
            c.LoLoad(0x23, "t5", "t3", host.Mode).Li("t7", 2);
            c.Bne("t5", "t7", "VoiceTickOut").LoLoad(0x23, "t5", "t3", host.Active);
            c.Nop().Bne("t5", "a0", "VoiceTickOut").Li("t7", 1);
            c.Xor("t9", "t9", "t4").LoLoad(0x28, "t9", "t6", host.Pressed);
            // End only our speech stream. The native player can start restoring the music while the
            // resident one-shot and the animation run together on the gameplay clock.
            c.LoLoad(0x2B, "a0", "t3", host.Active + 8).Sw("t7", TailSector, "t0");
            c.Li("a0", sound).Move("a1", "zero").J(host.PlaySound).Move("a2", "zero");
        }
        else
        {
            c.Xor("t9", "t9", "t4").LoLoad(0x28, "t9", "t6", host.Pressed);
            c.Addiu("a0", "a0", DragonRescueDialogue.DepartureSector).Sw("a0", TailSector, "t0");
            c.Lw("a1", 12, "t2").J(host.Queue).Li("a2", DragonRescueDialogue.Channel);
        }

        d.Label("RescueVoiceAddress").Bytes(DragonRescueDialogue.AddressRecord());
        if (host.LocalDeparture is byte local) d.Word(DragonRescueDialogue.LocalSoundMarker | local);
        d.Label("RescueVoiceData").Bytes(new byte[(host.CameraMode == 0 ? TailSector : Ride) + 4]);
        (expandedPoseData ?? d).Label("VoicePoseIndices").Bytes(profiles.SelectMany(profile => profile).ToArray());
    }

    // Year of the Dragon commits these queued channels after the level's frame hook.
    // Set the native multiplier for newly queued spatial one-shots while the speaker owns the shot.
    // The mixer keeps the quieter volume for that sound's lifetime and resets the slot on reuse.
    private static void EmitSpatialMix(NativeCaveAssembler.Block c, uint channels)
    {
        const int slotBytes = 0x2C, queued = 1, emitter = 0x28, gain = 0x0C;
        const int gainFlag = 0x10, preserveFlag = 0x80, allowLoopFlag = 4, loopByte = 0xFF00;
        const int protectedSounds = loopByte | preserveFlag | gainFlag | allowLoopFlag;
        const int sceneGain = 0x200; // Keep loud nearby attacks below the dialogue at one eighth volume.
        c.La("a0", channels).Li("a1", queued).Li("a2", sceneGain).Addiu("a3", "a0", 24 * slotBytes);
        c.Label("VoiceMixSlot").Lw("t7", 0, "a0").Lw("t8", emitter, "a0");
        c.Andi("t9", "t7", 0xFF).Bne("t9", "a1", "VoiceMixNext").Srl("t7", "t7", 16);
        c.Andi("t9", "t7", protectedSounds).Bnez("t9", "VoiceMixNext").Ori("t7", "t7", gainFlag);
        c.Beqz("t8", "VoiceMixNext").Nop().Beq("t8", "t1", "VoiceMixNext").Nop();
        c.Sb("t7", 2, "a0").Sw("a2", gain, "a0");
        c.Label("VoiceMixNext").Addiu("a0", "a0", slotBytes).Bne("a0", "a3", "VoiceMixSlot").Nop();
    }

    private static uint Divide(int numerator, int denominator) => (uint)(numerator << 21 | denominator << 16 | 0x1B);
    private static uint Compare(int left, int right, int result) => (uint)(left << 21 | right << 16 | result << 11 | 0x2B);
}
