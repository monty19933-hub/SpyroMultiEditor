namespace Spyro.Editor.Core.Music.NewSongs;

/// <summary>Checks a composed song: that it is a new one (nothing of a source song is played over again) and that its notes agree.</summary>
public static class NewSongCheck
{
    /// <summary>The longest stretch of a source song one event may play (seconds): a single hit or note.</summary>
    public const double LongestPiece = 3;
    /// <summary>How many sounds in a row may keep their source's own timing before it counts as playing the source.</summary>
    public const int LongestRun = 2;

    /// <summary>What is wrong with the song, in words; nothing when it is fine.</summary>
    public static IReadOnlyList<string> Problems(NewSongScore score)
    {
        List<string> problems = [];
        double perStep = score.Seconds / (score.Bars * NewSongScore.StepsPerBar);
        if (Pieces(score, perStep).Any(p => p.Frames > LongestPiece * XaAudio.SampleRate)) problems.Add("A sound is longer than a single note.");
        if (LongestCopiedRun(score) > LongestRun) problems.Add("Sounds follow each other as they do in the song they come from.");
        if (score.Sectors is < 1 or > 2350) problems.Add("It is longer than a song place.");
        if (score.Events.Any(e => e.Step < 0 || e.Step >= score.Bars * NewSongScore.StepsPerBar || !double.IsFinite(e.Pitch) || e.Steps <= 0)) problems.Add("A note is outside the song.");
        if (Rub(score) > 0.02) problems.Add("Notes rub against each other.");
        return problems;
    }

    /// <summary>The most sounds in a row, of one source song, that are played with the source's own spacing (within 30 ms):
    /// 1 means no two are.</summary>
    public static int LongestCopiedRun(NewSongScore score)
    {
        double perStep = score.Seconds / (score.Bars * NewSongScore.StepsPerBar);
        int longest = 1;
        foreach (var song in Pieces(score, perStep).GroupBy(p => (p.Game, p.Song)))
        {
            var list = song.OrderBy(p => p.At).ToList();
            int[] run = new int[list.Count];
            for (int i = 0; i < list.Count; i++)
            {
                run[i] = 1;
                // Back over the last two seconds: does an earlier sound lie as far before this one as in the source?
                for (int j = i - 1; j >= 0 && list[i].At - list[j].At < 2; j--)
                {
                    double source = (list[i].Start - list[j].Start) / (double)XaAudio.SampleRate, here = list[i].At - list[j].At;
                    if (source > 0.05 && Math.Abs(source - here) < 0.03) run[i] = Math.Max(run[i], run[j] + 1);
                }
                longest = Math.Max(longest, run[i]);
            }
        }
        return longest;
    }

    /// <summary>The share of the song in which two notes a semitone apart (in any octave) sound together and one of them is not in the
    /// chord.</summary>
    public static double Rub(NewSongScore score) => Rubbing(score).Sum(r => r.Steps) / (score.Bars * NewSongScore.StepsPerBar);

    /// <summary>Every pair of notes that rubs, with how long.</summary>
    public static IEnumerable<(NewSongEvent A, NewSongEvent B, double Steps)> Rubbing(NewSongScore score)
    {
        var notes = score.Events.Where(e => e.Layer is NewSongLayer.Bass or NewSongLayer.Riff or NewSongLayer.Figure or NewSongLayer.Second or NewSongLayer.Organ or NewSongLayer.Pad or NewSongLayer.Tune or NewSongLayer.Answer or NewSongLayer.Hum).ToList();
        for (int i = 0; i < notes.Count; i++)
            for (int j = i + 1; j < notes.Count && notes[j].Step < notes[i].Step + notes[i].Steps; j++)
            {
                if (!Rubs(score, notes[i], notes[j])) continue;
                double together = Math.Min(notes[i].Step + notes[i].Steps, notes[j].Step + notes[j].Steps) - notes[j].Step;
                if (together > 1.2) yield return (notes[i], notes[j], together);
            }
    }

    internal static bool Rubs(NewSongScore score, NewSongEvent a, NewSongEvent b) => Rubs(score.Chords, score.Key, a, b);

    internal static bool Rubs(IReadOnlyList<NewSongChord> chords, int key, NewSongEvent a, NewSongEvent b)
    {
        int apart = (((int)Math.Round(a.Pitch) - (int)Math.Round(b.Pitch)) % 12 + 12) % 12;
        if (apart is not (1 or 11)) return false;
        var chord = chords[Math.Clamp((int)((Math.Max(a.Step, b.Step) + 0.4) / 8), 0, chords.Count - 1)];
        // (A bass that stays on its note while the chord moves belongs to it.)
        bool In(NewSongEvent e) => chord.Has((int)Math.Round(e.Pitch) - key) || (((int)Math.Round(e.Pitch) - key - chord.Bass) % 12 + 12) % 12 == 0;
        return !In(a) || !In(b);
    }

    private static IEnumerable<(NewSongGame Game, int Song, int Start, int Frames, double At)> Pieces(NewSongScore score, double perStep)
    {
        foreach (var e in score.Events)
            if (score.Kit.TryGetValue(e.Layer, out var hits))
            {
                if (hits.Count == 0) continue;
                var h = hits[e.Sound % hits.Count];
                // (One that is played into its step starts before it; backwards it follows nothing.)
                if (e.Into && h.Role != NewSongRole.Rise) continue;
                yield return (h.Game, h.Song, h.Start, h.Frames, e.Step * perStep - (e.Into ? h.Frames / (double)XaAudio.SampleRate : 0));
            }
            else
            {
                var i = score.InstrumentOf(e);
                var n = i.Notes[NewSongRenderer.NoteFor(i, e.Pitch)];
                // (What sounds of a held note's recording is its start and one loop, whatever its table length.)
                yield return (i.Game, i.Song, n.Start, n.Frames, e.Step * perStep);
            }
    }
}
