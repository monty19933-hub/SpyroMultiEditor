namespace Spyro.Editor.Core.Music.NewSongs;

/// <summary>A chord: its root and bass in semitones above the key note, and its notes above its root.</summary>
public sealed record NewSongChord(int Root, IReadOnlyList<int> Tones, int Bass)
{
    /// <summary>How far (semitones) the part it stands in is lifted into another key.</summary>
    public int Lift { get; init; }
    /// <summary>Its pitch classes above the key note.</summary>
    public IEnumerable<int> Classes => Tones.Select(t => (Root + t) % 12);
    public bool Has(int pitchClass) => Classes.Contains(((pitchClass % 12) + 12) % 12);

    /// <summary>Reads "1", "b7/1", "6m7", "4add9", "5sus4", "1p" (root and fifth only).</summary>
    public static NewSongChord Parse(string text)
    {
        string[] parts = text.Split('/');
        int at = 0, root = Degree(parts[0], ref at), zero = 0;
        int[] tones = parts[0][at..] switch
        {
            "" => [0, 4, 7],
            "m" => [0, 3, 7],
            "m7" => [0, 3, 7, 10],
            "7" => [0, 4, 7, 10],
            "maj7" => [0, 4, 7, 11],
            "add9" => [0, 4, 7, 14],
            "madd9" => [0, 3, 7, 14],
            "sus2" => [0, 2, 7],
            "sus4" => [0, 5, 7],
            "p" => [0, 7],
            "dim" => [0, 3, 6],
            "mmaj7" => [0, 3, 7, 11],
            var other => throw new FormatException($"No chord \"{other}\"."),
        };
        return new(root, tones, parts.Length > 1 ? Degree(parts[1], ref zero) : root);
    }

    private static int Degree(string text, ref int at)
    {
        int shift = text[at] == 'b' ? -1 : text[at] == '#' ? 1 : 0;
        if (shift != 0) at++;
        int degree = text[at++] - '1';
        return (new[] { 0, 2, 4, 5, 7, 9, 11 }[degree] + shift + 12) % 12;
    }

    /// <summary>A run of chords: bars apart by spaces, two halves of a bar by a comma. Each entry is half a bar.</summary>
    public static NewSongChord[] Run(string text) =>
        [.. text.Split(' ').SelectMany(bar => bar.Split(',') is var halves && halves.Length == 2 ? halves.Select(Parse) : Enumerable.Repeat(Parse(bar), 2))];
}

/// <summary>How the songs of one mood are made: speeds (beats a minute, from the measured songs), scale, chord runs for the main
/// and the other parts, and how likely each colour is.</summary>
internal sealed record NewSongStyle(int[] Tempos, int[][] Scales, string[] Main, string[] Other)
{
    /// <summary>The drums' and bass's habits.</summary>
    public required string[] Kicks { get; init; }
    public required string[] Snares { get; init; }
    /// <summary>Weights: hats in eighths, sixteenths, off the beat, a shaker's sixteenths.</summary>
    public required double[] Hats { get; init; }
    /// <summary>Weights of the tune's instrument: struck bars, plucked, held.</summary>
    public required double[] Lead { get; init; }
    /// <summary>Weights of the running figure's instrument: struck bars, plucked.</summary>
    public required double[] Figure { get; init; }
    /// <summary>How likely held chords, hand drums, toms and swung sixteenths are; how wet the room is.</summary>
    public required double Pads { get; init; }
    public required double Hands { get; init; }
    public required double Toms { get; init; }
    /// <summary>How likely an organ part is, and struck chords; weights of the odd sounds: ones that bend, zips, bursts of noise.</summary>
    public double Organ { get; init; } = 0.6;
    public double Crunch { get; init; } = 0.5;
    public double[] Odd { get; init; } = [3, 2, 3];
    /// <summary>How much further forward (dB) than usual this mood's drums and odd sounds stand in the games' songs.</summary>
    public double Forward { get; init; }
    /// <summary>The odd sounds' two dials: how loud (dB more than usual) and how many of them (a share of their places).</summary>
    public double OddLevel { get; init; }
    public double OddRate { get; init; } = 1;
    /// <summary>How gently a song of this mood is played (0-1) when it is neither calm nor lively.</summary>
    public double Gentle { get; init; } = 0.3;
    /// <summary>From how gently on the organ holds long chords instead of playing short, bouncy ones, and the low drums play fewer
    /// strokes and shorter fills. 2 here: never, in any mood, as the first songs their owner heard had it.</summary>
    public double OrganHoldsFrom { get; init; } = 0.5;
    public double TomsThinFrom { get; init; } = 0.4;
    /// <summary>The highest note the answer's bells play.</summary>
    public int HighestBell { get; init; } = 127;
    public double Swing { get; init; } = 0.1;
    public double Room { get; init; } = 0.5;
    /// <summary>How much fuller (0-1) the first bars are than a thin start: without it some songs of the mood came down further where
    /// they go round again than nearly all of the games' do.</summary>
    public double FullStart { get; init; }
    /// <summary>How spooky a song is made (0 not, 1, 2): flat seconds and tritones over a held bass, a low hum, odd sounds that answer
    /// the tune, now and then one alone (<c>NewSongSpooky</c>).</summary>
    public int Spooky { get; init; }
    /// <summary>How much further back (dB) the hand drums and the cymbals stand than <see cref="Forward"/> puts them.</summary>
    public double HandsBack { get; init; }
    public double CymbalsBack { get; init; }
    /// <summary>How much of what one knows the games' songs by it has (<c>NewSongFeel</c>): 0 not, 1 a kit that keeps its groove and a
    /// bass riff, 2 also a short hook, short organ chords off the beat, a figure that comes back every bar and a lifted part.</summary>
    public int Feel { get; init; }
    /// <summary>How much further forward (dB) the kit stands, without the low and hand drums.</summary>
    public double KitForward { get; init; }

    /// <summary>How freely the hats play round their figure where a groove stays (0 = the same in every two bars).</summary>
    public double HatsFree { get; init; }
    /// <summary>How many different notes a bass riff has. Under 4.5 it also stays on the key note more and walks home by one note.</summary>
    public double RiffNotes { get; init; } = 4.5;
    /// <summary>Whether the tune is made from one bar's idea that comes back (<c>NewSongMelody</c>), and how many notes that idea has.</summary>
    public int Sing { get; init; }
    public double SingNotes { get; init; } = 5.2;
    /// <summary>How often the answer begins as the question did.</summary>
    public double SingAgain { get; init; } = 0.25;
    /// <summary>How much louder (dB) than usual the tune stands.</summary>
    public double TuneLevel { get; init; }

    private static readonly int[] Major = [0, 2, 4, 5, 7, 9, 11], Mixolydian = [0, 2, 4, 5, 7, 9, 10], Lydian = [0, 2, 4, 6, 7, 9, 11], Dorian = [0, 2, 3, 5, 7, 9, 10],
        Minor = [0, 2, 3, 5, 7, 8, 10], Phrygian = [0, 1, 3, 5, 7, 8, 10], Spanish = [0, 1, 4, 5, 7, 8, 10], Harmonic = [0, 2, 3, 5, 7, 8, 11];

    private const string Back = "....x.......x...", Half = "........x.......", BackPlus = "....x.......x..x", BackSkip = "....x..x....x...", Late = "....x.....x.....";

    public static NewSongStyle Of(NewSongMood mood) => mood switch
    {
        NewSongMood.Meadow => new([90, 95, 100, 105, 112, 117, 120], [Mixolydian, Major, Lydian],
            ["1 1 b7/1 4/1", "1 4 1 5sus4", "1 b7 4 1", "1add9 4add9 6m7 4", "1 2/1 4/1 1", "1 1 4/1 b7/1", "1sus2 4 1 b7"],
            ["4 4 1 1", "6m 4 6m 5sus4", "b7 4 b7 4", "6m7 2 4 5sus4", "4 1/3 2m7 5sus4"])
        {
            Kicks = ["x.....x.x.......", "x..x......x.....", "x.......x.x.....", "x.....x...x...x.", "x..x..x...x....."], Snares = [Back, Back, BackPlus, BackSkip, Late],
            Hats = [3, 3, 1, 2], Lead = [3, 3, 2], Figure = [3, 3], Pads = 0.55, Hands = 0.75, Toms = 0.4, Swing = 0.2, Organ = 0.8, Crunch = 0.4, Odd = [5, 2, 1], Forward = 1.5, Gentle = 0.5,
            Sing = 1,
        },
        NewSongMood.Castle => new([88, 90, 100, 105, 112, 120, 127], [Dorian, Minor, Mixolydian],
            ["1m b7 1m 4", "1m 5m b6 b7", "1m 4/1 1m b7/1", "1m b3 b7 4", "1 b7 4 1", "1m 1m b7/1 4/1"],
            ["b6 b7 1m 1m", "4 1m 4 b7", "b3 b7 4 1m", "b6 b3 b7 1m"])
        {
            Kicks = ["x.....x.x.......", "x.......x.......", "x..x....x..x....", "x.....x...x....."], Snares = [Back, Half, BackSkip, Back],
            Hats = [3, 2, 1, 2], Lead = [2, 4, 2], Figure = [2, 4], Pads = 0.7, Hands = 0.5, Toms = 0.6, Room = 0.65, Organ = 0.6, Crunch = 0.6, Odd = [3, 1, 3], Gentle = 0.35,
            Sing = 1,
        },
        NewSongMood.Desert => new([90, 95, 100, 107, 112, 120], [Spanish, Phrygian],
            ["1 1 b2/1 1", "1 b2 b7m 1", "1 1 b2,b7m 1", "1p 1p b2/1 1p", "1,b2 1 b2,b7m 1"],
            ["4m 1 4m b2", "b2 b2 1 1", "b7m b2 1 1", "b6 b2 1 1"])
        {
            Kicks = ["x..x......x.....", "x.....x...x.....", "x..x..x...x.x...", "x......x..x....."], Snares = [Late, Back, "......x.....x...", BackSkip],
            Hats = [2, 2, 2, 4], Lead = [1, 5, 2], Figure = [1, 4], Pads = 0.45, Hands = 0.95, Toms = 0.6, Room = 0.5, Organ = 0.45, Crunch = 0.55, Odd = [3, 2, 3], Forward = -0.5, Gentle = 0.25,
            Sing = 1,
        },
        NewSongMood.Ice => new([88, 90, 100, 107, 110, 120], [Lydian, Major],
            ["1add9 2/1 1add9 2/1", "1add9 6m7 4maj7 5sus4", "1 3m 4 1", "4maj7 1/3 2m7 5sus4", "1maj7 2/1 4/1 1maj7"],
            ["6m7 3m7 4maj7 4maj7", "4add9 5sus4 6m7 5sus4", "2m7 4maj7 1add9 1add9", "6m 2 6m 2"])
        {
            Kicks = ["x.......x.......", "x.....x.x.......", "x.......x.x....."], Snares = [Half, Back, Late],
            Hats = [2, 2, 2, 3], Lead = [5, 2, 2], Figure = [5, 2], Pads = 0.8, Hands = 0.45, Toms = 0.35, Room = 0.85, Organ = 0.45, Crunch = 0.35, Odd = [4, 4, 1], Forward = 1, Gentle = 0.55, HighestBell = 88,
            Sing = 1,
        },
        NewSongMood.Swamp => new([80, 88, 90, 95, 100, 112, 120], [Dorian, Harmonic, Minor],
            ["1m 1m 4 4", "1m7 4/1 1m7 5", "1m 1m b6 5", "1m b2/1 1m 5", "1m7 1m7 4 1m7"],
            ["4m 1m 4m 5", "b6 5 b6 5", "b3 4 b6 5", "4 4 1m7 1m7"])
        {
            Kicks = ["x..x......x.....", "x......x..x.....", "x.....x...x...x.", "x..x..x........."], Snares = [Back, Late, Half, "....x..x.x..x..."],
            Hats = [2, 2, 3, 3], Lead = [3, 3, 3], Figure = [3, 3], Pads = 0.6, Hands = 0.8, Toms = 0.7, Swing = 0.15, Room = 0.8, Organ = 0.8, Crunch = 0.5, Odd = [5, 1, 3], Forward = 3.5, Gentle = 0.45,
            Spooky = 1, HandsBack = 2.5, CymbalsBack = 2.5, Feel = 2, KitForward = 1.5,
            Sing = 1,
        },
        NewSongMood.Metal => new([90, 95, 100, 107, 117, 128], [Minor, Phrygian, Dorian],
            ["1p 1p b6p b7p", "1m 1m b6 b7", "1p b2p 1p b7p", "1p 1p b3p 4p", "1m b7/1 b6/1 1m"],
            ["4p 4p 1p 1p", "b6 b7 1m 1m", "b3p b2p 1p 1p", "b6 b6 b7 b7"])
        {
            Kicks = ["x..x..x...x.....", "x.x...x.x.x.....", "x.....x.x..x....", "x..x..x.x..x..x."], Snares = [Back, Back, BackPlus, "....x..x....x.x."],
            Hats = [3, 4, 1, 1], Lead = [1, 3, 4], Figure = [2, 4], Pads = 0.45, Hands = 0.35, Toms = 0.9, Room = 0.45, Organ = 0.5, Crunch = 0.95, Odd = [1, 3, 5], Forward = 2.5, Gentle = 0.1,
            Sing = 1,
        },
        NewSongMood.Dream => new([80, 88, 90, 100, 105, 127], [Lydian, Major, Mixolydian],
            ["1maj7 3m7 4maj7 4maj7", "1add9 b7add9 1add9 4add9", "6m7 4maj7 1add9 5sus4", "1maj7 1maj7 b6maj7 b7", "1add9 1add9 2/1 4maj7"],
            ["4maj7 4m 1add9 1add9", "2m7 3m7 4maj7 5sus4", "b6maj7 b7 1add9 1add9", "6m7 6m7 4maj7 4maj7"])
        {
            Kicks = ["x.......x.......", "x.....x.x.......", "x..x............", "x.........x....."], Snares = [Half, Late, Back],
            Hats = [2, 1, 2, 3], Lead = [4, 2, 3], Figure = [4, 3], Pads = 0.95, Hands = 0.5, Toms = 0.3, Room = 1, Organ = 0.65, Crunch = 0.25, Odd = [4, 3, 1], Forward = 1, Gentle = 0.7,
        },
        NewSongMood.Water => new([95, 100, 105, 110, 117, 120, 130], [Major, Mixolydian],
            ["1 4 5 4", "1 5 6m 4", "1 4,5 1 4,5", "1 b7 4 1", "1 2m7 4 1", "1 1 4 5sus4"],
            ["4 5 6m 6m", "2m7 5 2m7 5", "6m 4 1 5", "4 4 1 5"])
        {
            Kicks = ["x..x..x.x..x..x.", "x...x...x...x...", "x.....x.x.....x.", "x..x....x..x...."], Snares = [Back, "...x..x....x..x.", Late, BackSkip],
            Hats = [2, 2, 3, 4], Lead = [5, 2, 2], Figure = [4, 3], Pads = 0.5, Hands = 0.95, Toms = 0.45, Room = 0.5, Organ = 0.5, Crunch = 0.4, Odd = [5, 3, 1], Gentle = 0.5,
            FullStart = 0.5, Feel = 2, KitForward = 2.5, HandsBack = -2.5, HatsFree = 1, RiffNotes = 3,
            Sing = 1,
        },
        _ => new([120, 128, 130, 136, 140, 144, 150], [Mixolydian, Dorian, Major],
            ["1m b7 4 1m", "1 b7 4 4", "1m b3 4 b7", "1m 1m b6 b7", "1 1 b3 4", "1 4 b7 1"],
            ["4 4 b7 b7", "b6 b7 1m 1m", "4 b7 b3 b7", "b6 b3 b7 4"])
        {
            Kicks = ["x...x...x...x...", "x.....x.x.x.....", "x..x..x.x.....x.", "x...x..xx...x..."], Snares = [Back, Back, BackPlus],
            Hats = [2, 4, 3, 1], Lead = [2, 3, 4], Figure = [2, 4], Pads = 0.55, Hands = 0.55, Toms = 0.6, Swing = 0, Room = 0.4, Organ = 0.8, Crunch = 0.85, Odd = [2, 4, 3], Forward = 0.5,
            Sing = 1,
        },
    };
}
