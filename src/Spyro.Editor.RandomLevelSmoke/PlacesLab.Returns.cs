using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

internal static partial class PlacesLab
{
    /// <summary><c>--returns &lt;cache&gt; &lt;repo&gt; &lt;folder&gt; &lt;s2|y3&gt; &lt;the game's disc&gt; &lt;first seed&gt; &lt;last&gt; &lt;homeworlds…&gt;</c>: whether Spyro can walk
    /// on from each place he comes back out onto in a remade homeworld (what Create BIN's route check asks).</summary>
    private static void OpenEdges(string name, RandomLevelResult made)
    {
        static (int, int, int) K(Vector3f v) => ((int)MathF.Round(v.X), (int)MathF.Round(v.Y), (int)MathF.Round(v.Z));
        for (int k = 0; k < made.Doorways.Count; k++)
        {
            var d = made.Doorways[k].Position; Dictionary<((int, int, int), (int, int, int)), (int N, string Of)> n = [];
            foreach (var f in made.Scene.Surfaces.Where(f => !f.NoCollision && f.Vertices.Any(v => MathF.Abs(v.X - d.X) < 480 && MathF.Abs(v.Y - d.Y) < 480)))
                for (int q = 0; q < f.Vertices.Length; q++) { var (x, y) = (K(f.Vertices[q]), K(f.Vertices[(q + 1) % f.Vertices.Length])); var key = x.CompareTo(y) < 0 ? (x, y) : (y, x); n[key] = (n.GetValueOrDefault(key).N + 1, $"{f.Group ?? f.Job?.ToString()}"); }
            var open = n.Where(e => e.Value.N == 1 && new[] { e.Key.Item1, e.Key.Item2 }.All(v => Math.Abs(v.Item1 - d.X) < 440 && Math.Abs(v.Item2 - d.Y) < 440 && Math.Abs(v.Item3 - d.Z) < 60)).ToList();
            var walls = (made.Scene.CollisionFaces ?? []).Where(f => f.Vertices.All(v => MathF.Abs(v.X - d.X) < 440 && MathF.Abs(v.Y - d.Y) < 440)).ToList();
            Console.WriteLine($"{name} door {k} at {d.X:0},{d.Y:0},{d.Z:0}: {open.Count} open edges, {walls.Count} hidden walls ({string.Join(",", walls.Select(w => w.Edge).Distinct())})" + string.Concat(open.Take(walls.Count > 0 ? 60 : 0).Select(e => $"\n      {e.Key.Item1} {e.Key.Item2} {e.Value.Of}")));
        }
    }

    internal static int Returns(string[] a)
    {
        string cache = a[1], folder = Path.GetFullPath(a[3]), host = a[4]; Directory.CreateDirectory(folder);
        var catalog = LevelCatalog.Load(a[2]); var library = SceneryLibrary.Load(SceneryLibrary.FolderIn(cache))!; var looks = RandomLevelCases.Looks()!; var source = RandomLevelCases.LookSource();
        var s2 = host == "s2" ? new Spyro2Disc(a[5]) : null; var y3 = host == "s2" ? null : new YearOfTheDragonDisc(a[5]);
        int places = 0, bad = 0, refused = 0; Lock say = new();
        var work = Enumerable.Range(int.Parse(a[6]), int.Parse(a[7]) - int.Parse(a[6]) + 1).SelectMany(s => a[8..].Select(h => (Seed: (long)s, Home: int.Parse(h)))).ToList();
        Parallel.ForEach(work, new ParallelOptions { MaxDegreeOfParallelism = 5 }, item =>
        {
            DoorCourt.Off = Environment.GetEnvironmentVariable("COURTS_OFF") == "1";
            var (seed, home) = item; string name = $"{host} {home} seed {seed}";
            try
            {
                var game = new RandomGameOptions { Seed = seed, Looks = LookGames.AllGames };
                var levels = host == "s2" ? Spyro2Levels.All.Select(l => (l.Index, RandomGamePlanner.Spyro2LevelOptions(game, l.Index)))
                    : YearOfTheDragonLevels.All.Select(l => (l.Index, YotdRandomGame.GroundOptions(game, l.Index)));
                var options = RandomGameDeal.Deal(game, [.. levels], looks).Single(d => d.Place == home).Options with { Size = LevelSize.Medium, SceneryFrom = SceneryFrom.AllGames };
                options = options with { Doorways = options.Doorways + 1 };
                var carriers = new PictureCarriers([.. Enumerable.Range(0, 200).Select(k => (9999, k))], Path.Combine(folder, $"pictures-{home}-{seed}"));
                Spyro2ScatterFloor floor; Vector3f start; Func<IEnumerable<(Vector3f, Vector3f, Vector3f)>> collision; List<(string What, Vector3f At)> asked;
                if (s2 != null)
                {
                    var level = Spyro2Levels.All[home];
                    options = Spyro.Editor.RandomLevelSmoke.PaintHosts.S2(options, level, Spyro2TerrainMap.Read(s2, level).Grounds);
                    var made = RandomLevelGenerator.Generate(options, catalog, carriers, compile: false, source: source, scenery: library, looks: looks);
                    var compiled = Spyro2TerrainCompiler.Compile(s2, level, made.Scene, new Spyro2TerrainCompileOptions
                        { MaterialColour = Spyro2CrossoverScenes.Spyro1Colours(catalog), Water = Spyro2WaterRule.Swim, Name = "lab", Doorways = Spyro2Homeworlds.PlacesFor(made, Spyro2Homeworlds.Places(level)) });
                    if (Environment.GetEnvironmentVariable("OPEN") == "1") lock (say) OpenEdges(name, made);
                    var edits = new Spyro2Edits(); var mine = edits.For(level); compiled.ApplyTo(mine);
                    var data = Spyro2Export.Preview(s2, level, mine).Level;
                    floor = Spyro2ScatterFloor.From(data); start = data.Start; collision = () => data.Collision.Select(t => (t.A, t.B, t.C));
                    asked = [.. mine.NewGround!.Returns!.Zip(Spyro2Homeworlds.Arrivals(mine.NewGround.Returns), (r, p) => ((r[0] == 1 ? "load " : "from ") + r[1], p))];
                }
                else
                {
                    var level = YearOfTheDragonLevels.All[home]; byte[] entry = YearOfTheDragonLevels.ReadEntry(y3!, level);
                    options = Spyro.Editor.RandomLevelSmoke.PaintHosts.Y3(options, level, YearOfTheDragonTerrainCompiler.Grounds(level, entry, YearOfTheDragonTerrainCompiler.Terrain(level, entry)));
                    var made = RandomLevelGenerator.Generate(options, catalog, carriers, compile: false, source: source, scenery: library, looks: looks);
                    var compiled = YearOfTheDragonTerrainCompiler.Compile(y3!, level, made.Scene, new YotdTerrainCompileOptions
                        { MaterialColour = Spyro2CrossoverScenes.Spyro1Colours(catalog), Seed = options.Seed, Name = "lab", Doorways = YearOfTheDragonSubDoorways.Places(level, made), EverythingNew = true });
                    if (Environment.GetEnvironmentVariable("OPEN") == "1") lock (say) OpenEdges(name, made);
                    var edits = new YotdEdits(); var main = edits.For(new YearOfTheDragonArea(level, 0)); compiled.ApplyTo(main);
                    var written = YearOfTheDragonExport.Preview(y3!, level, edits.OfLevel(level.Index));
                    var data = YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(level, 0), written.Entry);
                    floor = YearOfTheDragonRandomObjects.FloorOf(data); start = data.Start; collision = () => data.Collision.Select(t => (t.A, t.B, t.C));
                    asked = [.. main.NewGround!.Returns!.Select(r => ($"from {r[0]}", new Vector3f(r[1] / 16f, r[2] / 16f, r[3] / 16f)))];
                }
                var walk = floor.Walk(start, requireReturn: true); List<string> wrong = []; var there = floor.Walk(start);
                string Near(Spyro2ScatterFloor.Place c)
                {
                    float Z(Spyro2ScatterFloor.Place p) => floor.FloorsIn(p.X, p.Y).ElementAt(p.Layer).Z;
                    var near = walk.Keys.MinBy(p => (p.X - c.X) * (p.X - c.X) + (p.Y - c.Y) * (p.Y - c.Y));
                    var island = floor.Walk(floor.Point(c) with { Z = Z(c) + 8 }, requireReturn: true);
                    var edge = island.Keys.Select(i => (i, w: walk.Keys.MinBy(p => (p.X - i.X) * (p.X - i.X) + (p.Y - i.Y) * (p.Y - i.Y)))).MinBy(e => (e.w.X - e.i.X) * (e.w.X - e.i.X) + (e.w.Y - e.i.Y) * (e.w.Y - e.i.Y));
                    return $"; reached one way {there.ContainsKey(c)}; its own ground {island.Count} cells of {walk.Count}; nearest way on: from cell {edge.i.X},{edge.i.Y} at {Z(edge.i):0} to {edge.w.X},{edge.w.Y} at {Z(edge.w):0}; start at {start.X:0},{start.Y:0},{start.Z:0}";
                }
                foreach (var (what, at) in asked)
                    if (floor.Under(at, 24, 96) is not { } cell) wrong.Add($"{what} at ({at.X:0}, {at.Y:0}, {at.Z:0}): no floor to stand on");
                    else if (!walk.ContainsKey(cell)) wrong.Add($"{what} at ({at.X:0}, {at.Y:0}, {at.Z:0}): no way on, steep {floor.FloorsIn(cell.X, cell.Y).ElementAt(cell.Layer).Steep}, blocked {floor.Blocked(cell.X, cell.Y, floor.FloorsIn(cell.X, cell.Y).ElementAt(cell.Layer).Z)}, floor {floor.FloorsIn(cell.X, cell.Y).ElementAt(cell.Layer).Z:0}{Near(cell)}");
                if (Environment.GetEnvironmentVariable("WALLS") is { Length: > 0 } near)
                {
                    var c = near.Split(',').Select(float.Parse).ToArray();
                    List<string> lines = []; var tris = collision(); string V(Vector3f v) => $"({v.X:0},{v.Y:0},{v.Z:0})";
                    foreach (var (A, B, C) in tris)
                    {
                        float ux = B.X - A.X, uy = B.Y - A.Y, uz = B.Z - A.Z, vx = C.X - A.X, vy = C.Y - A.Y, vz = C.Z - A.Z, nx = uy * vz - uz * vy, ny = uz * vx - ux * vz, nz = ux * vy - uy * vx, l = MathF.Sqrt(nx * nx + ny * ny + nz * nz);
                        var m = new Vector3f((A.X + B.X + C.X) / 3, (A.Y + B.Y + C.Y) / 3, 0);
                        if (l > 0 && MathF.Abs(nz) / l < 0.35f && MathF.Sqrt((m.X - c[0]) * (m.X - c[0]) + (m.Y - c[1]) * (m.Y - c[1])) < c[2]) lines.Add($"{V(A)} {V(B)} {V(C)}");
                    }
                    lock (say) Console.WriteLine($"{name}: {lines.Count} upright faces near\n  " + string.Join("\n  ", lines.Take(24)));
                }
                if (Environment.GetEnvironmentVariable("CELLS") == "1")
                    File.WriteAllText(Path.Combine(folder, $"cells-{host}-{home}-{seed}.json"), System.Text.Json.JsonSerializer.Serialize(new { asked = asked.Select(q => new object[] { q.What, q.At.X, q.At.Y, q.At.Z }),
                        cells = floor.AllCells().SelectMany(c => floor.FloorsIn(c.X, c.Y).Select((f, i) => new object[] { c.X, c.Y, (int)f.Z, (int)f.Ground, f.Steep ? 1 : 0, floor.Blocked(c.X, c.Y, f.Z) ? 1 : 0, walk.ContainsKey(new(c.X, c.Y, i)) ? 1 : 0 })) }));
                lock (say) { places += asked.Count; bad += wrong.Count; Console.WriteLine($"{name}: {asked.Count} places, {wrong.Count} wrong{string.Concat(wrong.Select(w => "\n    " + w))}"); }
            }
            catch (InvalidDataException e) { lock (say) { refused++; Console.WriteLine($"{name}: refused, {e.Message}"); } }
        });
        Console.WriteLine($"{host}: {work.Count} homeworlds, {refused} refused, {places} places, {bad} wrong");
        return 0;
    }
}
