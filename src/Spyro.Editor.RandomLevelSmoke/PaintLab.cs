using System.Collections.Concurrent;
using System.Globalization;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Universal;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Lab (never part of the gate; the discs needed): how random levels are painted and lit beside the games' own.
/// <c>--paint-study &lt;out folder&gt; &lt;level&gt; [level ...]</c> loads each level as the game draws it (faces, pictures, corner
/// colours; a hosted random level as the host's compiler wrote it), stands Spyro's camera on its play floor at spots spread
/// over the walk, and prints a row of numbers per level and a sheet of pictures. A level is named:
/// <list type="bullet">
/// <item><c>real:s1:&lt;key&gt;</c>, <c>real:s2:&lt;name&gt;</c>, <c>real:y3:&lt;name&gt;</c>: one of the games' own;</item>
/// <item><c>game:s1|s2|y3:&lt;game seed&gt;:&lt;place&gt;[:&lt;size&gt;]</c>: that place of a Random Game with every source (Chaos) and no lakes;</item>
/// <item><c>ours:s1|s2|y3:&lt;host level or -&gt;:&lt;seed&gt;:&lt;style or -&gt;:&lt;size&gt;:&lt;look key or -&gt;</c>: a random level.</item>
/// </list>
/// Environment: RANDOM_LOOK_CACHE (looks, scenery and Spyro the Dragon's levels), PAINT_S1, PAINT_S2, PAINT_Y3 (the disc
/// images), PAINT_BIN=&lt;folder&gt; (also writes each hosted level as a playable image).</summary>
internal static class PaintLab
{
    internal sealed record Drawn(Vector3f[] P, (float U, float V)[] Uv, ColorRgba[] C, int Texture, bool TwoSided, bool Flip)
    {
        public Vector3f Normal { get; } = NormalOf(P, Flip);
        public bool Liquid { get; init; }
        public string? Part { get; init; }
        private static Vector3f NormalOf(Vector3f[] p, bool flip)
        {
            double x = 0, y = 0, z = 0;
            for (int k = 0; k < p.Length; k++)
            {
                var a = p[k]; var b = p[(k + 1) % p.Length];
                x += (a.Y - b.Y) * (double)(a.Z + b.Z); y += (a.Z - b.Z) * (double)(a.X + b.X); z += (a.X - b.X) * (double)(a.Y + b.Y);
            }
            double l = Math.Sqrt(x * x + y * y + z * z); if (l == 0) return default;
            if (flip) l = -l;
            return new((float)(x / l), (float)(y / l), (float)(z / l));
        }
        public char Class => Liquid ? 'l' : Normal.Z > 0.6f ? 'f' : Normal.Z < -0.6f ? 'c' : 'w';
    }
    internal sealed record Picture(Rgba32[] Pixels, int Width, int Height, TextureRole Role, string Name)
    {
        public (double R, double G, double B) Mean { get; } = Pixels.Length == 0 ? (128, 128, 128) : (Pixels.Average(p => (double)p.R), Pixels.Average(p => (double)p.G), Pixels.Average(p => (double)p.B));
    }
    internal sealed class Level
    {
        public required string Name; public required string Game; public bool Ours; public string Look = "";
        public List<Drawn> Faces = []; public Dictionary<int, Picture> Pictures = [];
        public Vector3f Start; public int Heading; public ColorRgba Sky = new(110, 150, 200); public string Note = "";
        /// <summary>Where the level's objects stand: a game level's play floor is the walk from every one of them.</summary>
        public List<Vector3f> Objects = [];
        /// <summary>A random level's rooms along its way: where a way comes in, and the room's meeting place ahead.</summary>
        public List<(Vector3f In, Vector3f Toward)> Rooms = [];
    }

    private static readonly (float, float)[] QuadUv = [(1, 0), (0, 0), (0, 1), (1, 1)], TriUv = [(0, 0), (0, 1), (1, 1)],
        RetailQuadUv = [(0, 1), (1, 1), (1, 0), (0, 0)], RetailTriUv = [(0, 1), (1, 0), (0, 0)];

    private static string Env(string name) => Environment.GetEnvironmentVariable(name) is { Length: > 0 } v ? v : throw new InvalidOperationException($"Set {name}.");
    private static string Cache => Env("RANDOM_LOOK_CACHE");
    private static readonly ConcurrentDictionary<string, Rgba32[]> Files = new();

    // ---- the levels ----

    private static Picture S1Picture(string key, int id)
    {
        string path = Path.Combine(Cache, "terrain-textures", key, $"{key}-texture-{id:000}-close.png");
        if (!File.Exists(path)) path = Path.Combine(Cache, "terrain-textures", key, $"{key}-texture-{id:000}-normal.png");
        if (!File.Exists(path)) return new([new(200, 0, 200, 255)], 1, 1, TextureRole.Unknown, $"{key}:{id}");
        var px = PngRgbaImage.ReadRgba(path, out int w, out int h);
        return new(px, w, h, TextureRoles.RoleOf(key, id), $"{key}:{id}");
    }

    private static Level RealS1(string key)
    {
        var geometry = Spyro.Editor.Core.Scene.GeometryOverlayLoader.LoadFirstCandidate(Path.Combine(Cache, key + "-runtime-scene-editor-overlay.json"))
            ?? throw new InvalidDataException($"No level {key} in the cache.");
        var level = new Level { Name = key, Game = "s1", Look = key };
        foreach (var f in LevelPropSource.FromGeometry(key, geometry).Faces)
        {
            if (!level.Pictures.ContainsKey(f.TextureId)) level.Pictures[f.TextureId] = S1Picture(key, f.TextureId);
            level.Faces.Add(new(f.Corners, f.Corners.Length == 4 ? RetailQuadUv : RetailTriUv, f.Near, f.TextureId, f.TwoSided, f.Flip) { Liquid = level.Pictures[f.TextureId].Role == TextureRole.Liquid });
        }
        using (var mobys = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(Cache, key + "-mobys.json"))))
            foreach (var m in mobys.RootElement.GetProperty("mobys").EnumerateArray()) level.Objects.Add(new(m.GetProperty("x").GetSingle(), m.GetProperty("y").GetSingle(), m.GetProperty("z").GetSingle()));
        using var poses = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(Cache, "level-entry-poses.json")));
        var start = FindPose(poses.RootElement, key);
        level.Start = start ?? level.Faces.Where(f => f.Class == 'f').OrderByDescending(f => f.P.Average(p => p.Z)).First().P[0];
        return level;
    }

    /// <summary>The level's start in the cache's start places, wherever its entry lies in the file.</summary>
    private static Vector3f? FindPose(System.Text.Json.JsonElement e, string key)
    {
        static float? F(System.Text.Json.JsonElement o, params string[] names) =>
            o.ValueKind == System.Text.Json.JsonValueKind.Object ? o.EnumerateObject().Where(p => names.Contains(p.Name.ToLowerInvariant()) && p.Value.ValueKind == System.Text.Json.JsonValueKind.Number).Select(p => (float?)p.Value.GetSingle()).FirstOrDefault() : null;
        if (e.ValueKind == System.Text.Json.JsonValueKind.Object)
        {
            bool here = e.EnumerateObject().Any(p => p.Value.ValueKind == System.Text.Json.JsonValueKind.String && string.Equals(p.Value.GetString(), key, StringComparison.OrdinalIgnoreCase));
            foreach (var p in e.EnumerateObject())
            {
                if (string.Equals(p.Name, key, StringComparison.OrdinalIgnoreCase) || here)
                    if (Coordinates(string.Equals(p.Name, key, StringComparison.OrdinalIgnoreCase) ? p.Value : e) is { } v) return v;
                if (FindPose(p.Value, key) is { } inner) return inner;
            }
        }
        else if (e.ValueKind == System.Text.Json.JsonValueKind.Array)
            foreach (var item in e.EnumerateArray()) if (FindPose(item, key) is { } v) return v;
        return null;
        static Vector3f? Coordinates(System.Text.Json.JsonElement o)
        {
            if (F(o, "x") is { } x && F(o, "y") is { } y && F(o, "z") is { } z) return new(x, y, z);
            if (o.ValueKind == System.Text.Json.JsonValueKind.Object) foreach (var p in o.EnumerateObject()) if (Coordinates(p.Value) is { } v) return v;
            return null;
        }
    }

    private static void AddNative(Level level, IReadOnlyList<YotdSector> sectors, IReadOnlyList<YotdTerrainTexture> textures, Func<int, Rgba32[]> picture, string look, SurfaceRole?[] liquid)
    {
        foreach (var piece in YearOfTheDragonLevelImport.Pieces(sectors).Pieces)
        {
            if (!level.Pictures.ContainsKey(piece.Texture))
            {
                var px = picture(piece.Texture);
                int side = (int)Math.Sqrt(px.Length);
                level.Pictures[piece.Texture] = new(px, side, side, TextureRoles.RoleOf(look, piece.Texture), $"{look}:{piece.Texture}");
            }
            level.Faces.Add(new(piece.Points, piece.Points.Length == 4 ? QuadUv : TriUv, piece.Near, piece.Texture, piece.TwoSided, piece.FrontReversed) { Liquid = liquid[piece.Texture] != null });
        }
    }

    private static Level FromS2(Spyro2LevelData data, string name)
    {
        var level = new Level { Name = name, Game = "s2", Look = RandomLevelLooks.KeyFor(data.Level.Name), Start = data.Start, Heading = data.StartHeading, Sky = data.SkyBackground ?? new(90, 120, 170) };
        AddNative(level, data.Sectors, data.Textures, data.Picture, level.Look, Spyro2Looks.LiquidKinds(data.Textures.Count, data.Sectors, data.Collision, data.GroundKinds));
        level.Objects.AddRange(data.Objects.Select(o => o.Position));
        return level;
    }

    private static Level FromY3(YearOfTheDragonAreaData data, string levelName, string name)
    {
        var level = new Level { Name = name, Game = "y3", Look = RandomLevelLooks.YotdKeyFor(levelName), Start = data.Start, Heading = 0, Sky = data.SkyBackground ?? new(90, 120, 170) };
        AddNative(level, data.Sectors, data.Textures, data.Picture, level.Look, Spyro2Looks.LiquidKinds(data.Textures.Count, data.Sectors, data.Collision, data.GroundKinds));
        level.Objects.AddRange(data.Objects.Select(o => o.Position));
        return level;
    }

    /// <summary>The random level of a name as its tab makes it, with the numbers of its making.</summary>
    internal static (RandomLevelResult Made, RandomLevelOptions Options) Make(string game, string host, long seed, LevelStyle? style, LevelSize size, string? look, LevelCatalog catalog, long? gameSeed = null, int place = 0, int turn = 0)
    {
        var looks = RandomLevelCases.Looks();
        RandomLevelOptions options;
        if (gameSeed is { } g)
        {
            var levels = new[] { place };
            var recipe = new RandomGameOptions
            {
                Seed = g, Looks = LookGames.AllGames, Kinds = LookGames.AllGames, Swimming = false, Levels = levels, BothGamesObjects = true, AllGamesObjects = true, GemSource = RandomGemSource.Mixed,
                Sources = new(SourceGames.All, SourceGames.All, SourceGames.All, SourceGames.All, SourceGames.All, SourceGames.All, SourceGames.All, BonusAssets.None, true),
                Size = game == "y3" ? size : null,
            };
            var asked = game switch
            {
                "s1" => RandomGamePlanner.LevelOptions(recipe, RandomGameSlots.Find(place)!),
                "s2" => RandomGamePlanner.Spyro2LevelOptions(recipe, place),
                _ => YotdRandomGame.GroundOptions(recipe, place),
            };
            options = RandomGameDeal.Deal(recipe, [(place, asked)], looks)[0].Options;
        }
        else options = new RandomLevelOptions { Seed = seed, Style = style, Size = size, Theme = look, Swimming = false, Kinds = LookGames.AllGames };
        // (A level whose doorways did not fit: the next seed, as the Year of the Dragon tab's Random Game goes on.)
        if (turn > 0) options = options with { Seed = options.Seed + 7919L * turn };
        PictureCarriers? carriers = null;
        if (game == "s2")
        {
            var level = Spyro2Levels.Find(host);
            var grounds = Spyro2TerrainMap.Read(S2, level).Grounds;
            options = Spyro.Editor.RandomLevelSmoke.PaintHosts.S2(options, level, grounds);
        }
        else if (game == "y3")
        {
            var level = YearOfTheDragonLevels.Find(host);
            byte[] entry = YearOfTheDragonLevels.ReadEntry(Y3, level);
            options = Spyro.Editor.RandomLevelSmoke.PaintHosts.Y3(options, level, YearOfTheDragonTerrainCompiler.Grounds(level, entry, YearOfTheDragonTerrainCompiler.Terrain(level, entry)));
        }
        else carriers = Carriers(catalog);
        // (A Spyro the Dragon level that goes on a disc is made as the window makes it: its landing place and its size are checked, and another
        // plan or a smaller one is taken when they do not do. The other two games' windows leave that to their own Create BIN.)
        Spyro.Editor.Core.Exporting.DistantGround.Off = Environment.GetEnvironmentVariable("PAINT_ALONE") == "1"; // (each part's distant copy made alone, as 1.0.4 did)
        bool compile = game == "s1" && Environment.GetEnvironmentVariable("PAINT_BIN") is { Length: > 0 };
        return (RandomLevelGenerator.Generate(options, catalog, carriers, compile: compile, source: RandomLevelCases.LookSource(), scenery: RandomLevelCases.Scenery(), looks: looks), options);
    }

    private static readonly Lock Gate = new();
    private static Spyro2Disc? _s2; private static YearOfTheDragonDisc? _y3; private static PictureCarriers? _carriers;
    private static Spyro2Disc S2 { get { lock (Gate) return _s2 ??= new(Env("PAINT_S2")); } }
    private static YearOfTheDragonDisc Y3 { get { lock (Gate) return _y3 ??= new(Env("PAINT_Y3")); } }
    private static PictureCarriers Carriers(LevelCatalog catalog)
    {
        lock (Gate)
        {
            string disc = Env("PAINT_S1");
            Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "paint-study-pictures"));
            return _carriers ??= new([.. Spyro.Editor.Core.Crash.CrashLevelPictures.Carriers(new UniversalSourceLibrary(disc, catalog), catalog, catalog.Levels.Select(l => l.Key), disc).Select(c => (c.Wad, c.Id))],
                Path.Combine(Path.GetTempPath(), "paint-study-pictures"));
        }
    }

    /// <summary>Writes a Spyro the Dragon level as a playable image (Program's exporter: in Stone Hill's place, where New Game starts).</summary>
    internal static Func<RandomLevelResult, string, Task>? ExportS1;

    /// <summary>What real Spyro 2 and Year of the Dragon levels keep in a near face's two colour tables, by how dark its texture is.</summary>
    private static void Tables()
    {
        double Lum(ColorRgba c) => 0.299 * c.R + 0.587 * c.G + 0.114 * c.B;
        void Say(string name, IReadOnlyList<YotdSector> sectors, Func<int, Rgba32[]> picture)
        {
            var averages = new Dictionary<int, double>(); var rows = new List<(double Texture, double Ratio)>();
            foreach (var f in sectors.SelectMany(s => s.NearFaces))
            {
                if (!averages.TryGetValue(f.Texture, out double a)) { try { a = picture(f.Texture).Where(c => c.A > 0).Select(c => Lum(new(c.R, c.G, c.B))).DefaultIfEmpty(0).Average(); } catch (Exception e) when (e is InvalidDataException or ArgumentException or KeyNotFoundException) { a = 0; } averages[f.Texture] = a; }
                double near = f.Near.Average(Lum), far = f.Far.Average(Lum); if (a > 0 && near > 24) rows.Add((a / 128, far / near));
            }
            double Middle(IEnumerable<double> v) { var l = v.Order().ToList(); return l.Count == 0 ? double.NaN : l[l.Count / 2]; }
            Console.WriteLine($"{name}: {rows.Count} faces; far over near / texture over 128: " + string.Join(", ", new[] { (0, .62), (.62, .98), (.98, 9.0) }.Select(b => { var of = rows.Where(r => r.Texture >= b.Item1 && r.Texture < b.Item2).ToList(); return $"{Middle(of.Select(r => r.Ratio)):0.00} / {Middle(of.Select(r => r.Texture)):0.00} ({of.Count})"; })));
        }
        foreach (string key in new[] { "Glimmer", "Idol Springs", "Colossus", "Hurricos" }) { var d = Spyro2LevelData.Read(S2, Spyro2Levels.Find(key)); Say("spyro 2 " + key, d.Sectors, d.Picture); }
        foreach (int i in new[] { 1, 3, 10 }) { var d = YearOfTheDragonLevelData.Read(Y3, YearOfTheDragonLevels.All[i]); Say("yotd " + d.Level.Name, d.Sectors, d.Picture); }
    }

    /// <summary>PAINT_FAR=1: per texture, the colour a face is drawn in from afar (untextured) beside its texture's own colour
    /// times its light, as made and as Create BIN reads the project back.</summary>
    private static void FarCopies(string name, SceneDocument scene, LevelCatalog catalog)
    {
        string disc = Env("PAINT_S1");
        var averages = new Dictionary<AuthoredMaterial, ColorRgba?>();
        ColorRgba? Average(AuthoredMaterial m) => averages.TryGetValue(m, out var a) ? a : averages[m] = Spyro.Editor.Core.Exporting.NativeAuthoredFarColors.Average(disc, m);
        var bound = scene with { LevelSourceEntry = key => catalog.FindByKey(key)!.SourceWadEntry };
        foreach (var (what, document) in new[] { ("made", scene), ("read back", bound.Capture(bound.ProjectGeometry(), [])) })
        {
            var drawn = Spyro.Editor.Core.Exporting.NativeAuthoredFarColors.Derive(document, Average);
            foreach (var of in drawn.Surfaces.Where(s => s.Material != null).GroupBy(s => (s.Material!.SourceWadEntry, s.Material.TextureId, Own: s.Material.Image != null)).OrderBy(g => g.Key.SourceWadEntry).ThenBy(g => g.Key.TextureId))
            {
                int none = 0, unlike = 0; double wanted = 0, shown = 0;
                foreach (var s in of)
                {
                    var near = s.NearColors ?? [s.Color]; var far = s.DistantColors ?? s.FarColors ?? near; if (s.DistantColors == null) none++;
                    if (Average(s.Material!) is not { } a) continue;
                    double w = near.Average(c => (c.R * a.R + c.G * a.G + c.B * a.B) / 384.0), d = far.Average(c => (c.R + c.G + c.B) / 3.0); wanted += w; shown += d; if (Math.Abs(w - d) > 20) unlike++;
                }
                if (none + unlike > 0) Console.WriteLine($"{name} {what}: texture {of.Key.SourceWadEntry}:{of.Key.TextureId}{(of.Key.Own ? " own picture" : "")} {of.Count()} faces, {none} without a distant colour, {unlike} unlike; wanted {wanted / of.Count():0} drawn {shown / of.Count():0}");
            }
            Console.WriteLine($"{name} {what}: {drawn.Surfaces.Count} faces checked");
            if (Environment.GetEnvironmentVariable("PAINT_MESH") is { } dump && what == "made")
                File.WriteAllBytes(dump, Spyro.Editor.Core.Exporting.NativeAuthoredMesh.Compile(drawn, [.. drawn.Surfaces.Select(s => s.Material).OfType<AuthoredMaterial>().Distinct()]));
        }
    }

    private static Level Ours(string game, string host, string name, LevelCatalog catalog, Func<(RandomLevelResult Made, RandomLevelOptions Options)> make)
    {
        var (made, options) = make();
        if (Environment.GetEnvironmentVariable("PAINT_SAY") == "1")
            Console.WriteLine($"{name}: seed {options.Seed} {options.Style} {options.Size} {options.Theme} {options.Layout} doorways {options.Doorways} kept {made.Doorways.Count}: {made.Scene.Name}, {made.Scene.Surfaces.Count} faces");
        string title = $"{made.Scene.Name} {made.Report.Theme} {made.Report.Style} {made.Report.Layout} {options.Size}";
        string? bins = Environment.GetEnvironmentVariable("PAINT_BIN");
        Level level; string size = "";
        if (game == "s1")
        {
            if (bins != null && ExportS1 != null) ExportS1(made, ImageFor(bins, name)).GetAwaiter().GetResult();
            if (Environment.GetEnvironmentVariable("PAINT_FAR") == "1") lock (QuadUv) FarCopies(name, made.Scene, catalog);
            if (Environment.GetEnvironmentVariable("PAINT_SIZE") == "1")
                lock (QuadUv)
                {
                    byte[] bundle = Spyro.Editor.Core.Exporting.NativeAuthoredMesh.Compile(made.Scene, [.. made.Scene.Surfaces.Select(s => s.Material).OfType<AuthoredMaterial>().Distinct()]);
                    size = $"SIZE {bundle.Length:N0} bytes, {Spyro.Editor.Core.Exporting.NativeAuthoredMeshRenderer.LastReport.Sectors} sectors, far copies {Spyro.Editor.Core.Exporting.NativeAuthoredMeshRenderer.LastFarReport.Supplied}+{Spyro.Editor.Core.Exporting.NativeAuthoredMeshRenderer.LastFarReport.Simplified}";
                }
            level = new Level { Name = name, Game = "s1", Look = made.Report.Theme, Start = made.Scene.Spawn, Heading = made.Scene.Heading, Sky = made.Scene.SkyColor };
            var keys = catalog.Levels.GroupBy(l => l.SourceWadEntry).ToDictionary(x => x.Key, x => x.First().Key);
            var ids = new Dictionary<string, int>();
            var own = made.Pictures.GroupBy(q => q.Path).ToDictionary(q => q.Key, q => q.First().Pixels);
            foreach (var s in made.Scene.Surfaces)
            {
                string key = s.Material is { } m ? $"{m.SourceWadEntry}:{m.TextureId}:{m.Image}" : $"flat";
                if (!ids.TryGetValue(key, out int id))
                {
                    ids[key] = id = ids.Count;
                    if (s.Material is not { } mat) level.Pictures[id] = new([new(128, 128, 128, 255)], 1, 1, TextureRole.Unknown, "flat");
                    else if (mat.Image is { } image && own.TryGetValue(image, out var drawn)) level.Pictures[id] = new(drawn, 64, 64, TextureRole.Unknown, Path.GetFileNameWithoutExtension(image));
                    else if (mat.Image is { } file) { var px = PngRgbaImage.ReadRgba(file, out int w, out int h); level.Pictures[id] = new(px, w, h, TextureRole.Unknown, Path.GetFileNameWithoutExtension(file)); }
                    else level.Pictures[id] = S1Picture(keys[mat.SourceWadEntry], mat.TextureId);
                }
                level.Faces.Add(new(s.Vertices, s.Vertices.Length == 4 ? QuadUv : TriUv, s.NearColors ?? [.. s.Vertices.Select(_ => s.Color)], id, s.TwoSided, s.FrontReversed)
                    { Liquid = TextureNature.LiquidOf(s.Kind) != null || s.Job is SurfaceRole.Water or SurfaceRole.Lava or SurfaceRole.Goo, Part = s.Group ?? s.Job?.ToString() });
            }
        }
        else if (game == "s2")
        {
            var target = Spyro2Levels.Find(host);
            var compiled = Spyro2TerrainCompiler.Compile(S2, target, made.Scene, new Spyro2TerrainCompileOptions
            {
                MaterialColour = Spyro2CrossoverScenes.Spyro1Colours(catalog), Water = Spyro2WaterRule.Swim, Name = $"a random level ({made.Scene.Name}, seed {options.Seed})",
                MaterialPicture = Spyro2TerrainCompiler.Pictures(Env("PAINT_S1")), Doorways = Spyro2Homeworlds.Takes(target) ? Spyro2Homeworlds.PlacesFor(made, Spyro2Homeworlds.Places(target)) : null,
            });
            var edits = new Spyro2Edits(); var mine = edits.For(target);
            compiled.ApplyTo(mine);
            level = FromS2(Spyro2Export.Preview(S2, target, mine).Level, name);
            level.Look = made.Report.Theme;
            level.Note = string.Join(" ", compiled.Report.Notes);
            if (bins != null) Spyro2Export.Build(Env("PAINT_S2"), edits, ImageFor(bins, name));
        }
        else
        {
            var target = YearOfTheDragonLevels.Find(host);
            var compiled = YearOfTheDragonTerrainCompiler.Compile(Y3, target, made.Scene, new YotdTerrainCompileOptions
            {
                MaterialColour = Spyro2CrossoverScenes.Spyro1Colours(catalog), Seed = options.Seed, Name = $"a random level ({made.Scene.Name}, seed {options.Seed})",
                Doorways = YearOfTheDragonSubDoorways.Places(target, made), EverythingNew = true, MaterialPicture = Spyro2TerrainCompiler.Pictures(Env("PAINT_S1")),
            });
            var edits = new YotdEdits();
            compiled.ApplyTo(edits.For(new YearOfTheDragonArea(target, 0)));
            var written = YearOfTheDragonExport.Preview(Y3, target, edits.OfLevel(target.Index));
            level = FromY3(YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(target, 0), written.Entry), target.Name, name);
            level.Look = made.Report.Theme;
            level.Note = string.Join(" ", compiled.Report.Notes);
            if (bins != null) YearOfTheDragonExport.Build(Env("PAINT_Y3"), edits, ImageFor(bins, name));
        }
        level.Ours = true;
        // (Rooms in the planner's order; into each by the way nearest the room before it.)
        // (A host's level is laid where its own was: moved by as much as the start.)
        Vector3f before = made.Scene.Spawn, start = made.Scene.Spawn;
        Vector3f Moved(Vector3f p) => new(p.X + level.Start.X - start.X, p.Y + level.Start.Y - start.Y, p.Z + level.Start.Z - start.Z);
        foreach (var room in (made.Scene.Design ?? []).Where(s => s.Kind == "mouth").GroupBy(s => s.Room).OrderBy(g => g.Key))
        {
            var way = room.MinBy(s => D2(s.At, before))!; level.Rooms.Add((Moved(way.At), Moved(way.Toward))); before = way.Toward;
        }
        if (size.Length > 0) Console.WriteLine($"{name}: {size}");
        level.Note = title + (level.Note.Length > 0 ? " | " + level.Note : "") + " | " + string.Join(" ", made.Report.Notes);
        return level;
    }

    internal static Level Load(string spec, LevelCatalog catalog)
    {
        string[] a = spec.Split(':');
        switch (a[0])
        {
            case "real" when a[1] == "s1": return RealS1(a[2]);
            case "real" when a[1] == "s2": return FromS2(Spyro2LevelData.Read(S2, Spyro2Levels.Find(a[2])), a[2]);
            case "real":
            {
                var level = YearOfTheDragonLevels.Find(a[2]);
                return FromY3(YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(level, 0), YearOfTheDragonLevels.ReadEntry(Y3, level)), a[2], a[2]);
            }
            case "game":
            {
                int place = int.Parse(a[3]);
                string host = a[1] switch { "s2" => Spyro2Levels.All[place].Name, "y3" => YearOfTheDragonLevels.All[place].Name, _ => "-" };
                for (int turn = 0; ; turn++)
                    try { return Ours(a[1], host, spec, catalog, () => Make(a[1], host, 0, null, a.Length > 4 ? Enum.Parse<LevelSize>(a[4]) : LevelSize.Small, null, catalog, long.Parse(a[2]), place, turn)); }
                    catch (InvalidDataException) when (a[1] == "y3" && turn < 6) { }
            }
            case "ours":
            {
                string? look = a.Length > 6 && a[6] != "-" ? string.Join(':', a[6..]) : null;
                return Ours(a[1], a[2], spec, catalog, () => Make(a[1], a[2], long.Parse(a[3]), a[4] == "-" ? null : Enum.Parse<LevelStyle>(a[4]), Enum.Parse<LevelSize>(a[5]), look, catalog));
            }
            default: throw new ArgumentException($"Not a level: {spec}");
        }
    }

    // ---- rays ----

    /// <summary>The level's triangles by 128-unit square, for rays between the camera, Spyro and the walls.</summary>
    internal sealed class Rays
    {
        private const float Cell = 128;
        private readonly Dictionary<(int, int), List<int>> _cells = [];
        private readonly List<(int Face, int A, int B, int C)> _tris = [];
        private readonly List<Drawn> _faces;
        public Rays(List<Drawn> faces)
        {
            _faces = faces;
            for (int f = 0; f < faces.Count; f++)
            {
                var p = faces[f].P;
                for (int t = 1; t + 1 < p.Length; t++)
                {
                    int id = _tris.Count; _tris.Add((f, 0, t, t + 1));
                    float x0 = Math.Min(p[0].X, Math.Min(p[t].X, p[t + 1].X)), x1 = Math.Max(p[0].X, Math.Max(p[t].X, p[t + 1].X));
                    float y0 = Math.Min(p[0].Y, Math.Min(p[t].Y, p[t + 1].Y)), y1 = Math.Max(p[0].Y, Math.Max(p[t].Y, p[t + 1].Y));
                    for (int i = (int)MathF.Floor(x0 / Cell); i <= (int)MathF.Floor(x1 / Cell); i++)
                        for (int j = (int)MathF.Floor(y0 / Cell); j <= (int)MathF.Floor(y1 / Cell); j++)
                        { if (!_cells.TryGetValue((i, j), out var l)) _cells[(i, j)] = l = []; l.Add(id); }
                }
            }
        }
        public readonly record struct Hit(float T, int Face, float Wa, float Wb, float Wc, int A, int B, int C);
        /// <summary>The nearest face on the way from <paramref name="o"/> along <paramref name="d"/> up to <paramref name="far"/>.</summary>
        public Hit? Cast(Vector3f o, Vector3f d, float far, Func<Drawn, bool>? only = null)
        {
            Hit? best = null; float bestT = far;
            var seen = new HashSet<int>();
            float l = MathF.Sqrt(d.X * d.X + d.Y * d.Y); float step = l < 1e-6f ? far : Cell * 0.5f / l;
            for (float s = 0; s <= bestT + step; s += step)
            {
                int ci = (int)MathF.Floor((o.X + d.X * s) / Cell), cj = (int)MathF.Floor((o.Y + d.Y * s) / Cell);
                for (int i = ci - 1; i <= ci + 1; i++) for (int j = cj - 1; j <= cj + 1; j++)
                {
                    if (!seen.Add(i * 100003 + j) || !_cells.TryGetValue((i, j), out var list)) continue;
                    foreach (int id in list)
                    {
                        var (f, a, b, c) = _tris[id]; var face = _faces[f];
                        if (only != null && !only(face)) continue;
                        var A = face.P[a]; var B = face.P[b]; var C = face.P[c];
                        float e1x = B.X - A.X, e1y = B.Y - A.Y, e1z = B.Z - A.Z, e2x = C.X - A.X, e2y = C.Y - A.Y, e2z = C.Z - A.Z;
                        float px = d.Y * e2z - d.Z * e2y, py = d.Z * e2x - d.X * e2z, pz = d.X * e2y - d.Y * e2x;
                        float det = e1x * px + e1y * py + e1z * pz; if (MathF.Abs(det) < 1e-6f) continue;
                        float tx = o.X - A.X, ty = o.Y - A.Y, tz = o.Z - A.Z;
                        float u = (tx * px + ty * py + tz * pz) / det; if (u < -1e-4f || u > 1.0001f) continue;
                        float qx = ty * e1z - tz * e1y, qy = tz * e1x - tx * e1z, qz = tx * e1y - ty * e1x;
                        float v = (d.X * qx + d.Y * qy + d.Z * qz) / det; if (v < -1e-4f || u + v > 1.0001f) continue;
                        float t = (e2x * qx + e2y * qy + e2z * qz) / det;
                        if (t > 0.01f && t < bestT) { bestT = t; best = new(t, f, 1 - u - v, u, v, a, b, c); }
                    }
                }
            }
            return best;
        }
    }

    // ---- pictures ----

    internal sealed class View { public Vector3f Spot; public int Heading; public int W, H; public required int[] Face; public required float[] Depth; public required byte[] Rgb; }

    internal static View Render(Level level, Vector3f eye, Vector3f at, int w, int h, double fov = 62)
    {
        var view = new View { W = w, H = h, Face = new int[w * h], Depth = new float[w * h], Rgb = new byte[w * h * 3] };
        Array.Fill(view.Face, -1); Array.Fill(view.Depth, float.MaxValue);
        for (int i = 0; i < w * h; i++) { view.Rgb[3 * i] = level.Sky.R; view.Rgb[3 * i + 1] = level.Sky.G; view.Rgb[3 * i + 2] = level.Sky.B; }
        double fx = at.X - eye.X, fy = at.Y - eye.Y, fz = at.Z - eye.Z, fl = Math.Sqrt(fx * fx + fy * fy + fz * fz); fx /= fl; fy /= fl; fz /= fl;
        double rx = fy, ry = -fx, rl = Math.Sqrt(rx * rx + ry * ry); rx /= rl; ry /= rl;
        double ux = ry * fz, uy = -rx * fz, uz = rx * fy - ry * fx;
        double focal = w / 2.0 / Math.Tan(fov * Math.PI / 360);
        const double Near = 12;
        for (int f = 0; f < level.Faces.Count; f++)
        {
            var face = level.Faces[f];
            if (!face.TwoSided)
            {
                // (As the games do: a four-cornered face is drawn when either half of it, cut from its second corner to its
                // last, shows its front.)
                bool Front(Vector3f a, Vector3f b, Vector3f c)
                {
                    var n = LevelPaint.Normal([a, b, c]); double side = ((double)eye.X - a.X) * n.X + ((double)eye.Y - a.Y) * n.Y + ((double)eye.Z - a.Z) * n.Z;
                    return face.Flip ? side < 0 : side > 0;
                }
                if (face.P.Length == 4 ? !Front(face.P[0], face.P[1], face.P[3]) && !Front(face.P[1], face.P[2], face.P[3]) : !Front(face.P[0], face.P[1], face.P[2])) continue;
            }
            var verts = new List<double[]>(6);
            for (int k = 0; k < face.P.Length; k++)
            {
                double x = face.P[k].X - eye.X, y = face.P[k].Y - eye.Y, z = face.P[k].Z - eye.Z;
                verts.Add([x * rx + y * ry, x * ux + y * uy + z * uz, x * fx + y * fy + z * fz, face.Uv[k].U, face.Uv[k].V, face.C[k].R, face.C[k].G, face.C[k].B]);
            }
            if (verts.All(v => v[2] < Near)) continue;
            if (verts.Any(v => v[2] < Near))
            {
                var cut = new List<double[]>();
                for (int k = 0; k < verts.Count; k++)
                {
                    var a = verts[k]; var b = verts[(k + 1) % verts.Count];
                    if (a[2] >= Near) cut.Add(a);
                    if (a[2] >= Near != b[2] >= Near) { double t = (Near - a[2]) / (b[2] - a[2]); cut.Add([.. a.Zip(b, (p, q) => p + (q - p) * t)]); }
                }
                verts = cut;
            }
            if (verts.Count < 3) continue;
            var tex = level.Pictures[face.Texture];
            var s = verts.Select(v => (X: w / 2.0 + v[0] * focal / v[2], Y: h / 2.0 - v[1] * focal / v[2], V: v)).ToArray();
            if (s.Length == 4) { Tri(view, s[0], s[1], s[3], tex, f); Tri(view, s[1], s[2], s[3], tex, f); }
            else for (int t = 1; t + 1 < s.Length; t++) Tri(view, s[0], s[t], s[t + 1], tex, f);
        }
        return view;
    }

    private static void Tri(View view, (double X, double Y, double[] V) a, (double X, double Y, double[] V) b, (double X, double Y, double[] V) c, Picture tex, int face)
    {
        int x0 = Math.Max(0, (int)Math.Floor(Math.Min(a.X, Math.Min(b.X, c.X)))), x1 = Math.Min(view.W - 1, (int)Math.Ceiling(Math.Max(a.X, Math.Max(b.X, c.X))));
        int y0 = Math.Max(0, (int)Math.Floor(Math.Min(a.Y, Math.Min(b.Y, c.Y)))), y1 = Math.Min(view.H - 1, (int)Math.Ceiling(Math.Max(a.Y, Math.Max(b.Y, c.Y))));
        double den = (b.Y - c.Y) * (a.X - c.X) + (c.X - b.X) * (a.Y - c.Y); if (Math.Abs(den) < 1e-9) return;
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                double px = x + 0.5, py = y + 0.5;
                double wa = ((b.Y - c.Y) * (px - c.X) + (c.X - b.X) * (py - c.Y)) / den, wb = ((c.Y - a.Y) * (px - c.X) + (a.X - c.X) * (py - c.Y)) / den, wc = 1 - wa - wb;
                if (wa < 0 || wb < 0 || wc < 0) continue;
                // (Perspective-right: the game cuts near faces small, which comes to the same.)
                double ia = wa / a.V[2], ib = wb / b.V[2], ic = wc / c.V[2], sum = ia + ib + ic, depth = 1 / sum;
                int i = y * view.W + x;
                if (depth >= view.Depth[i]) continue;
                ia /= sum; ib /= sum; ic /= sum;
                int tu = Math.Clamp((int)((ia * a.V[3] + ib * b.V[3] + ic * c.V[3]) * tex.Width), 0, tex.Width - 1), tv = Math.Clamp((int)((ia * a.V[4] + ib * b.V[4] + ic * c.V[4]) * tex.Height), 0, tex.Height - 1);
                var t = tex.Pixels[tv * tex.Width + tu];
                if (t.A == 0 && tex.Role != TextureRole.Liquid) continue;
                view.Depth[i] = (float)depth; view.Face[i] = face;
                view.Rgb[3 * i] = (byte)Math.Clamp(t.R * (ia * a.V[5] + ib * b.V[5] + ic * c.V[5]) / 128, 0, 255);
                view.Rgb[3 * i + 1] = (byte)Math.Clamp(t.G * (ia * a.V[6] + ib * b.V[6] + ic * c.V[6]) / 128, 0, 255);
                view.Rgb[3 * i + 2] = (byte)Math.Clamp(t.B * (ia * a.V[7] + ib * b.V[7] + ic * c.V[7]) / 128, 0, 255);
            }
    }

    // ---- the numbers ----

    private static double Lum(double r, double g, double b) => 0.299 * r + 0.587 * g + 0.114 * b;
    private static double Sat(double r, double g, double b) { double hi = Math.Max(r, Math.Max(g, b)), lo = Math.Min(r, Math.Min(g, b)); return hi < 1 ? 0 : (hi - lo) / hi; }
    private static double Hue(double r, double g, double b) => Math.Atan2(Math.Sqrt(3) * (g - b), 2 * r - g - b);
    private static double Median(List<double> v) { if (v.Count == 0) return double.NaN; v.Sort(); return v[v.Count / 2]; }
    private static double Mean(IEnumerable<double> v) { double s = 0; int n = 0; foreach (double x in v) if (!double.IsNaN(x)) { s += x; n++; } return n == 0 ? double.NaN : s / n; }
    /// <summary>How far hues spread (degrees), each weighed by its colourfulness.</summary>
    private static double HueSpread(IEnumerable<(double R, double G, double B)> colours)
    {
        double x = 0, y = 0, w = 0;
        foreach (var (r, g, b) in colours) { double c = Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b)), h = Hue(r, g, b); x += c * Math.Cos(h); y += c * Math.Sin(h); w += c; }
        if (w < 1) return 0;
        double R = Math.Clamp(Math.Sqrt(x * x + y * y) / w, 1e-6, 1);
        return Math.Sqrt(-2 * Math.Log(R)) * 180 / Math.PI;
    }

    internal static readonly (string Key, string Words)[] Columns =
    [
        ("sky", "% of a view that is sky"), ("wall", "% walls"), ("floor", "% floors"), ("wallL", "walls' brightness 0-255"), ("wallS", "walls' colourfulness %"), ("wallDark", "% of wall seen darker than 40"),
        ("wallTex", "texture seen on walls (spread of brightness in 8x8 squares)"), ("floorL", "floors' brightness"), ("floorS", "floors' colourfulness %"), ("floorTex", "texture seen on floors"),
        ("flat", "% of a view's land that is its one commonest colour"), ("hue", "hue spread in a view (degrees)"), ("texs", "textures in a view"),
        ("pHueW", "hue spread of the light on one wall texture"), ("pHueF", "hue spread of the light on one floor texture"), ("pLumW", "spread of the light's brightness on walls, % of mean"), ("pLumF", "the same on floors"),
        ("driftH", "hue change between places of one floor texture"), ("footTop", "wall light at the foot / at the top"), ("near", "floor light by a wall / in the open"),
        ("height", "wall height (middle)"), ("lean", "wall lean (degrees)"), ("bands", "textures up a wall"), ("trims", "% of walls whose top part is another texture"),
        ("tileW", "units per picture on walls"), ("stretchW", "stretch on walls"), ("tileF", "units per picture on floors"),
    ];

    internal static (Dictionary<string, double> Numbers, List<View> Views, List<string> Lines) Study(Level level, int spots, int w = 320, int h = 240)
    {
        var faces = level.Faces;
        var rays = new Rays(faces);
        static bool Solid(Drawn f) => !f.Liquid;
        // The play floor: where Spyro walks from the start.
        var scene = SceneDocument.New("study") with
        {
            Spawn = level.Start,
            Surfaces = [.. faces.Where(f => f.Class == 'f').Select((f, i) => new AuthoredSurface($"f{i}", f.P, new(128, 128, 128), null) { TwoSided = f.TwoSided, FrontReversed = f.Flip })],
        };
        var grid = new LevelFill.FloorGrid(scene);
        var walk = grid.Walk(level.Start);
        var floor = walk.OrderBy(x => x.Value).ThenBy(x => x.Key.X).ThenBy(x => x.Key.Y).Select(x => grid.Point(x.Key)).ToList();
        if (!level.Ours)
        {
            // One of the games' own: the floors its objects stand on too (it has doors, whirlwinds and flights to them).
            var all = walk.Keys.ToHashSet();
            foreach (var o in level.Objects)
            {
                if (rays.Cast(o with { Z = o.Z + 40 }, new(0, 0, -1), 240, Solid) is not { } below || faces[below.Face].Class != 'f') continue;
                var at = grid.Nearest(o with { Z = o.Z + 40 - below.T });
                if (!all.Contains(at)) all.UnionWith(grid.Walk(o with { Z = o.Z + 40 - below.T }).Keys);
            }
            floor = [.. all.OrderBy(x => x.X).ThenBy(x => x.Y).ThenBy(x => x.Layer).Select(grid.Point)];
        }
        if (floor.Count == 0) throw new InvalidDataException($"{level.Name} has no floor to stand on.");
        // (Not on a ledge's or a hill's rim, looking out over nothing: floor 260 units off on most sides, about as high.)
        int Beside(Vector3f p) => Enumerable.Range(0, 8).Count(k => rays.Cast(new(p.X + 260 * (float)Math.Cos(k * Math.PI / 4), p.Y + 260 * (float)Math.Sin(k * Math.PI / 4), p.Z + 130), new(0, 0, -1), 260, Solid) is { } f && faces[f.Face].Class == 'f');
        static bool RockTop(string? part) => part is not null && Enum.TryParse<SurfaceRole>(part, out var role) && TextureNature.IsRockJob(role);
        var inside = floor.Where(p => Beside(p) >= 6 && !(level.Ours && rays.Cast(p with { Z = p.Z + 30 }, new(0, 0, -1), 80, Solid) is { } u && RockTop(faces[u.Face].Part))).ToList();
        if (inside.Count >= 40) floor = inside;
        // Spots far from each other, the start first.
        var chosen = new List<Vector3f> { floor.MinBy(p => D2(p, level.Start)) };
        var dist = floor.Select(p => D2(p, chosen[0])).ToArray();
        while (chosen.Count < spots && chosen.Count < floor.Count)
        {
            int k = Array.IndexOf(dist, dist.Max()); chosen.Add(floor[k]);
            for (int i = 0; i < dist.Length; i++) dist[i] = Math.Min(dist[i], D2(floor[i], floor[k]));
        }
        // PAINT_WAY=1: how often a sharp low step (24-130 up or down within 30) crosses the way from room to room.
        if (Environment.GetEnvironmentVariable("PAINT_WAY") == "1" && level.Ours)
        {
            int steps = 0; double length = 0; Vector3f? before = null; var at = new List<string>();
            foreach (var (way, toward) in level.Rooms)
                foreach (var (a, b) in new[] { (before ?? way, way), (way, toward) })
                {
                    double leg = Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y)); if (leg < 30) continue;
                    float? last = null; int stops = (int)(leg / 30); before = toward;
                    for (int k = 0; k <= stops; k++)
                    {
                        float x = a.X + (b.X - a.X) * k / stops, y = a.Y + (b.Y - a.Y) * k / stops, z = a.Z + (b.Z - a.Z) * k / stops;
                        float? here = rays.Cast(new(x, y, z + 220), new(0, 0, -1), 600, Solid) is { } under && faces[under.Face].Class == 'f' ? z + 220 - under.T : null;
                        if (here is { } level1 && last is { } level0) { length += 30; if (Math.Abs(level1 - level0) is >= 24 and <= 130) { steps++; at.Add($"{x:0},{y:0} {level1 - level0:+0;-0}"); } }
                        last = here;
                    }
                }
            Console.WriteLine($"WAY {level.Name}: {steps} sharp low steps in {length:0} units = one every {(steps == 0 ? length : length / steps):0}: {string.Join("; ", at)}");
        }
        // Given places (PAINT_SPOT_FILE: x, y, z, heading each, as a study writes them), or the start and rooms along the way
        // (PAINT_ROUTE): the same places before and after a change.
        List<(Vector3f At, double Angle)>? places = null;
        if (Environment.GetEnvironmentVariable("PAINT_SPOT_FILE") is { Length: > 0 } given)
            places = [.. System.Text.Json.JsonSerializer.Deserialize<float[][]>(File.ReadAllText(given))!.Select(p => (new Vector3f(p[0], p[1], p[2]), p[3] * Math.PI / 128))];
        else if (Environment.GetEnvironmentVariable("PAINT_ROUTE") is { Length: > 0 } && level.Ours)
        {
            places = [(level.Start, level.Heading * Math.PI / 128)];
            var good = new List<(Vector3f, double)>();
            foreach (var (way, toward) in level.Rooms)
            {
                double a = Math.Atan2(toward.Y - way.Y, toward.X - way.X), far = Math.Sqrt(D2(way, toward)); if (far < 120) continue;
                foreach (double share in new[] { 0.5, 0.3, 0.75 })
                {
                    float x = (float)(way.X + (toward.X - way.X) * share), y = (float)(way.Y + (toward.Y - way.Y) * share), z = way.Z + (toward.Z - way.Z) * (float)share;
                    if (rays.Cast(new(x, y, z + 160), new(0, 0, -1), 500, Solid) is not { } under || faces[under.Face].Class != 'f') continue;
                    var at = new Vector3f(x, y, z + 160 - under.T);
                    if (D2(at, level.Start) < 700 * 700 || (rays.Cast(at with { Z = at.Z + 120 }, new((float)Math.Cos(a), (float)Math.Sin(a), 0), 700, Solid)?.T ?? 700) < 600) continue;
                    good.Add((at, a)); break;
                }
            }
            for (int k = 1; k < spots && good.Count > 0; k++) places.Add(good[Math.Min(good.Count - 1, good.Count * k / spots)]);
            places = [.. places.Distinct()];
        }
        if (places != null) chosen = [.. places.Select(p => p.At)];
        var views = new List<View>(); var per = new List<Dictionary<string, double>>();
        var lights = new Dictionary<(int, char), List<(double R, double G, double B)>>();
        for (int at = 0; at < chosen.Count; at++)
        {
            var spot = chosen[at];
            // Spyro looks the longest free way (and, from every other spot, the way square to it too).
            float best = -1; double angle = 0;
            for (int k = 0; k < 16; k++)
            {
                double a = k * Math.PI / 8;
                float d = rays.Cast(spot with { Z = spot.Z + 120 }, new((float)Math.Cos(a), (float)Math.Sin(a), 0), 3000, Solid)?.T ?? 3000;
                // (Over floor for a few steps: the emulator walks Spyro that way before its picture.)
                for (int far = 150; far <= 600 && d > 0; far += 150)
                    if (rays.Cast(new(spot.X + far * (float)Math.Cos(a), spot.Y + far * (float)Math.Sin(a), spot.Z + 200), new(0, 0, -1), 420, Solid) is not { } under || faces[under.Face].Class != 'f') d = Math.Min(d, far);
                if (d > best) { best = d; angle = a; }
            }
            foreach (double a in places != null ? [places[at].Angle] : at % 2 == 0 ? new[] { angle, angle + Math.PI / 2 } : [angle])
            {
                float hx = (float)Math.Cos(a), hy = (float)Math.Sin(a);
                var from = spot with { Z = spot.Z + 110 };
                var back = new Vector3f(-hx * 330, -hy * 330, 80);
                float free = rays.Cast(from, back, 1, Solid)?.T ?? 1; free = free < 1 ? free * 0.85f : 1;
                var eye = new Vector3f(from.X + back.X * free, from.Y + back.Y * free, from.Z + back.Z * free);
                var view = Render(level, eye, new(spot.X + hx * 260, spot.Y + hy * 260, spot.Z + 70), w, h);
                view.Spot = spot; view.Heading = (int)Math.Round(a * 128 / Math.PI) & 255; views.Add(view); per.Add(Look(level, view));
            }
        }
        var n = new Dictionary<string, double>();
        foreach (string key in new[] { "sky", "wall", "floor", "wallL", "wallS", "wallDark", "wallTex", "floorL", "floorS", "floorTex", "flat", "hue", "texs" }) n[key] = Mean(per.Select(p => p[key]));
        // The light on the faces near the play floor, texture by texture.
        var seen = new HashSet<int>(views.SelectMany(v => v.Face.Where(f => f >= 0)).GroupBy(f => f).Where(g => g.Count() > 30).Select(g => g.Key));
        foreach (int f in seen)
        {
            var face = faces[f]; if (face.Class is not ('w' or 'f')) continue;
            var key = (face.Texture, face.Class); if (!lights.TryGetValue(key, out var list)) lights[key] = list = [];
            list.AddRange(face.C.Select(c => ((double)c.R, (double)c.G, (double)c.B)));
        }
        foreach (char cls in "wf")
        {
            var big = lights.Where(l => l.Key.Item2 == cls && l.Value.Count >= 40).ToList(); double all = big.Sum(l => l.Value.Count);
            n[cls == 'w' ? "pHueW" : "pHueF"] = all == 0 ? double.NaN : big.Sum(l => l.Value.Count * HueSpread(l.Value)) / all;
            n[cls == 'w' ? "pLumW" : "pLumF"] = all == 0 ? double.NaN : big.Sum(l => { var v = l.Value.Select(c => Lum(c.R, c.G, c.B)).ToList(); double m = v.Average(); return l.Value.Count * 100 * Math.Sqrt(v.Average(x => (x - m) * (x - m))) / Math.Max(1, m); }) / all;
        }
        // The hue of one floor texture's light from place to place (900-unit squares).
        var drift = new List<(double W, double D)>();
        foreach (var g in seen.Where(f => faces[f].Class == 'f').GroupBy(f => faces[f].Texture))
        {
            var cells = g.GroupBy(f => ((int)(faces[f].P[0].X / 900), (int)(faces[f].P[0].Y / 900))).Where(c => c.Count() >= 3)
                .Select(c => (R: c.Average(f => faces[f].C.Average(x => (double)x.R)), G: c.Average(f => faces[f].C.Average(x => (double)x.G)), B: c.Average(f => faces[f].C.Average(x => (double)x.B)))).ToList();
            if (cells.Count >= 2) drift.Add((g.Count(), HueSpread(cells)));
        }
        n["driftH"] = drift.Count == 0 ? 0 : drift.Sum(d => d.W * d.D) / drift.Sum(d => d.W);
        // Walls from foot to top, and floors by their distance from the walls.
        List<double> heights = [], leans = [], bands = [], footTop = [], openNear = []; int topped = 0, walls = 0;
        List<double> close = [], open = [];
        var sample = floor.Where((_, i) => i % Math.Max(1, floor.Count / 160) == 0).ToList();
        var profile = new List<string>();
        foreach (var p in sample)
        {
            double nearest = 3000;
            for (int k = 0; k < 8; k++)
            {
                double a = k * Math.PI / 4 + 0.2; var d = new Vector3f((float)Math.Cos(a), (float)Math.Sin(a), 0);
                if (rays.Cast(p with { Z = p.Z + 40 }, d, 1500, Solid) is not { } hit) continue;
                nearest = Math.Min(nearest, hit.T);
                if (hit.T > 1000 || faces[hit.Face].Class != 'w') continue;
                // Up the wall in steps of 24 until the ray passes it.
                float last = hit.T, top = 40; int lastTexture = faces[hit.Face].Texture; int count = 1; float topPart = 0; double foot = LightAt(faces[hit.Face], hit), head = foot;
                for (float z = 64; z < 2400; z += 24)
                {
                    if (rays.Cast(p with { Z = p.Z + z }, d, last + 170, Solid) is not { } up || up.T < last - 120) break;
                    last = up.T; top = z; head = LightAt(faces[up.Face], up);
                    if (faces[up.Face].Texture != lastTexture) { count++; lastTexture = faces[up.Face].Texture; topPart = z; }
                }
                if (top < 100) continue;
                walls++; heights.Add(top); leans.Add(Math.Atan2(last - hit.T, top - 40) * 180 / Math.PI); bands.Add(count);
                if (count > 1 && top - topPart < Math.Max(150, top * 0.35)) topped++;
                if (head > 1) footTop.Add(foot / head);
            }
            if (rays.Cast(p with { Z = p.Z + 30 }, new(0, 0, -1), 80, f => f.Class == 'f') is { } under) (nearest < 90 ? close : nearest > 350 ? open : []).Add(LightAt(faces[under.Face], under));
        }
        n["height"] = Median(heights); n["lean"] = Median(leans); n["bands"] = Mean(bands); n["trims"] = walls == 0 ? double.NaN : 100.0 * topped / walls; n["footTop"] = Median(footTop);
        n["near"] = close.Count < 5 || open.Count < 5 ? double.NaN : close.Average() / open.Average();
        List<double> tileW = [], stretch = [], tileF = [];
        foreach (int f in seen)
        {
            var face = faces[f]; if (face.P.Length != 4 || face.Class is not ('w' or 'f')) continue;
            double e0 = (Math.Sqrt(D2(face.P[0], face.P[1])) + Math.Sqrt(D2(face.P[2], face.P[3]))) / 2, e1 = (Math.Sqrt(D2(face.P[1], face.P[2])) + Math.Sqrt(D2(face.P[3], face.P[0]))) / 2;
            if (e0 < 4 || e1 < 4) continue;
            if (face.Class == 'w') { tileW.Add(Math.Sqrt(e0 * e1)); stretch.Add(Math.Max(e0, e1) / Math.Min(e0, e1)); } else tileF.Add(Math.Sqrt(e0 * e1));
        }
        n["tileW"] = Median(tileW); n["stretchW"] = Median(stretch); n["tileF"] = Median(tileF);
        return (n, views, profile);

        double LightAt(Drawn f, Rays.Hit t) => Lum(f.C[t.A].R * t.Wa + f.C[t.B].R * t.Wb + f.C[t.C].R * t.Wc, f.C[t.A].G * t.Wa + f.C[t.B].G * t.Wb + f.C[t.C].G * t.Wc, f.C[t.A].B * t.Wa + f.C[t.B].B * t.Wb + f.C[t.C].B * t.Wc);
    }

    private static float D2(Vector3f a, Vector3f b) => (a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y) + (a.Z - b.Z) * (a.Z - b.Z);

    /// <summary>One picture's numbers.</summary>
    private static Dictionary<string, double> Look(Level level, View v)
    {
        int land = 0, sky = 0; double wl = 0, ws = 0, fl = 0, fs = 0; int wn = 0, fn = 0, dark = 0;
        var bins = new Dictionary<int, int>(); var textures = new Dictionary<int, int>(); var hues = new List<(double, double, double)>();
        for (int i = 0; i < v.Face.Length; i++)
        {
            if (v.Face[i] < 0) { sky++; continue; }
            land++;
            var f = level.Faces[v.Face[i]]; double r = v.Rgb[3 * i], g = v.Rgb[3 * i + 1], b = v.Rgb[3 * i + 2];
            int bin = (v.Rgb[3 * i] / 24) << 16 | (v.Rgb[3 * i + 1] / 24) << 8 | v.Rgb[3 * i + 2] / 24; bins[bin] = bins.GetValueOrDefault(bin) + 1;
            textures[f.Texture] = textures.GetValueOrDefault(f.Texture) + 1;
            if (i % 3 == 0) hues.Add((r, g, b));
            if (f.Class == 'w') { wn++; double l = Lum(r, g, b); wl += l; ws += Sat(r, g, b); if (l < 40) dark++; }
            else if (f.Class == 'f') { fn++; fl += Lum(r, g, b); fs += Sat(r, g, b); }
        }
        double Texture(char cls)
        {
            var spread = new List<double>();
            for (int y = 0; y + 8 <= v.H; y += 8) for (int x = 0; x + 8 <= v.W; x += 8)
            {
                double s = 0, q = 0; int n = 0;
                for (int j = 0; j < 8; j++) for (int k = 0; k < 8; k++)
                {
                    int i = (y + j) * v.W + x + k; if (v.Face[i] < 0 || level.Faces[v.Face[i]].Class != cls) continue;
                    double l = Lum(v.Rgb[3 * i], v.Rgb[3 * i + 1], v.Rgb[3 * i + 2]); s += l; q += l * l; n++;
                }
                if (n == 64) spread.Add(Math.Sqrt(Math.Max(0, q / n - s / n * (s / n))));
            }
            return spread.Count < 5 ? double.NaN : spread.Average();
        }
        double all = v.Face.Length;
        return new()
        {
            ["sky"] = 100 * sky / all, ["wall"] = 100 * wn / all, ["floor"] = 100 * fn / all, ["wallL"] = wn < 200 ? double.NaN : wl / wn, ["wallS"] = wn < 200 ? double.NaN : 100 * ws / wn, ["wallDark"] = wn < 200 ? double.NaN : 100.0 * dark / wn,
            ["floorL"] = fn < 200 ? double.NaN : fl / fn, ["floorS"] = fn < 200 ? double.NaN : 100 * fs / fn, ["wallTex"] = Texture('w'), ["floorTex"] = Texture('f'),
            ["flat"] = land < 500 ? double.NaN : 100.0 * bins.Values.Max() / land, ["hue"] = HueSpread(hues), ["texs"] = textures.Count(t => t.Value > all * 0.004),
        };
    }

    // ---- the command ----

    /// <summary>How evenly a ground's picture covers a floor when laid side by side: the spread of brightness over its sixteen
    /// squares and the step at its seams, both in % of its mean (a picture half grass, half rock makes a chequered floor).</summary>
    private static string Even(ThemeTexture t)
    {
        Rgba32[] px; int w, h;
        try
        {
            if (t.Picture is { } file) px = PngRgbaImage.ReadRgba(file, out w, out h);
            else { var own = S1Picture(t.Level, t.Id); (px, w, h) = (own.Pixels, own.Width, own.Height); }
        }
        catch (Exception e) when (e is IOException or InvalidDataException or KeyNotFoundException or ArgumentException) { return " (no picture)"; }
        double L(int x, int y) { var p = px[y * w + x]; return Lum(p.R, p.G, p.B); }
        double mean = Enumerable.Range(0, w * h).Average(k => L(k % w, k / w));
        var squares = Enumerable.Range(0, 16).Select(s => Enumerable.Range(0, w * h / 16).Average(k => L(s % 4 * w / 4 + k % (w / 4), s / 4 * h / 4 + k / (w / 4)))).ToList();
        double seam = (Enumerable.Range(0, h).Average(y => Math.Abs(L(0, y) - L(w - 1, y))) + Enumerable.Range(0, w).Average(x => Math.Abs(L(x, 0) - L(x, h - 1)))) / 2;
        return $" squares {100 * (squares.Max() - squares.Min()) / Math.Max(1, mean):0} seam {100 * seam / Math.Max(1, mean):0}";
    }

    /// <summary>Every look's textures by job, as a random level of it uses them: number, role, picture's colour, drawn colour.</summary>
    private static IEnumerable<string> Themes()
    {
        var looks = RandomLevelCases.Looks();
        foreach (var look in LevelThemes.All.Concat(looks.AllThree).DistinctBy(l => l.Key))
        {
            var theme = GroundDress.Put(WallDress.Put(TextureRoles.Fix(TextureNature.WithLiquids(RandomLevelGenerator.MatchingTrees(look)), looks, out _)), looks);
            yield return $"== {theme.Key} patches {string.Join(' ', GroundDress.Patches(theme))}";
            foreach (var (role, t) in theme.Textures.OrderBy(kv => kv.Key))
            {
                var a = t.MeasuredAverage ?? t.Average; var drawn = a is { } own && t.Shades is { Count: > 0 } s ? TextureCoherence.Drawn(own, TextureCoherence.Mean(s)) : (ColorRgba?)null;
                yield return $"  {role,-14} {t.Level}:{t.Id,-4} {TextureRoles.RoleOf(t),-8} average {a?.R},{a?.G},{a?.B} drawn {drawn?.R},{drawn?.G},{drawn?.B}{(TextureNature.IsBuilt(t) ? " built" : "")}{(TextureNature.IsGroundJob(role) ? Even(t) : "")}";
            }
        }
    }

    public static int Run(string repo, string output, string[] specs)
    {
        Directory.CreateDirectory(output);
        var catalog = LevelCatalog.Load(repo);
        int spots = int.TryParse(Environment.GetEnvironmentVariable("PAINT_SPOTS"), out int s) ? s : 10;
        var rows = new ConcurrentDictionary<string, (Level Level, Dictionary<string, double> N, long Ms)>();
        bool raw = Environment.GetEnvironmentVariable("PAINT_RAW") == "1";
        if (specs is ["tables"]) { Tables(); return 0; }
        if (specs is ["themes"]) { File.WriteAllLines(Path.Combine(output, "themes.txt"), Themes()); return 0; }
        Parallel.ForEach(specs, new ParallelOptions { MaxDegreeOfParallelism = int.TryParse(Environment.GetEnvironmentVariable("PAINT_JOBS"), out int j) ? j : 4 }, spec =>
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                var level = Load(spec, catalog);
                string file = Path.Combine(output, new string([.. spec.Select(c => char.IsLetterOrDigit(c) ? c : '-')]));
                if (raw) WriteRaw(level, file + ".json");
                var (n, views, _) = Study(level, spots);
                Sheet(views, file + ".png");
                File.WriteAllText(file + ".spots.json", System.Text.Json.JsonSerializer.Serialize(views.Select(v => new[] { v.Spot.X, v.Spot.Y, v.Spot.Z, v.Heading })));
                rows[spec] = (level, n, clock.ElapsedMilliseconds);
                Console.WriteLine($"{spec}: {level.Faces.Count} faces, {level.Look}, {clock.ElapsedMilliseconds} ms{(level.Note.Length > 0 ? " · " + level.Note[..Math.Min(level.Note.Length, 700)] : "")}");
            }
            catch (Exception e) when (e is InvalidDataException or InvalidOperationException or ArgumentException or IOException) { Console.WriteLine($"{spec}: FAILED {e.Message}"); }
        });
        var made = specs.Where(rows.ContainsKey).ToList();
        string Row(string name, Func<string, double> get) => name.PadRight(46)[..46] + string.Concat(Columns.Select(c => Number(get(c.Key)).PadLeft(9)));
        var lines = new List<string> { "".PadRight(46) + string.Concat(Columns.Select(c => c.Key.PadLeft(9))) };
        foreach (string spec in made) lines.Add(Row(spec, k => rows[spec].N[k]));
        foreach (string game in new[] { "s1", "s2", "y3" })
        {
            foreach (bool ours in new[] { false, true })
            {
                var of = made.Where(m => rows[m].Level.Game == game && rows[m].Level.Ours == ours).ToList();
                if (of.Count > 0) lines.Add(Row($"== {game} {(ours ? "random levels" : "the game's own")} ({of.Count})", k => Mean(of.Select(m => rows[m].N[k]))));
            }
        }
        lines.Add(""); lines.AddRange(Columns.Select(c => $"{c.Key}: {c.Words}"));
        File.WriteAllLines(Path.Combine(output, "table.txt"), lines);
        foreach (string l in lines.Take(lines.Count - Columns.Length)) Console.WriteLine(l);
        Console.WriteLine($"PAINT_STUDY {made.Count} of {specs.Length}");
        return made.Count == specs.Length ? 0 : 1;
        static string Number(double v) => double.IsNaN(v) ? "-" : v.ToString(Math.Abs(v) < 10 ? "0.00" : "0.0", CultureInfo.InvariantCulture);
    }

    /// <summary><c>--paint-y3-room &lt;yotd disc&gt;</c>: how many whole pictures each level of Year of the Dragon has texture memory
    /// for, as it is and with the pictures only its old main ground draws given up.</summary>
    public static int Room(string path)
    {
        var disc = new YearOfTheDragonDisc(path);
        foreach (var level in YearOfTheDragonLevels.All)
        {
            byte[] entry = YearOfTheDragonLevels.ReadEntry(disc, level);
            if (YearOfTheDragonTerrainCompiler.Refusal(level, entry) != null) continue;
            var main = YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(level, 0), entry);
            var used = new HashSet<int>(); var lists = new List<string>();
            foreach (var a in YearOfTheDragonAreas.Read(level, entry).Where(a => !a.Main))
            {
                try
                {
                    var d = YearOfTheDragonAreaData.Parse(a, entry);
                    var of = d.Sectors.SelectMany(s => s.NearFaces).Select(f => f.Texture).ToHashSet();
                    bool same = d.Textures.Count == main.Textures.Count && d.Textures.Zip(main.Textures).All(t => t.First.Quads.SequenceEqual(t.Second.Quads));
                    used.UnionWith(of); lists.Add($"{a.Number}:{of.Count}{(same ? "" : "!")}");
                }
                catch (InvalidDataException e) { lists.Add("unread " + e.Message); }
            }
            int Count(Spyro2TerrainPictures p)
            {
                int n = 0; var picture = Enumerable.Range(0, main.Textures.Count).Select(t => Spyro2TexturePicture.FromLevel(main.Vram, main.Textures[t], "")).First(x => x != null)!;
                while (p.Place(picture) != null) n++;
                return n;
            }
            int free = Count(YearOfTheDragonTerrainCompiler.TexturePictures(level, entry, main));
            var given = YearOfTheDragonTerrainCompiler.TexturePictures(level, entry, main, []);
            int room = given.FreeHalfwords; int reused = Count(given);
            // What the pictures given up share with those that stay: their quarters and palettes.
            var gone = Enumerable.Range(0, main.Textures.Count).Where(t => !used.Contains(t)).ToList();
            var stay = used.SelectMany(t => main.Textures[t].Quads).Select(q => (q.Page, q.Left, q.Top)).ToHashSet(); var stayPalettes = used.SelectMany(t => main.Textures[t].Quads).Select(q => q.Clut).ToHashSet();
            int quarters = gone.SelectMany(t => main.Textures[t].Quads.Skip(2)).Select(q => (q.Page, q.Left, q.Top)).Distinct().Count(q => !stay.Contains(q)), palettes = gone.SelectMany(t => main.Textures[t].Quads.Skip(2)).Select(q => q.Clut).Distinct().Count(c => !stayPalettes.Contains(c));
            Console.WriteLine($"     given up: {gone.Count} textures ({quarters} quarters, {palettes} palettes of their own), {room} halfwords free, room for {reused} whole pictures, {given.UnreadableModels} models unread");
            Console.WriteLine($"{level.Index,2} {level.Name,-22} textures {main.Textures.Count,3}, its sub-areas draw {used.Count,3} ({string.Join(" ", lists)}); room for {free} whole pictures");
        }
        return 0;
    }

    /// <summary>The level's wall bands (WallBands), a retail Spyro the Dragon face's corners put in the built levels' order first.</summary>
    private static IReadOnlyList<WallBand> Bands(Level level) => WallBands.Measure(level.Faces.Where(f => f.Texture >= 0)
        .Select(f => (level.Game == "s1" && !level.Ours && f.P.Length == 4 ? new[] { f.P[2], f.P[3], f.P[0], f.P[1] } : f.P, f.Texture)));

    /// <summary><c>--paint-bands &lt;repo&gt; &lt;out folder&gt; &lt;specs&gt;</c>: each level's wall bands as JSON and their pictures as drawn (turned
    /// and in their mean corner colour), for choosing the looks' trims by eye.</summary>
    public static int WriteBands(string repo, string folder, string[] specs)
    {
        Directory.CreateDirectory(folder);
        var catalog = LevelCatalog.Load(repo);
        foreach (string name in specs)
        {
            var level = Load(name, catalog); string file = Path.Combine(folder, name.Replace(':', '-').Replace(' ', '-'));
            var bands = Bands(level);
            File.WriteAllText(file + ".json", System.Text.Json.JsonSerializer.Serialize(new { name, look = level.Look, game = level.Game,
                bands = bands.Select(b => new { b.Texture, Role = level.Pictures[b.Texture].Role.ToString(), b.Length, b.Top, b.Foot, b.Alone, b.Middle, b.Height, b.Runs, b.Turn, b.TurnShare, b.Under, b.Over, b.FloorOver }) }));
            foreach (var b in bands.Where(b => b.Length > 0))
            {
                var picture = level.Pictures[b.Texture]; int n = picture.Width; if (picture.Height != n || n < 8) continue;
                var colours = level.Faces.Where(f => f.Texture == b.Texture).SelectMany(f => f.C).ToList();
                double r = colours.Average(c => c.R) / 128.0, g = colours.Average(c => c.G) / 128.0, u = colours.Average(c => c.B) / 128.0;
                var turned = new Rgba32[n * n];
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    var (sx, sy) = b.Turn switch { 1 => (n - 1 - y, x), 2 => (n - 1 - x, n - 1 - y), 3 => (y, n - 1 - x), _ => (x, y) };
                    var c = picture.Pixels[sy * n + sx]; byte M(byte v, double m) => (byte)Math.Clamp(v * m, 0, 255);
                    turned[y * n + x] = new(M(c.R, r), M(c.G, g), M(c.B, u), 255);
                }
                TerrainTexturePngWriter.WriteRgbaAsync($"{file}-{b.Texture}.png", n, n, turned).GetAwaiter().GetResult();
            }
            Console.WriteLine($"{name}: {bands.Count} wall textures");
        }
        return 0;
    }

    /// <summary><c>--paint-shades &lt;output .cs&gt;</c>: writes LevelShadesTable (every texture a level of Spyro the Dragon
    /// draws on its ground, its corner colours by light and hue: LevelPaint.Shades) from the built levels in the cache.</summary>
    public static int WriteShades(string output)
    {
        if (!output.EndsWith(".cs", StringComparison.Ordinal)) { Console.WriteLine("the output is a .cs file"); return 1; }
        var text = new System.Text.StringBuilder();
        text.Append("// Generated by RandomLevelSmoke --paint-shades from the original levels (editor cache). Do not edit.\nnamespace Spyro.Editor.Core.Generation;\n\n");
        text.Append("/// <summary>How the original levels paint their own textures, by light and hue: per level and terrain texture (0-based id)\n/// the 18 shades of <see cref=\"LevelPaint.Shades\"/> (six steps of light, darkest first, three of hue in each, coolest\n/// first; RRGGBB, 80 is \"as stored\"), measured from the colours of the levels' faces.</summary>\n");
        text.Append("internal static class LevelShadesTable\n{\n    internal static readonly Dictionary<string, (int Id, string Shades)[]> Levels = new()\n    {\n");
        int textures = 0;
        foreach (string key in LevelDnaTable.Levels.Keys)
        {
            Level level;
            try { level = RealS1(key); } catch (Exception e) when (e is InvalidDataException or InvalidOperationException or IOException) { Console.WriteLine($"{key}: {e.Message}"); continue; }
            text.Append($"        [\"{key}\"] =\n        [\n");
            foreach (var of in level.Faces.GroupBy(f => f.Texture).Where(g => g.Key >= 0).OrderBy(g => g.Key))
            {
                var colours = of.SelectMany(f => f.C).ToList();
                if (colours.Count < 12 && LevelDna.Ramp(key, of.Key) == null) continue;
                text.Append($"            ({of.Key}, \"{string.Concat(LevelPaint.Shades(colours)!.Select(c => $"{c.R:X2}{c.G:X2}{c.B:X2}"))}\"),\n"); textures++;
            }
            text.Append("        ],\n");
        }
        text.Append("    };\n}\n");
        File.WriteAllText(output, text.ToString());
        Console.WriteLine($"PAINT_SHADES {textures} textures");
        return 0;
    }

    /// <summary>--paint-liquids &lt;Spyro the Dragon disc&gt;: the terrain textures that lie on Spyro the Dragon's own liquid ground in
    /// its levels (their share of it, their size, and the jobs the look gives them): a look must not lay a swamp's water as
    /// its ground.</summary>
    public static int Liquids(string disc)
    {
        int said = 0;
        foreach (var definition in LevelCatalog.Load(Directory.GetCurrentDirectory()).Levels.Where(l => LevelDnaTable.Levels.ContainsKey(l.Key)))
        {
            Level level;
            try { level = RealS1(definition.Key); } catch (Exception e) when (e is InvalidDataException or InvalidOperationException or IOException) { Console.WriteLine($"{definition.Key}: {e.Message}"); continue; }
            if (Spyro.Editor.Core.Spyro2.Spyro1Liquids.FromDisc(disc, definition.SourceWadEntry, definition.DisplayName) is not { } liquids) { Console.WriteLine($"{definition.Key}: not read"); continue; }
            var theme = LevelThemes.All.FirstOrDefault(t => t.Key == definition.Key);
            foreach (var of in level.Faces.GroupBy(f => f.Texture).Where(g => g.Key >= 0).OrderBy(g => g.Key))
            {
                double all = 0, wet = 0;
                foreach (var f in of)
                {
                    var n = LevelPaint.Normal(f.P); double area = Math.Sqrt((double)n.X * n.X + (double)n.Y * n.Y + (double)n.Z * n.Z) / 2; all += area;
                    if (Math.Abs(n.Z) / 2 > 0.7 * area && liquids.At(f.P.Average(v => v.X), f.P.Average(v => v.Y), f.P.Average(v => v.Z)) != null) wet += area;
                }
                if (all < 1 || wet < 0.3 * all) continue;
                var jobs = theme?.Textures.Where(t => t.Value.Level.Equals(definition.Key, StringComparison.OrdinalIgnoreCase) && t.Value.Id == of.Key).Select(t => t.Key.ToString()).ToList() ?? [];
                Console.WriteLine($"{definition.Key}:{of.Key} {100 * wet / all:0} % on liquid, {all / 1e6:0.0} million square units{(jobs.Count > 0 ? ", the look's " + string.Join(", ", jobs) : "")}"); said++;
            }
        }
        Console.WriteLine($"PAINT_LIQUIDS {said} textures");
        return 0;
    }

    /// <summary>Where a hosted level's playable image goes: PAINT_BIN itself when it names a .bin file, else a file of the level's name
    /// in that folder.</summary>
    private static string ImageFor(string to, string name) => to.EndsWith(".bin", StringComparison.Ordinal) ? to : Path.Combine(to, name.Replace(':', '-').Replace(' ', '-') + ".bin");

    private static void Sheet(List<View> views, string path)
    {
        int columns = 5, rows = (views.Count + columns - 1) / columns, w = views[0].W, h = views[0].H;
        var px = new Rgba32[columns * w * rows * h];
        Array.Fill(px, new Rgba32(0, 0, 0, 255));
        for (int k = 0; k < views.Count; k++)
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                int i = y * w + x; px[((k / columns) * h + y) * columns * w + (k % columns) * w + x] = new(views[k].Rgb[3 * i], views[k].Rgb[3 * i + 1], views[k].Rgb[3 * i + 2], 255);
            }
        TerrainTexturePngWriter.WriteRgbaAsync(path, columns * w, rows * h, px).GetAwaiter().GetResult();
    }

    /// <summary>The level's faces for study scripts: corners, light, texture (number, average, role), class.</summary>
    private static void WriteRaw(Level level, string path) => File.WriteAllText(path, System.Text.Json.JsonSerializer.Serialize(new
    {
        name = level.Name, game = level.Game, ours = level.Ours, look = level.Look, start = new[] { level.Start.X, level.Start.Y, level.Start.Z },
        textures = level.Pictures.ToDictionary(p => p.Key.ToString(), p => new { a = new[] { Math.Round(p.Value.Mean.R), Math.Round(p.Value.Mean.G), Math.Round(p.Value.Mean.B) }, r = p.Value.Role.ToString(), n = p.Value.Name }),
        faces = level.Faces.Select(f => new { p = f.P.Select(v => new[] { v.X, v.Y, v.Z }), c = f.C.Select(c => new[] { c.R, c.G, c.B }), t = f.Texture, k = f.Class.ToString(), s = f.TwoSided ? 1 : 0, x = f.Flip ? 1 : 0, g = f.Part }),
    }));
}
