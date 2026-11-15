using System.Diagnostics;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;

/// <summary>Checks against the user's Spyro 2 disc (manual; never part of the default gate).</summary>
internal static class Disc
{
    private static int _checks;
    private static void Check(bool ok, string what)
    {
        _checks++;
        if (!ok) throw new InvalidOperationException("check failed: " + what);
    }

    public static int Run(string bin)
    {
        try
        {
            var disc = new Spyro2Disc(bin);
            var sw = Stopwatch.StartNew();
            foreach (var level in Spyro2Levels.Read(disc))
            {
                byte[] entry = Spyro2Levels.ReadEntry(disc, level);
                var subs = Spyro2LevelData.Subfile(entry, level.Name);
                byte[] terrain = entry.AsSpan(subs[1].Offset, subs[1].Size).ToArray();
                var file = Spyro2TerrainFile.Parse(terrain, level.Name);
                Check(file.Build().AsSpan().SequenceEqual(terrain), $"{level.Name}: terrain round-trips byte for byte");
                var cells = Spyro2TerrainWriter.CellLists(file.Collision);
                Check(cells.Count > 0 && cells.All(c => c.Triangles.Count > 0), $"{level.Name}: collision lookup decodes");
                // Every triangle is filed in a cell its box touches.
                var filed = new HashSet<int>(cells.SelectMany(c => c.Triangles));
                Check(filed.Count == file.Collision.Count, $"{level.Name}: every collision triangle is in the lookup ({filed.Count}/{file.Collision.Count})");
                // Empty edits give the entry back.
                Check(ReferenceEquals(Spyro2TerrainWriter.Apply(level, entry, new Spyro2TerrainEdits(), null).Entry, entry), $"{level.Name}: no edits, no change");
                Sample(disc, level, entry, file);
            }
            Console.WriteLine($"SPYRO2_TERRAIN_DISC_OK checks={_checks} ({sw.Elapsed.TotalSeconds:0} s)");
            return 0;
        }
        catch (Exception e)
        {
            Console.WriteLine("FAILED: " + e.Message);
            return 1;
        }
    }

    /// <summary>Sample edits on a level: the highest-standing floor face of the start's area raised by 40 units (a small
    /// hill), a face painted, one face given water and one a sink; written, read back and checked.</summary>
    private static void Sample(Spyro2Disc disc, Spyro2Level level, byte[] entry, Spyro2TerrainFile file)
    {
        var map = Spyro2TerrainMap.FromEntry(level, entry);
        var data = Spyro2LevelData.Parse(level, entry);
        // A floor face with collision: near the start, flat, with all four corners shared by no other sector.
        var start = data.Start;
        (int Sector, int Face)? pick = null;
        float best = float.MaxValue;
        for (int s = 0; s < file.Sectors.Count; s++)
        {
            var sector = file.Sectors[s];
            for (int f = 0; f < sector.NearFaces.Length; f++)
            {
                int[] v = sector.FaceVertices(f);
                if (v[0] == v[1] || v.Distinct().Count() < 4) continue;
                var p = v.Select(sector.Near).ToArray();
                if (p.Max(q => q.Z) - p.Min(q => q.Z) > 0.5f) continue;
                float dx = p.Average(q => q.X) - start.X, dy = p.Average(q => q.Y) - start.Y, d = dx * dx + dy * dy;
                if (d < best && Spyro2TerrainWriter.TrianglesOn(file, s, f).Count > 0) { best = d; pick = (s, f); }
            }
        }
        if (pick is not { } face) { Console.WriteLine($"{level.Name}: no flat floor face found (skipped)"); return; }
        var (fs, ff) = face;
        var edits = new Spyro2TerrainEdits();
        string id = Spyro2TerrainMap.SurfaceId(level, fs, ff);
        Check(map.Contains(id), $"{level.Name}: the picked face is a view face");
        Check(map.HasGround(id) && map.SurfaceIds.Count(map.HasGround) > map.SurfaceIds.Count() / 4, $"{level.Name}: the map tells ground from scenery");
        edits.MoveSurface(map, id, new Vector3f(0, 0, 40));
        int textures = data.Textures.Count;
        int newTexture = (file.Sectors[fs].FaceTexture(ff) + 1) % textures;
        edits.PaintSurface(map, id, newTexture);
        bool water = map.Grounds.Contains(Spyro2Ground.Water);
        edits.SetSurfaceGround(map, id, water ? Spyro2Ground.Water : Spyro2Ground.Solid);
        var levelEdits = new Spyro2LevelEdits { Level = level.Index, LevelName = level.Name, Terrain = edits };
        var (read, write) = Spyro2Export.Preview(disc, level, levelEdits);
        // Read back: the face's corners are 40 higher, its texture is the new one, its collision has the water bit.
        var after = Spyro2TerrainMap.FromEntry(level, write.Entry);
        foreach (var (s, v) in map.Corners(id))
            Check(after.Position(s, v) == map.Position(s, v) with { Z = map.Position(s, v).Z + 40 }, $"{level.Name}: corner {s}/{v} raised by 40");
        var subs = Spyro2LevelData.Subfile(write.Entry, level.Name);
        var newFile = Spyro2TerrainFile.Parse(write.Entry.AsSpan(subs[1].Offset, subs[1].Size).ToArray(), level.Name);
        Check(newFile.Sectors[fs].FaceTexture(ff) == newTexture, $"{level.Name}: face painted");
        Check(read.Sectors[fs].NearFaces[ff].Texture == newTexture, $"{level.Name}: the reader sees the paint");
        var on = Spyro2TerrainWriter.TrianglesOn(newFile, fs, ff);
        Check(on.Count > 0 && on.All(i => newFile.Collision.Triangle(i).Water == water), $"{level.Name}: the face's collision is {(water ? "water" : "solid")} ({on.Count} triangles) on the moved ground");
        var corners = map.Corners(id).Select(c => after.Position(c.Sector, c.Vertex)).ToList();
        float top = corners.Max(c => c.Z);
        Check(on.All(i => { var t = newFile.Collision.Triangle(i); return MathF.Abs(t.A.Z - top) <= 2.5f && MathF.Abs(t.B.Z - top) <= 2.5f && MathF.Abs(t.C.Z - top) <= 2.5f; }),
            $"{level.Name}: the face's collision followed it up");
        var cells = Spyro2TerrainWriter.CellLists(newFile.Collision);
        Check(on.All(i => cells.Any(c => c.Triangles.Contains(i) && c.Cell.Z == (int)newFile.Collision.Triangle(i).A.Z / 256)), $"{level.Name}: moved triangles are filed in their new cells");
        // Everything outside the edit is as it was: other sectors' near meshes untouched, and far vertices move only on
        // the raised face.
        var touched = map.Corners(id).SelectMany(c => map.Coincident(c.Sector, c.Vertex)).Select(c => c.Sector).ToHashSet();
        var movedSet = map.Corners(id).SelectMany(c => map.Coincident(c.Sector, c.Vertex)).ToHashSet();
        var box = map.SurfaceIds.Where(x => map.Corners(x).Any(movedSet.Contains)).SelectMany(x => map.Corners(x)).Select(c => map.Position(c.Sector, c.Vertex)).ToList();
        bool OnBox(Vector3f p) => p.X >= box.Min(q => q.X) - 3 && p.X <= box.Max(q => q.X) + 3 && p.Y >= box.Min(q => q.Y) - 3 && p.Y <= box.Max(q => q.Y) + 3;
        for (int s = 0; s < file.Sectors.Count; s++)
        {
            if (!touched.Contains(s)) Check(newFile.Sectors[s].NearVertices.SequenceEqual(file.Sectors[s].NearVertices), $"{level.Name}: sector {s} untouched");
            for (int v = 0; v < file.Sectors[s].FarVertices.Length; v++)
                Check(newFile.Sectors[s].Far(v) == file.Sectors[s].Far(v) || OnBox(file.Sectors[s].Far(v)), $"{level.Name}: sector {s}'s far vertex {v} moved only on the raised face");
        }
        // Sub-files 2 and 3 come through unchanged, and the model registrations still name sub-file 2's models.
        var oldSubs = Spyro2LevelData.Subfile(entry, level.Name);
        for (int k = 2; k <= 3; k++)
            Check(write.Entry.AsSpan(subs[k].Offset, subs[k].Size).SequenceEqual(entry.AsSpan(oldSubs[k].Offset, oldSubs[k].Size)), $"{level.Name}: sub-file {k} unchanged");
        Check(Spyro2Models.Registered(write.Entry).Zip(Spyro2Models.Registered(entry)).All(p => p.First.Class == p.Second.Class && p.First.EntryOffset - subs[2].Offset == p.Second.EntryOffset - oldSubs[2].Offset),
            $"{level.Name}: model registrations follow sub-file 2");
        if (!water)
        {
            var refused = new Spyro2TerrainEdits(); refused.SetGround(fs, ff, Spyro2Ground.Water);
            bool said = false;
            try { Spyro2Export.Preview(disc, level, new Spyro2LevelEdits { Level = level.Index, LevelName = level.Name, Terrain = refused }); }
            catch (InvalidDataException e) { said = e.Message.Contains("has no water for Spyro to swim in", StringComparison.Ordinal); }
            Check(said, $"{level.Name}: water refused (the level has none)");
        }
        // A sink on the same face where the level has sinking ground (else refused).
        if (!map.Grounds.Contains(Spyro2Ground.Sink))
        {
            edits.SetSurfaceGround(map, id, Spyro2Ground.Sink);
            bool said = false;
            try { Spyro2Export.Preview(disc, level, levelEdits); } catch (InvalidDataException e) { said = e.Message.Contains("has no sinking ground", StringComparison.Ordinal); }
            Check(said, $"{level.Name}: sinking ground refused (the level has none)");
            Console.WriteLine($"{level.Name,-16} face {fs}/{ff}: {write.MemoryGrowth,6} bytes for raise+paint+{(water ? "water" : "solid")}; room {write.MemoryRoom:N0}; grounds {string.Join(",", map.Grounds)}");
            return;
        }
        edits.SetSurfaceGround(map, id, Spyro2Ground.Sink);
        var (_, sink) = Spyro2Export.Preview(disc, level, levelEdits);
        subs = Spyro2LevelData.Subfile(sink.Entry, level.Name);
        var sinkFile = Spyro2TerrainFile.Parse(sink.Entry.AsSpan(subs[1].Offset, subs[1].Size).ToArray(), level.Name);
        int kind = sinkFile.Kinds.FindIndex(k => k.Type == 0 && k.Parameters.Count > 0 && k.Parameters[0] == 0);
        on = Spyro2TerrainWriter.TrianglesOn(sinkFile, fs, ff);
        Check(kind >= 0 && on.All(i => (sinkFile.Collision.KindByte(i) & 0x3F) == kind && !sinkFile.Collision.Triangle(i).Water), $"{level.Name}: the face is sink ground (kind {kind})");
        Console.WriteLine($"{level.Name,-16} face {fs}/{ff}: {write.MemoryGrowth,6} bytes for raise+paint+{(water ? "water" : "solid")}, {sink.MemoryGrowth,6} for the sink; room {write.MemoryRoom:N0}; grounds {string.Join(",", map.Grounds)}");
    }

    /// <summary>Adds ground edits to an edits file (made when missing): a brush, paint or ground over the faces whose
    /// middle lies within a radius of (x, y).</summary>
    public static int Edit(string bin, string path, string levelName, string op, string[] a)
    {
        var disc = new Spyro2Disc(bin);
        var level = Spyro2Levels.Find(levelName);
        var all = Spyro2Edits.Read(path);
        var levelEdits = all.For(level);
        var edits = levelEdits.Terrain ??= new Spyro2TerrainEdits();
        var map = Spyro2TerrainMap.Read(disc, level);
        float F(int i) => float.Parse(a[i], System.Globalization.CultureInfo.InvariantCulture);
        // Floor faces (within 30 degrees of level) whose middle lies within r across and 24 units in height of (x, y, z).
        List<string> Within(float x, float y, float z, float r) => [.. map.SurfaceIds.Where(id =>
        {
            var c = map.Corners(id).Select(k => edits.Moved(k.Sector, k.Vertex) ?? map.Position(k.Sector, k.Vertex)).ToList();
            float cx = c.Average(p => p.X) - x, cy = c.Average(p => p.Y) - y, cz = c.Average(p => p.Z) - z;
            var n = Spyro2TerrainWriter.Cross(Spyro2TerrainWriter.Sub(c[1], c[0]), Spyro2TerrainWriter.Sub(c[2], c[0]));
            float length = MathF.Sqrt(Spyro2TerrainWriter.Dot(n, n));
            return cx * cx + cy * cy <= r * r && MathF.Abs(cz) <= 24 && length > 0 && MathF.Abs(n.Z) / length >= 0.866f;
        })];
        switch (op)
        {
            case "raise" or "lower" or "smooth" or "flatten":
                {
                    var brush = Enum.Parse<Spyro2Brush>(op, true);
                    int n = edits.Brush(map, brush, new Vector3f(F(0), F(1), F(2)), F(3), F(4));
                    Console.WriteLine($"{op}: {n} places moved");
                    break;
                }
            case "paint":
                {
                    var faces = Within(F(0), F(1), F(2), F(3));
                    foreach (var id in faces) edits.PaintSurface(map, id, int.Parse(a[4]));
                    Console.WriteLine($"paint: {faces.Count} faces -> texture {a[4]}: {string.Join(" ", faces.Select(id => { var (s, f) = map.Face(id); return $"{s}/{f}"; }))}");
                    break;
                }
            case "ground":
                {
                    var ground = a[4] switch { "water" => Spyro2Ground.Water, "sink" => Spyro2Ground.Sink, "deadly" => Spyro2Ground.DeadlySink, "hot" => Spyro2Ground.Hot, "ice" => Spyro2Ground.Ice, _ => Spyro2Ground.Solid };
                    byte[] entry = Spyro2Levels.ReadEntry(disc, level);
                    var subs = Spyro2LevelData.Subfile(entry, level.Name);
                    var file = Spyro2TerrainFile.Parse(entry.AsSpan(subs[1].Offset, subs[1].Size).ToArray(), level.Name);
                    var faces = Within(F(0), F(1), F(2), F(3)).Where(id => { var (s, f) = map.Face(id); return Spyro2TerrainWriter.TrianglesOn(file, s, f).Count > 0; }).ToList();
                    foreach (var id in faces) edits.SetSurfaceGround(map, id, ground);
                    Console.WriteLine($"ground: {faces.Count} faces -> {ground}: {string.Join(" ", faces.Select(id => { var (s, f) = map.Face(id); return $"{s}/{f}"; }))}");
                    break;
                }
            default: Console.WriteLine("FAILED: unknown op " + op); return 1;
        }
        edits.Tidy(map);
        all.Write(path);
        var (_, write) = Spyro2Export.Preview(disc, level, levelEdits);
        Console.WriteLine($"{level.Name}: {edits.Vertices.Count} corners moved, {edits.Paints.Count} painted, {edits.Grounds.Count} grounds; memory +{write.MemoryGrowth} of {write.MemoryRoom}");
        return 0;
    }

    /// <summary>Near faces around a point (editor units): sector, face, texture, corner heights, collision triangles.</summary>
    public static int Faces(string bin, string levelName, float x, float y, float radius)
    {
        var disc = new Spyro2Disc(bin);
        var level = Spyro2Levels.Find(levelName);
        byte[] entry = Spyro2Levels.ReadEntry(disc, level);
        var subs = Spyro2LevelData.Subfile(entry, level.Name);
        var file = Spyro2TerrainFile.Parse(entry.AsSpan(subs[1].Offset, subs[1].Size).ToArray(), level.Name);
        for (int s = 0; s < file.Sectors.Count; s++)
        {
            var sector = file.Sectors[s];
            for (int f = 0; f < sector.NearFaces.Length; f++)
            {
                var p = sector.FaceVertices(f).Select(sector.Near).ToArray();
                float cx = p.Average(q => q.X), cy = p.Average(q => q.Y);
                if ((cx - x) * (cx - x) + (cy - y) * (cy - y) > radius * radius) continue;
                var on = Spyro2TerrainWriter.TrianglesOn(file, s, f);
                Console.WriteLine($"{s,3}/{f,-3} tex {sector.FaceTexture(f),3} flags {sector.FaceFlags(f):X2} v [{string.Join(",", sector.FaceVertices(f))}] " +
                    $"{string.Join(" ", p.Select(q => $"({q.X:0},{q.Y:0},{q.Z:0.##})"))} collision {on.Count}");
            }
        }
        return 0;
    }
}
