namespace Spyro.Editor.Core.Music.NewSongs;

/// <summary>A song in sound: <paramref name="Round"/> is one time through as a circle (its end runs into its start), 16-bit stereo at
/// 37.8 kHz, and <paramref name="Opening"/> its first <see cref="NewSongEnding.OpeningSectors"/> sectors as they sound when nothing
/// came before: without what still rings from the last bar.</summary>
public sealed record NewSongTake(short[] Round, short[] Opening);

/// <summary>How a brand-new song begins and ends on the disc. The console can't join a song's end to its start: the drive goes back
/// for it, which leaves about half a second of silence, whatever was playing. The games' own songs are made for that: of their 106
/// level songs none stops while it is loud, nearly all fade away over their last ten seconds (measured: 4 dB down nine seconds
/// before the end, 12 dB five seconds before, 27 dB one and a half before, 33 dB at the end). So a brand-new song goes round as often as its place on
/// the disc allows, each time running into the next, ends with a part of its tune and fades like theirs.</summary>
public static class NewSongEnding
{
    /// <summary>How long the fade is; it begins at the bar line nearest to that.</summary>
    public const double FadeSeconds = 10.5;
    /// <summary>How many times through a song is written at most.</summary>
    public const int MostTimes = 3;
    /// <summary>The opening's length: long enough for the last bar's echoes to be gone (8 seconds).</summary>
    public const int OpeningSectors = 150;
    /// <summary>The fade's shape, fitted to the middle of the games' songs: how far down (dB) it ends, how late it falls, and how long
    /// (seconds) the last of it takes to nothing. (They stop there: a fade to nothing would make the silence longer than theirs.)</summary>
    private const double Lowest = 33, Late = 1.6, Closes = 0.05;

    /// <summary>How many bars play until the song's end where there is room for <paramref name="room"/> sectors: at least once
    /// through; then as far into another time through as it goes, to the end of a main part (never in its start or its breakdown).</summary>
    public static int Bars(NewSongScore score, int room)
    {
        int most = score.Bars;
        for (int time = 1; time < MostTimes; time++)
            foreach (var part in score.Parts)
            {
                int end = time * score.Bars + part.Bar + part.Bars;
                if (end > most && (part.Letter is 'A' or 'B' or 'C' || part.Bar + part.Bars == score.Bars) && SectorsOf(score, end) <= room) most = end;
            }
        return most;
    }

    /// <summary>How many sectors that is.</summary>
    public static int Sectors(NewSongScore score, int room) => SectorsOf(score, Bars(score, room));

    internal static int SectorsOf(NewSongScore score, int bars) => (int)((long)bars * score.Sectors / score.Bars);

    /// <summary>Where the fade begins (a frame, from the song's start) when <paramref name="bars"/> bars play.</summary>
    internal static int FadeFrom(NewSongScore score, int bars)
    {
        double bar = score.Sectors * (double)XaAudio.FramesPerSector / score.Bars;
        return (int)((bars - Math.Clamp(Math.Round(FadeSeconds * XaAudio.SampleRate / bar), 1, score.Bars)) * bar);
    }

    /// <summary>The song as it is heard from its beginning to its end, <paramref name="bars"/> bars long: 16-bit stereo at 37.8 kHz.</summary>
    public static short[] Play(NewSongScore score, NewSongTake take, int bars)
    {
        short[] sound = new short[2 * SectorsOf(score, bars) * XaAudio.FramesPerSector];
        for (int at = 0; at < sound.Length; at += take.Round.Length) take.Round.AsSpan(0, Math.Min(take.Round.Length, sound.Length - at)).CopyTo(sound.AsSpan(at));
        take.Opening.CopyTo(sound, 0);
        int from = FadeFrom(score, bars), last = sound.Length / 2;
        for (int i = from; i < last; i++)
        {
            double gain = Math.Pow(10, -Lowest / 20 * Math.Pow((i - from) / (double)(last - from), Late)) * Math.Min(1, (last - 1 - i) / (Closes * XaAudio.SampleRate));
            sound[2 * i] = (short)(sound[2 * i] * gain); sound[2 * i + 1] = (short)(sound[2 * i + 1] * gain);
        }
        return sound;
    }

    /// <summary>The same as the games stream it: 2,304 bytes of XA sound a sector. Between the opening and the fade it is the
    /// circle's own sectors, over and over.</summary>
    public static byte[][] Xa(NewSongScore score, NewSongTake take, int bars)
    {
        var (round, ends) = NewSongMaker.Encode(take.Round);
        short[] sound = Play(score, take, bars);
        byte[][] result = new byte[sound.Length / Stereo][];
        for (int i = 0; i < result.Length; i++) result[i] = round[i % round.Length];
        Again(0, take.Opening.Length / Stereo, default, default);
        int fade = FadeFrom(score, bars) / XaAudio.FramesPerSector;
        Again(fade, result.Length, ends[(fade - 1) % round.Length].Left, ends[(fade - 1) % round.Length].Right);
        return result;

        void Again(int from, int to, XaAudio.ChannelState left, XaAudio.ChannelState right)
        {
            for (int i = from; i < to; i++) XaAudio.EncodeSector(sound.AsSpan(i * Stereo, Stereo), ref left, ref right, result[i] = new byte[XaAudio.SectorDataBytes]);
        }
    }

    private const int Stereo = 2 * XaAudio.FramesPerSector;
}
