namespace Spyro.Editor.Core.Music.NewSongs;

/// <summary>The colours of a Spyro song beside its band: an organ that is played like one (short chords off the beat, chords that
/// swell into the next part, a lick where the tune breathes, a slide up the keys), whole chords struck at once, and odd sounds that
/// bend, zip, rise and rattle. Measured in the games' songs: two fifths of the sound in the middle is neither a held note nor a
/// clean hit, there is such a moment about once a second, four in ten start on a beat and the rest off it, a quarter come back a
/// few bars later.</summary>
public static partial class NewSongComposer
{
    private static readonly string[] Comps =
        ["..x...x...x...x.", "..xx..x...xx..x.", "..x..x....x..x..", "...x..x....x..x.", "..x...xx..x...xx", "x..x..x...x..x..", "..x.x.....x.x.x.", "....x..x....x.x."];

    private static readonly string[] Strikes =
        ["x.........x.....", "x.....x.........", "x..x............", "x..x......x..x..", "x.....x.....x...", "..x.......x.....", "x...............", "x.........x..x.."];

    private sealed partial class Writer
    {
        private const double OrganPan = -0.18;

        // ---------------------------------------------------------------------------------------------- organ

        /// <summary>The way that moves least from the notes before.</summary>
        private List<double> Lead(NewSongChord chord, double centre, List<double>? before, int count)
        {
            var ways = Enumerable.Range(0, 5).Select(i => Ladder(chord, centre - 8 + 2 * i, count)).ToList();
            return before == null || before.Count != count ? ways[2] : ways.OrderBy(w => w.Zip(before, (a, c) => Math.Abs(a - c)).Sum() + Math.Abs(w.Average() - centre) * 0.5).First();
        }

        private void Organ(NewSongDice dice)
        {
            // (Every song has its organ; the first throw is kept so that a song made before keeps its own.)
            dice.Chance(0.5);
            var own = NewSongTable.Instruments.Where(i => i.Kind == NewSongKind.Organ && song.Sounds.HasFlag(i.Game)).ToList();
            if (own.Count == 0) return;
            _instruments[NewSongLayer.Organ] = dice.Pick(own);
            double centre = Centre(NewSongLayer.Organ, 63);
            string compA = dice.Pick(Comps), compB = dice.Pick(Comps);
            if (style.Feel > 1) compA = NewSongDice.For(song, 56).Pick(Skanks);
            bool firstToo = dice.Chance(0.35), heldB = dice.Chance(0.35), seventh = dice.Chance(0.5), licks = dice.Chance(0.65);
            int[] line = [dice.Below(3), .. Enumerable.Range(0, 4).Select(_ => dice.Below(5))];
            string lickRhythm = dice.Pick(["x.xx.x", "xx.x..", ".xxx.x", "x..x.x", "xxx.x."]);
            List<double>? before = null;
            HashSet<int> stabs = [], held = [];
            Dictionary<(char, int, NewSongChord), List<double>> hands = [];
            // (Where it flows, a part's chords lie under the hand as they did the first time.)
            List<double> Lay(NewSongPart part, double step, NewSongChord chord)
            {
                var place = (part.Letter, (int)(step - part.Bar * Bar) / 8 % 8, chord);
                if (!Flows || !hands.TryGetValue(place, out var notes)) hands[place] = notes = Lead(chord, centre, before, 3);
                return before = notes;
            }
            // Gently played it holds and swells; the short chords are left to one part at most.
            bool soft = Gentle >= style.OrganHoldsFrom, some = Gentle < 0.75;
            if (soft) centre = Math.Max(Centre(NewSongLayer.Organ, 60), centre - 3);
            foreach (var part in parts)
            {
                bool other = part.Letter is 'B' or 'C';
                bool comps = part.Letter switch { 'A' => part.Time > 0 || firstToo, 'B' => !heldB || part.Time > 0, 'C' => heldB, _ => false };
                if (soft) comps = some && part.Letter == (heldB ? 'C' : 'B') && part.Time == 0;
                if (style.Feel > 1) comps = part.Letter is 'A' or 'C';
                bool holds = part.Letter switch { 'K' => true, 'I' => part.Bars == 8 || ways.Opening == NewSongOpening.Chords, 'B' or 'C' => !comps, 'A' => soft && !comps, _ => false };
                string comp = other && style.Feel < 2 ? compB : compA;
                for (int b = 0; b < part.Bars; b++)
                {
                    int bar = part.Bar + b, at = bar * Bar;
                    if (comps)
                    {
                        stabs.Add(bar);
                        dice = Phrase(3, part, b);
                        int rest = dice.Chance(0.18) ? dice.Below(Bar) : -1, longer = dice.Chance(0.3) ? dice.Pick([6, 10, 14, 2]) : -1;
                        if (style.Feel > 1) (rest, longer) = (-1, -1);
                        for (int s = 0; s < (b == part.Bars - 1 ? 10 : Bar); s++)
                        {
                            if (!On(comp, s) || s == rest) continue;
                            var chord = ChordAt(at + s);
                            var notes = Lay(part, at + s, chord);
                            double force = (s % 4 == 2 ? 0.86 : s % 4 == 0 ? 0.62 : 0.72) * (1 - 0.2 * Gentle), steps = s == longer ? 2.6 : s % 2 == 1 ? 0.75 : 1.05;
                            foreach (double p in seventh && chord.Tones.Count == 3 ? Stab(chord, notes[0]) : notes) Add(at + s, NewSongLayer.Organ, 0, p, steps, force, OrganPan);
                        }
                    }
                    // A lick where the tune's answer has ended.
                    if (licks && !other && part.Letter == 'A' && (comps || part.Time > 0) && b % 4 == 3 && b < part.Bars - 1)
                        for (int i = 0, n = 0; i < 6; i++)
                        {
                            if (lickRhythm[i] != 'x') continue;
                            var ladder = Ladder(ChordAt(at + 10 + i), centre + 4, 5);
                            double p = ladder[line[n % line.Length]];
                            _events.RemoveAll(e => e.Layer == NewSongLayer.Organ && Math.Abs(e.Step - (at + 10 + i)) < 0.1);
                            Add(at + 10 + i, NewSongLayer.Organ, 0, p, i == 5 || lickRhythm[Math.Min(5, i + 1)] == 'x' ? 0.9 : 1.6, 0.85, OrganPan);
                            n++;
                        }
                }
                if (!holds) continue;
                for (int h = 2 * part.Bar, end = 2 * (part.Bar + part.Bars); h < end;)
                {
                    var chord = _chords[h];
                    int length = 1;
                    while (h + length < end && length < 4 && _chords[h + length] == chord) length++;
                    var notes = Lay(part, 8 * h, chord);
                    bool last = h + length >= end;
                    double into = (h - 2 * part.Bar) / (2.0 * part.Bars);
                    foreach (double p in notes) _events.Add(new(8 * h, NewSongLayer.Organ, 0, p, 8 * length - 0.3, (last ? 0.95 : 0.55 + 0.25 * into) * (soft && part.Letter is not 'K' ? 0.8 : 1) * (part.Letter == 'A' && part.Time == 0 && !firstToo ? 0.7 : 1), OrganPan) { Swell = last ? 0.75 : h % 4 == 0 && length >= 2 ? 0.45 : 0.25 });
                    for (int q = h / 2; q <= (h + length - 1) / 2; q++) held.Add(q);
                    h += length;
                }
            }
            // It takes the short chords' place, and where it holds a chord the other held sound goes back to being the quiet bed.
            _events.RemoveAll(e => e.Layer == NewSongLayer.Second && stabs.Contains((int)e.Step / Bar));
            for (int i = 0; i < _events.Count; i++)
                if (_events[i] is { Layer: NewSongLayer.Pad, Force: > 0.5 } pad && held.Contains((int)pad.Step / Bar)) _events[i] = pad with { Force = 0.26 };
        }

        /// <summary>The flat of the hand up the keys into a part, ending on its chord.</summary>
        private void Slides(NewSongDice dice)
        {
            if (!_instruments.ContainsKey(NewSongLayer.Organ)) return;
            double centre = Centre(NewSongLayer.Organ, 63);
            foreach (var part in parts.Skip(1))
            {
                if (!dice.Chance((part.Letter == 'K' ? 0.25 : 0.55) * (1 - 0.6 * Gentle))) continue;
                int at = part.Bar * Bar, n = dice.Pick([6, 8, 7]);
                var chord = ChordAt(at);
                double top = Ladder(chord, centre + 3, 1)[0];
                _events.RemoveAll(e => e.Layer == NewSongLayer.Organ && e.Step < at && e.Step >= at - n * 0.5 - 0.5 && e.Steps < 4);
                for (int i = 1; i <= n; i++) Add(at - i * 0.5, NewSongLayer.Organ, 0, Walk(top, -i, ScaleOver(ChordAt(at - 1))), 0.6, 0.8 - 0.06 * i, OrganPan);
                if (!_events.Any(e => e.Layer == NewSongLayer.Organ && e.Step == at))
                    foreach (double p in Ladder(chord, top - 7, 3)) Add(at, NewSongLayer.Organ, 0, p, dice.Pick([1.5, 3, 6]), 0.85, OrganPan);
            }
        }

        // ---------------------------------------------------------------------------------------------- struck chords

        private void Crunch(NewSongDice dice)
        {
            // (Always in the hard moods; in the gentle ones by chance, and then muted.)
            if (dice.Unit() >= (Gentle < 0.5 ? 1 : style.Crunch)) return;
            var own = NewSongTable.Hits.Where(h => h.Role == NewSongRole.Chord && song.Sounds.HasFlag(h.Game)).ToList();
            if (own.Count == 0) return;
            // One guitarist: a chord and, when the song has more of them, a second one from the same game.
            var one = dice.Pick(own);
            var near = own.Where(h => h.Game == one.Game && h != one).ToList();
            _kit[NewSongLayer.Crunch] = near.Count > 0 ? [one, dice.Pick(near)] : [one];
            string a = dice.Pick(Strikes), c = dice.Pick(Strikes);
            bool firstToo = style.Crunch > 0.8 && dice.Chance(0.5), start = dice.Chance(0.4);
            foreach (var part in parts)
            {
                if (part.Letter == 'I' && start) Strike(part.Bar * Bar, 0, 10, 0.8);
                if (part.Letter == 'K') { Strike(part.Bar * Bar, 0, 12, 0.9); continue; }
                if (part.Letter is not ('B' or 'C') && (part.Time == 0 && !firstToo || part.Letter == 'I')) { if (part.Letter == 'A') Strike(part.Bar * Bar, 0, 8, 0.8); continue; }
                string rhythm = part.Letter is 'B' or 'C' ? c : a;
                for (int b = 0; b < part.Bars; b++)
                {
                    dice = Phrase(4, part, b);
                    for (int s = 0; s < Bar; s++)
                    {
                        int at = (part.Bar + b) * Bar + s;
                        bool extra = b % 4 == 3 && s == 14 && b < part.Bars - 1, changes = s == 8 && _chords[at / 8] != _chords[at / 8 - 1] && dice.Chance(0.3);
                        if (!On(rhythm, s) && !extra && !changes) continue;
                        if (b == part.Bars - 1 && s >= 10 || b % 2 == 1 && s > 0 && dice.Chance(0.25)) continue;
                        int next = Enumerable.Range(1, Bar).First(n => On(rhythm, s + n));
                        Strike(at, s == 0 ? 0 : 1, Math.Min(next - 0.3, s == 0 ? dice.Pick([6, 4, 3]) : dice.Pick([2, 3, 1.5])), s == 0 ? 0.9 : 0.75);
                    }
                }
            }

            void Strike(int at, int which, double steps, double force)
            {
                var chord = ChordAt(at);
                var piece = _kit[NewSongLayer.Crunch][which % _kit[NewSongLayer.Crunch].Count];
                Add(at, NewSongLayer.Crunch, which, Nearest(((key + chord.Root - piece.Root) % 12 + 12) % 12), Gentle >= 0.5 ? Math.Min(steps, 1.6) : steps, force * (1 - 0.45 * Gentle), which == 0 ? 0.35 : -0.35);
            }
        }

        // ---------------------------------------------------------------------------------------------- odd sounds

        private void OddSounds(NewSongDice dice)
        {
            var all = NewSongTable.Hits.Where(h => song.Sounds.HasFlag(h.Game)).ToList();
            NewSongRole[] roles = [NewSongRole.Bend, NewSongRole.Zap, NewSongRole.Noise];
            List<NewSongHitPiece> chosen = [];
            int Take(NewSongRole role, Func<NewSongHitPiece, bool>? wanted = null)
            {
                var from = all.Where(h => h.Role == role && !chosen.Contains(h) && (wanted?.Invoke(h) ?? true)).ToList();
                if (from.Count == 0) from = [.. all.Where(h => roles.Contains(h.Role) && !chosen.Contains(h))];
                if (from.Count == 0) return dice.Below(Math.Max(1, chosen.Count));
                chosen.Add(dice.Pick(from));
                return chosen.Count - 1;
            }
            NewSongRole Any() => roles[dice.Weighted(style.Odd)];
            // The song's own few: one that turns a phrase round, one that answers the tune, one for the breakdown, one in the groove.
            int turn = Take(Any()), answer = Take(Any()), wide = Take(dice.Chance(0.6) ? NewSongRole.Bend : Any()), spark = Take(dice.Chance(0.5) ? NewSongRole.Zap : NewSongRole.Noise, h => h.Frames < 13000);
            bool ownRise = all.Any(h => h.Role == NewSongRole.Rise) && dice.Chance(0.6);
            int rise = chosen.Count;
            if (ownRise) Take(NewSongRole.Rise); else chosen.Add(_kit[NewSongLayer.Cymbal].Count > 0 ? _kit[NewSongLayer.Cymbal][0] : chosen[0]);
            int back = chosen.Count;
            chosen.Add(_kit[NewSongLayer.Cymbal].Count > 0 ? _kit[NewSongLayer.Cymbal][0] : chosen[0]);
            _kit[NewSongLayer.Odd] = chosen;
            double Tune() => dice.Pick([0, 0, 2, -2, 3, -3, 5, -4]);
            double turnTune = Tune(), answerTune = Tune(), wideTune = Tune(), sparkTune = Tune();
            int turnAt = dice.Pick([8, 10, 12, 11, 6]), answerAt = dice.Pick([12, 13, 14, 12]), sparkAt = dice.Pick([3, 7, 11, 6, 14, 15]), sparkAt2 = dice.Pick([7, 10, 3, 14]), wideAt = dice.Pick([4, 8, 10, 6]);
            double side = dice.Chance(0.5) ? 0.75 : -0.75;
            bool sparks = dice.Chance((0.55 + 0.15 * Busy) * (1 - 0.6 * Gentle)), echoes = dice.Chance(0.6);
            HashSet<int> hushed = style.Spooky > 0 ? Hush() : [];
            foreach (var part in parts)
            {
                for (int b = 0; b < part.Bars; b++)
                {
                    int at = (part.Bar + b) * Bar;
                    bool last = b == part.Bars - 1, quiet = part.Letter is 'K' or 'I';
                    if (style.Spooky > 0)
                    {
                        // One alone where everything else is still; else they answer the tune, each in its own rest.
                        if (hushed.Contains(part.Bar + b)) { Say(at + 3, wide, wideTune, 1, side * 0.4, 3); continue; }
                        if (!quiet)
                        {
                            if (b % 8 == 1 || b % 8 == 5 && style.Spooky > 1 && part.Letter == 'C') Say(Rest(part.Bar + b), answer, answerTune, 0.85, -side, 1);
                            if (b % 4 == 3 && !last) Say(Rest(part.Bar + b), turn, turnTune, 0.85, side, 2);
                            continue;
                        }
                    }
                    if (quiet)
                    {
                        if (b % 2 == (part.Letter == 'I' ? 1 : 0) && !last) Say(at + wideAt, wide, wideTune + (b % 4 >= 2 ? -2 : 0), 0.8, side * (b % 4 >= 2 ? -1 : 1), echoes ? 3 : 2);
                        else if (part.Letter == 'K' && !last) Say(at + turnAt, turn, turnTune, 0.62, -side, 2);
                        continue;
                    }
                    if (b % 4 == 3 && !last) Say(at + turnAt, turn, turnTune, 0.85, side, echoes ? 2 : 0);
                    // The answer: in the tune's rest after its idea, not every time.
                    if (b % 4 == 1 && (b % 8 == 1 || part.Time > 0 || Flows) && (part.Letter != 'A' || part.Time > 0 || Busy > 0)) Say(at + answerAt, answer, answerTune, 0.8, -side, 0);
                    if (sparks && b % 2 == 0 && (part.Letter != 'A' || part.Time > 0))
                    {
                        Say(at + sparkAt, spark, sparkTune, 0.62, side * 0.8, 0);
                        if (Busy == 2 && b % 4 == 2) Say(at + (sparkAt2 == sparkAt ? sparkAt2 ^ 1 : sparkAt2), spark, sparkTune + 2, 0.5, -side * 0.8, 0);
                    }
                }
                // Something that rises into the part.
                if (part.Bar > 0 && dice.Chance(part.Letter == 'K' ? 0.45 : 0.8))
                {
                    int into;
                    _events.Add(new(part.Bar * Bar, NewSongLayer.Odd, into = dice.Chance(0.65) ? rise : back, chosen[into].Role == NewSongRole.Rise && chosen[into].Root > 0 ? Fits(chosen[into].Root, part.Bar * Bar) : 0, dice.Pick([8, 12, 16]), 0.85, dice.Chance(0.5) ? 0.3 : -0.3) { Into = true });
                }
            }

            void Say(double step, int sound, double tune, double force, double pan, int echo)
            {
                if (style.OddRate < 1 && !Phrase(6, parts.Last(p => p.Bar * Bar <= step), (int)step / Bar).Chance(style.OddRate)) return;
                force *= 1 - 0.35 * Gentle;
                // One that lands on a note is tuned to the chord; the others keep the song's own tuning of them.
                if (chosen[sound].Root > 0) tune = Fits(chosen[sound].Root, step);
                Add(step, NewSongLayer.Odd, sound, tune, 8, force, pan);
                for (int i = 1; i <= echo && step + 3 * i < bars * Bar; i++) Add(step + 3 * i, NewSongLayer.Odd, sound, tune, 8, force * Math.Pow(0.62, i), i % 2 == 1 ? -pan : pan);
            }

            double Fits(int lands, double step)
            {
                var chord = ChordAt(step);
                int To(int above) => Nearest(((key + chord.Root + above - lands) % 12 + 12) % 12);
                int root = To(0), fifth = chord.Has(chord.Root + 7) ? To(7) : root;
                return Math.Abs(fifth) < Math.Abs(root) ? fifth : root;
            }
        }
    }
}
