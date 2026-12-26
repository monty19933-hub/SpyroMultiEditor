namespace Spyro.Editor.Core.Music.NewSongs;

/// <summary>A song's layers, as they are mixed.</summary>
public enum NewSongLayer { Kick, Snare, Hat, OpenHat, Shaker, Cymbal, Splash, Tom, Hands, Crunch, Odd, Bass, Riff, Figure, Second, Organ, Pad, Tune, Answer, Hum, Middle }

/// <summary>One sound in the score: when (in sixteenths from the song's start, already swung and humanised), which layer, which of
/// the layer's sounds, its pitch (semitones, 69 = 440 Hz; for drums how far it is tuned from its recording), how long it is held
/// (sixteenths), how hard (0-1) and where between left (-1) and right (1).</summary>
public sealed record NewSongEvent(double Step, NewSongLayer Layer, int Sound, double Pitch, double Steps, double Force, double Pan)
{
    /// <summary>The sound ends at its step instead of starting there; a cymbal is then played backwards.</summary>
    public bool Into { get; init; }
    /// <summary>How much further forward (dB) than its layer it stands: who opens a song alone.</summary>
    public double Forward { get; init; }
    /// <summary>A held note starts this much quieter (0-1) and grows.</summary>
    public double Swell { get; init; }
    /// <summary>A struck or plucked note rings on: how long (seconds) it takes to die once let go; it also falls away more slowly.</summary>
    public double Ring { get; init; }
}

/// <summary>A part of the song: its letter (I start, A and B the main parts, C another, K a breakdown), its first bar and length,
/// and how many times its letter came before.</summary>
public sealed record NewSongPart(char Letter, int Bar, int Bars, int Time);

/// <summary>A composed song, before any sound: its speed, key, parts, the sounds it is played with and every event.</summary>
public sealed record NewSongScore(NewSong Song, double Tempo, int Bars, int Key, IReadOnlyList<int> Scale, IReadOnlyList<NewSongPart> Parts,
    IReadOnlyDictionary<NewSongLayer, IReadOnlyList<NewSongHitPiece>> Kit, IReadOnlyDictionary<NewSongLayer, NewSongInstrument> Instruments,
    IReadOnlyList<NewSongEvent> Events, double Room)
{
    public const int StepsPerBar = 16;

    /// <summary>The chord under each half bar (for the checks and the tune).</summary>
    public required IReadOnlyList<NewSongChord> Chords { get; init; }

    /// <summary>How it opens, who plays and its tone.</summary>
    public NewSongWays Ways { get; init; } = NewSongWays.Plain;

    /// <summary>The settings it was made with, when they are not simply its mood's.</summary>
    internal NewSongStyle? Style { get; init; }

    /// <summary>The one-bar ideas its tune is made from (main part, middle part, third part), for the checks.</summary>
    internal IReadOnlyList<string> Ideas { get; init; } = [];

    /// <summary>What plays a note: its layer's instrument, or the middle part's for the tune's second voice.</summary>
    public NewSongInstrument InstrumentOf(NewSongEvent e) => Instruments[e.Layer == NewSongLayer.Tune && e.Sound == 1 ? NewSongLayer.Middle : e.Layer];

    /// <summary>Its length on the disc: whole sectors, so it loops where the console loops it.</summary>
    public int Sectors => (int)Math.Round(Bars * 240 / Tempo * XaAudio.SampleRate / XaAudio.FramesPerSector);
    public double Seconds => Sectors * (double)XaAudio.FramesPerSector / XaAudio.SampleRate;
}
