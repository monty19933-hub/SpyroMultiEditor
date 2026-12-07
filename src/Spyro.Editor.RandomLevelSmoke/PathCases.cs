using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Primitives;

/// <summary>Paths (no disc): the trodden paths across the rooms and the paths between them, in every kind of level, both
/// games' tabs and the difficulties. A path is laid in the ground itself, flush with it (no face over another), in one
/// piece (no face of it on its own, no scraps joined to the rest only at a corner, as the old zigzag of single faces was),
/// without cracks along its edges (no corner of another face in the middle of a path face's edge), on gentle ground (it
/// does not run up banks or down to shores), wide enough for the sheet to lay it in whole faces, keeping the sheet's way
/// round (its texture runs on from face to face), with nothing the generator stands (trees, rocks, the look's towers)
/// in it.</summary>
internal static class PathCases
{
    /// <summary>What the paths of a made level come to.</summary>
    internal sealed record Measure(int Faces, int Lone, int Scraps, int Pieces, int Overlaps, int Cracks, int Steep, int Turned, int StandingIn);

    internal static Measure Of(RandomLevelResult r)
    {
        var surfaces = r.Scene.Surfaces;
        int n = Math.Min(surfaces.Count, r.Faces.Count);
        static (int, int, int) Key(Vector3f v) => ((int)MathF.Round(v.X), (int)MathF.Round(v.Y), (int)MathF.Round(v.Z));
        static double Up(Vector3f[] p)
        {
            double nx = 0, ny = 0, nz = 0;
            for (int k = 0; k < p.Length; k++)
            {
                var a = p[k]; var b = p[(k + 1) % p.Length];
                nx += (a.Y - b.Y) * (double)(a.Z + b.Z); ny += (a.Z - b.Z) * (double)(a.X + b.X); nz += (a.X - b.X) * (double)(a.Y + b.Y);
            }
            double len = Math.Sqrt(nx * nx + ny * ny + nz * nz);
            return len <= 0 ? 0 : nz / len;
        }
        // The level's path faces: the trodden paths over the rooms and the paths between rooms (castle paving is the
        // rooms' own floor, not a path).
        var path = Enumerable.Range(0, n).Where(k => !r.Faces[k].Wall && r.Faces[k].Role == SurfaceRole.Path && r.Faces[k].Zone is "room" or "path").ToList();
        var isPath = new HashSet<int>(path);
        // Pieces: path faces joined by a whole edge.
        var byEdge = new Dictionary<((int, int, int), (int, int, int)), List<int>>();
        foreach (int k in path)
        {
            var v = surfaces[k].Vertices;
            for (int i = 0; i < v.Length; i++)
            {
                var (a, b) = (Key(v[i]), Key(v[(i + 1) % v.Length]));
                var e = a.CompareTo(b) < 0 ? (a, b) : (b, a);
                if (!byEdge.TryGetValue(e, out var list)) byEdge[e] = list = [];
                list.Add(k);
            }
        }
        var parent = path.ToDictionary(k => k, k => k);
        int Find(int x) { while (parent[x] != x) x = parent[x] = parent[parent[x]]; return x; }
        foreach (var list in byEdge.Values) for (int i = 1; i < list.Count; i++) parent[Find(list[i])] = Find(list[0]);
        var sizes = path.GroupBy(Find).Select(g => g.Count()).ToList();
        // PATH_DEBUG=1: where the scraps are (study).
        if (Environment.GetEnvironmentVariable("PATH_DEBUG") == "1")
            foreach (var g in path.GroupBy(Find).Where(g => g.Count() < 3))
                Console.WriteLine($"  scrap of {g.Count()} at {string.Join(" ", g.Select(k => Centre(surfaces[k].Vertices)).Select(c => $"{c.X:0},{c.Y:0},{c.Z:0}"))} zone {r.Faces[g.First()].Zone}");
        int lone = path.Count(k => byEdge.Where(e => e.Value.Contains(k)).All(e => e.Value.Count == 1));
        // Faces that fight a path face: another face looking up over (or under) it within a few units.
        var cells = new Dictionary<(int, int), List<int>>();
        for (int k = 0; k < n; k++)
        {
            if (r.Faces[k].Wall || Up(surfaces[k].Vertices) < 0.5) continue;
            var c = Centre(surfaces[k].Vertices);
            var cell = ((int)Math.Floor(c.X / 64), (int)Math.Floor(c.Y / 64));
            if (!cells.TryGetValue(cell, out var list)) cells[cell] = list = [];
            list.Add(k);
        }
        int overlaps = 0;
        foreach (int k in path)
        {
            var c = Centre(surfaces[k].Vertices);
            int cx = (int)Math.Floor(c.X / 64), cy = (int)Math.Floor(c.Y / 64);
            for (int i = cx - 2; i <= cx + 2; i++)
                for (int j = cy - 2; j <= cy + 2; j++)
                    if (cells.TryGetValue((i, j), out var list))
                        foreach (int o in list)
                        {
                            if (o == k) continue;
                            var d = Centre(surfaces[o].Vertices);
                            if (Math.Abs(d.Z - c.Z) <= 4 && (Inside(c.X, c.Y, surfaces[o].Vertices) || Inside(d.X, d.Y, surfaces[k].Vertices))) overlaps++;
                        }
        }
        // Cracks: a corner of any face of the land lying inside a path face's edge (a T-junction the sky shows through).
        var corners = new Dictionary<(int, int), List<(int, int, int)>>();
        for (int k = 0; k < n; k++)
            foreach (var v in surfaces[k].Vertices)
            {
                var key = Key(v);
                var cell = (key.Item1 >> 6, key.Item2 >> 6);
                if (!corners.TryGetValue(cell, out var list)) corners[cell] = list = [];
                list.Add(key);
            }
        int cracks = 0;
        foreach (int k in path)
        {
            var v = surfaces[k].Vertices.Select(Key).ToArray();
            for (int i = 0; i < v.Length; i++)
            {
                var (a, b) = (v[i], v[(i + 1) % v.Length]);
                double l2 = (b.Item1 - a.Item1) * (double)(b.Item1 - a.Item1) + (b.Item2 - a.Item2) * (double)(b.Item2 - a.Item2) + (b.Item3 - a.Item3) * (double)(b.Item3 - a.Item3);
                if (l2 < 4) continue;
                var seen = new HashSet<(int, int, int)>();
                for (int gx = (Math.Min(a.Item1, b.Item1) >> 6) - 1; gx <= (Math.Max(a.Item1, b.Item1) >> 6) + 1; gx++)
                    for (int gy = (Math.Min(a.Item2, b.Item2) >> 6) - 1; gy <= (Math.Max(a.Item2, b.Item2) >> 6) + 1; gy++)
                        if (corners.TryGetValue((gx, gy), out var list))
                            foreach (var p in list)
                            {
                                if (p == a || p == b || !seen.Add(p)) continue;
                                double t = ((p.Item1 - a.Item1) * (double)(b.Item1 - a.Item1) + (p.Item2 - a.Item2) * (double)(b.Item2 - a.Item2) + (p.Item3 - a.Item3) * (double)(b.Item3 - a.Item3)) / l2;
                                if (t <= 0.02 || t >= 0.98) continue;
                                double qx = a.Item1 + (b.Item1 - a.Item1) * t - p.Item1, qy = a.Item2 + (b.Item2 - a.Item2) * t - p.Item2, qz = a.Item3 + (b.Item3 - a.Item3) * t - p.Item3;
                                if (qx * qx + qy * qy + qz * qz < 1) cracks++;
                            }
            }
        }
        // The trodden paths over the rooms on ground steeper than a path is laid on (about 25 degrees).
        int steep = path.Count(k => r.Faces[k].Zone == "room" && Up(surfaces[k].Vertices) < TerrainPlan.TrailUp - 0.02);
        // Four-cornered path faces turned from the sheet's way round (their first edge not along the sheet's rows).
        int turned = path.Count(k => surfaces[k].Vertices is { Length: 4 } v && Math.Abs(Math.Atan2(v[1].Y - v[0].Y, v[1].X - v[0].X)) > Math.PI / 4);
        // Trees, rocks and the look's towers standing in a path: a piece whose foot's middle is on a path face.
        int standing = 0;
        foreach (var g in Enumerable.Range(0, n).Where(k => r.Faces[k].Zone == "scenery").GroupBy(k => r.Faces[k].Group ?? "#" + k))
        {
            if (g.Key.StartsWith('#')) continue;
            var points = g.SelectMany(k => surfaces[k].Vertices).ToList();
            float low = points.Min(p => p.Z);
            var foot = points.Where(p => p.Z < low + 20).ToList();
            double fx = foot.Average(p => p.X), fy = foot.Average(p => p.Y);
            if (path.Any(k => Inside(fx, fy, surfaces[k].Vertices) && Math.Abs(surfaces[k].Vertices.Min(p => p.Z) - low) < 80)) standing++;
        }
        return new(path.Count, lone, sizes.Count(s => s < 3), sizes.Count, overlaps, cracks, steep, turned, standing);
    }

    /// <summary>Whether a point stands on one of the level's path faces (within a step of its height).</summary>
    internal static bool OnPath(RandomLevelResult r, Vector3f p)
    {
        for (int k = 0; k < Math.Min(r.Scene.Surfaces.Count, r.Faces.Count); k++)
        {
            if (r.Faces[k].Wall || r.Faces[k].Role != SurfaceRole.Path || r.Faces[k].Zone is not ("room" or "path")) continue;
            var v = r.Scene.Surfaces[k].Vertices;
            if (Inside(p.X, p.Y, v) && Math.Abs(v.Average(c => c.Z) - p.Z) < 60) return true;
        }
        return false;
    }

    private static Vector3f Centre(Vector3f[] v) => new(v.Average(p => p.X), v.Average(p => p.Y), v.Average(p => p.Z));

    private static bool Inside(double x, double y, Vector3f[] poly)
    {
        bool c = false;
        for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            if (poly[i].Y > y != poly[j].Y > y && x < (poly[j].X - poly[i].X) * (y - poly[i].Y) / (poly[j].Y - poly[i].Y) + poly[i].X) c = !c;
        return c;
    }

    public static void Run(LevelCatalog catalog, Action<bool, string> check)
    {
        var made = new List<(string What, RandomLevelOptions Options, bool Spyro2)>();
        foreach (var kind in new[] { LevelStyle.Valley, LevelStyle.Islands, LevelStyle.SkyIslands, LevelStyle.Caverns, LevelStyle.Canyon, LevelStyle.Castle,
            LevelStyle.Lagoon, LevelStyle.Coast, LevelStyle.TempleTown, LevelStyle.Badlands })
            foreach (long seed in new[] { 2L, 4L })
                made.Add(($"{kind} {seed}", new RandomLevelOptions { Seed = seed, Style = kind, Size = LevelSize.Medium }, false));
        made.Add(("Valley 5 easy", new RandomLevelOptions { Seed = 5, Style = LevelStyle.Valley, Size = LevelSize.Medium, Difficulty = LevelDifficulty.Easy }, false));
        made.Add(("Canyon 6 hard", new RandomLevelOptions { Seed = 6, Style = LevelStyle.Canyon, Size = LevelSize.Medium, Difficulty = LevelDifficulty.Hard }, false));
        made.Add(("Valley 3 field", new RandomLevelOptions { Seed = 3, Style = LevelStyle.Valley, Size = LevelSize.Large, Layout = "field" }, false));
        made.Add(("Valley 21 on Spyro 2's Glimmer", new RandomLevelOptions { Seed = 21, Style = LevelStyle.Valley, Size = LevelSize.Small, Theme = "artisans", ForGame = SceneryGame.Spyro2, HostLevel = "Glimmer" }, true));
        made.Add(("Coast 5 on Spyro 2's Idol Springs", new RandomLevelOptions { Seed = 5, Style = LevelStyle.Coast, Size = LevelSize.Small, Theme = "stonehill", ForGame = SceneryGame.Spyro2, HostLevel = "Idol Springs", Liquid = SurfaceRole.Water }, true));
        // (These are about the paths as they are laid: every level here has them, as all had before some went without.)
        for (int k = 0; k < made.Count; k++) made[k] = made[k] with { Options = made[k].Options with { Paths = LevelPaths.Always } };
        int trails = 0, faces = 0;
        foreach (var (what, options, spyro2) in made)
        {
            var r = RandomLevelGenerator.Generate(options, catalog, compile: false);
            var m = Of(r);
            trails += r.Report.Counts.GetValueOrDefault("trodden path"); faces += m.Faces;
            Console.WriteLine($"paths {what}: {m.Faces} path faces in {m.Pieces} pieces, {r.Report.Counts.GetValueOrDefault("trodden path")} trodden paths; lone {m.Lone}, scraps {m.Scraps}, overlaps {m.Overlaps}, cracks {m.Cracks}, steep {m.Steep}, turned {m.Turned}, standing in {m.StandingIn}");
            check(m.Lone == 0, $"paths {what}: every path face lies beside another of its path ({m.Lone} on their own)");
            check(m.Scraps == 0, $"paths {what}: each path is laid in one piece, joined face to face ({m.Scraps} scraps of one or two faces)");
            check(m.Overlaps == 0, $"paths {what}: paths lie flush in the ground, no face over another ({m.Overlaps})");
            check(m.Cracks == 0, $"paths {what}: no cracks along the paths' edges ({m.Cracks} corners inside a path face's edge)");
            check(m.Steep == 0, $"paths {what}: trodden paths keep to gentle ground ({m.Steep} faces on steep ground)");
            check(m.Turned <= Math.Max(2, m.Faces / 200), $"paths {what}: path faces keep the sheet's way round, so their texture runs on ({m.Turned} turned)");
            check(m.StandingIn == 0, $"paths {what}: no tree or rock stands in a path ({m.StandingIn})");
            if (spyro2) continue;
            // Random objects' lamps line the ways beside them, not standing in them.
            var plan = RandomLevelCases.Scatter(r.Scene, options.Seed, 300, options.Difficulty);
            var lamps = plan.Items.Where(i => i.Kind == Spyro.Editor.Core.Editing.LevelScatter.Kind.Light).ToList();
            // (Standing in one: on it with the path all round, not at its edge where it meets a drop or a wall.)
            int inPath = lamps.Count(l => OnPath(r, l.Position) && Enumerable.Range(0, 8).Count(k =>
                OnPath(r, new(l.Position.X + 70 * MathF.Cos(k * MathF.PI / 4), l.Position.Y + 70 * MathF.Sin(k * MathF.PI / 4), l.Position.Z))) >= 7);
            if (Environment.GetEnvironmentVariable("PATH_DEBUG") == "1")
                foreach (var l in lamps.Where(l => OnPath(r, l.Position))) Console.WriteLine($"  lamp on a path at {l.Position.X:0},{l.Position.Y:0},{l.Position.Z:0}");
            check(inPath == 0, $"paths {what}: Random objects' lamps stand beside the paths, not in them ({inPath} of {lamps.Count})");
        }
        check(trails >= 150 && faces >= 3000, $"paths: the levels have their trodden paths ({trails}) and path faces ({faces})");
        // A seed keeps its level: the choices are made on the ground as first planned (TerrainMesher.AsPlanned). Lagoon
        // Large 2's laid paths raise the floor round its start (the game's check of the landing floor would fail and the
        // level be built smaller); it keeps its size, with the ground round the start as first planned. Coast Medium 4
        // was built smaller before (its start's floor as first planned fails the check) and still is.
        bool Smaller(RandomLevelResult r) => r.Report.Notes.Any(n => n.StartsWith("Built smaller", StringComparison.Ordinal));
        // (As made before 2026-11-30: LevelFeel grows a level's rooms where its faces allow, another layout of it.)
        RandomLevelResult lagoon;
        LevelFeel.Off = true;
        try { lagoon = RandomLevelGenerator.Generate(new RandomLevelOptions { Seed = 2, Style = LevelStyle.Lagoon, Size = LevelSize.Large, Paths = LevelPaths.Always }, catalog); }
        finally { LevelFeel.Off = false; }
        // (Its rooms: 11, as before side branches (BranchCases); the branches laid on them are counted apart.)
        int lagoonRooms = lagoon.Report.Areas - lagoon.Report.Counts.GetValueOrDefault("nook up a side path") - lagoon.Report.Counts.GetValueOrDefault("alcove") - lagoon.Report.Counts.GetValueOrDefault("perch a jump up");
        check(!Smaller(lagoon) && lagoonRooms == 11, $"paths: a seed's level keeps its size when its laid paths raise the floor round its start (Lagoon Large 2: {lagoonRooms} rooms)");
        // (Made as it was before side branches, which change what the level holds round its start: the check is of the
        // start's floor as first planned, BranchCases checks the branches.)
        string? branches = Environment.GetEnvironmentVariable("SPYRO_RANDOM_BRANCHES");
        Environment.SetEnvironmentVariable("SPYRO_RANDOM_BRANCHES", "0");
        try
        {
            // (As made before 2026-11-28: TrueSpyro starts Spyro elsewhere in the first room, where its floor passes.)
            RandomLevelResult coast;
            TrueSpyro.Off = true;
            try { coast = RandomLevelGenerator.Generate(new RandomLevelOptions { Seed = 4, Style = LevelStyle.Coast, Size = LevelSize.Medium, Paths = LevelPaths.Always }, catalog); }
            finally { TrueSpyro.Off = false; }
            check(Smaller(coast), "paths: a seed's level built smaller before is built smaller still (Coast Medium 4)");
        }
        finally { Environment.SetEnvironmentVariable("SPYRO_RANDOM_BRANCHES", branches); }
    }
}
