namespace Spyro.Editor.Core.Music.NewSongs;

/// <summary>The drummer: plays a groove the way the games' own songs are played. Measured there: a hat pattern comes back unchanged
/// in only one bar of ten, half of all accents fall off the beat and one in five on a weak sixteenth, quiet notes run between the
/// loud ones, and the drums are left alone for a beat or two in every other phrase. But the phrase itself comes back: nine tenths
/// of a bar's sound is heard again later. So accents, quiet notes, open hats and small fills move from bar to bar within eight bars
/// (in many songs four), and those bars return.</summary>
public static partial class NewSongComposer
{
    /// <summary>Where the hats' accents fall in a bar: on the beat, in threes, off the beat, late.</summary>
    private static readonly string[] Accents =
        ["x...x...x...x...", "x..x..x...x..x..", "..x...x...x...x.", "x.....x..x..x...", "x..x....x..x..x.", "....x..x....x.x.", "x.x...x..x..x...", "..x..x..x.....x.", "x..x..x..x..x...", "..x.x.....x.x..x"];

    /// <summary>Low drums' grooves: x the lower drum, o the higher.</summary>
    private static readonly string[] Rolls =
        ["x..x..o...x.o...", "x.o...x..x..o.x.", "x...o..x..o...x.", "..x..xo...x..o..", "x..o..x.....x.o.", "x.....xo..x...o.", "..o.x...x.o.x...", "x..x.o....o.x..o"];

    private sealed partial class Writer
    {
        /// <summary>Bars in which the drums play alone.</summary>
        private readonly HashSet<int> _alone = [];

        private const double HatPan = 0.25, RimPan = -0.35;

        private void Drummer(NewSongDice first, NewSongDice dice)
        {
            // (The same first choices as the bass locks to.)
            string kickA = first.Pick(style.Kicks), kickB = first.Pick(style.Kicks), snareA = first.Pick(style.Snares), snareB = first.Pick(style.Snares);
            int hatsA = first.Weighted(style.Hats), hatsB = first.Weighted(style.Hats);
            int[] accentsA = Turns(dice), accentsB = Turns(dice);
            int hats = _kit[NewSongLayer.Hat].Count, rimTurn = dice.Below(3), rimEvery = dice.Pick([3, 3, 5, 6]);
            bool crossB = dice.Chance(0.45), crossC = dice.Chance(0.45), stickA = Busy == 0 && dice.Chance(0.5), pushes = dice.Chance(0.35 + 0.2 * Busy);
            int[] opens = [dice.Pick([6, 10, 14, 7]), dice.Pick([14, 10, 2, 15]), dice.Pick([6, 11, 3, 14]), dice.Pick([10, 7, 14])];
            int breakKind = dice.Below(3);
            Alone(dice);
            bool pushed = false;
            var once = dice;
            foreach (var part in parts)
            {
                bool start = part.Letter == 'I', down = part.Letter == 'K', other = part.Letter is 'B' or 'C';
                string kick = other ? kickB : kickA, snare = other ? snareB : snareA;
                int feel = other ? hatsB : hatsA;
                int[] accents = other ? accentsB : accentsA;
                bool cross = part.Letter == 'B' ? crossB : part.Letter == 'C' && crossC, stick = start || down && breakKind != 1 || stickA && part.Letter == 'A' && part.Time == 0;
                if (!start || once.Chance(0.5)) Add(part.Bar * Bar, NewSongLayer.Cymbal, 0, 0, 16, down ? 0.55 : 0.85, once.Chance(0.5) ? -0.35 : 0.35);
                for (int b = 0; b < part.Bars; b++)
                {
                    int bar = part.Bar + b, at = bar * Bar, q = b % 4;
                    dice = Phrase(1, part, b);
                    // (Where it flows every hand has its own dice, so a bar that ends in a fill is till then the bar it always was.)
                    void Hand(int who) { if (Flows) dice = Phrase(who, part, b); }
                    bool last = b == part.Bars - 1, alone = _alone.Contains(bar);
                    // The start gathers the kit piece by piece; a breakdown is a half-time feel, the drums' own turn, or nearly bare.
                    bool bare = !alone && (start && b < part.Bars / 2 && Busy < 2 || down && breakKind == 2 && b < part.Bars - 2);
                    bool half = !alone && down && breakKind == 0 && b < part.Bars - 1;
                    int fillFrom = last && !(start && part.Bars == 4 && dice.Chance(0.4)) ? alone ? dice.Pick([8, 4, 8]) : Gentle >= style.TomsThinFrom + 0.1 ? dice.Pick([8, 10, 12, 12]) : dice.Pick([8, 8, 10, 12]) : Bar;
                    int small = last || bare || start ? -1 : q is 1 or 2 && dice.Chance((0.2 + 0.1 * Busy) * (1 - 0.7 * Gentle)) ? dice.Pick([13, 14, 6, 12]) : q == 3 && dice.Chance(0.55) ? dice.Pick([12, 13, 14]) : -1;
                    int smallTo = small < 0 ? -1 : Math.Min(small + dice.Pick([2, 3, 4]), small < 8 ? 8 : Bar);
                    bool Free(int s) => s < fillFrom && !(s >= small && s < smallTo);

                    // Kick: the groove's own, one more or one fewer from bar to bar.
                    Hand(7);
                    HashSet<int> kicks = [.. Enumerable.Range(0, Bar).Where(s => On(kick, s))];
                    if (bare) { kicks.Clear(); if (b % 2 == 0) kicks.Add(0); }
                    if (half) kicks = [0, dice.Pick([10, 6, 7])];
                    if (!bare && !half)
                    {
                        if (q is 1 or 3 && dice.Chance(0.55 + 0.2 * Busy)) kicks.Add(dice.Pick([3, 7, 10, 11, 13, 14, 15]));
                        if (q is 2 && dice.Chance(0.35 + 0.15 * Busy)) kicks.Add(dice.Pick([3, 6, 7, 10, 11]));
                        // (A sparse groove is filled up: the games' kicks and low drums hardly ever rest.)
                        for (int tries = 0; kicks.Count < 3 + q % 2 && tries < 4; tries++) kicks.Add(dice.Pick([3, 6, 7, 10, 11, 14]));
                        if (q == 3 && kicks.Count > 3 && dice.Chance(0.4)) kicks.Remove(kicks.Where(s => s != 0).Order().ElementAt(dice.Below(kicks.Count - 1)));
                    }
                    // A push: the next bar's first beat comes early, with a short cymbal, and is then left out.
                    if (pushed) { kicks.Remove(0); pushed = false; }
                    else if (pushes && Gentle < 0.5 && !bare && !half && !last && small < 0 && q is 1 or 2 && dice.Chance(0.22))
                    {
                        int early = dice.Pick([14, 14, 15]);
                        kicks.Add(early); kicks.Remove(early == 14 ? 15 : 14);
                        Add(at + early, NewSongLayer.Splash, 0, dice.Pick([0, 2, 4]), dice.Pick([2, 3, 6]), 0.75, -0.4);
                        pushed = true;
                    }
                    foreach (int s in kicks.Order()) if (Free(s) || s < fillFrom) Add(at + s, NewSongLayer.Kick, 0, 0, 2, s == 0 ? 1 : On(kick, s) ? 0.84 + 0.08 * dice.Unit() : 0.62 + 0.12 * dice.Unit(), 0);

                    // Snare: the back beat, quiet notes round it that are never the same twice, a drag into it now and then.
                    Hand(8);
                    HashSet<int> beats = [.. Enumerable.Range(0, Bar).Where(s => On(snare, s))];
                    if (half) beats = [8];
                    if (bare) beats = start || b % 2 == 1 ? [4, 12] : [12];
                    if (!bare && !half && q == 3 && dice.Chance(0.3) && beats.Remove(12)) beats.Add(dice.Pick([11, 14, 13]));
                    // A hard one against the beat, answering the back beat.
                    int against = !bare && !stick && !last && dice.Chance((0.3 + 0.12 * Busy) * (1 - 0.6 * Gentle)) ? dice.Pick([7, 10, 14, 15, 6, 11]) : -1;
                    if (against >= 0 && Free(against) && !beats.Contains(against)) Add(at + against, NewSongLayer.Snare, 0, 0, 2, 0.8 - 0.25 * Gentle, 0.05);
                    if (!bare && !half) for (int g = 0; g < 1 + dice.Below(2); g++) { int s = dice.Pick([3, 5, 7, 9, 10, 11, 13, 15, 2, 6]); if (!kicks.Contains(s) && (Flows ? q : b) > 0 && Free(s)) Add(at + s, NewSongLayer.Kick, 0, 0, 2, (0.52 + 0.18 * dice.Unit()) * (1 - 0.3 * Gentle), 0); }
                    foreach (int s in beats.Order())
                    {
                        if (!Free(s)) continue;
                        Add(at + s, NewSongLayer.Snare, stick ? 1 : 0, 0, 2, (s % 4 == 0 ? 0.93 - 0.1 * Gentle : 0.66) * (stick ? 0.85 : 1), stick ? -0.2 : 0.05);
                        if (!stick && !bare && s >= 2 && dice.Chance(0.1 + 0.05 * Busy)) { Add(at + s - 0.5, NewSongLayer.Snare, 2, 0, 1, 0.3, 0.05); Add(at + s - 1, NewSongLayer.Snare, 2, 0, 1, 0.22, 0.05); }
                    }
                    int ghosts = bare ? 0 : stick || half ? 1 : 1 + dice.Below(2 + Busy);
                    for (int g = 0; g < ghosts; g++)
                    {
                        int s = dice.Pick([3, 5, 7, 9, 11, 13, 15, 6, 10, 2]);
                        if (!beats.Contains(s) && s != against && Free(s)) Add(at + s, NewSongLayer.Snare, 2, 0, 1, 0.16 + 0.16 * dice.Unit(), 0.05);
                    }
                    // The rim against the beat: every third (or fifth, or sixth) sixteenth, on over the bar lines (of two bars, where it flows).
                    if (cross && !last)
                        for (int s = 0; s < Bar; s++) if (((Flows ? b % 2 : b) * Bar + s + rimTurn) % rimEvery == 0 && Free(s)) Add(at + s, NewSongLayer.Snare, 1, 2, 1, s % 4 == 0 ? 0.42 : 0.6, RimPan);

                    Hand(9);
                    if (!bare || start) Hats(dice, at, half ? 2 : feel, accents[q], opens[q], bare, alone, hats, Free);
                    Hand(10);
                    if (small >= 0) Small(dice, at, small, smallTo);
                    // (A part ends with its own fill whenever it comes back; the very last time round may bring another.)
                    if (fillFrom < Bar) Big(!Flows ? once : Phrase(5, part, part.Time > 1 && part.Bar + part.Bars == bars ? 1 : 0), at + fillFrom, Bar - fillFrom, alone ? 1 : 0.95);
                    // A short cymbal in the middle of a phrase, off the beat with a kick under it.
                    if (!last && !bare && !half && small < 0 && q is 1 or 3 && dice.Chance(0.1 + 0.07 * Busy))
                    {
                        int s = dice.Pick([6, 10, 14, 3, 11]);
                        Add(at + s, NewSongLayer.Splash, 0, dice.Pick([0, 3, 5]), dice.Pick([1.5, 2, 4]), 0.65, 0.45);
                        if (!kicks.Contains(s)) Add(at + s, NewSongLayer.Kick, 0, 0, 2, 0.7, 0);
                    }
                }
            }
        }

        /// <summary>The dice of one bar of a phrase: the same whenever that bar of the same kind of part comes round again (a breakdown's
        /// every two bars, where it flows).</summary>
        private NewSongDice Phrase(int who, NewSongPart part, int bar) => NewSongDice.For(song, 1000 * who + 16 * (part.Letter - 'A') + bar % (Flows ? part.Letter is 'K' or 'I' ? 2 : 4 : NewSongDice.For(song, 41).Chance(0.65) ? 4 : 8));

        /// <summary>Which accents each of four bars has: two that answer each other, the first again, the second or a turn.</summary>
        private static int[] Turns(NewSongDice dice)
        {
            int one = dice.Below(Accents.Length), two = (one + 1 + dice.Below(Accents.Length - 1)) % Accents.Length;
            return [one, two, one, dice.Chance(0.5) ? two : dice.Below(Accents.Length)];
        }

        /// <summary>Picks the bars the drums have to themselves: the end of a breakdown most often, sometimes the very start.</summary>
        private void Alone(NewSongDice dice)
        {
            foreach (var part in parts)
                if (part.Letter == 'K' && dice.Chance(0.75))
                {
                    int n = part.Bars == 8 && dice.Chance(0.5) ? 2 : 1;
                    for (int i = 1; i <= n; i++) _alone.Add(part.Bar + part.Bars - i);
                }
                else if (part.Letter == 'I' && part.Bars == 8 && dice.Chance(0.3)) { _alone.Add(part.Bar); _alone.Add(part.Bar + 1); }
        }

        /// <summary>One bar of hats (0 eighths, 1 sixteenths, 2 off the beat, 3 a shaker with a few hats): the accents move, some quiet
        /// ones are left out or doubled, an open one is shut by the next.</summary>
        private void Hats(NewSongDice dice, int at, int feel, int accents, int openAt, bool quiet, bool alone, int kinds, Func<int, bool> free)
        {
            string accent = Accents[accents];
            int open = !quiet && dice.Chance(0.5 + 0.15 * Busy) ? dice.Chance(0.7) ? openAt : dice.Pick([2, 6, 10, 14, 3, 7, 11]) : -1, shut = open < 0 ? -1 : open + dice.Pick([1, 2, 2]);
            for (int s = 0; s < Bar; s++)
            {
                if (!free(s)) continue;
                bool loud = On(accent, s), even = s % 2 == 0;
                double soft = (s % 4 == 0 ? 0.58 : even ? 0.52 : 0.4) + 0.1 * Gentle, force = (loud ? 0.88 - 0.1 * Gentle + 0.12 * dice.Unit() : soft * (0.86 + 0.28 * dice.Unit())) * (quiet ? 0.6 : 1);
                if (s == open) { Add(at + s, NewSongLayer.OpenHat, dice.Below(2), 0, shut - open, 0.82 + 0.18 * dice.Unit(), HatPan); continue; }
                bool plays = feel switch { 0 => even || loud || dice.Chance(0.45 + 0.15 * Busy), 1 => loud || even || !dice.Chance(0.04), 2 => s % 4 == 2 || loud || s % 4 == 0 && dice.Chance(0.6), _ => loud && !quiet || s % 8 == 4 };
                if (s == shut) { plays = true; force = 0.45; }
                if (feel == 2 && s % 4 == 2 && !loud) force = 0.68;
                if (plays)
                {
                    Add(at + s, NewSongLayer.Hat, loud ? kinds - 1 : dice.Below(Math.Max(1, kinds - 1)), 0, 1, force * (alone ? 1.1 : 1), HatPan);
                    // A quick double after it.
                    if (feel != 3 && !quiet && dice.Chance(loud ? 0.05 + 0.05 * Busy : 0.02 * Busy)) Add(at + s + 0.5, NewSongLayer.Hat, 0, 0, 1, 0.26, HatPan);
                }
                if (feel == 3 || !quiet && !alone && Busy == 2 && feel != 1) Add(at + s, NewSongLayer.Shaker, 0, 0, 1, (loud ? 0.8 : even ? 0.5 : 0.36) * (feel == 3 ? 1 : 0.7), -0.3);
                else if (feel != 1 && (!even || feel == 2)) Add(at + s, NewSongLayer.Shaker, 0, 0, 1, even ? 0.36 : 0.52, -0.3);
            }
        }

        /// <summary>A little fill inside a phrase: two to four quick notes on one or two drums, over before anyone stops.</summary>
        private void Small(NewSongDice dice, int at, int from, int to)
        {
            int kind = dice.Below(5), n = to - from, toms = _kit[NewSongLayer.Tom].Count;
            for (int i = 0; i < n; i++)
            {
                double force = 0.55 + 0.3 * (i + 1) / n, step = at + from + i;
                switch (kind)
                {
                    case 0: Add(step, NewSongLayer.Tom, i % Math.Max(1, toms), 5 - 4 * i, 3, force, -0.3 + 0.5 * i / n); break;
                    case 1: Add(step, NewSongLayer.Snare, i == n - 1 ? 0 : 2, 0, 1, force * 0.85, 0.05); break;
                    case 2: if (_kit[NewSongLayer.Hands].Count > 0) Add(step, NewSongLayer.Hands, i, 3 - 3 * i, 2, force, i % 2 == 0 ? -0.45 : 0.45); break;
                    case 3: Add(step, i % 2 == 0 ? NewSongLayer.Snare : NewSongLayer.Tom, 0, i % 2 == 0 ? 0 : 2, 2, force * 0.9, i % 2 == 0 ? 0.05 : 0.3); break;
                    default: if (i == 0 || i == n - 1) { Add(step, NewSongLayer.Tom, 0, i == 0 ? 6 : 0, 3, force, 0.3); if (i == 0) Add(step + 0.5, NewSongLayer.Tom, 0, 6, 2, force * 0.5, 0.3); } break;
                }
            }
        }

        /// <summary>The fill at a part's end: down the toms, a growing roll, in threes, hand drums, or a stop with two hits in it.</summary>
        private void Big(NewSongDice dice, int from, int steps, double force)
        {
            int kind = dice.Below(7), toms = Math.Max(1, _kit[NewSongLayer.Tom].Count);
            double Down(double s) => 7 - 13.0 * s / Math.Max(1, steps - 1);
            double Side(double s) => -0.45 + 0.9 * s / steps;
            double Grow(double s) => 0.6 + 0.4 * (s + 1) / steps;
            switch (kind)
            {
                case 0:
                    for (int s = 0; s < steps; s++) if (s % 4 != 3 || steps < 5) Add(from + s, NewSongLayer.Tom, s * toms / steps, Down(s), 3, force * Grow(s) * (s % 2 == 0 ? 1 : 0.8), Side(s));
                    break;
                case 1:
                    for (int s = 0; s < steps; s++) if (s % 2 == 0 || s > steps / 2) Add(from + s, NewSongLayer.Snare, s % 2 == 0 ? 0 : 2, 0, 1, force * Grow(s) * (s % 2 == 0 ? 0.85 : 0.6), 0.05);
                    break;
                case 2:
                    // Threes over the last beats: six even strokes where there were four.
                    for (int i = 0; i * 4 / 3.0 < steps; i++) { double s = i * 4 / 3.0; Add(from + s, i % 3 == 0 ? NewSongLayer.Snare : NewSongLayer.Tom, i % 3 == 0 ? 0 : i % toms, i % 3 == 0 ? 0 : Down(s), 3, force * Grow(s) * 0.92, Side(s)); }
                    break;
                case 3:
                    for (int s = 0; s < steps; s++) Add(from + s, s % 3 == 0 ? NewSongLayer.Snare : s % 3 == 1 ? NewSongLayer.Tom : NewSongLayer.Kick, 0, s % 3 == 1 ? Down(s) * 0.7 : 0, 2, force * Grow(s) * (s % 3 == 2 ? 0.75 : 0.88), s % 3 == 1 ? 0.3 : 0);
                    break;
                case 4:
                    for (int s = 0; s < steps; s++)
                        if (_kit[NewSongLayer.Hands].Count > 0 && s % 4 != 2) Add(from + s, NewSongLayer.Hands, s, Down(s) * 0.4, 2, force * Grow(s), s % 2 == 0 ? -0.45 : 0.45);
                        else Add(from + s, NewSongLayer.Tom, 0, Down(s) * 0.6, 3, force * Grow(s) * 0.9, 0.2);
                    break;
                case 5:
                    // A stop: two hits with the band, then nothing before the next part.
                    foreach (int s in new[] { 0, 3 }) { Add(from + s, NewSongLayer.Kick, 0, 0, 2, 0.95, 0); Add(from + s, NewSongLayer.Snare, 0, 0, 2, 0.9, 0.05); Add(from + s, NewSongLayer.Splash, 0, s, 1.5, 0.7, 0.3); }
                    if (steps >= 6) { Add(from + steps - 2, NewSongLayer.Tom, 0, 4, 3, 0.8, -0.2); Add(from + steps - 1, NewSongLayer.Tom, toms - 1, -1, 3, 0.9, 0.2); }
                    break;
                default:
                    for (int s = 0; s < steps; s++) if (s * 3 % 8 < 3) { Add(from + s, NewSongLayer.Tom, s % toms, Down(s), 3, force * Grow(s), Side(s)); Add(from + s, NewSongLayer.Kick, 0, 0, 2, 0.6, 0); }
                    break;
            }
        }

        /// <summary>Hand drums and low drums under the kit: a two-bar conversation whose second bar answers the first.</summary>
        private void HandDrums(NewSongDice dice)
        {
            bool hands = dice.Chance(style.Hands), rolls = dice.Chance(0.6 + 0.35 * style.Toms);
            int hits = dice.Pick([5, 6, 7, 5, 9]), turn = dice.Below(16), hits2 = dice.Pick([3, 4, 5, 7]), turn2 = dice.Below(16);
            int[] tune = [0, dice.Pick([0, -3, 2]), dice.Pick([-5, 3, 5])];
            int voices = _kit[NewSongLayer.Hands].Count, toms = _kit[NewSongLayer.Tom].Count, other = Math.Max(0, toms - 1);
            string[] a = [dice.Pick(Rolls), dice.Pick(Rolls)], c = [dice.Pick(Rolls), dice.Pick(Rolls)];
            HashSet<int> strokes = [.. _events.Where(e => e.Layer == NewSongLayer.Kick && e.Force > 0.6).Select(e => (int)e.Step)];
            double low = dice.Pick([-4, -2, 0, 2]), high = low + dice.Pick([4, 5, 7, 3]);
            foreach (var part in parts)
            {
                bool quiet = part.Letter == 'A' && part.Time == 0 && Busy == 0;
                string[] groove = part.Letter is 'B' or 'C' ? c : a;
                for (int b = 0; b < part.Bars; b++)
                {
                    dice = Phrase(2, part, b);
                    // (Where it flows the low drums keep to the eighths and to the kick's own places.)
                    int accent = dice.Below(Accents.Length), rest = dice.Chance(0.3) ? dice.Pick([4, 8, 12]) : 99;
                    bool odd = b % 2 == 1, alone = _alone.Contains(part.Bar + b);
                    for (int s = 0; s < Bar; s++)
                    {
                        int at = (part.Bar + b) * Bar + s;
                        if (b == part.Bars - 1 && s >= 8) continue;
                        if (voices > 0 && (hands || alone || part.Letter is 'K' or 'I') && !quiet && !(s >= rest && s < rest + 3))
                        {
                            bool loud = On(Accents[accent], s);
                            if (Even(odd ? hits2 + 2 : hits, 16, odd ? turn2 : turn, s)) Add(at, NewSongLayer.Hands, (s / 3 + (odd ? 1 : 0)) % voices, tune[s / 5 % 3], 2, loud ? 0.88 : 0.6, -0.45);
                            else if (Even(hits2, 16, turn2, s) && (odd || Busy > 0)) Add(at, NewSongLayer.Hands, voices - 1, tune[2], 2, loud ? 0.6 : 0.4, 0.45);
                            else if (Busy == 2 && dice.Chance(0.5) || Busy == 1 && s % 2 == 1 && dice.Chance(0.5)) Add(at, NewSongLayer.Hands, 0, tune[1], 1, 0.18 + 0.14 * dice.Unit(), -0.45);
                        }
                        if (!rolls || part.Letter == 'I' && b < part.Bars / 2 && part.Bars == 4) continue;
                        char hit = groove[b % 2][s];
                        double heavy = part.Letter == 'K' || alone ? 1 : 0.84;
                        if (Gentle > 0 && !alone && hit != '.') { if (style.TomsThinFrom <= 1) heavy *= 1 - 0.3 * Gentle; if (Gentle >= style.TomsThinFrom && s % 2 == 1 && !strokes.Contains(at)) continue; }
                        if (hit == 'x') Add(at, NewSongLayer.Tom, 0, low + (b % 4 == 3 && s >= 8 ? 3 : 0), 4, heavy * (s % 8 == 0 ? 0.85 : s % 2 == 0 ? 0.68 : 0.55), -0.2);
                        else if (hit == 'o') Add(at, NewSongLayer.Tom, other, high, 4, heavy * 0.58, 0.3);
                    }
                }
            }
            // Three low drums in a row make a run: the hand drums give way there, so the meant ones stand out.
            HashSet<int> low3 = [.. _events.Where(e => e.Layer is NewSongLayer.Tom or NewSongLayer.Hands or NewSongLayer.Kick && e.Force > 0.3).Select(e => (int)e.Step)];
            foreach (int s in low3.Order().ToList())
                if (low3.Contains(s - 1) && low3.Contains(s - 2) && !_alone.Contains(s / Bar) && s % 16 < 8 + 8 * (s / Bar % 2))
                    _events.RemoveAll(e => e.Layer == NewSongLayer.Hands && (int)e.Step == s && e.Force < 0.8);
        }
    }
}
