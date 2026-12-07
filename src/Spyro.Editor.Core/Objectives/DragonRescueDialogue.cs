using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using Spyro.Editor.Core.Crash;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.Objectives;

/// <summary>Appends one copy of the Artisans rescue dialogue, shared by all of the exported game's rescues.</summary>
internal sealed class DragonRescueDialogue
{
    internal const int Channel = 31, VoiceStartTick = 120, SceneTicks = 1054;
    private const int SourceRate = 22050, Raw = 2352, Stride = 8, EndSlack = 36, Postgap = 150;
    // The first complete XA group after speech, still in the quiet lead-in to the departure.
    internal const int DepartureSector = (SceneTicks * 5 + Stride * 2 - 1) / (Stride * 2) * Stride;
    private const int OpeningFrames = XaAudio.SampleRate * VoiceStartTick / 60;
    private static ReadOnlySpan<byte> Signature => "RSCV001\0"u8;
    private sealed record Source(DragonRescueDialogue? Dialogue);
    private static readonly ConditionalWeakTable<UniversalSourceLibrary, Source> Sources = new();
    private readonly short[] _samples;
    private readonly Lazy<(byte[] Descriptor, byte[] Sample)> _departureSound;

    private DragonRescueDialogue(short[] samples)
    {
        _samples = samples;
        _departureSound = new(() =>
        {
            byte[] descriptor = new byte[20];
            // The one-shot is already mixed at the measured cue gains. Use full SPU volume so
            // the sounds keep that balance when the level's music comes back under the farewell.
            BinaryPrimitives.WriteUInt16LittleEndian(descriptor.AsSpan(6), 0x3FFF);
            BinaryPrimitives.WriteUInt16LittleEndian(descriptor.AsSpan(0xA), 0x500);
            BinaryPrimitives.WriteUInt16LittleEndian(descriptor.AsSpan(0xC), SourceRate * 4096 / 44100);
            BinaryPrimitives.WriteUInt16LittleEndian(descriptor.AsSpan(0xE), SourceRate * 4096 / 44100);
            descriptor[0x11] = 0x80;
            int start = (SceneTicks - VoiceStartTick) * SourceRate / 60;
            short[] farewell = _samples.AsSpan(start).ToArray();
            // The encoded sample begins on the skip press. Keep the original delay before the first cue.
            farewell.AsSpan(0, DragonRescueVoiceRuntime.DepartureAt * SourceRate / 60).Clear();
            return (descriptor, CrashMusic.EncodeOneShot(farewell));
        });
    }

    internal (byte[] Descriptor, byte[] Sample) DepartureSound => _departureSound.Value;
    internal const int DepartureSoundSlot = 1;
    internal const uint LocalSoundMarker = 0x52534300;

    internal static byte? LocalDeparture(ReadOnlySpan<byte> model)
    {
        if (model.Length <= 4 + DepartureSoundSlot) return null;
        byte sound = model[4 + DepartureSoundSlot];
        return sound == 0xFF ? null : sound;
    }

    internal static bool HasVoice(ReadOnlySpan<byte> code) => code.IndexOf(Signature) >= 0;

    internal static byte? ReadLocalDeparture(ReadOnlySpan<byte> code)
    {
        int at = code.IndexOf(Signature);
        if (at < 0 || at + 20 > code.Length) return null;
        uint word = BinaryPrimitives.ReadUInt32LittleEndian(code[(at + 16)..]);
        return (word & 0xFFFFFF00) == LocalSoundMarker ? (byte)word : null;
    }

    internal static DragonRescueDialogue? ForSource(UniversalSourceLibrary? source) =>
        source is null ? null : Sources.GetValue(source, s => new(Read(s))).Dialogue;

    private static DragonRescueDialogue? Read(UniversalSourceLibrary source)
    {
        try
        {
            var level = source.Get("artisans").Data;
            var part = level.Subfiles()[4];
            var scene = level.Bytes.AsSpan(part.Offset, part.Length);
            var (modelStart, _) = NativeDragonRescueCamera.Models(scene)[0];
            int offset = BinaryPrimitives.ReadInt32LittleEndian(scene[4..]);
            int length = BinaryPrimitives.ReadInt32LittleEndian(scene[8..]);
            if (offset != 36 || length is < 16 or > 0x40000 || length % 16 != 0 || modelStart != offset + length)
                return null;
            var pcm = CrashMusic.DecodeAdpcm(scene.Slice(offset, length));
            // The voice begins at source tick 120 and ends in the last two-tick camera frame.
            if (pcm.Looped || Math.Abs(pcm.Pcm.Length * 60L - (SceneTicks - VoiceStartTick) * SourceRate) >= 2L * SourceRate)
                return null;
            return new(WithDeparture(pcm.Pcm, level.Bytes));
        }
        catch (Exception e) when (e is InvalidDataException or IOException or InvalidOperationException)
        {
            return null;
        }
    }

    // The original three cues start together with the narrow pose, then the rescue count
    // and camera flash. Their gains are measured against the original captured effects.
    private static short[] WithDeparture(short[] speech, byte[] level)
    {
        var bank = new NativeLevelSoundLayout(level).Sound;
        (int Selector, int Delay, double Gain)[] cues =
        [
            (0x34, 0, .656), (0x35, 32, .511), (0x33, DragonRescueDeparture.FinalCueDelay, .487),
        ];
        List<(int Start, double Step, double Gain, short[] Samples, int Count)> effects = [];
        foreach (var (selector, delay, gain) in cues)
        {
            var sound = bank.Descriptors[bank.Map[selector]];
            if (!sound.IsSupportedOneShot)
                throw new InvalidDataException("An Artisans rescue exit cue is missing.");
            var samples = CrashMusic.DecodeAdpcm(sound.Sample.CopyBytes()).Pcm;
            double step = 44100.0 * sound.Pitch / (4096 * SourceRate);
            int start = (SceneTicks - VoiceStartTick + DragonRescueVoiceRuntime.DepartureAt + delay) * SourceRate / 60;
            effects.Add((start, step, gain, samples, (int)Math.Ceiling(samples.Length / step)));
        }

        var mixed = new short[Math.Max(speech.Length, effects.Max(e => e.Start + e.Count))];
        speech.CopyTo(mixed, 0);
        foreach (var (start, step, gain, samples, count) in effects)
            for (int i = 0; i < count; i++)
            {
                double at = i * step;
                int left = Math.Min((int)at, samples.Length - 1), right = Math.Min(left + 1, samples.Length - 1);
                double scaled = gain * (samples[left] + (samples[right] - samples[left]) * (at - left));
                mixed[start + i] = (short)Math.Clamp(mixed[start + i] + Math.Round(scaled), short.MinValue, short.MaxValue);
            }
        return mixed;
    }

    internal static byte[] AddressRecord()
    {
        byte[] record = new byte[16];
        Signature.CopyTo(record);
        return record;
    }

    private int PcmFrames => (int)(((long)_samples.Length * XaAudio.SampleRate + SourceRate - 1) / SourceRate);
    private int AudioSectors => (OpeningFrames + PcmFrames + XaAudio.FramesPerSector - 1) / XaAudio.FramesPerSector;

    /// <summary>Fills the local addresses in generated overlays after the existing disc extensions have been laid out.
    /// Unpatched records keep their short rescue when the disc has no room for the shared dialogue.</summary>
    internal int Bind(int firstSector, int maxImageSectors, IEnumerable<byte[]> overlays)
    {
        int end = firstSector + Stride * AudioSectors + EndSlack;
        if (firstSector <= 0 || end + Postgap > maxImageSectors) return 0;
        int bound = 0;
        byte[] expected = AddressRecord();
        foreach (byte[] overlay in overlays.Distinct())
        {
            int offset = overlay.AsSpan().IndexOf(expected);
            if (offset < 0 || offset % 4 != 0) continue;
            BinaryPrimitives.WriteInt32LittleEndian(overlay.AsSpan(offset + 8), firstSector);
            BinaryPrimitives.WriteInt32LittleEndian(overlay.AsSpan(offset + 12), end);
            bound++;
        }
        return bound == 0 ? 0 : firstSector;
    }

    internal int Append(FileStream image, int firstSector)
    {
        if (image.Length != (long)firstSector * Raw)
            throw new InvalidOperationException("The rescue dialogue must follow the other disc extensions.");
        byte[] raw = new byte[Raw];
        image.Position = 16L * Raw;
        image.ReadExactly(raw);
        if (raw[24] != 1 || !raw.AsSpan(25, 5).SequenceEqual("CD001"u8))
            throw new InvalidDataException("The disc has no ISO volume descriptor for the added rescue dialogue.");
        int audioExtent = AudioSectors * Stride;
        int total = audioExtent + EndSlack + Postgap;
        int final = firstSector + total;
        BinaryPrimitives.WriteInt32LittleEndian(raw.AsSpan(104), final);
        BinaryPrimitives.WriteInt32BigEndian(raw.AsSpan(108), final);
        UniversalDiscImage.Mode2Form1.Finish(raw);
        image.Position = 16L * Raw;
        image.Write(raw);

        image.Position = (long)firstSector * Raw;
        var left = new XaAudio.ChannelState();
        var right = new XaAudio.ChannelState();
        var pcm = new short[2 * XaAudio.FramesPerSector];
        for (int i = 0; i < total; i++)
        {
            Array.Clear(raw);
            Array.Fill(raw, (byte)255, 1, 10);
            int absolute = firstSector + i + 150;
            raw[12] = Bcd(absolute / 4500);
            raw[13] = Bcd(absolute / 75 % 60);
            raw[14] = Bcd(absolute % 75);
            raw[15] = 2;
            raw[17] = 255;
            raw[18] = 0x20;
            if (i < audioExtent && i % Stride == 0)
            {
                raw[16] = 1;
                raw[17] = Channel;
                raw[18] = 0x64;
                raw[19] = 1;
                int frame = i / Stride * XaAudio.FramesPerSector;
                for (int j = 0; j < XaAudio.FramesPerSector; j++)
                {
                    int sample = frame + j - OpeningFrames;
                    short value = sample >= 0 && sample < PcmFrames
                        ? Resample(sample * (double)SourceRate / XaAudio.SampleRate) : (short)0;
                    pcm[2 * j] = pcm[2 * j + 1] = value;
                }
                XaAudio.EncodeSector(pcm, ref left, ref right, raw.AsSpan(24, XaAudio.SectorDataBytes));
            }
            raw.AsSpan(16, 4).CopyTo(raw.AsSpan(20));
            BinaryPrimitives.WriteUInt32LittleEndian(raw.AsSpan(Raw - 4), XaAudio.Form2Edc(raw));
            image.Write(raw);
        }
        return 1 + total;
    }

    private short Resample(double at)
    {
        const int radius = 10;
        int baseIndex = (int)at;
        double weighted = 0, normalization = 0;
        for (int index = baseIndex - radius + 1; index <= baseIndex + radius; index++)
        {
            double delta = at - index;
            double angle = Math.PI * delta;
            double sinc = delta == 0 ? 1 : Math.Sin(angle) / angle;
            double weight = sinc * (0.5 + 0.5 * Math.Cos(angle / radius));
            weighted += weight * _samples[Math.Clamp(index, 0, _samples.Length - 1)];
            normalization += weight;
        }
        return (short)Math.Clamp(Math.Round(weighted / normalization), short.MinValue, short.MaxValue);
    }

    private static byte Bcd(int n) => (byte)((n / 10 << 4) | n % 10);
}
