using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Universal;

if (args.Length == 5 && args[0] == "--export-scene")
{
    // --export-scene <scene.json> <disc> <repo> <out.bin>: a level already laid out (its place in the scene), built again as it is.
    var scene = SceneDocument.Read(args[1]);
    // (A homeworld with its balloonist, as --export-random stands him.)
    var levels = LevelCatalog.Load(args[3]);
    var ballooned = scene.Portals is { Count: > 0 } && scene.TargetBinding is { } home ? Balloonist(scene, args[2], levels, levels.FindByKey(home.LevelKey)!) : null;
    await Export(scene, args[2], levels, Path.GetFullPath(args[4]), scene.TargetBinding?.LevelId ?? 65, ballooned);
    return 0;
}
if (args.Length >= 7 && args[0] == "--places-maps") return PlacesLab.Maps(args);
if (args.Length >= 2 && args[0] == "--places-traps") return PlacesLab.Traps(args);
if (args.Length >= 4 && args[0] is "--water-built" or "--water-built-y3") return PlacesLab.WaterBuilt(args);
if (args.Length == 8 && args[0] == "--water-made") return PlacesLab.WaterMade(args);
if (args.Length >= 9 && args[0] == "--doorways") return PlacesLab.Doorways(args);
if (args.Length >= 6 && args[0] == "--layout") return PlacesLab.Layout(args);
if (args.Length >= 9 && args[0] == "--returns") return PlacesLab.Returns(args);
if (args.Length == 3 && args[0] == "--doors-behind") return PlacesLab.DoorsBehind(args);
if (args.Length >= 2 && args[0] == "--rim-walls") return RimLab.Run(args);
if (args.Length >= 11 && args[0] == "--places-level") return PlacesLab.Level(args);
if (args.Length >= 7 && args[0] == "--places-keep") return PlacesLab.Keep(args);
if (args.Length >= 7 && args[0] == "--places-falls") return PlacesLab.FallsOf(args);
if (args.Length >= 7 && args[0] == "--places-deals") return PlacesLab.Deals(args);
if (args.Length == 2 && args[0] == "--places-facing") return PlacesLab.Facing(args[1]);
if (args.Length is 3 or 4 or 5 && args[0] == "--places-game") return PlacesLab.Game(args);
if (args.Length >= 7 && args[0] == "--places-try") return PlacesLab.Try(args);
if (args.Length >= 7 && args[0] == "--places-audit") return PlacesLab.Audit(args);
if (args.Length >= 7 && args[0] == "--places-pieces") return PlacesLab.Pieces(args);
if (args.Length >= 8 && args[0] == "--places-faces") return PlacesLab.Faces(args);
if (args.Length >= 8 && args[0] == "--places-rim") return PlacesLab.Rim(args);
if (args.Length >= 8 && args[0] == "--places-holes") return PlacesLab.CutHoles(args);
if (args.Length >= 7 && args[0] == "--places-score") return PlacesLab.Score(args);
if (args.Length >= 8 && args[0] == "--places-review") return PlacesLab.Review(args);
if (args.Length >= 7 && args[0] == "--places-cards") return PlacesLab.Cards(args);
if (args.Length >= 7 && args[0] == "--places-vram") return await PlacesLab.Vram(args);
if (args.Length >= 7 && args[0] == "--places-find") return PlacesLab.Find(args);
if (args.Length == 2 && args[0] == "--opening-routes") return OpeningCases.Sample(LevelCatalog.Load(args[1]));
if (args.Length == 1 && args[0] == "--campaign-looks")
{
    int failures = 0;
    CampaignLookCases.Run(RandomLevelCases.Looks() ?? throw new InvalidOperationException("Set RANDOM_LOOK_CACHE to the project editor-cache."),
        (ok, text) => { Console.WriteLine((ok ? "OK " : "FAIL ") + text); if (!ok) failures++; }, 100);
    return failures == 0 ? 0 : 1;
}

if (args.Length == 2 && args[0] == "--grounding-cases")
{
    // Objects always stand on the floor (GroundingCases; also in the default run).
    int count = 0, failed = 0;
    GroundingCases.Run(LevelCatalog.Load(args[1]), (ok, what) => { count++; if (!ok) { failed++; Console.WriteLine("FAIL " + what); } });
    Console.WriteLine(failed == 0 ? $"GROUNDING_CASES_OK checks={count}" : $"GROUNDING_CASES_FAILED failures={failed} checks={count}");
    return failed == 0 ? 0 : 1;
}
if (args.Length == 1 && args[0] == "--lit-apart-cases")
{
    // --lit-apart-cases: a look's colours are the level's daylight (LitApartCases, 2026-12-10; no disc, no catalog).
    int count = 0, failed = 0;
    LitApartCases.Run((ok, what) => { count++; if (!ok) failed++; Console.WriteLine((ok ? "ok   " : "FAIL ") + what); });
    Console.WriteLine(failed == 0 ? $"LIT_APART_CASES_OK checks={count}" : $"LIT_APART_CASES_FAILED failures={failed} checks={count}");
    return failed == 0 ? 0 : 1;
}
// --paint-study <repo> <out folder> <level> ...: how random levels are painted and lit beside the games' own (PaintLab).
if (args.Length >= 4 && args[0] == "--paint-bands") return PaintLab.WriteBands(args[1], args[2], args[3..]);
// --pits <level.scene.json>...: ground Spyro can get to and never leave (PitLab). --dump writes such a file with RANDOM_SCENE.
if (args.Length >= 2 && args[0] == "--pits") return Spyro.Editor.RandomLevelSmoke.PitLab.Run(args[1..]);
// --distant <out folder> <level.scene.json>...: a level's distant copy made part by part and together (DistantLab).
if (args.Length >= 3 && args[0] == "--distant") return Spyro.Editor.RandomLevelSmoke.DistantLab.Run(args[1..]);
if (args.Length >= 4 && args[0] == "--paint-study")
{
    PaintLab.ExportS1 = async (made, file) =>
    {
        string disc = Environment.GetEnvironmentVariable("PAINT_S1")!;
        var catalog = LevelCatalog.Load(args[1]);
        foreach (var p in made.Pictures) await TerrainTexturePngWriter.WriteRgbaAsync(p.Path, 64, 64, p.Pixels);
        var target = catalog.FindByKey("stonehill")!;
        int prefix = new UniversalLevelData(UniversalDiscImage.Read(disc).EntryBytes(target.SourceWadEntry)).Scene().RowCount;
        await Export(made.Scene with { TargetBinding = new(target.Key, target.LevelId, target.SourceWadEntry, target.SourceWadEntry - 1, UniversalSourceLibrary.OriginalUsaSha256, prefix) }, disc, catalog, file, target.LevelId);
    };
    return PaintLab.Run(args[1], args[2], args[3..]);
}
if (args.Length == 2 && args[0] == "--paint-shades") return PaintLab.WriteShades(args[1]);
if (args.Length == 2 && args[0] == "--paint-liquids") return PaintLab.Liquids(args[1]);
if (args.Length == 2 && args[0] == "--paint-y3-room") return PaintLab.Room(args[1]);
if (args.Length is 5 or 6 or 7 && args[0] == "--fingerprint")
{
    // A level's fingerprint in a process of its own (the gate compares it with the one made in the gate's process).
    // A sixth argument names the look ("-": left to the seed); a seventh, a Spyro 2 level, makes it as the Spyro 2 tab's
    // Random Level Here makes it for that level (not compiled for Spyro the Dragon).
    var catalog = LevelCatalog.Load(args[4]);
    bool spyro2 = args.Length == 7;
    var r = Spyro.Editor.Core.Generation.RandomLevelGenerator.Generate(new Spyro.Editor.Core.Generation.RandomLevelOptions
    {
        Seed = long.Parse(args[1]), Style = Enum.Parse<Spyro.Editor.Core.Generation.LevelStyle>(args[2]), Size = Enum.Parse<Spyro.Editor.Core.Generation.LevelSize>(args[3]),
        Theme = args.Length >= 6 && args[5] != "-" ? args[5] : null,
        ForGame = spyro2 ? Spyro.Editor.Core.Generation.SceneryGame.Spyro2 : Spyro.Editor.Core.Generation.SceneryGame.SpyroTheDragon, HostLevel = spyro2 ? args[6] : null,
    }, catalog, compile: !spyro2, source: RandomLevelCases.LookSource(), scenery: RandomLevelCases.Scenery());
    Console.WriteLine("FINGERPRINT " + r.Scene.Fingerprint());
    return 0;
}
if (args.Length >= 6 && args[0] == "--dump")
{
    // --dump <seed> <style> <size> <repo> <out.json> [theme]: the level's faces for the study renderer (no disc).
    var catalog = LevelCatalog.Load(args[4]);
    var options = new Spyro.Editor.Core.Generation.RandomLevelOptions
    {
        Seed = long.Parse(args[1]), Style = args[2] == "-" ? null : Enum.Parse<Spyro.Editor.Core.Generation.LevelStyle>(args[2]),
        Size = Enum.Parse<Spyro.Editor.Core.Generation.LevelSize>(args[3]), Theme = args.Length > 6 && args[6] != "-" ? args[6] : null,
        // RANDOM_DOORWAYS=n: a homeworld with n doorways (built as a new world's, to be looked at); RANDOM_DIFFICULTY.
        Doorways = int.TryParse(Environment.GetEnvironmentVariable("RANDOM_DOORWAYS"), out int doors) ? doors : 0,
        Difficulty = Enum.TryParse<Spyro.Editor.Core.Generation.LevelDifficulty>(Environment.GetEnvironmentVariable("RANDOM_DIFFICULTY"), out var hard) ? hard : Spyro.Editor.Core.Generation.LevelDifficulty.Medium,
        // RANDOM_LAYOUT: journey, loop, hub, arena, climb, gorge or web (unset: the seed's own).
        Layout = Environment.GetEnvironmentVariable("RANDOM_LAYOUT") is { Length: > 0 } layout ? layout : null,
        Houses = Environment.GetEnvironmentVariable("RANDOM_BUILT") == "1" ? true : null, Walls = Environment.GetEnvironmentVariable("RANDOM_BUILT") == "1" ? true : null,
        Rivers = Environment.GetEnvironmentVariable("RANDOM_BUILT") == "1" ? true : null,
        Liquid = Enum.TryParse<Spyro.Editor.Core.Generation.SurfaceRole>(Environment.GetEnvironmentVariable("RANDOM_LIQUID"), out var liquid) ? liquid : null,
        // RANDOM_SWIM=1: lakes to swim in.
        Swimming = Environment.GetEnvironmentVariable("RANDOM_SWIM") == "1",
    };
    // RANDOM_CUT=<name> (study only, with SPYRO_RANDOM_CUTS=1): of the cuts, only the one of that name can be chosen.
    if (Environment.GetEnvironmentVariable("RANDOM_CUT") is { Length: > 0 } onlyCut)
        for (int k = 0; k < Spyro.Editor.Core.Generation.LevelCuts.Table.Length; k++)
            if (Spyro.Editor.Core.Generation.LevelCuts.Table[k].Name != onlyCut)
                Spyro.Editor.Core.Generation.LevelCuts.Table[k] = Spyro.Editor.Core.Generation.LevelCuts.Table[k] with { Level = "-" };
    var watch = System.Diagnostics.Stopwatch.StartNew();
    var source = RandomLevelCases.LookSource();
    options = options with { SceneryFrom = RandomLevelCases.SceneryFromEnvironment() };
    options = RandomLevelCases.TextureAndPathChoices(options);
    // RANDOM_DISC=<original disc>: texture slots for Spyro 2's pictures (the dump writes no pictures).
    Spyro.Editor.Core.Generation.PictureCarriers? dumpCarriers = Environment.GetEnvironmentVariable("RANDOM_DISC") is { Length: > 0 } dumpDisc
        ? new([.. Spyro.Editor.Core.Crash.CrashLevelPictures.Carriers(new UniversalSourceLibrary(dumpDisc, catalog), catalog, catalog.Levels.Select(l => l.Key), dumpDisc).Select(c => (c.Wad, c.Id))], Path.Combine(Path.GetTempPath(), "random-dump-pictures"))
        : null;
    // RANDOM_LOOKS / RANDOM_YOTD_LOOKS / RANDOM_LOOK_CACHE and RANDOM_LOOK_GAMES: the other games' looks, as --export-random takes them.
    options = options with { Looks = RandomLevelCases.LookGamesFromEnvironment() };
    // NATURAL_RULE=off: the level as it was made before 2026-11-24 (TextureNature.RuleOff: hills in the walls' stonework).
    Spyro.Editor.Core.Generation.TextureNature.RuleOff = Environment.GetEnvironmentVariable("NATURAL_RULE") == "off";
    // LIQUID_RULE=off: as test build 21 made it (TextureNature.LiquidRuleOff: liquids whatever their look's measure gave them).
    Spyro.Editor.Core.Generation.TextureNature.LiquidRuleOff = Environment.GetEnvironmentVariable("LIQUID_RULE") == "off";
    var r = Spyro.Editor.Core.Generation.RandomLevelGenerator.Generate(options, catalog, dumpCarriers, compile: Environment.GetEnvironmentVariable("RANDOM_NO_COMPILE") != "1", source: source, scenery: RandomLevelCases.Scenery(), looks: RandomLevelCases.Looks());
    Console.WriteLine($"{watch.ElapsedMilliseconds} ms: {r.Report.Summary}");
    // RANDOM_SCENE=<file>: the level itself too, as a project keeps it.
    if (Environment.GetEnvironmentVariable("RANDOM_SCENE") is { Length: > 0 } scenePath) await r.Scene.SaveAsync(scenePath);
    Console.WriteLine("draw: " + r.Report.DrawPlan);
    foreach (var note in r.Report.Notes) Console.WriteLine("note: " + note);
    Console.WriteLine($"scenery: real {string.Join(", ", r.Report.RealScenery.Select(x => $"{x.Key}={x.Value}"))}; made {string.Join(", ", r.Report.MadeScenery.Select(x => $"{x.Key}={x.Value}"))}; why {string.Join(", ", r.Report.MadeWhy.Select(x => $"{x.Key}={x.Value}"))}");
    // RANDOM_DISC and RANDOM_VRAM=1: whether its textures fit the built level's texture memory (as the editor checks).
    if (Environment.GetEnvironmentVariable("RANDOM_DISC") is { Length: > 0 } vramDisc && Environment.GetEnvironmentVariable("RANDOM_VRAM") == "1")
        Console.WriteLine($"vram: {r.Materials.Count} textures: {await Spyro.Editor.Core.Generation.RandomLevelTextureCheck.CheckAsync(vramDisc, catalog, r.Materials, null) ?? "fit"}");
    if (Environment.GetEnvironmentVariable("SPYRO_RANDOM_LEVEL_DEBUG") == "lake")
        Console.WriteLine("lake misses: " + string.Join(", ", Spyro.Editor.Core.Generation.SpyroPlanner.LakeMisses.OrderBy(p => p.Key).Select(p => $"{p.Key}={p.Value}")));
    if (Environment.GetEnvironmentVariable("SPYRO_RANDOM_LEVEL_DEBUG") == "marsh")
        Console.WriteLine("marsh misses: " + string.Join(", ", Spyro.Editor.Core.Generation.SpyroPlanner.MarshMisses.OrderBy(p => p.Key).Select(p => $"{p.Key}={p.Value}")));
    var keyOf = catalog.Levels.GroupBy(l => l.SourceWadEntry).ToDictionary(g => g.Key, g => g.First().Key);
    if (r.Doorways.Count > 0)
    {
        var destinations = Enumerable.Range(71, Math.Min(4, r.Doorways.Count)).Select(id => new DoorwayDestination(id, "LEVEL " + (id - 70), false, null))
            .Concat(r.Doorways.Count > 4 ? [new DoorwayDestination(10, "Artisans", false, SceneDoorways.WayBackNote)] : []).ToArray();
        var (built, added, problems) = SceneDoorways.AddAll(r.Scene with { WorldLevelId = NewWorldDocument.Homeworld }, r.Doorways, destinations,
            Spyro.Editor.Core.Generation.LevelThemes.DoorwayShape(r.Report.Theme), r.DoorwayMaterial!);
        Console.WriteLine($"doorways: {string.Join(", ", built.Portals!.Select(d => $"{d.DestinationLevelId} {d.Shape} x{d.SizeScale:0.00}"))} {string.Join(" ", problems)}");
        Console.WriteLine($"doorway frames: {string.Join("; ", r.Doorways.Select(d => d.Arch ?? "made"))}");
        r = r with { Scene = built };
    }
    // Doorway frames are added after the level's own faces: the play-floor marks cover the level's own.
    var faces = r.Scene.Surfaces.Select((s, index) => new
    {
        w = index < r.PlayFloor.Count && r.PlayFloor[index] ? 1 : 0,
        r = index < r.Faces.Count ? r.Faces[index].Role.ToString() : "Doorway",
        u = index < r.Faces.Count && r.Faces[index].Wall ? 1 : 0,
        z = index < r.Faces.Count ? r.Faces[index].Zone : "doorway", g = index < r.Faces.Count ? r.Faces[index].Group : null,
        p = s.Vertices.Select(v => new[] { v.X, v.Y, v.Z }).ToArray(),
        c = (s.NearColors ?? []).Select(c => new[] { (int)c.R, c.G, c.B }).ToArray(),
        t = s.Material == null ? null : $"{keyOf.GetValueOrDefault(s.Material.SourceWadEntry, "?")}:{s.Material.TextureId}",
        k = s.Kind?.Type,
        // (The look's texture the face shows, "yotd:charmedridge:54", and its liquid wanted and shown.)
        x = index < r.FaceTextures.Count ? r.FaceTextures[index].Texture : null,
        lw = index < r.FaceLiquids.Count ? r.FaceLiquids[index].Wanted?.ToString() : null,
        ls = index < r.FaceLiquids.Count ? r.FaceLiquids[index].Shown?.ToString() : null,
    });
    // RANDOM_SCATTER=<treasure>: Random objects on it too (dragons, a thief, the way out, every kind of chest), for
    // study/objects2.py.
    var objects = new List<object>();
    if (int.TryParse(Environment.GetEnvironmentVariable("RANDOM_SCATTER"), out int treasure))
    {
        var plan = RandomLevelCases.Scatter(r.Scene, options.Seed, treasure, options.Difficulty, Environment.GetEnvironmentVariable("RANDOM_HIGH_GEMS") == "1");
        foreach (var gem in plan.HighGems) objects.Add(new { k = "gem" + gem.Value, p = new[] { gem.Position.X, gem.Position.Y, gem.Position.Z }, v = gem.Value });
        foreach (var item in plan.Items)
            objects.Add(new { k = RandomLevelCases.StudyKind(item.Kind), p = new[] { item.Position.X, item.Position.Y, item.Position.Z }, v = item.Reward });
        foreach (var gem in plan.Gems) objects.Add(new { k = "gem" + gem.Value, p = new[] { gem.Position.X, gem.Position.Y, gem.Position.Z }, v = gem.Value });
        Console.WriteLine($"objects: {string.Join(", ", plan.Items.GroupBy(i => i.Kind).Select(g => $"{g.Count()} {g.Key}"))}, {plan.Gems.Count} gems; treasure {plan.Treasure}. {string.Join(" ", plan.Notes)}");
    }
    await File.WriteAllTextAsync(args[5], System.Text.Json.JsonSerializer.Serialize(new
    {
        objects,
        name = r.Scene.Name, spawn = new[] { r.Scene.Spawn.X, r.Scene.Spawn.Y, r.Scene.Spawn.Z }, heading = r.Scene.Heading, shape = r.Shape,
        areas = r.Report.Areas, counts = r.Report.Counts, theme = r.Report.Theme, style = r.Report.Style.ToString(),
        gems = (r.Scene.GemSpots ?? []).Select(g => new[] { g.X, g.Y, g.Z }).ToArray(),
        design = (r.Scene.Design ?? []).Select(d => new { k = d.Kind, p = new[] { d.At.X, d.At.Y, d.At.Z }, t = new[] { d.Toward.X, d.Toward.Y }, r = d.Room }).ToArray(),
        links = r.Report.Links.Select(l => new { l.Kind, from = new[] { l.From.X, l.From.Y, l.From.Z }, to = new[] { l.To.X, l.To.Y, l.To.Z } }).ToArray(), faces,
    }));
    await TerrainTexturePngWriter.WriteRgbaAsync(Path.ChangeExtension(args[5], ".map.png"), r.MapWidth, r.MapHeight, r.Map);
    return 0;
}
if (args.Length >= 3 && args[0] == "--cuts")
{
    // --cuts <level> <out-folder>: every cut of a level (RANDOM_LOOK_CACHE) as faces for the study renderer, one file
    // each, with the cut's edge as a list of points (to curate the cut table).
    var look = RandomLevelCases.LookSource() ?? throw new InvalidOperationException("RANDOM_LOOK_CACHE");
    var terrain = look(args[1]) ?? throw new InvalidDataException(args[1]);
    Directory.CreateDirectory(args[2]);
    // A fourth argument (study only): a file of cuts to try in place of the table's,
    // [{"name": "the keep", "outline": [x, y, ...], "zlow": 1000, "zhigh": 4000, "swap": [22, 18], "fill": true}, ...].
    var cuts = Spyro.Editor.Core.Generation.LevelCuts.For(terrain, id => Spyro.Editor.Core.Generation.LevelDna.Static(args[1], id));
    if (args.Length > 3)
    {
        using var tried = System.Text.Json.JsonDocument.Parse(await File.ReadAllTextAsync(args[3]));
        cuts = [];
        foreach (var d in tried.RootElement.EnumerateArray())
        {
            var def = new Spyro.Editor.Core.Generation.CutDefinition(args[1], d.GetProperty("name").GetString()!, [.. d.GetProperty("outline").EnumerateArray().Select(v => v.GetDouble())],
                d.TryGetProperty("zlow", out var low) && low.ValueKind == System.Text.Json.JsonValueKind.Number ? low.GetDouble() : double.MinValue,
                d.TryGetProperty("zhigh", out var high) && high.ValueKind == System.Text.Json.JsonValueKind.Number ? high.GetDouble() : double.MaxValue,
                d.TryGetProperty("swap", out var swap) && swap.ValueKind == System.Text.Json.JsonValueKind.Array ? [.. swap.EnumerateArray().Select(v => v.GetInt32())] : null,
                d.TryGetProperty("fill", out var fill) && fill.ValueKind == System.Text.Json.JsonValueKind.True);
            if (Spyro.Editor.Core.Generation.LevelCuts.Extract(terrain, def, id => Spyro.Editor.Core.Generation.LevelDna.Static(args[1], id)) is { } made) cuts.Add(made);
            else Console.WriteLine($"{def.Name}: REFUSED");
        }
    }
    foreach (var cut in cuts)
    {
        var placed = new Spyro.Editor.Core.Generation.PlacedCut { Cut = cut, X = 4000, Y = 4000, Z = 1000 };
        var faces = placed.Faces().Select(f => new { w = 0, p = f.Corners.Select(v => new[] { v.X, v.Y, v.Z }).ToArray(), c = (f.Paint ?? []).Select(c => new[] { (int)c.R, c.G, c.B }).ToArray(), t = $"{args[1]}:{f.Texture}", k = (string?)null, f = f.FrontReversed ? 1 : 0, d = f.TwoSided ? 1 : 0 }).ToArray();
        string file = Path.Combine(args[2], cut.Name.Replace(' ', '-') + ".json");
        await File.WriteAllTextAsync(file, System.Text.Json.JsonSerializer.Serialize(new { objects = Array.Empty<object>(), faces, rim = placed.Rim.Select(v => new[] { v.X, v.Y, v.Z }).ToArray() }));
        Console.WriteLine($"{cut.Name}: {cut.Faces.Count} faces, radius {cut.Radius:0}, edge {cut.Rim.Length} points -> {file}");
    }
    return 0;
}
if (args.Length == 2 && args[0] == "--capture-probe")
{
    // --capture-probe <repo>: a random level as the editor saves it (projected to the view, then captured): which of the
    // generator's face settings survive.
    var catalog = Spyro.Editor.Core.Levels.LevelCatalog.Load(args[1]);
    var made = Spyro.Editor.Core.Generation.RandomLevelGenerator.Generate(new Spyro.Editor.Core.Generation.RandomLevelOptions { Seed = 4242, Style = Spyro.Editor.Core.Generation.LevelStyle.Valley, Size = Spyro.Editor.Core.Generation.LevelSize.Medium }, catalog, compile: false);
    var scene = made.Scene with { LevelSourceEntry = key => catalog.FindByKey(key)!.SourceWadEntry };
    var back = scene.Capture(scene.ProjectGeometry(), []);
    string Line(Spyro.Editor.Core.Editing.SceneDocument d) => $"{d.Surfaces.Count} faces: close detail {d.Surfaces.Count(f => f.CloseDetail)}, distant colours {d.Surfaces.Count(f => f.DistantColors != null)}, sector {d.Surfaces.Count(f => f.Sector != null)}, group {d.Surfaces.Count(f => f.Group != null)}, kind {d.Surfaces.Count(f => f.Kind != null)}, no collision {d.Surfaces.Count(f => f.NoCollision)}, two-sided {d.Surfaces.Count(f => f.TwoSided)}";
    Console.WriteLine("made:  " + Line(scene));
    Console.WriteLine("saved: " + Line(back));
    return 0;
}
if (args.Length >= 3 && args[0] == "--tree-gallery")
{
    // --tree-gallery <look> <out.json>: every kind of made tree, six of each, in the look's textures, on a flat floor
    // (the dump format the study renderers read).
    var theme = Spyro.Editor.Core.Generation.LevelThemes.All.First(t => t.Key == args[1]);
    var rnd = new Spyro.Editor.Core.Generation.LevelRandom(7);
    var faces = new List<object>();
    string Tex(Spyro.Editor.Core.Generation.SurfaceRole role) => theme.Textures.TryGetValue(role, out var t) ? t.Level + ":" + t.Id : "";
    int[] Shade(double light) { int v = (int)Math.Clamp(light * 255, 0, 255); return [v, v, v]; }
    foreach (var (kind, row) in new[] { Spyro.Editor.Core.Generation.SpyroStructures.TreeKind.Bush, Spyro.Editor.Core.Generation.SpyroStructures.TreeKind.Pine, Spyro.Editor.Core.Generation.SpyroStructures.TreeKind.Round }.Select((k, i) => (k, i)))
        for (int n = 0; n < 6; n++)
        {
            double radius = 56 + 6 * n, height = radius * (kind == Spyro.Editor.Core.Generation.SpyroStructures.TreeKind.Bush ? 1.9 : kind == Spyro.Editor.Core.Generation.SpyroStructures.TreeKind.Pine ? 3.1 : 2.4);
            foreach (var piece in Spyro.Editor.Core.Generation.SpyroStructures.MakeTree(kind, 300 + 260 * n, 300 + 420 * row, 512, height, radius, n * 0.7, rnd))
                faces.Add(new { w = 0, p = piece.Corners.Select(c => new[] { c.X, c.Y, c.Z }), c = piece.Light.Select(Shade), t = Tex(piece.Role), k = (string?)null });
        }
    for (int x = 0; x < 8; x++) for (int y = 0; y < 5; y++)
        faces.Add(new { w = 0, p = new[] { new[] { x * 256f, y * 256f, 512f }, new[] { x * 256f + 256, y * 256f, 512f }, new[] { x * 256f + 256, y * 256f + 256, 512f }, new[] { x * 256f, y * 256f + 256, 512f } }, c = new[] { Shade(0.5), Shade(0.5), Shade(0.5), Shade(0.5) }, t = Tex(Spyro.Editor.Core.Generation.SurfaceRole.Ground), k = (string?)null });
    await File.WriteAllTextAsync(args[2], System.Text.Json.JsonSerializer.Serialize(new { faces, objects = Array.Empty<object>() }));
    Console.WriteLine($"{faces.Count} faces");
    return 0;
}
if (args.Length >= 3 && args[0] == "--prop-faces")
{
    // --prop-faces <level> <out.json>: every free-standing thing of a look's level with its faces (corners, texture,
    // colours), for study pictures (RANDOM_LOOK_CACHE).
    var look = RandomLevelCases.LookSource() ?? throw new InvalidOperationException("RANDOM_LOOK_CACHE");
    var terrain = look(args[1]) ?? throw new InvalidOperationException(args[1] + " is not in the cache");
    var props = Spyro.Editor.Core.Generation.LevelProps.Extract(terrain, id => Spyro.Editor.Core.Generation.LevelDna.Static(args[1], id));
    var dump = props.Select(p => new
    {
        radius = p.Radius, height = p.Height,
        faces = p.Faces.Select(f => new { p = f.Corners.Select(c => new[] { c.X, c.Y, c.Z }), t = args[1] + ":" + f.TextureId, c = f.Near.Select(c => new[] { (int)c.R, (int)c.G, (int)c.B }) }),
    });
    await File.WriteAllTextAsync(args[2], System.Text.Json.JsonSerializer.Serialize(dump));
    Console.WriteLine($"{props.Count} things written");
    return 0;
}
if (args.Length >= 1 && args[0] == "--props")
{
    // --props [level ...]: what stands free in each look's level (RANDOM_LOOK_CACHE): how many things, how big, how many faces.
    var look = RandomLevelCases.LookSource() ?? throw new InvalidOperationException("RANDOM_LOOK_CACHE");
    foreach (string key in args.Length > 1 ? args[1..] : [.. Spyro.Editor.Core.Generation.LevelThemes.All.Select(t => t.Key)])
    {
        if (look(key) is not { } terrain) { Console.WriteLine($"{key}: not in the cache"); continue; }
        var props = Spyro.Editor.Core.Generation.LevelProps.Extract(terrain, id => Spyro.Editor.Core.Generation.LevelDna.Static(key, id));
        var tall = props.Where(p => p.Tall).ToList();
        Console.WriteLine($"{key}: {props.Count} things ({tall.Count} tall); faces {string.Join(" ", props.Select(p => p.Faces.Count).OrderBy(n => n))}; heights {string.Join(" ", props.Select(p => (int)p.Height).OrderBy(n => n))}; radii {string.Join(" ", props.Select(p => (int)p.Radius).OrderBy(n => n))}");
    }
    return 0;
}
if (args.Length >= 7 && args[0] == "--walk-to")
{
    // --walk-to <seed> <style> <size> <repo> <x> <y>: how the floor walk of Random objects gets to the floor under a
    // point of a generated level (the places it passes, every eighth), for study.
    var catalog = LevelCatalog.Load(args[4]);
    var r = Spyro.Editor.Core.Generation.RandomLevelGenerator.Generate(new Spyro.Editor.Core.Generation.RandomLevelOptions
    { Seed = long.Parse(args[1]), Style = Enum.Parse<Spyro.Editor.Core.Generation.LevelStyle>(args[2]), Size = Enum.Parse<Spyro.Editor.Core.Generation.LevelSize>(args[3]) }, catalog, compile: false, source: RandomLevelCases.LookSource());
    var grid = new LevelFill.FloorGrid(r.Scene);
    var from = new Dictionary<LevelFill.FloorGrid.Place, LevelFill.FloorGrid.Place>();
    var walk = grid.Walk(r.Scene.Spawn, from);
    float x = float.Parse(args[5]), y = float.Parse(args[6]);
    var target = walk.Keys.OrderBy(c => MathF.Pow(grid.Point(c).X - x, 2) + MathF.Pow(grid.Point(c).Y - y, 2)).First();
    var chain = new List<LevelFill.FloorGrid.Place> { target };
    while (from.TryGetValue(chain[^1], out var before)) chain.Add(before);
    chain.Reverse();
    for (int k = 0; k < chain.Count; k++)
    {
        var p = grid.Point(chain[k]); var q = k > 0 ? grid.Point(chain[k - 1]) : p;
        float step = MathF.Sqrt((p.X - q.X) * (p.X - q.X) + (p.Y - q.Y) * (p.Y - q.Y));
        if (k % 8 == 0 || k == chain.Count - 1 || step > 70 || Math.Abs(p.Z - q.Z) > 40) Console.WriteLine($"{k,4} {p.X,6:0} {p.Y,6:0} {p.Z,6:0}  step {step,5:0} dz {p.Z - q.Z,5:0}");
    }
    return 0;
}
if (args.Length >= 2 && args[0] == "--variety")
{
    // --variety <repo> [seeds]: how much the levels of each kind differ over that many seeds (no disc; the gate
    // runs the same checks over two dozen).
    int failed = 0;
    RandomLevelCases.Variety(LevelCatalog.Load(args[1]), RandomLevelCases.LookSource(), (ok, what) => { if (!ok) { failed++; Console.WriteLine("FAIL " + what); } }, args.Length > 2 ? int.Parse(args[2]) : 24);
    Console.WriteLine(failed == 0 ? "VARIETY_OK" : $"VARIETY_FAILED {failed}");
    return failed == 0 ? 0 : 1;
}
// Gate (no disc): [repo root] [--maps <folder>] [--seeds N]
if (args.Length == 0 || args[0] is not ("--scenery-counts" or "--tree-gallery" or "--capture-probe" or "--prop-faces" or "--props" or "--cuts" or "--fingerprint" or "--variety" or "--walk-to" or "--dump" or "--static-textures" or "--catalog" or "--calibration" or "--export" or "--surface-kinds" or "--dump-exe" or "--dump-textures" or "--export-random" or "--check-themes" or "--doorway-facts" or "--balloon-facts" or "--scatter-facts" or "--model-colours" or "--thief-colours" or "--sky-below" or "--chest-facts" or "--scenery-library" or "--scenery-sheet" or "--scenery-why" or "--scenery-why2" or "--scenery-cases" or "--spyro2-random" or "--scenery-still" or "--spyro2-looks" or "--yotd-looks" or "--swim-cases" or "--scatter-scene" or "--kind-cases" or "--yotd-look-cases" or "--path-cases" or "--insomniac-s2-real" or "--insomniac-s2-ours" or "--insomniac-placer" or "--insomniac-cases" or "--branch-cases" or "--supercharge-cases" or "--arch-fits" or "--repin" or "--coherence-real" or "--coherence" or "--route-study" or "--texture-path-cases" or "--look-roles" or "--three-shares" or "--natural-rate" or "--yotd-layout-stats" or "--three-cases" or "--replay-looks" or "--cross-game-cases" or "--liquid-rate" or "--liquid-cases" or "--true-cases" or "--feel-cases" or "--texture-study" or "--role-rate" or "--role-cases"))
{
    string repo = args.Length > 0 && !args[0].StartsWith("--") ? args[0] : Directory.GetCurrentDirectory();
    string? maps = args.SkipWhile(a => a != "--maps").Skip(1).FirstOrDefault();
    int seeds = int.TryParse(args.SkipWhile(a => a != "--seeds").Skip(1).FirstOrDefault(), out int s) ? s : 2;
    string? only = args.SkipWhile(a => a != "--style").Skip(1).FirstOrDefault();
    string? part = args.SkipWhile(a => a != "--part").Skip(1).FirstOrDefault();
    return await RandomLevelCases.Run(repo, maps, seeds, only, part);
}
if (args.Length == 2 && args[0] == "--look-roles") return StudyReport.Run(args[1], () => ThreeGamesLab.LookRoles(args[1]));
if (args.Length == 2 && args[0] == "--texture-study") return TextureRoleLab.Study(args[1]);
if (args.Length == 2 && args[0] == "--role-cases")
{
    int count = 0, failed = 0;
    string temp = Path.Combine(Path.GetTempPath(), "spyro-texture-roles-" + Guid.NewGuid().ToString("N"));
    try { TextureRoleCases.Run(LevelCatalog.Load(args[1]), (ok, what) => { count++; if (!ok) failed++; Console.WriteLine((ok ? "ok   " : "FAIL ") + what); }, temp); }
    finally { if (Directory.Exists(temp)) Directory.Delete(temp, true); }
    Console.WriteLine(failed == 0 ? $"ROLE_CASES_OK checks={count}" : $"ROLE_CASES_FAILED failures={failed} checks={count}");
    return failed == 0 ? 0 : 1;
}
if (args.Length >= 5 && args[0] == "--role-rate") return StudyReport.Run(args[2], () => TextureRoleLab.Rate(args[1], args[2], args[3], int.Parse(args[4]), args.Length > 5 ? args[5] : null));
if (args.Length == 3 && args[0] == "--three-shares") return StudyReport.Run(args[1], () => ThreeGamesLab.Shares(args[1], int.Parse(args[2])));
if (args.Length >= 5 && args[0] == "--liquid-rate") return StudyReport.Run(args[2], () => LiquidLab.Rate(args[1], args[2], args[3], int.Parse(args[4]), args.Length > 5 ? args[5] : null));
if (args.Length >= 5 && args[0] == "--natural-rate") return StudyReport.Run(args[2], () => ThreeGamesLab.NaturalRate(args[1], args[2], args[3], int.Parse(args[4]), args.Length > 5 ? args[5] : null));
if (args.Length == 2 && args[0] == "--feel-cases")
{
    // --feel-cases <repo>: only the checks of the gaps to the games' own closed on 2026-11-30 (LevelFeelCases).
    int count = 0, failed = 0;
    LevelFeelCases.Run(LevelCatalog.Load(args[1]), (ok, what) => { count++; if (!ok) { failed++; Console.WriteLine("FAIL " + what); } else Console.WriteLine("ok   " + what); });
    Console.WriteLine(failed == 0 ? $"LEVEL_FEEL_CASES_OK checks={count}" : $"LEVEL_FEEL_CASES_FAILED failures={failed} checks={count}");
    return failed == 0 ? 0 : 1;
}
if (args.Length == 2 && args[0] == "--true-cases")
{
    // --true-cases <repo>: only the checks of random levels read as the games' own (TrueSpyroCases, 2026-11-28).
    int count = 0, failed = 0;
    TrueSpyroCases.Run(LevelCatalog.Load(args[1]), (ok, what) => { count++; if (!ok) { failed++; Console.WriteLine("FAIL " + what); } else Console.WriteLine("ok   " + what); });
    Console.WriteLine(failed == 0 ? $"TRUE_SPYRO_CASES_OK checks={count}" : $"TRUE_SPYRO_CASES_FAILED failures={failed} checks={count}");
    return failed == 0 ? 0 : 1;
}
if (args.Length == 2 && args[0] == "--liquid-cases")
{
    // --liquid-cases <repo>: only the liquids' checks the gate runs (LiquidCases).
    int count = 0, failed = 0;
    string temp = Path.Combine(Path.GetTempPath(), "spyro-liquids-" + Guid.NewGuid().ToString("N"));
    try { LiquidCases.Run(LevelCatalog.Load(args[1]), (ok, what) => { count++; if (!ok) { failed++; Console.WriteLine("FAIL " + what); } else Console.WriteLine("ok   " + what); }, temp); }
    finally { if (Directory.Exists(temp)) Directory.Delete(temp, true); }
    Console.WriteLine(failed == 0 ? $"LIQUID_CASES_OK checks={count}" : $"LIQUID_CASES_FAILED failures={failed} checks={count}");
    return failed == 0 ? 0 : 1;
}
if (args.Length == 2 && args[0] == "--three-cases")
{
    // --three-cases <repo>: only the three games' choices' and natural hills' checks the gate runs (ThreeGamesCases).
    int count = 0, failed = 0;
    ThreeGamesCases.Run(LevelCatalog.Load(args[1]), (ok, what) => { count++; if (!ok) { failed++; Console.WriteLine("FAIL " + what); } else Console.WriteLine("ok   " + what); });
    Console.WriteLine(failed == 0 ? $"THREE_GAMES_CASES_OK checks={count}" : $"THREE_GAMES_CASES_FAILED failures={failed} checks={count}");
    return failed == 0 ? 0 : 1;
}
if (args.Length == 2 && args[0] == "--cross-game-cases")
{
    // --cross-game-cases <repo>: only the other games' looks' checks the gate runs, pins included (CrossGameCases).
    int count = 0, failed = 0;
    CrossGameCases.Run(LevelCatalog.Load(args[1]), (ok, what) => { count++; if (!ok) { failed++; Console.WriteLine("FAIL " + what); } }, pinned: true);
    Console.WriteLine(failed == 0 ? $"CROSS_GAME_CASES_OK checks={count}" : $"CROSS_GAME_CASES_FAILED failures={failed} checks={count}");
    return failed == 0 ? 0 : 1;
}
if (args.Length >= 2 && args[0] == "--replay-looks") return ThreeGamesLab.Replay(args[1..]);
if (args.Length == 2 && args[0] == "--yotd-layout-stats") return ThreeGamesLab.YotdLayoutStats(args[1]);
if (args.Length == 6 && args[0] == "--route-study")
    return StudyReport.Run(args[5], () => RouteLab.Run(args[1], args[2], args[3], args[4], args[5]));
if (args.Length == 4 && args[0] == "--coherence-real")
    return StudyReport.Run(args[3], () => CoherenceLab.Real(args[1], args[2], args[3]));
if (args.Length >= 7 && args[0] == "--coherence")
    return StudyReport.Run(args[2], () => CoherenceLab.Ours(args[1], args[2], args[3], args[4], long.Parse(args[5]), int.Parse(args[6]), args.Length > 7 ? args[7] : null));
if (args.Length >= 3 && args[0] == "--insomniac-placer")
    return StudyReport.Run(args[1], () => InsomniacLab.Placer(args[1], args.Skip(2)));
if (args.Length == 3 && args[0] == "--insomniac-s2-real")
    return InsomniacLab.Real(args[1], args[2]);
if (args.Length >= 9 && args[0] == "--insomniac-s2-ours")
    return StudyReport.Run(args[4], () => InsomniacLab.Ours(args[1], args[2], args[3], args[4], args[5], long.Parse(args[6]), args[7], args[8], args.Length > 9 ? args[9] : "Medium"));
if (args.Length == 3 && args[0] == "--scatter-scene")
{
    // --scatter-scene <scene.json> <treasure>: Random objects' plan for a saved level (where its gems go), for study.
    var scene = SceneDocument.Read(args[1]);
    var plan = RandomLevelCases.Scatter(scene, 101, int.Parse(args[2]), Spyro.Editor.Core.Generation.LevelDifficulty.Medium);
    Console.WriteLine($"design underwater {scene.Design?.Count(d => d.Kind == "underwater") ?? 0}, swimming {scene.Swimming}; {plan.Gems.Count} gems: {string.Join(" ", plan.Gems.Take(8).Select(g => $"{g.Value}@{g.Position.X:0},{g.Position.Y:0},{g.Position.Z:0}"))}");
    foreach (var n in plan.Notes) Console.WriteLine("note: " + n);
    return 0;
}
if (args.Length == 2 && args[0] == "--yotd-look-cases")
{
    // --yotd-look-cases <repo>: only Year of the Dragon's looks' checks the gate runs (YotdLookCases).
    int count = 0, failed = 0;
    YotdLookCases.Run(LevelCatalog.Load(args[1]), (ok, what) => { count++; if (!ok) { failed++; Console.WriteLine("FAIL " + what); } else Console.WriteLine("ok   " + what); });
    Console.WriteLine($"yotd look cases: {count - failed} of {count} passed");
    return failed == 0 ? 0 : 1;
}
if (args.Length == 2 && args[0] == "--kind-cases")
{
    // --kind-cases <repo>: only the Spyro 2 kinds' checks the gate runs (KindCases).
    int count = 0, failed = 0;
    KindCases.Run(LevelCatalog.Load(args[1]), (ok, what) => { count++; if (!ok) { failed++; Console.WriteLine("FAIL " + what); } });
    Console.WriteLine($"kind cases: {count - failed} of {count} passed");
    return failed == 0 ? 0 : 1;
}
if (args.Length == 2 && args[0] == "--repin") return BranchCases.Repin(LevelCatalog.Load(args[1]));
if (args.Length is 2 or 3 && args[0] == "--arch-fits")
{
    // --arch-fits <scenery library folder> [picture]: every reviewed arch, and the doorway opening it holds (RealArches); the picture
    // shows those a doorway of Spyro the Dragon can stand in, with the opening that fits and the one cut to them (ArchSheet).
    List<Spyro.Editor.Core.Generation.RealArches.Fit> held = [];
    var library = Spyro.Editor.Core.Generation.SceneryLibrary.Load(args[1]) ?? throw new InvalidDataException("No scenery library there.");
    foreach (var found in library.Pieces.Where(p => p.Kind == Spyro.Editor.Core.Generation.SceneryKind.Arch && p.Reviewed).OrderBy(p => p.Id, StringComparer.Ordinal))
    {
        // (As the generator stands it: its legs let into the ground.)
        var piece = Spyro.Editor.Core.Generation.RealArches.Footed(found) ?? found;
        var fit = Spyro.Editor.Core.Generation.RealArches.Measure(piece); if (fit != null) held.Add(fit); var own = Spyro.Editor.Core.Generation.RealArches.Measure(piece, five: true);
        Console.WriteLine($"{piece.Id} {piece.LevelName} ({Spyro.Editor.Core.Generation.SceneryLibrary.GameName(piece.Game)}) {piece.Faces.Count} faces r {piece.Radius:0} h {piece.Height:0}: " +
            (fit == null ? "no doorway" : $"{fit.Shape.Id} x{fit.Scale:0.00} ({fit.Shape.Width * fit.Scale:0} wide, {fit.Shape.Height * fit.Scale:0} high), way through {fit.Axis * 180 / Math.PI:0} deg") +
            (fit == null ? "" : $" | cut: {(fit.Cut == null ? "none" : string.Join(" ", fit.Cut.Select(o => $"{o.U:0},{o.V:0}")))}; the level shows in {string.Join("/", new[] { -40, 0, 40 }.Select(v => ArchSheet.See(fit, ArchSheet.Fitted(fit), v)).Select(v => $"{100.0 * v.Gap / Math.Max(1, v.Open):0}"))} % of it with the shape, {string.Join("/", new[] { -40, 0, 40 }.Select(v => ArchSheet.See(fit, fit.Cut ?? ArchSheet.Fitted(fit), v)).Select(v => $"{100.0 * v.Gap / Math.Max(1, v.Open):0.0}"))} % with the cut") +
            (fit == null ? "" : $" | sky: {Sky(fit, 10)}") + (own == null ? "" : $" | sky of five: {Sky(own, 5)}") +
            $" | five points: {(own == null ? "none" : string.Join(" ", own.Shape.Opening.Take(3).Select(o => $"{o.U:0},{o.V:0}")))} | {Spyro.Editor.Core.Generation.DoorwayStyles.LookOf(piece)}, {piece.Pictures.Count} pictures" + (Spyro.Editor.Core.Generation.RealArches.Footed(piece) is not { } footed ? ", its legs end in the air" : footed.Id != piece.Id ? $", let {piece.Height - footed.Height:0} into the ground" : ""));
    }
    if (args.Length == 3 && held.Count > 0) await ArchSheet.Draw(held, args[2]);
    return 0;

    // Where the sky in a doorway in this arch would end (ArchSky), as the arch stands in a level.
    static string Sky(Spyro.Editor.Core.Generation.RealArches.Fit fit, int points)
    {
        double ax = Math.Cos(fit.Axis), ay = Math.Sin(fit.Axis);
        var stone = fit.Piece.Faces.Select(f => f.Corners.Select(c => (-ay * c.X + ax * c.Y - fit.U, ax * c.X + ay * c.Y - fit.D, c.Z - Spyro.Editor.Core.Generation.RealArches.Sink)).ToArray());
        IReadOnlyList<(double U, double V)> opening = points > 5 && fit.Cut is { } cut ? cut : [.. fit.Shape.Opening.Select(o => (o.U * fit.Scale, o.V * fit.Scale))];
        return Spyro.Editor.Core.Generation.ArchSky.Measure(stone, opening, points, exactly: points == 5) is not { } sky ? "NOT MEASURED" : $"{sky.Back:0} back, {string.Join(" ", sky.Outline.Select(o => $"{o.U:0},{o.V:0}"))}";
    }
}
if (args.Length == 2 && args[0] == "--supercharge-cases")
{
    // --supercharge-cases <repo>: only the supercharge tracks' and metal chests' checks (SuperchargeCases).
    int count = 0, failed = 0;
    SuperchargeCases.Run(LevelCatalog.Load(args[1]), (ok, what) => { count++; if (!ok) { failed++; Console.WriteLine("FAIL " + what); } });
    Console.WriteLine(failed == 0 ? $"SUPERCHARGE_CASES_OK checks={count}" : $"SUPERCHARGE_CASES_FAILED failures={failed} checks={count}");
    return failed == 0 ? 0 : 1;
}
if (args.Length == 2 && args[0] == "--branch-cases")
{
    // --branch-cases <repo>: only the side branches' and arches' checks (BranchCases).
    int count = 0, failed = 0;
    string temp = Path.Combine(Path.GetTempPath(), "spyro-branches-" + Guid.NewGuid().ToString("N"));
    try { BranchCases.Run(LevelCatalog.Load(args[1]), (ok, what) => { count++; if (!ok) { failed++; Console.WriteLine("FAIL " + what); } }, temp); }
    finally { if (Directory.Exists(temp)) Directory.Delete(temp, true); }
    Console.WriteLine(failed == 0 ? $"BRANCH_CASES_OK checks={count}" : $"BRANCH_CASES_FAILED failures={failed} checks={count}");
    return failed == 0 ? 0 : 1;
}
if (args.Length == 2 && args[0] == "--texture-path-cases")
{
    // --texture-path-cases <repo>: only the matching textures' and paths' checks (TexturePathCases).
    int count = 0, failed = 0;
    string temp = Path.Combine(Path.GetTempPath(), "spyro-textures-paths-" + Guid.NewGuid().ToString("N"));
    try { TexturePathCases.Run(LevelCatalog.Load(args[1]), (ok, what) => { count++; if (!ok) { failed++; Console.WriteLine("FAIL " + what); } }, temp); }
    finally { if (Directory.Exists(temp)) Directory.Delete(temp, true); }
    Console.WriteLine(failed == 0 ? $"TEXTURE_PATH_CASES_OK checks={count}" : $"TEXTURE_PATH_CASES_FAILED failures={failed} checks={count}");
    return failed == 0 ? 0 : 1;
}
if (args.Length == 2 && args[0] == "--insomniac-cases")
{
    // --insomniac-cases <repo>: only the checks against Insomniac's own levels the gate runs (InsomniacCases).
    int count = 0, failed = 0;
    InsomniacCases.Run(LevelCatalog.Load(args[1]), (ok, what) => { count++; if (!ok) { failed++; Console.WriteLine("FAIL " + what); } });
    Console.WriteLine($"insomniac cases: {count - failed} of {count} passed");
    return failed == 0 ? 0 : 1;
}
if (args.Length == 2 && args[0] == "--path-cases")
{
    // --path-cases <repo>: only the paths' checks the gate runs (PathCases).
    int count = 0, failed = 0;
    PathCases.Run(LevelCatalog.Load(args[1]), (ok, what) => { count++; if (!ok) { failed++; Console.WriteLine("FAIL " + what); } });
    Console.WriteLine($"path cases: {count - failed} of {count} passed");
    return failed == 0 ? 0 : 1;
}
if (args.Length == 2 && args[0] == "--swim-cases")
{
    // --swim-cases <repo>: only the swimming checks the gate runs (SwimCases).
    int count = 0, failed = 0;
    SwimCases.Run(LevelCatalog.Load(args[1]), (ok, what) => { count++; if (!ok) { failed++; Console.WriteLine("FAIL " + what); } });
    Console.WriteLine($"swim cases: {count - failed} of {count} passed");
    return failed == 0 ? 0 : 1;
}
if (args.Length >= 6 && args[0] == "--scenery-library")
    return SceneryLab.Library(args[1], args[2] == "-" ? null : args[2], args[3] == "-" ? null : args[3], args[4], args[5], args.Length > 6 && args[6] != "-" ? args[6] : null);
if (args.Length >= 3 && args[0] == "--spyro2-looks")
{
    // (ROLE_RULE=off: the looks measured as before 2026-11-29, each job the biggest texture whatever it is.)
    Spyro.Editor.Core.Generation.TextureRoles.RuleOff = Environment.GetEnvironmentVariable("ROLE_RULE") == "off";
    // --spyro2-looks <spyro2 disc> <out folder>: Spyro 2's levels' looks measured from the disc (pictures, skies, the table),
    // as the editor keeps them in a project's editor-cache, and what each texture is used for.
    var disc = new Spyro.Editor.Core.Spyro2.Spyro2Disc(args[1]);
    var made = Spyro.Editor.Core.Generation.Spyro2Looks.Build(disc, args[2], new Progress<string>(Console.WriteLine));
    made.Save(args[2]);
    var themes = Spyro.Editor.Core.Generation.RandomLevelLooks.From(Spyro.Editor.Core.Generation.Spyro2Looks.Load(args[2]));
    foreach (var level in made.Levels)
    {
        var theme = themes.Find(Spyro.Editor.Core.Generation.RandomLevelLooks.KeyFor(level.Name))!;
        Console.WriteLine($"{level.Name} (entry {level.Entry}): liquid {level.Liquid}, sky {level.SkyBackground} top {level.SkyTop} horizon {level.SkyHorizon}, partner {theme.Partner}, " +
            $"sky block {(theme.Sky?.Length ?? 0):N0} bytes");
        foreach (var (role, id) in level.Roles.OrderBy(r => r.Key))
        {
            var t = level.Texture(id)!;
            Console.WriteLine($"    {role,-10} texture {id,3}: average {t.Average.R},{t.Average.G},{t.Average.B} floor {t.Floor} wall {t.Wall} ceiling {t.Ceiling} water {t.Water} hot {t.Hot} sink {t.Sink}{(t.SeeThrough ? " see-through" : "")}; instead {theme.Textures[role].Instead?.Level}:{theme.Textures[role].Instead?.Id}");
        }
    }
    Console.WriteLine($"SPYRO2_LOOKS {made.Levels.Count} levels");
    return 0;
}
if (args.Length >= 3 && args[0] == "--yotd-looks")
{
    Spyro.Editor.Core.Generation.TextureRoles.RuleOff = Environment.GetEnvironmentVariable("ROLE_RULE") == "off";
    // --yotd-looks <yotd disc> <out folder>: Year of the Dragon's levels' looks measured from the disc (pictures, skies, the
    // table), as the editor keeps them in a project's editor-cache, and what each texture is used for.
    var disc = new Spyro.Editor.Core.Music.YearOfTheDragonDisc(args[1]);
    var watch = System.Diagnostics.Stopwatch.StartNew();
    var made = Spyro.Editor.Core.Generation.YearOfTheDragonLooks.Build(disc, args[2], new Progress<string>(Console.WriteLine));
    made.Save(args[2]);
    Console.WriteLine($"measured in {watch.Elapsed.TotalSeconds:0.0} s");
    var themes = Spyro.Editor.Core.Generation.RandomLevelLooks.From(null, Spyro.Editor.Core.Generation.YearOfTheDragonLooks.Load(args[2]));
    foreach (var level in made.Levels)
    {
        var theme = themes.Find(Spyro.Editor.Core.Generation.RandomLevelLooks.YotdKeyFor(level.Name))!;
        Console.WriteLine($"{level.Name} (entry {level.Entry}): key {theme.Key}, liquid {level.Liquid}, sky {level.SkyBackground} top {level.SkyTop} horizon {level.SkyHorizon}, partner {theme.Partner}, " +
            $"sky block {(theme.Sky?.Length ?? 0):N0} bytes, own sky {(theme.NativeSky != null ? new FileInfo(theme.NativeSky).Length : 0):N0} bytes");
        if (theme.NativeSky != null)
        {
            // The level's own sky as a 360° picture (for the evidence sheets).
            var image = Spyro.Editor.Core.Spyro2.Spyro2Sky.Render(Spyro.Editor.Core.Spyro2.Spyro2Sky.Decode(File.ReadAllBytes(theme.NativeSky)), 512);
            Directory.CreateDirectory(Path.Combine(args[2], "panoramas"));
            Spyro.Editor.Core.Editing.TerrainTexturePngWriter.WriteRgbaAsync(Path.Combine(args[2], "panoramas", $"s3-{level.Index:00}.png"), image.Width, image.Height, image.Pixels).GetAwaiter().GetResult();
        }
        foreach (var (role, id) in level.Roles.OrderBy(r => r.Key))
        {
            var t = level.Texture(id)!;
            Console.WriteLine($"    {role,-10} texture {id,3}: average {t.Average.R},{t.Average.G},{t.Average.B} floor {t.Floor} wall {t.Wall} ceiling {t.Ceiling} water {t.Water} hot {t.Hot} sink {t.Sink}{(t.SeeThrough ? " see-through" : "")}; instead {theme.Textures[role].Instead?.Level}:{theme.Textures[role].Instead?.Id}");
        }
    }
    Console.WriteLine($"YOTD_LOOKS {made.Levels.Count} levels");
    return 0;
}
if (args.Length >= 9 && args[0] == "--spyro2-random")
    return SceneryOnSpyro2.Run(args[1], args[2], args[3], args[4], long.Parse(args[5]), args[6], args[7], args[8], args.Length > 9 ? args[9] : null);
if (args.Length >= 4 && args[0] == "--scenery-still")
    return SceneryStill.Run(args[1], args[2], args[3..]);
if (args.Length >= 2 && args[0] == "--scenery-cases")
{
    // --scenery-cases <repo>: only the scenery checks the gate runs (SceneryCases).
    int failed = 0, count = 0;
    SceneryCases.Run(LevelCatalog.Load(args[1]), (ok, what) => { count++; if (!ok) { failed++; Console.WriteLine("FAIL " + what); } });
    Console.WriteLine($"SCENERY_CASES {count - failed}/{count}");
    return failed == 0 ? 0 : 1;
}
if (args.Length == 2 && args[0] == "--scenery-counts") return SceneryLab.Counts(args[1]);
if (args.Length >= 3 && args[0] == "--scenery-why2")
    return SceneryWhy2.Run(args[1], args[2], [.. args.Skip(3).Select(int.Parse)]);
if (args.Length >= 3 && args[0] == "--scenery-why")
    return SceneryWhy.Run(args[1], args[2], [.. args.Skip(3).Select(int.Parse)]);
if (args.Length >= 4 && args[0] == "--scenery-sheet")
    return await SceneryLab.Sheet(args[1], args[2], args[3], args.Length > 4 ? args[4] : null);
// Lab modes (need the original USA disc; never part of the gate):
//   --calibration <disc.bin> <repo root (catalog)> <out.bin>   movement-measuring level, New Game starts in it
//   --export <scene.json> <disc.bin> <repo root> <out.bin>     any saved scene as the new level (New Game starts in it)
if (args.Length >= 4 && args[0] == "--calibration")
{
    var catalog = LevelCatalog.Load(args[2]);
    var scene = Calibration.Build(catalog);
    await scene.SaveAsync(Path.ChangeExtension(Path.GetFullPath(args[3]), ".scene.json"));
    await Export(scene, args[1], catalog, args[3]);
    return 0;
}
if (args.Length >= 5 && args[0] == "--export")
{
    var catalog = LevelCatalog.Load(args[3]);
    var saved = SceneDocument.Read(args[1]); await Export(saved, args[2], catalog, args[4], saved.TargetBinding?.LevelId ?? 65);
    return 0;
}
if (args.Length >= 6 && args[0] == "--sky-below")
{
    // --sky-below <disc> <repo> <wad entry> <r,g,b> <out folder>: a level's sky painted the ground's colour below the
    // horizon (NativeSkyBelow), as panoramas before and after.
    var catalog = LevelCatalog.Load(args[2]);
    var block = NativeAuthoredMesh.CaptureSky(args[1], SceneDocument.New("sky") with { SkySourceWadEntry = int.Parse(args[3]) })!;
    var rgb = args[4].Split(',').Select(byte.Parse).ToArray();
    var (after, painted, shared) = Spyro.Editor.Core.Sky.NativeSkyBelow.Paint(block, new ColorRgba(rgb[0], rgb[1], rgb[2]));
    Directory.CreateDirectory(args[5]);
    foreach (var (name, b) in new[] { ("before", block), ("after", after) })
    {
        var image = Spyro.Editor.Core.Sky.NativeSkyPreview.Render(b, 1024);
        await TerrainTexturePngWriter.WriteRgbaAsync(Path.Combine(args[5], $"sky{args[3]}-{name}.png"), image.Width, image.Height, image.Pixels);
    }
    Console.WriteLine($"SKY_BELOW wad {args[3]}: {painted} colours painted, {shared} shared across the horizon (left as they were)");
    return 0;
}
if (args.Length >= 4 && args[0] == "--dump-textures")
{
    var catalog = LevelCatalog.Load(args[2]);
    foreach (var level in catalog.Levels.Where(l => l.LevelId is >= 10 and <= 64))
    {
        string folder = Path.Combine(args[3], level.Key);
        Directory.CreateDirectory(folder);
        try
        {
            var done = await TerrainPatchExporter.ExportTerrainTextureImagesAsync(args[1], level, Enumerable.Range(0, 128), folder);
            Console.WriteLine($"{level.Key}: {done.Count} textures");
        }
        catch (Exception e) { Console.WriteLine($"{level.Key}: {e.Message}"); }
    }
    return 0;
}
if (args.Length >= 7 && args[0] == "--export-random")
{
    // --export-random <seed> <style> <size> <disc> <repo> <out.bin> [theme] [pictures]
    var catalog = LevelCatalog.Load(args[5]);
    var options = new Spyro.Editor.Core.Generation.RandomLevelOptions
    {
        Seed = long.Parse(args[1]), Style = Enum.Parse<Spyro.Editor.Core.Generation.LevelStyle>(args[2]), Size = Enum.Parse<Spyro.Editor.Core.Generation.LevelSize>(args[3]),
        Theme = args.Length > 7 && args[7] != "-" ? args[7] : null,
        ChargePaths = Environment.GetEnvironmentVariable("RANDOM_CHARGE") == "1" ? true : null,
        Layout = Environment.GetEnvironmentVariable("RANDOM_LAYOUT") is { Length: > 0 } layout ? layout : null,
        // RANDOM_BUILT=1: houses, castle walls and rivers asked for; RANDOM_LIQUID=Water|Goo|Lava.
        Houses = Environment.GetEnvironmentVariable("RANDOM_BUILT") == "1" ? true : null, Walls = Environment.GetEnvironmentVariable("RANDOM_BUILT") == "1" ? true : null,
        Rivers = Environment.GetEnvironmentVariable("RANDOM_BUILT") == "1" ? true : null,
        Liquid = Enum.TryParse<Spyro.Editor.Core.Generation.SurfaceRole>(Environment.GetEnvironmentVariable("RANDOM_LIQUID"), out var wet) ? wet : null,
        Textures = args.Length > 8 && args[8] == "pictures" ? Spyro.Editor.Core.Generation.LevelTextureMode.GeneratedPictures : Spyro.Editor.Core.Generation.LevelTextureMode.GameTextures,
        // RANDOM_DIFFICULTY and RANDOM_SWIM (1: lakes to swim in, 0: none) as --dump takes them, so a level dumped for study
        // and the one built to play are the same level.
        Difficulty = Enum.TryParse<Spyro.Editor.Core.Generation.LevelDifficulty>(Environment.GetEnvironmentVariable("RANDOM_DIFFICULTY"), out var hard) ? hard : Spyro.Editor.Core.Generation.LevelDifficulty.Medium,
        Swimming = Environment.GetEnvironmentVariable("RANDOM_SWIM") switch { "1" => true, "0" => false, _ => null },
    };
    // RANDOM_PLACE of a homeworld: with a doorway to each of its levels, as the editor's Random Level makes it.
    List<string> leads = Environment.GetEnvironmentVariable("RANDOM_PLACE") is { Length: > 0 } homeKey && catalog.FindByKey(homeKey) is { } homeLevel && homeLevel.LevelId % 10 == 0
        ? [.. Spyro.Editor.Core.Scene.HomeworldPortalControlCatalog.ForLevel(homeKey).OrderBy(d => d.DestinationLevelId).Select(d => catalog.Levels.First(l => l.LevelId == d.DestinationLevelId).DisplayName)] : [];
    if (leads.Count > 0) options = options with { Doorways = leads.Count, DoorwayLooks = Spyro.Editor.Core.Generation.RandomGameSlots.Behind(leads) };
    string output = Path.GetFullPath(args[6]);
    Spyro.Editor.Core.Generation.PictureCarriers? carriers = null;
    // RANDOM_SCENERY / RANDOM_LOOK_CACHE: the games' own trees and rocks (Spyro 2's need texture slots for their pictures).
    var scenery = RandomLevelCases.Scenery();
    options = options with { SceneryFrom = RandomLevelCases.SceneryFromEnvironment() };
    options = RandomLevelCases.TextureAndPathChoices(options);
    // RANDOM_PLACES=<place>,<place>...: laid out from these places (PlacesLab.Deal; RANDOM_PLACES_DISCS=<spyro2>,<yotd>); or
    // Many, Some: dealt by the generator from the kept places, as the editor does.
    if (Enum.TryParse<Spyro.Editor.Core.Generation.PlacesMix>(Environment.GetEnvironmentVariable("RANDOM_PLACES"), true, out var mix))
    {
        options = options with { Places = mix };
        scenery = Spyro.Editor.Core.Generation.SceneryLibrary.Load(Spyro.Editor.Core.Generation.SceneryLibrary.FolderIn(Environment.GetEnvironmentVariable("RANDOM_LOOK_CACHE")!)) ?? scenery;
    }
    else if (Environment.GetEnvironmentVariable("RANDOM_PLACES") is { Length: > 0 } placeNames && scenery != null)
    {
        var others = (Environment.GetEnvironmentVariable("RANDOM_PLACES_DISCS") ?? "-,-").Split(',');
        var (deal, full) = PlacesLab.Deal(scenery, Environment.GetEnvironmentVariable("RANDOM_LOOK_CACHE")!, args[4], others[0], others[1], args[5], placeNames.Split(','));
        options = options with { GivenPlaces = deal }; scenery = full;
    }
    bool spyro2Scenery = scenery != null && options.SceneryFrom != Spyro.Editor.Core.Generation.SceneryFrom.ThisGame && scenery.Pieces.Any(p => p.Game != Spyro.Editor.Core.Generation.SceneryGame.SpyroTheDragon);
    // RANDOM_LOOKS / RANDOM_LOOK_GAMES: Spyro 2's looks (a look "spyro2:<level>" or "mix:<a>+<b>" as the theme argument);
    // their pictures ride in carrier slots.
    var looks = RandomLevelCases.Looks();
    options = options with { Looks = RandomLevelCases.LookGamesFromEnvironment() };
    bool spyro2Look = (looks is { Spyro2.Count: > 0 } || looks is { Yotd.Count: > 0 }) && (options.Looks is not (null or Spyro.Editor.Core.Generation.LookGames.SpyroTheDragon) || Spyro.Editor.Core.Generation.RandomLevelLooks.IsCrossKey(options.Theme));
    if (options.Textures == Spyro.Editor.Core.Generation.LevelTextureMode.GeneratedPictures || spyro2Scenery || spyro2Look)
    {
        var lib = new UniversalSourceLibrary(args[4], catalog);
        var slots = Spyro.Editor.Core.Crash.CrashLevelPictures.Carriers(lib, catalog, catalog.Levels.Select(l => l.Key), args[4]);
        carriers = new([.. slots.Select(c => (c.Wad, c.Id))], Path.Combine(Path.GetDirectoryName(output)!, "pictures"));
        Directory.CreateDirectory(carriers.Folder);
    }
    var source = RandomLevelCases.LookSource();
    // (ROLE_RULE=off: as levels were made before the texture role rule, TextureRoles.RuleOff.)
    Spyro.Editor.Core.Generation.TextureRoles.RuleOff = Environment.GetEnvironmentVariable("ROLE_RULE") == "off";
    var result = Spyro.Editor.Core.Generation.RandomLevelGenerator.Generate(options, catalog, carriers, source: source, scenery: scenery, looks: looks);
    // Fewer textures while they do not fit the built level's texture memory (as the editor's Random Level does).
    for (int budget = result.Materials.Count; ; )
    {
        foreach (var p in result.Pictures) await TerrainTexturePngWriter.WriteRgbaAsync(p.Path, 64, 64, p.Pixels);
        string? problem = await Spyro.Editor.Core.Generation.RandomLevelTextureCheck.CheckAsync(args[4], catalog, result.Materials, null);
        Console.WriteLine($"textures: {result.Materials.Count} ({result.Materials.Count(m => m.Image != null)} pictures): {problem ?? "fit"}");
        if (problem == null) break;
        budget = Math.Min(budget, result.Materials.Count) - 3;
        if (budget < 5) throw new InvalidDataException(problem);
        Spyro.Editor.Core.Generation.TextureRoles.RuleOff = Environment.GetEnvironmentVariable("ROLE_RULE") == "off";
        result = Spyro.Editor.Core.Generation.RandomLevelGenerator.Generate(options, catalog, carriers, budget, source: source, scenery: scenery, looks: looks);
    }
    foreach (var note in result.Report.Notes) Console.WriteLine("note: " + note);
    Console.WriteLine(result.Report.Summary);
    await result.Scene.SaveAsync(Path.ChangeExtension(output, ".scene.json"));
    await File.WriteAllTextAsync(Path.ChangeExtension(output, ".report.json"), System.Text.Json.JsonSerializer.Serialize(result.Report, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
    await TerrainTexturePngWriter.WriteRgbaAsync(Path.ChangeExtension(output, ".map.png"), result.MapWidth, result.MapHeight, result.Map);
    if (result.Report.Places.Count > 0) PlacesLab.Route(result, Path.ChangeExtension(output, ".route.json"));
    // RANDOM_NO_DISC=1: the very level that would be written, told and drawn (PlacesLab.Draw), and no disc.
    if (Environment.GetEnvironmentVariable("RANDOM_NO_DISC") == "1")
    {
        Console.WriteLine($"{result.Report.Faces} faces, {result.Materials.Count} materials");
        foreach (var p in result.Report.Places) Console.WriteLine($"place: {p.Id} at {p.At.X:0},{p.At.Y:0},{p.At.Z:0}");
        PlacesLab.Draw(result, scenery, catalog, Environment.GetEnvironmentVariable("RANDOM_LOOK_CACHE")!, Path.ChangeExtension(output, null));
        return 0;
    }
    // RANDOM_PLACE=<level key>: in that Spyro the Dragon level's place (New Game starts there), as Random Level in the
    // editor puts it; a level with lakes to swim in needs one (the new level slot cannot swim).
    if (Environment.GetEnvironmentVariable("RANDOM_PLACE") is { Length: > 0 } place)
    {
        var target = catalog.FindByKey(place) ?? throw new ArgumentException("Unknown level " + place);
        int prefix = new UniversalLevelData(UniversalDiscImage.Read(args[4]).EntryBytes(target.SourceWadEntry)).Scene().RowCount;
        var placed = result.Scene with { TargetBinding = new(target.Key, target.LevelId, target.SourceWadEntry, target.SourceWadEntry - 1, UniversalSourceLibrary.OriginalUsaSha256, prefix) };
        if (result.Doorways.Count > 0)
        {
            var (built, added, problems) = SceneDoorways.AddAll(placed, result.Doorways, SceneDoorways.Destinations(placed, catalog), Spyro.Editor.Core.Generation.LevelThemes.DoorwayShape(result.Report.ObjectsLevel), result.DoorwayMaterial!);
            Console.WriteLine($"doorways: {string.Join("; ", built.Portals!.Zip(result.Doorways).Select(d => $"{d.First.DestinationLevelId} {d.First.Shape} x{d.First.SizeScale:0.00} at {d.First.Position} heading {d.First.Heading}, {d.Second.Arch ?? "made"}"))} {string.Join(" ", problems)}");
            placed = built;
        }
        await placed.SaveAsync(Path.ChangeExtension(output, ".scene.json"));
        await Export(placed, args[4], catalog, output, target.LevelId, leads.Count > 0 ? Balloonist(placed, args[4], catalog, target) : null);
        return 0;
    }
    await Export(result.Scene, args[4], catalog, output);
    return 0;
}
if (args.Length >= 3 && args[0] == "--check-themes")
{
    // Every theme texture must be a still a built level can copy; each theme's whole set must fit texture memory.
    var catalog = LevelCatalog.Load(args[2]);
    int bad = 0;
    foreach (var theme in Spyro.Editor.Core.Generation.LevelThemes.All)
    {
        var materials = new List<AuthoredMaterial>();
        foreach (var (role, t) in theme.Textures)
        {
            var level = catalog.FindByKey(t.Level);
            if (level == null) { Console.WriteLine($"{theme.Key} {role}: no level {t.Level}"); bad++; continue; }
            try { NativeStaticTerrainTextureSource.Capture(args[1], level.SourceWadEntry, t.Id); materials.Add(new(level.SourceWadEntry, t.Id)); }
            catch (Exception e) when (e is InvalidDataException or ArgumentException or IOException) { Console.WriteLine($"{theme.Key} {role}: {t.Level} {t.Id} refused: {e.Message}"); bad++; }
        }
        materials = [.. materials.Distinct()];
        var vram = await NativeAuthoredPictureVram.CaptureAsync(args[1], materials[0], null);
        var (fits, free, reason) = vram.Test(materials);
        Console.WriteLine($"{theme.Key,-9} {materials.Count} textures: {(fits ? $"fit, {free:N0} bytes left" : "DO NOT FIT: " + reason)}");
        if (!fits) bad++;
    }
    Console.WriteLine(bad == 0 ? "THEMES_OK" : $"THEMES_BAD {bad}");
    return bad == 0 ? 0 : 1;
}
if (args.Length >= 4 && args[0] == "--static-textures")
{
    // --static-textures <disc> <repo> <out.txt> [level keys]: per level, the terrain textures a built level can carry
    // (still pictures in the usual layout), for study/dna_table.py. Slow: the disc is checked for every texture.
    var catalog = LevelCatalog.Load(args[2]);
    var keys = args.Length > 4 ? args[4..] : [.. Spyro.Editor.Core.Generation.LevelThemes.All.Select(t => t.Key)];
    using var writer = StudyReport.Open(args[3]);
    foreach (string key in keys)
    {
        var level = catalog.FindByKey(key) ?? throw new InvalidDataException(key);
        var ok = new List<int>(); int misses = 0;
        for (int id = 0; id < 128 && misses < 40; id++)
        {
            try { NativeStaticTerrainTextureSource.Capture(args[1], level.SourceWadEntry, id); ok.Add(id); misses = 0; }
            catch (Exception e) when (e is InvalidDataException or ArgumentException or IOException or IndexOutOfRangeException) { misses++; }
        }
        writer.WriteLine($"{key}: {string.Join(",", ok)}"); writer.Flush();
        Console.WriteLine($"{key}: {ok.Count} still textures");
    }
    return 0;
}
if (args.Length >= 4 && args[0] == "--catalog")
{
    // --catalog <disc> <repo> <project folder>: the placeable objects by kind and level (names from the project's level cache).
    var catalog = LevelCatalog.Load(args[2]);
    var lib = new UniversalSourceLibrary(args[1], catalog);
    var workspace = new Spyro.Editor.Core.Workspace.EditorWorkspace(args[3]);
    Dictionary<(string, int), (string, string)> index = [];
    foreach (var level in catalog.Levels)
    {
        string path = Path.Combine(args[3], "editor-cache", $"{level.Key}-mobys.json");
        if (!File.Exists(path)) continue;
        var mobys = Spyro.Editor.Core.Scene.MobyLoader.LoadCached(path).ToList();
        Spyro.Editor.Core.Scene.MobyMetadataEnricher.Apply(workspace, level.Key, mobys);
        foreach (var m in mobys.Where(m => m.TrueIndex >= 0)) index[(level.Key, m.TrueIndex)] = (m.DisplayLabel, m.CandidateKind);
    }
    var entries = UniversalMobyCatalogBuilder.Build(lib, catalog, (level, row) => index.TryGetValue((level, row), out var n) ? n : null);
    foreach (var g in entries.GroupBy(e => (e.Category, e.SubCategory)).OrderBy(g => g.Key.Category).ThenBy(g => g.Key.SubCategory))
    {
        Console.WriteLine($"== {g.Key.Category} / {g.Key.SubCategory} ({g.Count()})");
        foreach (var e in g.OrderBy(e => e.ClassId))
            Console.WriteLine($"   {e.ClassHex} {e.Name,-34} {(e.Placeable ? "ok " : "NO ")} levels: {string.Join(",", e.Variants.Where(v => v.RestrictionReason == null).Select(v => v.SourceLevelKey).Distinct())}" +
                (e.Placeable ? "" : " | " + e.RestrictionReason));
    }
    return 0;
}
if (args.Length >= 3 && args[0] == "--dump-exe")
{
    var exe = UniversalDiscImage.Read(args[1]).Exe.ToArray();
    using var output = new FileStream(args[2], FileMode.CreateNew, FileAccess.Write, FileShare.None);
    output.Write(exe);
    return 0;
}
if (args.Length >= 3 && args[0] == "--surface-kinds")
{
    var catalog = LevelCatalog.Load(args[2]);
    foreach (var level in catalog.Levels.Where(l => l.LevelId is >= 10 and <= 64))
    {
        try
        {
            var src = PortalSourceDataLocator.LocateTerrainSurfaces(args[1], level);
            var byType = src.CollisionSurfaceTriangles.Where(t => t.SurfaceType >= 0).GroupBy(t => (t.SurfaceType, t.Param1, t.Param2));
            foreach (var g in byType)
            {
                var pts = g.SelectMany(t => new[] { t.P1, t.P2, t.P3 }).ToList();
                Console.WriteLine($"{level.Key,-14} type {g.Key.SurfaceType} ({g.Key.Param1},{g.Key.Param2}) x{g.Count()} first at {pts[0]}");
                if (g.Key.SurfaceType == 4)
                {
                    var slopes = g.Select(t =>
                    {
                        double ux = t.P2.X - t.P1.X, uy = t.P2.Y - t.P1.Y, uz = t.P2.Z - t.P1.Z, vx = t.P3.X - t.P1.X, vy = t.P3.Y - t.P1.Y, vz = t.P3.Z - t.P1.Z;
                        double nx = uy * vz - uz * vy, ny = uz * vx - ux * vz, nz = ux * vy - uy * vx;
                        return Math.Round(Math.Acos(Math.Abs(nz) / Math.Sqrt(nx * nx + ny * ny + nz * nz)) * 180 / Math.PI);
                    }).GroupBy(a => (int)(a / 5) * 5).OrderBy(x => x.Key).Select(x => $"{x.Key}-{x.Key + 4}:{x.Count()}");
                    Console.WriteLine("    slopes (deg) " + string.Join(" ", slopes));
                }
            }
        }
        catch (Exception e) { Console.WriteLine($"{level.Key}: {e.Message}"); }
    }
    return 0;
}
if (args.Length >= 2 && args[0] == "--scatter-facts")
{
    // --scatter-facts <repo> [treasure] [difficulty] [first seed]: Random objects on a level of every kind, measured the way
    // study/objects.py measures the game's own levels, to be set beside its figures.
    var catalog = LevelCatalog.Load(args[1]);
    int treasure = args.Length > 2 ? int.Parse(args[2]) : 300;
    long firstSeed = args.Length > 4 ? long.Parse(args[4]) : 5000;
    var difficulty = args.Length > 3 ? Enum.Parse<Spyro.Editor.Core.Generation.LevelDifficulty>(args[3]) : Spyro.Editor.Core.Generation.LevelDifficulty.Medium;
    static double Pct(List<double> v, double q) { v.Sort(); return v.Count == 0 ? 0 : v[Math.Min(v.Count - 1, (int)(q * v.Count))]; }
    static double D(Spyro.Editor.Core.Primitives.Vector3f a, Spyro.Editor.Core.Primitives.Vector3f b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y) + (a.Z - b.Z) * (a.Z - b.Z));
    static List<double> Nearest(List<Spyro.Editor.Core.Primitives.Vector3f> p) => p.Count < 2 ? [] : [.. p.Select(a => p.Where(b => b != a).Min(b => D(a, b)))];
    static List<int> Groups(List<Spyro.Editor.Core.Primitives.Vector3f> p, double link)
    {
        var left = Enumerable.Range(0, p.Count).ToList(); List<int> sizes = [];
        while (left.Count > 0)
        {
            var stack = new Stack<int>([left[^1]]); left.RemoveAt(left.Count - 1); int n = 0;
            while (stack.Count > 0) { int i = stack.Pop(); n++; foreach (int j in left.Where(j => D(p[i], p[j]) <= link).ToList()) { left.Remove(j); stack.Push(j); } }
            sizes.Add(n);
        }
        return sizes;
    }
    static string Share(List<int> sizes) { double all = sizes.Sum(); return all == 0 ? "-" : $"alone {sizes.Where(x => x == 1).Sum() / all:0%}, 2-3 {sizes.Where(x => x is 2 or 3).Sum() / all:0%}, 4+ {sizes.Where(x => x >= 4).Sum() / all:0%}"; }
    List<double> gemNear = [], foeNear = [], chestNear = [], gemWall = [], chestWall = [], foeWall = [];
    List<int> gemGroups = [], foeGroups = [], chestGroups = [];
    var colours = new Dictionary<int, int>(); int loose = 0, inChests = 0, fromFoes = 0, all = 0, gemCount = 0, chestCount = 0, foeCount = 0, levels = 0, oneColour = 0, manyGroups = 0;
    foreach (var style in Enum.GetValues<Spyro.Editor.Core.Generation.LevelStyle>())
        for (int k = 0; k < 2; k++)
        {
            long seed = firstSeed + (int)style * 10 + k;
            var r = Spyro.Editor.Core.Generation.RandomLevelGenerator.Generate(new() { Seed = seed, Style = style, Difficulty = difficulty }, catalog, source: RandomLevelCases.LookSource());
            var plan = LevelScatter.Make(r.Scene, new LevelScatter.Request(seed, LevelScatter.EnemiesFor(treasure, difficulty), LevelScatter.AnimalsFor(difficulty), treasure, 236)
            { Exit = true, ChestKinds = LevelScatter.Chests.ToHashSet(), Difficulty = difficulty }, r.Scene.GemSpots);
            var gems = plan.Gems.Select(g => g.Position).ToList();
            var foes = plan.Of(LevelScatter.Kind.Enemy).Select(i => i.Position).ToList();
            var chests = plan.Items.Where(i => i.Kind is LevelScatter.Kind.Basket or LevelScatter.Kind.StrongChest or LevelScatter.Kind.FlameChest or LevelScatter.Kind.Firework or LevelScatter.Kind.SpringChest or LevelScatter.Kind.LifeChest or LevelScatter.Kind.LockedChest).ToList();
            int l = plan.Gems.Sum(g => g.Value), c = chests.Sum(i => i.Reward), f = plan.Of(LevelScatter.Kind.Enemy).Sum(i => i.Reward);
            Console.WriteLine($"{style,-10} {seed}: treasure {plan.Treasure} = loose {l} in {gems.Count} gems + {chests.Count} chests {c} + {foes.Count} enemies {f}; " +
                $"{string.Join(" ", plan.Gems.GroupBy(g => g.Value).OrderBy(g => g.Key).Select(g => $"{g.Key}x{g.Count()}"))}; {string.Join(", ", plan.Items.GroupBy(i => i.Kind).Select(g => $"{g.Count()} {g.Key}"))} {string.Join(" ", plan.Notes)}");
            foreach (var g in plan.Gems) colours[g.Value] = colours.GetValueOrDefault(g.Value) + 1;
            loose += l; inChests += c; fromFoes += f; all += plan.Treasure; gemCount += gems.Count; chestCount += chests.Count; foeCount += foes.Count; levels++;
            gemNear.AddRange(Nearest(gems)); foeNear.AddRange(Nearest(foes)); chestNear.AddRange(Nearest([.. chests.Select(i => i.Position)]));
            gemGroups.AddRange(Groups(gems, 150)); foeGroups.AddRange(Groups(foes, 450)); chestGroups.AddRange(Groups([.. chests.Select(i => i.Position)], 200));
            gemWall.AddRange(gems.Select(p => (double)RandomLevelCases.WallDistanceAsStudied(r.Scene, p))); chestWall.AddRange(chests.Select(i => (double)RandomLevelCases.WallDistanceAsStudied(r.Scene, i.Position)));
            foeWall.AddRange(foes.Select(p => (double)RandomLevelCases.WallDistanceAsStudied(r.Scene, p)));
            foreach (var g in plan.Gems.Select((gem, i) => (gem, Group: plan.GemGroups[i])).GroupBy(x => x.Group).Where(g => g.Count() > 1)) { manyGroups++; if (g.Select(x => x.gem.Value).Distinct().Count() == 1) oneColour++; }
        }
    Console.WriteLine($"\n==== {levels} levels, treasure {treasure}, {difficulty} (the game's figures in brackets) ====");
    Console.WriteLine($"treasure: loose {loose / (double)all:0%} [31%], chests {inChests / (double)all:0%} [46%], enemies {fromFoes / (double)all:0%} [23%]");
    int n = colours.Values.Sum();
    Console.WriteLine($"loose gem colours {string.Join(", ", colours.OrderBy(c => c.Key).Select(c => $"{c.Key}: {c.Value / (double)n:0%}"))} [1: 62%, 2: 24%, 5: 10%, 10: 3%, 25: 1%]; value per loose gem {loose / (double)Math.Max(1, gemCount):0.00} [2.13]");
    Console.WriteLine($"per 100 treasure: enemies {100.0 * foeCount / all:0.0} [6.7], chests {100.0 * chestCount / all:0.0} [9.6], loose gems {100.0 * gemCount / all:0.0} [15.7]");
    Console.WriteLine($"gem nearest p25/p50/p75 {Pct(gemNear, .25):0}/{Pct(gemNear, .5):0}/{Pct(gemNear, .75):0} [81/103/134]; groups {Share(gemGroups)} [alone 19%, 2-3 58%, 4+ 23%]; groups of one colour {oneColour} of {manyGroups} [about 3 in 4]");
    Console.WriteLine($"enemy nearest p25/p50/p75 {Pct(foeNear, .25):0}/{Pct(foeNear, .5):0}/{Pct(foeNear, .75):0} [146/275/491]; groups {Share(foeGroups)} [alone 28%, 2-3 43%, 4+ 29%]");
    Console.WriteLine($"chest nearest p25/p50/p75 {Pct(chestNear, .25):0}/{Pct(chestNear, .5):0}/{Pct(chestNear, .75):0} [92/118/236]; groups {Share(chestGroups)} [alone 28%, 2-3 55%, 4+ 17%]");
    Console.WriteLine($"wall distance p25/p50/p75: gems {Pct(gemWall, .25):0}/{Pct(gemWall, .5):0}/{Pct(gemWall, .75):0} [54/96/202], chests {Pct(chestWall, .25):0}/{Pct(chestWall, .5):0}/{Pct(chestWall, .75):0} [64/97/190], enemies {Pct(foeWall, .25):0}/{Pct(foeWall, .5):0}/{Pct(foeWall, .75):0} [89/156/254]");
    return 0;
}
if (args.Length >= 5 && args[0] == "--model-colours")
{
    // --model-colours <disc> <repo> <level key> <class hex>: an animated object model's colour tables and how its faces use them.
    var catalog = LevelCatalog.Load(args[2]);
    var library = new UniversalSourceLibrary(args[1], catalog);
    byte[] package = library.Get(args[3]).Data.Package(Convert.ToInt32(args[4], 16));
    uint W(int at) => BitConverter.ToUInt32(package, at);
    int animations = (int)W(0), md = (int)W(0x34);
    Console.WriteLine($"{args[3]} class {args[4]}: package {package.Length} bytes sha {Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(package))[..12]}, {animations} animations, model data at 0x{md:X}");
    var tables = new Dictionary<int, (int Count, List<int> Animations)>();
    var faceTables = new HashSet<int>();
    for (int i = 0; i < animations; i++)
    {
        int animation = (int)W(0x38 + i * 4);
        if (animation <= 0) continue;
        int colours = md + (int)W(animation + 0x18), count = BitConverter.ToUInt16(package, animation + 2), faces = md + (int)W(animation + 0x14);
        if (!tables.TryGetValue(colours, out var t)) tables[colours] = t = (count, []);
        t.Animations.Add(i); tables[colours] = (Math.Max(t.Count, count), t.Animations);
        faceTables.Add(faces);
    }
    foreach (var (at, t) in tables.OrderBy(t => t.Key))
    {
        Console.WriteLine($"colour table at 0x{at:X}: {t.Count} colours, animations {string.Join(",", t.Animations)}");
        var rows = Enumerable.Range(0, t.Count).Select(k => W(at + 4 * k)).ToList();
        Console.WriteLine("   " + string.Join(" ", rows.Select(c => $"{c & 255:X2}{c >> 8 & 255:X2}{c >> 16 & 255:X2}/{c >> 24:X2}")));
    }
    foreach (int table in faceTables.OrderBy(x => x))
    {
        int end = table + 4 + (int)W(table), plain = 0, textured = 0; var used = new Dictionary<int, int>();
        for (int p2 = table + 4; p2 < end;)
        {
            uint word = W(p2), colour = W(p2 + 4);
            bool quad = (word & 0x80000000) != 0, tex = (word & 2) != 0 || quad && (word & 4) != 0;
            foreach (int ci in new[] { (int)(colour >> 19 & 511), (int)(colour >> 10 & 511), (int)(colour >> 1 & 511) }) used[ci] = used.GetValueOrDefault(ci) + 1;
            if (tex) textured++; else plain++;
            p2 += quad ? tex ? 24 : 12 : tex ? 20 : 8;
        }
        Console.WriteLine($"face table at 0x{table:X}: {plain} plain faces, {textured} textured; colour indexes used {used.Count} (max {used.Keys.Max()})");
        // The palettes its textured faces name (4-bit: 16 colours at VRAM (x, y)), with their texel use left out.
        byte[] vram = library.Get(args[3]).Data.Vram().ToArray();
        var cluts = new Dictionary<(int Clut, int Page), int>();
        for (int p2 = table + 4; p2 < end;)
        {
            uint word = W(p2);
            bool quad = (word & 0x80000000) != 0, tex = (word & 2) != 0 || quad && (word & 4) != 0;
            if (tex) { int t = p2 + (quad ? 12 : 8); var key = (BitConverter.ToUInt16(package, t + 2), BitConverter.ToUInt16(package, t + 6)); cluts[key] = cluts.GetValueOrDefault(key) + 1; }
            p2 += quad ? tex ? 24 : 12 : tex ? 20 : 8;
        }
        foreach (var ((clut, page), n) in cluts.OrderBy(c => c.Key.Clut))
        {
            int x = (clut & 63) * 16, y = clut >> 6, at = y * 1024 + (x - 512) * 2;
            string Row(int row) => string.Join(" ", Enumerable.Range(0, 16).Select(i => { ushort c = BitConverter.ToUInt16(vram, at + row * 1024 + 2 * i); return c == 0 ? "------" : $"{(c & 31) * 255 / 31:X2}{(c >> 5 & 31) * 255 / 31:X2}{(c >> 10 & 31) * 255 / 31:X2}"; }));
            Console.WriteLine($"  clut 0x{clut:X4} at ({x},{y}) page 0x{page:X4} mode {page >> 7 & 3}, {n} faces\n     {Row(0)}\n  +7 {Row(7)}");
        }
    }
    return 0;
}
if (args.Length >= 3 && args[0] == "--thief-colours")
{
    // --thief-colours <disc> <repo> [#RRGGBB]: every level's egg thieves: found by what they are, their own colour,
    // what a recolour changes (bytes, all inside the level's texture memory), and who else uses their palettes.
    var catalog = LevelCatalog.Load(args[2]);
    var library = new UniversalSourceLibrary(args[1], catalog);
    var colour = args.Length > 3 && Spyro.Editor.Core.Persistence.SpyroColourSettings.TryParse(args[3], out var given) ? given : ((byte)200, (byte)40, (byte)40);
    int levels = 0, failures = 0;
    foreach (var level in catalog.Levels.Where(l => l.SourceWadEntry > 0).OrderBy(l => l.LevelId))
    {
        byte[] bytes = library.Disc.EntryBytes(level.SourceWadEntry);
        var own = NativeEggThiefColours.OriginalColour(bytes);
        UniversalLevelData data; bool hasClass;
        try { data = new UniversalLevelData(bytes); hasClass = data.Registrations().Any(r => r.ClassId == NativeEggThiefColours.ThiefClass); } catch (Exception) { continue; }
        if (own == null && !hasClass) continue;
        levels++;
        byte[]? copy = NativeEggThiefColours.Recolour(bytes, colour);
        int differing = copy == null ? 0 : Enumerable.Range(0, bytes.Length).Count(i => bytes[i] != copy[i]);
        int first = copy == null ? -1 : Enumerable.Range(0, bytes.Length).First(i => bytes[i] != copy[i]), last = copy == null ? -1 : Enumerable.Range(0, bytes.Length).Last(i => bytes[i] != copy[i]);
        var after = copy == null ? null : NativeEggThiefColours.OriginalColour(copy);
        bool again = copy != null && NativeEggThiefColours.Recolour(copy, colour) == null;
        // Other models naming the thief's palettes.
        var mine = !hasClass ? [] : (NativeEggThiefColours.Palettes(data.Package(NativeEggThiefColours.ThiefClass)) ?? new Dictionary<ushort, int>()).Where(m => m.Value > 8).ToDictionary(m => m.Key, m => m.Value);
        List<string> sharers = [];
        foreach (var reg in data.Registrations().Where(r => r.ClassId != NativeEggThiefColours.ThiefClass))
        {
            byte[] package; try { package = data.Package(reg.ClassId); } catch (Exception) { continue; }
            for (int p2 = 2; p2 + 6 <= package.Length; p2 += 4)
                if (mine.ContainsKey(BitConverter.ToUInt16(package, p2)) && (BitConverter.ToUInt16(package, p2 + 4) & 0xFF80) == 0 && BitConverter.ToUInt16(package, p2 + 4) is > 0 and < 0x20)
                { sharers.Add($"0x{reg.ClassId:X3}"); break; }
        }
        bool ok = hasClass && own != null && copy != null && first >= 0x800 && last < 0x800 + 0x80000 && again && after != null &&
            Math.Abs(after.Value.R - colour.Item1) + Math.Abs(after.Value.G - colour.Item2) + Math.Abs(after.Value.B - colour.Item3) < 40;
        if (!ok) failures++;
        Console.WriteLine($"{level.Key,-14} class 0x21 {(hasClass ? "yes" : "NO ")} own {(own is { } o ? $"#{o.R:X2}{o.G:X2}{o.B:X2}" : "-")} -> {(after is { } a ? $"#{a.R:X2}{a.G:X2}{a.B:X2}" : "-")}: {differing} bytes differ (0x{first:X}..0x{last:X}), again {(again ? "same" : "CHANGES")}, palettes {string.Join(",", mine.Select(m => $"0x{m.Key:X4}x{m.Value}"))}, shared with {(sharers.Count == 0 ? "none" : string.Join(" ", sharers.Distinct()))} {(ok ? "" : "FAIL")}");
    }
    Console.WriteLine(failures == 0 ? $"THIEF_COLOURS_OK levels={levels}" : $"THIEF_COLOURS_FAILED {failures}");
    return failures == 0 ? 0 : 1;
}
if (args.Length >= 3 && args[0] == "--doorway-facts")
{
    // --doorway-facts <disc> <repo>: every homeworld doorway's objects and path as the doorway sees them (along: the way
    // Spyro walks in; side: to its left; up), in editor units. What a doorway needs clear in front of it.
    var catalog = LevelCatalog.Load(args[2]);
    var library = new UniversalSourceLibrary(args[1], catalog);
    foreach (var home in catalog.Levels.Where(l => l.LevelId % 10 == 0 && Spyro.Editor.Core.Scene.HomeworldPortalControlCatalog.ForLevel(l.Key).Count > 0))
    {
        var templates = NativeHubPortals.Templates(args[1], catalog, home.Key);
        var data = library.Get(home.Key).Data;
        foreach (var t in templates.Values.OrderBy(t => t.DestinationLevelId))
        {
            var (bx, by, bz) = t.BottomMiddle;
            double fx = Math.Cos(t.FacingAngle), fy = Math.Sin(t.FacingAngle);
            string Local(int x, int y, int z) => $"({((x - bx) * fx + (y - by) * fy) / 16:0},{(-(x - bx) * fy + (y - by) * fx) / 16:0},{(z - bz) / 16.0:0})";
            var points = Enumerable.Range(0, t.PointCount).Select(t.Point).ToArray();
            // Which way round the opening's points go seen from the side the normal points to (the game draws the sky
            // for points anticlockwise from the viewer): the signed area in (side, up).
            double area = 0;
            for (int k = 0; k < points.Length; k++)
            {
                var a = points[k]; var b = points[(k + 1) % points.Length];
                double au = -(a.X - bx) * fy + (a.Y - by) * fx, bu = -(b.X - bx) * fy + (b.Y - by) * fx;
                area += au * (b.Z - bz) - bu * (a.Z - bz);
            }
            Console.WriteLine($"{home.Key} -> {t.DestinationLevelId} {t.Control.DestinationName}: facing {t.FacingAngle * 180 / Math.PI:0}°, points {(area > 0 ? "anticlockwise" : "clockwise")} seen from behind the normal, opening {t.PointCount} points {string.Join(" ", points.Select(q => Local(q.X, q.Y, q.Z)))}");
            foreach (var (name, index) in new[] { ("path", t.Control.PathTrueIndex), ("name", t.Control.LetteringTrueIndex), ("return", t.Control.CompanionTrueIndex) })
            {
                int row = index - t.SourceMobyIndexBias;
                byte[] r = data.Row(row);
                int I(byte[] b, int at) => BitConverter.ToInt32(b, at);
                var captured = data.CaptureRow(home.Key, row);
                List<string> nodes = [];
                foreach (var (_, target) in captured.InternalPointers)
                {
                    var q = captured.Properties;
                    if (target + 8 > q.Length) continue;
                    int count = q[target];
                    if (count is < 1 or > 16 || q[target + 1] >= count || q[target + 2] != 0 || q[target + 3] != 0 || target + 8 + 16 * count > q.Length) continue;
                    for (int n = 0; n < count; n++) nodes.Add(Local(I(q, target + 8 + 16 * n), I(q, target + 12 + 16 * n), I(q, target + 16 + 16 * n)));
                }
                double turned = ((r[0x46] * 360.0 / 256 - t.FacingAngle * 180 / Math.PI) % 360 + 360) % 360;
                Console.WriteLine($"    {name,-6} class 0x{BitConverter.ToUInt16(r, 0x36):X3} at {Local(I(r, 0x0C), I(r, 0x10), I(r, 0x14))} yaw {r[0x46]} (from the facing {turned:0}°)" + (nodes.Count > 0 ? " nodes " + string.Join(" ", nodes) : ""));
                if (Environment.GetEnvironmentVariable("DOORWAY_WORDS") == "1")
                    Console.WriteLine("           words " + string.Join(" ", Enumerable.Range(0, Math.Min(captured.Properties.Length / 4, 20)).Select(k => I(captured.Properties, 4 * k).ToString("X"))) + " pointers " + string.Join(" ", captured.InternalPointers.Select(q => $"{q.Offset:X}->{q.Target:X}")));
            }
        }
    }
    return 0;
}
if (args.Length >= 3 && args[0] == "--balloon-facts")
{
    // --balloon-facts <disc> <repo>: every homeworld's balloonist and balloon rows beside the game's arrival tables
    // (USA 0x8006EA4C: where the balloon lands, 16 bytes a world; 0x8006EADC: where Spyro steps off, 8 bytes a world).
    var catalog = LevelCatalog.Load(args[2]);
    var library = new UniversalSourceLibrary(args[1], catalog);
    byte[] exe = library.Disc.Exe;
    int W(uint a) => BitConverter.ToInt32(exe, (int)(a - 0x80010000 + 0x800));
    foreach (var home in catalog.Levels.Where(l => l.LevelId % 10 == 0 && l.LevelId is >= 10 and <= 60))
    {
        int w = home.LevelId / 10 - 1;
        var data = library.Get(home.Key).Data;
        Console.WriteLine($"{home.Key}: lands at ({W(0x8006EA4C + 16 * (uint)w) / 16.0:0.#},{W(0x8006EA50 + 16 * (uint)w) / 16.0:0.#},{W(0x8006EA54 + 16 * (uint)w) / 16.0:0.#}) yaw {W(0x8006EA58 + 16 * (uint)w)}, Spyro steps off at ({W(0x8006EADC + 8 * (uint)w) / 16.0:0.#},{W(0x8006EAE0 + 8 * (uint)w) / 16.0:0.#})");
        for (int i = 0; i < data.Scene().RowCount; i++)
        {
            byte[] r = data.Row(i);
            int c = BitConverter.ToUInt16(r, 0x36);
            if (c is not ((>= 0xBB and <= 0xC0) or 0x1A0 or 0xFA)) continue;
            var t = data.CaptureRow(home.Key, i);
            Console.WriteLine($"    row {i} class 0x{c:X3} at ({BitConverter.ToInt32(r, 0x0C) / 16.0:0.#},{BitConverter.ToInt32(r, 0x10) / 16.0:0.#},{BitConverter.ToInt32(r, 0x14) / 16.0:0.#}) yaw {r[0x46]} state {r[0x48]} props {t.Properties.Length} bytes: {string.Join(" ", Enumerable.Range(0, Math.Min(t.Properties.Length / 4, 14)).Select(k => BitConverter.ToInt32(t.Properties, 4 * k).ToString("X")))} rows {string.Join(",", t.SourceRowIndices.Select(q => q.ToString()))}");
        }
    }
    return 0;
}
if (args.Length >= 3 && args[0] == "--chest-facts")
{
    // --chest-facts <disc> <repo> [class hex ...]: every level's locked chests (0xAE) and keys (0xAD) with their
    // property words (a locked chest names its key by row number in its first word), Return Home vortexes (0x009)
    // and egg thieves (0x21); more classes may be named.
    var catalog = LevelCatalog.Load(args[2]);
    var library = new UniversalSourceLibrary(args[1], catalog);
    var want = new HashSet<int> { 0xAD, 0xAE, 0x009, 0x21 };
    foreach (string a in args.Skip(3)) want.Add(Convert.ToInt32(a, 16));
    foreach (var level in catalog.Levels.Where(l => l.LevelId is >= 10 and <= 64 && l.SourceWadEntry > 0).OrderBy(l => l.LevelId))
    {
        UniversalLevelData data;
        try { data = library.Get(level.Key).Data; } catch (Exception e) when (e is InvalidDataException or IOException) { Console.WriteLine($"{level.Key}: {e.Message}"); continue; }
        Console.WriteLine($"{level.LevelId} {level.Key}: {data.Scene().RowCount} rows");
        for (int i = 0; i < data.Scene().RowCount; i++)
        {
            byte[] r = data.Row(i);
            int c = BitConverter.ToUInt16(r, 0x36);
            if (!want.Contains(c)) continue;
            string props, links;
            try
            {
                var t = UniversalIndexedRows.Capture(data, library.Get(level.Key).Overlay, data.CaptureRow(level.Key, i));
                props = $"{t.Properties.Length} bytes: {string.Join(" ", Enumerable.Range(0, Math.Min(t.Properties.Length / 4, 10)).Select(k => BitConverter.ToInt32(t.Properties, 4 * k).ToString("X")))}";
                links = string.Join(",", t.SourceRowIndices.Select(q => $"+{q.Offset}->row {q.SourceRow} (0x{q.SourceClass:X3})"));
                if (c == 0xAE && t.Properties.Length >= 4 && BitConverter.ToInt32(t.Properties, 0) is int k0 && k0 >= 0 && k0 < data.Scene().RowCount)
                    links += $" [word 0 = row {k0}, class 0x{BitConverter.ToUInt16(data.Row(k0), 0x36):X3}]";
            }
            catch (Exception e) when (e is InvalidDataException or ArgumentException or IndexOutOfRangeException) { props = "(" + e.Message + ")"; links = ""; }
            Console.WriteLine($"    row {i} class 0x{c:X3} at ({BitConverter.ToInt32(r, 0x0C) / 16.0:0.#},{BitConverter.ToInt32(r, 0x10) / 16.0:0.#},{BitConverter.ToInt32(r, 0x14) / 16.0:0.#}) yaw {r[0x46]} state {r[0x48]} 4A={r[0x4A]:X2} 4B={r[0x4B]:X2} 50={r[0x50]:X2} 52={r[0x52]:X2} 53={r[0x53]:X2} props {props} links {links}");
        }
    }
    return 0;
}
Console.Error.WriteLine("usage: --calibration <disc> <repo> <out.bin> | --export <scene.json> <disc> <repo> <out.bin>");
return 2;

// A homeworld's own balloonist with his balloon (Create BIN asks for them), where Fix It For Me stands him.
static IReadOnlyList<UniversalMobyPlacement> Balloonist(SceneDocument scene, string disc, LevelCatalog catalog, LevelDefinition home)
{
    var spot = Spyro.Editor.Core.Editing.WorldAccess.BalloonistSpot(scene) ?? throw new InvalidDataException("no place for the balloonist");
    var lib = new UniversalSourceLibrary(disc, catalog);
    var data = lib.Get(home.Key).Data;
    int row = Enumerable.Range(0, data.Scene().RowCount).First(r => UniversalBalloonistRows.IsBalloonist(System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(data.Row(r).AsSpan(0x36))));
    return UniversalPlacementGroups.Expand(lib.Get, new UniversalMobyPlacement(home.Key, row, (int)(spot.Position.X * 16), (int)(spot.Position.Y * 16), (int)(spot.Position.Z * 16), spot.Yaw, EditorId: Guid.NewGuid().ToString("N")));
}
static async Task Export(SceneDocument scene, string disc, LevelCatalog catalog, string output, int start = 65, IReadOnlyList<UniversalMobyPlacement>? objects = null)
{
    var materials = scene.Surfaces.Select(s => s.Material).OfType<AuthoredMaterial>().Distinct().ToList();
    byte[] bundle = NativeAuthoredMesh.Compile(scene, materials);
    Console.WriteLine($"compiled: {scene.Surfaces.Count} faces, {materials.Count} materials, {bundle.Length:N0} bytes, sectors {NativeAuthoredMeshRenderer.LastReport}, draw {NativeAuthoredMeshRenderer.LastDrawPlan?.Describe()}");
    var (shared, named) = NativeFaceNeighbours.Count(NativeAuthoredMeshRenderer.LastSectors);
    Console.WriteLine($"neighbours: {named} of {shared} shared edges name the face across ({100.0 * named / Math.Max(1, shared):0.0}%)");
    output = Path.GetFullPath(output);
    string work = Path.Combine(Path.GetDirectoryName(output)!, "export-work");
    Directory.CreateDirectory(work);
    var donors = new UniversalSourceLibrary(disc, catalog);
    string hash = await NativeAuthoredProjectExporter.ExportAsync(donors, catalog, [new(scene, objects ?? [])], null, output, work, start);
    Console.WriteLine($"exported {output} sha256 {hash}");
}
