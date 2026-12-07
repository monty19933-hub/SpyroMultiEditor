using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Primitives;

/// <summary>Random objects measured against Insomniac's own levels (no disc): every kind of level of both games' lists a
/// few times, filled as the Random objects card fills it (300 treasure, three dragons, the way out), and measured the way
/// Spyro the Dragon's own 24 levels on foot were (study/insomniac.py, 2026-11-21):
/// <list type="bullet">
/// <item>gem trails: two in five of the game's loose gems lie in lines of three or more (43%), few alone (11%); the
/// random levels lay a share of theirs along their ways (before: 30% in lines, 19% alone, no trails);</item>
/// <item>along the walk: little lies right by the start (the game's first tenth of the walk holds 2-7% of its things) and
/// the far end is rewarded; dragons stand from the middle on;</item>
/// <item>the way out lies well along the walk but comes round near the start (the game's Return Home: three quarters of
/// the way along its walk, a third of the level's breadth from the start; before, the random levels' stood at the
/// far end: 0.93 of the walk, 0.82 of the level's reach from the start).</item>
/// </list>
/// The figures are pooled over the levels, with margins; old Random objects fails them.</summary>
internal static class InsomniacCases
{
    internal sealed record Figures(int Gems, int InLines, int Alone, int Trails, double[] Treasure, double[] Dragons, double ExitDepth, double ExitBack, int NearStart, int Levels)
    {
        /// <summary>Gems, chests, dragons and the way out that stand on no floor the walk from the start reaches.</summary>
        public int Unreached { get; init; }
        /// <summary>How far the way out stands from the start as the crow flies.</summary>
        public float ExitFromStart { get; init; }
    }

    /// <summary>One level's figures: its loose gems in line-shaped groups (chained within 220, 60 in height; three or
    /// more, three times longer than wide) and alone, its runs of three or more gems along one of its ways, its gems and
    /// chests and its dragons by tenths of the walk (Random objects' own walk, to its 98th hundredth), the way out's
    /// depth and its distance from the start against the level's reach as the crow flies, and loose gems within 450 of the start.</summary>
    internal static Figures Measure(SceneDocument scene, LevelScatter.Plan plan)
    {
        var gems = plan.Gems.Select(g => g.Position).ToList();
        var left = Enumerable.Range(0, gems.Count).ToList();
        int inLines = 0, alone = 0;
        while (left.Count > 0)
        {
            var group = new List<int> { left[^1] }; left.RemoveAt(left.Count - 1);
            for (int k = 0; k < group.Count; k++)
                foreach (int j in left.ToList())
                {
                    var a = gems[group[k]]; var b = gems[j];
                    if (MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y)) <= 220 && Math.Abs(a.Z - b.Z) <= 60) { group.Add(j); left.Remove(j); }
                }
            if (group.Count == 1) { alone++; continue; }
            if (group.Count < 3) continue;
            double mx = group.Average(i => gems[i].X), my = group.Average(i => gems[i].Y);
            double sxx = group.Sum(i => (gems[i].X - mx) * (gems[i].X - mx)), syy = group.Sum(i => (gems[i].Y - my) * (gems[i].Y - my)), sxy = group.Sum(i => (gems[i].X - mx) * (gems[i].Y - my));
            double tr = sxx + syy, det = sxx * syy - sxy * sxy, r = Math.Sqrt(Math.Max(0, tr * tr / 4 - det));
            if (tr / 2 + r >= 9 * Math.Max(tr / 2 - r, 1)) inLines += group.Count;
        }
        // Trails: three or more gems one after another on a way's points.
        int trails = 0;
        foreach (var way in scene.Ways ?? [])
        {
            int run = 0;
            foreach (var q in way)
            {
                bool on = gems.Any(g => (g.X - q.X) * (g.X - q.X) + (g.Y - q.Y) * (g.Y - q.Y) <= 40 * 40 && Math.Abs(g.Z - q.Z) <= 30);
                run = on ? run + 1 : 0;
                if (run == 3) trails++;
            }
        }
        var grid = new LevelFill.FloorGrid(scene);
        var walk = grid.Walk(scene.Spawn, swim: scene.Swimming);
        var level = walk.Keys.Where(grid.IsLevel).Select(c => walk[c]).Order().ToList();
        int reach = Math.Max(1, level[(int)(0.98 * (level.Count - 1))]);
        int? Tenth(Vector3f p)
        {
            var c = grid.Nearest(p with { Z = p.Z + 8 });
            return walk.TryGetValue(c, out int d) && Math.Abs(grid.Point(c).Z - p.Z) <= 40 ? Math.Min(9, 10 * d / reach) : null;
        }
        var treasure = new double[10];
        var dragons = new double[10];
        foreach (var p in gems.Concat(plan.Items.Where(i => LevelScatter.Chests.Contains(i.Kind)).Select(i => i.Position)))
            if (Tenth(p) is int t) treasure[t]++;
        foreach (var d in plan.Of(LevelScatter.Kind.Dragon)) if (Tenth(d.Position) is int t) dragons[t]++;
        // Every reward stands on floor Spyro reaches from his start (the walk: steps, ledges, jumps and glides).
        bool Reached(Vector3f p)
        {
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                {
                    var c = grid.Nearest(new Vector3f(p.X + dx * LevelFill.Cell, p.Y + dy * LevelFill.Cell, p.Z + 8));
                    if (walk.ContainsKey(c) && Math.Abs(grid.Point(c).Z - p.Z) <= 60) return true;
                }
            return false;
        }
        int unreached = gems.Concat(plan.Items.Where(i => LevelScatter.Chests.Contains(i.Kind) || i.Kind is LevelScatter.Kind.Dragon or LevelScatter.Kind.Exit or LevelScatter.Kind.Key).Select(i => i.Position)).Count(p => !Reached(p));
        double exitDepth = double.NaN, exitBack = double.NaN;
        float Flat(Vector3f a, Vector3f b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
        if (plan.Of(LevelScatter.Kind.Exit).FirstOrDefault() is { } exit)
        {
            var c = grid.Nearest(exit.Position with { Z = exit.Position.Z + 8 });
            if (walk.TryGetValue(c, out int d)) exitDepth = Math.Min(1, d / (double)reach);
            float far = walk.Keys.Where(grid.IsLevel).Max(k => Flat(grid.Point(k), scene.Spawn));
            exitBack = Flat(exit.Position, scene.Spawn) / Math.Max(1, far);
        }
        int near = gems.Count(g => Flat(g, scene.Spawn) <= 450);
        float exitFromStart = plan.Of(LevelScatter.Kind.Exit).Select(e => Flat(e.Position, scene.Spawn)).DefaultIfEmpty(float.NaN).First();
        return new(gems.Count, inLines, alone, trails, treasure, dragons, exitDepth, exitBack, near, 1) { Unreached = unreached, ExitFromStart = exitFromStart };
    }

    public static void Run(LevelCatalog catalog, Action<bool, string> check)
    {
        int gems = 0, inLines = 0, alone = 0, levels = 0, withTrails = 0, withWays = 0, near = 0;
        var treasure = new double[10]; var dragons = new double[10];
        List<double> exitDepth = [], exitBack = [];
        foreach (var kind in LevelKinds.Spyro1.Concat(LevelKinds.Spyro2))
            foreach (long seed in new[] { 31L, 32L })
            {
                var r = RandomLevelGenerator.Generate(new RandomLevelOptions { Seed = seed, Style = kind, Size = LevelSize.Medium }, catalog, compile: false);
                var plan = RandomLevelCases.Scatter(r.Scene, seed, 300, LevelDifficulty.Medium);
                var f = Measure(r.Scene, plan);
                string what = $"Insomniac figures: {kind} {seed}";
                Console.WriteLine($"{what}: {f.Gems} gems, {f.InLines} in lines, {f.Alone} alone, {f.Trails} trails, near start {f.NearStart}; treasure along {string.Join(" ", f.Treasure)}; dragons {string.Join(" ", f.Dragons)}; exit depth {f.ExitDepth:0.00} back {f.ExitBack:0.00}");
                check(plan.Of(LevelScatter.Kind.Exit).Count() == 1 && plan.Of(LevelScatter.Kind.Dragon).Count() == 3, $"{what}: the way out and three dragons placed");
                check(!(f.ExitFromStart < LevelScatter.ExitFromStart - 1), $"{what}: the way out is not right by the start ({f.ExitFromStart:0} from it)");
                check(f.Unreached == 0, $"{what}: every gem, chest, key, dragon and the way out stand where Spyro walks, jumps or glides to from his start ({f.Unreached} not)");
                gems += f.Gems; inLines += f.InLines; alone += f.Alone; levels++; near += f.NearStart;
                if (r.Scene.Ways is { Count: > 0 }) { withWays++; if (f.Trails > 0) withTrails++; }
                for (int t = 0; t < 10; t++) { treasure[t] += f.Treasure[t]; dragons[t] += f.Dragons[t]; }
                if (!double.IsNaN(f.ExitDepth)) exitDepth.Add(f.ExitDepth);
                if (!double.IsNaN(f.ExitBack)) exitBack.Add(f.ExitBack);
            }
        double all = treasure.Sum(), allDragons = dragons.Sum();
        Console.WriteLine($"Insomniac figures over {levels} levels: {inLines / (double)gems:0%} of {gems} gems in lines, {alone / (double)gems:0%} alone, trails in {withTrails} of {withWays} levels with ways, " +
            $"{near / (double)levels:0.0} gems within 450 of the start; treasure along the walk {string.Join(" ", treasure.Select(v => $"{v / all:0.00}"))}; dragons {string.Join(" ", dragons.Select(v => $"{v / allDragons:0.00}"))}; " +
            $"way out depth {exitDepth.Average():0.00}, back {exitBack.Average():0.00}");
        check(inLines >= 0.38 * gems, $"Insomniac figures: gems lie in lines as the game's do ({inLines / (double)gems:0%} of {gems}, the game's 43%)");
        // (16%: over these 20 levels the share moves a point or two whenever the levels' land changes, 13% before the
        // land between parts was lowered on 2026-11-28 and 15% after, with no change to how gems are placed.)
        check(alone <= 0.16 * gems, $"Insomniac figures: few gems lie alone ({alone / (double)gems:0%}, the game's 11%)");
        check(withTrails >= 0.75 * withWays, $"Insomniac figures: gem trails along the ways ({withTrails} of {withWays} levels)");
        check(near <= 1.6 * levels, $"Insomniac figures: the start is not crowded with gems ({near / (double)levels:0.0} within 450 a level)");
        check(treasure[0] <= 0.07 * all, $"Insomniac figures: little treasure in the first tenth of the walk ({treasure[0] / all:0.00}, the game's 0.02-0.07)");
        check(treasure[7] + treasure[8] + treasure[9] >= 0.22 * all, $"Insomniac figures: the far end rewarded ({(treasure[7] + treasure[8] + treasure[9]) / all:0.00} in the last three tenths)");
        check(dragons[0] + dragons[1] <= 0.08 * allDragons, $"Insomniac figures: dragons stand from the middle of the walk on ({(dragons[0] + dragons[1]) / allDragons:0.00} in its first fifth)");
        check(exitDepth.Average() >= 0.6, $"Insomniac figures: the way out lies well along the walk ({exitDepth.Average():0.00})");
        check(exitBack.Average() <= 0.65, $"Insomniac figures: the way out comes round towards the start ({exitBack.Average():0.00} of the level's reach from it)");
    }
}
