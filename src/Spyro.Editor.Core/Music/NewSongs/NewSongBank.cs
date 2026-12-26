using System.Collections.Concurrent;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.Core.Music.NewSongs;

/// <summary>The games whose music the brand-new songs take their sounds from.</summary>
[Flags]
public enum NewSongGame { None = 0, Spyro1 = 1, Spyro2 = 2, YearOfTheDragon = 4, All = 7 }

/// <summary>What a piece that is played as a single hit is: a drum, or one of the odd sounds the games' songs are full of (a sound
/// that bends, a quick zip, one that rises into the next beat, a burst of noise, a whole chord struck at once).</summary>
public enum NewSongRole { Kick, Snare, Rim, Hat, OpenHat, Shaker, Cymbal, Tom, Conga, Bend, Zap, Rise, Noise, Chord }

/// <summary>What an instrument is like: struck bars and bells, plucked strings, sounds that hold, basses, organs.</summary>
public enum NewSongKind { Mallet, Pluck, Sustain, Bass, Organ }

/// <summary>One hit in one song: where it starts, how long it is and the tone it falls to; for an odd sound the band it is kept in
/// (0: open) and the note it lands on, a struck chord's root (semitones, 69 = 440 Hz; 0: none).</summary>
public sealed record NewSongHitPiece(NewSongGame Game, int Song, NewSongRole Role, int Start, int Frames, int ToneHz, int LowHz = 0, int HighHz = 0, int Root = 0);

/// <summary>One note in one song: where it starts, how long it is, its pitch (semitones, 69 = 440 Hz) and how fast it dies away
/// (dB a second).</summary>
public sealed record NewSongNotePiece(int Start, int Frames, double Pitch, double Decay);

/// <summary>An instrument: notes of one sound in one song.</summary>
public sealed record NewSongInstrument(NewSongGame Game, int Song, NewSongKind Kind, IReadOnlyList<NewSongNotePiece> Notes);

/// <summary>Where the sounds are read from: mono frames of a song at 37.8 kHz (-1 to 1), silence outside it.</summary>
public interface INewSongSource
{
    /// <summary>The games it can read.</summary>
    NewSongGame Games { get; }
    float[] Read(NewSongGame game, int song, int firstFrame, int frames);
}

/// <summary>The songs on the user's own discs. Only the sectors a piece needs are read; nothing is written.</summary>
public sealed class NewSongDiscs(string? spyro1Image, string? spyro2Image, string? yotdImage) : INewSongSource
{
    private readonly Spyro2Disc? _spyro2 = Usable(spyro2Image) ? new Spyro2Disc(spyro2Image!) : null;
    private readonly YearOfTheDragonDisc? _yotd = Usable(yotdImage) ? new YearOfTheDragonDisc(yotdImage!) : null;
    private readonly string? _spyro1 = Usable(spyro1Image) ? spyro1Image : null;

    /// <summary>Which discs these are (a key for what was made with them).</summary>
    public string Name => string.Join('|', _spyro1, _spyro2?.ImagePath, _yotd?.ImagePath);

    private static bool Usable(string? path) => !string.IsNullOrEmpty(path) && File.Exists(path);

    public NewSongGame Games => (_spyro1 != null ? NewSongGame.Spyro1 : 0) | (_spyro2 != null ? NewSongGame.Spyro2 : 0) | (_yotd != null ? NewSongGame.YearOfTheDragon : 0);

    /// <summary>Why <paramref name="song"/> can't be made from these discs, in words (null: it can).</summary>
    public string? Missing(NewSong song) => Missing(song, Games);

    /// <summary>Why <paramref name="song"/> can't be made with discs of <paramref name="games"/>, in words (null: it can).</summary>
    public static string? Missing(NewSong song, NewSongGame games)
    {
        var lacking = song.Sounds & ~games;
        if (lacking == NewSongGame.None) return null;
        bool one = lacking is NewSongGame.Spyro1 or NewSongGame.Spyro2 or NewSongGame.YearOfTheDragon;
        return $"{song.Title} also uses sounds from your {GameNames(lacking)} disc{(one ? "" : "s")}. Open {(one ? "that game on its tab" : "those games on their tabs")} first, or give the level another song. "
            + $"(Without {(one ? "it" : "them")}, the same song number would make a different song.)";
    }

    /// <summary>The games' names in one line: "Spyro the Dragon and Spyro 2: Ripto's Rage!".</summary>
    public static string GameNames(NewSongGame games) =>
        string.Join(" and ", new[] { NewSongGame.Spyro1, NewSongGame.Spyro2, NewSongGame.YearOfTheDragon }.Where(g => games.HasFlag(g)).Select(GameName));

    /// <summary>A game's name.</summary>
    public static string GameName(NewSongGame game) => game switch
    {
        NewSongGame.Spyro1 => "Spyro the Dragon",
        NewSongGame.Spyro2 => "Spyro 2: Ripto's Rage!",
        _ => "Spyro: Year of the Dragon",
    };

    public float[] Read(NewSongGame game, int song, int firstFrame, int frames)
    {
        // Two sectors early: the decoder's memory of what came before settles within a few hundred samples.
        int first = Math.Max(0, firstFrame / XaAudio.FramesPerSector - 2), last = (firstFrame + frames - 1) / XaAudio.FramesPerSector;
        byte[][] sectors = game switch
        {
            NewSongGame.Spyro1 => Spyro1Music.ReadPart(_spyro1 ?? throw Missing("Spyro the Dragon"), song, first, last - first + 1),
            NewSongGame.Spyro2 => Spyro2Music.SongPart(_spyro2 ?? throw Missing("Spyro 2: Ripto's Rage!"), Spyro2Music.All[song], first, last - first + 1),
            NewSongGame.YearOfTheDragon => (_yotd ?? throw Missing("Spyro: Year of the Dragon")).SongPart(song, first, last - first + 1),
            _ => throw new ArgumentOutOfRangeException(nameof(game)),
        };
        float[] result = new float[frames];
        short[] stereo = new short[2 * XaAudio.FramesPerSector];
        var left = new XaAudio.ChannelState(); var right = left;
        for (int s = 0; s < sectors.Length; s++)
        {
            XaAudio.DecodeSector(sectors[s], ref left, ref right, stereo);
            int at = (first + s) * XaAudio.FramesPerSector - firstFrame;
            for (int i = Math.Max(0, -at); i < XaAudio.FramesPerSector && at + i < frames; i++)
                result[at + i] = (stereo[2 * i] + stereo[2 * i + 1]) / 65536f;
        }
        return result;
    }

    private static InvalidDataException Missing(string game) => new($"A brand-new song uses sounds from your {game} (USA) disc: choose that disc first.");
}

/// <summary>A sound ready to play: its samples (levelled, so every sound of a kind is equally loud), and for a note its pitch, how
/// it dies away and the stretch that repeats while it rings.</summary>
public sealed record NewSongSound(float[] Samples, double Pitch, double Decay, int LoopStart, int LoopEnd)
{
    /// <summary>How near a note is to a single pure tone (0-1): such a one may not ring for long, or a struck bar becomes a whistle.</summary>
    public double Plain { get; init; }
}

/// <summary>Reads, cleans and levels the pieces a song needs, once each.</summary>
public sealed class NewSongBank(INewSongSource source)
{
    private readonly ConcurrentDictionary<object, NewSongSound> _sounds = new();

    public INewSongSource Source => source;

    /// <summary>How each kind of percussion is cleaned (the same settings the pieces were chosen with).</summary>
    internal static NewSongCleaning Cleaning(NewSongHitPiece piece) => piece.Role switch
    {
        NewSongRole.Bend or NewSongRole.Zap or NewSongRole.Rise or NewSongRole.Noise => new(1024, 1.7, LowHz: piece.LowHz, HighHz: piece.HighHz),
        NewSongRole.Chord => new(2048, 1.5, LowHz: piece.LowHz, HighHz: piece.HighHz),
        NewSongRole.Kick => new(1024, 1.3, HighHz: 5000),
        NewSongRole.Tom => new(1024, 1.4, LowHz: 50, HighHz: 6000),
        NewSongRole.Conga => new(1024, 1.5, LowHz: 120, HighHz: 9000),
        NewSongRole.Rim => new(512, 1.6, LowHz: 250),
        NewSongRole.Snare => new(512, 1.6, LowHz: 130),
        NewSongRole.Hat or NewSongRole.Shaker => new(512, 1.6, LowHz: 5200),
        NewSongRole.OpenHat => new(512, 1.6, LowHz: 4500),
        _ => new(1024, 1.5, LowHz: 3000),
    };

    public NewSongSound Hit(NewSongHitPiece piece) => _sounds.GetOrAdd(piece, _ =>
    {
        float[] y = Cut(piece.Game, piece.Song, piece.Start, piece.Frames, Cleaning(piece));
        // (A rise ends on the beat: only its last moment is rounded off.)
        if (piece.Role == NewSongRole.Rise) Fade(y, y.Length / 4, 500); else Fade(y, 24, (int)(y.Length * 0.3));
        Level(y, piece.Role is NewSongRole.Hat or NewSongRole.Shaker or NewSongRole.Rim or NewSongRole.Conga ? 0.03 : 0.05, -18);
        return new NewSongSound(y, 0, 0, 0, 0);
    });

    /// <summary>Note <paramref name="index"/> of an instrument; <paramref name="asHeard"/>: held where the first maker held it (for
    /// the one song that stays exactly as its owner heard it).</summary>
    public NewSongSound Note(NewSongInstrument instrument, int index, bool asHeard = false) => _sounds.GetOrAdd((instrument, index, asHeard), _ =>
    {
        var piece = instrument.Notes[index];
        double hz = 440 * Math.Pow(2, (piece.Pitch - 69) / 12);
        bool bass = instrument.Kind == NewSongKind.Bass;
        var how = new NewSongCleaning(bass || hz < 260 ? 4096 : 2048, bass ? 1.1 : 1.2, hz, bass ? 18 : 20, LowHz: hz * 0.6, HighHz: bass ? 2400 : 0,
            DiesAway: instrument.Kind is NewSongKind.Mallet or NewSongKind.Pluck);
        float[] y = Cut(instrument.Game, instrument.Song, piece.Start, piece.Frames, how);
        // Its start: a soft edge of a millisecond (struck) or a few (held).
        int edge = instrument.Kind == NewSongKind.Sustain ? 400 : instrument.Kind == NewSongKind.Organ ? 90 : 40;
        for (int i = 0; i < Math.Min(edge, y.Length); i++) y[i] *= (float)((i + 0.5) / edge);
        var (start, end) = asHeard ? Loop(y, hz, y.Length) : Held(y, hz);
        double plain = asHeard ? 0 : Plain(y, hz);
        if (bass) Drive(y, 2.4);
        Level(y, 0.15, -18);
        return new NewSongSound(y, piece.Pitch, piece.Decay, start, end) { Plain = plain };
    });

    private float[] Cut(NewSongGame game, int song, int start, int frames, NewSongCleaning how)
    {
        int before = Math.Min(start, 2600 + how.Window);
        float[] around = source.Read(game, song, start - before, before + frames + how.Window);
        return NewSongCleaner.Clean(around, before, frames, how);
    }

    /// <summary>The stretch a note is held on: the last one in which the recording is still that note. A recording goes on after its
    /// note has died away, with whatever its song plays there; held and brought up to the note's loudness, that is a wrong note (often
    /// the fifth above) or a whistle.</summary>
    private static (int Start, int End) Held(float[] y, double hz)
    {
        const double enough = 0.8, clean = 0.86;
        int step = NewSongDsp.Rate / 100;
        var (_, octaves, _) = Start(y, hz);
        float[]? best = null;
        double most = double.MinValue;
        (int Start, int End) held = (0, 0);
        for (int until = y.Length; until > 0; until -= step)
        {
            float[] tried = (float[])y.Clone();
            var (start, end) = Loop(tried, hz, until);
            if (end == 0) break;
            // The same note: its octaves' share is what it was at the start; and little besides its overtones.
            var (_, still, overtones) = Own(tried, start, end - start, hz);
            double good = Math.Min(1, still / (enough * octaves)) * Math.Min(1, overtones / clean);
            if (good > most + 0.01) (most, best, held) = (good, tried, (start, end));
            if (good >= 1) break;
        }
        best?.CopyTo(y, 0);
        return held;
    }

    /// <summary>The same of a note's start: a whole number of its periods, up to an eighth of a second.</summary>
    private static (double First, double Octaves, double Overtones) Start(float[] y, double hz)
    {
        double period = NewSongDsp.Rate / hz;
        return Own(y, (int)(0.02 * NewSongDsp.Rate), (int)Math.Round(Math.Max(1, Math.Floor(Math.Min(0.12 * NewSongDsp.Rate, y.Length / 2) / period)) * period), hz);
    }

    /// <summary>0 when a note's overtones together are no more than 17 dB under its lowest, 1 from 23 dB.</summary>
    private static double Plain(float[] y, double hz)
    {
        var (first, _, overtones) = Start(y, hz);
        return Math.Clamp((-17 - 10 * Math.Log10((overtones - first) / (first + 1e-12) + 1e-9)) / 6, 0, 1);
    }

    /// <summary>How much of what is heard of a stretch (repeated, if it is short) lies on a note's lowest tone, on its octaves, and on its
    /// first ten overtones (0-1).</summary>
    private static (double First, double Octaves, double Overtones) Own(float[] y, int from, int length, double hz)
    {
        const int size = 16384;
        double[] re = new double[size], im = new double[size];
        for (int i = 0; i < size; i++) re[i] = y[from + i % length] * (0.5 - 0.5 * Math.Cos(2 * Math.PI * i / size));
        NewSongDsp.Fft(re, im);
        double perBin = NewSongDsp.Rate / (double)size, whole = 1e-15, first = 0, octaves = 0, overtones = 0;
        for (int k = 1; k < size / 2; k++)
        {
            double at = k * perBin, low = 60 / at, high = 1700 / at, weight = 1 / (1 + low * low * low * low) * (1 + 1.5 / (1 + high * high * high * high));
            double power = (re[k] * re[k] + im[k] * im[k]) * weight;
            whole += power;
            int h = (int)Math.Round(at / hz);
            if (h is < 1 or > 10 || Math.Abs(at - h * hz) > Math.Max(2.2 * perBin, 0.02 * h * hz)) continue;
            overtones += power;
            if (h == 1) first += power;
            if (h is 1 or 2 or 4 or 8) octaves += power;
        }
        return (first / whole, octaves / whole, overtones / whole);
    }

    /// <summary>Makes the note's later part (before <paramref name="until"/>) repeatable: its level is evened out from just after the start (the player lets it die
    /// away again), then a whole number of its periods that joins best is blended end to start.</summary>
    private static (int Start, int End) Loop(float[] y, double hz, int until)
    {
        double period = NewSongDsp.Rate / hz;
        int window = (int)(2 * period) + 1, settle = (int)(0.06 * NewSongDsp.Rate), usable = until - Math.Max(window, (int)(0.035 * NewSongDsp.Rate));
        if (usable < settle + 4 * window) return (0, 0);
        double[] sum = new double[y.Length + 1];
        for (int i = 0; i < y.Length; i++) sum[i + 1] = sum[i] + (double)y[i] * y[i];
        double Rms(int i) { int a = Math.Max(0, i - window / 2), b = Math.Min(y.Length, i + window / 2 + 1); return Math.Sqrt((sum[b] - sum[a]) / (b - a)) + 1e-9; }
        double held = Rms(settle);
        // How far the sound may be lifted: a note that has died away 30 dB has nothing left but noise.
        while (usable > settle + 4 * window && Rms(usable) < held * 0.05) usable -= window;
        float[] even = (float[])y.Clone();
        for (int i = settle; i < y.Length; i++) even[i] = (float)(y[i] * Math.Min(20, held / Rms(i)));
        int fade = Math.Max((int)(6 * period), (int)(0.02 * NewSongDsp.Rate)), room = usable - settle;
        fade = Math.Min(fade, room / 3);
        int longest = room - fade, bestLength = 0, probe = Math.Min(fade, 1500);
        double bestScore = double.MinValue;
        int end = usable;
        for (int periods = Math.Max(1, (int)(longest * 0.35 / period)); periods * period < longest; periods++)
        {
            int middle = (int)Math.Round(periods * period);
            for (int length = middle - 2; length <= middle + 2; length++)
            {
                if (length < 1 || end - length - fade < settle) continue;
                double xy = 0, xx = 1e-9, yy = 1e-9;
                for (int i = 0; i < probe; i++) { double a = even[end - 1 - i], b = even[end - 1 - i - length]; xy += a * b; xx += a * a; yy += b * b; }
                double score = xy / Math.Sqrt(xx * yy) + 0.02 * length / longest;
                if (score > bestScore) { bestScore = score; bestLength = length; }
            }
        }
        if (bestLength == 0) return (0, 0);
        for (int i = 0; i < fade; i++)
        {
            double w = (i + 1.0) / fade;
            even[end - fade + i] = (float)(even[end - fade + i] * (1 - w) + even[end - fade + i - bestLength] * w);
        }
        even.CopyTo(y, 0);
        return (end - bestLength, end);
    }

    /// <summary>Warms a sound: its peaks are rounded, which adds the overtones a small speaker needs to carry a bass.</summary>
    private static void Drive(float[] y, double amount)
    {
        double peak = 1e-9;
        foreach (float v in y) peak = Math.Max(peak, Math.Abs(v));
        for (int i = 0; i < y.Length; i++) y[i] = (float)Math.Tanh(y[i] / peak * amount);
    }

    private static void Fade(float[] y, int rise, int fall)
    {
        for (int i = 0; i < Math.Min(rise, y.Length); i++) y[i] *= (i + 0.5f) / rise;
        for (int i = 0; i < Math.Min(fall, y.Length); i++) { double w = (i + 0.5) / fall; y[y.Length - 1 - i] *= (float)(w * w * (3 - 2 * w)); }
    }

    /// <summary>Scales a sound so its loudest moment has the given weighted loudness.</summary>
    private static void Level(float[] y, double seconds, double db)
    {
        double gain = Math.Pow(10, (db - NewSongDsp.PeakLoudness(y, seconds)) / 20);
        for (int i = 0; i < y.Length; i++) y[i] = (float)(y[i] * gain);
    }
}
