using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Universal;
using Spyro.Editor.Core.YearOfTheDragon;

// New Level from Spyro 2 (a Spyro 2 level's ground rebuilt as a Spyro the Dragon level) checks.
//   --source-free                       synthetic Spyro 2 levels, no disc (the regression gate's mode)
//   --disc SPYRO2.bin USA.bin workspace every level imported for Stone Hill's place with the real carriers (manual: both discs)
//   --import SPYRO2.bin USA.bin workspace level target out [whole|start|other]   one import: scene, pictures, report
//   --all SPYRO2.bin USA.bin workspace target                                  every level for a target, one line each
//   --survey / --collision / --ranges / --winding SPYRO2.bin                    research: faces, collision cover, moving ranges, wall order
//   --water SPYRO2.bin level; --certify / --holes scene.json ...                 research: water bits and the start, doorway arrivals
if (args.Length == 1 && args[0] == "--source-free") return Free.Run();
if (args.Length == 4 && args[0] == "--disc") return await Disc.Run(args[1], args[2], args[3]);
if (args.Length == 2 && args[0] == "--survey")
{
    var disc = new Spyro2Disc(args[1]);
    foreach (var level in Spyro2Levels.Read(disc)) Console.WriteLine(Survey.Line(Spyro2LevelData.Read(disc, level)));
    return 0;
}
if (args.Length == 2 && args[0] == "--collision")
{
    var disc = new Spyro2Disc(args[1]);
    foreach (var level in Spyro2Levels.Read(disc)) Console.WriteLine(Survey.Collision(Spyro2LevelData.Read(disc, level)));
    return 0;
}
if (args.Length is 7 or 8 && args[0] == "--import")
{
    // --import SPYRO2.bin USA.bin workspace level target out-dir [whole|start|other]: one import (scene, pictures, report)
    var catalog = LevelCatalog.Load(args[3]);
    var level = Spyro2Levels.Find(args[4]);
    var binding = Survey.Binding(args[2], catalog, args[5]);
    var part = Survey.Part(args.Length == 8 ? args[7] : "whole");
    Directory.CreateDirectory(args[6]);
    var watch = System.Diagnostics.Stopwatch.StartNew();
    var result = await Spyro2LevelImport.ImportAsync(args[1], level, args[2], catalog, binding,
        new() { PictureFolder = Path.Combine(args[6], Spyro2LevelImport.Slug(level)), Part = part }, new Progress<string>(m => Console.WriteLine($"[{watch.Elapsed.TotalSeconds,5:0.0}s] {m}")));
    File.WriteAllBytes(Path.Combine(args[6], args[5] + ".scene.json"), result.Scene.Serialize());
    File.WriteAllLines(Path.Combine(args[6], args[5] + ".report.txt"), result.Report.Lines());
    foreach (string line in result.Report.Lines()) Console.WriteLine(line);
    Console.WriteLine($"imported in {watch.Elapsed.TotalSeconds:0}s");
    return 0;
}
if (args.Length == 5 && args[0] == "--all")
{
    // --all SPYRO2.bin USA.bin workspace target: every level (both halves of the big ones) imported for the target
    var catalog = LevelCatalog.Load(args[3]);
    var disc = new Spyro2Disc(args[1]);
    var lib = new UniversalSourceLibrary(args[2], catalog);
    var carriers = YearOfTheDragonLevelImport.Carriers(lib, catalog, [.. catalog.Levels.Select(l => l.Key)], args[2]);
    var binding = Survey.Binding(args[2], catalog, args[4]);
    var vram = await NativeAuthoredPictureVram.CaptureAsync(args[2], new(carriers[0].Wad, carriers[0].Id), lib.Get(args[4]).Data.Vram().ToArray());
    string folder = Path.Combine(Path.GetTempPath(), "spyro2-all-" + Guid.NewGuid().ToString("N"));
    try
    {
        foreach (var level in Spyro2Levels.Read(disc))
            foreach (var part in Spyro2LevelImport.TooBigWhole.Contains(level.Name) || args.Length > 5 ? new[] { Spyro2LevelPart.StartHalf, Spyro2LevelPart.OtherHalf } : [Spyro2LevelPart.Whole])
            {
                string label = level.Name + (part == Spyro2LevelPart.Whole ? "" : part == Spyro2LevelPart.StartHalf ? " 1/2" : " 2/2");
                try
                {
                    byte[] entry = Spyro2Levels.ReadEntry(disc, level);
                    var r = await Spyro2LevelImport.BuildAsync(Spyro2LevelData.Parse(level, entry), binding, carriers, vram.Test, new() { PictureFolder = folder, Part = part },
                        killHeight: NativeKillHeights.Minimum(lib.Disc.Exe, binding.LevelId), moving: Spyro2LevelImport.MovingTriangles(entry, level.Name));
                    var p = r.Report;
                    Console.WriteLine($"{level.Index,2} {label,-20} OK  faces {p.Faces,5} drawn-only {p.DrawnOnlyFaces,4} undrawn {p.UndrawnCollisionFaces,5} sectors {p.YotdSectors,3}->{p.NativeSectors,3} textures {p.Textures,3}->{p.KeptTextures,3} " +
                        $"free {p.FreeTextureBytes,7:N0} terrain {p.TerrainBytes,7:N0} lift {p.Lift,4:0} ground [{string.Join(", ", p.GroundKinds.Select(k => $"{k.Value} {k.Key}"))}] " +
                        $"start ({p.Spawn.X:0},{p.Spawn.Y:0},{p.Spawn.Z:0}) {p.SpawnSource} | {p.DrawLoad} | warnings {p.Warnings.Count}: {string.Join(" / ", p.Warnings)}");
                }
                catch (YearOfTheDragonImportException e) { Console.WriteLine($"{level.Index,2} {label,-20} REFUSED {e.Message}"); }
            }
    }
    finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    return 0;
}
if (args.Length == 3 && args[0] == "--water")
{
    // --water SPYRO2.bin level: the collision's water-bit triangles (flat or not) and the floor under Spyro 2's start
    var d = Spyro2LevelData.Read(new Spyro2Disc(args[1]), Spyro2Levels.Find(args[2]));
    var w = d.Collision.Where(t => t.Water).ToList();
    Console.WriteLine($"{w.Count} water triangles, {w.Count(t => t.A.Z == t.B.Z && t.B.Z == t.C.Z)} flat");
    foreach (var t in w.Take(40)) Console.WriteLine($"  ({t.A.X},{t.A.Y},{t.A.Z}) ({t.B.X},{t.B.Y},{t.B.Z}) ({t.C.X},{t.C.Y},{t.C.Z}) kind {t.Kind}");
    Console.WriteLine($"start ({d.Start.X},{d.Start.Y},{d.Start.Z}) heading {d.StartHeading}");
    foreach (var t in d.Collision.Where(t => Math.Abs((t.A.X + t.B.X + t.C.X) / 3 - d.Start.X) < 250 && Math.Abs((t.A.Y + t.B.Y + t.C.Y) / 3 - d.Start.Y) < 250))
        Console.WriteLine($"  near start: ({t.A.X},{t.A.Y},{t.A.Z}) ({t.B.X},{t.B.Y},{t.B.Z}) ({t.C.X},{t.C.Y},{t.C.Z}) kind {t.Kind}");
    return 0;
}
if (args.Length == 7 && args[0] == "--certify")
{
    // --certify scene.json x y z reach step: grid points round (x, y) at height z where a doorway arrival is certified
    var scene = SceneDocument.Read(args[1]);
    float x0 = float.Parse(args[2]), y0 = float.Parse(args[3]), z0 = float.Parse(args[4]); int reach = int.Parse(args[5]), step = int.Parse(args[6]);
    int ok = 0, tried = 0;
    for (int dx = -reach; dx <= reach; dx += step)
        for (int dy = -reach; dy <= reach; dy += step)
        {
            tried++;
            try { NativeAuthoredSpawn.RequirePortalArrivalSupported(scene with { Spawn = new(x0 + dx, y0 + dy, z0) }); ok++; Console.WriteLine($"  ok ({x0 + dx},{y0 + dy},{z0})"); }
            catch (InvalidDataException) { }
        }
    Console.WriteLine($"{ok} of {tried} certified");
    return 0;
}
if (args.Length == 6 && args[0] == "--holes")
{
    // --holes scene.json x y z half: a map of the floor under a square (# floor within 128 below z, . none, ~ drawn only)
    var scene = SceneDocument.Read(args[1]);
    float x0 = float.Parse(args[2]), y0 = float.Parse(args[3]), z0 = float.Parse(args[4]); int half = int.Parse(args[5]);
    var tris = new List<(Spyro.Editor.Core.Primitives.Vector3f A, Spyro.Editor.Core.Primitives.Vector3f B, Spyro.Editor.Core.Primitives.Vector3f C, bool Solid)>();
    foreach (var f in scene.Surfaces) { var v = f.Vertices; tris.Add((v[0], v[1], v[2], !f.NoCollision)); if (v.Length == 4) tris.Add((v[0], v[2], v[3], !f.NoCollision)); }
    foreach (var f in scene.CollisionFaces ?? []) { var v = f.Vertices; tris.Add((v[0], v[1], v[2], f.Kind == null)); if (v.Length == 4) tris.Add((v[0], v[2], v[3], f.Kind == null)); }
    for (int dy = half; dy >= -half; dy -= 16)
    {
        var line = new System.Text.StringBuilder();
        for (int dx = -half; dx <= half; dx += 16)
        {
            double x = x0 + dx, y = y0 + dy; char c = '.';
            foreach (var (a, b, cc, solid) in tris)
            {
                double det = (b.X - a.X) * (cc.Y - a.Y) - (b.Y - a.Y) * (cc.X - a.X);
                if (Math.Abs(det) < 1e-9) continue;
                double l1 = ((b.X - x) * (cc.Y - y) - (b.Y - y) * (cc.X - x)) / det, l2 = ((cc.X - x) * (a.Y - y) - (cc.Y - y) * (a.X - x)) / det, l3 = 1 - l1 - l2;
                if (l1 < 0 || l2 < 0 || l3 < 0) continue;
                double z = l1 * a.Z + l2 * b.Z + l3 * cc.Z;
                if (z <= z0 - 22 && z >= z0 - 128) { c = solid ? '#' : (c == '#' ? '#' : '~'); }
                else if (z > z0 - 22 && z < z0 + 200 && c == '.') c = '^';
            }
            line.Append(c);
        }
        Console.WriteLine(line);
    }
    return 0;
}
if (args.Length == 2 && args[0] == "--ranges")
{
    // --ranges SPYRO2.bin: each level's moving collision ranges, and where its collision lies against its drawn faces
    var disc = new Spyro2Disc(args[1]);
    foreach (var level in Spyro2Levels.Read(disc))
    {
        byte[] entry = Spyro2Levels.ReadEntry(disc, level);
        var subs = Spyro2LevelData.Subfile(entry, level.Name);
        var file = Spyro2TerrainFile.Parse(entry.AsSpan(subs[1].Offset, subs[1].Size).ToArray(), level.Name);
        var d = Spyro2LevelData.Parse(level, entry);
        var (pieces, _, _, _, _) = YearOfTheDragonLevelImport.Pieces(d.Sectors);
        var (covered, rest) = YearOfTheDragonLevelImport.Cover(d.Collision, pieces);
        float zmax = pieces.Max(p => p.Points.Max(q => q.Z)), zmin = pieces.Min(p => p.Points.Min(q => q.Z));
        int above = rest.Count(t => Math.Min(t.A.Z, Math.Min(t.B.Z, t.C.Z)) > zmax + 64), below = rest.Count(t => Math.Max(t.A.Z, Math.Max(t.B.Z, t.C.Z)) < zmin - 64);
        Console.WriteLine($"{level.Index,2} {level.Name,-16} drawn z {zmin}..{zmax}; undrawn {rest.Count}: {above} above all faces, {below} below; ranges {(file.Collision.Ranges == null ? "none" : Convert.ToHexString(file.Collision.Ranges.AsSpan(0, Math.Min(64, file.Collision.Ranges.Length))) + $" ({file.Collision.Ranges.Length} bytes)")}");
    }
    return 0;
}
if (args.Length == 2 && args[0] == "--winding")
{
    // --winding SPYRO2.bin: on drawn walls, is Spyro 2's stored collision order the one Spyro the Dragon's compiler stores?
    var disc = new Spyro2Disc(args[1]);
    foreach (var level in Spyro2Levels.Read(disc))
    {
        var d = Spyro2LevelData.Read(disc, level);
        var (pieces, _, _, _, _) = YearOfTheDragonLevelImport.Pieces(d.Sectors);
        var at = new Dictionary<(float, float, float), List<int>>();
        for (int i = 0; i < pieces.Count; i++) foreach (var q in pieces[i].Points) { if (!at.TryGetValue((q.X, q.Y, q.Z), out var l)) at[(q.X, q.Y, q.Z)] = l = []; l.Add(i); }
        int same = 0, other = 0;
        foreach (var t in d.Collision)
        {
            float ux = t.B.X - t.A.X, uy = t.B.Y - t.A.Y, wx = t.C.X - t.A.X, wy = t.C.Y - t.A.Y;
            if (ux * wy - uy * wx != 0) continue;   // walls only (vertical: no area seen from above)
            if (!at.TryGetValue((t.A.X, t.A.Y, t.A.Z), out var list)) continue;
            foreach (int i in list)
            {
                var p = pieces[i];
                int ia = Array.IndexOf(p.Points, t.A), ib = Array.IndexOf(p.Points, t.B), ic = Array.IndexOf(p.Points, t.C);
                if (ia < 0 || ib < 0 || ic < 0 || p.TwoSided) continue;
                int n = p.Points.Length;
                bool forward = (ib - ia + n) % n < (ic - ia + n) % n;   // the stored order runs as the face's own corners
                if (p.FrontReversed) forward = !forward;
                if (forward) other++; else same++;
                break;
            }
        }
        Console.WriteLine($"{level.Index,2} {level.Name,-16} wall triangles on one-sided faces: stored against the visible order {same}, with it {other}");
    }
    return 0;
}
if (args.Length == 2 && args[0] == "--fill")
{
    // --fill scene.json: how much floor Fill In's walk reaches from the start (cells of 32 units), and where
    var scene = SceneDocument.Read(args[1]);
    var grid = new LevelFill.FloorGrid(scene);
    var walk = grid.Walk(scene.Spawn);
    var pts = walk.Keys.Select(grid.Point).ToList();
    Console.WriteLine($"{scene.Name}: walk reaches {walk.Count} cells, x {pts.Min(p => p.X):0}..{pts.Max(p => p.X):0} y {pts.Min(p => p.Y):0}..{pts.Max(p => p.Y):0} z {pts.Min(p => p.Z):0}..{pts.Max(p => p.Z):0}; " +
        $"faces x {scene.Surfaces.Min(s => s.Vertices.Min(v => v.X)):0}..{scene.Surfaces.Max(s => s.Vertices.Max(v => v.X)):0} y {scene.Surfaces.Min(s => s.Vertices.Min(v => v.Y)):0}..{scene.Surfaces.Max(s => s.Vertices.Max(v => v.Y)):0}");
    // The walk's edge: reached cells next to cells it did not reach, by what stops it there.
    var reached = walk.Keys.Select(k => (k.X, k.Y)).ToHashSet();
    int none = 0, higher = 0, lower = 0, special = 0;
    foreach (var c in walk.Keys)
    {
        float z = grid.Point(c).Z;
        foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
        {
            var p = grid.Point(c); var f = grid.Floors(p.X + dx * 32, p.Y + dy * 32);
            if (reached.Contains((c.X + dx, c.Y + dy))) continue;
            if (f.Count == 0) none++; else if (f.Any(e => !e.Plain && Math.Abs(e.Z - z) < 64)) special++; else if (f.All(e => e.Z > z + 64)) higher++; else lower++;
        }
    }
    Console.WriteLine($"edges: no floor {none}, special ground {special}, only higher floor {higher}, other {lower}");
    return 0;
}
if (args.Length == 4 && args[0] == "--route")
{
    // --route scene.json x y: Fill In's walk from the start to the reached floor nearest (x, y), as waypoints (JSON)
    var scene = SceneDocument.Read(args[1]);
    var grid = new LevelFill.FloorGrid(scene);
    var from = new Dictionary<LevelFill.FloorGrid.Place, LevelFill.FloorGrid.Place>();
    var walk = grid.Walk(scene.Spawn, from);
    float tx = float.Parse(args[2]), ty = float.Parse(args[3]);
    var end = walk.Keys.MinBy(k => { var p = grid.Point(k); return (p.X - tx) * (p.X - tx) + (p.Y - ty) * (p.Y - ty); });
    List<Spyro.Editor.Core.Primitives.Vector3f> path = [grid.Point(end)];
    for (var c = end; from.TryGetValue(c, out var prev); c = prev) path.Add(grid.Point(prev));
    path.Reverse();
    // Every fourth cell, and every point where the height changes by more than 16.
    List<float[]> points = [];
    for (int i = 0; i < path.Count; i++)
        if (i % 4 == 0 || i == path.Count - 1 || Math.Abs(path[i].Z - path[Math.Max(0, i - 1)].Z) > 16) points.Add([path[i].X, path[i].Y, path[i].Z]);
    Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(points));
    return 0;
}
Console.WriteLine("usage: --survey SPYRO2.bin | --collision SPYRO2.bin | --import SPYRO2.bin USA.bin workspace level target out [whole|start|other] | --all SPYRO2.bin USA.bin workspace target");
return 2;

static class Survey
{
    public static Spyro2LevelPart Part(string word) => word.ToLowerInvariant() switch
    {
        "whole" => Spyro2LevelPart.Whole, "start" or "1" => Spyro2LevelPart.StartHalf, "other" or "2" => Spyro2LevelPart.OtherHalf,
        _ => throw new ArgumentException("part: whole, start or other"),
    };

    /// <summary>A blank-level binding for a retail level (as Start Blank makes it).</summary>
    public static SceneTargetBinding Binding(string usa, LevelCatalog catalog, string key)
    {
        var target = catalog.FindByKey(key) ?? throw new ArgumentException("Unknown target " + key);
        int prefix = new UniversalLevelData(UniversalDiscImage.Read(usa).EntryBytes(target.SourceWadEntry)).Scene().RowCount;
        return new(target.Key, target.LevelId, target.SourceWadEntry, target.SourceWadEntry - 1, UniversalSourceLibrary.OriginalUsaSha256, prefix);
    }

    public static string Collision(Spyro2LevelData d)
    {
        var (pieces, _, _, _, _) = YearOfTheDragonLevelImport.Pieces(d.Sectors);
        Dictionary<(int, int), List<int>> byXY = [];
        for (int i = 0; i < pieces.Count; i++)
            foreach (var p in pieces[i].Points)
            {
                var key = ((int)p.X, (int)p.Y);
                if (!byXY.TryGetValue(key, out var l)) byXY[key] = l = [];
                if (l.Count == 0 || l[^1] != i) l.Add(i);
            }
        bool Has(YearOfTheDragonLevelImport.Piece p, Spyro.Editor.Core.Primitives.Vector3f v) => p.Points.Any(q => q.X == v.X && q.Y == v.Y && Math.Abs(q.Z - v.Z) <= 1);
        var covered = new HashSet<int>();
        int matched = 0; int[] unmatched = new int[3]; double unmatchedArea = 0;
        foreach (var t in d.Collision)
        {
            var hits = byXY.TryGetValue(((int)t.A.X, (int)t.A.Y), out var list) ? list.Where(i => Has(pieces[i], t.A) && Has(pieces[i], t.B) && Has(pieces[i], t.C)).ToList() : [];
            if (hits.Count > 0) { matched++; foreach (int i in hits) covered.Add(i); continue; }
            double ux = t.B.X - t.A.X, uy = t.B.Y - t.A.Y, uz = t.B.Z - t.A.Z, vx = t.C.X - t.A.X, vy = t.C.Y - t.A.Y, vz = t.C.Z - t.A.Z;
            double nx = uy * vz - uz * vy, ny = uz * vx - ux * vz, nz = ux * vy - uy * vx, len = Math.Sqrt(nx * nx + ny * ny + nz * nz);
            unmatchedArea += len / 2;
            unmatched[len == 0 ? 2 : Math.Abs(nz) / len >= 0.7 ? 0 : 1]++;
        }
        int floorsNoColl = pieces.Where((p, i) => !covered.Contains(i)).Count(p =>
        {
            var a = p.Points[0]; var b = p.Points[1]; var c = p.Points[2];
            double nx = (b.Y - a.Y) * (c.Z - a.Z) - (b.Z - a.Z) * (c.Y - a.Y), ny = (b.Z - a.Z) * (c.X - a.X) - (b.X - a.X) * (c.Z - a.Z), nz = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
            return Math.Abs(nz) / Math.Sqrt(nx * nx + ny * ny + nz * nz) >= 0.7;
        });
        return $"{d.Level.Index,2} {d.Level.Name,-16} pieces {pieces.Count,5}: with collision {covered.Count,5}, without {pieces.Count - covered.Count,5} ({floorsNoColl} floor-like); " +
            $"collision {d.Collision.Count,5}: on a face {matched,5}, not on a face: floor {unmatched[0],4} wall {unmatched[1],4} degenerate {unmatched[2],4} area {unmatchedArea:0}";
    }

    public static string Line(Spyro2LevelData d)
    {
        var (pieces, empty, repaired, duplicate, collinear) = YearOfTheDragonLevelImport.Pieces(d.Sectors);
        var pts = pieces.SelectMany(p => p.Points).ToList();
        var kinds = d.Collision.Where(t => t.Kind != 0x3F && t.Kind < d.GroundKinds.Count).GroupBy(t => d.GroundKinds[t.Kind].Label).Select(g => $"{g.Count()} {g.Key}");
        int water = d.Collision.Count(t => t.Water);
        int fine = d.Sectors.Count(s => s.NearFaces.Count > 0);
        return $"{d.Level.Index,2} {d.Level.Name,-16} {d.Level.Kind,-9} sectors {d.Sectors.Count,3} ({d.Sectors.Count(s => s.FarOnly)} far-only) near {d.Sectors.Sum(s => s.NearFaces.Count),5} pieces {pieces.Count,5} " +
            $"(rep {repaired} empty {empty} dup {duplicate} flat {collinear}) textures {d.Textures.Count,3}/{pieces.Select(p => p.Texture).Distinct().Count(),3} see-through {pieces.Where(p => d.Textures[p.Texture].SeeThrough).Select(p => p.Texture).Distinct().Count()} " +
            $"collision {d.Collision.Count,5} water {water} kinds [{string.Join("; ", kinds)}] all-kinds [{string.Join("; ", d.GroundKinds.Select(k => k.Label))}] " +
            $"x {pts.Min(p => p.X)}..{pts.Max(p => p.X)} y {pts.Min(p => p.Y)}..{pts.Max(p => p.Y)} z {pts.Min(p => p.Z)}..{pts.Max(p => p.Z)} " +
            $"start ({d.Start.X:0},{d.Start.Y:0},{d.Start.Z:0}) h {d.StartHeading} objects {d.Objects.Count} gems {d.PlacedGems} sky {d.SkyBackground}";
    }
}
