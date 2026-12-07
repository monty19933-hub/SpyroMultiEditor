using Spyro.Editor.Core.Crash;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Objectives;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>Mixes the transplanted collection hum with the shell's clock. A native conversation
/// freezes both the shell and the voice so the original recording continues from the same point.</summary>
internal static class Spyro2HatchAudio
{
    internal const uint Voices = 0x80069A10;
    internal const int VoiceCount = 24, VoiceBytes = 44, VoiceSource = 0x28;
    internal const uint SoundDescriptors = 0x80067068;
    internal const int VoiceFlags = 2, VoiceGain = 0x0C, VoicePitch = 0x18;
    private const int PitchDirty = 8, GainOverride = 16;
    private const uint EggModel = Spyro2ObjectiveExe.ModelTable + 4 * Spyro2Objectives.EggClass;
    private const int HumField = 4 + ObjectiveCollectibles.EggHumSlot;

    // Keep the original encoding, pitch and attack. Only the repeat markers change, at
    // two block boundaries whose decoded waveforms are already close in phase and level.
    internal static byte[]? FitHum(byte[] sample, int bytes)
    {
        const int blockBytes = 16, blockSamples = 28, minimumBlocks = 96, edgeRadius = 6;
        if (sample.Length <= bytes) return sample;
        int limit = bytes / blockBytes;
        if (limit < minimumBlocks || sample.Length % blockBytes != 0) return null;
        var (pcm, originalLoop, looped) = CrashMusic.DecodeAdpcm(sample);
        if (!looped || originalLoop == 0 || pcm.Length / blockSamples != sample.Length / blockBytes)
            return null;

        // Preserve as much of the recorded buildup as possible. At the cut, the two samples
        // on either side matter most for both the SPU predictor and the audible transition.
        int earliestEnd = Math.Max(minimumBlocks, limit - Math.Min(32, limit / 8));
        int firstLoop = originalLoop / blockSamples;
        int chosenStart = 0, chosenEnd = 0;
        double bestError = double.PositiveInfinity;
        for (int end = limit; end >= earliestEnd; end--)
        {
            double durationPenalty = 0.015 * (limit - end) / (limit - earliestEnd + 1);
            for (int start = firstLoop; start <= end / 2; start++)
            {
                double error = 0, energy = 1;
                for (int i = -edgeRadius; i < edgeRadius; i++)
                {
                    double a = pcm[start * blockSamples + i], b = pcm[end * blockSamples + i];
                    double weight = i is >= -2 and <= 2 ? 4 : 1;
                    error += weight * (a - b) * (a - b);
                    energy += weight * (a * a + b * b);
                }
                double score = error / energy + durationPenalty;
                if (score >= bestError) continue;
                bestError = score;
                chosenStart = start;
                chosenEnd = end;
            }
        }
        if (bestError > 0.065) return null;

        byte[] result = sample.AsSpan(0, chosenEnd * blockBytes).ToArray();
        result[firstLoop * blockBytes + 1] &= unchecked((byte)~4);
        result[chosenStart * blockBytes + 1] |= 4;
        result[(chosenEnd - 1) * blockBytes + 1] = 3;
        return result;
    }

    internal static bool HasHum(byte[] entry)
    {
        var model = Spyro2Models.Registered(entry).FirstOrDefault(r => r.Slot > 0 && r.Class == Spyro2Objectives.EggClass);
        return model.Slot > 0 && entry[model.EntryOffset + HumField] != 0xFF;
    }

    internal static void Emit(NativeCaveAssembler.Block c, bool hatchCamera)
    {
        // The playing pass already checked the list; s2 is its count. In a conversation a0
        // still carries the count from the overlay's caller, so check it again before using any emitter.
        c.Label("PassHatchMixPlaying").Move("a1", "s2").Jal("MixEggHums").Move("a0", "zero").J("PassReturn").Nop();
        c.Label("PassHatchMixInterrupted").Li("t1", Spyro2ObjectiveExe.DialogueState);
        c.Bne("t0", "t1", "PassAbandon").Move("a1", "a0").Jal("MixEggHums").Li("a0", 1);
        c.J(hatchCamera ? "PassNativeDialogue" : "PassAbandon").Nop();

        // a0: freeze for dialogue; a1: this overlay's count. Leave every other voice alone.
        c.Label("MixEggHums").LuiHi("a2", Spyro2ObjectiveExe.Objects).LoLoad(0x23, "a2", "a2", Spyro2ObjectiveExe.Objects).Nop();
        c.Beqz("a2", "MixEggDone").Nop().Lw("t1", -4, "a2").Sll("t2", "a1", 1);
        c.Bne("t1", "a1", "MixEggDone").Addu("t2", "t2", "a1").Sll("t2", "t2", 2);
        c.Subu("t2", "t2", "a1").Sll("a1", "t2", 3); // The object list uses 88-byte records.
        c.LuiHi("t1", EggModel).LoLoad(0x23, "t1", "t1", EggModel).Li("t2", 0xFF);
        c.Beqz("t1", "MixEggDone").Nop().Lbu("v0", HumField, "t1").LuiHi("t1", SoundDescriptors);
        c.Beq("v0", "t2", "MixEggDone").LoLoad(0x23, "t1", "t1", SoundDescriptors).Sll("t2", "v0", 2);
        c.Beqz("t1", "MixEggDone").Addu("t2", "t2", "v0").Sll("t2", "t2", 2).Addu("t2", "t2", "t1");
        c.Lhu("v1", 0x0C, "t2").Lhu("t2", 0x0E, "t2").La("t0", Voices);
        c.Addu("v1", "v1", "t2").Srl("v1", "v1", 1).Addiu("a3", "t0", VoiceCount * VoiceBytes);

        c.Label("MixEggFind").Lbu("t1", 0, "t0").Lbu("t2", 1, "t0").Lw("t3", VoiceSource, "t0");
        c.Addiu("t1", "t1", -1).Sltiu("t1", "t1", 2).Beqz("t1", "MixEggNext").Subu("t4", "t3", "a2");
        c.Bne("t2", "v0", "MixEggNext").Sltu("t4", "t4", "a1").Beqz("t4", "MixEggNext").Nop();
        c.Lhu("t4", 0x36, "t3").Lbu("t5", 0x3C, "t3").Lbu("t2", 0x48, "t3").Li("t1", Spyro2Objectives.EggClass);
        c.Bne("t4", "t1", "MixEggNext").Addiu("t4", "t2", -EggHatchAppearance.State);
        if (EggHatchAppearance.UsesLongClock)
        {
            c.Bnez("t5", "MixEggNext").Nop();
            EggHatchAppearance.ReadLongClock(c, "t3", "t4", "t5", "MixEggNext");
            c.Sltiu("t2", "t4", EggHatchAppearance.AppearAt).Beqz("t2", "MixEggNext").Nop();
        }
        else
            c.Bnez("t5", "MixEggNext").Sltiu("t2", "t4", EggHatchAppearance.AppearAt).Beqz("t2", "MixEggNext").Nop();
        c.Bnez("a0", "MixEggSilent").Move("t6", "zero");

        foreach (uint word in EggHatchAppearance.HumGainCode("t4", "t2")) c.Word(word);
        c.B("MixEggWrite").Move("t6", "v1");
        c.Label("MixEggSilent").Move("t4", "zero");

        // Use the native mixer's gain control and queue a pitch upload only when changing the
        // rate. Pitch zero holds the SPU's sample cursor, and gain zero silences its held sample.
        c.Label("MixEggWrite").Lbu("t1", VoiceFlags, "t0").Lw("t5", VoicePitch, "t0").Ori("t1", "t1", GainOverride);
        c.Beq("t5", "t6", "MixEggFlags").Sw("t4", VoiceGain, "t0");
        c.Sw("t6", VoicePitch, "t0").Ori("t1", "t1", PitchDirty);
        c.Label("MixEggFlags").Sb("t1", VoiceFlags, "t0");
        c.Label("MixEggNext").Addiu("t0", "t0", VoiceBytes).Bne("t0", "a3", "MixEggFind").Nop();
        c.Label("MixEggDone").Jr("ra").Nop();
    }
}
