using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Primitives;

/// <summary>No way out of a level over its outer edge (<see cref="RimWalls"/>, no disc): a ramp up to an edge has a wall, a bank too steep
/// to climb has none, and made levels of the kinds whose banks run out low are shut, with nothing drawn differently.</summary>
internal static class RimCases
{
    private static (List<Vector3f[]> Walls, int Ways, int Left) Look(IReadOnlyList<(Vector3f[], bool, bool)> solid, List<Vector3f[]> hidden, Vector3f start)
    {
        var walls = RimWalls.Find(solid, hidden, start).Select(w => w.Vertices).ToList(); int ways = RimWalls.Last.Ways; RimWalls.Find(solid, [.. hidden, .. walls], start);
        return (walls, ways, RimWalls.Last.Ways);
    }

    /// <summary>How near the edge's walls stand to the rooms' and ways' own floor, seen from above, and how many are within 100 of it.</summary>
    private static string Nearest(RandomLevelResult made)
    {
        var walls = (made.Scene.CollisionFaces ?? []).Where(f => f.Edge != null).Select(f => (A: f.Vertices[0], B: f.Vertices[1], Low: f.Vertices.Min(v => v.Z), High: f.Vertices.Max(v => v.Z))).ToList(); if (walls.Count == 0) return "-";
        static double To(Vector3f p, Vector3f a, Vector3f b)
        {
            double dx = b.X - a.X, dy = b.Y - a.Y, l = dx * dx + dy * dy, t = l == 0 ? 0 : Math.Clamp(((p.X - a.X) * dx + (p.Y - a.Y) * dy) / l, 0, 1);
            return Math.Sqrt((a.X + t * dx - p.X) * (a.X + t * dx - p.X) + (a.Y + t * dy - p.Y) * (a.Y + t * dy - p.Y));
        }
        var floor = made.Scene.Surfaces.Where((_, k) => k < made.PlayFloor.Count && made.PlayFloor[k]).Select(s => s.Vertices).ToList(); var away = new List<(double D, Vector3f At)>();
        foreach (var w in walls)
        {
            double best = double.MaxValue; Vector3f at = w.A;
            foreach (var f in floor)
            {
                if (f.Min(v => v.Z) > w.High || f.Max(v => v.Z) < w.Low - 120) continue;
                for (int k = 0; k < f.Length; k++) { double d = Math.Min(To(f[k], w.A, w.B), Math.Min(To(w.A, f[k], f[(k + 1) % f.Length]), To(w.B, f[k], f[(k + 1) % f.Length]))); if (d < best) { best = d; at = f[k]; } }
            }
            away.Add((best, at));
        }
        var near = away.Where(a => a.D < 100).OrderBy(a => a.D).ToList();
        return $"{away.Min(a => a.D):0}, {near.Count} within 100" + (near.Count > 0 ? $" ({string.Join(" ", near.Take(6).Select(a => $"{a.At.X:0},{a.At.Y:0},{a.At.Z:0}:{a.D:0}"))})" : "");
    }

    public static void Run(LevelCatalog catalog, Action<bool, string> check)
    {
        static Vector3f V(double x, double y, double z) => new((float)x, (float)y, (float)z);
        // A floor 960 wide, its far side a bank: up to a flat top 160 wide, with nothing behind. The other sides are walls 400 high.
        static List<(Vector3f[], bool, bool)> Room(double bank, double high, double gap = 0)
        {
            var f = new List<(Vector3f[], bool, bool)>();
            for (int i = 0; i < 6; i++) for (int j = 0; j < 6; j++) f.Add(([V(i * 160, j * 160, 500), V(i * 160 + 160, j * 160, 500), V(i * 160 + 160, j * 160 + 160, 500), V(i * 160, j * 160 + 160, 500)], false, false));
            for (int j = 0; j < 6; j++)
            {
                double y = j * 160, e = 960 + bank;
                f.Add(([V(960, y, 500), V(e, y, 500 + high), V(e, y + 160, 500 + high), V(960, y + 160, 500)], false, false));
                f.Add(([V(e + gap, y, 500 + high), V(e + gap + 160, y, 500 + high), V(e + gap + 160, y + 160, 500 + high), V(e + gap, y + 160, 500 + high)], false, false));
            }
            return f;
        }
        List<Vector3f[]> sides = [];
        foreach (var (a, b) in new[] { ((0, 960), (0, 0)), ((0, 0), (1700, 0)), ((1700, 960), (0, 960)) })
            for (int k = 0; k < 4; k++) sides.Add([V(a.Item1, a.Item2, 800 - k * 100), V(b.Item1, b.Item2, 800 - k * 100), V(b.Item1, b.Item2, 700 - k * 100), V(a.Item1, a.Item2, 700 - k * 100)]);
        var ramp = Look(Room(400, 170), sides, V(300, 480, 500)); var steep = Look(Room(110, 260), sides, V(300, 480, 500)); var slit = Look(Room(400, 170, 24), sides, V(300, 480, 500));
        check(ramp.Ways > 0 && ramp.Left == 0 && ramp.Walls.Where(w => w.All(v => v.X == 1520)).ToList() is { Count: >= 6 } far && far.All(w => w.Max(v => v.Z) >= 670 + 84 + 40) && !ramp.Walls.Any(w => w.Any(v => v.X < 1300)), $"the level's edge: a ramp up to it has a wall there, higher than he jumps ({ramp.Walls.Count} pieces, {ramp.Ways} ways out before, {ramp.Left} after)");
        check(steep.Ways == 0 && steep.Walls.Count == 0, $"the level's edge: behind a bank he can't climb there is no wall ({steep.Walls.Count})");
        check(!slit.Walls.Any(w => w.All(v => v.X is 1360 or 1384)), "the level's edge: no wall stands at a slit he runs over");
        // Made levels: shut, and drawn as before.
        int open = 0, shut = 0, walls = 0, still = 0; SceneDocument? walled = null; bool same = true; var left = new List<string>();
        foreach (var (kind, seed) in new[] { (LevelStyle.Lagoon, 11L), (LevelStyle.Lagoon, 12L), (LevelStyle.Coast, 11L), (LevelStyle.Coast, 12L), (LevelStyle.Swamp, 11L), (LevelStyle.Swamp, 12L), (LevelStyle.Mountain, 11L), (LevelStyle.Valley, 11L), (LevelStyle.Canyon, 11L), (LevelStyle.Castle, 11L) })
        {
            var options = new RandomLevelOptions { Seed = seed, Style = kind, Size = LevelSize.Medium, Swimming = kind is LevelStyle.Lagoon or LevelStyle.Coast };
            var made = RandomLevelGenerator.Generate(options, catalog, compile: false); var now = made.Scene; SceneDocument before;
            RimWalls.RuleOff = true; try { before = RandomLevelGenerator.Generate(options, catalog, compile: false).Scene; } finally { RimWalls.RuleOff = false; }
            int Ways(SceneDocument s) { RimWalls.Find([.. s.Surfaces.Where(f => !f.NoCollision).Select(f => (f.Vertices, RimWalls.Harms(f.Kind), RimWalls.IsLoose(f.Group)))], [.. (s.CollisionFaces ?? []).Select(f => f.Vertices)], s.Spawn); return RimWalls.Last.Ways; }
            int was = Ways(before); RimWalls.Matched = []; RimWalls.Unmatched = []; int ways = Ways(now); var spots = RimWalls.Matched.Concat(RimWalls.Unmatched).Take(6).Select(p => $"{p.X:0},{p.Y:0},{p.Z:0}").ToList(); (RimWalls.Matched, RimWalls.Unmatched) = (null, null); if (was > 0) open++; still += ways; if (ways == 0) shut++; else left.Add($"{kind} {seed}: {ways} at {string.Join(" ", spots)}");
            if (ways > 0 && Environment.GetEnvironmentVariable("RIM_SAVE") is { } folder) File.WriteAllText(Path.Combine(folder, $"case-{kind}-{seed}.scene.json"), System.Text.Json.JsonSerializer.Serialize(now));
            if (walled == null && now.CollisionFaces?.Select(f => f.Edge).OfType<int>().Distinct().Count() > 1) walled = now;
            walls += (now.CollisionFaces?.Count ?? 0) - (before.CollisionFaces?.Count ?? 0);
            same &= (now with { CollisionFaces = null }).Fingerprint() == (before with { CollisionFaces = null }).Fingerprint();
            Console.WriteLine($"edge {kind} {seed}: {was} ways out before, {ways} now, {(now.CollisionFaces?.Count ?? 0) - (before.CollisionFaces?.Count ?? 0)} pieces of wall; nearest to the floor he is meant to use {Nearest(made)}");
        }
        // (Swamp 11 has a crack 25 wide between two banks, which is no edge to stand a wall on.)
        check(open > 0 && shut >= 9 && still <= 40, $"the level's edge: no way out of a made level ({open} of 10 had one before; still open: {string.Join(", ", left)})");
        check(same && walls > 0, $"the level's edge: nothing else about those levels changes ({walls} pieces of invisible wall)");
        // A level too big with its walls gives those up, the least needed first, and nothing else.
        var asked = new List<int?>(); var fits = walled == null ? null : RimWalls.Fit(walled, s => { asked.Add(s.CollisionFaces?.Max(f => f.Edge)); return s.CollisionFaces?.Any(f => f.Edge > 1) == true ? throw new InvalidDataException("too big") : s; });
        check(walled != null && fits != null && asked.Count > 1 && asked.SequenceEqual(asked.OrderDescending()) && asked.Distinct().Count() == asked.Count && ReferenceEquals(fits.Surfaces, walled.Surfaces) && fits.CollisionFaces?.Count(f => f.Edge == null) is var kept && (kept ?? 0) == walled.CollisionFaces!.Count(f => f.Edge == null) && (fits.CollisionFaces?.Count(f => f.Edge == 1) ?? 0) == walled.CollisionFaces!.Count(f => f.Edge == 1),
            $"the level's edge: a level too big with its walls gives up those first ({string.Join(", ", asked)})");
        var isles = new RandomLevelOptions { Seed = 11, Style = LevelStyle.SkyIslands, Size = LevelSize.Medium };
        check(RandomLevelGenerator.Generate(isles, catalog, compile: false).Scene.CollisionFaces is null or { Count: 0 }, "the level's edge: islands in the sky stay open all round");
    }
}
