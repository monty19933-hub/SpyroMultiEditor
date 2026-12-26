using System.Collections.Concurrent;
using System.Numerics;

namespace Spyro.Editor.Core.Music.NewSongs;

/// <summary>What a listener tells two songs apart by, read from a song's score (no disc needed).</summary>
public sealed record NewSongTraits(NewSongMood Mood, double Tempo, NewSongKind Lead, NewSongInstrument LeadSound, NewSongWays Ways, int Kick, int Snare, bool Major, string Form)
{
    /// <summary>Slow, walking, quick or driving: two songs of one of these feel equally fast.</summary>
    public int TempoBand => Tempo < 98 ? 0 : Tempo < 114 ? 1 : Tempo < 125 ? 2 : 3;

    private static readonly ConcurrentDictionary<int, NewSongTraits> Known = new();

    public static NewSongTraits Of(NewSong song)
    {
        if (Known.TryGetValue(song.TrackId, out var known)) return known;
        var traits = Of(NewSongComposer.Compose(song));
        if (Known.Count > 20_000) Known.Clear();
        return Known[song.TrackId] = traits;
    }

    internal static NewSongTraits Of(NewSongScore score)
    {
        var main = score.Parts.First(p => p.Letter == 'A');
        int Beat(NewSongLayer layer)
        {
            int beat = 0;
            foreach (var e in score.Events)
                if (e.Layer == layer && e.Force >= 0.55 && (int)(e.Step + 0.4) / NewSongScore.StepsPerBar == main.Bar + 1) beat |= 1 << (int)(e.Step + 0.4) % NewSongScore.StepsPerBar;
            return beat;
        }
        var lead = score.Instruments[NewSongLayer.Tune];
        return new(score.Song.Mood, score.Tempo, lead.Kind, lead, score.Ways, Beat(NewSongLayer.Kick), Beat(NewSongLayer.Snare), score.Scale.Contains(4), string.Join(' ', score.Parts.Select(p => p.Letter)));
    }

    /// <summary>How alike two songs are: 0 nothing in common, 1 the same in all of it.</summary>
    public double Alike(NewSongTraits other)
    {
        static double Same(int a, int b) => (a | b) == 0 ? 0.5 : BitOperations.PopCount((uint)(a & b)) / (double)BitOperations.PopCount((uint)(a | b));
        double tone = Math.Sqrt(Math.Pow(Ways.Dark - other.Ways.Dark, 2) + Math.Pow(Ways.Low - other.Ways.Low, 2));
        double alike = (Mood == other.Mood ? 2 : 0) + 1.5 * Math.Max(0, 1 - Math.Abs(Tempo - other.Tempo) / 20) + (Lead == other.Lead ? 1 : 0) + (LeadSound == other.LeadSound ? 1 : 0)
            + (Ways.Opening == other.Ways.Opening ? 1.5 : 0) + (Ways.Band == other.Ways.Band ? 1 : 0) + 0.75 * (Same(Kick, other.Kick) + Same(Snare, other.Snare))
            + (Major == other.Major ? 0.5 : 0) + (Form == other.Form ? 0.5 : 0) + 1.5 * Math.Max(0, 1 - tone / 1.5);
        return alike / 12;
    }

    /// <summary>Whether two songs are too much alike for two levels of one homeworld: one mood, one kind of lead, equally fast.</summary>
    public bool Clashes(NewSongTraits other) => Mood == other.Mood && Lead == other.Lead && TempoBand == other.TempoBand;
}

/// <summary>Another level's song, and whether that level is in the same homeworld.</summary>
public sealed record NewSongNeighbour(NewSong Song, bool Near);
