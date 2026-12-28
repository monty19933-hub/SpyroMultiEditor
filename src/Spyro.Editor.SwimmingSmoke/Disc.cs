using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Universal;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Disc-backed modes (the user's Year of the Dragon disc and the original Spyro the Dragon disc).</summary>
static class Disc
{
    public static void Survey(string yotd)
    {
        var disc = new YearOfTheDragonDisc(yotd);
        foreach (var level in YearOfTheDragonLevels.Read(disc))
        {
            var d = YearOfTheDragonLevelData.Read(disc, level);
            var water = d.Collision.Where(t => t.Water).ToList();
            double area = water.Sum(t => Math.Abs((t.B.X - t.A.X) * (t.C.Y - t.A.Y) - (t.B.Y - t.A.Y) * (t.C.X - t.A.X)) / 2);
            var heights = water.GroupBy(t => (int)MathF.Round(t.A.Z)).OrderByDescending(g => g.Count()).Take(3).Select(g => $"{g.Key}:{g.Count()}");
            HashSet<(int, int, int)> corners = [];
            foreach (var t in water) foreach (var v in new[] { t.A, t.B, t.C }) for (int dz = -1; dz <= 1; dz++) corners.Add(((int)v.X, (int)v.Y, (int)v.Z + dz));
            var (pieces, _, _, _, _) = YearOfTheDragonLevelImport.Pieces(d.Sectors);
            int faces = pieces.Count(p => p.Points.All(q => corners.Contains(((int)q.X, (int)q.Y, (int)q.Z))));
            Console.WriteLine($"{level.Index,2} {level.Name,-24} {level.Kind,-9} water triangles {water.Count,5} area {area,12:N0} faces on them {faces,4} heights {string.Join(" ", heights)}");
        }
    }

    /// <summary>--depths YOTD.bin USA.bin workspace target level...: imports each level for the target and reports its swim
    /// water: faces, and how deep the water is under them (the first solid face below), for picking test places.</summary>
    public static async Task<int> Depths(string yotd, string usa, string workspace, string targetKey, string[] levels)
    {
        var catalog = LevelCatalog.Load(workspace);
        var target = catalog.FindByKey(targetKey) ?? throw new ArgumentException("Unknown target " + targetKey);
        int prefix = new UniversalLevelData(UniversalDiscImage.Read(usa).EntryBytes(target.SourceWadEntry)).Scene().RowCount;
        var binding = new SceneTargetBinding(target.Key, target.LevelId, target.SourceWadEntry, target.SourceWadEntry - 1, UniversalSourceLibrary.OriginalUsaSha256, prefix);
        string folder = Path.Combine(Path.GetTempPath(), "swim-depths-" + Guid.NewGuid().ToString("N"));
        try
        {
            foreach (string name in levels)
            {
                try
                {
                    var r = await YearOfTheDragonLevelImport.ImportAsync(yotd, YearOfTheDragonLevels.Find(name), usa, catalog, binding, new() { PictureFolder = folder });
                    var s = r.Scene;
                    var solid = s.Surfaces.Where(f => f.Kind == null).SelectMany(Tris).ToList();
                    var deep = s.Surfaces.Where(f => f.Kind == AuthoredSurfaceKind.SwimWater).Select(f =>
                    {
                        float x = f.Vertices.Average(v => v.X), y = f.Vertices.Average(v => v.Y), z = f.Vertices.Average(v => v.Z);
                        var below = solid.Select(t => Height(t, x, y)).Where(h => h is float hh && hh < z - 1).Select(h => h!.Value).ToList();
                        return (Depth: below.Count > 0 ? z - below.Max() : float.PositiveInfinity, X: x, Y: y, Z: z);
                    }).OrderByDescending(d => float.IsInfinity(d.Depth) ? -1 : d.Depth).ToList();
                    Console.WriteLine($"{name}: {deep.Count} swim faces; start ({s.Spawn.X:0},{s.Spawn.Y:0},{s.Spawn.Z:0}); deepest: " +
                        string.Join("; ", deep.Take(6).Select(d => $"{d.Depth:0} at ({d.X:0},{d.Y:0},{d.Z:0})")) +
                        $"; deeper than 60: {deep.Count(d => d.Depth >= 60 && !float.IsInfinity(d.Depth))}, no bottom: {deep.Count(d => float.IsInfinity(d.Depth))}");
                }
                catch (YearOfTheDragonImportException e) { Console.WriteLine($"{name}: REFUSED {e.Message}"); }
            }
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
        return 0;
    }

    private static IEnumerable<(Vector3f A, Vector3f B, Vector3f C)> Tris(AuthoredSurface s) =>
        s.Vertices.Length == 4 ? [(s.Vertices[0], s.Vertices[1], s.Vertices[2]), (s.Vertices[0], s.Vertices[2], s.Vertices[3])] : [(s.Vertices[0], s.Vertices[1], s.Vertices[2])];

    private static float? Height((Vector3f A, Vector3f B, Vector3f C) t, float x, float y)
    {
        var (a, b, c) = t;
        float det = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
        if (MathF.Abs(det) < 1e-6f) return null;
        float l1 = ((b.X - x) * (c.Y - y) - (b.Y - y) * (c.X - x)) / det, l2 = ((c.X - x) * (a.Y - y) - (c.Y - y) * (a.X - x)) / det, l3 = 1 - l1 - l2;
        if (l1 < -1e-4f || l2 < -1e-4f || l3 < -1e-4f) return null;
        return l1 * a.Z + l2 * b.Z + l3 * c.Z;
    }

    /// <summary>--build-scene scene.json USA.bin workspace out.bin (manual, emulator tests): a saved scene (a level brought
    /// from Spyro 2 or Year of the Dragon, or a random level) made into a game in its target's place; New Game starts there.</summary>
    public static async Task<int> BuildScene(string scenePath, string usa, string workspace, string output)
    {
        var catalog = LevelCatalog.Load(workspace);
        var scene = SceneDocument.Read(scenePath);
        int start = scene.TargetBinding?.LevelId ?? throw new ArgumentException("the scene has no level's place");
        output = Path.GetFullPath(output);
        string work = Path.Combine(Path.GetDirectoryName(output)!, Path.GetFileNameWithoutExtension(output) + "-work");
        Directory.CreateDirectory(work);
        Console.WriteLine($"{scene.Name}: swim water faces {scene.Surfaces.Count(s => s.Kind == AuthoredSurfaceKind.SwimWater)}; swimming {(NativeSwimming.Applies(scene) ? "on" : "off")}; start ({scene.Spawn.X:0},{scene.Spawn.Y:0},{scene.Spawn.Z:0})");
        // SWIM_GEMS=<level>:<row>: that object (a gem) on each of a random level's places under water (its lake beds), as
        // Random objects puts its treasure there.
        List<UniversalMobyPlacement> placed = [];
        if (Environment.GetEnvironmentVariable("SWIM_GEMS") is { Length: > 0 } gem && gem.Split(':') is [var level, var row])
            foreach (var spot in (scene.Design ?? []).Where(d => d.Kind == "underwater"))
            {
                float z = spot.At.Z + NativeSwimming.TreasureOverBed;
                placed.Add(new UniversalMobyPlacement(level, int.Parse(row), (int)(spot.At.X * 16), (int)(spot.At.Y * 16), (int)(z * 16)));
                Console.WriteLine($"gem under water at {spot.At.X:0},{spot.At.Y:0},{z:0} (bed {spot.At.Z:0})");
            }
        // SWIM_CLEAR=0: the water drawn solid, as before clear water (the before pictures).
        NativeSwimming.ClearOff = Environment.GetEnvironmentVariable("SWIM_CLEAR") == "0";
        // SWIM_LOOK=<Spyro 2 disc>: with Spyro's look = Spyro 2's Spyro (his swims where the level swims).
        // SWIM_HUNTER=<Year of the Dragon disc>: playing as Hunter (his swims). SWIM_RIPTO=<Spyro 2 disc>: as Ripto.
        using var look = Environment.GetEnvironmentVariable("SWIM_LOOK") is { Length: > 0 } spyro2 ? NativeSpyroLook.Use(Spyro.Editor.Core.Persistence.SpyroLook.Spyro2, spyro2)
            : Environment.GetEnvironmentVariable("SWIM_HUNTER") is { Length: > 0 } yotd ? NativeSpyroLook.UseHunter(yotd)
            : Environment.GetEnvironmentVariable("SWIM_RIPTO") is { Length: > 0 } rage ? NativeSpyroLook.UseRipto(rage) : null;
        // SWIM_8MB=1: made for the emulator's 8 MB of memory.
        using var room = GameRam.Use(Environment.GetEnvironmentVariable("SWIM_8MB") == "1" ? GameMemoryMode.Emulator8MB : GameMemoryMode.PlayStation2MB);
        // SWIM_S2=<Spyro 2 disc>: Spyro 2's swims on Spyro's own body (as Create BIN with the Spyro 2 disc chosen).
        using var swims = NativeSwimAnimations.Use(Environment.GetEnvironmentVariable("SWIM_S2"));
        // SWIM_GEM_AT=<level>:<row>@x,y,z;x,y,z: that object at those places (editor units; a level without design spots).
        if (Environment.GetEnvironmentVariable("SWIM_GEM_AT") is { Length: > 0 } at && at.Split('@') is [var gemOf, var spots] && gemOf.Split(':') is [var gemLevel, var gemRow])
            foreach (var spot in spots.Split(';'))
                if (spot.Split(',').Select(float.Parse).ToArray() is [var gx, var gy, var gz])
                {
                    placed.Add(new UniversalMobyPlacement(gemLevel, int.Parse(gemRow), (int)(gx * 16), (int)(gy * 16), (int)(gz * 16)));
                    Console.WriteLine($"gem at {gx:0},{gy:0},{gz:0}");
                }
        string hash = await NativeAuthoredProjectExporter.ExportAsync(new UniversalSourceLibrary(usa, catalog), catalog, [new(scene, placed)], null, output, work, start);
        Console.WriteLine($"wrote {output} sha256 {hash}");
        if (look != null) Console.WriteLine($"look: {string.Join("; ", NativeSpyroLook.CurrentPlans.Select(p => $"{p.Level} {p.Plan}"))} {string.Join("; ", NativeSpyroLook.CurrentReasons)}");
        Console.WriteLine($"swims: {string.Join("; ", NativeSwimAnimations.CurrentInstalls.Select(i => $"{i.Level} {i.Plan} {i.Bytes:N0} bytes"))}" +
            (NativeSwimAnimations.CurrentLevelsWithout.Count > 0 ? $" without room: {string.Join(", ", NativeSwimAnimations.CurrentLevelsWithout)}" : ""));
        // The swim controller's data (its mode word) in the game's memory, for the emulator scripts.
        var image = UniversalDiscImage.Read(output);
        var target = catalog.Levels.First(l => l.LevelId == start);
        if (NativeSwimming.InstalledController(image.Exe.ToArray(), start, image.EntryBytes(target.SourceWadEntry - 1)) is { } swim)
            Console.WriteLine($"controller data {swim.Mode:X8}");
        else Console.WriteLine("controller not found");
        var bound = UniversalExeBindings.Read(image.Exe.ToArray(), start);
        Console.WriteLine($"bindings: update {bound[UniversalExeBindings.UpdateGlobal].Value:X8} particles {(bound.TryGetValue(UniversalExeBindings.ParticleUpdateGlobal, out var pu) ? pu.Value.ToString("X8") : "none")}");
        return 0;
    }

    public static async Task<int> Build(string yotd, string usa, string workspace, string levelName, string targetKey, string output, bool off)
    {
        var catalog = LevelCatalog.Load(workspace);
        var level = YearOfTheDragonLevels.Find(levelName);
        var target = catalog.FindByKey(targetKey) ?? throw new ArgumentException("Unknown target " + targetKey);
        int prefix = new UniversalLevelData(UniversalDiscImage.Read(usa).EntryBytes(target.SourceWadEntry)).Scene().RowCount;
        var binding = new SceneTargetBinding(target.Key, target.LevelId, target.SourceWadEntry, target.SourceWadEntry - 1, UniversalSourceLibrary.OriginalUsaSha256, prefix);
        output = Path.GetFullPath(output);
        string work = Path.Combine(Path.GetDirectoryName(output)!, Path.GetFileNameWithoutExtension(output) + "-work");
        Directory.CreateDirectory(work);
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var result = await YearOfTheDragonLevelImport.ImportAsync(yotd, level, usa, catalog, binding,
            new() { PictureFolder = Path.Combine(work, YearOfTheDragonLevelImport.Slug(level.Name)) }, new Progress<string>(m => Console.WriteLine($"[{watch.Elapsed.TotalSeconds,5:0.0}s] {m}")));
        foreach (string line in result.Report.Lines()) Console.WriteLine("  " + line);
        var scene = result.Scene;
        if (off) scene = scene with { SourceGame = null };
        int swim = scene.Surfaces.Count(s => s.Kind == AuthoredSurfaceKind.SwimWater);
        Console.WriteLine($"swim water faces {swim}; swimming {(NativeSwimming.Applies(scene) ? "on" : "off")}; start ({scene.Spawn.X:0},{scene.Spawn.Y:0},{scene.Spawn.Z:0}) heading {scene.Heading}");
        File.WriteAllBytes(Path.Combine(work, target.Key + ".scene.json"), scene.Serialize());
        var prepared = NativeSwimming.Prepare(scene);
        foreach (var f in prepared.CollisionFaces ?? []) if (f.Kind == AuthoredSurfaceKind.SwimWater) { Console.WriteLine($"first swim floor at z {f.Vertices[0].Z:0} ({f.Vertices[0].X:0},{f.Vertices[0].Y:0})"); break; }
        var donors = new UniversalSourceLibrary(usa, catalog);
        string hash = await NativeAuthoredProjectExporter.ExportAsync(donors, catalog, [new(scene, [])], null, output, work, target.LevelId);
        Console.WriteLine($"wrote {output} sha256 {hash} in {watch.Elapsed.TotalSeconds:0}s");
        Console.WriteLine("SWIM_BUILD_OK");
        return 0;
    }
}
