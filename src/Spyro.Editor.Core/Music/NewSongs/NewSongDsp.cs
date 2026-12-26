namespace Spyro.Editor.Core.Music.NewSongs;

/// <summary>The sound arithmetic of the brand-new songs: a Fourier transform, filters, loudness, and the piece-cleaning that
/// turns a moment of a finished recording into one clean hit or note. Plain managed code, the same on every machine.</summary>
public static class NewSongDsp
{
    public const int Rate = XaAudio.SampleRate;

    /// <summary>In-place complex Fourier transform (length a power of two); <paramref name="inverse"/> divides by the length.</summary>
    public static void Fft(double[] re, double[] im, bool inverse = false)
    {
        int n = re.Length;
        for (int i = 1, j = 0; i < n; i++)
        {
            int bit = n >> 1;
            for (; (j & bit) != 0; bit >>= 1) j ^= bit;
            j ^= bit;
            if (i < j) { (re[i], re[j]) = (re[j], re[i]); (im[i], im[j]) = (im[j], im[i]); }
        }
        var (cos, sin) = Twiddles(n);
        for (int len = 2; len <= n; len <<= 1)
        {
            int half = len >> 1, step = n / len;
            for (int i = 0; i < n; i += len)
                for (int k = 0; k < half; k++)
                {
                    double wr = cos[k * step], wi = inverse ? sin[k * step] : -sin[k * step];
                    int a = i + k, b = a + half;
                    double xr = re[b] * wr - im[b] * wi, xi = re[b] * wi + im[b] * wr;
                    re[b] = re[a] - xr; im[b] = im[a] - xi; re[a] += xr; im[a] += xi;
                }
        }
        if (!inverse) return;
        for (int i = 0; i < n; i++) { re[i] /= n; im[i] /= n; }
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, (double[] Cos, double[] Sin)> Tables = new();
    private static (double[] Cos, double[] Sin) Twiddles(int n) => Tables.GetOrAdd(n, static n =>
    {
        double[] c = new double[n / 2], s = new double[n / 2];
        for (int i = 0; i < n / 2; i++) { c[i] = Math.Cos(2 * Math.PI * i / n); s[i] = Math.Sin(2 * Math.PI * i / n); }
        return (c, s);
    });

    /// <summary>A second-order filter section with its memory.</summary>
    public struct Biquad
    {
        public double B0, B1, B2, A1, A2;
        private double _z1, _z2;

        public double Next(double x)
        {
            double y = B0 * x + _z1;
            _z1 = B1 * x - A1 * y + _z2;
            _z2 = B2 * x - A2 * y;
            return y;
        }

        private static Biquad Of(double b0, double b1, double b2, double a0, double a1, double a2) =>
            new() { B0 = b0 / a0, B1 = b1 / a0, B2 = b2 / a0, A1 = a1 / a0, A2 = a2 / a0 };

        public static Biquad HighPass(double hz, double q = 0.7071)
        {
            double w = 2 * Math.PI * hz / Rate, c = Math.Cos(w), a = Math.Sin(w) / (2 * q);
            return Of((1 + c) / 2, -(1 + c), (1 + c) / 2, 1 + a, -2 * c, 1 - a);
        }

        public static Biquad LowPass(double hz, double q = 0.7071)
        {
            double w = 2 * Math.PI * hz / Rate, c = Math.Cos(w), a = Math.Sin(w) / (2 * q);
            return Of((1 - c) / 2, 1 - c, (1 - c) / 2, 1 + a, -2 * c, 1 - a);
        }

        public static Biquad Peak(double hz, double q, double db)
        {
            double g = Math.Pow(10, db / 40), w = 2 * Math.PI * hz / Rate, c = Math.Cos(w), a = Math.Sin(w) / (2 * q);
            return Of(1 + a * g, -2 * c, 1 - a * g, 1 + a / g, -2 * c, 1 - a / g);
        }

        public static Biquad HighShelf(double hz, double db)
        {
            double g = Math.Pow(10, db / 40), w = 2 * Math.PI * hz / Rate, c = Math.Cos(w), a = Math.Sin(w) / 2 * Math.Sqrt(2), r = 2 * Math.Sqrt(g) * a;
            return Of(g * (g + 1 + (g - 1) * c + r), -2 * g * (g - 1 + (g + 1) * c), g * (g + 1 + (g - 1) * c - r), g + 1 - (g - 1) * c + r, 2 * (g - 1 - (g + 1) * c), g + 1 - (g - 1) * c - r);
        }

        public static Biquad LowShelf(double hz, double db)
        {
            double g = Math.Pow(10, db / 40), w = 2 * Math.PI * hz / Rate, c = Math.Cos(w), a = Math.Sin(w) / 2 * Math.Sqrt(2), r = 2 * Math.Sqrt(g) * a;
            return Of(g * (g + 1 - (g - 1) * c + r), 2 * g * (g - 1 - (g + 1) * c), g * (g + 1 - (g - 1) * c - r), g + 1 + (g - 1) * c + r, -2 * (g - 1 + (g + 1) * c), g + 1 + (g - 1) * c - r);
        }

        /// <summary>The two sections of the ITU-R BS.1770 loudness weighting at this sample rate.</summary>
        public static (Biquad Shelf, Biquad HighPass) Loudness()
        {
            double k = Math.Tan(Math.PI * 1681.974450955533 / Rate), vh = Math.Pow(10, 3.999843853973347 / 20), vb = Math.Pow(vh, 0.4996667741545416), q = 0.7071752369554196;
            var shelf = Of(vh + vb * k / q + k * k, 2 * (k * k - vh), vh - vb * k / q + k * k, 1 + k / q + k * k, 2 * (k * k - 1), 1 - k / q + k * k);
            k = Math.Tan(Math.PI * 38.13547087602444 / Rate); q = 0.5003270373238773;
            var high = Of(1, -2, 1, 1, 2 * (k * k - 1) / (1 + k / q + k * k), (1 - k / q + k * k) / (1 + k / q + k * k));
            return (shelf, high);
        }
    }

    /// <summary>Integrated loudness (LUFS, ITU-R BS.1770 with its gates) of interleaved-by-array stereo.</summary>
    public static double Loudness(float[] left, float[] right)
    {
        int n = left.Length, hop = Rate / 10, blocks = n / hop;
        if (blocks < 4) return -120;
        double[] power = new double[blocks];
        foreach (var channel in new[] { left, right })
        {
            var (shelf, high) = Biquad.Loudness();
            for (int b = 0; b < blocks; b++)
            {
                double sum = 0;
                for (int i = b * hop; i < (b + 1) * hop; i++) { double y = high.Next(shelf.Next(channel[i])); sum += y * y; }
                power[b] += sum / hop;
            }
        }
        List<double> windows = [];
        for (int b = 0; b + 4 <= blocks; b++) windows.Add((power[b] + power[b + 1] + power[b + 2] + power[b + 3]) / 4);
        static double Level(double p) => -0.691 + 10 * Math.Log10(p + 1e-12);
        var loud = windows.Where(p => Level(p) > -70).ToList();
        if (loud.Count == 0) return -120;
        double gate = Level(loud.Average()) - 10;
        return Level(loud.Where(p => Level(p) > gate).DefaultIfEmpty(0).Average());
    }

    /// <summary>The weighted loudness (dB) of the loudest <paramref name="seconds"/> of a mono sound: what a hit or note is
    /// levelled by.</summary>
    public static double PeakLoudness(ReadOnlySpan<float> sound, double seconds)
    {
        var (shelf, high) = Biquad.Loudness();
        int window = Math.Max(1, (int)(seconds * Rate));
        double[] sum = new double[sound.Length + 1];
        for (int i = 0; i < sound.Length; i++) { double y = high.Next(shelf.Next(sound[i])); sum[i + 1] = sum[i] + y * y; }
        double best = 0;
        for (int i = 0; i < sound.Length; i += 64) best = Math.Max(best, sum[Math.Min(sound.Length, i + window)] - sum[i]);
        return 10 * Math.Log10(best / window + 1e-12);
    }
}

/// <summary>What the cleaner keeps of a piece: its window (longer hears pitch finer, shorter keeps hits crisp), how hard what
/// sounded before is taken away, the pitch whose partials alone are kept (0: everything), a band, and for struck notes the rule
/// that a partial only dies away.</summary>
public sealed record NewSongCleaning(int Window, double Subtract, double PitchHz = 0, int Partials = 20, double PartialWidth = 0.012,
    double LowHz = 0, double HighHz = 0, bool DiesAway = false);

/// <summary>Turns a moment of a finished song into one clean sound. A song's sounds overlap, so: what was already sounding just
/// before the moment is measured and taken away (spectral subtraction), for a note only its own partials are kept (a comb at its
/// measured pitch), nothing in a partial may jump above its own middle level (a drum leaking through) and a struck note's
/// partials may only die away. The windows that start before a note see only part of it; that is undone too.</summary>
public static class NewSongCleaner
{
    /// <summary>How many frames before a piece <see cref="Clean"/> wants (what sounded before it).</summary>
    public const int Before = 2600 + 2 * 4096;
    private const int Listen = 2600;

    /// <summary>Cleans <paramref name="length"/> frames of <paramref name="song"/> from <paramref name="start"/> (the array also
    /// holds what comes before and a window's length after).</summary>
    public static float[] Clean(float[] song, int start, int length, NewSongCleaning how)
    {
        int n = how.Window, hop = n / 4, half = n / 2, from = Math.Max(0, start - Listen - n), to = Math.Min(song.Length, start + length + n);
        double[] window = new double[n], hann = new double[n];
        for (int i = 0; i < n; i++) { hann[i] = 0.5 - 0.5 * Math.Cos(2 * Math.PI * i / n); window[i] = Math.Sqrt(hann[i]); }
        int padded = to - from + 2 * n, frames = (padded - n) / hop + 1;
        double[][] re = new double[frames][], im = new double[frames][];
        double[] centre = new double[frames];
        for (int f = 0; f < frames; f++)
        {
            double[] r = new double[n], m = new double[n];
            for (int i = 0; i < n; i++)
            {
                int at = from + f * hop + i - n;
                if (at >= from && at < to) r[i] = song[at] * window[i];
            }
            NewSongDsp.Fft(r, m);
            re[f] = r; im[f] = m; centre[f] = from + f * hop + half - n;
        }
        double binHz = NewSongDsp.Rate / (double)n;
        double[] band = new double[half + 1];
        for (int k = 0; k <= half; k++)
        {
            double hz = k * binHz, g = 1;
            if (how.PitchHz > 0)
            {
                g = 0;
                int near = Math.Max(1, (int)Math.Round(hz / how.PitchHz));
                for (int p = Math.Max(1, near - 1); p <= Math.Min(how.Partials, near + 1); p++)
                    g = Math.Max(g, Math.Clamp(1.5 - Math.Abs(hz - p * how.PitchHz) / Math.Max(1.6 * binHz, p * how.PitchHz * how.PartialWidth), 0, 1));
            }
            if (how.LowHz > 0) g /= Math.Sqrt(1 + Math.Pow(how.LowHz / Math.Max(hz, 1), 8));
            if (how.HighHz > 0) g /= Math.Sqrt(1 + Math.Pow(hz / how.HighHz, 8));
            band[k] = g;
        }
        double[] under = new double[half + 1];
        int heard = 0;
        for (int f = 0; f < frames; f++)
        {
            if (!(centre[f] < start - half && centre[f] > start - half - Listen)) continue;
            heard++;
            for (int k = 0; k <= half; k++) under[k] += re[f][k] * re[f][k] + im[f][k] * im[f][k];
        }
        for (int k = 0; k <= half; k++) under[k] = heard == 0 ? 0 : how.Subtract * Math.Sqrt(under[k] / heard);
        double[][] gain = new double[frames][], level = new double[frames][];
        for (int f = 0; f < frames; f++)
        {
            double[] g = gain[f] = new double[half + 1], l = level[f] = new double[half + 1];
            for (int k = 0; k <= half; k++)
            {
                double size = Math.Sqrt(re[f][k] * re[f][k] + im[f][k] * im[f][k]), ratio = under[k] / (size + 1e-9);
                g[k] = Math.Sqrt(Math.Max(0, 1 - ratio * ratio)) * band[k];
                l[k] = size * g[k];
            }
        }
        if (how.PitchHz > 0)
        {
            const int reach = 4;
            Span<double> around = stackalloc double[2 * reach + 1];
            for (int f = 0; f < frames; f++)
            {
                if (centre[f] <= start + n * 0.2) continue;
                for (int k = 0; k <= half; k++)
                {
                    if (level[f][k] <= 0) continue;
                    for (int d = -reach; d <= reach; d++) around[d + reach] = level[Math.Clamp(f + d, 0, frames - 1)][k];
                    around.Sort();
                    gain[f][k] *= Math.Min(1, 1.25 * around[reach] / (level[f][k] + 1e-9));
                }
            }
            if (how.DiesAway)
            {
                int first = 0;
                while (first < frames - 1 && centre[first] <= start + n * 0.25) first++;
                for (int p = 1; p <= how.Partials; p++)
                {
                    int a = (int)Math.Ceiling(how.PitchHz * (p - 0.5) / binHz), b = (int)Math.Ceiling(how.PitchHz * (p + 0.5) / binHz);
                    if (a > half) break;
                    b = Math.Min(b, half + 1);
                    double least = 0;
                    for (int f = first; f < frames; f++)
                    {
                        double e = 0;
                        for (int k = a; k < b; k++) { double v = Math.Sqrt(re[f][k] * re[f][k] + im[f][k] * im[f][k]) * gain[f][k]; e += v * v; }
                        e = Math.Sqrt(e) + 1e-9;
                        if (f == first) least = e;
                        if (e > least * 1.122) for (int k = a; k < b; k++) gain[f][k] *= least * 1.122 / e;
                        else least = Math.Min(least, e);
                    }
                }
            }
        }
        double[] sum = new double[padded + n];
        for (int f = 0; f < frames; f++)
        {
            double[] r = re[f], m = im[f];
            for (int k = 0; k <= half; k++)
            {
                double g = gain[f][k];
                r[k] *= g; m[k] *= g;
                if (k > 0 && k < half) { r[n - k] = r[k]; m[n - k] = -m[k]; }
            }
            NewSongDsp.Fft(r, m, inverse: true);
            for (int i = 0; i < n; i++) sum[f * hop + i] += r[i] * window[i];
        }
        float[] result = new float[length];
        // How much of a note that starts at the piece's start each moment's windows see: from half to all of it.
        double[] seen = new double[half + 1];
        double total = 0;
        for (int i = 0; i < half; i++) total += hann[half + i];
        for (int i = 0; i < half; i++) seen[i + 1] = seen[i] + hann[half + i] / total * 0.5;
        for (int i = 0; i < length; i++)
        {
            int at = start - from + i + n;
            double y = at < sum.Length ? sum[at] / 2 : 0;
            if (how.PitchHz > 0) y /= 0.5 + (i < half ? seen[i] : 0.5);
            result[i] = (float)y;
        }
        return result;
    }
}
