namespace Spyro.Editor.Core.Music.NewSongs;

/// <summary>What makes a song spooky, the Spyro way: playful, with its groove. Measured in the games' own swamp, haunted and night
/// songs against all their others: they are no slower and no more often minor, but a tritone or a half tone sounds in the chord a
/// third more often, the bass creeps by half tones or stays while the chord above it moves, and the tune leaps over a tritone. The
/// sounds, the groove and the tune's own rhythm stay as they were; what changes is what they lead to.</summary>
public static partial class NewSongComposer
{
    private sealed partial class Writer
    {
        // ---------------------------------------------------------------------------------------------- chords

        /// <summary>Turns the mood's chords: a chord that stands still gets a dark one over the same bass in its second bar, the fourth
        /// goes minor, and the way home leads down a half tone. More of it at 2, with a bass that creeps down.</summary>
        private void Haunt(NewSongDice dice)
        {
            bool more = style.Spooky > 1;
            NewSongChord C(string text) => NewSongChord.Parse(text);
            string[] dark = dice.Chance(0.5) ? ["b2/1", "1dim"] : ["1dim", "b2/1"];
            void Bar1(int bar, string one, string? two = null) { _chords[2 * bar] = C(one); _chords[2 * bar + 1] = C(two ?? one); }
            foreach (var part in parts)
            {
                var was = Enumerable.Range(0, part.Bars).Select(b => _chords[2 * (part.Bar + b)]).ToArray();
                int still = 0;
                for (int b = 0; b < part.Bars; b++)
                {
                    int bar = part.Bar + b;
                    var chord = was[b];
                    bool minor = chord.Tones[1] == 3, again = b % 4 > 0 && was[b - 1].Root == chord.Root, home = (b + 1 < part.Bars ? was[b + 1] : _chords[2 * (bar + 1) % _chords.Length]).Root == 0;
                    switch (chord.Root)
                    {
                        case 0 when minor && again: Bar1(bar, dark[still++ % 2]); break;
                        case 0 when minor && more && b % 4 == 0: Bar1(bar, "1m", "1mmaj7"); break;
                        case 5 when !minor && again: if (more) Bar1(bar, "b5dim"); else Bar1(bar, "4m"); break;
                        case 5 when !minor && (more || b % 4 > 0): Bar1(bar, chord.Bass == 0 ? "4m/1" : "4m"); break;
                        case 7 when home && (more || b % 8 == 7 || b == part.Bars - 1): Bar1(bar, "57", "b27"); break;
                        case 7 when more && b % 4 == 1 && b + 2 < part.Bars && was[b + 1].Root == 8 && was[b + 2].Root == 7: Bar1(bar, "57"); Bar1(bar + 1, "b5dim"); Bar1(bar + 2, "4m", "b27"); b += 2; break;
                    }
                }
            }
            if (_chords[^1].Root == 0) _chords[^1] = C("b27");
        }

        // ---------------------------------------------------------------------------------------------- tune and bells

        /// <summary>Where the tune's answer lies: under its question, as far down as the instrument goes well.</summary>
        private double Below(double middle) => style.Spooky == 0 ? middle : Math.Max(Range(_instruments[NewSongLayer.Tune]).Low + 6, middle - 4 - 2 * style.Spooky);

        /// <summary>Two bells in the tune's rest, the second a tritone or a half tone under the first where the chord has one; they ring on.</summary>
        private void Toll(int bar, double high)
        {
            // (Both under one chord: nearer together where it is about to change.)
            int at = Rest(bar + 1), apart = 3, ends = (at / 8 + 1) * 8;
            if (at + apart >= ends && ChordAt(ends) != ChordAt(at)) (at, apart) = (ends - 4, 2);
            var chord = ChordAt(at);
            bool In(int p) => chord.Has(p - key) || ((p - key - chord.Bass) % 12 + 12) % 12 == 0;
            int top = (int)Math.Min(Math.Floor(high + 6), style.HighestBell), low = top - 12;
            var pairs = Enumerable.Range(low, 13).Where(In).SelectMany(a => new[] { 6, 1, 3, 4 }.Where(d => In(a - d)).Select(d => (High: a, Down: d))).ToList();
            if (pairs.Count == 0) return;
            var (first, down) = pairs.OrderBy(p => p.Down switch { 6 => 0, 1 => 1, _ => 2 }).ThenBy(p => Math.Abs(p.High - high)).First();
            Add(at, NewSongLayer.Answer, 0, first, 3, 0.62, -0.4);
            Add(at + apart, NewSongLayer.Answer, 0, first - down, 6, 0.55, 0.4);
        }

        /// <summary>The step in this bar at which the tune leaves most room: well after one of its notes, long before the next.</summary>
        private int Rest(int bar)
        {
            var notes = _events.Where(e => e.Layer == NewSongLayer.Tune && e.Force > 0.3 && e.Step >= (bar - 1) * Bar && e.Step < (bar + 2) * Bar).Select(e => e.Step).ToList();
            double Room(int at) => Math.Min(8, notes.Where(n => n > at - 0.5).Select(n => n - at).DefaultIfEmpty(8).Min()) + 1.2 * Math.Min(4, notes.Where(n => n <= at - 0.5).Select(n => at - n).DefaultIfEmpty(4).Min());
            return Enumerable.Range(2, 6).Select(i => bar * Bar + 2 * i).OrderByDescending(Room).ThenBy(at => at).First();
        }

        /// <summary>A note leans into the answer's last one (at 2 into the question's and every long one too) from the half tone under it.</summary>
        private void Lean()
        {
            var line = _events.Where(e => e.Layer == NewSongLayer.Tune && e.Force > 0.4).OrderBy(e => e.Step).ToList();
            for (int i = 1; i < line.Count; i++)
            {
                var (before, e) = (line[i - 1], line[i]);
                bool last = i + 1 == line.Count || line[i + 1].Step - e.Step > 6;
                if (e.Steps < 3 || !last && (style.Spooky < 2 || e.Steps < 4.5) || style.Spooky < 2 && (int)e.Step / Bar % 4 < 2) continue;
                if (e.Step - before.Step is < 1.9 or > 8 || before.Pitch == e.Pitch - 1) continue;
                int at = _events.IndexOf(before);
                _events[at] = line[i - 1] = before with { Steps = Math.Min(before.Steps, e.Step - 1 - before.Step) };
                _events.Add(e with { Step = e.Step - 1, Pitch = e.Pitch - 1, Steps = 0.85, Force = e.Force * 0.62 });
            }
        }

        // ---------------------------------------------------------------------------------------------- the hum, and the quiet bar

        /// <summary>The song's organ, low and quiet: the key note and its fifth, each held for as long as the chords allow it.</summary>
        private void Hum()
        {
            if (!_instruments.TryGetValue(NewSongLayer.Organ, out var organ) && !_instruments.TryGetValue(NewSongLayer.Pad, out organ)) return;
            _instruments[NewSongLayer.Hum] = organ;
            double low = 38 + ((key - 2) % 12 + 12) % 12;                       // the key note from D2 up
            if (style.Feel > 0 && low < 45) low += 12;                          // (over the bass where that has a riff to be heard)
            bool Fits(NewSongChord c, int above) => c.Has(above) || c.Bass == above || !c.Has(above + 1) && !c.Has(above + 11);
            foreach (int above in new[] { 0, 7 })
                for (int h = 0; h < _chords.Length;)
                {
                    int length = 0;
                    while (h + length < _chords.Length && Fits(_chords[h + length], above) && length < 16) length++;
                    if (length == 0) { h++; continue; }
                    var part = parts.Last(p => 2 * p.Bar <= h);
                    double force = (part.Letter is 'I' or 'K' ? 0.75 : 0.55) * (above == 0 ? 1 : 0.8) * (style.Spooky > 1 ? 1.15 : 1) * (style.Feel > 0 && part.Letter is not ('I' or 'K') ? 0.75 : 1);
                    if (length > 1) _events.Add(new(8 * h, NewSongLayer.Hum, 0, low + above, 8 * length - 0.2, force, above == 0 ? -0.1 : 0.2) { Swell = length > 3 ? 0.5 : 0.2 });
                    h += length;
                }
        }

        /// <summary>A bar in the breakdown (at 2 also one in the middle of the main part's second time) in which all but the hum, the held
        /// chord and one long bass note stop, until the drums pick up again on its last beat.</summary>
        private HashSet<int> Hush()
        {
            HashSet<int> hushed = [];
            foreach (var part in parts)
                if (part.Letter == 'K' && part.Bars >= 4) hushed.Add(part.Bar + 1);
                else if (style.Spooky > 1 && part.Letter == 'A' && part.Time == 1 && part.Bars >= 8) hushed.Add(part.Bar + 3);
            foreach (int bar in hushed)
            {
                double from = bar * Bar, to = from + Bar;
                bool moves = ChordAt(from + 8).Bass != ChordAt(from).Bass;
                for (int i = _events.Count - 1; i >= 0; i--)
                {
                    var e = _events[i];
                    if (e.Layer is NewSongLayer.Hum or NewSongLayer.Pad or NewSongLayer.Odd) continue;
                    if (e.Step >= from && e.Step < to)
                    {
                        if (e.Layer == NewSongLayer.Bass && (e.Step == from || moves && e.Step == from + 8)) _events[i] = e with { Steps = moves ? 7.9 : 15.8, Force = 0.5 };
                        else if (e.Step > from + 0.5 && !(_kit.ContainsKey(e.Layer) && e.Layer != NewSongLayer.Crunch && e.Step >= from + 12)) _events.RemoveAt(i);
                    }
                    else if (e.Step < from && e.Step + e.Steps > from + 1 && !_kit.ContainsKey(e.Layer)) _events[i] = e with { Steps = from + 1 - e.Step };
                }
            }
            return hushed;
        }
    }
}
