using System.Buffers.Binary;
using Spyro.Editor.Core.Analysis;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.Exporting;

/// <summary>Installs the splash, surface paddle and underwater cues from the selected Spyro 2 disc.
/// The swim controller keeps per-level descriptor indices so the host's own sound map stays intact.</summary>
internal static class NativeSwimSounds
{
    // Summer Forest uses cue 17 when Spyro crosses the waterline in either direction.
    // Spyro plays 19 on a surface stroke, 13 on a jump and 18 on a deliberate dive.
    // Cue 16 loops while he plunges or dashes.
    private const int DashLoop = 16;
    private const string DashLoopHash = "23c7872b608038afef0f072b540209674635436a16b67d490c4a7dfc45982c6e";
    private static readonly int[] Effects = [17, 19, DashLoop, 13, 18];
    private const int WaterlineCue = 0, PaddleCue = 1, DashCue = 2, JumpCue = 3, DiveCue = 4;
    // Keep the most original cues that fit. Prefer the waterline, dash and paddle when
    // it is possible to fit the same number of cues in several combinations.
    private static readonly int[] CuePriority = [WaterlineCue, DashCue, PaddleCue, JumpCue, DiveCue];
    private static readonly int[][] CueSets = Enumerable.Range(1, (1 << CuePriority.Length) - 1).Reverse()
        .Select(mask => CuePriority.Where((_, rank) => (mask & (1 << (CuePriority.Length - 1 - rank))) != 0).ToArray())
        .OrderByDescending(cues => cues.Length).ToArray();

    internal sealed record Bank(NativeSoundBank Sounds, ushort[] Levels);

    internal static Bank Source(string spyro2Image)
    {
        var level = Spyro2Levels.Find("Summer Forest");
        byte[] entry = Spyro2Levels.ReadEntry(new Spyro2Disc(spyro2Image), level);
        var parts = Spyro2LevelData.Subfile(entry, level.Name);
        var table = Spyro2SoundTable.Read(entry.AsSpan(parts[1].Offset, parts[1].Size).ToArray(),
            entry.AsSpan(parts[0].Offset, parts[0].Size).ToArray(), level.Name);

        var samples = Effects.Select(i => i == DashLoop ? table.Sample(i) : OneShot(table.Sample(i))).ToArray();
        byte[] data = new byte[0x108 + Effects.Length * 20];
        ushort[] levels = new ushort[Effects.Length];
        byte[] bank = new byte[samples.Sum(s => s.Length)];
        BinaryPrimitives.WriteInt32LittleEndian(data, data.Length);
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(0x104), Effects.Length);
        int offset = 0;
        for (int i = 0; i < Effects.Length; i++)
        {
            var original = table.Descriptor(Effects[i]);
            levels[i] = BinaryPrimitives.ReadUInt16LittleEndian(original.AsSpan(6));
            ushort min = BinaryPrimitives.ReadUInt16LittleEndian(original.AsSpan(0xC));
            ushort max = BinaryPrimitives.ReadUInt16LittleEndian(original.AsSpan(0xE));
            int pitch = (min + max) / 2;
            var descriptor = data.AsSpan(0x108 + i * 20, 20);
            BinaryPrimitives.WriteInt32LittleEndian(descriptor, offset);
            descriptor[8] = 0x32; // Spyro the Dragon's standard one-shot level.
            BinaryPrimitives.WriteUInt16LittleEndian(descriptor[10..], checked((ushort)pitch));
            samples[i].CopyTo(bank, offset);
            offset += samples[i].Length;
        }
        var decoded = NativeSoundBankCodec.Decode(data, bank);
        if (!IsDashLoop(decoded.Descriptors[Array.IndexOf(Effects, DashLoop)]))
            throw new InvalidDataException("Spyro 2's underwater dash does not have the expected loop.");
        return new(decoded, levels);
    }

    // This sample has an explicit SPU loop start, a repeating end and ordinary Spyro 1 descriptor fields.
    // The swim controller owns its lifetime and releases its voice when the dash ends.
    internal static bool IsDashLoop(NativeSoundDescriptor descriptor)
    {
        if (descriptor.Pitch != 0x2E7 || descriptor.Sample.Sha256 != DashLoopHash) return false;
        var bytes = descriptor.CopyDescriptor();
        return bytes.AsSpan(4, 4).IndexOfAnyExcept((byte)0) < 0 && bytes[8] == 0x32 && bytes[9] == 0
            && bytes.AsSpan(12).IndexOfAnyExcept((byte)0) < 0;
    }

    // Play one pass through the recording by clearing the repeat and loop-start bits.
    internal static byte[] OneShot(byte[] sample)
    {
        for (int at = 1; at < sample.Length; at += 16)
            sample[at] &= 0xF9;
        return sample;
    }

    internal static (byte[] Overlay, byte[] Data, int OriginalCues, bool SharedDiveCue)? Install(
        Bank source, byte[] exe, int levelId, byte[] overlay, byte[] data)
    {
        if (NativeSwimming.InstalledController(exe, levelId, overlay) == null) return null;
        uint copy = new UniversalOverlay(overlay, UniversalExeBindings.Read(exe, levelId)).CopyBuffer;
        bool allowExtended = GameRam.Extended && !GameRam.FitsPlayStation(new UniversalLevelData(data), copy);
        foreach (int[] selection in CueSets)
        {
            if (MergeSelection(source.Sounds, exe, data, selection) is not { } merged) continue;
            var (result, descriptors) = merged;
            var layout = new UniversalLevelData(result);
            if (!GameRam.FitsPlayStation(layout, copy) && (!allowExtended || !GameRam.FitsExtended(layout, copy)))
                continue;

            var cues = new (int Descriptor, ushort Level)[Effects.Length];
            Array.Fill(cues, (-1, (ushort)0));
            for (int i = 0; i < selection.Length; i++)
                cues[selection[i]] = (descriptors[i], source.Levels[selection[i]]);

            // Reuse the donor contact cue for a jump or dive whose own sample did not fit.
            // This also keeps the donor's regular underwater stroke quiet in these levels.
            var waterline = cues[WaterlineCue];
            if (cues[JumpCue].Descriptor < 0) cues[JumpCue] = waterline;
            bool sharedDiveCue = cues[DiveCue].Descriptor < 0 && waterline.Descriptor >= 0;
            if (sharedDiveCue) cues[DiveCue] = waterline;
            return (NativeSwimming.ApplySounds(exe, levelId, overlay, cues), result, selection.Length, sharedDiveCue);
        }
        return null;
    }

    private static (byte[] Data, int[] Descriptors)? MergeSelection(NativeSoundBank donor, byte[] exe, byte[] data, int[] selection)
    {
        try
        {
            var append = new NativeGlobalSoundMergeLayout(data, donor, [], selection, allowSwimDashLoop: true);
            var descriptors = append.DescriptorAllocations.ToDictionary(a => a.SourceDescriptorIndex, a => a.TargetDescriptorIndex);
            return (append.CopyFinalBytes(), selection.Select(index => descriptors[index]).ToArray());
        }
        catch (InvalidDataException)
        {
            // The append-only layout can hit the upload boundary while the last
            // sector still has space. Use the native local sound allocator there.
        }

        try
        {
            var level = new UniversalLevelData((byte[])data.Clone());
            int[] descriptors = selection.Select(index =>
                UniversalAssetImport.ImportLocalSound(donor.Descriptors[index], level, exe, descriptorLimit: 256).Index).ToArray();
            var original = new NativeLevelSoundLayout(data).Sound;
            var packed = new NativeLevelSoundLayout(level.Bytes).Sound;
            if (!packed.Map.SequenceEqual(original.Map) ||
                !original.Descriptors.All(d => NativeGlobalSoundMergeLayout.Equivalent(d, packed.Descriptors[d.Index])) ||
                !selection.Select((index, i) => NativeGlobalSoundMergeLayout.Equivalent(
                    donor.Descriptors[index], packed.Descriptors[descriptors[i]])).All(exact => exact))
                return null;
            return (level.Bytes, descriptors);
        }
        catch (InvalidDataException)
        {
            return null;
        }
    }
}
