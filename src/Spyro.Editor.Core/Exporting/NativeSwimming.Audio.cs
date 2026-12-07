using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.Exporting;

public static partial class NativeSwimming
{
    internal const int PlungeLoopBit = 1, DashLoopBit = ButtonSquare;
    private const int FadingLoopBit = 2;

    // Both voices use the same donor sample. Mode 16 keeps these resident owner tags
    // without reading them as positions, including while the level overlay is unloaded.
    internal const int DashVoiceDelta = 4, FadingVoiceDelta = 8;
    internal const int SoundVoiceCount = 24, SoundVoiceBytes = 28;
    internal const int SwimVoiceModeMask = 0x1D, ActiveSwimVoiceMode = PreserveCueVolume | 1;
    internal const int DashVoicePitch = 0x3E5, DashGainOnset = 600, DashGainStep = 200,
        DashGainThreshold = 0x13E8, SwimReleaseStep = 0x400;

    // Older controllers used this word for a variable-pitch splash. New exports use
    // the fixed donor splash and keep the dash gain in the same four bytes.
    private const int DashGainOffset = SplashPitchOffset;

    private static void EmitNativeSwimLoops(Asm a)
    {
        const int A2 = A0 + 2, T7 = 15, T8 = 24, T9 = 25;
        a.L("swim_loop");
        a.Lw(T1, S0, DashDescriptorOffset); a.Beq(T1, Zero, "swim_voice_return");
        a.Lw(T0, S0, SwimLoopWantedOffset); a.Lw(T8, S0, SwimLoopWasWantedOffset);
        a.Or(T7, T0, T8); a.Beq(T7, Zero, "swim_voice_return");
        a.I(9, Sp, Sp, -0x18); a.Sw(Ra, Sp, 0x14);
        a.I(12, T1, T2, 0xFFFF); a.I(9, T2, T2, -1);
        a.La(T3, SoundVoices); a.La(T4, a.PauseAudio ? NativeSwimPauseAudio.VoiceOwner : SpyroX);
        a.Move(T5, Zero); a.Move(T9, Zero);

        // Match the sample, mixer mode and owner. A channel reused by another sound
        // has its own envelope. Releasing voices continue even if Square is pressed again.
        a.L("swim_voice_scan");
        a.Lbu(T7, T3, 13); a.Bne(T7, T2, "swim_voice_next");
        a.Lhu(T7, T3, 14); a.I(12, T7, T7, SwimVoiceModeMask);
        a.Li(T6, ActiveSwimVoiceMode); a.Bne(T7, T6, "swim_voice_next");
        a.Lw(T7, T3, 0); a.Subu(T8, T7, T4); a.Beq(T8, Zero, "swim_voice_plunge");
        a.Li(T6, DashVoiceDelta); a.Beq(T8, T6, "swim_voice_dash");
        a.Li(T6, FadingVoiceDelta); a.Bne(T8, T6, "swim_voice_next");
        a.J("swim_voice_fade");

        a.L("swim_voice_plunge");
        a.I(12, T0, T7, PlungeLoopBit); a.Beq(T7, Zero, "swim_voice_release");
        a.I(13, T9, T9, PlungeLoopBit); a.J("swim_voice_next");

        a.L("swim_voice_dash");
        a.I(12, T0, T7, DashLoopBit); a.Beq(T7, Zero, "swim_voice_release");
        a.I(13, T9, T9, DashLoopBit);
        a.Lw(T7, S0, DashGainOffset); a.I(10, T7, T6, DashGainThreshold);
        a.Beq(T6, Zero, "swim_voice_next");
        a.I(9, T7, T7, DashGainStep); a.Sw(T7, S0, DashGainOffset);
        a.R(Zero, T1, T6, 16, 2); a.R(T6, T7, Zero, 0, 0x18);  // mult
        a.R(Zero, Zero, T7, 0, 0x12); a.R(Zero, T7, T7, 12, 2); // mflo
        a.J("swim_voice_levels");

        a.L("swim_voice_release");
        a.I(9, T4, T7, FadingVoiceDelta); a.Sw(T7, T3, 0);
        a.L("swim_voice_fade");
        a.Lhu(T7, T3, 4); a.Beq(T7, Zero, "swim_voice_stop");
        a.I(9, T7, T7, -SwimReleaseStep); a.Br(7, T7, Zero, "swim_voice_fading");
        a.Move(T7, Zero);
        a.L("swim_voice_fading"); a.I(13, T9, T9, FadingLoopBit);
        a.L("swim_voice_levels"); a.I(41, T3, T7, 4); a.I(41, T3, T7, 6);
        a.J("swim_voice_next");
        a.L("swim_voice_stop");
        // The retail StopSound uses the argument, result and assembler registers.
        a.Move(A0, T5); a.Part.Emit(UniversalMips.EncodeJ(3, StopSound)); a.Li(A1, 4);

        a.L("swim_voice_next");
        a.I(9, T3, T3, SoundVoiceBytes); a.I(9, T5, T5, 1);
        a.I(10, T5, T7, SoundVoiceCount); a.Bne(T7, Zero, "swim_voice_scan");

        // The scan kept any playing swim bed. After a voice reset, the donor starts the dash
        // by itself and reacquires the bed after Square is released.
        if (a.HandlesInterruptions)
        {
            a.I(12, T0, T7, DashLoopBit); a.Beq(T7, Zero, "swim_voice_entry");
            a.Move(T0, T7);
            a.L("swim_voice_entry");
        }
        // Wait one game update from the input or the plunge, as the donor does.
        a.Lw(T6, S0, SwimLoopWasWantedOffset); a.I(12, T9, T7, FadingLoopBit);
        a.Or(T7, T7, T0);
        if (a.HandlesInterruptions)
        {
            // A voice that vanished since the last scan needs a fresh delay, even if its input stayed held.
            const int PreviousVoicesShift = 8;
            a.I(12, T9, T8, PlungeLoopBit | DashLoopBit); a.Sll(T8, T8, PreviousVoicesShift); a.Or(T7, T7, T8);
            a.R(Zero, T6, T8, PreviousVoicesShift, 2); a.R(T8, Zero, T8, 0, 0x27); // srl, nor
            a.And(T6, T6, T8);
        }
        a.Sw(T7, S0, SwimLoopWasWantedOffset);
        a.R(T9, Zero, T8, 0, 0x27);  // nor
        a.And(T8, T8, T0); a.And(T8, T8, T6); a.Beq(T8, Zero, "swim_voice_done");
        a.Move(A0, T2); a.R(Zero, T1, A1, 16, 2); a.Move(A2, Zero); a.Move(T3, T4);
        a.I(12, T8, T7, PlungeLoopBit); a.Bne(T7, Zero, "snd_level");

        // In the donor the first mixer update adds 200 to a gain of 400.
        // Start at that audible level, with the sample's dash pitch (743 × 0x157C / 4096).
        a.Li(T7, DashGainOnset); a.Sw(T7, S0, DashGainOffset);
        a.R(A1, T7, Zero, 0, 0x18);
        a.I(9, T4, T3, DashVoiceDelta); a.Li(A2, DashVoicePitch);
        a.R(Zero, Zero, A1, 0, 0x12); a.R(Zero, A1, A1, 12, 2);
        a.J("snd_level");

        a.L("swim_voice_done");
        a.Lw(Ra, Sp, 0x14);
        a.Part.Emit(UniversalMips.JrRa); a.I(9, Sp, Sp, 0x18);
        a.L("swim_voice_return"); a.Ret();
    }
}
