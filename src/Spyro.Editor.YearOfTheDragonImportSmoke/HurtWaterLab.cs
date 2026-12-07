using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Scene;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Lab: a Spyro the Dragon level put into a Year of the Dragon level's place as the app does it (New Level from
/// Spyro the Dragon): its fall height, notes and some of its deadly liquids with ground beside them (for the emulator);
/// with HURT_BIN set, the game built with it there (Create BIN's own export: the sinking death where the level needs it).
/// --hurt-yotd YOTD.bin USA.bin OVERLAY.json KEY LEVEL REPO</summary>
internal static class HurtWaterLab
{
    public static int Run(string yotd, string usa, string overlay, string key, string levelName, string repo)
    {
        var catalog = LevelCatalog.Load(repo);
        var def = catalog.FindByKey(key) ?? throw new InvalidDataException("No Spyro the Dragon level " + key);
        var level = YearOfTheDragonLevels.Find(levelName);
        bool off = Environment.GetEnvironmentVariable("HURT_WATER") == "off";
        var scene = Spyro2CrossoverScenes.FromSpyro1(GeometryOverlayLoader.LoadFirstCandidate(overlay), def.DisplayName, def.SourceWadEntry,
            liquids: off ? null : Spyro1Liquids.FromDisc(usa, def.SourceWadEntry, def.DisplayName), levelKey: def.Key);
        int doors = YearOfTheDragonAreas.Play(level) == YearOfTheDragonPlay.Homeworld ? YearOfTheDragonHomeworlds.Places(level) : YearOfTheDragonAreas.SubAreaCount(level);
        var made = BlankGround.WithPlaces(scene, doors);
        var disc = new YearOfTheDragonDisc(yotd);
        var r = YearOfTheDragonTerrainCompiler.Compile(disc, level, made.Scene, new YotdTerrainCompileOptions
        {
            MaterialColour = Spyro2CrossoverScenes.Spyro1Colours(catalog), Seed = 1, Name = $"Spyro the Dragon's {def.DisplayName}", Water = Spyro2WaterRule.Sink,
            Doorways = YearOfTheDragonSubDoorways.Places(level, made), KeepDeadly = !off,
        });
        Console.WriteLine($"{def.DisplayName} -> {level.Name}: {r.Report.Faces} faces, {r.Report.Triangles} triangles, lifted {r.Report.Lifted}, turns {r.Report.Turns}, start {r.Start.X:0},{r.Start.Y:0},{r.Start.Z:0}; fall height {(r.Ground.FallHeight is int f ? (f / 16f).ToString("0.#") : "own " + YearOfTheDragonTerrainCompiler.FallHeight(disc.Executable(), level).ToString("0.#"))}");
        foreach (var n in r.Report.Notes) Console.WriteLine("  note: " + n);
        foreach (var (wet, shore) in r.Report.HoleSpots) Console.WriteLine($"SPOT shore {shore.X:0},{shore.Y:0},{shore.Z:0} wet {wet.X:0},{wet.Y:0},{wet.Z:0} dist {MathF.Sqrt((shore.X - r.Start.X) * (shore.X - r.Start.X) + (shore.Y - r.Start.Y) * (shore.Y - r.Start.Y)):0}");
        // Deadly sinking ground with flat plain floor beside it (where to walk in, for the emulator).
        var kinds = r.Ground.Kinds?.Select(k => k).ToList();
        var col = Spyro2Collision.Read(r.Ground.Collision, 0, level.Name);
        var own = YearOfTheDragonTerrainCompiler.Terrain(level, YearOfTheDragonLevels.ReadEntry(disc, level)).Kinds.Select(k => (int[])[k.Type, .. k.Parameters]).ToList();
        var all = kinds ?? own;
        Console.WriteLine($"kinds {string.Join(" ", all.Select(k => string.Join(",", k)))}{(kinds is null ? " (own)" : " (brought)")}");
        var dry = new List<Spyro.Editor.Core.Primitives.Vector3f>(); var wet2 = new List<Spyro.Editor.Core.Primitives.Vector3f>();
        for (int i = 0; i < col.Count; i++)
        {
            var (a, b, c, w) = col.Triangle(i);
            var n = Spyro2TerrainWriter.Cross(Spyro2TerrainWriter.Sub(b, a), Spyro2TerrainWriter.Sub(c, a));
            float l = MathF.Sqrt(Spyro2TerrainWriter.Dot(n, n));
            if (l == 0 || MathF.Abs(n.Z) / l < 0.95f) continue;
            var m = new Spyro.Editor.Core.Primitives.Vector3f((a.X + b.X + c.X) / 3, (a.Y + b.Y + c.Y) / 3, (a.Z + b.Z + c.Z) / 3);
            int kb = col.KindByte(i), k = kb & 0x3F;
            if (kb != Spyro2Collision.NoKind && k < all.Count && all[k] is [0, not 0, ..]) wet2.Add(m); else if (kb == Spyro2Collision.NoKind && !w) dry.Add(m);
        }
        int shown = 0;
        foreach (var m in wet2.Where((_, k) => k % Math.Max(1, wet2.Count / 40) == 0))
        {
            var near = dry.Where(q => MathF.Abs(q.Z - m.Z) < 48 && MathF.Abs(q.X - m.X) < 200 && MathF.Abs(q.Y - m.Y) < 200).OrderBy(q => (q.X - m.X) * (q.X - m.X) + (q.Y - m.Y) * (q.Y - m.Y)).Cast<Spyro.Editor.Core.Primitives.Vector3f?>().FirstOrDefault();
            if (near is { } s && shown++ < 16) Console.WriteLine($"SINK shore {s.X:0},{s.Y:0},{s.Z:0} wet {m.X:0},{m.Y:0},{m.Z:0} dist {MathF.Sqrt((s.X - r.Start.X) * (s.X - r.Start.X) + (s.Y - r.Start.Y) * (s.Y - r.Start.Y)):0}");
        }
        Console.WriteLine($"deadly sinking ground: {wet2.Count} flat triangles");
        if (Environment.GetEnvironmentVariable("HURT_BIN") is { Length: > 0 } bin)
        {
            var edits = new YotdEdits();
            r.ApplyTo(edits.For(new YearOfTheDragonArea(level, 0)));
            var built = YearOfTheDragonExport.Build(yotd, edits, bin);
            Console.WriteLine($"built {built.BinPath}");
        }
        return 0;
    }
}

/// <summary>Lab: --drown-levels SPYRO2.bin YOTD.bin: for every level of both games, whether it sinks Spyro with its own
/// code, whether the editor's sinking program goes into its code as released (the hooks where it expects them; Spyro 2
/// in the padding or a sector more), and whether it carries Spyro's sinking piece.</summary>
internal static class DrownLevelsLab
{
    public static int Run(string spyro2, string yotd)
    {
        var s2 = new Spyro2Disc(spyro2);
        byte[] marsh = Spyro2Levels.ReadEntry(s2, Spyro2Levels.All[Spyro2SinkDeath.PieceSource]);
        foreach (var level in Spyro2Levels.All)
        {
            byte[] release = Spyro2Levels.ReadOverlay(s2, level), entry = Spyro2Levels.ReadEntry(s2, level);
            bool piece = Spyro2SinkDeath.WithSinkPiece(entry, marsh, level.Name) is null;
            string code;
            if (!Spyro2SinkDeath.Supported(level.Index)) code = "own sinking";
            else
            {
                try { byte[] o = Spyro2SinkDeath.AddToOverlay(release, release, level, false); code = o.Length == release.Length ? "program in its padding" : $"program in {o.Length - release.Length} bytes more"; }
                catch (Exception e) { code = "REFUSED: " + e.Message; }
            }
            Console.WriteLine($"S2 {level.Index,2} {level.Name,-18} {code}; piece 30 {(piece ? "carried" : "brought")}");
        }
        var y = new YearOfTheDragonDisc(yotd);
        byte[] ridge = YearOfTheDragonLevels.ReadEntry(y, YearOfTheDragonLevels.All[YearOfTheDragonSinkDeath.PieceSource]);
        foreach (var level in YearOfTheDragonLevels.All)
        {
            byte[] release = y.WadEntry(level.WadEntry + 1), entry = YearOfTheDragonLevels.ReadEntry(y, level);
            string code;
            if (YearOfTheDragonSinkDeath.Native(release, entry, level)) code = "own sinking";
            else
            {
                try { byte[] o = YearOfTheDragonSinkDeath.AddToOverlay(release, level.Name, false); code = $"program in {o.Length - release.Length} bytes more"; }
                catch (Exception e) { code = "REFUSED: " + e.Message; }
            }
            string piece;
            try { piece = YearOfTheDragonSinkDeath.Carries(entry, level.Name) ? "carried" : YearOfTheDragonSinkDeath.WithSinkPiece(entry, ridge, level.Name) is null ? "NOT BROUGHT" : "brought"; }
            catch (Exception e) { piece = "UNREAD: " + e.Message; }
            Console.WriteLine($"Y3 {level.Index,2} {level.Name,-22} {code}; piece 30 {piece}");
        }
        return 0;
    }
}

/// <summary>Lab: --hurt-measure USA.bin CACHE REPO OUT.tsv: every Spyro the Dragon level's liquid faces by kind and what
/// they become in each kind of Spyro 2 / Year of the Dragon level, before (2026-11-28: the kinds never read, every face
/// plain ground) and now (deadly sinking ground where the level has it or sinks Spyro, else a hole Spyro falls into, or
/// plain ground where other ground lies under it).</summary>
internal static class HurtWaterMeasure
{
    public static int Run(string usa, string cache, string repo, string outPath)
    {
        var catalog = LevelCatalog.Load(repo);
        var rows = new List<string> { "level\tfaces\tliquid faces\twater\tooze\tlava\tuncovered\tholes\tstay plain (other ground under)\told plain\tsafe water faces (no kind, water texture)" };
        int allLiquid = 0, allHoles = 0, allCaught = 0;
        foreach (var def in catalog.Levels.Where(l => l.LevelId is >= 10 and <= 64))
        {
            string overlay = Path.Combine(cache, def.Key + "-runtime-scene-editor-overlay.json");
            if (!File.Exists(overlay)) continue;
            var liquids = Spyro1Liquids.FromDisc(usa, def.SourceWadEntry, def.DisplayName) ?? Spyro1Liquids.None;
            var scene = Spyro2CrossoverScenes.FromSpyro1(GeometryOverlayLoader.LoadFirstCandidate(overlay), def.DisplayName, def.SourceWadEntry, liquids: liquids, levelKey: def.Key);
            var old = Spyro2CrossoverScenes.FromSpyro1(GeometryOverlayLoader.LoadFirstCandidate(overlay), def.DisplayName, def.SourceWadEntry);
            var wet = scene.Surfaces.Where(f => f.Kind is { Type: 0 }).ToList();
            int uncovered = scene.CollisionFaces?.Count ?? 0;
            // The holes as a level with no deadly ground of its own makes them (Glimmer, Sunny Villa...).
            var notes = new List<string>();
            var faces = Spyro2TerrainCompiler.Faces(YearOfTheDragonTerrainCompiler.Move(scene, 0, 0, HurtWater.Lift(scene)), def.DisplayName, notes);
            var lifted = YearOfTheDragonTerrainCompiler.Move(scene, 0, 0, HurtWater.Lift(scene));
            var plan = HurtWater.Holes(faces, lifted.CollisionFaces, k => k is { Type: 0, Param1: not 0 } ? (Spyro2TerrainCompiler.Hole, false) : (Spyro2Collision.NoKind, false), def.DisplayName, notes);
            int caught = plan.Caught, holes = plan.Holes;
            int safe = scene.Surfaces.Count(f => f.Kind is null && f.Material is { } m && TextureNature.LiquidOf($"{def.Key}:{m.TextureId}") is SurfaceRole.Water);
            allLiquid += wet.Count + uncovered; allHoles += holes; allCaught += caught;
            rows.Add($"{def.DisplayName}\t{scene.Surfaces.Count}\t{wet.Count}\t{wet.Count(f => f.Kind!.Param2 == 0)}\t{wet.Count(f => f.Kind!.Param2 == 2)}\t{wet.Count(f => f.Kind!.Param2 == 1)}\t{uncovered}\t{holes}\t{caught}\t{wet.Count + uncovered} (100%)\t{safe}");
            Console.WriteLine(rows[^1]);
            if (old.Surfaces.Any(f => f.Kind != null)) throw new InvalidOperationException("old scene carried kinds");
        }
        rows.Add($"ALL\t\t{allLiquid}\t\t\t\t\t{allHoles}\t{allCaught}\t{allLiquid} (100%)\t");
        File.WriteAllLines(outPath, rows);
        Console.WriteLine($"liquid faces {allLiquid}: holes {allHoles}, stay plain {allCaught} ({100.0 * allCaught / Math.Max(1, allLiquid):0.0}%); before: all {allLiquid} plain");
        return 0;
    }
}
