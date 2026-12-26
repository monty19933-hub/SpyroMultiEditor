using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;

/// <summary>Treasure and enemies set out in pieces that belong to their rooms (<see cref="SetPieces"/>): nothing added, lost or put out of
/// reach, most of it in even pieces of one kind, a reward at the end of a side way, trails between rooms, a quiet start.</summary>
internal static class SetPieceCases
{
    internal static void Run(LevelCatalog catalog, Action<bool, string> check)
    {
        // 1. Two halls joined by a long way with a side way that leads nowhere else.
        List<(Vector3f, Vector3f, Vector3f, Spyro2ScatterFloor.Ground)> t = [];
        void Rect(float x0, float y0, float x1, float y1)
        {
            t.Add((new(x0, y0, 400), new(x1, y0, 400), new(x1, y1, 400), Spyro2ScatterFloor.Ground.Plain));
            t.Add((new(x0, y0, 400), new(x1, y1, 400), new(x0, y1, 400), Spyro2ScatterFloor.Ground.Plain));
        }
        Rect(1000, 1000, 1960, 1960); Rect(1960, 1360, 3560, 1600); Rect(3560, 960, 4680, 2080); Rect(2600, 1600, 2840, 2720);
        var floor = new Spyro2ScatterFloor(t); var start = new Vector3f(1200, 1480, 400); var survey = floor.Survey(start, requireReturn: true);
        List<SetPieces.Thing> Things()
        {
            var rnd = new LevelRandom(5); var spots = survey.Order.Where(c => survey.Openness(c) >= 2).Select(floor.Point).ToList();
            return [.. Enumerable.Range(0, 60).Select(k => { var p = spots[(int)(rnd.NextDouble() * spots.Count)]; return k < 40 ? new SetPieces.Thing(p, k % 2, SetPieces.Role.Gem, k % 2 == 0 ? 1 : 2) : k < 52 ? new SetPieces.Thing(p, 10 + k % 2, SetPieces.Role.Holder) : new SetPieces.Thing(p, 20, SetPieces.Role.Enemy); })];
        }
        (List<SetPieces.Thing> Things, bool Done) Set(long seed)
        {
            var things = Things(); List<Vector3f> taken = [];
            bool done = new SetPieces(survey, seed) { Trails = true, Ends = [new(2720, 2680, 400)], Opening = (p => SetPieces.Gap(p, start) < 450, 4, true) }
                .Compose(things, _ => { }, (_, at) => taken.All(q => SetPieces.Gap(q, at) >= 76), thing => taken.Add(thing.At));
            return (things, done);
        }
        int all = 0, together = 0, uneven = 0, mixed = 0, near = 0, unrewarded = 0, untrailed = 0, cueless = 0; bool same = true, reached = true, apart = true, laid = true;
        for (long seed = 1; seed <= 12; seed++)
        {
            var (things, done) = Set(seed); laid &= done;
            same &= things.Select(q => q.At).SequenceEqual(Set(seed).Things.Select(q => q.At));
            reached &= things.All(q => floor.Under(q.At with { Z = q.At.Z + 8 }, 8, 24) is { } c && survey.Reached(c));
            for (int i = 0; i < things.Count; i++) for (int j = 0; j < i; j++) apart &= SetPieces.Gap(things[i].At, things[j].At) >= 60;
            foreach (var g in things.GroupBy(q => q.Group))
            {
                var of = g.ToList(); all += of.Count; if (of.Count > 1) together += of.Count;
                if (of.Select(q => q.Kind).Distinct().Count() > 2 || of.Select(q => q.Role).Distinct().Count() > 1) mixed++;
                if (of[0].Role != SetPieces.Role.Gem || of.Count < 3) continue;
                var steps = of.Select(q => of.Where(p => p != q).Min(p => SetPieces.Gap(p.At, q.At))).ToList(); if (steps.Max() > 1.45 * steps.Min()) uneven++;
            }
            int about = things.Count(q => q.Role == SetPieces.Role.Gem && SetPieces.Gap(q.At, start) < 450); near = Math.Max(near, about); if (about == 0) cueless++;
            if (!things.Any(q => q.Role != SetPieces.Role.Enemy && SetPieces.Gap(q.At, new(2720, 2680, 400)) < 280)) unrewarded++;
            if (!things.Any(q => q.Piece == "trail")) untrailed++;
        }
        check(laid && same && reached && apart, $"set pieces: everything is laid, the same from the same seed, within reach and apart (laid {laid}, same {same}, reached {reached}, apart {apart})");
        check(together >= 0.8 * all, $"set pieces: most of it stands in pieces ({together} of {all})");
        check(uneven == 0 && mixed == 0, $"set pieces: a piece's steps are even, and it is of one sort, or two that answer each other ({uneven} uneven, {mixed} mixed)");
        check(near <= 4 && cueless <= 2, $"set pieces: a few gems in the opening, no more ({near} at most; none in {cueless} of 12)");
        check(unrewarded == 0 && untrailed <= 3, $"set pieces: the side way's end has its reward, and gems lead along the way ({unrewarded} without, {untrailed} without a trail, of 12)");
        // A thing that may stand nowhere: the layout is given up, not half done in silence.
        check(!new SetPieces(survey, 3).Compose(Things(), _ => { }, (thing, _) => thing.Role != SetPieces.Role.Enemy, _ => { }) && SetPieces.LastFailure != null, "set pieces: what does not all fit is given up, with the reason");

        // 2. Spyro the Dragon's random objects on a made level: as many of each as without, more of them in pieces.
        var made = RandomLevelGenerator.Generate(new RandomLevelOptions { Seed = 8300, Style = LevelStyle.Valley, Size = LevelSize.Medium, Theme = "artisans" }, catalog, compile: false);
        var now = RandomLevelCases.Scatter(made.Scene, 11, 300, LevelDifficulty.Medium); LevelScatter.Plan before;
        SetPieces.Off = true; try { before = RandomLevelCases.Scatter(made.Scene, 11, 300, LevelDifficulty.Medium); } finally { SetPieces.Off = false; }
        int Treasure(LevelScatter.Plan r) => r.Treasure;
        check(Treasure(now) == Treasure(before) && now.Gems.Count == before.Gems.Count && now.Items.GroupBy(i => i.Kind).Where(g => g.Key == LevelScatter.Kind.Enemy || LevelScatter.Chests.Contains(g.Key)).OrderBy(g => g.Key).Select(g => (g.Key, g.Count()))
                .SequenceEqual(before.Items.GroupBy(i => i.Kind).Where(g => g.Key == LevelScatter.Kind.Enemy || LevelScatter.Chests.Contains(g.Key)).OrderBy(g => g.Key).Select(g => (g.Key, g.Count()))),
            $"set pieces: Spyro the Dragon's level keeps its treasure, chests and enemies ({Treasure(now)} and {Treasure(before)} of treasure, {now.Gems.Count} and {before.Gems.Count} gems)");
        check(!now.Gems.Select(g => g.Position).SequenceEqual(before.Gems.Select(g => g.Position)), "set pieces: and they stand elsewhere than without");
    }
}
