using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Primitives;

/// <summary>Spyro 2's kinds of level (no disc): each made a few times and measured the way Spyro 2's own levels were
/// measured (Spyro2TerrainSmoke --layout-stats): how much of the floor is water, how far the floor climbs and on how many
/// terraces, how much wall it has against floor, how much of its outline's box it fills. Each kind keeps to its measured
/// character (scaled to a random level's size) and every floor is reached; the lagoon and the coast are swum in.</summary>
internal static class KindCases
{
    internal sealed record Shape(double Water, double Span, int Terraces, double WallsPerFloor, double Fill);

    /// <summary>A made level measured as Spyro 2's levels were: the play floor (by area), its swim water, walls.</summary>
    internal static Shape Measure(RandomLevelResult r)
    {
        double floor = 0, water = 0, walls = 0, x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
        var heights = new List<(double Z, double A)>();
        for (int k = 0; k < r.Scene.Surfaces.Count; k++)
        {
            var s = r.Scene.Surfaces[k]; var p = s.Vertices;
            double nx = 0, ny = 0, nz = 0;
            for (int i = 0; i < p.Length; i++)
            {
                var a = p[i]; var b = p[(i + 1) % p.Length];
                nx += (a.Y - b.Y) * (double)(a.Z + b.Z); ny += (a.Z - b.Z) * (double)(a.X + b.X); nz += (a.X - b.X) * (double)(a.Y + b.Y);
            }
            double len = Math.Sqrt(nx * nx + ny * ny + nz * nz);
            if (len <= 0) continue;
            double area = len / 2, up = Math.Abs(nz) / len;
            if (up < 0.3) { walls += area; continue; }
            if (up < 0.75) continue;
            if (s.Kind != null && s.Kind.Type is 0 or 3 && !s.NoCollision) { water += area; continue; }
            if (k >= r.PlayFloor.Count || !r.PlayFloor[k]) continue;
            floor += area; heights.Add((p.Average(v => v.Z), area));
            foreach (var v in p) { x0 = Math.Min(x0, v.X); y0 = Math.Min(y0, v.Y); x1 = Math.Max(x1, v.X); y1 = Math.Max(y1, v.Y); }
        }
        heights.Sort((a, b) => a.Z.CompareTo(b.Z));
        double total = heights.Sum(h => h.A);
        double At(double q) { double run = 0; foreach (var h in heights) { run += h.A; if (run >= q * total) return h.Z; } return heights[^1].Z; }
        int terraces = heights.GroupBy(h => (int)Math.Floor(h.Z / 32)).Count(g => g.Sum(h => h.A) >= 0.04 * floor);
        return new(water / (floor + water), At(0.98) - At(0.02), terraces, walls / floor, (floor + water) / ((x1 - x0) * (y1 - y0)));
    }

    public static void Run(LevelCatalog catalog, Action<bool, string> check)
    {
        var swim = AuthoredSurfaceKind.SwimWater;
        var shapes = new Dictionary<LevelStyle, List<(RandomLevelResult R, Shape S)>>();
        foreach (var kind in LevelKinds.Spyro2)
        {
            shapes[kind] = [];
            foreach (long seed in new[] { 11L, 12L, 13L })
            {
                string what = $"Spyro 2 kinds: {kind} {seed}";
                var options = new RandomLevelOptions { Seed = seed, Style = kind, Size = LevelSize.Medium, Swimming = true };
                var r = RandomLevelGenerator.Generate(options, catalog, compile: false);
                var shape = Measure(r);
                shapes[kind].Add((r, shape));
                Console.WriteLine($"kind {kind} {seed}: water {100 * shape.Water:0.0}%, span {shape.Span:0}, terraces {shape.Terraces}, walls/floor {shape.WallsPerFloor:0.00}, fill {shape.Fill:0.00}; {r.Report.Layout}");
                check(r.Report.Style == kind && r.Report.Summary.Contains(kind switch
                {
                    LevelStyle.Lagoon => "a lagoon", LevelStyle.Coast => "a coast", LevelStyle.TempleTown => "a temple town", _ => "badlands",
                }, StringComparison.Ordinal), $"{what}: made as asked and said so");
                check(r.Report.Unreached + r.Report.NoWayBack <= 0.03 * Math.Max(1, r.Report.RequiredFloors), $"{what}: floors reached and left ({r.Report.Unreached} unreached, {r.Report.NoWayBack} no way back of {r.Report.RequiredFloors})");
                if (seed == 11)
                {
                    var again = RandomLevelGenerator.Generate(options, catalog, compile: false);
                    check(again.Scene.Fingerprint() == r.Scene.Fingerprint(), $"{what}: the same seed and choices make the same level");
                }
            }
        }
        // Each kind's measured character (Spyro 2's levels are about 2 to 4 times a medium random level's floor: their
        // heights are scaled down accordingly).
        var lagoons = shapes[LevelStyle.Lagoon];
        check(lagoons.All(l => l.R.Report.Counts.ContainsKey("lagoon to swim in") && l.R.Report.Counts.ContainsKey("islet in a lake") && l.R.Scene.Swimming),
            "Spyro 2 kinds: every lagoon level has its lagoon to swim in, with an islet");
        check(lagoons.All(l => l.S.Water is > 0.06 and < 0.2), $"Spyro 2 kinds: a lagoon is about a tenth of the floor (Idol Springs, Sunny Beach, Summer Forest: 8-11%): {string.Join(", ", lagoons.Select(l => $"{100 * l.S.Water:0}%"))}");
        check(lagoons.All(l => l.S.Terraces >= 6), $"Spyro 2 kinds: the land round a lagoon stands on 6 terraces or more (measured 6-9): {string.Join(", ", lagoons.Select(l => l.S.Terraces))}");
        var coasts = shapes[LevelStyle.Coast];
        check(coasts.All(c => c.S.Water is > 0.2 and < 0.65 && c.R.Scene.Surfaces.Any(f => f.Kind == swim && f.TwoSided) && (c.R.Scene.CollisionFaces?.Count ?? 0) > 0),
            $"Spyro 2 kinds: a coast's sea is a large share of it (Dragon Shores 42%) and is swum in, walled at its edge: {string.Join(", ", coasts.Select(c => $"{100 * c.S.Water:0}%"))}");
        foreach (var (r, _) in coasts)
        {
            // The sea lies along one side: its middle well off the land's middle, on the plan's sea side.
            var sea = r.Scene.Surfaces.Where(f => f.Kind == swim && f.Vertices.Length == 4 && f.Vertices.Max(v => v.X) - f.Vertices.Min(v => v.X) < 300).ToList();
            var land = r.Scene.Surfaces.Where((f, k) => k < r.PlayFloor.Count && r.PlayFloor[k]).ToList();
            double sx = sea.Average(f => f.Vertices.Average(v => v.X)), sy = sea.Average(f => f.Vertices.Average(v => v.Y));
            double lx = land.Average(f => f.Vertices.Average(v => v.X)), ly = land.Average(f => f.Vertices.Average(v => v.Y));
            double spread = Math.Sqrt(land.Average(f => Math.Pow(f.Vertices.Average(v => v.X) - lx, 2) + Math.Pow(f.Vertices.Average(v => v.Y) - ly, 2)));
            check(Math.Sqrt((sx - lx) * (sx - lx) + (sy - ly) * (sy - ly)) > 0.4 * spread, $"Spyro 2 kinds: Coast {r.Report.Seed}'s sea lies along one side, not all round");
            float seaZ = sea[0].Vertices[0].Z;
            int beach = land.Count(f => f.Vertices.Any(v => Math.Abs(v.Z - seaZ) < 1));
            check(beach >= 8, $"Spyro 2 kinds: Coast {r.Report.Seed} has beaches down to the sea ({beach} floor faces at the water)");
        }
        var temples = shapes[LevelStyle.TempleTown];
        check(temples.All(t => t.S.WallsPerFloor >= 0.8), $"Spyro 2 kinds: a temple town has much wall to its floor (Glimmer 0.46, Colossus 1.79; castles' courts less): {string.Join(", ", temples.Select(t => t.S.WallsPerFloor.ToString("0.00")))}");
        check(temples.All(t => t.S.Terraces >= 6 || t.R.Report.Layout == "courts") && temples.Count(t => t.S.Terraces >= 7) >= 2,
            $"Spyro 2 kinds: a temple town stands on many terraces (measured 6-10): {string.Join(", ", temples.Select(t => t.S.Terraces))}");
        check(temples.All(t => t.R.Report.Counts.GetValueOrDefault("house") + t.R.Report.Counts.GetValueOrDefault("tower") >= 1) &&
            temples.Count(t => t.R.Report.Counts.GetValueOrDefault("house") + t.R.Report.Counts.GetValueOrDefault("tower") >= 3) >= 2, "Spyro 2 kinds: a temple town has its temples and towers");
        var badlands = shapes[LevelStyle.Badlands];
        check(badlands.All(b => b.S.Span <= 600 && b.S.Terraces >= 5), $"Spyro 2 kinds: badlands climb little on many low steps (measured 540-730 units, 8-11 terraces): {string.Join(", ", badlands.Select(b => $"{b.S.Span:0}/{b.S.Terraces}"))}");
        check(badlands.All(b => b.S.Fill <= 0.6), $"Spyro 2 kinds: badlands spread thin (Skelos Badlands fills 45% of its box): {string.Join(", ", badlands.Select(b => b.S.Fill.ToString("0.00")))}");
        check(badlands.Count(b => b.R.Scene.Surfaces.Any(f => f.Kind is { Type: 0, Param2: 1 })) >= 2, "Spyro 2 kinds: badlands' liquid is lava as a rule");
        // Without swimming: the lagoon is a moat, the coast's sea costs a life as Islands' does.
        var dryLagoon = RandomLevelGenerator.Generate(new RandomLevelOptions { Seed = 11, Style = LevelStyle.Lagoon, Size = LevelSize.Medium }, catalog, compile: false);
        var dryCoast = RandomLevelGenerator.Generate(new RandomLevelOptions { Seed = 11, Style = LevelStyle.Coast, Size = LevelSize.Medium }, catalog, compile: false);
        check(!dryLagoon.Scene.Swimming && dryLagoon.Scene.Surfaces.All(f => f.Kind != swim) && !dryCoast.Scene.Swimming && dryCoast.Scene.Surfaces.Any(f => f.Kind is { Type: 0, Param2: 0 }),
            "Spyro 2 kinds: without swimming a lagoon is a moat and a coast's sea is water that costs a life");
        // The seed's choice among one game's kinds, both games', or Spyro the Dragon's (as before).
        var spyro2 = Enumerable.Range(0, 8).Select(k => RandomLevelGenerator.Generate(new RandomLevelOptions { Seed = 300 + k, Kinds = LookGames.Spyro2, Size = LevelSize.Small }, catalog, compile: false).Report.Style).ToList();
        var both = Enumerable.Range(0, 12).Select(k => RandomLevelGenerator.Generate(new RandomLevelOptions { Seed = 300 + k, Kinds = LookGames.BothGames, Size = LevelSize.Small }, catalog, compile: false).Report.Style).ToList();
        var plain = Enumerable.Range(0, 8).Select(k => RandomLevelGenerator.Generate(new RandomLevelOptions { Seed = 300 + k, Size = LevelSize.Small }, catalog, compile: false).Report.Style).ToList();
        check(spyro2.All(LevelKinds.IsSpyro2) && spyro2.Distinct().Count() >= 3, $"Spyro 2 kinds: Surprise me from Spyro 2's kinds: {string.Join(", ", spyro2)}");
        check(both.Any(LevelKinds.IsSpyro2) && both.Any(k => !LevelKinds.IsSpyro2(k)), $"Spyro 2 kinds: Surprise me from both games' kinds: {string.Join(", ", both)}");
        check(plain.All(k => !LevelKinds.IsSpyro2(k)), "Spyro 2 kinds: Surprise me (Spyro the Dragon's kinds) stays with Spyro the Dragon's");
        // Made for the Spyro 2 tab (its own swimming water in Idol Springs), and compiled as Create BIN makes it.
        var tab = RandomLevelGenerator.Generate(new RandomLevelOptions { Seed = 21, Style = LevelStyle.Lagoon, Size = LevelSize.Small, Swimming = true, ForGame = SceneryGame.Spyro2, HostLevel = "Idol Springs" }, catalog, compile: false);
        check(tab.Report.Counts.ContainsKey("lagoon to swim in") && tab.Scene.Swimming, "Spyro 2 kinds: a lagoon made for a Spyro 2 level has its lagoon");
        foreach (var kind in new[] { LevelStyle.Lagoon, LevelStyle.Coast })
        {
            var prepared = NativeSwimming.Prepare(shapes[kind][0].R.Scene);
            try { NativeAuthoredMesh.Compile(prepared, prepared.Surfaces.Select(s => s.Material).OfType<AuthoredMaterial>().Distinct().ToList()); check(true, $"Spyro 2 kinds: {kind} compiles"); }
            catch (InvalidDataException e) { check(false, $"Spyro 2 kinds: {kind} does not compile: {e.Message}"); }
        }
    }
}
