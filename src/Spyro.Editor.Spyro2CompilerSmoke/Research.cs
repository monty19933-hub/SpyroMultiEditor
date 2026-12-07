using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Scene;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.Spyro2CompilerSmoke;

/// <summary>Research commands on the user's disc (manual; never in the gate).</summary>
internal static class Research
{
    public static int Objects(string discPath, string levelName, float[]? near)
    {
        var disc = new Spyro2Disc(discPath);
        var level = Spyro2Levels.Find(levelName);
        var data = Spyro2LevelData.Read(disc, level);
        Console.WriteLine($"{level.Index} {level.Name}: start {data.Start.X:0},{data.Start.Y:0},{data.Start.Z:0} heading {data.StartHeading}, {data.Objects.Count} objects, gems {data.PlacedGems}");
        foreach (var o in data.Objects)
        {
            if (near is { } n && (MathF.Abs(o.Position.X - n[0]) > n[2] || MathF.Abs(o.Position.Y - n[1]) > n[2])) continue;
            Console.WriteLine($"  {o.Index,3} class {o.Class,4} {Spyro2Classes.Find(o.Class).Name,-32} at {o.Position.X,7:0.#} {o.Position.Y,7:0.#} {o.Position.Z,6:0.#} head {o.Heading,3} b50 {o.Byte50,3} gems {o.Gems}");
        }
        return 0;
    }

    public static int Movers(string discPath)
    {
        var disc = new Spyro2Disc(discPath);
        foreach (var level in Spyro2Levels.All)
        {
            var m = Spyro2TerrainCompiler.MovingClasses(level, Spyro2Levels.ReadOverlay(disc, level));
            var data = Spyro2LevelData.Read(disc, level);
            Console.WriteLine($"{level.Index,2} {level.Name,-16} " + string.Join(", ", m.Order().Select(c => $"{c} {Spyro2Classes.Find(c).Name} x{data.Objects.Count(o => o.Class == c)}")));
        }
        return 0;
    }

    public static int Skies(string discPath)
    {
        var disc = new Spyro2Disc(discPath);
        foreach (var level in Spyro2Levels.All)
        {
            int room = Spyro2Memory.Room(disc.Executable(), disc.WadEntry(0), disc.WadEntrySize(level.OverlayEntry), level, Spyro2Levels.ReadEntry(disc, level));
            Console.WriteLine($"{level.Index,2} {level.Name,-16} sky {Spyro2Sky.Read(disc, level).Bytes,6} room {room,7}");
        }
        return 0;
    }

    /// <summary>Enemies of other levels that can be brought into <paramref name="levelName"/> with its sky taken from
    /// <paramref name="skyFrom"/> (and the given edits file's ground for it): one per class and source level.</summary>
    public static int Enemies(string discPath, string levelName, string? skyFrom, string? groundEdits)
    {
        var disc = new Spyro2Disc(discPath);
        var level = Spyro2Levels.Find(levelName);
        var ground = groundEdits is null ? null : Spyro2Edits.Read(groundEdits).Levels.FirstOrDefault(l => l.Level == level.Index)?.Terrain;
        var start = Spyro2LevelData.Read(disc, level).Start;
        foreach (var source in Spyro2Levels.All.Where(l => l.Index != level.Index))
        {
            var data = Spyro2LevelData.Read(disc, source);
            foreach (var o in data.Objects.Where(o => Spyro2Classes.Find(o.Class).Category == Spyro2ClassCategory.Enemy).DistinctBy(o => o.Class))
            {
                var all = new Spyro2Edits();
                var e = all.For(level);
                if (skyFrom is not null) Spyro2LookEditing.SetSky(all, level, Spyro2Levels.Find(skyFrom));
                e.Terrain = ground;
                e.Imported = new();
                e.Imported.Add(source, o.Index, new(start.X + 100, start.Y, start.Z - 24), 0);
                string verdict;
                try { var (_, w) = Spyro2Export.Preview(disc, level, e); verdict = $"fits: +{w.MemoryGrowth:N0} of {w.MemoryRoom:N0}"; }
                catch (InvalidDataException x) { verdict = "refused: " + x.Message[..Math.Min(140, x.Message.Length)]; }
                Console.WriteLine($"{source.Name,-16} {o.Index,3} class {o.Class,4} {Spyro2Classes.Find(o.Class).Name,-28} {verdict}");
            }
        }
        return 0;
    }
}

/// <summary>Part 1: every merged Spyro 2 track's edits in one game (Glimmer and Colossus), with the memory figures of
/// each stage checked against the game's own layout rule.</summary>
internal static class Combined
{
    public static Spyro2Edits Edits(Spyro2Disc disc, string groundEditsPath)
    {
        var ground = Spyro2Edits.Read(groundEditsPath);
        var edits = new Spyro2Edits();
        var glimmer = Spyro2Levels.Find("Glimmer");
        var colossus = Spyro2Levels.Find("Colossus");
        var g = edits.For(glimmer);
        // Look: Summer Forest's sky (1,564 bytes larger), a new name, Zephyr's song.
        Spyro2LookEditing.SetName(edits, glimmer, "Shimmer Hollow");
        Spyro2LookEditing.SetSong(edits, glimmer, 20);
        Spyro2LookEditing.SetSky(edits, glimmer, Spyro2Levels.All[0]);
        // Ground: the ground track's hill, dip, flattened slope and painted tiles.
        g.Terrain = ground.Levels.First(l => l.Level == glimmer.Index).Terrain;
        // Copies: a red gem (194) by the start, a basket (89, 2 gems) beside it.
        g.Add(194, new(4250, 2020, 592), 0);
        g.Add(89, new(4200, 1960, 592), 0);
        // Brought: Colossus's vase (45, 10 gems -> 2) and Summer Forest's sheep (26).
        g.Imported = new();
        g.Imported.Add(Spyro2Levels.All[3], 45, new(4387.5f, 1937.5f, 592), 0, 2);
        g.Imported.Add(Spyro2Levels.All[0], 26, new(4400, 2175, 592), 64);
        // Removed: a blue gem (56, 5) far in the field, so Glimmer keeps 400 (+1 +2 +2 -5).
        g.Remove(56);
        // Spyro's start moved and turned.
        g.SetStart(new(4331.25f, 2043.75f, 616.3125f), 90);
        // Spyro's colours (the look track's set).
        foreach (var (part, colour) in new[] { ("body", "#28C83C"), ("wingSkin", "#285AE6"), ("wings", "#F0F0F0"), ("horns", "#E62828"), ("spikes", "#28E6E6"), ("belly", "#FFE040"), ("tailTip", "#E62828") })
            Spyro2SpyroColours.Set(edits, part, Spyro2SpyroColours.ParseColour(colour));

        // Scorch (third of the title screen's demos): Fracture Hills' sky (25,688 bytes, the largest; Scorch's own 22,304), a
        // hill and painted tiles in front of its start, and a snail from Magma Cone beside them.
        var scorch = Spyro2Levels.Find("Scorch");
        var c = edits.For(scorch);
        Spyro2LookEditing.SetSky(edits, scorch, Spyro2Levels.Find("Fracture Hills"));
        var data = Spyro2LevelData.Read(disc, scorch);
        var map = Spyro2TerrainMap.Read(disc, scorch);
        double a = data.StartHeading / 256.0 * 2 * Math.PI;
        var front = new Spyro.Editor.Core.Primitives.Vector3f(data.Start.X + 160 * (float)Math.Cos(a), data.Start.Y + 160 * (float)Math.Sin(a), data.Start.Z - 25.6f);
        c.Terrain = new Spyro2TerrainEdits();
        var faces = map.SurfaceIds.Where(map.HasGround).Select(id => (Id: id, Corners: map.Corners(id).Select(k => map.Position(k.Sector, k.Vertex)).ToList()))
            .Select(f => (f.Id, X: f.Corners.Average(p => p.X), Y: f.Corners.Average(p => p.Y), Z: f.Corners.Average(p => p.Z))).ToList();
        var under = faces.Where(f => Math.Abs(f.Z - front.Z) < 40).OrderBy(f => (f.X - front.X) * (f.X - front.X) + (f.Y - front.Y) * (f.Y - front.Y)).First();
        front = new(under.X, under.Y, under.Z);
        c.Terrain.Brush(map, Spyro2Brush.Raise, front, 110, 70);
        foreach (var f in faces.Where(f => Math.Abs(f.Z - front.Z) < 40).OrderBy(f => (f.X - front.X - 150) * (f.X - front.X - 150) + (f.Y - front.Y) * (f.Y - front.Y)).Take(6))
            c.Terrain.PaintSurface(map, f.Id, 0);
        c.Imported = new();
        c.Imported.Add(Spyro2Levels.Find("Magma Cone"), 46, new(front.X - 120 * (float)Math.Sin(a), front.Y + 120 * (float)Math.Cos(a), front.Z + 4), data.StartHeading);
        Console.WriteLine($"Scorch: start {data.Start.X:0},{data.Start.Y:0},{data.Start.Z:0} heading {data.StartHeading}; hill at {front.X:0},{front.Y:0},{front.Z:0}; {c.Terrain.Vertices.Count} corners, {c.Terrain.Paints.Count} paints");
        return edits;
    }

    /// <summary>Memory stage by stage: the room the game's layout leaves (Spyro2Memory.Room on each stage's entry) against
    /// the writers' own growth figures.</summary>
    public static int Memory(Spyro2Disc disc, Spyro2Edits edits)
    {
        int bad = 0;
        foreach (var level in Spyro2Levels.All)
        {
            var e = Spyro2LookWriter.Find(edits, level);
            if (e is null) continue;
            byte[] exe = disc.Executable(), wad0 = disc.WadEntry(0);
            int overlay = disc.WadEntrySize(level.OverlayEntry);
            byte[] release = Spyro2Levels.ReadEntry(disc, level);
            int room0 = Spyro2Memory.Room(exe, wad0, overlay, level, release);
            byte[] e1 = Spyro2LookWriter.Entry(disc, level, e);
            int room1 = Spyro2Memory.Room(exe, wad0, overlay, level, e1);
            var t = Spyro2TerrainWriter.Apply(level, e1, e.Terrain, room1);
            int room2 = Spyro2Memory.Room(exe, wad0, overlay, level, t.Entry);
            var w = Spyro2LevelWriter.Apply(level, e1, e, room1);
            int room3 = Spyro2Memory.Room(exe, wad0, overlay, level, w.Entry);
            var f = Spyro2ObjectImport.Write(disc, w, e);
            int overlay4 = f.Overlay?.Length ?? overlay;
            int room4 = Spyro2Memory.Room(exe, wad0, overlay4, level, f.Entry);
            Console.WriteLine($"{level.Name}: room release {room0:N0}; sky -{room0 - room1:N0} -> {room1:N0}; ground -{room1 - room2:N0} (writer says {t.MemoryGrowth:N0}) -> {room2:N0}; " +
                $"objects -{room2 - room3:N0} -> {room3:N0} (writer: growth {w.MemoryGrowth:N0}, room {w.MemoryRoom:N0}); brought -{room3 - room4:N0} -> {room4:N0} (import: growth {f.Imported?.MemoryGrowth ?? 0:N0}); " +
                $"total growth reported {f.MemoryGrowth:N0}, actual {room1 - room4:N0}");
            if (room2 != room1 - t.MemoryGrowth) { bad++; Console.WriteLine("  MISMATCH: ground growth"); }
            if (room1 - room3 != w.MemoryGrowth) { bad++; Console.WriteLine("  MISMATCH: ground + objects growth"); }
            if (room1 - room4 != f.MemoryGrowth) { bad++; Console.WriteLine("  MISMATCH: total growth"); }
            if (w.MemoryRoom != room1) { bad++; Console.WriteLine($"  MISMATCH: the writer hands on room {w.MemoryRoom:N0}, the level has {room1:N0} before its ground and objects"); }
            if (room4 < Spyro2LevelWriter.MemoryMargin) { bad++; Console.WriteLine("  OVER: the level does not fit"); }
        }
        return bad;
    }
}

/// <summary>Compiling scenes into Spyro 2 levels from the command line (manual research and emulator images).</summary>
internal static class CompileCommands
{
    /// <summary>The editor-cache folder of a project that has read Spyro the Dragon's levels (research commands only):
    /// SPYRO_RESEARCH_CACHE, else ./editor-cache.</summary>
    public static string Cache => Environment.GetEnvironmentVariable("SPYRO_RESEARCH_CACHE") is { Length: > 0 } c ? c : Path.Combine(Environment.CurrentDirectory, "editor-cache");

    /// <summary>A scene named on the command line: spyro2:LEVEL (that level's own faces), random:SEED:STYLE:SIZE[:LAYOUT]
    /// (RandomLevelGenerator, game textures), spyro1:KEY (a Spyro the Dragon level from the editor's level cache).</summary>
    public static (SceneDocument Scene, Func<AuthoredMaterial, ColorRgba?>? Colours, string Name) Scene(Spyro2Disc disc, string source, string repo, string pictures)
    {
        string[] a = source.Split(':');
        switch (a[0])
        {
            case "spyro2":
            {
                var level = Spyro2Levels.Find(a[1]);
                var r = Spyro2Scene.Build(disc, level, Path.Combine(pictures, "spyro2-" + level.Index));
                return (r.Scene with { ViewOnlyGame = null }, Spyro2TerrainCompiler.PictureColours(), $"Spyro 2's {level.Name}");
            }
            case "random":
            {
                var catalog = LevelCatalog.Load(repo);
                var options = new RandomLevelOptions
                {
                    Seed = long.Parse(a[1]), Style = Enum.Parse<LevelStyle>(a[2], true), Size = a.Length > 3 ? Enum.Parse<LevelSize>(a[3], true) : LevelSize.Medium,
                    Layout = a.Length > 4 ? a[4] : null, Hazards = false, Rivers = false,
                    // RANDOM_SWIM=1: lakes Spyro swims in (the level must have Spyro 2's swimming water; with --swim).
                    Swimming = Environment.GetEnvironmentVariable("RANDOM_SWIM") == "1" ? true : null,
                };
                var r = RandomLevelGenerator.Generate(options, catalog, compile: false);
                Console.WriteLine($"random level: {r.Report.Summary} ({r.Scene.Surfaces.Count} faces, theme {r.Report.Theme}, layout {r.Report.Layout})");
                return (r.Scene, Spyro2CrossoverScenes.Spyro1Colours(catalog), $"Random {r.Report.Style} {r.Report.Layout} (seed {a[1]})");
            }
            case "home":
            {
                // home:SEED[:STYLE[:SIZE]]: a random homeworld for the target level (its doorway places: Spyro2Homeworlds.Places).
                var catalog = LevelCatalog.Load(repo);
                var target = Spyro2Levels.Find(Environment.GetEnvironmentVariable("SPYRO2_HOME_LEVEL") ?? "Summer Forest");
                var options = new RandomLevelOptions
                {
                    Seed = long.Parse(a[1]), Style = a.Length > 2 ? Enum.Parse<LevelStyle>(a[2], true) : null, Size = a.Length > 3 ? Enum.Parse<LevelSize>(a[3], true) : LevelSize.Medium,
                    Hazards = false, Rivers = false, Doorways = Spyro2Homeworlds.Places(target), ForGame = SceneryGame.Spyro2, HostLevel = target.Name,
                };
                var r = RandomLevelGenerator.Generate(options, catalog, compile: false);
                LastDoorways = Spyro2Homeworlds.PlacesFor(r, options.Doorways);
                Console.WriteLine($"random homeworld: {r.Report.Summary} ({r.Scene.Surfaces.Count} faces, theme {r.Report.Theme}, layout {r.Report.Layout}); {r.Doorways.Count} doorway places of {options.Doorways} from the planner, {LastDoorways.Count} in all");
                foreach (var d in LastDoorways) Console.WriteLine($"  place {d.Position.X:0},{d.Position.Y:0},{d.Position.Z:0} heading {d.Heading}{(d.Plaza ? " (plaza)" : "")}");
                return (r.Scene, Spyro2CrossoverScenes.Spyro1Colours(catalog), $"Random homeworld {r.Report.Style} {r.Report.Layout} (seed {a[1]})");
            }
            case "spyro1":
            {
                var catalog = LevelCatalog.Load(repo);
                var level = catalog.FindByKey(a[1]) ?? throw new InvalidDataException("No Spyro the Dragon level " + a[1]);
                var geometry = GeometryOverlayLoader.LoadFirstCandidate(Path.Combine(Cache, a[1] + "-runtime-scene-editor-overlay.json"));
                // Its liquid ground (deadly as in Spyro the Dragon) from its disc (SPYRO1_IMAGE; HURT_WATER=off: none, as before).
                var liquids = Environment.GetEnvironmentVariable("HURT_WATER") == "off" ? null : Spyro1Liquids.FromDisc(Environment.GetEnvironmentVariable("SPYRO1_IMAGE"), level.SourceWadEntry, level.DisplayName);
                var scene = Spyro2CrossoverScenes.FromSpyro1(geometry, level.DisplayName, level.SourceWadEntry, liquids: liquids, levelKey: level.Key);
                Console.WriteLine($"Spyro the Dragon's {level.DisplayName}: {scene.Surfaces.Count(f => f.Kind != null)} of {scene.Surfaces.Count} faces liquid, {scene.CollisionFaces?.Count ?? 0} liquid collision faces under see-through water");
                return (scene, Spyro2CrossoverScenes.Spyro1Colours(catalog), $"Spyro the Dragon's {level.DisplayName}");
            }
            default: throw new ArgumentException("source: spyro2:LEVEL, random:SEED:STYLE[:SIZE[:LAYOUT]] or spyro1:KEY");
        }
    }

    private static byte[] Terrain(Spyro2Disc disc, Spyro2Level level)
    {
        byte[] entry = Spyro2Levels.ReadEntry(disc, level);
        var sub = Spyro2LevelData.Subfile(entry, level.Name)[1];
        return entry.AsSpan(sub.Offset, sub.Size).ToArray();
    }

    /// <summary>The doorway places of the last home: scene.</summary>
    private static IReadOnlyList<DoorwaySpot>? LastDoorways;

    public static int Compile(string discPath, string target, string source, string repo, string outEdits, string[] flags)
    {
        var disc = new Spyro2Disc(discPath);
        var level = Spyro2Levels.Find(target);
        Environment.SetEnvironmentVariable("SPYRO2_HOME_LEVEL", level.Name);
        var (scene, colours, name) = Scene(disc, source, repo, Path.Combine(Path.GetDirectoryName(Path.GetFullPath(outEdits))!, "pictures"));
        var options = new Spyro2TerrainCompileOptions
        {
            MaterialColour = colours, Name = name,
            // The scene's own pictures: picture files, and Spyro the Dragon's textures from its disc (SPYRO1_IMAGE).
            OwnPictures = !flags.Contains("--colour-only"),
            MaterialPicture = Spyro2TerrainCompiler.Pictures(Environment.GetEnvironmentVariable("SPYRO1_IMAGE")),
            Objects = flags.Contains("--clear-all") ? Spyro2ObjectsOnNewGround.ClearAll : Spyro2ObjectsOnNewGround.KeepStanding,
            // A Spyro 2 level keeps Spyro 2's rule; Spyro the Dragon's levels and random levels Spyro the Dragon's (--swim: Spyro 2's).
            Water = source.StartsWith("spyro2:", StringComparison.Ordinal) || flags.Contains("--swim") ? Spyro2WaterRule.Swim : Spyro2WaterRule.Sink,
            Doorways = source.StartsWith("home:", StringComparison.Ordinal) ? LastDoorways : null,
        };
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var result = Spyro2TerrainCompiler.Compile(disc, level, scene, options);
        var r = result.Report;
        Console.WriteLine($"{name} -> {r.Level}: {r.SceneFaces} scene faces, {r.Faces} faces in {r.Sectors} sectors ({r.FarFaces} far faces), {r.Triangles} collision triangles, {r.TreeNodes} tree nodes, memory +{r.MemoryGrowth:N0} of {r.MemoryRoom:N0}; {watch.ElapsedMilliseconds} ms");
        Console.WriteLine($"  objects: {r.ObjectsKept} kept, {r.ObjectsMoved} moved, {r.ObjectsTakenOut} taken out; start {result.Start.X:0},{result.Start.Y:0},{result.Start.Z:0.#} heading {result.Heading}");
        Console.WriteLine("  textures: " + string.Join("; ", r.Textures.Select(t => $"{t.Material}->{t.Texture}")));
        foreach (var n in r.Notes) Console.WriteLine("  note: " + n);
        foreach (var (wet, shore) in r.HoleSpots) Console.WriteLine($"  SPOT shore {shore.X:0},{shore.Y:0},{shore.Z:0} wet {wet.X:0},{wet.Y:0},{wet.Z:0}; fall height {(result.Ground.FallHeight is int fh ? fh / 16f : 0):0.#}");
        foreach (var p in result.Ground.Portals ?? []) Console.WriteLine($"  doorway record {p[0]}: bottom {(p[1] + p[13]) / 32:0},{(p[2] + p[14]) / 32:0},{Math.Min(p[3], p[15]) / 16:0}");
        foreach (var p in result.Ground.Returns ?? []) Console.WriteLine($"  {(p[0] == 0 ? "return place of " + Spyro2Levels.All[p[1]].Name : "load place " + p[1])}: {p[2] / 16:0},{p[3] / 16:0},{p[4] / 16:0} heading {p[5]}");
        foreach (var (i, to) in result.Moved.Where(m => result.Turned.Any(t => t.Index == m.Index))) Console.WriteLine($"  pinned object {i} (class {Spyro2LevelData.Read(disc, level).Objects[i].Class}) -> {to.X:0},{to.Y:0},{to.Z:0}");
        // Probe points for the emulator: one per 96-unit cell of the compiled floors (the highest floor there).
        var built = Spyro2TerrainFile.Parse(Spyro2TerrainCompiler.Build(Spyro2TerrainFile.Parse(Terrain(disc, level), level.Name), result.Ground), level.Name);
        var col = built.Collision;
        // Deadly sinking ground (Spyro the Dragon's liquids) with flat plain floor beside it: where to walk in (the emulator).
        var deadlyKinds = built.Kinds.Select((k, i) => (k, i)).Where(p => p.k.Type == 0 && p.k.Parameters.Count > 0 && p.k.Parameters[0] != 0).Select(p => p.i).ToHashSet();
        if (deadlyKinds.Count > 0)
        {
            var dry = new List<Vector3f>(); var wet = new List<Vector3f>();
            for (int i = 0; i < col.Count; i++)
            {
                var (a, b, c, w) = col.Triangle(i);
                var n = Spyro2TerrainWriter.Cross(Spyro2TerrainWriter.Sub(b, a), Spyro2TerrainWriter.Sub(c, a));
                float l = MathF.Sqrt(Spyro2TerrainWriter.Dot(n, n));
                if (l == 0 || MathF.Abs(n.Z) / l < 0.95f) continue;
                var m = new Vector3f((a.X + b.X + c.X) / 3, (a.Y + b.Y + c.Y) / 3, (a.Z + b.Z + c.Z) / 3);
                int kb = col.KindByte(i);
                if (kb != Spyro2Collision.NoKind && deadlyKinds.Contains(kb & 0x3F)) wet.Add(m); else if (kb == Spyro2Collision.NoKind && !w) dry.Add(m);
            }
            int shown = 0;
            foreach (var m in wet.Where((_, k) => k % Math.Max(1, wet.Count / 40) == 0))
            {
                var near = dry.Where(q => MathF.Abs(q.Z - m.Z) < 48 && MathF.Abs(q.X - m.X) < 200 && MathF.Abs(q.Y - m.Y) < 200).OrderBy(q => (q.X - m.X) * (q.X - m.X) + (q.Y - m.Y) * (q.Y - m.Y)).Cast<Vector3f?>().FirstOrDefault();
                if (near is { } s && shown++ < 16) Console.WriteLine($"  SINK shore {s.X:0},{s.Y:0},{s.Z:0} wet {m.X:0},{m.Y:0},{m.Z:0} dist {MathF.Sqrt((s.X - result.Start.X) * (s.X - result.Start.X) + (s.Y - result.Start.Y) * (s.Y - result.Start.Y)):0}");
            }
            Console.WriteLine($"  deadly sinking ground: {wet.Count} flat triangles (kinds {string.Join(",", deadlyKinds)})");
        }
        var probes = new Dictionary<(int, int), Vector3f>();
        for (int i = 0; i < col.Count; i++)
        {
            var (a, b, c, _) = col.Triangle(i);
            var n = Spyro2TerrainWriter.Cross(Spyro2TerrainWriter.Sub(b, a), Spyro2TerrainWriter.Sub(c, a));
            float l = MathF.Sqrt(Spyro2TerrainWriter.Dot(n, n));
            if (l == 0 || MathF.Abs(n.Z) / l < 0.9f) continue;
            var m = new Vector3f((a.X + b.X + c.X) / 3, (a.Y + b.Y + c.Y) / 3, (a.Z + b.Z + c.Z) / 3);
            var key = ((int)(m.X / 96), (int)(m.Y / 96));
            if (!probes.TryGetValue(key, out var have) || m.Z > have.Z) probes[key] = m;
        }
        File.WriteAllLines(Path.ChangeExtension(outEdits, ".probes.txt"), probes.Values.Select(p => $"{p.X:0} {p.Y:0} {p.Z:0}"));
        Console.WriteLine($"  {probes.Count} probe points written");
        // Where each scene texture is used (count, middle, height range): to look at it in the emulator.
        File.WriteAllLines(Path.ChangeExtension(outEdits, ".materials.txt"), scene.Surfaces.Where(x => x.Material is not null).GroupBy(x => $"{x.Material!.SourceWadEntry}:{x.Material.TextureId}")
            .OrderByDescending(g => g.Count()).Select(g => $"{g.Key} {g.Count()} {g.Average(x => x.Vertices.Average(v => v.X)):0} {g.Average(x => x.Vertices.Average(v => v.Y)):0} {g.Min(x => x.Vertices.Min(v => v.Z)):0}-{g.Max(x => x.Vertices.Max(v => v.Z)):0}"));
        if (scene.Ways is { Count: > 0 } ways)
            File.WriteAllLines(Path.ChangeExtension(outEdits, ".ways.txt"), ways.Select(w => string.Join(" ", w.Select(p => $"{p.X:0},{p.Y:0},{p.Z:0}"))));
        var edits = File.Exists(outEdits) && flags.Contains("--add") ? Spyro2Edits.Read(outEdits) : new Spyro2Edits();
        result.ApplyTo(edits.For(level));
        edits.Write(outEdits);
        var problems = Spyro2Export.Check(disc, edits, new Spyro2ExportOptions { AllowGemTotalChange = flags.Contains("--any-gems") });
        foreach (var p in problems) Console.WriteLine("PROBLEM: " + p);
        Console.WriteLine(problems.Count == 0 ? "COMPILE_OK" : "COMPILE_PROBLEMS");
        return problems.Count == 0 ? 0 : 1;
    }
}
