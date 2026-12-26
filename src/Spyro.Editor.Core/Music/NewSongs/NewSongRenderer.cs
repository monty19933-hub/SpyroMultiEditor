namespace Spyro.Editor.Core.Music.NewSongs;

/// <summary>Plays a score with a bank's sounds: every hit and note, a room, then the finish (tone and loudness brought to what was
/// measured in the games' own songs). The song is made as a circle, so what rings on past its last bar sounds under its first and
/// one time through runs into the next without a seam; its opening is made without that, for when nothing came before.</summary>
public static class NewSongRenderer
{
    /// <summary>Loudness of the finished song (LUFS): the middle of the three games' songs.</summary>
    public const double Loudness = -12.2;

    /// <summary>How loud each layer is (dB) when hit hard, and how much of it goes into the room.</summary>
    private static (double Level, double Room) Mix(NewSongLayer layer) => layer switch
    {
        // The drums stand as far forward as in the games' songs: a struck middle within 3 dB of everything that is held.
        NewSongLayer.Snare => (3, 0.17),
        NewSongLayer.Hat => (-10, 0.05),
        NewSongLayer.OpenHat => (-11.5, 0.1),
        NewSongLayer.Shaker => (-17, 0.06),
        NewSongLayer.Cymbal => (-9, 0.2),
        NewSongLayer.Tom => (1.5, 0.14),
        NewSongLayer.Hands => (-0.5, 0.17),
        NewSongLayer.Figure => (-11, 0.2),
        NewSongLayer.Riff => (-10, 0.08),
        NewSongLayer.Splash => (-8, 0.14),
        NewSongLayer.Organ => (-12.5, 0.14),
        NewSongLayer.Tune => (-4.2, 0.24),
        NewSongLayer.Crunch => (-6, 0.14),
        NewSongLayer.Odd => (-7, 0.26),
        NewSongLayer.Kick => (1.5, 0.02),
        NewSongLayer.Bass => (-1, 0.02),
        NewSongLayer.Second => (-15, 0.18),
        NewSongLayer.Pad => (-15, 0.3),
        NewSongLayer.Hum => (-8, 0.2),
        _ => (-10, 0.32),
    };

    /// <summary>The share of the sound in each band (dB of the whole), the middle of the three games' songs, and the bands' edges in Hz.</summary>
    private static readonly double[] BandEdges = [30, 60, 120, 250, 500, 1000, 2000, 4000, 8000, 13000, 18500];
    private static readonly double[] BandShares = [-5.6, -4.3, -8.4, -12.1, -14.6, -17.1, -19.6, -22.5, -29, -35.2];

    /// <summary>Renders a song as interleaved 16-bit stereo at 37.8 kHz, exactly <see cref="NewSongScore.Sectors"/> sectors long.</summary>
    public static short[] Render(NewSongScore score, NewSongBank bank, CancellationToken cancel = default) => Take(score, bank, cancel).Round;

    /// <summary>Renders a song and its opening.</summary>
    public static NewSongTake Take(NewSongScore score, NewSongBank bank, CancellationToken cancel = default)
    {
        var opening = new Start(Math.Min(score.Sectors, NewSongEnding.OpeningSectors) * XaAudio.FramesPerSector);
        var (left, right) = Mixdown(score, bank, cancel, 0, opening);
        // In a song whose hats leave the top empty the snare jumps out of it: it may as far as the games' own do, then its top is turned down.
        double over = Jump(left, right) - FurthestJump;
        if (over > 0) (left, right) = Mixdown(score, bank, cancel, over, opening = new(opening.Left.Length));
        cancel.ThrowIfCancellationRequested();
        Finish(left, right, opening, score.Ways);
        return new(Stereo(left, right), Stereo(opening.Left, opening.Right));

        static short[] Stereo(float[] left, float[] right)
        {
            short[] result = new short[2 * left.Length];
            for (int i = 0; i < left.Length; i++)
            {
                result[2 * i] = (short)Math.Clamp(Math.Round(left[i] * 32767), -32767, 32767);
                result[2 * i + 1] = (short)Math.Clamp(Math.Round(right[i] * 32767), -32767, 32767);
            }
            return result;
        }
    }

    /// <summary>The song's first seconds as they are when nothing came before. While the song is mixed it gathers what comes round
    /// from the end (to be taken away again), then it holds the opening itself.</summary>
    internal sealed class Start(int frames)
    {
        public readonly float[] Left = new float[frames], Right = new float[frames], Room = new float[frames];
        /// <summary>How the finish turned each moment up or down in all.</summary>
        public readonly double[] Gains = Enumerable.Repeat(1.0, frames).ToArray();

        /// <summary>A sound past the song's end that comes out at <paramref name="k"/>.</summary>
        public void Add(int k, double left, double right, double room)
        {
            if (k >= Left.Length) return;
            Left[k] += (float)left; Right[k] += (float)right; Room[k] += (float)room;
        }

        /// <summary>The opening's own sounds: the mix less what came round.</summary>
        public void Take(float[] left, float[] right, float[] room)
        {
            for (int i = 0; i < Left.Length; i++) { Left[i] = left[i] - Left[i]; Right[i] = right[i] - Right[i]; Room[i] = room[i] - Room[i]; }
        }
    }

    /// <summary>All layers and the room together, before the finish.</summary>
    public static (float[] Left, float[] Right) Mixdown(NewSongScore score, NewSongBank bank, CancellationToken cancel = default, double snareTop = 0) => Mixdown(score, bank, cancel, snareTop, null);

    private static (float[] Left, float[] Right) Mixdown(NewSongScore score, NewSongBank bank, CancellationToken cancel, double snareTop, Start? opening)
    {
        int frames = score.Sectors * XaAudio.FramesPerSector;
        double perStep = frames / (double)(score.Bars * NewSongScore.StepsPerBar);
        float[] left = new float[frames], right = new float[frames], room = new float[frames];
        var style = score.Style ?? NewSongStyle.Of(score.Song.Mood);
        Dictionary<NewSongHitPiece, NewSongSound> softer = [];
        foreach (var layer in score.Events.GroupBy(e => e.Layer).OrderBy(g => g.Key))
        {
            cancel.ThrowIfCancellationRequested();
            var (level, send) = Mix(layer.Key);
            if (layer.Key != NewSongLayer.Kick && score.Kit.ContainsKey(layer.Key)) level += style.Forward;
            if (layer.Key == NewSongLayer.Odd) level += style.OddLevel;
            if (layer.Key == NewSongLayer.Tune) level += style.TuneLevel;
            if (layer.Key == NewSongLayer.Hands) level -= style.HandsBack;
            if (layer.Key == NewSongLayer.Cymbal) level -= style.CymbalsBack;
            if (layer.Key is NewSongLayer.Kick or NewSongLayer.Snare or NewSongLayer.Hat or NewSongLayer.OpenHat) level += style.KitForward;
            // Where there is a riff the guitar that plays it along is heard, and where there are short chords the organ stands as in the liveliest songs.
            if (style.Feel > 0 && layer.Key is NewSongLayer.Riff or NewSongLayer.Tom) level += style.Feel > 0 ? 2 : 0;
            if (style.Feel > 1) level += layer.Key switch { NewSongLayer.Organ => 3, NewSongLayer.Figure => 1.5, _ => 0 };
            double gain = Math.Pow(10, level / 20);
            foreach (var e in layer)
            {
                int at = (int)(e.Step * perStep) % frames;
                if (score.Kit.TryGetValue(layer.Key, out var hits)) { if (hits.Count > 0) Hit(Sound(hits[e.Sound % hits.Count], layer.Key), e, at, gain, send, hits[e.Sound % hits.Count]); }
                else
                {
                    // (The middle part's tune came out a little behind the first one's.)
                    Note(score.InstrumentOf(e), e, at, layer.Key == NewSongLayer.Tune && e.Sound == 1 ? gain * 1.26 : gain, send);
                    // Under a high bass note its octave below sounds softly, so the bottom is never empty.
                    if (layer.Key == NewSongLayer.Bass && e.Pitch > 38) Note(score.Instruments[layer.Key], e with { Pitch = e.Pitch - 12 }, at, gain * 0.22, send);
                }
            }
        }
        cancel.ThrowIfCancellationRequested();
        if (opening != null)
        {
            opening.Take(left, right, room);
            Room(opening.Room, opening.Left, opening.Right, score.Room, round: false);
        }
        Room(room, left, right, score.Room);
        return (left, right);

        NewSongSound Sound(NewSongHitPiece piece, NewSongLayer layer)
        {
            if (layer != NewSongLayer.Snare || snareTop <= 0) return bank.Hit(piece);
            if (softer.TryGetValue(piece, out var known)) return known;
            var sound = bank.Hit(piece);
            float[] y = (float[])sound.Samples.Clone();
            var shelf = NewSongDsp.Biquad.HighShelf(2600, -Math.Min(9, 1.3 * snareTop));
            for (int i = 0; i < y.Length; i++) y[i] = (float)shelf.Next(y[i]);
            return softer[piece] = sound with { Samples = y };
        }

        (double L, double R) Pan(double pan) { double a = (Math.Clamp(pan * 0.75, -1, 1) + 1) * Math.PI / 4; return (Math.Cos(a) * 1.4142, Math.Sin(a) * 1.4142); }

        void Hit(NewSongSound sound, NewSongEvent e, int at, double gain, double send, NewSongHitPiece piece)
        {
            var (pl, pr) = Pan(e.Pan);
            // Toms are tuned to a set (a middle tom at 105 Hz) however their recording was tuned; kicks stay as they are.
            double tune = e.Pitch + (piece.Role == NewSongRole.Tom ? Math.Clamp(12 * Math.Log2(105.0 / Math.Clamp(piece.ToneHz, 60, 200)), -7, 7) : piece.Role == NewSongRole.OpenHat && e.Layer == NewSongLayer.Cymbal ? -5 : e.Layer == NewSongLayer.Splash ? 3 : 0);
            // The games' low drums fall as they ring: a tom starts a little high and sinks.
            bool sinks = piece.Role == NewSongRole.Tom;
            // (Of the odd sounds the few that bend for over half a second stood furthest out of all.)
            gain *= Math.Pow(10, piece.Role switch { NewSongRole.Zap => -2, NewSongRole.Noise => -2.5, NewSongRole.Rise => -1, NewSongRole.Bend when piece.Frames > NewSongDsp.Rate / 2 => -2.5, NewSongRole.Cymbal or NewSongRole.OpenHat when e.Layer == NewSongLayer.Odd => -3.5, _ => 0 } / 20);
            double ratio = Math.Pow(2, (sinks ? tune + 2.5 : tune) / 12), g = gain * e.Force * (0.45 + 0.55 * e.Force) * Forward(e), position = 0;
            double sink = sinks ? Math.Pow(2, -4.5 / 12 / (0.28 * NewSongDsp.Rate)) : 1, least = ratio * 0.74;
            // Shut by its length: an open hat by the next hit, a short cymbal by a hand, a struck chord by the player.
            int held = (int)(e.Steps * perStep), shut = e.Layer is NewSongLayer.OpenHat or NewSongLayer.Splash or NewSongLayer.Crunch ? held : int.MaxValue;
            // What rises ends at its step; a cymbal does it backwards.
            bool backwards = e.Into && piece.Role != NewSongRole.Rise;
            int whole = (int)((sound.Samples.Length - 4) / ratio), sounds = backwards ? Math.Min(whole, held) : whole;
            if (e.Into) at = ((at - sounds) % frames + frames) % frames;
            if (backwards) { position = sounds * ratio; ratio = -ratio; }
            // A soft stroke is a duller one.
            double open = piece.Role is NewSongRole.Snare or NewSongRole.Hat or NewSongRole.OpenHat or NewSongRole.Shaker or NewSongRole.Cymbal ? 1 - Math.Clamp((0.8 - e.Force) * 0.95, 0, piece.Role is NewSongRole.Snare or NewSongRole.Cymbal ? 0.62 : 0.3) : 1, smooth = 0;
            for (int i = 0; position < sound.Samples.Length - 3 && position >= 0; i++)
            {
                double v = Between(sound.Samples, position) * g;
                if (open < 1) v = smooth += open * (v - smooth);
                if (i > shut) { double w = 1 - (i - shut) / 1100.0; if (w <= 0) break; v *= w * w; }
                if (backwards && i < sounds / 3) v *= i * 3.0 / sounds;
                position += ratio;
                if (sinks && ratio > least) ratio *= sink;
                int k = at + i; if (k >= frames) { k %= frames; opening?.Add(k, v * pl, v * pr, v * send); }
                left[k] += (float)(v * pl); right[k] += (float)(v * pr); room[k] += (float)(v * send);
            }
        }

        void Note(NewSongInstrument instrument, NewSongEvent e, int at, double gain, double send)
        {
            var sound = bank.Note(instrument, NoteFor(instrument, e.Pitch), score.Song.AsHeard);
            // How it dies away: the instrument's own habit (its notes' middle), within what its kind sounds right with.
            double[] decays = [.. instrument.Notes.Select(n => -n.Decay).Order()];
            double own = decays[decays.Length / 2];
            var (least, most, release) = instrument.Kind switch
            {
                NewSongKind.Mallet => (18.0, 42.0, 0.30),
                NewSongKind.Pluck => (16.0, 40.0, 0.14),
                NewSongKind.Bass => (5.0, 13.0, 0.06),
                NewSongKind.Organ => (0.0, 0.5, 0.03),
                _ => (0.0, 5.0, 0.09),
            };
            if (e.Ring > 0 && instrument.Kind is NewSongKind.Mallet or NewSongKind.Pluck) { least *= 0.5; most *= 0.5; release = Math.Max(release, e.Ring); }
            else if (e.Ring > 0) release = Math.Max(release, 0.4 * e.Ring);
            double decay = Math.Clamp(own, least, most);
            // A bar that is all but a pure tone keeps more of its own quick end, however long the tune holds it.
            if (instrument.Kind == NewSongKind.Mallet && sound.Plain > 0) decay = Math.Max(decay, decay + sound.Plain * (0.6 * Math.Min(own, 60) - decay));
            bool pad = e.Layer == NewSongLayer.Pad, held = instrument.Kind == NewSongKind.Sustain;
            double g = gain * e.Force * (0.6 + 0.4 * e.Force) * Forward(e);
            for (int voice = 0; voice < (pad ? 2 : 1); voice++)
            {
                double cents = pad ? voice == 0 ? 5 : -5 : 0;
                var (pl, pr) = Pan(pad ? e.Pan + (voice == 0 ? -0.35 : 0.35) : e.Pan);
                double ratio = Math.Pow(2, (e.Pitch - sound.Pitch + cents / 100) / 12), position = 0;
                int length = (int)(e.Steps * perStep), fade = (int)(release * NewSongDsp.Rate), rise = pad ? 2600 : 0, start = at + (pad ? voice * 230 : 0);
                double perFrame = Math.Pow(10, -decay / 20 / NewSongDsp.Rate), level = g * (pad ? 0.7 : 1), body = instrument.Kind == NewSongKind.Bass ? 1 : 0.06 * NewSongDsp.Rate;
                int loop = sound.LoopEnd - sound.LoopStart;
                bool sways = held && e.Layer is NewSongLayer.Tune && length > 0.3 * NewSongDsp.Rate, turns = instrument.Kind == NewSongKind.Organ && length > 0.3 * NewSongDsp.Rate;
                double spun = 0;
                for (int i = 0; i < length + fade; i++)
                {
                    if (loop > 0) { while (position >= sound.LoopEnd - 2) position -= loop; }
                    else if (position >= sound.Samples.Length - 3) break;
                    double v = Between(sound.Samples, position) * level;
                    if (i > body) level *= perFrame;
                    if (i < rise) v *= i / (double)rise;
                    if (e.Swell > 0) { double w = Math.Min(1, i / (double)Math.Max(1, length)); v *= 1 - e.Swell * (1 - w * w); }
                    if (i > length) { double w = 1 - (i - length) / (double)fade; v *= w * w; }
                    int k = start + i; bool past = k >= frames; if (past) k %= frames;
                    if (turns)
                    {
                        // The turning speaker: louder to one side, then the other, six times a second, its pitch leaning with it.
                        spun = Math.Min(1, Math.Max(0, i - 5000) / 12000.0) * Math.Sin(2 * Math.PI * 6.4 * i / NewSongDsp.Rate);
                        if (past) opening?.Add(k, v * pl * (1 + 0.32 * spun), v * pr * (1 - 0.32 * spun), v * send);
                        left[k] += (float)(v * pl * (1 + 0.32 * spun)); right[k] += (float)(v * pr * (1 - 0.32 * spun)); room[k] += (float)(v * send);
                        position += ratio * (1 + 0.0035 * spun);
                        continue;
                    }
                    if (past) opening?.Add(k, v * pl, v * pr, v * send);
                    left[k] += (float)(v * pl); right[k] += (float)(v * pr); room[k] += (float)(v * send);
                    position += sways && i > 9000 ? ratio * (1 + 0.0055 * Math.Min(1, (i - 9000) / 8000.0) * Math.Sin(2 * Math.PI * 5.2 * i / NewSongDsp.Rate)) : ratio;
                }
            }
        }
    }

    /// <summary>How far (dB) the top may jump: nine in ten of the games' songs stay under it.</summary>
    private const double FurthestJump = 17.5;

    /// <summary>How far the sound over 2 kHz jumps out of the three seconds round it at its furthest (all but one in two hundred
    /// tenths of a second).</summary>
    internal static double Jump(float[] left, float[] right)
    {
        const int size = 4096, hop = NewSongDsp.Rate / 10, near = 15;
        int n = (left.Length - size) / hop;
        double[] top = new double[n], weights = new double[size / 2];
        for (int k = 1; k < size / 2; k++)
        {
            double hz = k * (double)NewSongDsp.Rate / size, high = 1700 / hz;
            if (hz is >= 2000 and < 15000) weights[k] = 1 + 1.5 / (1 + high * high * high * high);
        }
        System.Threading.Tasks.Parallel.For(0, n, () => (Re: new double[size], Im: new double[size]), (t, _, b) =>
        {
            for (int i = 0; i < size; i++) { b.Re[i] = (left[t * hop + i] + right[t * hop + i]) * (0.5 - 0.5 * Math.Cos(2 * Math.PI * i / size)); b.Im[i] = 0; }
            NewSongDsp.Fft(b.Re, b.Im);
            double sum = 1e-12;
            for (int k = 1; k < size / 2; k++) if (weights[k] > 0) sum += weights[k] * (b.Re[k] * b.Re[k] + b.Im[k] * b.Im[k]);
            top[t] = 10 * Math.Log10(sum);
            return b;
        }, _ => { });
        if (n < 2 * near + 1) return 0;
        double least = top.Order().ElementAt(n / 2) - 6;
        List<double> jumps = [];
        double[] round = new double[2 * near + 1];
        for (int t = 0; t < n; t++)
        {
            if (top[t] <= least) continue;
            for (int i = -near; i <= near; i++) round[i + near] = top[((t + i) % n + n) % n];
            Array.Sort(round);
            jumps.Add(top[t] - round[near]);
        }
        jumps.Sort();
        return jumps[(int)(0.995 * (jumps.Count - 1))];
    }

    /// <summary>Which of an instrument's recorded notes plays a pitch: the nearest (tuning a recording down sounds better than up).</summary>
    internal static int NoteFor(NewSongInstrument instrument, double pitch)
    {
        double Reach(int i) { double recorded = instrument.Notes[i].Pitch; return pitch > recorded ? (pitch - recorded) * 1.15 : recorded - pitch; }
        int nearest = 0;
        for (int i = 1; i < instrument.Notes.Count; i++) if (Reach(i) < Reach(nearest)) nearest = i;
        return nearest;
    }

    /// <summary>The sound between two samples (a cubic through four).</summary>
    private static double Between(float[] y, double at)
    {
        int i = (int)at;
        double t = at - i, a = i > 0 ? y[i - 1] : 0, b = y[i], c = y[i + 1], d = y[i + 2];
        return b + 0.5 * t * (c - a + t * (2 * a - 5 * b + 4 * c - d + t * (3 * (b - c) + d - a)));
    }

    /// <summary>A small room: eight damped echoes and four smearing filters a side, run twice round so the end's echoes lie under the start
    /// (or from silence, when it isn't a <paramref name="round"/>).</summary>
    private static void Room(float[] send, float[] left, float[] right, double size, bool round = true)
    {
        int[] combs = [956, 1018, 1094, 1162, 1219, 1278, 1334, 1386], smears = [477, 378, 292, 193];
        double back = 0.66 + 0.15 * size, damp = 0.35, wet = 0.09 + 0.08 * size;
        int n = send.Length, early = (int)(0.012 * NewSongDsp.Rate);
        System.Threading.Tasks.Parallel.For(0, 2, side =>
        {
            float[] output = side == 0 ? left : right;
            int spread = side * 23;
            double[][] c = [.. combs.Select(l => new double[l + spread])], s = [.. smears.Select(l => new double[l + spread])];
            int[] ci = new int[8], si = new int[4];
            double[] low = new double[8];
            var cut = NewSongDsp.Biquad.HighPass(110);
            // The first time round only fills the room (its last stretch is enough: the echoes die away in under three seconds).
            for (int i = round ? -Math.Min(n, 4 * NewSongDsp.Rate) : 0; i < n; i++)
            {
                double x = cut.Next(round || i >= early ? send[((i - early) % n + n) % n] : 0), y = 0;
                for (int k = 0; k < 8; k++)
                {
                    double[] line = c[k];
                    double o = line[ci[k]];
                    low[k] = o * (1 - damp) + low[k] * damp;
                    line[ci[k]] = x + low[k] * back;
                    if (++ci[k] == line.Length) ci[k] = 0;
                    y += o;
                }
                for (int k = 0; k < 4; k++)
                {
                    double[] line = s[k];
                    double o = line[si[k]], v = -y + o;
                    line[si[k]] = y + o * 0.5;
                    if (++si[k] == line.Length) si[k] = 0;
                    y = v;
                }
                if (i >= 0) output[i] += (float)(y * wet);
            }
        });
    }

    /// <summary>The finish: nothing below what the console plays, the bands brought towards the games' balance (each song its own place in their range), the games' loudness
    /// and no peak over the top. Everything goes round twice, the second time kept, so the loop has no seam. The opening is
    /// finished in just the same way, from silence.</summary>
    private static void Finish(float[] left, float[] right, Start opening, NewSongWays ways)
    {
        int n = left.Length;
        // Rounded peaks, as a loud mix has: the layers hold together instead of standing side by side.
        double before = Math.Pow(10, (-9 - NewSongDsp.Loudness(left, right)) / 20);
        for (int i = 0; i < n; i++) { left[i] = (float)Math.Tanh(left[i] * before * 1.5); right[i] = (float)Math.Tanh(right[i] * before * 1.5); }
        for (int i = 0; i < opening.Left.Length; i++) { opening.Left[i] = (float)Math.Tanh(opening.Left[i] * before * 1.5); opening.Right[i] = (float)Math.Tanh(opening.Right[i] * before * 1.5); }
        double[] shares = Bands(left, right);
        var sections = new List<NewSongDsp.Biquad> { NewSongDsp.Biquad.HighPass(28) };
        for (int b = 0; b < shares.Length; b++)
        {
            double off = Math.Clamp((BandShares[b] + ways.Tone(b) - shares[b]) * 0.75, -9, 9), hz = Math.Sqrt(BandEdges[b] * BandEdges[b + 1]);
            if (Math.Abs(off) < 0.3) continue;
            sections.Add(b == 0 ? NewSongDsp.Biquad.LowShelf(60, off) : b == shares.Length - 1 ? NewSongDsp.Biquad.HighShelf(13000, off) : NewSongDsp.Biquad.Peak(hz, 1.2, off));
        }
        foreach (float[] channel in new[] { left, right })
        {
            var chain = sections.ToArray();
            for (int i = -Math.Min(n, NewSongDsp.Rate); i < n; i++)
            {
                double y = channel[i < 0 ? i + n : i];
                for (int k = 0; k < chain.Length; k++) y = chain[k].Next(y);
                if (i >= 0) channel[i] = (float)y;
            }
        }
        foreach (float[] channel in new[] { opening.Left, opening.Right })
        {
            var chain = sections.ToArray();
            for (int i = 0; i < channel.Length; i++)
            {
                double y = channel[i];
                for (int k = 0; k < chain.Length; k++) y = chain[k].Next(y);
                channel[i] = (float)y;
            }
        }
        // Loudness, then the peaks: the limiter takes a little off, so twice.
        for (int pass = 0; pass < 3; pass++)
        {
            double gain = Math.Pow(10, (Loudness - NewSongDsp.Loudness(left, right)) / 20);
            for (int i = 0; i < n; i++) { left[i] = (float)(left[i] * gain); right[i] = (float)(right[i] * gain); }
            for (int i = 0; i < opening.Gains.Length; i++) opening.Gains[i] *= gain;
            Limit(left, right, Top, opening.Gains);
        }
        for (int i = 0; i < opening.Gains.Length; i++)
        {
            opening.Left[i] = (float)Math.Clamp(opening.Left[i] * opening.Gains[i], -Top, Top); opening.Right[i] = (float)Math.Clamp(opening.Right[i] * opening.Gains[i], -Top, Top);
        }
    }

    private static double Forward(NewSongEvent e) => e.Forward == 0 ? 1 : Math.Pow(10, e.Forward / 20);

    /// <summary>The share (dB) of the sound's power in each band.</summary>
    public static double[] Bands(float[] left, float[] right)
    {
        const int size = 4096;
        double[] power = new double[BandShares.Length];
        double[] re = new double[size], im = new double[size];
        for (int at = 0; at + size <= left.Length; at += 4 * size)
        {
            for (int i = 0; i < size; i++) { re[i] = (left[at + i] + right[at + i]) * 0.5 * (0.5 - 0.5 * Math.Cos(2 * Math.PI * i / size)); im[i] = 0; }
            NewSongDsp.Fft(re, im);
            for (int k = 1; k < size / 2; k++)
            {
                double hz = k * (double)NewSongDsp.Rate / size;
                int b = Array.FindLastIndex(BandEdges, e => e <= hz);
                if (b >= 0 && b < power.Length) power[b] += re[k] * re[k] + im[k] * im[k];
            }
        }
        double total = power.Sum() + 1e-12;
        return [.. power.Select(p => 10 * Math.Log10(p / total + 1e-9))];
    }

    private const double Top = 0.94;

    /// <summary>Holds peaks under <paramref name="top"/>: the gain sinks smoothly before a peak and recovers after it (and is
    /// multiplied into <paramref name="gains"/>).</summary>
    private static void Limit(float[] left, float[] right, double top, double[] gains)
    {
        int n = left.Length, ahead = 160;
        float[] need = new float[n];
        for (int i = 0; i < n; i++) need[i] = (float)Math.Min(1, top / Math.Max(1e-9, Math.Max(Math.Abs(left[i]), Math.Abs(right[i]))));
        // The least gain wanted within the look-ahead, then smoothed over the same length.
        float[] least = new float[n];
        LinkedList<int> queue = new();
        for (int i = 0; i < n + ahead; i++)
        {
            float v = need[i % n];
            while (queue.Count > 0 && need[queue.Last!.Value % n] >= v) queue.RemoveLast();
            queue.AddLast(i);
            while (queue.First!.Value <= i - ahead) queue.RemoveFirst();
            if (i >= ahead) least[i - ahead] = need[queue.First.Value % n];
        }
        for (int i = 0; i < ahead - 1; i++) least[i] = Math.Min(least[i], need[i]);
        double g = 1, release = Math.Exp(-1 / (0.09 * NewSongDsp.Rate));
        double[] held = new double[n];
        for (int i = -Math.Min(n, NewSongDsp.Rate); i < n; i++)
        {
            double want = least[i < 0 ? i + n : i];
            g = want < g ? want : want + (g - want) * release;
            if (i >= 0) held[i] = g;
        }
        double sum = 0;
        for (int i = 0; i < ahead; i++) sum += held[(n - i) % n];
        // (Each output gain is the mean of the held gains up to it, all of which already allow for the peak ahead.)
        double[] smooth = new double[n];
        for (int i = 0; i < n; i++) { smooth[i] = sum / ahead; sum += held[(i + 1) % n] - held[((i + 1 - ahead) % n + n) % n]; }
        for (int i = 0; i < gains.Length; i++) gains[i] *= smooth[i];
        for (int i = 0; i < n; i++)
        {
            left[i] = (float)Math.Clamp(left[i] * smooth[i], -top, top); right[i] = (float)Math.Clamp(right[i] * smooth[i], -top, top);
        }
    }
}
