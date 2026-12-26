namespace Spyro.Editor.Core.Music.NewSongs;

/// <summary>A tune one can sing after hearing it once. Measured against 117 of the games' own songs, what our tunes lacked was not
/// loudness and not time: it was a small idea that comes back inside the phrase, notes that walk, and an end to come to rest on. So a
/// tune is made here from one bar's idea: four bars ask (the idea, again or moved, up to a high point, a rest), four answer and come
/// home. The middle part has an idea and an instrument of its own.</summary>
public static partial class NewSongComposer
{
    private sealed partial class Writer
    {
        /// <summary>Half bars an idea's rhythm is put together from, and the few notes a phrase comes to rest with.</summary>
        private static readonly string[] Halves = ["x.x.x...", "x..x..x.", "x...x.x.", "x.x...x.", "x.....x.", "..x.x.x.", "x..x.x..", "x..x....", "x...x...", "x.x.x.x.", "x.......", "x.xx..x.", "..x...x."];
        private static readonly string[] Rests = ["x...x...", "x.x.x...", "x..x..x.", "x.......", "x.x...x.", "x..x...."];

        /// <summary>What four bars do: the idea (m), its short reply (k) with a breath after it, the idea with another end (v), its start
        /// twice (f), a rest that asks (r) or comes home (h), each with how far it is moved along the scale. The games' tunes come back
        /// after two bars more than after one, and least of all exactly after four.</summary>
        private static readonly string[] Asking = ["m+0 k+0 m+0 r+1", "m+0 k+1 m+0 r+2", "m+0 k+0 m+2 r+1", "m+0 m+0 k+1 r+1", "m+0 m+1 k+2 r+1", "m+0 k-1 m+0 r+1", "m+0 m+0 m+0 r+1"];
        private static readonly string[] Answering = ["m+2 k+1 m+2 h+0", "m+1 k+1 m+0 h+0", "k+2 m+1 k+2 h+0", "m+2 m+1 k+1 h+0", "v+1 k+0 v+1 h+0", "m+2 m+2 k+1 h+0", "m-1 k+0 m-1 h+0"];

        private enum Role { Plain, Rest, Home, Lead }

        /// <summary>One note of a tune: its step in the phrase, how far it is from the phrase's first in scale steps, what it is there
        /// for, and the earlier note it repeats (-1: none).</summary>
        private readonly record struct Sung(int Step, int Path, Role Role, int Again);

        /// <summary>One bar's idea of about <paramref name="notes"/> notes: mostly steps, one skip, no more than a fifth wide, ending
        /// near where it began so it can come round again.</summary>
        private static Idea Small(NewSongDice dice, double notes, string? unlike)
        {
            string rhythm = "";
            double most = double.MinValue;
            for (int t = 0; t < 24; t++)
            {
                string both = dice.Pick(Halves) + dice.Pick(Halves);
                int n = both.Count(c => c == 'x');
                double score = -1.5 * Math.Abs(n - notes) + dice.Unit() * 1.5 - (both[0] == 'x' ? 0 : 1) - (both[..8] == both[8..] ? 0.7 : 0) + (both[14] == 'x' ? 0.8 : 0);
                if (unlike != null) score -= 2.5 * Enumerable.Range(0, Bar).Count(s => both[s] == 'x' && unlike[s] == 'x') / Math.Max(1.0, n);
                if (score > most) (most, rhythm) = (score, both);
            }
            int[] steps = [.. Enumerable.Range(0, Bar).Where(s => rhythm[s] == 'x')], best = new int[steps.Length];
            most = double.MinValue;
            for (int t = 0; t < 60; t++)
            {
                int[] path = new int[steps.Length];
                int way = dice.Chance(0.5) ? 1 : -1, turns = 0, same = 0, skips = 0;
                for (int i = 1; i < path.Length; i++)
                {
                    int size = dice.Weighted(1.4, 5, 2.6, 0.5);
                    if (size == 0) same++; else if (dice.Chance(0.5)) { way = -way; if (i > 1) turns++; }
                    if (size > 1) skips++;
                    path[i] = path[i - 1] + way * size;
                }
                int range = path.Max() - path.Min(), kinds = path.Distinct().Count();
                double score = -Math.Abs(range - 3.5) - Math.Max(0, 3 - kinds) * 1.5 - Math.Max(0, same - 1) - Math.Max(0, skips - 2) * 0.8 - (turns == 0 ? 1.5 : Math.Max(0, turns - 3) * 0.7) - 0.4 * Math.Max(0, Math.Abs(path[^1]) - 1) + dice.Unit() * 1.5;
                if (score > most) (most, best) = (score, path);
            }
            return new(steps, best, [.. steps.Select((s, i) => (i + 1 < steps.Length ? steps[i + 1] : Bar) - (double)s)]);
        }

        /// <summary>The idea's short reply: a few notes going the other way from where it ended, then a breath.</summary>
        private static Idea Reply(NewSongDice dice, Idea idea, double notes)
        {
            string rest = dice.Pick(Rests.Where(r => r.Count(c => c == 'x') is > 1 and var n && n <= Math.Max(2, notes / 2 + 0.6)).ToList());
            int[] steps = [.. Enumerable.Range(0, rest.Length).Where(s => rest[s] == 'x')];
            int way = idea.Path[^1] > idea.Path[0] ? -1 : idea.Path[^1] < idea.Path[0] ? 1 : dice.Chance(0.5) ? 1 : -1, from = idea.Path[^1] + way;
            int[] path = [.. steps.Select((_, i) => from + way * i)];
            if (path.Length > 2 && dice.Chance(0.4)) path[^1] = path[^2] - way;
            return new(steps, path, [.. steps.Select((s, i) => (i + 1 < steps.Length ? steps[i + 1] : Bar) - (double)s)]);
        }

        /// <summary>Four bars of a tune after a plan, joined to <paramref name="line"/>.</summary>
        private static void Say(List<Sung> line, NewSongDice dice, string plan, Idea idea, Idea reply, int first, double notes, int down, int next, bool leads)
        {
            // In some phrases the second bar takes a breath: its last notes are left out and the one before is held.
            bool breath = dice.Chance(0.4);
            string turn = dice.Pick(Halves.Where(h => Math.Abs(h.Count(c => c == 'x') - notes / 2) < 1.1).ToList());
            string[] bars4 = plan.Split(' ');
            Dictionary<string, int> known = [];
            for (int b = 0; b < bars4.Length; b++)
            {
                char what = bars4[b][0];
                int up = int.Parse(bars4[b][1..], System.Globalization.CultureInfo.InvariantCulture) + down, from = (first + b) * Bar, start = line.Count, half = idea.Steps.Count(s => s < Bar / 2);
                if (what == 'f' && (half < 2 || notes < 4.6)) what = 'v';
                if (what == 'v' && half == 0) what = 'm';
                if (what is 'r' or 'h')
                {
                    string rest = dice.Pick(Rests.Where(r => r.Count(c => c == 'x') <= Math.Max(1.6, notes / 2 + 0.6)).ToList());
                    int[] at = [.. Enumerable.Range(0, rest.Length).Where(s => rest[s] == 'x')];
                    int way = dice.Chance(what == 'h' ? 0.75 : 0.5) ? 1 : -1;
                    for (int i = 0; i < at.Length; i++) line.Add(new(from + at[i], up + way * (at.Length - 1 - i), i == at.Length - 1 ? what == 'h' ? Role.Home : Role.Rest : Role.Plain, -1));
                    // One or two notes lead into the next phrase.
                    if (!leads && b == bars4.Length - 1 || !dice.Chance(notes < 4.6 ? 0.4 : 0.85)) continue;
                    int under = dice.Chance(0.65) ? -1 : 1;
                    if (notes >= 4.6 && dice.Chance(0.6)) line.Add(new(from + 12, next + 2 * under, Role.Lead, -1));
                    line.Add(new(from + 14, next + under, Role.Lead, -1));
                    continue;
                }
                var said = what == 'k' ? reply : idea;
                for (int i = 0; i < said.Steps.Length; i++)
                {
                    int path = said.Path[i], step = said.Steps[i];
                    if (what == 'v' && i >= half && half > 0) break;
                    if (what == 'f' && i >= half) { if (i - half >= half) break; (path, step) = (idea.Path[i - half] + 1, idea.Steps[i - half] + Bar / 2); }
                    line.Add(new(from + step, up + path, Role.Plain, known.TryGetValue(bars4[b], out int same) ? same + i : -1));
                }
                // (Its other end: another rhythm, and it goes the other way.)
                if (what == 'v' && half > 0)
                {
                    int k = 0, way = idea.Path[^1] >= idea.Path[half - 1] ? -1 : 1;
                    if (!known.TryGetValue(bars4[b], out int earlier)) earlier = -1;
                    for (int s = 0; s < Bar / 2; s++) if (turn[s] == 'x') { line.Add(new(from + Bar / 2 + s, up + idea.Path[half - 1] + way * (k % 3 + 1) - (k >= 3 ? way : 0), Role.Plain, earlier < 0 ? -1 : earlier + half + k)); k++; }
                }
                known.TryAdd(bars4[b], start);
                if (b != 1 || !breath || what == 'k') continue;
                while (line.Count - start > 2 && line[^1].Step >= from + 9) line.RemoveAt(line.Count - 1);
                if (known[bars4[b]] == start) known.Remove(bars4[b]);
            }
        }

        private IReadOnlyList<string> _ideas = [];

        /// <summary>An idea in letters: where in the bar each note starts and how far it is from the first.</summary>
        private static string Name(Idea idea) => string.Join(' ', idea.Steps.Select((s, i) => $"{s}{idea.Path[i] - idea.Path[0]:+0;-0;+0}"));

        /// <summary>The whole tune: every part's phrases, sung by the tune's instrument, the middle part's by another.</summary>
        private void Sing(NewSongDice dice)
        {
            double notes = style.SingNotes;
            string Rhythm(Idea i) => string.Concat(Enumerable.Range(0, Bar).Select(s => i.Steps.Contains(s) ? 'x' : '.'));
            var a = Small(dice, notes, null);
            var b = Small(dice, dice.Chance(0.55) ? Math.Max(2.6, notes - 1.8) : notes, Rhythm(a));
            var c = Small(dice, Math.Max(3, notes - 0.8), Rhythm(b));
            _ideas = [Name(a), Name(b), Name(c)];
            Idea ka = Reply(dice, a, notes), kb = Reply(dice, b, notes), kc = Reply(dice, c, notes);
            string Again(string answer, string ask) => dice.Chance(style.SingAgain) ? ask[..8] + answer[8..] : answer;
            string askA = dice.Pick(Asking), askB = dice.Pick(Asking), answerA = Again(dice.Pick(Answering), askA), answerB = Again(dice.Pick(Answering), askB), later = dice.Chance(0.4) ? Again(dice.Pick(Answering), askA) : answerA;
            double centre = Centre(NewSongLayer.Tune, 74), other = Centre(NewSongLayer.Middle, dice.Chance(0.5) ? 77 : 71), high = Centre(NewSongLayer.Answer, 82);
            int rungA = dice.Weighted(5, 2, 3), rungB = dice.Weighted(3, 4, 3), low = style.Spooky > 0 ? -2 : 0;
            bool echo = style.Room > 0.8 && dice.Chance(0.4);                      // (in a wide room the tune has an echo, as before)
            int seedA = dice.Below(1 << 20), seedB = dice.Below(1 << 20), seedC = dice.Below(1 << 20);
            for (int p = 0; p < parts.Count; p++)
            {
                var part = parts[p];
                char then = parts[(p + 1) % parts.Count].Letter;
                bool leads = then is 'A' or 'B' or 'C';
                if (part.Letter is 'I' or 'K')
                {
                    // The bells hint at the tune in a breakdown, or open the song with it.
                    bool opens = part.Letter == 'I' && ways.Opening == NewSongOpening.Bells;
                    for (int bar2 = 0; (part.Letter == 'K' || opens) && bar2 + 2 <= part.Bars; bar2 += 2) Play(a, part.Bar + bar2, NewSongLayer.Answer, high, rungA, opens ? 0.8 : 0.6, opens ? 0 : 0.35, 99, 0);
                    continue;
                }
                List<Sung> line = [];
                // (A part's rests are the same every time it comes.)
                var rests = new NewSongDice((ulong)(part.Letter switch { 'A' => seedA, 'B' => seedB, _ => seedC }));
                if (part.Letter == 'C')
                {
                    for (int q = 0; q + 4 <= part.Bars; q += 4) Say(line, rests, q + 4 < part.Bars ? "m+0 k+0 m+1 r+1" : "m+0 m+1 k+2 h+0", c, kc, q, notes, 0, 0, leads || q + 4 < part.Bars);
                    Sound(line, part, 1, other, rungB, 0.88, high);
                    continue;
                }
                bool main = part.Letter == 'A';
                var idea = main ? a : b;
                string ask = main ? askA : askB, answer = main ? part.Time % 2 == 1 ? later : answerA : answerB;
                for (int q = 0; q + 4 <= part.Bars; q += 4)
                {
                    bool last = q + 4 >= part.Bars;
                    int next = last ? 0 : int.Parse(answer[1..3], System.Globalization.CultureInfo.InvariantCulture) + low;
                    Say(line, rests, last ? answer : ask, idea, main ? ka : kb, q, notes, last && part.Bars > 4 ? low : 0, next, leads || !last);
                }
                Sound(line, part, main ? 0 : 1, main ? centre : other, main ? rungA : rungB, main ? 0.92 : 0.88, high);
            }
            if (echo)
                foreach (var e in _events.Where(e => e.Layer == NewSongLayer.Tune).ToList())
                    if (e.Step + 3 < bars * Bar && ChordAt(e.Step + 3).Has((int)e.Pitch - key)
                        && !_events.Any(o => o.Layer == NewSongLayer.Tune && o.Step < e.Step + 3 + e.Steps && e.Step + 3 < o.Step + o.Steps && Math.Abs(o.Pitch - e.Pitch) is 1 or 2 or 11 or 13)) Add(e.Step + 3, NewSongLayer.Tune, e.Sound, e.Pitch, e.Steps * 0.7, e.Force * 0.3, -0.5);
        }

        /// <summary>Plays a part's tune: the notes, an octave above them softly the later times, and bells in the gaps where it rests.</summary>
        private void Sound(List<Sung> line, NewSongPart part, int voice, double middle, int rung, double force, double high)
        {
            int[] path = Through(line, part, _instruments[voice == 1 ? NewSongLayer.Middle : NewSongLayer.Tune], middle, rung);
            for (int i = 0; i < path.Length; i++)
            {
                double step = part.Bar * Bar + line[i].Step, length = (i + 1 < path.Length ? line[i + 1].Step : part.Bars * Bar) - line[i].Step;
                double hard = line[i].Role is Role.Lead ? 0.8 : line[i].Step % 8 == 0 || length >= 3 ? 1 : 0.86;
                Add(step, NewSongLayer.Tune, voice, path[i], Math.Min(length, 8) * 0.92, force * hard, 0.1);
                if (part.Time > 0 && Busy > 0 && path[i] + 12 <= style.HighestBell) Add(step, NewSongLayer.Answer, 0, path[i] + 12, Math.Min(length, 6) * 0.92, 0.36, -0.3);
                if (line[i].Role is not (Role.Rest or Role.Home) || length < 6) continue;
                if (style.Spooky > 0) { if (line[i].Role == Role.Rest) Toll(part.Bar + line[i].Step / Bar, high); continue; }
                if (part.Time == 0 && Busy == 0) continue;
                for (int k = 0, at = line[i].Step + 4; k < 3 && at < line[i].Step + length - 1; k++, at += 2)
                {
                    double bell = Ladder(ChordAt(part.Bar * Bar + at), high - 5, 4)[(k * 2 + line[i].Step / Bar) % 4];
                    Add(part.Bar * Bar + at, NewSongLayer.Answer, 0, bell > style.HighestBell ? bell - 12 : bell, 2, 0.5 + 0.04 * k, -0.4);
                }
            }
        }

        /// <summary>Of all ways through the scale over the part's chords the one nearest the tune's own shape: what is held is in the
        /// chord, what repeats is the same again, a question rests beside the key note and the answer on it.</summary>
        private int[] Through(List<Sung> line, NewSongPart part, NewSongInstrument instrument, double middle, int rung)
        {
            var (low, high) = Range(instrument);
            low = Math.Max(low, middle - 10); high = Math.Min(high, middle + 11);
            int n = line.Count;
            int[] path = [];
            for (int round = 0; round < 2; round++)
            {
                int[][] choices = new int[n][], before = new int[n][];
                double[][] costs = new double[n][];
                for (int i = 0; i < n; i++)
                {
                    int step = part.Bar * Bar + line[i].Step, hold = (i + 1 < n ? line[i + 1].Step : part.Bars * Bar) - line[i].Step;
                    var chord = ChordAt(step);
                    int[] over = ScaleOver(chord);
                    choices[i] = [.. Enumerable.Range((int)Math.Ceiling(low), Math.Max(1, (int)Math.Floor(high) - (int)Math.Ceiling(low) + 1)).Where(p => over.Contains(((p - key) % 12 + 12) % 12))];
                    costs[i] = new double[choices[i].Length];
                    before[i] = new int[choices[i].Length];
                    double wanted = i == 0 ? Ladder(chord, middle - 4, 3)[rung] : 0;
                    for (int c = 0; c < choices[i].Length; c++)
                    {
                        int p = choices[i][c];
                        bool inside = chord.Has(p - key);
                        double own = 0.04 * Math.Abs(p - middle);
                        if (!inside)
                        {
                            own += hold >= 4 ? 4 : hold == 3 ? 1.6 : line[i].Step % 8 == 0 ? 1.6 : 0;
                            if (chord.Has(p - 1 - key)) own += hold >= 3 || line[i].Step % 8 == 0 ? 3 : 0.8;        // a semitone over a note of the chord rubs
                            if (chord.Has(p + 1 - key) && hold >= 3) own += 3;                                      // so does one under it that rings on
                        }
                        bool root = ((p - key - chord.Root) % 12 + 12) % 12 == 0;
                        if (line[i].Role == Role.Rest) own += !inside ? 6 : root ? 1.5 : 0;
                        if (line[i].Role == Role.Home) own += root ? 0 : inside ? 3 : 8;
                        if (round > 0 && line[i].Again >= 0 && p != path[line[i].Again]) own += 3.6;
                        if (i == 0) { costs[i][c] = own + 0.5 * Math.Abs(p - wanted); continue; }
                        double best = double.MaxValue;
                        for (int q = 0; q < choices[i - 1].Length; q++)
                        {
                            int move = p - choices[i - 1][q], shape = line[i].Path - line[i - 1].Path, size = Math.Abs(move);
                            double cost = costs[i - 1][q] + 0.6 * Math.Abs(move - 1.72 * shape) + (Math.Sign(move) != Math.Sign(shape) ? 1.2 : 0);
                            if (size == 6 && style.Spooky > 0) cost += 0.4 * (1 - style.Spooky); else if (size is 6 or 10 or 11 || size > 12) cost += 2.5; else if (size > 7) cost += 1; else if (size > 5) cost += 0.5;
                            if (!inside && size > 2) cost += 1;                              // a passing note is reached by a step
                            if (cost < best) { best = cost; before[i][c] = q; }
                        }
                        costs[i][c] = best + own;
                    }
                }
                path = new int[n];
                int at = Array.IndexOf(costs[^1], costs[^1].Min());
                for (int i = n - 1; i >= 0; i--) { path[i] = choices[i][at]; at = before[i][at]; }
            }
            return path;
        }
    }
}
