using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Primitives;

/// <summary>Random levels read as the games' own (2026-11-28, <see cref="TrueSpyro"/>), checked without the discs: the
/// land between two parts is low enough to see over and never to jump on, the level's edge low only where no jump and
/// glide from any floor near carries Spyro over it (Spyro the Dragon only; Spyro 2's and Year of the Dragon's Spyro climbs
/// ledges), doorways' banks, caves and cliffs as they were; from inside the levels Spyro sees farther than before; he
/// starts towards the first room's edge on its own floor with room behind him for his camera and nothing planted in his
/// first view; trees and rocks stand in clumps; the same seed makes the same level; every floor is still reached.</summary>
internal static class TrueSpyroCases
{
    private static TerrainPlan TwoRooms(EnclosureKind kind, bool vistas = true)
    {
        var plan = new TerrainPlan { Noise = new TerrainNoise(new LevelRandom(5)), Kind = kind, Rise = 280, BankWidth = 220, CapWidth = 140, Ripple = 0, Rough = 0, Vistas = vistas };
        if (!vistas) plan.SeeOverHeight = TerrainPlan.SeeOver + 40;
        foreach (double x in new[] { 0.0, 1600.0 })
        {
            var z = new TerrainZone { Kind = "room", Z = 500, Z1 = 500, Wobble = 0, Blend = 0 };
            z.Discs.Add((x, 0, 500));
            plan.Add(z);
        }
        return plan;
    }

    private static double Height(TerrainPlan plan, double x, double y, bool on)
    {
        TrueSpyro.Off = !on;
        try { return plan.Height(TerrainPlan.Enclosure, x, y); }
        finally { TrueSpyro.Off = false; }
    }

    public static void Run(LevelCatalog catalog, Action<bool, string> check)
    {
        // 1. The land between two rooms 600 apart: as high as ever before, now a little over their floor.
        var banks = TwoRooms(EnclosureKind.Bank);
        double mid0 = Height(banks, 800, 0, false), mid1 = Height(banks, 800, 0, true);
        check(mid0 > 500 + 200 && mid1 <= 500 + TerrainPlan.SeeOver + 1 && mid1 >= 500 + SpyroMoves.JumpHeight + 20,
            $"true levels: the bank between two rooms stands {mid1 - 500:0} over their floor (seen over, not jumped on; {mid0 - 500:0} before)");
        // Its foot as steep as ever (no walking or charging up it).
        double foot0 = Height(banks, 560, 0, false), foot1 = Height(banks, 560, 0, true);
        check(Math.Abs(foot1 - foot0) < 1 || foot1 >= 500 + 0.8 * (foot0 - 500), $"true levels: the bank's steep foot is kept ({foot1 - 500:0} over the floor 60 out, {foot0 - 500:0} before)");
        // The level's edge beyond the rooms: never under what a held jump and glide from the floor reaches, never higher than it was.
        bool edge = true;
        for (double d = 40; d <= 300; d += 20)
        {
            double h = Height(banks, -500 - d, 0, true), full = Height(banks, -500 - d, 0, false);
            edge &= h <= full + 0.5 && h >= Math.Min(full, 500 + SpyroMoves.JumpHeight + 40 - Math.Max(0, d - 100) / SpyroMoves.GlideRatio) - 0.5;
        }
        check(edge, "true levels: the level's edge is never lower than a jump and glide from the floor reaches, nor higher than it was");
        // A high floor near the edge keeps the edge high enough that a glide from it does not carry Spyro out.
        var high = TwoRooms(EnclosureKind.Bank);
        var hill = new TerrainZone { Kind = "summit", Z = 800, Z1 = 800, Wobble = 0, Blend = 0, Priority = 5 };
        hill.Discs.Add((-300, 0, 150));
        high.Add(hill);
        bool overGlide = true; string hillWhy = "";
        for (double d = 40; d <= 300; d += 20)
        {
            double h = Height(high, -500 - d, 0, true), full = Height(high, -500 - d, 0, false);
            double need = 800 + SpyroMoves.JumpHeight + 40 - Math.Max(0, (d + 200) - 100) / SpyroMoves.GlideRatio;
            if (h < Math.Min(full, need) - 0.5) { overGlide = false; hillWhy = $"{d}: {h:0} < {Math.Min(full, need):0}"; }
        }
        check(overGlide, $"true levels: by a hilltop the edge stands over a glide from it, or as high as it was {hillWhy}");
        // Cliffs (canyons, castles), caves under rock, a doorway's bank: as before.
        var cliffs = TwoRooms(EnclosureKind.Cliff);
        check(Math.Abs(Height(cliffs, 800, 0, true) - Height(cliffs, 800, 0, false)) < 0.01, "true levels: cliffs between rooms stand as before");
        var walled = TwoRooms(EnclosureKind.Bank);
        walled.Walled.Add((800, 0, 380));
        check(Math.Abs(Height(walled, 800, 0, true) - Height(walled, 800, 0, false)) < 0.01, "true levels: a doorway's bank keeps its height");
        var cave = TwoRooms(EnclosureKind.Bank);
        cave.Zones[1].Roof = 200;
        check(Math.Abs(Height(cave, 1000, 0, true) - Height(cave, 1000, 0, false)) < 0.01, "true levels: the rock round a cave stands as before");
        var under = TwoRooms(EnclosureKind.Bank); under.Overlooks = false;
        check(Math.Abs(Height(under, 800, 0, true) - Height(under, 800, 0, false)) < 0.01, "true levels: a level without overlooks (caverns) as before");
        // Spyro 2 and Year of the Dragon: between rooms 40 higher, the edge as before.
        var s2 = TwoRooms(EnclosureKind.Bank, vistas: false);
        double s2mid = Height(s2, 800, 0, true);
        check(s2mid > mid1 + 30 && s2mid <= 500 + TerrainPlan.SeeOver + 41 && Math.Abs(Height(s2, -700, 0, true) - Height(s2, -700, 0, false)) < 0.01,
            $"true levels: Spyro 2's and Year of the Dragon's land between rooms {s2mid - 500:0} over the floor, their edge as before");

        // 2. Made levels: farther sight, the start, clumps, the same level from the same seed, every floor reached.
        var specs = new (LevelStyle Style, long Seed)[] { (LevelStyle.Valley, 3), (LevelStyle.Lagoon, 1), (LevelStyle.Coast, 7), (LevelStyle.Swamp, 3), (LevelStyle.Valley, 11), (LevelStyle.Lagoon, 12), (LevelStyle.TempleTown, 8), (LevelStyle.Badlands, 4) };
        var sightOn = new List<double>(); var sightOff = new List<double>();
        int moved = 0, firstRoomsBig = 0, inView = 0, pieces = 0, alone = 0, piecesOff = 0, aloneOff = 0, blocked = 0;
        foreach (var (style, seed) in specs)
        {
            var options = new RandomLevelOptions { Seed = seed, Style = style, Size = LevelSize.Medium };
            var on = RandomLevelGenerator.Generate(options, catalog, compile: false);
            RandomLevelResult off;
            TrueSpyro.Off = true;
            try { off = RandomLevelGenerator.Generate(options, catalog, compile: false); }
            finally { TrueSpyro.Off = false; }
            string where = $"true levels: {style} {seed}";
            check(on.Scene.Fingerprint() == RandomLevelGenerator.Generate(options, catalog, compile: false).Scene.Fingerprint(), $"{where}: the same seed makes the same level");
            check(on.Report.Summary.Contains("Every floor can be reached from the start and left again"), $"{where}: every floor can be reached from the start and left again");
            sightOn.Add(Sight(on)); sightOff.Add(Sight(off));
            if (Math.Abs(on.Scene.Spawn.X - off.Scene.Spawn.X) + Math.Abs(on.Scene.Spawn.Y - off.Scene.Spawn.Y) > 60) moved++;
            // Nothing planted in the first view: no tree or rock group's foot within 200 of the line from the camera to 800 ahead.
            double a = on.Scene.Heading / 256.0 * 2 * Math.PI, fx = Math.Cos(a), fy = Math.Sin(a);
            foreach (var g in Groups(on).Where(g => g.Name.StartsWith("tree", StringComparison.Ordinal) || g.Name.StartsWith("rock", StringComparison.Ordinal) || g.Name.Contains("palm") || g.Name.Contains("crystal")))
            {
                double t = Math.Clamp((g.X - on.Scene.Spawn.X) * fx + (g.Y - on.Scene.Spawn.Y) * fy, -330, 800);
                if (Math.Sqrt(Math.Pow(g.X - on.Scene.Spawn.X - fx * t, 2) + Math.Pow(g.Y - on.Scene.Spawn.Y - fy * t, 2)) < 150) blocked++;
            }
            var (n1, a1) = Clumps(on); var (n0, a0) = Clumps(off);
            pieces += n1; alone += a1; piecesOff += n0; aloneOff += a0;
        }
        sightOn.Sort(); sightOff.Sort();
        double medOn = sightOn[sightOn.Count / 2], medOff = sightOff[sightOff.Count / 2];
        check(medOn >= 1.08 * medOff, $"true levels: from inside the levels Spyro sees farther (median {medOn:0} units, {medOff:0} before)");
        check(moved >= 3, $"true levels: Spyro starts towards the first room's edge where it is big enough ({moved} of {specs.Length} levels)");
        check(blocked == 0, $"true levels: no tree or rock in Spyro's first view ({blocked})");
        check(pieces > 0 && alone <= 0.6 * pieces && alone * piecesOff < aloneOff * pieces,
            $"true levels: trees and rocks stand in clumps ({alone} of {pieces} alone, {aloneOff} of {piecesOff} before)");
    }

    /// <summary>The level's standing scenery: each named group's middle.</summary>
    private static List<(string Name, double X, double Y)> Groups(RandomLevelResult r)
    {
        var sums = new Dictionary<string, (double X, double Y, int N)>(StringComparer.Ordinal);
        for (int k = 0; k < r.Faces.Count && k < r.Scene.Surfaces.Count; k++)
        {
            if (r.Faces[k].Group is not { } g) continue;
            var s = sums.GetValueOrDefault(g);
            foreach (var v in r.Scene.Surfaces[k].Vertices) { s.X += v.X; s.Y += v.Y; s.N++; }
            sums[g] = s;
        }
        return [.. sums.Where(p => p.Value.N > 0).Select(p => (p.Key, p.Value.X / p.Value.N, p.Value.Y / p.Value.N))];
    }

    /// <summary>How many of the level's trees and rocks stand, and how many of them alone (none other within 400).</summary>
    private static (int Pieces, int Alone) Clumps(RandomLevelResult r)
    {
        var g = Groups(r).Where(p => !p.Name.StartsWith("doorway", StringComparison.Ordinal) && !p.Name.StartsWith("house", StringComparison.Ordinal)
            && !p.Name.StartsWith("landmark", StringComparison.Ordinal) && !p.Name.StartsWith("centrepiece", StringComparison.Ordinal)).ToList();
        int alone = g.Count(p => !g.Any(q => q != p && (q.X - p.X) * (q.X - p.X) + (q.Y - p.Y) * (q.Y - p.Y) <= 400 * 400));
        return (g.Count, alone);
    }

    /// <summary>How far Spyro sees from inside the level: over 300 spots of its play floor, the mean distance along 16 ways
    /// (eye 150 over the floor, out to 4000) before any face rises over his eyes; the median of the spots.</summary>
    internal static double Sight(RandomLevelResult r)
    {
        const double cell = 32;
        var top = new Dictionary<(int, int), double>(); var floor = new Dictionary<(int, int), double>();
        static (int, int) K(double x, double y) => ((int)Math.Floor(x / cell), (int)Math.Floor(y / cell));
        void Put(Dictionary<(int, int), double> m, (int, int) k, double z) { if (!m.TryGetValue(k, out double h) || h < z) m[k] = z; }
        for (int f = 0; f < r.Scene.Surfaces.Count; f++)
        {
            var v = r.Scene.Surfaces[f].Vertices;
            if (v.Length < 3) continue;
            bool play = f < r.PlayFloor.Count && r.PlayFloor[f] && f < r.Faces.Count && !r.Faces[f].Wall;
            for (int t = 1; t + 1 < v.Length; t++)
            {
                var (a, b, c) = (v[0], v[t], v[t + 1]);
                for (int i = 0; i <= 8; i++)
                    for (int j = 0; i + j <= 8; j++)
                    {
                        double u = i / 8.0, w = j / 8.0, s = 1 - u - w;
                        double x = a.X * s + b.X * u + c.X * w, y = a.Y * s + b.Y * u + c.Y * w, z = a.Z * s + b.Z * u + c.Z * w;
                        Put(top, K(x, y), z);
                        if (play) Put(floor, K(x, y), z);
                    }
            }
        }
        var spots = floor.Keys.Where(k => top[k] <= floor[k] + 2).OrderBy(k => k.Item1).ThenBy(k => k.Item2).ToList();
        if (spots.Count == 0) return 0;
        var sights = new List<double>();
        for (int n = 0; n < 300; n++)
        {
            var k = spots[(int)((long)n * 7919 % spots.Count)];
            double x = (k.Item1 + 0.5) * cell, y = (k.Item2 + 0.5) * cell, eye = floor[k] + 150, sum = 0;
            for (int w = 0; w < 16; w++)
            {
                double dx = Math.Cos(w * Math.PI / 8), dy = Math.Sin(w * Math.PI / 8), d = cell;
                for (; d < 4000; d += cell / 2)
                    if (top.TryGetValue(K(x + dx * d, y + dy * d), out double h) && h > eye) break;
                sum += d;
            }
            sights.Add(sum / 16);
        }
        sights.Sort();
        return sights[sights.Count / 2];
    }
}
