using System.Globalization;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Music.NewSongs;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Brand-new songs with no disc: a song's number, the composer (the same seed the same song, every mood with its drummer,
/// organ and odd sounds, nothing of a source song played over, notes that agree, a bass without holes, parts that come back as
/// they were, the four songs their owner chose kept as they are), the sound made from made-up recordings (level, length, the join
/// at the loop, the discs' own coding, the WAV file) and which songs a game's levels get on each of the three games.</summary>
static class NewSongsFree
{
    static int checks;
    static void Check(bool ok, string what) { if (!ok) throw new InvalidOperationException("check failed: " + what); checks++; }

    /// <summary>Made-up recordings: every song a hum with overtones and a knock every quarter of a second (never the games' sound).</summary>
    sealed class MadeUp(NewSongGame games) : INewSongSource
    {
        public NewSongGame Games => games;
        public float[] Read(NewSongGame game, int song, int firstFrame, int frames)
        {
            if (!games.HasFlag(game)) throw new InvalidDataException($"asked for {game}");
            double hz = 110 * Math.Pow(2, ((int)game * 7 + song * 5) % 24 / 12.0);
            var y = new float[frames];
            for (int i = 0; i < frames; i++)
            {
                int at = firstFrame + i;
                if (at < 0) continue;
                double t = at / (double)XaAudio.SampleRate, since = t % 0.25, hum = 0;
                for (int k = 1; k <= 6; k++) hum += Math.Sin(2 * Math.PI * hz * k * t) / (k * k);
                uint noise = (uint)at * 2654435761u; noise ^= noise >> 15; noise *= 2246822519u;
                y[i] = (float)(0.2 * hum + 0.35 * Math.Exp(-since * 40) * ((noise >> 8) / 8388608.0 - 1));
            }
            return y;
        }
    }

    public static int Run()
    {
        Numbers();
        Composer();
        Ways();
        KeptSongs();
        Returns();
        Held();
        Sound();
        Choosing();
        Dealing();
        Places();
        Console.WriteLine($"NEW_SONGS_FREE_OK checks={checks}");
        return 0;
    }

    static void Numbers()
    {
        foreach (var song in new[] { new NewSong(0, NewSongMood.Meadow, NewSongEnergy.Calm, NewSongGame.Spyro1), new NewSong(NewSong.Seeds - 1, NewSongMood.Speedway, NewSongEnergy.Lively, NewSongGame.All), new NewSong(4142, NewSongMood.Dream, NewSongEnergy.Medium, NewSongGame.Spyro2 | NewSongGame.YearOfTheDragon) })
            Check(NewSong.Of(song.TrackId) == song && NewSong.IsNew(song.TrackId) && MusicTrackCatalog.IsCustom(song.TrackId), "a song's number holds its seed, mood, energy and sounds");
        Check(new[] { -1, 0, 47, 201, 237, 301, 99_999_999, int.MaxValue }.All(n => NewSong.Of(n) == null), "the games' own tracks are no brand-new songs");
        Check(new NewSong(48213, NewSongMood.Meadow, NewSongEnergy.Calm, NewSongGame.All).Name == "Sunny meadow 48213 (brand-new)", "a song's name says its mood and number");
        Check(NewSongDiscs.Missing(new NewSong(1, NewSongMood.Ice, NewSongEnergy.Calm, NewSongGame.All), NewSongGame.Spyro1) is { } why && why.Contains("Spyro 2") && why.Contains("Year of the Dragon") && !why.Contains("Spyro the Dragon and"),
            "a song whose discs aren't open says which are missing");
        string? refused = null;
        try { CustomMusicSlots.Encode(MusicTrackCatalog.New(new NewSong(7, NewSongMood.Ice, NewSongEnergy.Calm, NewSongGame.Spyro2)), null, "", slot: 3, newSongs: new NewSongDiscs(null, null, null)); }
        catch (InvalidDataException e) { refused = e.Message; }
        Check(refused?.StartsWith("Ice and snow 7 also uses sounds from your Spyro 2: Ripto's Rage! disc. Open that game on its tab first", StringComparison.Ordinal) == true, "Create BIN never makes another song in its place: " + refused);
    }

    static IEnumerable<NewSong> Many(int seeds) =>
        from mood in Enum.GetValues<NewSongMood>() from energy in Enum.GetValues<NewSongEnergy>() from i in Enumerable.Range(0, seeds)
        select new NewSong(i * 7919 % NewSong.Seeds, mood, energy, i % 4 == 0 ? (NewSongGame)(1 << i / 4 % 3) : NewSongGame.All);

    static void Composer()
    {
        var songs = Many(8).Select(s => (Song: s, Score: NewSongComposer.Compose(s))).ToList();
        var bad = songs.Where(s => NewSongCheck.Problems(s.Score).Count > 0).ToList();
        Check(bad.Count == 0, $"{songs.Count} songs: single hits and notes only, no three of them as their source has them, no notes that rub{(bad.Count > 0 ? $" ({bad[0].Song.Name}: {NewSongCheck.Problems(bad[0].Score)[0]})" : "")}");
        Check(songs.Take(40).All(s => NewSongComposer.Compose(s.Song).Events.SequenceEqual(s.Score.Events)), "the same number always makes the same song");
        Check(songs.All(s => s.Score.Seconds is > 80 and < 126 && s.Score.Parts.Sum(p => p.Bars) == s.Score.Bars && s.Score.Parts.Count(p => p.Letter == 'A') >= 2), "80 to 126 seconds in parts whose first comes back");
        foreach (var layer in new[] { NewSongLayer.Kick, NewSongLayer.Snare, NewSongLayer.Hat, NewSongLayer.Bass, NewSongLayer.Tune, NewSongLayer.Organ, NewSongLayer.Odd })
        {
            var not = songs.Select(s => s.Score).FirstOrDefault(s => s.Ways.Silent(layer) == s.Events.Any(e => e.Layer == layer));
            Check(not == null, $"every song in every mood has its {layer}, unless its players leave it out{(not == null ? "" : $" (not {not.Song.Name}, {not.Song.Energy}, {not.Song.Sounds}: {not.Ways}, {string.Join(' ', not.Parts.Select(p => $"{p.Letter}{p.Bars}"))})")}");
        }
        Check(songs.Where(s => s.Song.Mood is NewSongMood.Speedway or NewSongMood.Metal && !s.Score.Ways.Silent(NewSongLayer.Crunch)).All(s => s.Score.Events.Any(e => e.Layer == NewSongLayer.Crunch)), "the hard moods have their struck chords");
        Check(songs.All(s => s.Score.Kit.Values.SelectMany(k => k).All(p => s.Song.Sounds.HasFlag(p.Game)) && s.Score.Instruments.Values.All(i => s.Song.Sounds.HasFlag(i.Game))), "a song takes sounds only from the games it names");
        Check(songs.All(s => s.Score.Events.All(e => e.Force is > 0 and <= 1 && Math.Abs(e.Pan) <= 1 && e.Swell is >= 0 and < 1 && e.Ring is >= 0 and < 1)), "every note's force, place, swell and ring are in range");
        Check(songs.GroupBy(s => s.Song.Mood).Select(g => g.Average(s => s.Score.Tempo)).Max() > 125 && songs.Where(s => s.Song.Mood == NewSongMood.Dream).Average(s => s.Score.Tempo) < 105, "the moods keep their own speeds");
        // The bass never leaves for longer than a breath, outside the moment before a part. (Speedway 4142 is kept as its owner heard it.)
        int holes = songs.Sum(s => Holes(s.Score));
        Check(holes == 0, $"the bass has no holes ({holes})");
        // The two settings that bring back how the first songs were played: still whole songs whose notes agree.
        foreach (var (what, turned) in new (string, Func<NewSongStyle, NewSongStyle>)[] { ("the organ's short chords", s => s with { OrganHoldsFrom = 2 }), ("the low drums' full patterns", s => s with { TomsThinFrom = 2 }), ("both", s => s with { OrganHoldsFrom = 2, TomsThinFrom = 2 }) })
        {
            var layer = what.Contains("organ") ? NewSongLayer.Organ : NewSongLayer.Tom;
            var calm = Many(8).Where(s => s.Mood != NewSongMood.Speedway && s.Energy == NewSongEnergy.Calm).ToList();
            var other = calm.Select(s => NewSongComposer.Compose(s, turned(NewSongStyle.Of(s.Mood)))).ToList();
            int before = calm.Sum(s => NewSongComposer.Compose(s, NewSongStyle.Of(s.Mood)).Events.Count(e => e.Layer == layer)), after = other.Sum(s => s.Events.Count(e => e.Layer == layer));
            Check(other.All(s => NewSongCheck.Problems(s).Count == 0 && Holes(s) == 0) && after > before * 1.15, $"{what} in calm moods: {calm.Count} songs without a problem ({before} strokes, then {after})");
        }
        Check(songs.Where(s => s.Song.Mood == NewSongMood.Ice).All(s => s.Score.Events.Where(e => e.Layer == NewSongLayer.Answer).All(e => e.Pitch <= 88)), "the Ice songs' bells stay below a shrill height");
        Spooky();
        Feel();
        Sing();
        // One tune: two of its notes never start at the same moment.
        Check(songs.Where(s => s.Song.Mood != NewSongMood.Speedway).All(s => s.Score.Events.Where(e => e.Layer == NewSongLayer.Tune && e.Force > 0.4).GroupBy(e => (int)Math.Round(e.Step * 2)).All(g => g.Count() == 1)), "the tune is one line");
    }

    /// <summary>The spooky songs at each amount: whole songs, darker chords the more of it, a hum, odd sounds in the tune's rests and
    /// one alone in a quiet bar.</summary>
    static void Spooky()
    {
        var songs = Many(10).Where(s => s.Mood == NewSongMood.Swamp).ToList();
        var made = Enumerable.Range(0, 3).Select(n => songs.Select(s => NewSongComposer.Compose(s, NewSongStyle.Of(s.Mood) with { Spooky = n })).ToList()).ToList();
        Check(made.SelectMany(m => m).All(s => NewSongCheck.Problems(s).Count == 0 && Holes(s) == 0), $"{songs.Count} spooky songs at three amounts: notes agree, no hole in the bass");
        // A tritone somewhere in the chord and its bass.
        double Dark(NewSongScore s) => s.Chords.Average(c => { int[] n = [.. c.Classes, c.Bass]; return n.Any(a => n.Contains((a + 6) % 12)) ? 1.0 : 0; });
        double[] dark = [.. made.Select(m => m.Average(Dark))];
        Check(dark[0] < 0.06 && dark[1] is > 0.12 and < 0.4 && dark[2] > dark[1] + 0.05 && dark[2] < 0.6, $"a tritone in {dark[0]:P0}, {dark[1]:P0} and {dark[2]:P0} of the chords");
        Check(made[0].All(s => s.Events.All(e => e.Layer != NewSongLayer.Hum)) && made.Skip(1).SelectMany(m => m).All(s => s.Events.Any(e => e.Layer == NewSongLayer.Hum && e.Pitch < 57)), "a low hum lies under them, and only under them");
        // The first of each echo, against the tune's notes while they are fresh.
        double Over(NewSongScore s) { var tune = s.Events.Where(e => e.Layer == NewSongLayer.Tune && e.Force > 0.3).ToList(); var odd = s.Events.Where(e => e.Layer == NewSongLayer.Odd && !e.Into && e.Force > 0.45).ToList(); return odd.Average(o => tune.Any(t => o.Step > t.Step - 1 && o.Step < t.Step + Math.Min(4, t.Steps) - 0.3) ? 1.0 : 0); }
        double[] over = [.. made.Select(m => m.Average(Over))];
        Check(over[1] < 0.6 * over[0] && over[2] < 0.6 * over[0], $"the odd sounds answer the tune: over its notes {over[0]:P0}, then {over[1]:P0} and {over[2]:P0}");
        bool Alone(NewSongScore s) => s.Parts.Where(p => p.Letter == 'K').All(p =>
        {
            double at = (p.Bar + 1) * NewSongScore.StepsPerBar;
            var there = s.Events.Where(e => e.Step > at + 1 && e.Step < at + 11.5).ToList();
            return there.Any(e => e.Layer == NewSongLayer.Odd) && there.All(e => e.Layer is NewSongLayer.Odd or NewSongLayer.Hum or NewSongLayer.Pad or NewSongLayer.Bass);
        });
        Check(made.Skip(1).SelectMany(m => m).All(Alone) && !made[0].All(Alone), "one of them is alone in a quiet bar of the breakdown");
        Check(Enum.GetValues<NewSongMood>().All(m => NewSongStyle.Of(m).Spooky > 0 == (m == NewSongMood.Swamp)), "only the spooky mood is");
    }

    /// <summary>What one knows the games' songs by, at each amount: a riff in the bass, a groove that stays, and with all of it a hook,
    /// short organ chords off the beat and a part in another key.</summary>
    static void Feel()
    {
        var songs = Many(12).Where(s => s.Mood is NewSongMood.Swamp or NewSongMood.Water).ToList();
        var made = Enumerable.Range(0, 3).Select(n => songs.Select(s => NewSongComposer.Compose(s, NewSongStyle.Of(s.Mood) with { Feel = n, HatsFree = 0, RiffNotes = 4.5, Sing = 0 })).ToList()).ToList();
        Check(made.SelectMany(m => m).All(s => NewSongCheck.Problems(s).Count == 0 && Holes(s) == 0), $"{songs.Count} swamp and beach songs at three amounts: notes agree, no hole in the bass");
        static int At(NewSongEvent e) => (int)(e.Step + 0.35);
        static bool Main(NewSongScore s, int bar) => s.Parts.Any(p => p.Letter is 'A' or 'B' or 'C' && bar >= p.Bar && bar < p.Bar + p.Bars - 1);
        // The bass: how often it goes to another note inside a bar, and how many different notes two bars have.
        double Moves(NewSongScore s) => s.Events.Where(e => e.Layer == NewSongLayer.Bass && Main(s, At(e) / 16)).GroupBy(e => At(e) / 16).Average(g => g.OrderBy(e => e.Step).Select(e => (int)Math.Round(e.Pitch)).ToList() is var n ? Enumerable.Range(1, n.Count - 1).Count(i => n[i] != n[i - 1]) : 0);
        double Kinds(NewSongScore s) => s.Events.Where(e => e.Layer == NewSongLayer.Bass && Main(s, At(e) / 16)).GroupBy(e => At(e) / 32).Average(g => (double)g.Select(e => (int)Math.Round(e.Pitch) % 12).Distinct().Count());
        double[] moves = [.. made.Select(m => m.Average(Moves))];
        Check(moves[1] > 1.15 * moves[0] && Math.Abs(moves[2] - moves[1]) < 0.4 && made[1].Average(Kinds) is > 3.5 and < 6.5, $"the bass plays a riff: {moves[0]:0.0} moves a bar, then {moves[1]:0.0}, over {made[1].Average(Kinds):0.0} different notes");
        // The kit: the snare on the second and fourth beat, the hats the same as two bars before.
        double Beat(NewSongScore s) => Enumerable.Range(0, s.Bars).Where(b => Main(s, b)).Average(b => s.Events.Count(e => e.Layer == NewSongLayer.Snare && e.Force > 0.6 && At(e) - 16 * b is 4 or 12) == 2 ? 1.0 : 0);
        double Same(NewSongScore s)
        {
            var hats = s.Events.Where(e => e.Layer == NewSongLayer.Hat).GroupBy(e => At(e) / 16).ToDictionary(g => g.Key, g => g.Select(e => At(e) % 16).ToHashSet());
            var bars = hats.Keys.Where(b => Main(s, b) && Main(s, b + 2) && hats.ContainsKey(b + 2)).ToList();
            return bars.Average(b => hats[b].Intersect(hats[b + 2]).Count() / (double)hats[b].Union(hats[b + 2]).Count());
        }
        Check(made[1].Average(Beat) > 0.85 && made[0].Average(Beat) < 0.6, $"the snare keeps the second and fourth beat ({made[0].Average(Beat):P0} of the bars, then {made[1].Average(Beat):P0})");
        Check(made[1].Average(Same) > 0.9 && made[1].Average(Same) > made[0].Average(Same) + 0.1, $"the hats keep their figure (alike {made[0].Average(Same):0.00}, then {made[1].Average(Same):0.00})");
        // The breakdown begins with drums and bass alone.
        bool Bare(NewSongScore s) => s.Parts.Where(p => p.Letter == 'K').All(p => s.Events.Where(e => e.Step > 16 * p.Bar + 0.5 && e.Step < 16 * p.Bar + 14).All(e => s.Kit.ContainsKey(e.Layer) || e.Layer is NewSongLayer.Bass or NewSongLayer.Pad or NewSongLayer.Hum || e.Steps < 1));
        Check(made[1].All(Bare) && made[2].All(Bare), "a breakdown begins with drums and bass alone");
        // The hook (where the tune isn't made from one bar's idea): in the main part most bars have the tune of the bar before or the one before that.
        double Back(NewSongScore s)
        {
            var tune = s.Events.Where(e => e.Layer == NewSongLayer.Tune && e.Force > 0.4 && s.Parts.Any(p => p.Letter == 'A' && At(e) / 16 >= p.Bar && At(e) / 16 < p.Bar + p.Bars)).GroupBy(e => At(e) / 16).ToDictionary(g => g.Key, g => g.Select(e => At(e) % 16).ToHashSet());
            return tune.Keys.Average(b => new[] { 1, 2 }.Any(d => tune.TryGetValue(b - d, out var before) && before.SetEquals(tune[b])) ? 1.0 : 0);
        }
        Check(made[2].Average(Back) > 0.42 && made[2].Average(Back) > made[1].Average(Back) + 0.3, $"a short hook comes back at once ({made[1].Average(Back):P0} of the main part's bars, then {made[2].Average(Back):P0})");
        // The freer hats and the riff of fewer notes, for the beach.
        var beaches = songs.Where(s => s.Mood == NewSongMood.Water).ToList();
        List<NewSongScore> Beaches(double free, double notes) => [.. beaches.Select(s => NewSongComposer.Compose(s, NewSongStyle.Of(s.Mood) with { Feel = 2, HatsFree = free, RiffNotes = notes }))];
        List<NewSongScore> plain = Beaches(0, 4.5), freer = Beaches(1, 3);
        Check(freer.All(s => NewSongCheck.Problems(s).Count == 0 && Holes(s) == 0) && freer.Average(Same) is > 0.4 and < 0.75 && plain.Average(Same) > 0.85 && freer.Average(Kinds) < plain.Average(Kinds) - 0.3 && freer.Average(Moves) > 0.9 * plain.Average(Moves),
            $"the beach's hats can play freer (alike {plain.Average(Same):0.00}, then {freer.Average(Same):0.00}) and its riff have fewer notes ({plain.Average(Kinds):0.0}, then {freer.Average(Kinds):0.0}) and still move");
        // (A hook that rests a semitone under the key note does so in every other bar: this one did.)
        var beach = NewSongComposer.Compose(new(1008, NewSongMood.Water, NewSongEnergy.Calm, NewSongGame.Spyro1 | NewSongGame.YearOfTheDragon));
        Check(NewSongCheck.Problems(beach).Count == 0 && NewSongCheck.Rub(beach) < 0.01, $"a hook does not rest a semitone under the key note ({NewSongCheck.Rub(beach):0.000} of the song rubs)");
        // The organ's short chords.
        (double Often, double Off) Short(NewSongScore s)
        {
            var at = s.Events.Where(e => e.Layer == NewSongLayer.Organ && e.Steps < 1.8 && Main(s, At(e) / 16)).Select(At).Distinct().ToList();
            return (at.Count / (double)Enumerable.Range(0, s.Bars).Count(b => Main(s, b)), at.Count == 0 ? 0 : at.Average(n => n % 4 != 0 ? 1.0 : 0));
        }
        Check(made[2].Average(s => Short(s).Often) is > 2.2 and < 5 && made[2].Average(s => Short(s).Off) > 0.85, $"the organ's short chords fall off the beat ({made[2].Average(s => Short(s).Often):0.0} a bar, {made[2].Average(s => Short(s).Off):P0} off it)");
        Check(made[2].All(s => s.Parts.Any(p => p.Letter == 'C') == s.Chords.Any(c => c.Lift > 0) || s.Parts.Count(p => p.Letter == 'B') > 1) && made[2].All(s => s.Chords[^1].Lift == 0 && s.Chords[0].Lift == 0) && made[1].All(s => s.Chords.All(c => c.Lift == 0)), "one part stands in another key and leads home");
        Check(Enum.GetValues<NewSongMood>().All(m => NewSongStyle.Of(m).Feel > 0 == m is NewSongMood.Swamp or NewSongMood.Water), "only the swamp's and the beach's songs are made so");
    }

    /// <summary>The tune made from one bar's idea, with its switch off and on: the idea comes back inside a phrase, the answer is no copy
    /// of the question, there are no more notes, phrases come to rest, and the middle part's tune has an instrument of its own.</summary>
    static void Sing()
    {
        var songs = Many(12).Where(s => s.Mood != NewSongMood.Dream).ToList();
        var made = Enumerable.Range(0, 2).Select(n => songs.Select(s => NewSongComposer.Compose(s, NewSongStyle.Of(s.Mood) with { Sing = n })).ToList()).ToList();
        Check(made.SelectMany(m => m).All(s => NewSongCheck.Problems(s).Count == 0 && Holes(s) == 0), $"{songs.Count} songs with the old tune and the new: notes agree, no hole in the bass");
        static int At(NewSongEvent e) => (int)(e.Step + 0.35);
        static List<NewSongEvent> Line(NewSongScore s) => [.. s.Events.Where(e => e.Layer == NewSongLayer.Tune && e.Force > 0.35).OrderBy(e => e.Step)];
        // Bars of the first main part: which of their notes come back a number of bars later (where in the bar, and how high).
        double Back(NewSongScore s, int bars, bool pitch)
        {
            var part = s.Parts.First(p => p.Letter == 'A' && p.Bars == 8);
            var tune = Line(s).Where(e => At(e) / 16 >= part.Bar && At(e) / 16 < part.Bar + 8).GroupBy(e => At(e) / 16).ToDictionary(g => g.Key, g => g.Select(e => (At(e) % 16, pitch ? (int)Math.Round(e.Pitch) : 0)).ToHashSet());
            var pairs = tune.Keys.Where(b => tune.ContainsKey(b + bars)).ToList();
            return pairs.Count == 0 ? 0 : pairs.Average(b => tune[b].Intersect(tune[b + bars]).Count() / (double)Math.Max(tune[b].Count, tune[b + bars].Count));
        }
        var calm = Enumerable.Range(0, 2).Select(n => made[n].Where(s => NewSongStyle.Of(s.Song.Mood).Feel == 0).ToList()).ToList();
        double[] four = [.. calm.Select(m => m.Average(s => Back(s, 4, true)))], two = [.. calm.Select(m => m.Average(s => Back(s, 2, true)))];
        Check(four[1] < 0.5 * four[0] && two[1] > 1.3 * two[0], $"the tune comes back after two bars more than it did ({two[0]:0.00}, then {two[1]:0.00}) and copies itself less after four ({four[0]:0.00}, then {four[1]:0.00})");
        double[] notes = [.. made.Select(m => m.Average(s => Line(s).Count / (double)Line(s).Select(e => At(e) / 16).Distinct().Count()))];
        Check(notes[1] < notes[0] * 1.03 && notes[1] > notes[0] * 0.8, $"no more notes a bar than before ({notes[0]:0.0}, then {notes[1]:0.0})");
        double Leaps(NewSongScore s) => Line(s) is var l ? Enumerable.Range(1, l.Count - 1).Where(i => l[i].Step - l[i - 1].Step < 8 && l[i].Sound == l[i - 1].Sound).Average(i => Math.Abs(l[i].Pitch - l[i - 1].Pitch) > 5.1 ? 1.0 : 0) : 0;
        double[] leaps = [.. made.Select(m => m.Average(Leaps))];
        Check(leaps[1] < 0.06 && leaps[1] < leaps[0], $"it walks and seldom leaps ({leaps[0]:P0} of its moves over a fourth, then {leaps[1]:P0})");
        // The last bar of a main part: the key's or the chord's own root, held.
        double Home(NewSongScore s) => s.Parts.Where(p => p.Letter == 'A').Average(p =>
        {
            var last = Line(s).Where(e => At(e) / 16 == p.Bar + p.Bars - 1).ToList();
            var rest = last.OrderByDescending(e => e.Steps).First();
            var chord = s.Chords[Math.Min(s.Chords.Count - 1, At(rest) / 8)];
            return rest.Steps >= 3.4 && (((int)Math.Round(rest.Pitch) - s.Key - chord.Root) % 12 + 12) % 12 == 0 ? 1.0 : 0;
        });
        Check(made[1].Average(Home) > 0.75, $"the main part's tune comes home to rest ({made[1].Average(Home):P0})");
        Check(made[0].All(s => !s.Instruments.ContainsKey(NewSongLayer.Middle) && Line(s).All(e => e.Sound == 0))
            && made[1].All(s => s.Instruments[NewSongLayer.Middle] != s.Instruments[NewSongLayer.Tune] && Line(s).All(e => e.Sound == 1 == s.Parts.Any(p => p.Letter is 'B' or 'C' && At(e) / 16 >= p.Bar && At(e) / 16 < p.Bar + p.Bars))
                && s.InstrumentOf(Line(s).First(e => e.Sound == 1)) == s.Instruments[NewSongLayer.Middle]), "the middle part's tune has an instrument of its own");
        Check(made[1].All(s => s.Ideas.Count == 3 && s.Ideas.Distinct().Count() == 3) && made[0].All(s => s.Ideas.Count == 0), "three different ideas a song");
        // The songs their owner chose don't have it, whatever the switch says; the dream's songs don't either.
        Check(Kept.All(k => Print(NewSongComposer.Compose(k.Song, NewSongStyle.Of(k.Song.Mood) with { Sing = 1 })) == k.Score), "the kept songs keep their tunes");
        Check(Enum.GetValues<NewSongMood>().All(m => NewSongStyle.Of(m).Sing > 0 == (m != NewSongMood.Dream)), "every mood but the dream has it");
    }

    /// <summary>How often the bass is missing for more than three sixteenths, outside the breath before a part.</summary>
    /// <summary>Songs differ in how they open, who plays and their tone, as the games' songs do; the kept ones are as they were.</summary>
    static void Ways()
    {
        var songs = Many(40).Select(NewSongComposer.Compose).ToList();
        Check(songs.All(s => NewSongCheck.Problems(s).Count == 0 && Holes(s) == 0), $"{songs.Count} songs, whatever way they are played: notes agree, no hole in the bass");
        foreach (var mood in Enum.GetValues<NewSongMood>())
        {
            var own = songs.Where(s => s.Song.Mood == mood).ToList();
            Check(own.Select(s => s.Ways.Opening).Distinct().Count() >= 5 && own.Select(s => s.Ways.Band).Distinct().Count() >= 3 && own.GroupBy(s => s.Ways.Opening).Max(g => g.Count()) < 0.5 * own.Count,
                $"{NewSong.MoodName(mood)}: {own.Select(s => s.Ways.Opening).Distinct().Count()} openings and {own.Select(s => s.Ways.Band).Distinct().Count()} bands, none in half of the songs");
        }
        // What opens a song is heard at once and nearly alone; the tune comes at once or keeps one waiting.
        List<NewSongEvent> First(NewSongScore s, double bars) => [.. s.Events.Where(e => e.Step < bars * NewSongScore.StepsPerBar - 0.5 && e.Force > 0.2)];
        bool Opens(NewSongScore s)
        {
            var first = First(s, s.Parts[0].Bars / 2);
            bool Only(params NewSongLayer[] layers) => first.Count > 0 && first.Any(e => e.Layer == layers[0]) && first.All(e => layers.Contains(e.Layer) || e.Layer is NewSongLayer.Pad or NewSongLayer.Hum or NewSongLayer.Odd);
            return s.Ways.Opening switch
            {
                NewSongOpening.Tune => s.Parts[0].Letter == 'A' && First(s, 1).Any(e => e.Layer == NewSongLayer.Tune),
                NewSongOpening.Bells => Only(NewSongLayer.Answer),
                NewSongOpening.Bass => Only(NewSongLayer.Bass, NewSongLayer.Kick),
                NewSongOpening.Figure => Only(NewSongLayer.Figure),
                NewSongOpening.Drums => first.Count > 8 && first.All(e => s.Kit.ContainsKey(e.Layer) && e.Layer != NewSongLayer.Crunch || e.Layer is NewSongLayer.Hum or NewSongLayer.Pad),
                NewSongOpening.Chords => first.Any(e => e.Layer is NewSongLayer.Organ or NewSongLayer.Pad) && first.All(e => e.Layer is NewSongLayer.Organ or NewSongLayer.Pad or NewSongLayer.Hum or NewSongLayer.Bass or NewSongLayer.Odd),
                _ => s.Parts[0].Letter == 'I' && first.Any(e => e.Layer == NewSongLayer.Kick) && first.Any(e => e.Layer == NewSongLayer.Bass),
            };
        }
        foreach (var opening in Enum.GetValues<NewSongOpening>())
        {
            var own = songs.Where(s => s.Ways.Opening == opening).ToList();
            var not = own.FirstOrDefault(s => !Opens(s));
            Check(own.Count > 20 && not == null, $"{own.Count} songs open with {opening}{(not == null ? "" : $" (not {not.Song.Name}, {not.Song.Energy}, {not.Song.Sounds}: {string.Join(' ', First(not, not.Parts[0].Bars / 2).GroupBy(e => e.Layer).Select(g => $"{g.Key} {g.Count()}"))})")}");
        }
        // Who opens a song alone stands further forward at first, less and less until the band is in; nobody does after the start.
        bool Eases(NewSongScore s)
        {
            double end = s.Parts[0].Letter == 'I' ? s.Parts[0].Bars * NewSongScore.StepsPerBar : 0;
            var first = s.Events.Where(e => e.Step < end - 0.5 && e.Forward > 0).OrderBy(e => e.Step).ToList();
            return s.Events.All(e => e.Forward == 0 || e.Step < end + 0.5) && (s.Ways.Forward == 0 || first.Count > 0 && first[0].Forward > 0.7 * s.Ways.Forward && first[^1].Forward < first[0].Forward);
        }
        var stays = songs.FirstOrDefault(s => !Eases(s));
        Check(stays == null && Kept.All(k => NewSongComposer.Compose(k.Song).Events.All(e => e.Forward == 0)), $"who opens a song alone is brought forward for the start only, in the kept songs nobody{(stays == null ? "" : $" (not {stays.Song.Name}, {stays.Ways.Opening})")}");
        // Each its own tone, within what eight in ten of the games' songs have, on both sides of their middle.
        Check(songs.All(s => Math.Abs(s.Ways.Dark) <= NewSongWays.Furthest && Math.Abs(s.Ways.Low) <= NewSongWays.Furthest) && Math.Abs(songs.Average(s => s.Ways.Dark)) < 0.25 && Math.Abs(songs.Average(s => s.Ways.Low)) < 0.25
            && Math.Sqrt(songs.Average(s => s.Ways.Dark * s.Ways.Dark)) > 0.6 && Math.Sqrt(songs.Average(s => s.Ways.Low * s.Ways.Low)) > 0.6, "songs are brighter and darker, heavier and lighter, as the games' are");
        Check(Kept.All(k => NewSongWays.Of(k.Song) == NewSongWays.Plain && NewSongComposer.Compose(k.Song).Ways == NewSongWays.Plain), "the kept songs are played as they were");
    }

    /// <summary>A game's levels get songs unlike their neighbours': never one mood, lead and speed twice in a homeworld.</summary>
    static void Dealing()
    {
        int pairs = 0, clashes = 0, before = 0;
        double alike = 0, was = 0;
        List<(int Level, int World, long Seed, NewSongMood Mood)>? first = null;
        for (int game = 0; game < 4; game++)
        {
            // Nine levels a homeworld, moods as a game's looks give them: some twice or three times in one.
            var levels = Enumerable.Range(0, 27).Select(i => (Level: i, World: i / 9, Seed: 5_000L * game + 31 * i + 1, Mood: (NewSongMood)((i * i + game) % 7))).ToList();
            first ??= levels;
            var dealt = NewSongChooser.Deal(levels, NewSongGame.All);
            var alone = levels.ToDictionary(l => l.Level, l => NewSongChooser.For(l.Seed, l.Mood, NewSongGame.All));
            Check(levels.All(l => dealt[l.Level].Mood == l.Mood) && dealt.Values.Distinct().Count() == levels.Count, "every level's song has its level's mood, and no two levels one song");
            foreach (var (a, b) in from a in levels from b in levels where a.Level < b.Level && a.World == b.World select (a, b))
            {
                NewSongTraits x = NewSongTraits.Of(dealt[a.Level]), y = NewSongTraits.Of(dealt[b.Level]), p = NewSongTraits.Of(alone[a.Level]), q = NewSongTraits.Of(alone[b.Level]);
                pairs++; alike += x.Alike(y); was += p.Alike(q);
                if (x.Clashes(y)) clashes++;
                if (p.Clashes(q)) before++;
            }
        }
        Check(clashes == 0 && before > 0, $"no two levels of a homeworld have one mood, lead and speed ({pairs} pairs; {before} had, each dealt on its own)");
        Check(alike < 0.8 * was, $"a homeworld's songs are less alike ({was / pairs:0.00}, then {alike / pairs:0.00})");
        var again = NewSongChooser.Deal(first!.AsEnumerable().Reverse(), NewSongGame.All);
        var once = NewSongChooser.Deal(first!, NewSongGame.All);
        Check(first!.All(l => again[l.Level] == once[l.Level]), "the same game deals the same songs");
        // One level made again: unlike what the others play, which stay.
        var one = first![4] with { Seed = 777 };
        var others = first.Where(l => l.Level != 4).Select(l => (l.World, once[l.Level])).ToList();
        var redone = NewSongChooser.Deal([one], NewSongGame.All, others)[4];
        Check(redone.Mood == one.Mood && others.Where(o => o.World == one.World).All(o => !NewSongTraits.Of(o.Item2).Clashes(NewSongTraits.Of(redone))), "a level made again gets a song unlike its neighbours'");
        // Where songs must be shared, levels far apart share one.
        var same = Enumerable.Range(0, 3).Select(i => (Level: 10 * i * i, Song: new NewSong(50 + i, NewSongMood.Castle, NewSongEnergy.Calm, NewSongGame.All))).ToList();
        var shared = NewSongChooser.Share(same, s => s.Values.Distinct().Count() <= 2)!;
        Check(shared[0] == shared[40] && shared[10] != shared[0], "levels far apart share a song before neighbours do");
        NewSong Castle(int seed, NewSongEnergy energy) => new(seed, NewSongMood.Castle, energy, NewSongGame.All);
        var across = NewSongChooser.Share([(0, Castle(1, NewSongEnergy.Calm)), (1, Castle(2, NewSongEnergy.Calm)), (9, Castle(3, NewSongEnergy.Lively))], s => s.Values.Distinct().Count() <= 2, l => l / 9)!;
        Check(across[0] != across[1] && (across[9] == across[0] || across[9] == across[1]), "levels of one homeworld share a song only when no others can");
    }

    static int Holes(NewSongScore score)
    {
        int holes = 0;
        // (A start that something else opens may be without it.)
        double end = score.Parts[0] is { Letter: 'I' } start && score.Ways.Waits(NewSongLayer.Bass, 0) ? start.Bars * NewSongScore.StepsPerBar : 0;
        foreach (var e in score.Events.Where(e => e.Layer == NewSongLayer.Bass).OrderBy(e => e.Step))
        {
            if (e.Step - end > 3 && !score.Parts.Any(p => Math.Abs(p.Bar * NewSongScore.StepsPerBar - e.Step) < 1)) holes++;
            end = Math.Max(end, e.Step + e.Steps);
        }
        return holes;
    }

    /// <summary>The songs their owner heard and kept, as they are. For each, two prints: its score (to a thousandth) and the sound the
    /// made-up recordings give it, sample for sample. A change that is meant to leave them alone and doesn't is found here; what
    /// is heard from the real discs is these with the discs' own sounds.</summary>
    static readonly (NewSong Song, int Events, string Score, string Sound)[] Kept =
    [
        (new(4142, NewSongMood.Speedway, NewSongEnergy.Lively, NewSongGame.All), 5111, "AFEFAF3385F47168", "2B21C90BB441D815"),
        (new(4116, NewSongMood.Ice, NewSongEnergy.Medium, NewSongGame.All), 3502, "4370CC8C11847671", "0B94B50A06AEBB9B"),
        (new(4117, NewSongMood.Ice, NewSongEnergy.Medium, NewSongGame.All), 3987, "981473E277ED3A38", "AC5A676747B335FE"),
        (new(4120, NewSongMood.Ice, NewSongEnergy.Calm, NewSongGame.All), 2728, "605AF2CD9383EDA1", "FB6B0B95DB50D353"),
    ];

    static void KeptSongs()
    {
        var bank = new NewSongBank(new MadeUp(NewSongGame.All));
        List<string> sounds = [];
        foreach (var (song, events, wanted, _) in Kept)
        {
            var score = NewSongComposer.Compose(song);
            string print = Print(score);
            Check(score.Events.Count == events && print == wanted, $"{song.Name} is the song its owner chose, note for note ({score.Events.Count} events, {print})");
            sounds.Add(Convert.ToHexString(SHA256.HashData(MemoryMarshal.AsBytes(NewSongRenderer.Render(score, bank).AsSpan())))[..16]);
        }
        // (The last bit of a sine is the machine's own, so the sounds' prints hold on the kind of machine they were made on.)
        bool here = OperatingSystem.IsMacOS() && RuntimeInformation.ProcessArchitecture == Architecture.Arm64;
        Check(!here || sounds.SequenceEqual(Kept.Select(k => k.Sound)), $"they are played as their owner heard them, sample for sample ({string.Join(' ', sounds)})");
    }

    /// <summary>A score's print: its speed, length, key and room, every event, and which pieces its drums and instruments are.</summary>
    static string Print(NewSongScore score)
    {
        var text = new StringBuilder();
        text.Append(CultureInfo.InvariantCulture, $"{score.Tempo:0.0000} {score.Bars} {score.Key} {score.Sectors} {score.Room:0.000}\n");
        foreach (var e in score.Events)
            text.Append(CultureInfo.InvariantCulture, $"{e.Step:0.000} {e.Layer} {e.Sound} {e.Pitch:0.00} {e.Steps:0.000} {e.Force:0.000} {e.Pan:0.00} {(e.Into ? 1 : 0)} {e.Swell:0.00} {e.Ring:0.00}\n");
        foreach (var kit in score.Kit.OrderBy(k => k.Key)) text.Append(CultureInfo.InvariantCulture, $"{kit.Key} {string.Join(' ', kit.Value.Select(p => $"{(int)p.Game}.{p.Song}.{p.Start}.{p.Frames}"))}\n");
        foreach (var i in score.Instruments.OrderBy(k => k.Key)) text.Append(CultureInfo.InvariantCulture, $"{i.Key} {(int)i.Value.Game}.{i.Value.Song}.{i.Value.Notes.Count}.{i.Value.Notes[0].Start}\n");
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString().Replace("-0.00", "0.00"))))[..16];
    }

    static void Returns()
    {
        // A main part that comes back plays what it played: bar by bar, how much of the later one's weight is the earlier one's.
        List<double> alike = [];
        foreach (var song in Many(4).Where(s => s.Mood != NewSongMood.Speedway))
        {
            var score = NewSongComposer.Compose(song);
            var later = score.Parts.Where(p => p.Letter == 'A' && p.Time > 0).ToList();
            foreach (var again in later.Skip(1))
                for (int b = 0; b < Math.Min(again.Bars, later[0].Bars) - 1; b++)
                {
                    Dictionary<(NewSongLayer, int, int, int), double> Bag(int bar) => score.Events.Where(e => (int)((e.Step + 0.3) / 16) == bar)
                        .GroupBy(e => (e.Layer, e.Sound, (int)Math.Round((e.Step - 16 * bar) * 2), (int)Math.Round(e.Pitch))).ToDictionary(g => g.Key, g => g.Sum(e => e.Force));
                    var x = Bag(later[0].Bar + b); var y = Bag(again.Bar + b);
                    alike.Add(x.Sum(k => Math.Min(k.Value, y.GetValueOrDefault(k.Key))) / Math.Max(x.Values.Sum(), y.Values.Sum()));
                }
        }
        alike.Sort();
        Check(alike.Count > 100 && alike[alike.Count / 2] > 0.93 && alike[alike.Count / 10] > 0.8, $"a part that comes back is the part it was (middle {alike[alike.Count / 2]:0.00}, lowest tenth {alike[alike.Count / 10]:0.00})");
    }

    /// <summary>A note that dies away while its song plays on: another, a twelfth higher, starts with it, softly, and does not die.</summary>
    sealed class PlaysOn(double hz, bool pure) : INewSongSource
    {
        public NewSongGame Games => NewSongGame.All;
        public float[] Read(NewSongGame game, int song, int firstFrame, int frames)
        {
            var y = new float[frames];
            for (int i = 0; i < frames; i++)
            {
                double t = (firstFrame + i - 100_000) / (double)XaAudio.SampleRate;
                if (t < 0) continue;
                double note = Math.Sin(2 * Math.PI * hz * t), next = Math.Sin(2 * Math.PI * 3 * hz * t) + 0.5 * Math.Sin(2 * Math.PI * 6 * hz * t);
                if (!pure) note += 0.5 * Math.Sin(2 * Math.PI * 2 * hz * t) + 0.25 * Math.Sin(2 * Math.PI * 4 * hz * t);
                y[i] = (float)(0.3 * note * Math.Exp(-14 * t) + (pure ? 0 : 0.03 * next));
            }
            return y;
        }
    }

    static void Held()
    {
        const double pitch = 69;
        var bar = new NewSongInstrument(NewSongGame.Spyro1, 0, NewSongKind.Mallet, [new(100_000, 15_120, pitch, -60)]);
        // How much of a held note's stretch is the note itself, and how much the one after it.
        static double Tone(NewSongSound sound, double hz)
        {
            double c = 0, s = 0;
            int n = sound.LoopEnd - sound.LoopStart;
            for (int i = 0; i < n; i++) { double a = 2 * Math.PI * hz * i / XaAudio.SampleRate; c += sound.Samples[sound.LoopStart + i] * Math.Cos(a); s += sound.Samples[sound.LoopStart + i] * Math.Sin(a); }
            return Math.Sqrt(c * c + s * s) / n;
        }
        var bank = new NewSongBank(new PlaysOn(440, false));
        var now = bank.Note(bar, 0); var first = bank.Note(bar, 0, asHeard: true);
        double itself = Tone(now, 440), other = Tone(now, 1320), was = Tone(first, 440), wasOther = Tone(first, 1320);
        Check(now.LoopEnd > now.LoopStart && itself > 1.5 * other, $"a note is held only while its recording is still that note (itself {itself:0.000}, the next note {other:0.000})");
        Check(wasOther > was, $"the kept song's notes are held where its owner heard them (itself {was:0.000}, the next note {wasOther:0.000})");
        Check(now.Plain == 0 && new NewSongBank(new PlaysOn(440, true)).Note(bar, 0).Plain == 1 && first.Plain == 0, "a bar that is one pure tone is known, so it may not ring for long");
    }

    static void Sound()
    {
        var song = new NewSong(4101, NewSongMood.Meadow, NewSongEnergy.Calm, NewSongGame.Spyro1);
        short[] sound = NewSongMaker.Make(song, new MadeUp(NewSongGame.Spyro1));
        int sectors = NewSongMaker.Sectors(song);
        Check(sound.Length == sectors * 2 * XaAudio.FramesPerSector, "the sound is whole sectors long");
        Check(sound.SequenceEqual(NewSongMaker.Make(song, new MadeUp(NewSongGame.Spyro1))), "made twice it is the same sound, sample for sample");
        double power = Math.Sqrt(sound.Average(s => (double)s * s)) / 32768;
        Check(power is > 0.05 and < 0.4 && sound.Max(s => Math.Abs((int)s)) < 32767, $"loud enough and never clipped ({power:0.000})");
        // Where it starts again: no sharper a step than the song has anyway.
        double Step(int i, int j) => Math.Abs(sound[2 * i] - sound[2 * j]) + Math.Abs(sound[2 * i + 1] - sound[2 * j + 1]);
        int frames = sound.Length / 2;
        double join = Step(0, frames - 1), sharpest = Enumerable.Range(1, frames - 1).Max(i => Step(i, i - 1));
        Check(join < sharpest, $"the end runs into the start ({join:0} against {sharpest:0})");
        // As the discs keep it, and back.
        byte[][] xa = NewSongMaker.Xa(sound);
        short[] back = NewSongMaker.Decode(xa);
        double error = 0, all = 0;
        for (int i = 4 * XaAudio.FramesPerSector; i < sound.Length; i++) { error += Math.Pow(sound[i] - back[i], 2); all += Math.Pow(sound[i], 2); }
        Check(xa.Length == sectors && xa.All(s => s.Length == XaAudio.SectorDataBytes) && error < all / 100, $"coded as the discs keep music it stays the same song (error {Math.Sqrt(error / all):0.000})");
        using var file = new MemoryStream();
        NewSongMaker.WriteWave(file, sound);
        byte[] wave = file.ToArray();
        Check(wave.Length == 44 + 2 * sound.Length && Encoding.ASCII.GetString(wave, 0, 4) == "RIFF" && BitConverter.ToInt32(wave, 4) == wave.Length - 8 && BitConverter.ToInt32(wave, 24) == XaAudio.SampleRate,
            "the WAV file holds it");
        Ending(song, sound);
        using var stop = new CancellationTokenSource();
        stop.Cancel();
        try { NewSongMaker.Make(song, new MadeUp(NewSongGame.Spyro1), stop.Token); Check(false, "a song given up stops"); }
        catch (OperationCanceledException) { Check(true, "a song given up stops"); }
        try { NewSongMaker.Make(song with { Sounds = NewSongGame.All }, new MadeUp(NewSongGame.Spyro1)); Check(false, "a disc that isn't there is asked for"); }
        catch (InvalidDataException) { Check(true, "a disc that isn't there is asked for"); }
    }

    /// <summary>How loud (dB) the sound is over a stretch of seconds, and at its middle (half of the twentieths of a second are louder).</summary>
    static double Loud(short[] sound, double from, double to)
    {
        double sum = 0;
        int a = Math.Max(0, (int)(from * XaAudio.SampleRate)), b = Math.Min(sound.Length / 2, (int)(to * XaAudio.SampleRate));
        for (int i = 2 * a; i < 2 * b; i++) sum += (double)sound[i] * sound[i];
        return 10 * Math.Log10(sum / (2 * (b - a)) + 1e-3);
    }
    static double Middle(short[] sound) => Enumerable.Range(0, sound.Length / 3780).Select(i => Loud(sound, i / 20.0, (i + 1) / 20.0)).Order().ElementAt(sound.Length / 7560);

    /// <summary>The song's end. The console can't join it to the start (the drive goes back for that: half a second of nothing), and
    /// none of the games' 106 level songs is loud when it comes (the loudest is 21 dB under its middle): nor may ours be.</summary>
    static void Ending(NewSong song, short[] circle)
    {
        var score = NewSongMaker.Score(song);
        var take = NewSongMaker.Take(song, new MadeUp(NewSongGame.Spyro1));
        double middle = Middle(circle), long1 = circle.Length / 2.0 / XaAudio.SampleRate;
        Check(take.Round.SequenceEqual(circle), "the song itself is made as before");
        Check(Loud(circle, long1 - 0.2, long1) > middle - 12, "once round, the song is loud to its last beat (it runs into its start)");
        const int stereo = 2 * XaAudio.FramesPerSector;
        byte[][] round = NewSongMaker.Xa(circle);
        foreach (int room in new[] { score.Sectors, 3000, 4851 })
        {
            int bars = NewSongEnding.Bars(score, room);
            short[] played = NewSongEnding.Play(score, take, bars);
            double end = played.Length / 2.0 / XaAudio.SampleRate, late = Loud(played, end - 6, end - 4);
            Check(Loud(played, end - 0.2, end) < middle - 25 && Loud(played, end - 1.6, end - 1.4) < middle - 18 && late < middle - 6 && late > middle - 18 && Loud(played, end - 13, end - 11) > middle - 6,
                $"in {room} sectors it fades away as the games' songs do ({Loud(played, end - 13, end - 11) - middle:0.0}, {late - middle:0.0}, {Loud(played, end - 1.6, end - 1.4) - middle:0.0}, {Loud(played, end - 0.2, end) - middle:0.0} dB)");
            // Between the opening and the fade: the circle, sample for sample, and its own sectors.
            int from = NewSongEnding.OpeningSectors, to = NewSongEnding.FadeFrom(score, bars) / XaAudio.FramesPerSector;
            Check(Enumerable.Range(from, to - from).All(i => played.AsSpan(i * stereo, stereo).SequenceEqual(circle.AsSpan(i % score.Sectors * stereo, stereo))), "until then it is the song sample for sample, however often it goes round");
            byte[][] disc = NewSongEnding.Xa(score, take, bars);
            Check(disc.Length == NewSongMaker.Sectors(song, room) && Enumerable.Range(from, to - from).All(i => disc[i].AsSpan().SequenceEqual(round[i % round.Length])), "and so are its sectors on the disc");
            short[] heard = NewSongMaker.Decode(disc);
            double error = 0, all = 0;
            for (int i = 0; i < heard.Length; i++) { error += Math.Pow(played[i] - heard[i], 2); all += Math.Pow(played[i], 2); }
            Check(error < all / 100 && Loud(heard, end - 0.2, end) < middle - 25 && Math.Abs((int)heard[^1]) < 200, $"the console plays that end (error {Math.Sqrt(error / all):0.000})");
        }
        // Its beginning: nothing rings on from a bar that wasn't played, and it is the circle by the time the opening is over.
        int least = Math.Min(20, take.Opening.Length);
        Check(take.Opening.Length == NewSongEnding.OpeningSectors * stereo && Enumerable.Range(take.Opening.Length - stereo, stereo).All(i => Math.Abs(take.Opening[i] - circle[i]) <= 2), "the opening leads into the song without a seam");
        Check(take.Opening.Take(least).All(s => Math.Abs((int)s) < 1500), $"and starts from silence ({take.Opening.Take(least).Max(s => Math.Abs((int)s))})");
        // Where songs of every mood end: a whole bar, the end of a main part, in the room there is, at most three times through.
        var many = Enumerable.Range(0, 54).Select(i => NewSongMaker.Score(new NewSong(700 + i, (NewSongMood)(i % 9), (NewSongEnergy)(i / 9 % 3), NewSongGame.All))).ToList();
        bool Right(NewSongScore s, int room)
        {
            int bars = NewSongEnding.Bars(s, room), sectors = NewSongEnding.Sectors(s, room), within = (bars - 1) % s.Bars + 1;
            var last = s.Parts.First(p => p.Bar + p.Bars == within);
            return sectors <= Math.Max(room, s.Sectors) && bars >= s.Bars && bars <= NewSongEnding.MostTimes * s.Bars && last.Letter is 'A' or 'B' or 'C'
                && (sectors + s.Sectors > room || bars >= 2 * s.Bars) && NewSongEnding.Sectors(s, sectors) == sectors && (sectors * (long)XaAudio.FramesPerSector - NewSongEnding.FadeFrom(s, bars)) / (double)XaAudio.SampleRate is > 9 and < 12.5;
        }
        Check(many.All(s => new[] { s.Sectors, 2372, 2840, 3437, 4100, 4851, 9000 }.All(room => Right(s, room))), "songs of every mood end with a main part, as late as their place on the disc allows");
        double Longer(NewSongScore s, int room) => NewSongEnding.Sectors(s, room) / (double)room;
        Check(many.Average(s => Longer(s, 3437)) > 0.85, $"and fill most of it ({many.Average(s => Longer(s, 3437)):0.00})");
        var given = NewSongInPlace.Entries([1, 2, 3, 4], [10, 11, 12], e => e == 11 ? 4000 : e == 10 ? 3000 : 2000, s => s == 4 ? 2100 : 1700 + s * 100);
        Check(given.Count == 3 && given[4] == 11 && given[3] == 10 && given[2] == 12 && NewSongInPlace.Entries([1], [5], _ => 100, _ => 200).Count == 0, "the longest song goes over the longest of the game's own");
    }

    static void Choosing()
    {
        Check(NewSongChooser.MoodOf(null, "Stone Hill") == NewSongMood.Meadow && NewSongChooser.MoodOf(LevelStyle.Swamp) == NewSongMood.Swamp && NewSongChooser.MoodOf(LevelStyle.Swamp, null, "Sgt. Byrd's Base") == NewSongMood.Metal
            && NewSongChooser.MoodOf(null, "Mushroom Speedway") == NewSongMood.Speedway, "a level's mood is by what it looks like, else by its kind");
        Check(YearOfTheDragonLevels.All.Count(l => NewSongChooser.MoodOf(null, l.Name) != NewSongMood.Meadow) >= 28 && Spyro2Levels.All.Count(l => NewSongChooser.MoodOf(null, l.Name) != NewSongMood.Meadow) >= 24, "the games' levels have moods of their own");
        var one = NewSongChooser.For(123456789, NewSongMood.Ice, NewSongGame.Spyro1);
        Check(one == NewSongChooser.For(123456789, NewSongMood.Ice, NewSongGame.Spyro1) && one.Mood == NewSongMood.Ice && one.Sounds == NewSongGame.Spyro1 && one.Seed != NewSongChooser.For(123456790, NewSongMood.Ice, NewSongGame.Spyro1).Seed, "a level's seed always gives it the same song");
        var wanted = Enumerable.Range(0, 12).Select(i => (i, NewSongChooser.For(1000 + i, (NewSongMood)(i % 6), NewSongGame.All))).ToList();
        var given = NewSongChooser.Share(wanted, songs => songs.Values.Distinct().Count() <= 7)!;
        Check(given.Values.Distinct().Count() == 7 && given.Count == 12 && given.All(g => g.Value.Mood == wanted[g.Key].Item2.Mood), "where a game holds fewer, levels of the same mood share a song");
        Check(NewSongChooser.Share(wanted, _ => false) == null, "no room at all: nothing is given");
        var options = new RandomGameOptions { NewSongs = true };
        Check(options.NewSongSounds(NewSongGame.Spyro2) == NewSongGame.Spyro2 && (options with { NewSongs = false }).NewSongSounds(NewSongGame.All) == null
            && (options with { Sources = new(SourceGames.All, SourceGames.All, SourceGames.All, SourceGames.Spyro1, SourceGames.All, SourceGames.All, SourceGames.Spyro1) }).NewSongSounds(NewSongGame.All) == NewSongGame.Spyro1, "a random game's Music row says whose sounds");
        Check(RandomSources.Everything(SourceGames.All, BonusAssets.None, SceneryGame.Spyro2).NewSongs, "Chaos brings brand-new songs");
        // Games saved before brand-new songs: opened without them, asking for the same game, and saved again word for word.
        foreach (string host in new[] { "spyro1", "spyro2", "yotd" })
            foreach (bool chaos in new[] { false, true })
            {
                RandomSources? sources = chaos ? RandomSources.Everything(SourceGames.All, BonusAssets.None, SceneryGame.SpyroTheDragon) with { NewSongs = false } : null;
                var asked = new RandomGameOptions { Seed = 4242, Powers = true, Sources = sources };
                string Saved(RandomGameOptions o) => host == "yotd" ? YotdRandomGameRecord.From(new YotdRandomGameOptions { Game = o }).ToJson() : RandomGameRecord.From(o, host).ToJson();
                RandomGameOptions? Opened(string text) => host == "yotd" ? YotdRandomGameRecord.FromJson(text)?.Options().Game : RandomGameRecord.FromJson(text)?.Options();
                string old = Saved(asked);
                Check(!old.Contains("newSongs", StringComparison.OrdinalIgnoreCase) && Opened(old) is { NewSongs: false } again && again.NewSongSounds(NewSongGame.All) == null && again.Sources?.NewSongs != true && Saved(again) == old,
                    $"{host}: a random game saved before brand-new songs opens as the same game{(chaos ? " (Chaos)" : "")}");
                var with = asked with { NewSongs = true, Sources = sources == null ? null : sources with { NewSongs = true } };
                Check(Opened(Saved(with)) is { NewSongs: true } kept && kept.Sources?.NewSongs == with.Sources?.NewSongs, $"{host}: one with them keeps them{(chaos ? " (Chaos)" : "")}");
            }
    }

    static void Places()
    {
        NewSong Song(int i) => NewSongChooser.For(77_000 + i, (NewSongMood)(i % 9), NewSongGame.All);
        // Spyro the Dragon: all 35 levels a song of their own.
        var game = new SpyroGameMusic(Enumerable.Range(0, 35).ToDictionary(i => i, i => Song(i).TrackId));
        var places = CustomMusicSlots.Assign(game.Songs.Select(t => MusicTrackCatalog.FindAny(t)!), freed: CustomMusicSlots.Freed(game));
        Check(places.Count == 35 && places.Values.Distinct().Count() == 35 && !places.Values.Contains(20), "Spyro the Dragon: 35 levels, 35 brand-new songs, the title's music kept");
        var few = new SpyroGameMusic(Enumerable.Range(0, 3).ToDictionary(i => i, i => Song(i).TrackId));
        Check(CustomMusicSlots.Assign(few.Songs.Select(t => MusicTrackCatalog.FindAny(t)!), freed: CustomMusicSlots.Freed(few)).Values.All(p => MusicTrackCatalog.FreeSlots.Contains(p)), "a few take the free song places, and no track anyone hears");
        // Spyro 2.
        var two = new Spyro2Edits();
        var given2 = Spyro2LookEditing.SetNewSongs(two, [.. Spyro2Levels.All.Select(l => (l, Song(l.Index)))]);
        Check(given2 != null && given2.Values.Distinct().Count() >= 26 && Spyro2SongsFromSpyro1.Plan(two).Problem == null && Spyro2Levels.All.All(l => Spyro2LookEditing.Spyro1SongOf(two, l) == given2[l.Index].TrackId),
            $"Spyro 2: its {Spyro2Levels.Count} levels play {given2?.Values.Distinct().Count()} brand-new songs");
        // (Each as long as its place takes: a song that ends every minute and a half ends too often.)
        double Seconds(int sectors) => sectors * (double)XaAudio.FramesPerSector / XaAudio.SampleRate;
        var plan2 = Spyro2SongsFromSpyro1.Plan(two).Plan!.Songs;
        Check(plan2.All(s => s.Sectors <= (s.Over ? Spyro2Music.SlotSectors(Spyro2Music.All[s.Entry]) : Spyro2SongsFromSpyro1.NewSongRoomAfterEnd)) && plan2.Average(s => Seconds(s.Sectors)) > 160 && plan2.Min(s => Seconds(s.Sectors)) >= 100,
            $"Spyro 2: they play {plan2.Min(s => Seconds(s.Sectors)):0} to {plan2.Max(s => Seconds(s.Sectors)):0} s, {plan2.Average(s => Seconds(s.Sectors)):0} on average, before they end");
        // Year of the Dragon.
        var three = new YotdEdits();
        var levels = YotdRandomGame.Randomized;
        var said = YotdRandomGame.SetSongs(three, levels, YotdSongShuffle.Own, 5, false, false, brandNew: l => Song(l.Index));
        var plays = levels.Select(l => three.LookOf(l.Index)?.OtherSong).ToList();
        Check(said.Count == levels.Count && plays.All(p => p is int t && NewSong.IsNew(t)) && plays.Distinct().Count() >= levels.Count - 3 && YearOfTheDragonSongs.Plan(three).Problem == null, $"Year of the Dragon: {levels.Count} levels play {plays.Distinct().Count()} brand-new songs");
        var plan3 = YearOfTheDragonSongs.Plan(three).Plan!.Songs;
        Check(plan3.All(s => s.Over && s.Sectors <= YearOfTheDragonSongs.ReleaseSongPlaces[s.Entry].Sectors) && plan3.Average(s => Seconds(s.Sectors)) > 170 && plan3.Min(s => Seconds(s.Sectors)) >= 130,
            $"Year of the Dragon: they play {plan3.Min(s => Seconds(s.Sectors)):0} to {plan3.Max(s => Seconds(s.Sectors)):0} s, {plan3.Average(s => Seconds(s.Sectors)):0} on average, before they end");
        Check(YotdEdits.FromJson(three.ToJson()).LookOf(levels[0].Index)?.OtherSong == plays[0], "a project keeps a brand-new song as its number");
    }
}
