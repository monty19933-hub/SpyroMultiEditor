namespace Spyro.Editor.Core.Music.NewSongs;

/// <summary>Writes a brand-new song from its seed: speed, key and chords from its mood, a groove whose bass locks to the kick, a
/// running figure, hand drums, held chords, and a tune whose two-bar idea comes back, is answered and varied, laid out in parts
/// (start, main part, other part, breakdown and back) that lead round to the beginning. Built on what was measured in the three
/// games' songs: steady tempo, sixteenths with the eighths on top, snare on the second and fourth beat most often, a bass that
/// stays on the key note four tenths of the time and about one chord a bar. Nothing of a song is copied: only single hits and
/// notes are played (<see cref="NewSongTable"/>), and <see cref="NewSongCheck"/> proves no run of them follows its source.</summary>
public static partial class NewSongComposer
{
    /// <summary>The longest and shortest a song may be: it fits every song place the games free up.</summary>
    public const double LeastSeconds = 84, MostSeconds = 123;

    private static readonly (int Bars, string Form)[] Forms =
    [
        (36, "I4 A8 B8 K4 A8 B4"), (36, "A8 B8 K4 A8 C8"), (40, "I4 A8 A8 B8 K4 A8"), (40, "I4 A8 B8 K4 C8 A8"), (44, "I4 A8 A8 B8 K4 C4 A8"),
        (48, "I4 A8 B8 A8 C8 K4 A8"), (48, "I8 A8 A8 B8 K4 C4 A8"), (52, "I4 A8 A8 B8 K4 C8 A8 B4"), (56, "I4 A8 A8 B8 K4 C8 A8 B8"), (56, "I8 A8 B8 A8 K8 C8 A8"),
        (60, "I4 A8 A8 B8 A8 K8 C8 A8"), (64, "I8 A8 A8 B8 K8 C8 A8 B8"), (72, "I8 A8 A8 B8 A8 K8 C8 B8 A8"), (72, "I8 A8 B8 A8 C8 K8 A8 B8 A8"),
    ];

    private static readonly string[] FigureRhythms =
        ["x.x.x.x.x.x.x.x.", "x..x..x.x..x..x.", "x.xx.xx.x.xx.xx.", "xxx.xxx.xxx.xxx.", "x.x.xx.x.x.xx.x.", "x..x.x..x..x.x..", "xx.xx.xx.xx.xx.x", "x.xxx.x.x.xxx.x.", ".xx..xx..xx..xx."];
    private static readonly string[] SecondRhythms =
        ["..x...x...x...x.", "x..x..x.........", "....x.......x...", "x.....x.........", "..x..x....x..x..", "x.......x..x....", ".......x.......x"];
    private static readonly string[] TuneRhythms =
        ["x...x.x.x.......", "x..x..x...x.....", "x.x.x...x.x.x...", "..x.x.x.x...x...", "x.....x.x...x...", "x..x.x..x.......", "x...x...x..x..x.", "....x.x.x.x.x...", "x.xx..x...x.....", "x..x..x..x..x...", "x.x...x...x.x..."];
    private static readonly string[] SlowRhythms =
        ["x.......x.......", "x.......x...x...", "x...........x...", "x.....x.........", "x...x.......x...", "x.........x.x..."];

    private const int Bar = NewSongScore.StepsPerBar;

    public static NewSongScore Compose(NewSong song) => song.Kept ? Compose(song, NewSongStyle.Of(song.Mood)) : Compose(song, NewSongWays.Wider(NewSongStyle.Of(song.Mood), song.Mood), NewSongWays.Of(song));

    /// <summary>The song with its mood's settings given (the tests try the ones that can be turned), played plainly unless told how.</summary>
    internal static NewSongScore Compose(NewSong song, NewSongStyle style, NewSongWays? ways = null)
    {
        ways ??= NewSongWays.Plain;
        var dice = NewSongDice.For(song, 1);
        // Speed: calm songs from the slower half of the mood's, lively ones from the faster.
        int count = style.Tempos.Length;
        int at = song.Energy switch { NewSongEnergy.Calm => dice.Below((count + 1) / 2), NewSongEnergy.Lively => count - 1 - dice.Below((count + 1) / 2), _ => dice.Below(count) };
        double tempo = style.Tempos[at];
        var forms = ways == NewSongWays.Plain ? Forms : ways.Opening == NewSongOpening.Tune ? NewSongWays.TuneFirst : [.. Forms.Where(f => f.Form[0] == 'I'), .. NewSongWays.More];
        var fits = forms.Where(f => f.Bars * 240 / tempo is >= LeastSeconds and <= MostSeconds).ToList();
        var form = dice.Pick(fits);
        // A length of whole sectors; the speed moves by less than a thousandth to meet it.
        int sectors = (int)Math.Round(form.Bars * 240 / tempo * XaAudio.SampleRate / XaAudio.FramesPerSector);
        tempo = form.Bars * 240.0 * XaAudio.SampleRate / (sectors * (double)XaAudio.FramesPerSector);
        int key = dice.Below(12);
        string main = dice.Pick(style.Main);
        // Of the mood's scales, one that holds the main part's chords best.
        int Outside(int[] s) => NewSongChord.Run(main).Sum(c => c.Classes.Count(n => !s.Contains(n)));
        int least = style.Scales.Min(Outside);
        int[] scale = dice.Pick(style.Scales.Where(s => Outside(s) == least).ToList());
        List<NewSongPart> parts = [];
        int bar = 0;
        foreach (string p in form.Form.Split(' '))
        {
            int bars = p[1] - '0';
            parts.Add(new(p[0], bar, bars, parts.Count(q => q.Letter == p[0])));
            bar += bars;
        }
        // (Should three sounds in a row happen to follow the song they come from, other sounds are taken.)
        NewSongScore score;
        int attempt = 0;
        do score = new Writer(song, style, ways, tempo, form.Bars, key, scale, parts).Write(main, attempt);
        while (NewSongCheck.LongestCopiedRun(score) > NewSongCheck.LongestRun && ++attempt < 8);
        return score;
    }

    /// <summary>One song being written.</summary>
    private sealed partial class Writer(NewSong song, NewSongStyle style, NewSongWays ways, double tempo, int bars, int key, int[] scale, List<NewSongPart> parts)
    {
        private readonly List<NewSongEvent> _events = [];
        private readonly NewSongChord[] _chords = new NewSongChord[2 * bars];
        private readonly Dictionary<NewSongLayer, IReadOnlyList<NewSongHitPiece>> _kit = [];
        private readonly Dictionary<NewSongLayer, NewSongInstrument> _instruments = [];
        private double _swing;
        private int Busy => (int)song.Energy;

        /// <summary>A speedway drives; every other mood flows: measured against the games' own calm songs, what made ours jagged was a
        /// swing that was neither straight nor a shuffle, low drums and hard snares in uneven places, and fills that were new every
        /// time. So those moods swing in exact threes, ring their tune's notes into each other, keep the hard strokes on the groove's
        /// own places and bring a part's drums back as they were.</summary>
        private bool Flows => song.Mood != NewSongMood.Speedway;

        /// <summary>The one song its owner heard and chose to keep just as it was, the bass notes it was missing included
        /// (<c>--new-songs-free</c> holds it to that, note for note). Every other song has those notes.</summary>
        private bool AsHeard => song.AsHeard;

        /// <summary>How gently it is played: 0 a speedway's or a lively hard mood's way, 1 a lullaby's.</summary>
        private double Gentle => Flows ? Math.Clamp(style.Gentle + Busy switch { 0 => 0.3, 2 => -0.35, _ => 0 }, 0, 1) : 0;

        public NewSongScore Write(string mainRun, int attempt)
        {
            var dice = NewSongDice.For(song, 2);
            _swing = dice.Chance(style.Swing) ? Flows ? 1 / 3.0 : 0.16 + 0.17 * dice.Unit() : 0;
            ChooseSounds(NewSongDice.For(song, 3 + 100 * attempt));
            Chords(NewSongDice.For(song, 4), mainRun);
            if (style.Spooky > 0) Haunt(NewSongDice.For(song, 51));
            if (style.Feel > 0) Stay(NewSongDice.For(song, 57));
            if (style.Feel > 1) Lift(NewSongDice.For(song, 55));
            if (style.Feel > 0)
            {
                var riffs = NewSongDice.For(song, 52);
                _riffA = ThinkRiff(riffs, style.Spooky > 0, null, style.RiffNotes);
                _riffB = ThinkRiff(riffs, style.Spooky > 0, _riffA.Rhythm[0], style.RiffNotes);
                Kit(NewSongDice.For(song, 53));
            }
            else Drummer(NewSongDice.For(song, 5), NewSongDice.For(song, 25));
            if (ways.Band == NewSongBand.Airy) _alone.Clear();             // (no drums to have a bar to themselves)
            HandDrums(NewSongDice.For(song, 26));
            if (style.Feel > 0) RiffBass(); else Bass(NewSongDice.For(song, 7));
            Figures(NewSongDice.For(song, 8));
            if (style.Feel == 0) Riff(NewSongDice.For(song, 12));
            Pads(NewSongDice.For(song, 9));
            if (style.Sing > 0 && !song.Kept) Sing(NewSongDice.For(song, 59)); else Tune(NewSongDice.For(song, 10));
            if (Flows) Ring();
            Organ(NewSongDice.For(song, 33 + 100 * attempt));
            Crunch(NewSongDice.For(song, 38 + 100 * attempt));
            if (Flows) Clear();
            if (style.Spooky > 0) Hum();
            Settle();
            if (style.Feel > 0) Along();
            Arrange(NewSongDice.For(song, 14));
            Stops(NewSongDice.For(song, 13));
            Slides(NewSongDice.For(song, 29));
            if (style.Spooky > 0) Lean();
            OddSounds(NewSongDice.For(song, 30 + 100 * attempt));
            _events.RemoveAll(e => ways.Silent(e.Layer));                  // (who isn't in this song's band)
            var events = Humanise(NewSongDice.For(song, 11));
            return new(song, tempo, bars, key, scale, parts, _kit, _instruments, events, style.Room) { Chords = _chords, Style = style, Ideas = _ideas, Ways = ways };
        }

        // ---------------------------------------------------------------------------------------------- sounds

        private void ChooseSounds(NewSongDice dice)
        {
            NewSongGame[] games = [.. new[] { NewSongGame.Spyro1, NewSongGame.Spyro2, NewSongGame.YearOfTheDragon }.Where(g => song.Sounds.HasFlag(g))];
            NewSongGame Home() => games[games.Length == 1 ? 0 : dice.Weighted([.. games.Select(g => g == NewSongGame.Spyro1 ? 3.0 : 2.0)])];
            var drums = Home();
            NewSongHitPiece[] Of(NewSongRole role, NewSongGame game) => [.. NewSongTable.Hits.Where(h => h.Role == role && h.Game == game)];
            IReadOnlyList<NewSongHitPiece> Take(NewSongRole role, int n, NewSongGame game)
            {
                var from = Of(role, game).ToList();
                foreach (var g in games) if (from.Count == 0) from = [.. Of(role, g)];
                if (from.Count == 0 && role == NewSongRole.Cymbal) from = [.. games.SelectMany(g => Of(NewSongRole.OpenHat, g))];
                List<NewSongHitPiece> chosen = [];
                while (chosen.Count < n && from.Count > 0) { var p = dice.Pick(from); from.Remove(p); chosen.Add(p); }
                return chosen;
            }
            _kit[NewSongLayer.Kick] = Take(NewSongRole.Kick, 1, drums);
            var ghosts = Take(NewSongRole.Rim, 1, dice.Chance(0.7) ? drums : Home());
            _kit[NewSongLayer.Snare] = [.. Take(NewSongRole.Snare, 1, drums), .. ghosts];
            _kit[NewSongLayer.Hat] = Take(NewSongRole.Hat, 2, drums);
            _kit[NewSongLayer.OpenHat] = Take(NewSongRole.OpenHat, 1, drums);
            _kit[NewSongLayer.Shaker] = Take(NewSongRole.Shaker, 1, dice.Chance(0.6) ? drums : Home());
            _kit[NewSongLayer.Cymbal] = Take(NewSongRole.Cymbal, 1, drums);
            _kit[NewSongLayer.Tom] = Take(NewSongRole.Tom, 2, dice.Chance(0.6) ? drums : Home());
            _kit[NewSongLayer.Hands] = Take(NewSongRole.Conga, 3, dice.Chance(0.5) ? drums : Home());

            // A drummer's kit: more than one hat and drum, so no two hits in a row are the same recording.
            var more = NewSongDice.For(song, 24);
            IReadOnlyList<NewSongHitPiece> Fill(NewSongRole role, NewSongLayer layer, int n)
            {
                List<NewSongHitPiece> set = [.. _kit[layer]];
                var from = games.OrderBy(g => g == drums ? 0 : 1).SelectMany(g => Of(role, g)).Where(p => !set.Contains(p)).ToList();
                while (set.Count < n && from.Count > 0) { int own = from.Count(p => p.Game == drums); var p = from[more.Below(own > 0 ? own : from.Count)]; from.Remove(p); set.Add(p); }
                return set;
            }
            _kit[NewSongLayer.Snare] = [_kit[NewSongLayer.Snare][0], _kit[NewSongLayer.Snare][^1], _kit[NewSongLayer.Snare][0]];
            _kit[NewSongLayer.Hat] = [.. Fill(NewSongRole.Hat, NewSongLayer.Hat, 4).OrderBy(p => p.Frames)];
            _kit[NewSongLayer.OpenHat] = Fill(NewSongRole.OpenHat, NewSongLayer.OpenHat, 2);
            _kit[NewSongLayer.Tom] = Fill(NewSongRole.Tom, NewSongLayer.Tom, 3);
            _kit[NewSongLayer.Hands] = Fill(NewSongRole.Conga, NewSongLayer.Hands, 4);
            _kit[NewSongLayer.Splash] = [.. _kit[NewSongLayer.Cymbal], .. _kit[NewSongLayer.OpenHat]];

            HashSet<NewSongInstrument> used = [];
            NewSongInstrument Voice(NewSongKind kind, Func<NewSongInstrument, bool>? wanted = null)
            {
                var game = Home();
                var all = NewSongTable.Instruments.Where(i => i.Kind == kind && song.Sounds.HasFlag(i.Game) && !used.Contains(i) && (wanted?.Invoke(i) ?? true)).ToList();
                if (all.Count == 0) all = [.. NewSongTable.Instruments.Where(i => i.Kind == kind && song.Sounds.HasFlag(i.Game))];
                var here = all.Where(i => i.Game == game).ToList();
                var pick = dice.Pick(here.Count > 0 ? here : all);
                used.Add(pick);
                return pick;
            }
            static double Middle(NewSongInstrument i) => i.Notes.Average(n => n.Pitch);
            _instruments[NewSongLayer.Bass] = Voice(NewSongKind.Bass);
            var tune = dice.Weighted(style.Lead) switch { 0 => NewSongKind.Mallet, 1 => NewSongKind.Pluck, _ => NewSongKind.Sustain };
            if (style.Feel > 1 && tune == NewSongKind.Sustain) tune = song.Seed % 2 == 0 ? NewSongKind.Mallet : NewSongKind.Pluck;       // (a hook is struck or plucked)
            _instruments[NewSongLayer.Tune] = Voice(tune, i => i.Notes.Count >= 3 && Middle(i) > 62 && i.Notes.Max(n => n.Pitch) > 68);
            _instruments[NewSongLayer.Figure] = Voice(dice.Weighted(style.Figure) == 0 ? NewSongKind.Mallet : NewSongKind.Pluck, i => Middle(i) < 74);
            _instruments[NewSongLayer.Second] = Voice(dice.Chance(0.5) ? NewSongKind.Pluck : NewSongKind.Sustain);
            _instruments[NewSongLayer.Riff] = Voice(NewSongKind.Pluck, i => i.Notes.Min(n => n.Pitch) < 60);
            _instruments[NewSongLayer.Pad] = Voice(NewSongKind.Sustain, i => Middle(i) < 68);
            _instruments[NewSongLayer.Answer] = Voice(NewSongKind.Mallet, i => Middle(i) > 66);
            if (style.Sing <= 0 || song.Kept) return;
            // The middle part's tune has an instrument of another kind.
            var middle = NewSongDice.For(song, 60);
            NewSongKind[] kinds = [NewSongKind.Mallet, NewSongKind.Pluck, NewSongKind.Sustain];
            var own = _instruments[NewSongLayer.Tune].Kind;
            dice = middle;
            _instruments[NewSongLayer.Middle] = Voice(kinds[middle.Weighted([.. kinds.Select((k, i) => k == own || style.Feel > 1 && k == NewSongKind.Sustain ? 0 : style.Lead[i])])], i => i.Notes.Count >= 3 && Middle(i) > 62 && i.Notes.Max(n => n.Pitch) > 68);
        }

        // ---------------------------------------------------------------------------------------------- chords

        private void Chords(NewSongDice dice, string mainRun)
        {
            var main = NewSongChord.Run(mainRun);
            var other = NewSongChord.Run(dice.Pick(style.Other));
            var third = NewSongChord.Run(dice.Pick(style.Other));
            for (int tries = 0; tries < 6 && third.SequenceEqual(other); tries++) third = NewSongChord.Run(dice.Pick(style.Other));
            bool pedal = dice.Chance(0.5);
            foreach (var part in parts)
            {
                var run = part.Letter switch { 'B' => other, 'C' => third, 'K' when pedal => [main[0]], _ => main };
                for (int h = 0; h < 2 * part.Bars; h++) _chords[2 * part.Bar + h] = run[h % run.Length];
            }
            // The last bar leads back to the first chord.
            if (_chords[^1].Root == _chords[0].Root && _chords[^2].Root == _chords[0].Root)
                _chords[^1] = scale.Contains(10) ? NewSongChord.Parse(scale.Contains(1) ? "b2" : "b7") : NewSongChord.Parse("5sus4");
        }

        private NewSongChord ChordAt(double step) => _chords[Math.Clamp((int)(step / 8), 0, _chords.Length - 1)];

        private readonly Dictionary<string, int[]> _over = [];

        /// <summary>The seven pitch classes to play over a chord: the song's own scale when it holds the chord, else the real scale
        /// (major's or harmonic minor's seven notes, from any note) that holds the chord and shares most with the song's.</summary>
        private int[] ScaleOver(NewSongChord chord)
        {
            string name = chord.Lift + ":" + string.Join(',', chord.Classes);
            if (_over.TryGetValue(name, out var known)) return known;
            int[] own = chord.Lift == 0 ? scale : [.. scale.Select(n => (n + chord.Lift) % 12).Order()];
            if (chord.Classes.All(own.Contains)) return _over[name] = own;
            int[]? best = null;
            int most = -1;
            foreach (int[] family in new int[][] { [0, 2, 4, 5, 7, 9, 11], [0, 2, 3, 5, 7, 8, 11] })
                for (int from = 0; from < 12; from++)
                {
                    int[] notes = [.. family.Select(n => (n + from) % 12).Order()];
                    int shared = 2 * notes.Count(own.Contains) + (family[2] == 4 ? 1 : 0);
                    if (chord.Classes.All(notes.Contains) && shared > most) { most = shared; best = notes; }
                }
            return _over[name] = best ?? own;
        }

        // ---------------------------------------------------------------------------------------------- drums

        private void Add(double step, NewSongLayer layer, int sound, double pitch, double steps, double force, double pan) =>
            _events.Add(new(step, layer, sound, pitch, steps, Math.Clamp(force, 0.03, 1), pan));

        private static bool On(string rhythm, int step) => rhythm[step % rhythm.Length] == 'x';

        /// <summary><paramref name="hits"/> spread as evenly as they go over <paramref name="steps"/>, turned round by <paramref name="turn"/>.</summary>
        private static bool Even(int hits, int steps, int turn, int step) => (((step + turn) % steps + steps) % steps * hits) % steps < hits;

        // ---------------------------------------------------------------------------------------------- bass

        private void Bass(NewSongDice dice)
        {
            // The bass's idea: which of the kick's steps it plays, what it adds, and which note of the chord each is.
            string[] extras = ["..x...x...x...x.", "...x..x...x..x..", "..x.x.x...x.x...", "......x..x..x.x.", "..xx....x.x...x.", "....x.x...x.x.xx"];
            string addA = dice.Pick(extras), addB = dice.Pick(extras);
            int[] notesA = Line(dice), notesB = Line(dice);
            string kickA = Rhythm(NewSongLayer.Kick, 'A'), kickB = Rhythm(NewSongLayer.Kick, 'B');
            bool held = dice.Chance(0.35);
            double low = 28 + (key + 8) % 12 is var l && l > 37 ? l - 12 : l;   // the key note between E1 and D#2
            foreach (var part in parts)
            {
                bool other = part.Letter is 'B' or 'C', down = part.Letter == 'K';
                string kick = other ? kickB : kickA, add = other ? addB : addA;
                int[] notes = other ? notesB : notesA;
                for (int b = 0; b < part.Bars; b++)
                {
                    int at = (part.Bar + b) * Bar;
                    if (part.Letter == 'I' && b < part.Bars / 2 && ways.Opening != NewSongOpening.Bass)
                    {
                        // The start stands on long, quiet bass notes.
                        Add(at, NewSongLayer.Bass, 0, Near(low, ChordAt(at).Bass), ChordAt(at + 8).Bass == ChordAt(at).Bass ? 15.8 : 7.9, 0.42, 0);
                        if (Second(at)) Add(at + 8, NewSongLayer.Bass, 0, Near(low, ChordAt(at + 8).Bass), 7.9, 0.42, 0);
                        continue;
                    }
                    List<int> steps = [.. Enumerable.Range(0, Bar).Where(s => down ? s is 0 or 6 || s is 10 or 14 && (b % 2 == 1 || Busy == 2) : On(kick, s) || On(add, s) && (Busy > 0 || b % 2 == 1))];
                    if (!steps.Contains(8) && ChordAt(at + 8).Bass != ChordAt(at).Bass) { steps.Add(8); steps.Sort(); }
                    for (int i = 0; i < steps.Count; i++)
                    {
                        int s = steps[i], next = i + 1 < steps.Count ? steps[i + 1] : Bar;
                        var chord = ChordAt(at + s);
                        bool changes = s == 0 || s >= 8 && steps[i - 1] < 8 && chord.Bass != ChordAt(at).Bass;
                        double root = Near(low, chord.Bass);
                        int step = changes ? 0 : notes[(i + (b % 2) * 2) % notes.Length];
                        double pitch = root + step switch
                        {
                            1 => 12,
                            2 => chord.Has(chord.Bass + 7) ? 7 : 12,
                            3 => chord.Has(chord.Bass + 7) ? -5 : 0,
                            4 => ScaleOver(chord).Contains((chord.Bass + 10) % 12) ? 10 : 12,
                            5 => ScaleOver(chord).Contains((chord.Bass + 2) % 12) ? 2 : 0,
                            _ => 0,
                        };
                        // The last short note of a bar may step into the next bar's root.
                        var ahead = ChordAt(Math.Min(at + Bar, bars * Bar - 1));
                        if (i == steps.Count - 1 && s >= 13 && ahead.Bass != chord.Bass && dice.Chance(0.5))
                        {
                            double goal = Near(low, ahead.Bass);
                            pitch = goal + (goal > root ? -2 : 2);
                            if (style.Spooky > 0 || !ScaleOver(chord).Contains((((int)pitch - key) % 12 + 12) % 12)) pitch = goal + (goal > root ? -1 : 1);
                        }
                        while (pitch < 27) pitch += 12;
                        while (pitch > 50) pitch -= 12;
                        double length = next - s;
                        Add(at + s, NewSongLayer.Bass, 0, pitch, held || down || Gentle >= 0.5 ? length * 0.98 : Math.Min(length - Math.Clamp(0.2 * length, 0.15, 0.35), 5.5), s == 0 ? 0.95 : On(kick, s) ? 0.85 : 0.7, 0);
                    }
                }
            }
        }

        private static int[] Line(NewSongDice dice)
        {
            int[] line = new int[6];
            for (int i = 0; i < line.Length; i++) line[i] = dice.Weighted(4, 2.2, 1.8, 0.9, 1, 0.5);
            line[0] = 0;
            return line;
        }

        /// <summary>The kick's own rhythm (not its quiet strokes) in the first full bar of a part.</summary>
        private string Rhythm(NewSongLayer layer, char letter)
        {
            var part = parts.FirstOrDefault(p => p.Letter == letter) ?? parts.First(p => p.Letter == 'A');
            char[] r = new string('.', Bar).ToCharArray();
            foreach (var e in _events) if (e.Layer == layer && e.Force > 0.8 && (int)e.Step / Bar == part.Bar) r[(int)e.Step % Bar] = 'x';
            return new(r);
        }

        /// <summary>The pitch of class <paramref name="above"/> (semitones above the key note) nearest at or above <paramref name="low"/>'s octave.</summary>
        private static double Near(double low, int above) => above > 7 ? low + above - 12 : low + above;

        // ---------------------------------------------------------------------------------------------- figure, second, pads

        private static (double Low, double High) Range(NewSongInstrument instrument) => (instrument.Notes.Min(n => n.Pitch) - 7, instrument.Notes.Max(n => n.Pitch) + 7);

        /// <summary>Where a layer sits: the wanted middle, moved by octaves until the instrument reaches it.</summary>
        private double Centre(NewSongLayer layer, double wanted)
        {
            var (low, high) = Range(_instruments[layer]);
            return Math.Clamp(wanted, low + 7, Math.Max(low + 7, high - 7));
        }

        /// <summary>The chord's notes in rising order from the first at or above <paramref name="low"/>.</summary>
        private List<double> Ladder(NewSongChord chord, double low, int count)
        {
            List<double> notes = [];
            for (int p = (int)Math.Ceiling(low); notes.Count < count; p++) if (chord.Has(p - key)) notes.Add(p);
            return notes;
        }

        /// <summary>A short chord: three of its notes with the scale's seventh or ninth when it has none of its own.</summary>
        private List<double> Stab(NewSongChord chord, double low)
        {
            var notes = Ladder(chord, low, 3);
            if (chord.Tones.Count != 3) return notes;
            foreach (int above in (int)low % 2 == 0 ? new[] { 1, 2, 3 } : [2, 1, 3])
            {
                double extra = Walk(notes[^1], above, ScaleOver(chord));
                int apart(double n) => (((int)extra - (int)n) % 12 + 12) % 12;
                if (notes.Any(n => apart(n) is 0 or 1 or 11)) continue;
                notes.Add(extra);
                break;
            }
            return notes;
        }

        private void Figures(NewSongDice dice)
        {
            string rhythmA = dice.Pick(FigureRhythms), rhythmB = dice.Pick(FigureRhythms), second = dice.Pick(SecondRhythms), secondB = dice.Pick(SecondRhythms);
            int[] shapeA = Shape(dice), shapeB = Shape(dice);
            double centre = Centre(NewSongLayer.Figure, 62), centre2 = Centre(NewSongLayer.Second, 58);
            bool two = dice.Chance(0.45 + 0.2 * Busy);
            bool colour = dice.Chance(0.5);
            foreach (var part in parts)
            {
                bool other = part.Letter is 'B' or 'C';
                string rhythm = other ? rhythmB : rhythmA;
                int[] shape = other ? shapeB : shapeA;
                bool plays = part.Letter switch { 'C' => dice.Chance(0.6), _ => true };
                for (int b = 0; b < part.Bars; b++)
                    for (int s = 0, n = style.Feel > 1 ? 0 : b % 2 * 5; s < Bar; s++)
                    {
                        double at = (part.Bar + b) * Bar + s;
                        var chord = ChordAt(at);
                        if (plays && On(rhythm, s))
                        {
                            var ladder = Ladder(chord, centre - 6, 5);
                            if (colour) ladder[3] = Walk(ladder[2], 1, ScaleOver(chord));
                            Add(at, NewSongLayer.Figure, 0, ladder[shape[n % shape.Length]], 1.6, s % 8 == 0 ? 0.85 : s % 4 == 0 ? 0.7 : 0.55, -0.35);
                            n++;
                        }
                        // Short chords off the beat, from the second time round.
                        if (two && part.Letter != 'I' && (part.Letter != 'A' || part.Time > 0) && On(other ? secondB : second, s) && part.Letter != 'K')
                            foreach (double p in Stab(chord, centre2 - 5)) Add(at, NewSongLayer.Second, 0, p, 1.5, s == 0 ? 0.7 : 0.6, 0.4);
                    }
            }
        }

        /// <summary>A low riff between the bass and the figure: the bass's root an octave up with its neighbours, off the kick.</summary>
        private void Riff(NewSongDice dice)
        {
            if (!dice.Chance(0.55 + 0.15 * Busy)) return;
            string[] rhythms = ["x.xx..x.x.xx..x.", "..xx..xx..xx..xx", "x..xx..xx..xx.x.", "xx..x.x.xx..x.x.", ".xx.xx.x.xx.xx.x", "x.x.x.xxx.x.x.xx"];
            string rhythm = dice.Pick(rhythms);
            int[] line = [0, .. Enumerable.Range(0, 7).Select(_ => dice.Weighted(3, 1.2, 1.6, 1.4, 1))];
            double centre = Centre(NewSongLayer.Riff, 50);
            bool quietA = dice.Chance(0.4);
            foreach (var part in parts)
            {
                if (part.Letter == 'I' && part.Bars == 4 || part.Letter == 'A' && part.Time == 0 && quietA) continue;
                for (int b = 0; b < part.Bars; b++)
                    for (int s = 0, n = 0; s < Bar; s++)
                    {
                        if (!On(rhythm, s)) continue;
                        int at = (part.Bar + b) * Bar + s;
                        var chord = ChordAt(at);
                        double root = Ladder(new(chord.Bass, [0], chord.Bass), centre - 6, 1)[0];
                        double pitch = line[n++ % line.Length] switch { 1 => root + 12, 2 => Walk(root, 4, ScaleOver(chord)), 3 => Walk(root, -1, ScaleOver(chord)), 4 => Walk(root, 2, ScaleOver(chord)), _ => root };
                        if (s % 8 == 0 && !chord.Has((int)pitch - key)) pitch = root;
                        Add(at, NewSongLayer.Riff, 0, pitch, 1.3, s % 8 == 0 ? 0.8 : s % 2 == 0 ? 0.62 : 0.5, 0.15);
                    }
            }
        }

        /// <summary>Takes out the accompaniment's notes that would rub against the tune, or against each other.</summary>
        private void Settle()
        {
            NewSongLayer[] order = [NewSongLayer.Tune, NewSongLayer.Bass, NewSongLayer.Hum, NewSongLayer.Pad, NewSongLayer.Answer, NewSongLayer.Organ, NewSongLayer.Figure, NewSongLayer.Riff, NewSongLayer.Second];
            List<NewSongEvent>[] kept = [.. Enumerable.Range(0, bars + 2).Select(_ => new List<NewSongEvent>())];
            HashSet<NewSongEvent> gone = [];
            foreach (var layer in order)
                foreach (var e in _events.Where(e => e.Layer == layer).ToList())
                {
                    double end = e.Step + e.Steps;
                    bool rubs = false;
                    for (int b = (int)e.Step / Bar; b <= Math.Min(bars, (int)end / Bar) && !rubs; b++)
                        rubs = kept[b].Any(o => o.Layer != e.Layer && o.Step < end - 0.6 && e.Step < o.Step + o.Steps - 0.6 && NewSongCheck.Rubs(_chords, key, o, e));
                    if (rubs) { gone.Add(e); if (layer != NewSongLayer.Bass) continue; }
                    if (rubs)
                    {
                        // The bass is never missing: it goes to the chord's own bass note instead.
                        var root = e with { Pitch = e.Pitch + Nearest(((ChordAt(e.Step).Bass + key - (int)e.Pitch) % 12 + 12) % 12) };
                        // (One that already is that note simply stays.)
                        // The tune gives way: a note ringing on from before ends there, one that starts over it moves the half tone to it.
                        if (!AsHeard)
                            foreach (var o in kept.Skip((int)e.Step / Bar).Take(Math.Min(bars, (int)end / Bar) - (int)e.Step / Bar + 1).SelectMany(k => k).Where(o => o.Layer == NewSongLayer.Tune).Distinct().ToList())
                            {
                                if (Math.Min(o.Step + o.Steps, end) - Math.Max(o.Step, e.Step) <= 1.1 || !NewSongCheck.Rubs(_chords, key, o, root)) continue;
                                var way = o.Step < e.Step - 0.5 ? o with { Steps = Math.Max(0.5, e.Step - o.Step) } : o with { Pitch = o.Pitch + Nearest((((int)root.Pitch - (int)o.Pitch) % 12 + 12) % 12) };
                                _events[_events.IndexOf(o)] = way;
                                foreach (var k in kept) for (int i = 0; i < k.Count; i++) if (k[i] == o) k[i] = way;
                            }
                        if (!AsHeard && root == e) { gone.Remove(e); for (int b = (int)e.Step / Bar; b <= Math.Min(bars, (int)end / Bar); b++) kept[b].Add(e); continue; }
                        _events.Add(root);
                        for (int b = (int)e.Step / Bar; b <= Math.Min(bars, (int)end / Bar); b++) kept[b].Add(root);
                        continue;
                    }
                    for (int b = (int)e.Step / Bar; b <= Math.Min(bars, (int)end / Bar); b++) kept[b].Add(e);
                }
            _events.RemoveAll(gone.Contains);
        }

        /// <summary>Whether the bar's second half needs a long bass note of its own.</summary>
        private bool Second(int bar) => !AsHeard && ChordAt(bar + 8).Bass != ChordAt(bar).Bass;

        private static int Nearest(int up) => up > 6 ? up - 12 : up;

        /// <summary>Gives every part its own size: the start builds up from one or two layers, the first main part keeps something back,
        /// the breakdown is thin and soft and grows again, the last time round has everything.</summary>
        private void Arrange(NewSongDice dice)
        {
            var starts = dice.Below(3);                       // what the song begins with: the figure, the riff, or the drums alone
            var kept = dice.Pick([NewSongLayer.Riff, NewSongLayer.Figure, NewSongLayer.Pad, NewSongLayer.Second]);
            var thin = dice.Pick([NewSongLayer.Figure, NewSongLayer.Riff, NewSongLayer.Bass]);
            if (style.Feel > 0 && thin == NewSongLayer.Bass) thin = NewSongLayer.Figure;
            bool airy = dice.Chance(0.5);
            double soft = 0.45 + 0.2 * dice.Unit();
            HashSet<NewSongEvent> gone = [];
            for (int i = 0; i < _events.Count; i++)
            {
                var e = _events[i];
                if (e.Layer == NewSongLayer.Pad && e.Force < 0.5 || e.Layer == NewSongLayer.Hum) continue;       // (the bed stays under everything)
                int bar = (int)e.Step / Bar;
                if (ways.Opening != NewSongOpening.Groove && parts[0].Letter == 'I' && bar < parts[0].Bars)
                {
                    // It opens its own way: who waits is silent, who opens it plays out.
                    double through = e.Step / (parts[0].Bars * Bar);
                    if (ways.Waits(e.Layer, through)) gone.Add(e);
                    else _events[i] = e with { Force = e.Force * (0.8 + 0.2 * through), Forward = ways.Forward * (1 - through) };
                    continue;
                }
                if (style.Feel > 0 && e.Layer == NewSongLayer.Bass && _alone.Contains(bar)) continue;                          // (its riff goes on with the drums)
                if (_alone.Contains(bar) && e.Layer is not (NewSongLayer.Tune or NewSongLayer.Pad) && (e.Layer == NewSongLayer.Crunch || !_kit.ContainsKey(e.Layer)))
                {
                    // The drums' own bar: of the others only one long bass note stays.
                    if (e.Layer == NewSongLayer.Bass && (int)e.Step % Bar == 0) _events[i] = e with { Steps = ChordAt(e.Step + 8).Bass == ChordAt(e.Step).Bass ? 15.8 : 7.9, Force = 0.42 };
                    else if (e.Layer == NewSongLayer.Bass && (int)e.Step % Bar == 8 && Second(bar * Bar)) _events[i] = e with { Steps = 7.9, Force = 0.42 };
                    else gone.Add(e);
                    continue;
                }
                var part = parts.First(p => bar >= p.Bar && bar < p.Bar + p.Bars);
                double into = (e.Step - part.Bar * Bar) / (part.Bars * Bar), force = 1;
                bool drop = false;
                switch (part.Letter)
                {
                    case 'I':
                        drop = into < 0.5 && (e.Layer is NewSongLayer.Second || e.Layer == NewSongLayer.Figure && starts != 0 || e.Layer == NewSongLayer.Riff && starts != 1
                            || starts != 2 && e.Layer is NewSongLayer.Hat or NewSongLayer.Shaker or NewSongLayer.OpenHat && into < 0.25);
                        force = 0.55 + 0.4 * into;
                        if (style.FullStart > 0) (drop, force) = (drop && e.Layer != NewSongLayer.Figure, force + (1 - force) * style.FullStart);
                        break;
                    case 'A' when part.Time == 0:
                        drop = e.Layer == kept || e.Layer == NewSongLayer.Second || e.Layer == NewSongLayer.Shaker && into < 0.5 && !Flows;
                        force = e.Layer == NewSongLayer.Tune ? 0.95 : e.Layer == NewSongLayer.Shaker && into < 0.5 ? 0.6 : 0.85;   // (soft at first, where it flows)
                        break;
                    case 'B' when part.Time == 0:
                        drop = airy && into < 0.5 && e.Layer is NewSongLayer.Riff or NewSongLayer.Figure && e.Layer != kept;
                        if (drop && Flows) (drop, force) = (false, 0.5);
                        break;
                    case 'K':
                        // (A breakdown without its bass line keeps one long note a bar.)
                        if (thin == NewSongLayer.Bass && e.Layer == thin && into < 0.75 && (int)e.Step % Bar == 0) { _events[i] = e with { Steps = ChordAt(e.Step + 8).Bass == ChordAt(e.Step).Bass ? 15.8 : 7.9, Force = 0.42 }; continue; }
                        if (thin == NewSongLayer.Bass && e.Layer == thin && into < 0.75 && (int)e.Step % Bar == 8 && Second(bar * Bar)) { _events[i] = e with { Steps = 7.9, Force = 0.42 }; continue; }
                        drop = e.Layer == thin && into < 0.75 || e.Layer == NewSongLayer.Second || e.Layer == NewSongLayer.Riff && thin != NewSongLayer.Figure && into < 0.5;
                        force = soft + (1 - soft) * into * into;
                        if (e.Layer == NewSongLayer.Organ || _kit.ContainsKey(e.Layer)) force = Math.Max(force, 0.85);
                        // (Drums and bass alone at first, where the bass has a riff.)
                        if (style.Feel > 0) (drop, force) = (drop || into < 0.5 && e.Layer != NewSongLayer.Bass && (e.Layer == NewSongLayer.Crunch || !_kit.ContainsKey(e.Layer)), e.Layer == NewSongLayer.Bass ? 0.95 : force);
                        break;
                    case 'C':
                        drop = e.Layer == NewSongLayer.Riff && !airy;
                        force = 0.95;
                        break;
                }
                if (drop) gone.Add(e);
                else if (force < 1) _events[i] = e with { Force = e.Force * force };
            }
            _events.RemoveAll(gone.Contains);
        }

        /// <summary>A breath before a new part: in some songs everything but the drums' fill stops for the last beat or half beat.</summary>
        private void Stops(NewSongDice dice)
        {
            int length = dice.Pick([2, 3, 4, 4]);
            HashSet<int> bars = [];
            foreach (var part in parts.Skip(1)) if (part.Letter != 'I' && dice.Chance((part.Letter is 'K' ? 0.4 : 0.55) * (1 - 0.7 * Gentle))) bars.Add(part.Bar);
            for (int i = _events.Count - 1; i >= 0; i--)
            {
                var e = _events[i];
                if (e.Layer == NewSongLayer.Hum) continue;
                bool drum = _kit.ContainsKey(e.Layer);
                foreach (int bar2 in bars)
                {
                    double from = bar2 * Bar - length, to = bar2 * Bar;
                    if (e.Layer == NewSongLayer.Tune && style.Sing > 0 && !song.Kept) break;                                       // (the tune leads in alone)
                    if (e.Step >= from && e.Step < to && (!drum || e.Layer is NewSongLayer.Hat or NewSongLayer.Shaker or NewSongLayer.Hands or NewSongLayer.OpenHat or NewSongLayer.Crunch)) { _events.RemoveAt(i); break; }
                    if (!drum && e.Step < from && e.Step + e.Steps > from - 0.3) { _events[i] = e with { Steps = Math.Max(0.5, from - e.Step - 0.3) }; break; }
                }
            }
        }

        /// <summary>A running figure's path over five rungs of a chord: eight or twelve places, never three alike.</summary>
        private static int[] Shape(NewSongDice dice)
        {
            int[][] shapes = [[0, 1, 2, 3, 2, 1, 2, 3], [0, 2, 1, 3, 2, 4, 3, 1], [0, 3, 1, 3, 2, 3, 1, 3], [4, 2, 3, 1, 2, 0, 1, 2], [0, 2, 4, 2, 3, 1, 2, 1], [0, 1, 3, 1, 0, 1, 4, 1], [2, 0, 3, 0, 4, 0, 3, 0]];
            int[] shape = [.. dice.Pick(shapes)];
            for (int i = 1; i < shape.Length; i++) if (dice.Chance(0.2)) shape[i] = dice.Below(5);
            return shape;
        }

        private void Pads(NewSongDice dice)
        {
            bool layer = dice.Chance(style.Pads);
            double centre = Centre(NewSongLayer.Pad, 61);
            List<double>? before = null;
            Dictionary<(char, int, NewSongChord), List<double>> hands = [];
            foreach (var part in parts)
            {
                bool plays = layer && part.Letter switch { 'I' => dice.Chance(0.4), 'A' => part.Time > 0 || dice.Chance(0.4), _ => true };
                for (int h = 2 * part.Bar; h < 2 * (part.Bar + part.Bars);)
                {
                    var chord = _chords[h];
                    int length = 1;
                    while (h + length < 2 * (part.Bar + part.Bars) && length < 4 && _chords[h + length] == chord) length++;
                    // Of the ways to lay the chord out, the one that moves least from the one before.
                    var ways = Enumerable.Range(0, 4).Select(i => Ladder(chord, centre - 8 + 2 * i, 3)).ToList();
                    var place = (part.Letter, (h - 2 * part.Bar) % 8, chord);
                    var voicing = Flows && hands.TryGetValue(place, out var known) ? known : before == null ? ways[1] : ways.OrderBy(w => w.Zip(before, (a, c) => Math.Abs(a - c)).Sum() + Math.Abs(w.Average() - centre) * 0.4).First();
                    for (int v = 0; v < voicing.Count; v++) _events.Add(new(8 * h, NewSongLayer.Pad, 0, voicing[v], 8 * length - 0.1, plays ? 0.7 : 0.26, (v - 1) * 0.3) { Swell = !plays ? 0 : h + length >= 2 * (part.Bar + part.Bars) ? 0.7 : length >= 2 ? 0.35 : 0 });
                    before = hands[place] = voicing;
                    h += length;
                }
            }
        }

        // ---------------------------------------------------------------------------------------------- tune

        /// <summary>One idea: steps within its bars, how far each note is from the first in scale steps, and their lengths.</summary>
        private sealed record Idea(int[] Steps, int[] Path, double[] Lengths);

        /// <summary>Draws many ideas and keeps the most singable: a few different notes, small steps with a leap or two, one repeated.</summary>
        private static Idea Think(NewSongDice dice, string[] rhythms, int bars, bool answer)
        {
            Idea? best = null;
            double most = double.MinValue;
            string first = dice.Pick(rhythms), second = dice.Chance(0.4) ? first : dice.Pick(rhythms);
            List<int> steps = [.. Enumerable.Range(0, Bar).Where(s => On(first, s))];
            if (bars > 1) steps.AddRange(Enumerable.Range(0, answer ? 9 : 12).Where(s => On(second, s)).Select(s => s + Bar));
            int n = steps.Count;
            double[] lengths = [.. steps.Select((s, i) => Math.Min(i + 1 < n ? steps[i + 1] - s : bars * Bar - s, 8) * 0.92)];
            for (int t = 0; t < 40; t++)
            {
                int[] path = new int[n];
                int leap = 0, leaps = 0, same = 0;
                for (int i = 1; i < n; i++)
                {
                    int move = dice.Weighted(1.6, 5, 2, 0.8, 0.5) * (dice.Chance(0.5) ? 1 : -1);
                    if (Math.Abs(leap) > 2) move = -Math.Sign(leap);          // a leap is answered by a step back
                    if (Math.Abs(path[i - 1] + move) > 5) move = -move;
                    path[i] = path[i - 1] + move;
                    leap = move; if (Math.Abs(move) > 1) leaps++; if (move == 0) same++;
                }
                int range = path.Max() - path.Min(), kinds = path.Distinct().Count();
                double score = -Math.Abs(range - 5) * 0.8 - Math.Abs(kinds - 4) * 0.7 - Math.Abs(leaps - 2) * 0.6 - Math.Max(0, same - 2) - Math.Abs(path[^1]) * (answer ? 0.8 : 0.15) + dice.Unit();
                // Two halves that begin alike are easier to remember.
                int half = steps.FindIndex(s => s >= Bar);
                if (half > 2 && path[1] - path[0] == path[Math.Min(n - 1, half + 1)] - path[half]) score += 1.2;
                if (score > most) { most = score; best = new([.. steps], path, lengths); }
            }
            return best!;
        }

        private void Tune(NewSongDice dice)
        {
            bool slowB = dice.Chance(0.55);
            var a1 = Think(dice, TuneRhythms, 2, false); var a2 = Think(dice, TuneRhythms, 2, true);
            var b1 = Think(dice, slowB ? SlowRhythms : TuneRhythms, 2, false); var b2 = Think(dice, slowB ? SlowRhythms : TuneRhythms, 2, true);
            var c1 = Think(dice, TuneRhythms, 1, false);
            double centre = Centre(NewSongLayer.Tune, 74), centreB = Centre(NewSongLayer.Tune, slowB ? 71 : 77), high = Centre(NewSongLayer.Answer, 82);
            int a = dice.Weighted(5, 2, 3), b = dice.Weighted(3, 4, 3);       // where in the chord each idea starts
            bool echo = dice.Chance(0.4);
            var hooks = NewSongDice.For(song, 54);
            Idea hook = Think(hooks, HookRhythms, 1, false), back = Think(hooks, HookAnswers, 1, true);
            string plan = hooks.Pick(["hhua", "haha", "hhha", "hhua"]);
            foreach (var part in parts)
            {
                if (part.Letter is 'I' or 'K')
                {
                    // The answer's bells hint at the tune in a breakdown, or open the song with it.
                    bool opens = part.Letter == 'I' && ways.Opening == NewSongOpening.Bells;
                    if (part.Letter == 'K' || part.Bars == 8 && dice.Chance(0.5) || opens)
                        for (int bar2 = part.Letter == 'I' && !opens ? 4 : 0; bar2 + 2 <= part.Bars; bar2 += 2) Play(a1, part.Bar + bar2, NewSongLayer.Answer, high, a, opens ? 0.8 : 0.6, opens ? 0 : 0.35, bar2 % 4 == 2 ? 6 : 99, 0);
                    continue;
                }
                bool main = part.Letter == 'A';
                var (one, two) = main ? (a1, a2) : (b1, b2);
                double middle = main ? centre : centreB;
                int start = main ? a : b;
                if (main && style.Feel > 1) { Hook(part, hook, back, plan, centre, start, high); continue; }
                if (part.Letter == 'C')
                {
                    for (int q = 0; q < part.Bars; q++)
                        if (q % 4 != 3) Play(c1, part.Bar + q, q % 2 == 0 ? NewSongLayer.Tune : NewSongLayer.Answer, q % 2 == 0 ? centre : high, start, q % 2 == 0 ? 0.85 : 0.7, q % 2 == 0 ? 0.1 : -0.35, 99, 0);
                        else Play(a2, part.Bar + q, NewSongLayer.Tune, centre, 0, 0.8, 0.1, Flows ? Math.Min(5, a2.Steps.Count(s => s < Bar)) : 5, 0);   // (its own bar only: the next part's tune has begun)
                    continue;
                }
                for (int q = 0; q + 2 <= part.Bars; q += 2)
                {
                    bool reply = q % 4 == 2;
                    // Idea, answer, idea again, answer that comes home; the later times round are ornamented (in a gentle song they come back plain).
                    int change = part.Time > 0 && q >= 4 ? !Flows ? part.Time : Gentle < 0.5 ? 1 : 0 : 0;
                    Play(reply ? two : one, part.Bar + q, NewSongLayer.Tune, reply ? Below(middle) : middle, start, main ? 0.9 : 0.85, 0.1, 99, change, home: q == part.Bars - 2);
                    if (part.Time > 0 && Busy > 0 && !main) Play(reply ? two : one, part.Bar + q, NewSongLayer.Answer, high, start, 0.4, -0.3, 99, 0);
                    // Call and answer: bells in the gap after the idea.
                    if (style.Spooky > 0) { if (!reply && q % 8 == 4) Toll(part.Bar + q, high); }
                    else if (main && (part.Time > 0 || Busy == 2) && !reply) Gap(dice, one, part.Bar + q, high);
                }
            }
            if (echo)
                foreach (var e in _events.Where(e => e.Layer == NewSongLayer.Tune).ToList())
                    if (e.Step + 3 < bars * Bar && ChordAt(e.Step + 3).Has((int)e.Pitch - key)
                        && !_events.Any(o => o.Layer == NewSongLayer.Tune && o.Step < e.Step + 3 + e.Steps && e.Step + 3 < o.Step + o.Steps && Math.Abs(o.Pitch - e.Pitch) is 1 or 2 or 11 or 13)) Add(e.Step + 3, NewSongLayer.Tune, 0, e.Pitch, e.Steps * 0.7, e.Force * 0.3, -0.5);
        }

        /// <summary>Plays an idea over the chords at <paramref name="bar"/>. Of all ways through the scale it takes the one nearest the
        /// idea's own shape whose strong and long notes are in the chord, with no awkward leaps, inside the instrument's reach.</summary>
        private void Play(Idea idea, int bar, NewSongLayer layer, double middle, int rung, double force, double pan, int notes, int ornament, bool home = false)
        {
            // (Where it flows a phrase that comes home is the same phrase until its last three notes.)
            int[] plain = home && Flows ? Way(idea, bar, layer, middle, rung, notes, false, []) : [], path = Way(idea, bar, layer, middle, rung, notes, home, plain);
            for (int i = 0; i < path.Length; i++)
            {
                int step = bar * Bar + idea.Steps[i];
                bool strong = idea.Steps[i] % 8 == 0 || idea.Lengths[i] >= 3;
                bool Turns(int n) => ornament > 0 && n > 0 && n < path.Length && idea.Lengths[n] >= 3 && idea.Steps[n] - idea.Steps[n - 1] > 1;
                Add(step, layer, 0, path[i], idea.Lengths[i] - (Turns(i + 1) ? 1 : 0), force * (strong ? 1 : 0.84), pan);
                // Ornaments the later times: a quick neighbour before a long note.
                if (Turns(i))
                    Add(step - 1, layer, 0, Walk(path[i], ornament % 2 == 0 ? 1 : -1, ScaleOver(ChordAt(step))), 0.9, force * 0.6, pan);
            }
        }

        private int[] Way(Idea idea, int bar, NewSongLayer layer, double middle, int rung, int notes, bool home, int[] plain)
        {
            int count = 0;
            while (count < Math.Min(notes, idea.Steps.Length) && bar * Bar + idea.Steps[count] < bars * Bar) count++;
            if (count == 0) return [];
            var (low, high) = Range(_instruments[layer]);
            low = Math.Max(low, middle - 10); high = Math.Min(high, middle + 11);
            if (layer == NewSongLayer.Answer) high = Math.Min(high, style.HighestBell);
            int[][] choices = new int[count][];
            double[][] costs = new double[count][];
            int[][] before = new int[count][];
            for (int i = 0; i < count; i++)
            {
                int step = bar * Bar + idea.Steps[i];
                var chord = ChordAt(step);
                int[] over = ScaleOver(chord);
                choices[i] = [.. Enumerable.Range((int)Math.Ceiling(low), Math.Max(1, (int)Math.Floor(high) - (int)Math.Ceiling(low) + 1)).Where(p => over.Contains(((p - key) % 12 + 12) % 12))];
                bool strong = idea.Steps[i] % 8 == 0 || idea.Lengths[i] >= 3 || i == count - 1;
                double wanted = i == 0 ? Ladder(chord, middle - 4, 3)[rung] : 0;
                costs[i] = new double[choices[i].Length];
                before[i] = new int[choices[i].Length];
                for (int c = 0; c < choices[i].Length; c++)
                {
                    int p = choices[i][c];
                    bool inside = chord.Has(p - key);
                    double own = (inside ? 0 : strong ? idea.Lengths[i] >= 3 ? 4 : 2.6 : 0) + 0.04 * Math.Abs(p - middle);
                    if (strong && !inside && chord.Has(p - 1 - key)) own += 3;            // a semitone over a note of the chord rubs
                    // (So does one a semitone under it that rings on to the next note, and a hook would do it again in every other bar.)
                    if (style.Feel > 1 && style.Spooky == 0 && !inside && chord.Has(p + 1 - key) && (i + 1 < count ? idea.Steps[i + 1] - idea.Steps[i] : idea.Lengths[i]) >= 3) own += strong ? 3 : 5;
                    if (i < plain.Length - 3 && p != plain[i]) own += 6;
                    if (home && i == count - 1) own += ((p - key - chord.Root) % 12 + 12) % 12 == 0 ? 0 : inside ? 3 : 8;
                    if (i == 0) { costs[i][c] = own + 0.5 * Math.Abs(p - wanted); continue; }
                    double best = double.MaxValue;
                    for (int q = 0; q < choices[i - 1].Length; q++)
                    {
                        int move = p - choices[i - 1][q], shape = idea.Path[i] - idea.Path[i - 1];
                        double cost = costs[i - 1][q] + 0.6 * Math.Abs(move - 1.72 * shape) + (Math.Sign(move) != Math.Sign(shape) ? 1.2 : 0);
                        int size = Math.Abs(move);
                        if (size == 6 && style.Spooky > 0) cost += 0.4 * (1 - style.Spooky); else if (size is 6 or 10 or 11 || size > 12) cost += 2.5; else if (size > 7) cost += 1;
                        if (!inside && size > 2) cost += 1;                              // a passing note is reached by a step
                        if (cost < best) { best = cost; before[i][c] = q; }
                    }
                    costs[i][c] = best + own;
                }
            }
            int[] path = new int[count];
            int at = Array.IndexOf(costs[^1], costs[^1].Min());
            for (int i = count - 1; i >= 0; i--) { path[i] = choices[i][at]; at = before[i][at]; }
            return path;
        }

        private void Gap(NewSongDice dice, Idea idea, int bar, double high)
        {
            int last = idea.Steps[^1] + 2, from = bar * Bar + Math.Max(last + 1, 2 * Bar - 6);
            for (int i = 0, s = from; s < (bar + 2) * Bar && i < 4; s += 1 + dice.Below(2), i++)
            {
                double bell = Ladder(ChordAt(s), high - 5, 4)[(i * 2 + bar) % 4];
                Add(s, NewSongLayer.Answer, 0, bell > style.HighestBell ? bell - 12 : bell, 2, 0.55 + 0.05 * i, -0.4);
            }
        }

        private double Walk(double from, int degrees, int[] over)
        {
            int pitch = (int)from, sign = Math.Sign(degrees);
            for (int left = Math.Abs(degrees); left > 0;)
            {
                pitch += sign;
                if (over.Contains(((pitch - key) % 12 + 12) % 12)) left--;
            }
            return pitch;
        }

        // ---------------------------------------------------------------------------------------------- hands of a player

        /// <summary>Where a place in straight time lies in the song's own: of every two sixteenths the first is the longer one, and what
        /// lies between them moves along, so every hand and every note's end keeps the same time.</summary>
        private double Swung(double step)
        {
            double pair = Math.Floor(step / 2) * 2, into = step - pair;
            return pair + (into < 1 ? into * (1 + _swing) : 1 + _swing + (into - 1) * (1 - _swing));
        }

        /// <summary>Lets the tune's notes ring into each other: each is held until the next one, or until its chord has gone.</summary>
        private void Ring()
        {
            foreach (var layer in new[] { NewSongLayer.Tune, NewSongLayer.Answer })
            {
                var line = Enumerable.Range(0, _events.Count).Where(i => _events[i].Layer == layer).OrderBy(i => _events[i].Step).ToList();
                for (int k = 0; k < line.Count; k++)
                {
                    var e = _events[line[k]];
                    double most = Math.Min(e.Step + (style.Sing > 0 && !song.Kept ? 7 : 12), bars * Bar), end = most;      // (a tune that sings takes a breath)
                    for (int n = k + 1; n < line.Count; n++) if (_events[line[n]].Step > e.Step + 0.1 && (_events[line[n]].Force > 0.4 || e.Force <= 0.4)) { end = Math.Min(most, _events[line[n]].Step); break; }
                    // (A note of the next chord may go on; another ends with its own.)
                    for (double s = Math.Floor(e.Step / 8) * 8 + 8; s < end; s += 8) if (!ChordAt(s).Has((int)e.Pitch - key)) { end = Math.Max(s, e.Step + e.Steps); break; }
                    _events[line[k]] = e with { Steps = Math.Max(0.5, Math.Max(e.Steps, end - e.Step)), Ring = style.Spooky > 0 && layer == NewSongLayer.Answer ? 0.9 : 0.28 + 0.22 * Gentle };
                }
            }
        }

        /// <summary>Keeps the accompaniment's chords out of the tune's way: a note that would sound beside a sounding note of the tune, or
        /// over it, goes an octave down, or away.</summary>
        private void Clear()
        {
            var tune = _events.Where(e => e.Layer == NewSongLayer.Tune && e.Force > 0.4).ToList();
            List<NewSongEvent>[] near = [.. Enumerable.Range(0, bars + 2).Select(b => tune.Where(t => t.Step < (b + 1) * Bar && t.Step + t.Steps > b * Bar).ToList())];
            for (int i = _events.Count - 1; i >= 0; i--)
            {
                var e = _events[i];
                if (e.Layer is not (NewSongLayer.Organ or NewSongLayer.Second)) continue;
                double end = e.Step + e.Steps;
                bool Crosses(double pitch)
                {
                    for (int b = (int)e.Step / Bar; b <= Math.Min(bars, (int)end / Bar); b++)
                        if (near[b].Any(t => t.Step < end - 0.3 && e.Step < t.Step + t.Steps - 0.3 && pitch > t.Pitch - 3)) return true;
                    return false;
                }
                if (!Crosses(e.Pitch)) continue;
                if (e.Pitch - 12 < 48 || Crosses(e.Pitch - 12) || _events.Any(o => o.Layer == e.Layer && Math.Abs(o.Step - e.Step) < 0.1 && Math.Abs(o.Pitch - e.Pitch + 12) < 3)) _events.RemoveAt(i);
                else _events[i] = e with { Pitch = e.Pitch - 12 };
            }
        }

        /// <summary>How hard a stroke is played: a gentle song's drummer hits no less often, only its hardest kicks and snares less hard.</summary>
        private double Eased(NewSongEvent e) => e.Layer is NewSongLayer.Kick or NewSongLayer.Snare or NewSongLayer.Tom && e.Force > 0.6 ? e.Force - (e.Force - 0.6) * 0.5 * Gentle : e.Force;

        /// <summary>Swings the off sixteenths and gives every hit a player's small unevenness; one hit per sound and moment.</summary>
        private List<NewSongEvent> Humanise(NewSongDice dice)
        {
            double perStep = 60 / tempo / 4 * 1000;   // milliseconds a sixteenth
            List<NewSongEvent> result = [];
            foreach (var e in _events.DistinctBy(e => (e.Step, e.Layer, e.Sound, e.Pitch, e.Into)))
            {
                if (e.Step < 0 || e.Step >= bars * Bar) continue;
                double loose = e.Into ? 0 : e.Layer switch { NewSongLayer.Kick or NewSongLayer.Bass or NewSongLayer.Crunch => 2, NewSongLayer.Snare or NewSongLayer.Hat or NewSongLayer.Cymbal or NewSongLayer.OpenHat => 3, NewSongLayer.Pad => 5, _ => 5 };
                double late = e.Layer switch { NewSongLayer.Snare => 3, NewSongLayer.Tune => 4, _ => 0 };
                double swung = Flows ? Swung(e.Step) : e.Step + ((int)e.Step % 2 == 1 ? _swing : 0), step = swung + (dice.Wobble() * loose + late) / perStep;
                result.Add(e with { Step = Math.Max(0, step), Steps = Flows && !e.Into ? Math.Max(0.2, Swung(e.Step + e.Steps) - swung) : e.Steps, Force = Math.Clamp(Eased(e) * (1 + 0.09 * dice.Wobble()), 0.03, 1) });
            }
            result.Sort((x, y) => x.Step != y.Step ? x.Step.CompareTo(y.Step) : x.Layer != y.Layer ? x.Layer.CompareTo(y.Layer) : x.Pitch != y.Pitch ? x.Pitch.CompareTo(y.Pitch) : x.Sound.CompareTo(y.Sound));
            return result;
        }
    }
}
