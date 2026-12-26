namespace Spyro.Editor.Core.Music.NewSongs;

/// <summary>What one knows a song of these games by. Measured in their own swamp, night, harbour and water songs against ours: the
/// bass plays a riff of four to six different notes that comes round every two bars (ours stood on the key note); the kit plays one
/// groove and stays with it, a clear snare on the second and fourth beat, the same small figure on the hats in every bar (ours
/// moved its accents all the time); short tunes and figures come back after one bar or two (ours after four); and short organ
/// chords fall off the beat. At <see cref="NewSongStyle.Feel"/> 1 a song gets the groove and the riff, at 2 the rest as well.
/// Every riff, groove and tune is thrown from the song's own dice.</summary>
public static partial class NewSongComposer
{
    /// <summary>A bass riff's first and second bar: x a note, - it is held, . a rest.</summary>
    private static readonly string[] RiffStarts =
        ["x-.x--x-..x-x-..", "x--x--x-..x.x-..", "x.x-..x-x.x-..x-", "x---..x-..x-x-x-", "x-..x-x-.x--x-..", "x.x-..x-.x-.x.x-", "x--.x-.x--x-..x.", "x-x-..xx-.x-..x-", "x-..x.x-x-..x-..", "x--x-.x---..x-x-"];
    private static readonly string[] RiffTurns =
        ["x-.x--x-..x-x-x-", "x--x--x-x-..x-x-", "x.x-..x-..x-x-x-", "x-..x-x-..x-x-x-", "x---..x-x-x-..x-", "x-.xx-.x-.x-x-..", "x--x-.x-.x--x-x-", "x-x-x-..x-..x-x-"];

    /// <summary>A hook: one bar, over before the bar is, so there is room for what answers it.</summary>
    private static readonly string[] HookRhythms =
        ["x.xx..x.........", "x..x..x.x.......", "x.x.x..x........", "x..xx.x.........", "xx.x..x...x.....", "x.x...xx.x......", "..xx.x.x..x.....", "x..x.x..x.x.....", "x.xx.x..x.......", "..x.x.x..x......"];
    private static readonly string[] HookAnswers =
        ["..x.x.x.x.......", "x.x.x.x...x.....", "....x.x.x...x...", "x.xx.x.x..x.....", "x...x.x.x.......", "..x..x..x...x..."];

    /// <summary>Short organ chords off the beat, the same in every bar.</summary>
    private static readonly string[] Skanks =
        ["..x...x...x...x.", "..x...x...x...x.", "....x.x.....x.x.", "..x..x....x..x..", "..x...x...x..xx.", "...x..x....x..x.", "..x...xx..x...x."];

    private sealed partial class Writer
    {
        // ---------------------------------------------------------------------------------------------- the bass's riff

        /// <summary>Two bars: when the bass plays, and how many steps of the scale over the chord's bass note each note lies.</summary>
        private sealed record BassRiff(string[] Rhythm, int[][] Steps)
        {
            public static List<int> Notes(string rhythm) => [.. Enumerable.Range(0, rhythm.Length).Where(s => rhythm[s] == 'x')];
        }

        private BassRiff _riffA = null!, _riffB = null!;
        private NewSongDice? _hatHand;

        /// <summary>Draws many riffs and keeps the one that is easiest to hum: about five different notes over most of an octave, the
        /// second bar begins like the first, a leap is answered by a step back, and the last note leads round to the first.</summary>
        private static BassRiff ThinkRiff(NewSongDice dice, bool dark, string? unlike, double notes)
        {
            string first = dice.Pick(RiffStarts);
            if (first == unlike) first = RiffStarts[(Array.IndexOf(RiffStarts, first) + 1) % RiffStarts.Length];
            string turn = dice.Pick(RiffTurns), second = dice.Chance(0.6) ? first[..8] + turn[8..] : turn;
            int[] ladder = dark ? [-3, -1, 0, 2, 3, 4, 6, 7] : [-3, -2, 0, 1, 2, 4, 5, 7];
            List<int> one = BassRiff.Notes(first), two = BassRiff.Notes(second);
            int n = one.Count + two.Count, same = 0;
            while (same < Math.Min(one.Count, two.Count) && one[same] == two[same] && one[same] < 8) same++;
            int[] best = [];
            double most = double.MinValue;
            for (int t = 0; t < 60; t++)
            {
                int[] rung = new int[n];
                rung[0] = 2;
                int leap = 0, leaps = 0, turns = 0;
                for (int i = 1; i < n; i++)
                {
                    int back = i - one.Count, move = dice.Weighted(1.1, 4, 2.2, 1.1, 0.7) * (dice.Chance(0.5) ? 1 : -1);
                    if (back == 0 || back > 0 && back < same) { rung[i] = back == 0 ? 2 : rung[back]; leap = 0; continue; }
                    if (Math.Abs(leap) > 2) move = -Math.Sign(leap);
                    if (rung[i - 1] + move is < 0 || rung[i - 1] + move >= ladder.Length) move = -move;
                    rung[i] = Math.Clamp(rung[i - 1] + move, 0, ladder.Length - 1);
                    if (move * leap < 0) turns++;
                    if (Math.Abs(move) > 1) leaps++;
                    leap = move;
                }
                int[] steps = [.. rung.Select(r => ladder[r])];
                int kinds = notes < 4.5 ? steps.Select(s => (s + 7) % 7).Distinct().Count() : steps.Distinct().Count(), range = steps.Max() - steps.Min(), still = Enumerable.Range(1, n - 1).Count(i => steps[i] == steps[i - 1]), home = steps.Count(s => s is 0 or 7);
                double score = (notes < 4.5 ? -2.2 : -0.9) * Math.Abs(kinds - notes) - 0.35 * Math.Abs(range - 7) - 0.8 * Math.Max(0, still - 1) - 0.5 * Math.Max(0, leaps - 4) - 0.25 * Math.Abs(turns - 3) - 1.5 * Math.Max(0, home / (double)n - 0.45) + dice.Unit();
                // What falls on a strong place or is held belongs to the chord.
                for (int i = 0; i < n; i++)
                {
                    int s = i < one.Count ? one[i] : two[i - one.Count];
                    if (s % 8 == 0 && steps[i] is not (0 or 2 or 4 or 7)) score -= 0.7;
                }
                if (Math.Abs(rung[^1] - 2) == 1) score += 1;
                if (steps.Contains(7) || steps.Contains(6)) score += 0.6;
                if (score > most) { most = score; best = steps; }
            }
            return new([first, second], [best[..one.Count], best[one.Count..]]);
        }

        /// <summary>In more than half of the songs the main part's riff stays on the key note while the chords move over it, all but the
        /// one that leads home: so it comes round every two bars whatever the chords do.</summary>
        private void Stay(NewSongDice dice)
        {
            if (!dice.Chance(style.RiffNotes < 4.5 ? 0.9 : 0.6)) return;
            Dictionary<NewSongChord, NewSongChord> still = [];
            foreach (var part in parts.Where(p => p.Letter == 'A'))
                for (int h = 2 * part.Bar; h < 2 * (part.Bar + part.Bars); h++)
                {
                    var chord = _chords[h];
                    if (chord.Bass == 0 || chord.Root is not (2 or 3 or 5 or 8 or 9 or 10) || h / 2 == part.Bar + part.Bars - 1) continue;
                    if (!still.TryGetValue(chord, out var held)) still[chord] = held = chord with { Bass = 0 };
                    _chords[h] = held;
                }
        }

        /// <summary>Plays the riff over the chords: it stays as it is while a chord stays and moves with the bass when that moves; the
        /// last notes of every fourth bar walk to the next bar's first.</summary>
        private void RiffBass()
        {
            double low = 28 + (key + 8) % 12 is var l && l > 37 ? l - 12 : l;
            foreach (var part in parts)
            {
                var riff = part.Letter == 'B' ? _riffB : _riffA;
                for (int b = 0; b < part.Bars; b++)
                {
                    int at = (part.Bar + b) * Bar;
                    char[] rhythm = riff.Rhythm[b % 2].ToCharArray();
                    int[] steps = riff.Steps[b % 2];
                    // A chord that changes in the middle of the bar gets its bass note there.
                    bool moves = ChordAt(at + 8).Bass != ChordAt(at).Bass, added = moves && rhythm[8] != 'x';
                    if (added) rhythm[8] = 'x';
                    var places = BassRiff.Notes(new(rhythm));
                    var ahead = ChordAt(Math.Min(at + Bar, bars * Bar - 1));
                    double goal = Near(low, ahead.Bass);
                    double[] pitch = new double[places.Count];
                    for (int i = 0, n = 0; i < places.Count; i++)
                    {
                        int s = places[i], step = added && s == 8 ? 0 : steps[n++];
                        if (moves && !added && s == 8) step = 0;
                        pitch[i] = Above(Near(low, ChordAt(at + s).Bass), step, ChordAt(at + s));
                    }
                    // The walk home: down or up to the next bar's first note, by half tones where it is spooky.
                    if (b % 4 == 3 && places.Count > 3 && places[^1] >= 13)
                    {
                        int side = pitch[^2] >= goal ? 1 : -1;
                        var over = ScaleOver(ChordAt(at + places[^1]));
                        pitch[^1] = style.Spooky > 0 ? goal + side : Walk(goal, side, over);
                        if (places[^2] >= 10 && style.RiffNotes >= 4.5) pitch[^2] = style.Spooky > 0 ? goal + 2 * side : Walk(goal, 2 * side, over);
                    }
                    if (pitch.Max() > 51 && pitch.Min() >= 38) for (int i = 0; i < pitch.Length; i++) pitch[i] -= 12;
                    for (int i = 0; i < places.Count; i++)
                    {
                        int s = places[i], ends = s + 1;
                        while (ends < Bar && rhythm[ends] == '-') ends++;
                        double p = pitch[i];
                        while (p < 27) p += 12;
                        while (p > 51) p -= 12;
                        double length = ends - s, held = Gentle >= 0.5 ? 0.02 : length > 1 ? 0.25 : 0.12;
                        Add(at + s, NewSongLayer.Bass, 0, p, length - held, s == 0 ? 0.95 : length > 1.5 ? 0.86 : 0.74, 0);
                    }
                }
            }
        }

        /// <summary>The note so many steps of the scale above a bass note; its octave and its fifth are always the real ones.</summary>
        private double Above(double root, int steps, NewSongChord chord) => steps switch
        {
            0 => root,
            7 => root + 12,
            4 when chord.Has(chord.Bass + 7) => root + 7,
            4 when chord.Has(chord.Bass + 8) => root + 8,
            -3 when chord.Has(chord.Bass + 7) => root - 5,
            _ => Walk(root, steps, ScaleOver(chord)),
        };

        /// <summary>From the second time round a low guitar plays the riff along, an octave up, so it is heard on small speakers too.</summary>
        private void Along()
        {
            double centre = Centre(NewSongLayer.Riff, 50);
            foreach (var part in parts)
            {
                if (part.Letter is 'I' or 'K' || part.Letter is 'A' or 'B' && part.Time == 0) continue;
                foreach (var e in _events.Where(e => e.Layer == NewSongLayer.Bass && e.Step >= part.Bar * Bar && e.Step < (part.Bar + part.Bars) * Bar).ToList())
                {
                    double p = e.Pitch + 12;
                    while (p < centre - 9) p += 12;
                    Add(e.Step, NewSongLayer.Riff, 0, p, Math.Min(e.Steps, 1.8), e.Force * 0.85, 0.15);
                }
            }
        }

        // ---------------------------------------------------------------------------------------------- the kit's groove

        /// <summary>Two bars of drums that stay as they are: kicks, snares and quiet strokes by bar, one stroke against the beat, the
        /// hats' and the shaker's strength on every sixteenth, where a hat opens, and where a small fill begins.</summary>
        private sealed record KitLoop(int[][] Kicks, int[][] Between, int[] Snares, int[][] Ghosts, int Against, double[] Hats, int[] Extra, double[] Shaker, int Open, int Splash, int Small);

        /// <summary>A bar of hats played more freely: the figure's strokes on the beat, some of them left out, and other ones between
        /// them in every bar. Empty where the figure is played as it is.</summary>
        private double[] Free(KitLoop loop, bool quiet)
        {
            if (style.HatsFree <= 0 || quiet) return [];
            _hatHand ??= NewSongDice.For(song, 58);
            double[] all = [.. Enumerable.Range(0, Bar).Select(s => loop.Hats[s % 4])];
            foreach (int s in new[] { 2, 6, 10, 14, 8 }) if (all[s] > 0 && _hatHand.Chance(0.3 * style.HatsFree)) all[s] = 0;
            for (int n = 1 + _hatHand.Below(3), i = 0; i < n; i++)
            {
                int s = 2 * _hatHand.Below(8) + 1;
                all[s] = _hatHand.Chance(0.5) ? 0.85 : 0.6;
                if (s + 1 < Bar && _hatHand.Chance(0.4 * style.HatsFree)) all[s + 1] = 0;         // it takes the next one's place
            }
            return all;
        }

        private KitLoop Loop(NewSongDice dice, BassRiff riff, int hats, bool shaker)
        {
            int[] snares = [4, 12];
            // The kick plays the bass's own places: the first beat, and the longer notes that don't meet the snare.
            int[] Kicks(int half)
            {
                string r = riff.Rhythm[half];
                List<int> at = [0];
                foreach (int s in BassRiff.Notes(r).Where(s => s > 0 && !snares.Contains(s) && s + 1 < Bar && r[s + 1] == '-')) if (at.Count < 4 + Busy / 2) at.Add(s);
                if (!at.Any(s => s is > 5 and < 12)) at.Add(dice.Pick([8, 10, 7]));
                return [.. at.Order()];
            }
            int[][] kicks = [Kicks(0), Kicks(1)];
            // Quiet ones between the beats, always the same.
            int[] Between(int half)
            {
                var from = new List<int> { 3, 7, 11, 15, 9, 6 }.Where(s => !kicks[half].Contains(s)).ToList();
                List<int> at = [];
                for (int n = 1 + half + Busy / 2; n > 0 && from.Count > 0; n--) { int s = dice.Pick(from); from.Remove(s); at.Add(s); }
                return [.. at.Order()];
            }
            int[][] between = [Between(0), Between(1)];
            int[] Quiet(int half)
            {
                var from = new List<int> { 3, 6, 7, 9, 10, 11, 14, 15 }.Where(s => !kicks[half].Contains(s) && !between[half].Contains(s)).ToList();
                List<int> at = [];
                for (int n = 1 + dice.Below(2 + Busy / 2); n > 0 && from.Count > 0; n--) { int s = dice.Pick(from); from.Remove(s); at.Add(s); }
                return [.. at.Order()];
            }
            int[][] ghosts = [Quiet(0), Quiet(1)];
            double[] beat = hats switch { 0 => [0.9, 0, 0.56, 0], 1 => [0.7, 0, 0.9, 0.36], 2 => [0.9, 0.36, 0.6, 0.42], _ => [0.44, 0, 0.92, 0] };
            double[] shakes = shaker ? [0.62, 0.3, 0.44, 0.34] : hats == 2 ? [0, 0, 0, 0] : [0, 0, 0.42, 0];
            // The hats' own small figure: a stroke between two of the first bar's, and two of the second's.
            int[] Extras()
            {
                int one = dice.Pick([3, 7, 11, 15]), two = dice.Pick([5, 9, 13, 3, 11]);
                return [one, 16 + one, 16 + (two == one ? 7 : two)];
            }
            var loose = new List<int> { 7, 10, 14, 15, 11 }.Where(s => !kicks[1].Contains(s) && !ghosts[1].Contains(s)).ToList();
            return new(kicks, between, snares, ghosts, loose.Count > 0 && dice.Chance(0.6) ? dice.Pick(loose) : -1, beat, Extras(), shakes, dice.Chance(0.8) ? dice.Pick([14, 14, 6, 10]) : -1, dice.Chance(0.45) ? dice.Pick([6, 10, 14]) : -1, dice.Pick([12, 13, 14, 12]));
        }

        /// <summary>The kit: its groove comes in bar by bar, stays the same through a part, ends every fourth bar in a small fill and
        /// every part in its own big one; the other part has another groove, and a breakdown begins with drums and bass alone.</summary>
        private void Kit(NewSongDice dice)
        {
            Alone(dice);
            double[] weights = Busy switch { 0 => [3, 2, 0.5, 2], 2 => [2, 3, 3, 1], _ => [3, 3, 1.5, 1.5] };
            int hatsA = dice.Weighted(weights), hatsB = (hatsA + 1 + dice.Below(3)) % 4, kinds = _kit[NewSongLayer.Hat].Count;
            bool shaker = style.Hats[3] >= style.Hats[0], start = dice.Chance(0.5), rimFirst = dice.Chance(Busy == 2 ? 0.2 : 0.4);
            KitLoop main = Loop(dice, _riffA, hatsA, shaker), other = Loop(dice, _riffB, hatsB, shaker);
            foreach (var part in parts)
            {
                var loop = part.Letter == 'B' ? other : main;
                bool first = part.Letter == 'I', down = part.Letter == 'K';
                if (!first || start) Add(part.Bar * Bar, NewSongLayer.Cymbal, 0, 0, 16, down ? 0.55 : 0.85, part.Bar % 8 == 0 ? -0.35 : 0.35);
                for (int b = 0; b < part.Bars; b++)
                {
                    int bar = part.Bar + b, at = bar * Bar, half = b % 2;
                    dice = Phrase(1, part, b);
                    bool last = b == part.Bars - 1, alone = _alone.Contains(bar), bare = first && b < part.Bars / 2, stick = bare || down && b < part.Bars / 2 && !alone || rimFirst && part.Letter == 'A' && part.Time == 0;
                    int fill = last ? dice.Pick([8, 10, 12, 12]) : b % 4 == 3 ? loop.Small : Bar;
                    foreach (int s in loop.Kicks[half]) if ((!bare || s == 0) && (s < fill || !last)) Add(at + s, NewSongLayer.Kick, 0, 0, 2, s == 0 ? 1 : 0.86, 0);
                    if (!bare) foreach (int s in loop.Between[half]) if (s < fill) Add(at + s, NewSongLayer.Kick, 0, 0, 2, 0.62 - 0.08 * Gentle, 0);
                    foreach (int s in loop.Snares) if (s < fill) Add(at + s, NewSongLayer.Snare, stick ? 1 : 0, 0, 2, (0.95 - 0.08 * Gentle) * (stick ? 0.85 : 1), stick ? -0.2 : 0.05);
                    if (!bare)
                    {
                        foreach (int s in loop.Ghosts[half]) if (s < fill) Add(at + s, NewSongLayer.Snare, 2, 0, 1, 0.2 + 0.08 * (s % 3), 0.05);
                        if (half == 1 && loop.Against >= 0 && loop.Against < fill) Add(at + loop.Against, NewSongLayer.Snare, 1, 2, 1, 0.66, RimPan);
                        if (half == 1 && b % 4 == 1 && loop.Splash >= 0) Add(at + loop.Splash, NewSongLayer.Splash, 0, 3, 2, 0.6, 0.45);
                    }
                    int open = half == 1 && !bare ? loop.Open : -1;
                    double[] free = Free(loop, bare || down);
                    for (int s = 0; s < Bar && s < fill; s++)
                    {
                        double force = free.Length > 0 ? free[s] : loop.Extra.Contains(half * Bar + s) ? loop.Hats[s % 4] > 0 ? 0.8 : 0.5 : loop.Hats[s % 4];
                        if (s == open) Add(at + s, NewSongLayer.OpenHat, 0, 0, 2, 0.9, HatPan);
                        else if ((open < 0 || s != open + 1) && force > 0) Add(at + s, NewSongLayer.Hat, force > 0.8 ? kinds - 1 : s / 2 % Math.Max(1, kinds - 1), 0, 1, force * (force > 0.8 ? 1 - 0.08 * Gentle : 1), HatPan);
                        if (loop.Shaker[s % 4] > 0 && !bare) Add(at + s, NewSongLayer.Shaker, 0, 0, 1, loop.Shaker[s % 4], -0.3);
                    }
                    if (last) Big(Phrase(5, part, part.Time > 1 && part.Bar + part.Bars == bars ? 1 : 0), at + fill, Bar - fill, alone ? 1 : 0.95);
                    else if (fill < Bar) Small(dice, at, fill, Bar);
                }
            }
        }

        // ---------------------------------------------------------------------------------------------- the hook, and the lifted part

        /// <summary>The main part's hook: one bar that comes back at once, moves up when the phrase does, and is answered from below.</summary>
        private void Hook(NewSongPart part, Idea hook, Idea answer, string plan, double middle, int rung, double high)
        {
            for (int b = 0; b < part.Bars; b++)
            {
                bool home = b == part.Bars - 1;
                char what = plan[b % plan.Length];
                if (what == 'a' || home) Play(answer, part.Bar + b, NewSongLayer.Tune, Math.Max(Range(_instruments[NewSongLayer.Tune]).Low + 6, middle - 4), rung, 0.86, 0.1, 99, 0, home);
                else Play(hook, part.Bar + b, NewSongLayer.Tune, what == 'u' ? middle + 3 : middle, what == 'u' ? Math.Min(2, rung + 1) : rung, 0.92, 0.1, 99, 0);
                // The later times another sound plays it along, high and quiet.
                if (part.Time > 0 && what != 'a' && !home) Play(hook, part.Bar + b, NewSongLayer.Answer, high, rung, 0.42, -0.3, 99, 0);
                if (style.Spooky > 0 && b % 8 == 4) Toll(part.Bar + b, high);
            }
        }

        /// <summary>One part, the third or the last time the second comes, stands in another key; its last half bar leads home.</summary>
        private void Lift(NewSongDice dice)
        {
            var part = parts.FirstOrDefault(p => p.Letter == 'C') ?? parts.LastOrDefault(p => p.Letter == 'B' && p.Time > 0);
            if (part == null) return;
            int up = dice.Pick<int>(style.Spooky > 0 ? [3, 1, 3, 5] : [2, 3, 5, 2]);
            Dictionary<NewSongChord, NewSongChord> lifted = [];
            for (int h = 2 * part.Bar; h < 2 * (part.Bar + part.Bars) - 1; h++)
            {
                var chord = _chords[h];
                if (!lifted.TryGetValue(chord, out var higher)) lifted[chord] = higher = chord with { Root = (chord.Root + up) % 12, Bass = (chord.Bass + up) % 12, Lift = up };
                _chords[h] = higher;
            }
            _chords[2 * (part.Bar + part.Bars) - 1] = NewSongChord.Parse(style.Spooky > 0 ? "b27" : "5sus4");
        }
    }
}
