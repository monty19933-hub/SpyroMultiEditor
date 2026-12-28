using System.Buffers.Binary;
using Spyro.Editor.Core.Crash;

namespace Spyro.Editor.Core.Hunter;

/// <summary>The bow's own sound, made here (a string let go and an arrow's rush of air), in place of the flame's. All three
/// games keep a level's sounds alike: a table (its length, 256 numbers that say which sound a cue plays, a count and 20 bytes a
/// sound, which begin with where its sample lies) and the samples. The flame is cue 3 of the sequels and sound 7 of Spyro
/// the Dragon (whose movements name a sound itself), and its sample is longer than the bow's, so nothing else moves. A second sound lies behind it, the clink of a shot that bounces off (<see cref="HunterBow"/> plays it).</summary>
internal static class HunterSound
{
    public const int FlameCue = 3, FirstGameFlame = 7;
    /// <summary>How long the bow sounds, and how long after the button the arrow leaves (the games start the sound with the shot).</summary>
    internal const double Seconds = 0.42, Drawn = 0.17;
    /// <summary>Where the clink lies in the flame's sample (bytes; 28 samples in 16), and how long it sounds.</summary>
    internal const int ClinkAt = 7680, FirstGameClinkAt = 2 * ClinkAt;
    internal const double ClinkSeconds = 0.23;

    /// <summary>Puts his shot's sound (the bow's, for Hunter) where the flame's sample lies; false (nothing changed) for a level without one, or
    /// whose flame shares its sample with another sound.</summary>
    public static bool Put(PlayerFigure who, ReadOnlySpan<byte> table, Span<byte> bank, bool sequel)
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
        int room = (end - at) / 16 * 28, clink = sequel ? ClinkAt : FirstGameClinkAt, first = clink / 16 * 28;
        if (room < first + ClinkSeconds * rate + 56) throw new InvalidDataException("The flame's sound is shorter than the game's own.");
        byte[] sample = Samples(who, (int)Math.Round(rate), first);
        bank[at..end].Clear();
        sample.CopyTo(bank[at..]);
        Samples(who, (int)Math.Round(rate), room - first, clink: true).CopyTo(bank[(at + clink)..]);
        return true;
    }

    private static readonly Dictionary<(string, int, int, bool), byte[]> Made = [];
    private static byte[] Samples(PlayerFigure who, int rate, int room, bool clink = false)
    {
        lock (Made) return Made.TryGetValue((who.Name, rate, room, clink), out var known) ? known : Made[(who.Name, rate, room, clink)] = CrashMusic.EncodeOneShot(clink ? Clink(rate, room, who.ShotCrackles) : who.ShotSound(rate, room));
    }

    /// <summary>A shot bounces off metal: a small bright bar struck once (its tones stand in no simple ratio, the high ones die first), with
    /// a tick as it hits; lightning crackles on for a moment.</summary>
    internal static short[] Clink(int rate, int room, bool crackles)
    {
        int n = Math.Min(room / 28 * 28 - 28, (int)(ClinkSeconds * rate) / 28 * 28);
        double[] wave = new double[n]; uint seed = 0x434C4E4B;
        double Noise() { seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5; return seed / 2147483648.0 - 1; }
        foreach (var (tone, loud, lasts) in new[] { (1870.0, 1.0, 0.070), (1902.0, 0.55, 0.060), (4310.0, 0.75, 0.034), (6120.0, 0.45, 0.022), (8240.0, 0.30, 0.012) })
            if (tone < 0.45 * rate) for (int i = 0; i < n; i++) wave[i] += loud * Math.Sin(2 * Math.PI * tone * i / rate) * Math.Exp(-i / (rate * lasts));
        for (int i = 0; i < Math.Min(n, rate / 200); i++) wave[i] += 1.1 * Noise() * Math.Exp(-i / (rate * 0.0012));
        if (crackles) { double level = 0; for (int i = 0; i < n; i++) { if (i % Math.Max(1, rate / 260) == 0) level = Math.Pow((Noise() + 1) / 2, 2); wave[i] += 0.9 * level * Noise() * Math.Exp(-i / (rate * 0.055)); } }
        double most = wave.Max(Math.Abs);
        return [.. wave.Select((v, i) => (short)Math.Round(v / most * 24000 * Math.Min(1, (n - 1 - i) / (rate * 0.012))))];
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
