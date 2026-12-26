using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Primitives;

/// <summary>A level's sea has no end to see (2026-12-22, no disc): levels by the sea made as 2.0 made them and as now. What is new is only
/// water no one reaches and the far side of the hills in it; none of it lies under the land; the sky is told the water's colour; and
/// from all over the floor Spyro walks on, the views in which the water ends at another colour are next to none.</summary>
internal static class FarSeaCases
{
    public static void Run(LevelCatalog catalog, Action<bool, string> check)
    {
        static string Key(AuthoredSurface s) => string.Join(";", s.Vertices.Select(v => $"{v.X},{v.Y},{v.Z}"));
        int views = 0, before = 0, after = 0, shores = 0, ahead = 0, aheadBefore = 0, close = 0, large = 0, largeBefore = 0;
        foreach (var (style, seed, game) in new[] { (LevelStyle.Coast, 1L, SceneryGame.SpyroTheDragon), (LevelStyle.Coast, 2L, SceneryGame.Spyro2), (LevelStyle.Islands, 1L, SceneryGame.SpyroTheDragon) })
        {
            var options = new RandomLevelOptions { Seed = seed, Style = style, Size = LevelSize.Medium, ForGame = game, Swimming = seed % 2 == 0 };
            RandomLevelResult old, now = RandomLevelGenerator.Generate(options, catalog, compile: false);
            FarSea.Off = true;
            try { old = RandomLevelGenerator.Generate(options, catalog, compile: false); } finally { FarSea.Off = false; }
            string name = $"far sea: {style} {seed}";
            // (The open water itself is laid anew: in smaller squares where a swimmer comes near.)
            var was = old.Scene.Surfaces.Where(s => !Open(s)).Select(Key).ToHashSet(StringComparer.Ordinal); var kept = now.Scene.Surfaces.Select(Key).ToHashSet(StringComparer.Ordinal);
            var added = now.Scene.Surfaces.Where(s => !was.Contains(Key(s))).ToList();
            check(was.IsSubsetOf(kept) && added.Count > 0 && added.Count(s => !Open(s)) <= 0.05 * was.Count && now.Scene.Surfaces.Count(Open) <= 0.2 * was.Count, $"{name} is the level it was with a little more beside it ({added.Count} faces more, {was.Count(k => !kept.Contains(k))} gone)");
            check(added.All(s => s.NoCollision), $"{name}: nothing of it is solid");
            var water = added.Where(s => FarSea.IsOpen(s.NoCollision, s.Kind, s.Job, s.Group, s.Vertices)).ToList();
            var land = now.Scene.Surfaces.Where((s, i) => !s.NoCollision && now.Faces[i].Zone is not ("bed" or "sea rim") && s.Job is not (SurfaceRole.Water or SurfaceRole.Goo or SurfaceRole.Lava)).ToList();
            // (Small squares reach a little under the outer hills, whose slopes no one walks on.)
            var over = water.Select(s => land.Where(l => Over(l.Vertices, s.Vertices.Average(v => v.X), s.Vertices.Average(v => v.Y))).ToList()).ToList();
            int under = over.Count(l => l.Any(x => x.Job != SurfaceRole.Cliff));
            check(water.Count > 0 && under <= 0.05 * water.Count, $"{name}: the new water does not run under the land ({under} of {water.Count} squares)");
            check(water.Zip(over).All(x => x.Second.All(l => l.Vertices.Min(v => v.Z) > x.First.Vertices[0].Z)), $"{name}: nor comes up through it");
            // The rock at the swum sea's edge and the bed close under the surface were painted over the water as strips afloat on it (owner's picture).
            if (options.Swimming == true)
            {
                static List<AuthoredSurface> Sunk(RandomLevelResult r)
                {
                    double top = r.Scene.Surfaces.Where((_, i) => r.Faces[i].Zone == "sea rim").Max(s => s.Vertices.Max(v => v.Z));
                    return [.. r.Scene.Surfaces.Where((s, i) => r.Faces[i].Zone == "sea rim" || r.Faces[i].Zone == "bed" && s.Vertices.Max(v => v.Z) is var z && z > top - 60 && z <= top)];
                }
                var (sunk, once) = (Sunk(now), Sunk(old));
                check(sunk.Count > 20 && sunk.All(s => s.Order == 7) && once.All(s => s.Order <= 3), $"{name}: the water is painted over what lies close under it ({sunk.Count} faces)");
            }
            check(old.Scene.SeaBelow == null && now.Scene.SeaBelow != null && now.Scene.SkyBelow == old.Scene.SkyBelow, $"{name}: the sky is told the water's colour, the ground's stays");
            var (s0, s1) = (Shores(now), Shores(old)); shores += s0.All; ahead += s0.Ahead; aheadBefore += s1.Ahead;
            Console.WriteLine($"{name}: {now.Scene.Surfaces.Count(Open)} squares of open water, {old.Scene.Surfaces.Count(Open)} before, {now.Scene.Surfaces.Count} faces");
            var (c0, c1) = (Close(now), Close(old)); close += c0.All; large += c0.Large; largeBefore += c1.Large;
            var (wet, bad) = PlacesLab.WaterShows(now, catalog); var (_, worse) = PlacesLab.WaterShows(old, catalog);
            views += wet; before += worse; after += bad;
        }
        Console.WriteLine($"far sea: its end shows in {after} of {views} views with water, {before} as 2.0 made them");
        check(views > 1000 && before > 0.4 * views, $"far sea: 2.0's water ended before Spyro's eyes ({before} of {views} views)");
        check(after <= 0.03 * views, $"far sea: the water runs to the horizon or to land ({after} of {views} views show an end)");
        check(shores > 300 && ahead == 0 && aheadBefore > 100, $"far sea: the water is never taken for nearer than the bank it meets, so none of it is painted over the shore ({ahead} of {shores} meetings, {aheadBefore} before)");
        var isles = Close(RandomLevelGenerator.Generate(new RandomLevelOptions { Seed = 2, Style = LevelStyle.Islands, Size = LevelSize.Small, ForGame = SceneryGame.YearOfTheDragon, Swimming = true }, catalog, compile: false));
        close += isles.All; large += isles.Large;
        check(close > 100 && large == 0 && largeBefore > 20, $"far sea: no square of the open water is so large that the game leaves it out before a swimmer at the end of the level's own ({large} of {close} close by, {largeBefore} before)");
        var inland = RandomLevelGenerator.Generate(new RandomLevelOptions { Seed = 1, Style = LevelStyle.Valley, Size = LevelSize.Small }, catalog, compile: false);
        check(inland.Scene.SeaBelow == null, "far sea: a level inland keeps its sky as it was");
    }

    private static bool Open(AuthoredSurface s) => FarSea.IsOpen(s.NoCollision, s.Kind, s.Job, s.Group, s.Vertices);

    /// <summary>The squares of the open water within 100 of the level's own (where the camera hangs over them), and those larger than 200.</summary>
    private static (int All, int Large) Close(RandomLevelResult r)
    {
        var own = r.Scene.Surfaces.Where((s, i) => r.Faces[i].Zone == "sea" && !Open(s)).SelectMany(s => s.Vertices).ToList(); int all = 0, large = 0;
        foreach (var s in r.Scene.Surfaces.Where(Open))
        {
            float x0 = s.Vertices.Min(v => v.X), x1 = s.Vertices.Max(v => v.X), y0 = s.Vertices.Min(v => v.Y), y1 = s.Vertices.Max(v => v.Y);
            if (!own.Any(v => MathF.Max(MathF.Max(x0 - v.X, v.X - x1), 0) is var dx && MathF.Max(MathF.Max(y0 - v.Y, v.Y - y1), 0) is var dy && dx * dx + dy * dy < 100 * 100)) continue;
            all++; if (Math.Max(x1 - x0, y1 - y0) > 202) large++;
        }
        return (all, large);
    }

    /// <summary>The meetings of the level's own water and dry ground (a corner over the same spot, the ground no lower), and those where the
    /// ground says it is farther than it is and the water less so (<see cref="FaceOrder"/>).</summary>
    private static (int All, int Ahead) Shores(RandomLevelResult r)
    {
        static (int, int) Spot(Vector3f v) => ((int)MathF.Round(v.X), (int)MathF.Round(v.Y));
        var water = new Dictionary<(int, int), List<AuthoredSurface>>(); int all = 0, ahead = 0;
        for (int i = 0; i < r.Scene.Surfaces.Count; i++)
            if (r.Scene.Surfaces[i] is { Group: null, Job: SurfaceRole.Water or SurfaceRole.Goo or SurfaceRole.Lava } s && r.Faces[i].Zone != "bed")
                foreach (var v in s.Vertices) { if (!water.TryGetValue(Spot(v), out var l)) water[Spot(v)] = l = []; l.Add(s); }
        for (int i = 0; i < r.Scene.Surfaces.Count; i++)
            if (r.Scene.Surfaces[i] is { Group: null, NoCollision: false, Kind: null, Order: > 0 and < 6 } g && g.Job is not (SurfaceRole.Water or SurfaceRole.Goo or SurfaceRole.Lava))
                foreach (var v in g.Vertices)
                    foreach (var w in water.GetValueOrDefault(Spot(v)) ?? [])
                        if (v.Z >= w.Vertices.Average(c => c.Z) - 4) { all++; if (w.Order < g.Order) ahead++; }
        return (all, ahead);
    }

    private static bool Over(Vector3f[] c, double x, double y)
    {
        bool inside = false;
        for (int i = 0, j = c.Length - 1; i < c.Length; j = i++)
            if (c[i].Y > y != c[j].Y > y && x < (c[j].X - c[i].X) * (y - c[i].Y) / (c[j].Y - c[i].Y) + c[i].X) inside = !inside;
        return inside;
    }
}
