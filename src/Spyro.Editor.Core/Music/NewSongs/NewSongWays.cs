namespace Spyro.Editor.Core.Music.NewSongs;

/// <summary>How a song opens: the whole groove at once, the tune straight away, the tune alone on bells over held chords, the bass
/// line, the running figure, the drums alone, or held chords.</summary>
public enum NewSongOpening { Groove, Tune, Bells, Bass, Figure, Drums, Chords }

/// <summary>Who plays: everybody, no hand drums, hand drums instead of a drum kit, a few players (no organ, no struck chords, no
/// running figure), or nearly no drums.</summary>
public enum NewSongBand { All, Kit, Hands, Few, Airy }

/// <summary>What makes a song unlike the next one of its mood: how it opens, who plays, and its tone. Measured: of 74 songs of three
/// random games all had kick, snare, hats and bass in their first four bars and 73 hand drums too, and the finish gave all of them
/// one tone (their low bass and their brightness varied a twentieth and a twelfth as much as the games' songs' do).
/// <para><see cref="Dark"/> and <see cref="Low"/> are the two ways the balance of the games' own songs varies most (four fifths of
/// all of it), in standard deviations: darker than their middle, and heavier in the bass than in the middle.</para></summary>
public sealed record NewSongWays(NewSongOpening Opening, NewSongBand Band, double Dark, double Low)
{
    /// <summary>As every song was before: the groove at once, everybody, the middle tone. The four songs their owner keeps are so.</summary>
    public static NewSongWays Plain { get; } = new(NewSongOpening.Groove, NewSongBand.All, 0, 0);

    // One standard deviation of each way over the games' songs (dB, the renderer's ten bands).
    private static readonly double[] Darker = [-0.4, -0.5, -0.5, -0.7, -0.4, -0.7, -2.0, -3.6, -5.8, -6.4], Lower = [2.4, 1.9, -0.5, -2.3, -2.8, -2.2, -0.9, 0.2, 0.1, 0.4];
    /// <summary>How far a song goes: eight in ten of the games' songs lie within this.</summary>
    public const double Furthest = 1.25;

    /// <summary>What its tone adds to a band of the games' middle balance (dB).</summary>
    public double Tone(int band) => Dark * Darker[band] + Low * Lower[band];

    internal static NewSongWays Of(NewSong song)
    {
        if (song.Kept) return Plain;
        var dice = NewSongDice.For(song, 61);
        // Openings: groove, tune, bells, bass, figure, drums, chords. Bands: all, kit, hands, few, airy. Tone: which way its mood leans.
        var (openings, bands, dark, low) = song.Mood switch
        {
            NewSongMood.Meadow => ((double[])[2, 3, 2, 1, 3, 1, 1], (double[])[4, 3, 1, 3, 1], -0.2, -0.2),
            NewSongMood.Castle => ([2, 2, 2, 2, 2, 1, 3], [4, 3, 1, 3, 1], 0.2, -0.3),
            NewSongMood.Desert => ([2, 2, 1, 3, 2, 3, 1], [4, 1, 5, 2, 0], 0, 0.1),
            NewSongMood.Ice => ([1, 2, 4, 1, 3, 0.5, 3], [3, 3, 1, 2, 3], -0.4, -0.3),
            NewSongMood.Swamp => ([2, 1, 2, 3, 2, 2, 2], [4, 3, 3, 3, 0], 0.5, 0.2),
            NewSongMood.Metal => ([3, 2, 0.5, 3, 2, 3, 1], [4, 5, 0, 2, 0], -0.3, 0.3),
            NewSongMood.Dream => ([1, 2, 4, 1, 3, 0, 4], [3, 2, 1, 2, 4], 0.4, -0.2),
            NewSongMood.Water => ([2, 3, 2, 2, 2, 2, 1], [4, 1, 5, 2, 0], 0, 0),
            _ => ([3, 3, 0, 3, 2, 3, 1], [5, 5, 0, 1, 0], -0.4, 0.3),
        };
        var opening = (NewSongOpening)dice.Weighted(openings);
        var band = (NewSongBand)dice.Weighted(bands);
        // (Without a running figure, or without drums, the song can't open on them.)
        if (band == NewSongBand.Few && opening == NewSongOpening.Figure) opening = NewSongOpening.Bass;
        if (band == NewSongBand.Airy && opening is NewSongOpening.Drums or NewSongOpening.Groove) opening = NewSongOpening.Bells;
        double Way(double lean) => Math.Clamp(lean + 2.6 * dice.Wobble(), -Furthest, Furthest);
        return new(opening, band, Way(dark), Way(low));
    }

    /// <summary>Whether a layer is left out all through the song.</summary>
    internal bool Silent(NewSongLayer layer) => Band switch
    {
        NewSongBand.Kit => layer == NewSongLayer.Hands,
        NewSongBand.Hands => layer is NewSongLayer.Snare or NewSongLayer.Hat or NewSongLayer.OpenHat or NewSongLayer.Crunch,
        NewSongBand.Few => layer is NewSongLayer.Organ or NewSongLayer.Crunch or NewSongLayer.Figure or NewSongLayer.Second,
        NewSongBand.Airy => layer is NewSongLayer.Snare or NewSongLayer.Tom or NewSongLayer.Crunch or NewSongLayer.Hands or NewSongLayer.OpenHat,
        _ => false,
    };

    /// <summary>Whether a layer waits in the start (<paramref name="into"/>: how far through the start, 0-1).</summary>
    internal bool Waits(NewSongLayer layer, double into) => Opening switch
    {
        NewSongOpening.Bells => into < 0.75 && layer is not (NewSongLayer.Answer or NewSongLayer.Pad or NewSongLayer.Hum or NewSongLayer.Odd),
        NewSongOpening.Bass => layer is not (NewSongLayer.Bass or NewSongLayer.Kick or NewSongLayer.Hum) && into < 0.5 || into < 0.75 && layer is NewSongLayer.Pad or NewSongLayer.Organ or NewSongLayer.Hands or NewSongLayer.Figure or NewSongLayer.Riff or NewSongLayer.Tom,
        NewSongOpening.Figure => layer is not (NewSongLayer.Figure or NewSongLayer.Pad or NewSongLayer.Hum) && into < 0.5 || into < 0.75 && layer is NewSongLayer.Snare or NewSongLayer.Tom or NewSongLayer.Hands,
        NewSongOpening.Drums => into < 0.75 && layer is not (NewSongLayer.Kick or NewSongLayer.Snare or NewSongLayer.Hat or NewSongLayer.OpenHat or NewSongLayer.Shaker or NewSongLayer.Tom or NewSongLayer.Hands or NewSongLayer.Cymbal or NewSongLayer.Splash),
        NewSongOpening.Chords => into < 0.75 && layer is not (NewSongLayer.Organ or NewSongLayer.Pad or NewSongLayer.Hum or NewSongLayer.Bass or NewSongLayer.Odd) || layer is NewSongLayer.Hands,
        _ => false,
    };

    /// <summary>How much further forward (dB) who opens the song stands at first: mixed for a full band, a figure, bells or chords
    /// alone began more softly than nearly all of the games' songs do.</summary>
    internal double Forward => Opening switch { NewSongOpening.Figure => 9, NewSongOpening.Bells => 8, NewSongOpening.Chords => 6, NewSongOpening.Drums => 4, _ => 0 };

    /// <summary>More beats for the moods, so two levels of one mood share one less often: kicks and snares added to a mood's own.</summary>
    internal static NewSongStyle Wider(NewSongStyle style, NewSongMood mood)
    {
        const string Back = "....x.......x...", Half = "........x.......", Early = "....x.....x.x...", Off = "...x....x..x....", Twice = "....x.x.....x...", Four = "x...x...x...x...";
        var (kicks, snares) = mood switch
        {
            NewSongMood.Meadow => ((string[])[Four, "x..x..x.x..x....", "x.....x....x..x.", "x.x.....x.x....."], (string[])[Half, Early, Twice]),
            NewSongMood.Castle => (["x..x..x...x.....", "x.....x.....x...", Four, "x.x...x.x......."], [Early, "....x.......x.x.", Twice]),
            NewSongMood.Desert => (["x...x..x..x.....", "x.x..x..x.x..x..", Four, "x.....x....x..x."], [Half, "...x..x.....x...", Off]),
            NewSongMood.Ice => (["x..x....x.......", "x.....x...x.....", "x...........x...", Four], ["............x...", Early, Back]),
            NewSongMood.Swamp => (["x.......x.x.....", "x.x..x....x.....", "x..x......x..x.."], [Off, Early, "....x..x....x..."]),
            NewSongMood.Metal => ([Four, "x..x....x.x..x..", "xx..x...x...x...", "x.....x...x.x..."], [Half, Early, "....x.x...x.x..."]),
            NewSongMood.Dream => (["x.....x.........", "x.......x..x....", "x...x...x......."], ["............x...", Off, "....x..........."]),
            NewSongMood.Water => (["x.....x...x.....", "x..x..x...x.x...", "x.x...x.x..x....", "x.......x..x..x."], [Back, Early, Off]),
            _ => (["x..x....x..x..x.", "x.....x...x.x...", "x.x...x.x...x..."], [Early, "....x.x.....x..x", Twice]),
        };
        return style with { Kicks = [.. style.Kicks, .. kicks], Snares = [.. style.Snares, .. snares] };
    }

    /// <summary>More ways to lay out a song: ones that start on the main part, and ones whose middle part comes first or comes back
    /// where the main part always did.</summary>
    internal static readonly (int Bars, string Form)[] TuneFirst =
    [
        (36, "A8 B8 K4 A8 C8"), (40, "A8 B8 A8 K4 C8 A4"), (44, "A8 A8 B8 K4 A8 C8"), (44, "A8 B8 C8 K4 A8 B8"), (48, "A8 B8 A8 C8 K8 A8"), (52, "A8 B8 A8 K4 C8 A8 B8"), (56, "A8 A8 B8 A8 K8 C8 B8"),
        (60, "A8 B8 C8 A8 K4 B8 A8 C8"), (64, "A8 A8 B8 A8 K8 C8 A8 B8"), (72, "A8 B8 A8 C8 K8 A8 B8 A8 C8"),
    ];
    internal static readonly (int Bars, string Form)[] More =
    [
        (36, "I4 B8 A8 K4 A8 C4"), (36, "I8 A8 B8 K4 A8"), (40, "I4 B8 A8 C8 K4 A8"), (44, "I4 A8 C8 B8 K4 A8 C4"), (44, "I8 A8 B8 C8 K4 A8"), (48, "I4 B8 A8 B8 K4 C8 A8"), (48, "I8 B8 A8 K8 C8 A8"), (52, "I4 A8 B8 C8 A8 K4 B8 A4"),
        (56, "I8 B8 A8 C8 K8 A8 B8"), (56, "I8 A8 C8 A8 K8 B8 A8"), (60, "I4 A8 B8 K8 A8 C8 B8 A8"), (64, "I8 A8 B8 A8 K8 C8 B8 A8"), (72, "I8 B8 A8 C8 A8 K8 B8 A8 C8"),
    ];
}
