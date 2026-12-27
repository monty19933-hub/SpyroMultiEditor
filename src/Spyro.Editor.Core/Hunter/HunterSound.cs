using System.Buffers.Binary;
using Spyro.Editor.Core.Crash;

namespace Spyro.Editor.Core.Hunter;

/// <summary>The bow's own sound, made here (a string let go and an arrow's rush of air), in place of the flame's. All three
/// games keep a level's sounds alike: a table (its length, 256 numbers that say which sound a cue plays, a count and 20 bytes a
/// sound, which begin with where its sample lies) and the samples. The flame is cue 3 of the sequels and sound 7 of Spyro
/// the Dragon (whose movements name a sound itself), and its sample is longer than the bow's, so nothing else moves.</summary>
internal static class HunterSound
{
    public const int FlameCue = 3, FirstGameFlame = 7;
    /// <summary>How long the bow sounds, and how long after the button the arrow leaves (the games start the sound with the shot).</summary>
    private const double Seconds = 0.42, Drawn = 0.17;

    /// <summary>Puts the bow's sound where the flame's sample lies; false (nothing changed) for a level without one, or
    /// whose flame shares its sample with another sound.</summary>
    public static bool Put(ReadOnlySpan<byte> table, Span<byte> bank, bool sequel)
    {
        if (table.Length < 0x108 + 20) return false;
        int count = BinaryPrimitives.ReadInt32LittleEndian(table[0x104..]), own = sequel ? table[4 + FlameCue] : FirstGameFlame;
        if (count <= own || count > 256 || table.Length < 0x108 + 20 * count) return false;
        int At(ReadOnlySpan<byte> t, int i) => BinaryPrimitives.ReadInt32LittleEndian(t[(0x108 + 20 * i)..]);
        int at = At(table, own), end = at;
        if (at < 0 || at % 16 != 0 || at >= bank.Length) return false;
        do { if (end + 16 > bank.Length) return false; end += 16; } while ((bank[end - 15] & 1) == 0);
        for (int i = 0; i < count; i++) if (i != own && At(table, i) >= at && At(table, i) < end) return false;
        // How fast it plays: 0x1000 is 44,100 samples a second (the sequels give a lowest and a highest).
        var own20 = table.Slice(0x108 + 20 * own, 20);
        double rate = 44100.0 / 0x1000 * (sequel ? (BinaryPrimitives.ReadUInt16LittleEndian(own20[12..]) + BinaryPrimitives.ReadUInt16LittleEndian(own20[14..])) / 2.0 : BinaryPrimitives.ReadUInt16LittleEndian(own20[10..]));
        if (rate < 4000) return false;
        byte[] sample = Samples((int)Math.Round(rate), (end - at) / 16 * 28);
        bank[at..end].Clear();
        sample.CopyTo(bank[at..]);
        return true;
    }

    private static readonly Dictionary<(int, int), byte[]> Made = [];
    private static byte[] Samples(int rate, int room)
    {
        lock (Made) return Made.TryGetValue((rate, room), out var known) ? known : Made[(rate, room)] = CrashMusic.EncodeOneShot(Twang(rate, room));
    }

    /// <summary>The bow as it is let go: the string (a plucked one, soon still), its slap, and the arrow's air, falling as it leaves.</summary>
    internal static short[] Twang(int rate, int room)
    {
        int lead = (int)(Drawn * rate) / 28 * 28, n = Math.Min(room / 28 * 28 - lead, (int)(Seconds * rate) / 28 * 28);
        double[] wave = new double[n];
        uint seed = 0x48554E54;
        double Noise() { seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5; return seed / 2147483648.0 - 1; }
        // The string: a short loop of noise that goes round and loses its brightness, a little lower every time.
        double[] loop = new double[Math.Max(8, (int)(rate / 164.0))];
        double low = 0;
        for (int i = 0; i < loop.Length; i++) { low += 0.45 * (Noise() - low); loop[i] = low; }
        for (int i = 0, k = 0; i < n; i++, k = (k + 1) % loop.Length)
        {
            wave[i] += 1.5 * loop[k];
            loop[k] = 0.982 * (0.5 * loop[k] + 0.5 * loop[(k + 1) % loop.Length]);
        }
        // The slap of the string on the bow.
        for (int i = 0; i < Math.Min(n, rate / 60); i++) wave[i] += 0.55 * Noise() * Math.Exp(-i / (rate * 0.0035));
        // The air: noise through a narrow filter that sinks from 3.2 to 1.1 kHz.
        double band = 0, pass = 0;
        for (int i = 0; i < n; i++)
        {
            double t = i / (double)rate, u = t / Seconds;
            double f = 2 * Math.Sin(Math.PI * Math.Min(0.24, (3200 * Math.Pow(1100.0 / 3200, u)) / rate));
            double high = Noise() - pass - 0.55 * band;
            band += f * high; pass += f * band;
            wave[i] += 0.30 * band * Math.Min(1, t / 0.012) * Math.Pow(Math.Max(0, 1 - u), 1.6);
        }
        double most = wave.Max(Math.Abs);
        // (The last hundredth of a second fades out: a sample that stops at once clicks.)
        return [.. new short[lead], .. wave.Select((v, i) => (short)Math.Round(v / most * 26000 * Math.Min(1, (n - 1 - i) / (rate * 0.012))))];
    }
}
