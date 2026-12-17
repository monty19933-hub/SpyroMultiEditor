using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Spyro2;

/// <summary>Lab (never part of the gate): Spyro 2 levels written out for the study tool that sets random levels beside the
/// games' own (work/insomniac-random-20261121 study/insomniac.py): the floor Spyro stands on, his start and the objects
/// that matter to a level's design (gems and what holds them, enemies, fodder, orbs, the talisman, portals, characters).
/// <list type="bullet">
/// <item><c>--insomniac-s2-real &lt;spyro2 disc&gt; &lt;out folder&gt;</c>: every ordinary level and homeworld of the game.</item>
/// <item><c>--insomniac-s2-ours &lt;spyro2 disc&gt; &lt;spyro1 disc&gt; &lt;repo&gt; &lt;out.json&gt; &lt;level&gt; &lt;seed&gt; &lt;style&gt; &lt;look|-&gt; [size]</c>: the
/// Spyro 2 tab's Random Level Here with "then fill it" (the level's own objects arranged over the new ground), as the
/// editor makes it.</item>
/// </list></summary>
internal static class InsomniacLab
{
    public static int Real(string discPath, string outDir)
    {
        var disc = new Spyro2Disc(discPath);
        Directory.CreateDirectory(outDir);
        int written = 0;
        foreach (var level in Spyro2Levels.All.Where(l => l.Kind is Spyro2LevelKind.Level or Spyro2LevelKind.Homeworld))
        {
            try
            {
                var data = Spyro2LevelData.Read(disc, level);
                Write(Path.Combine(outDir, $"s2-{Slug(level.Name)}.json"), data, level.Name, "real", level.Kind.ToString());
                written++;
            }
            catch (Exception e) when (e is InvalidDataException or IOException) { Console.WriteLine($"{level.Name}: {e.Message}"); }
        }
        Console.WriteLine($"INSOMNIAC_S2_REAL {written}");
        return 0;
    }

    public static int Ours(string spyro2, string spyro1, string repo, string output, string levelName, long seed, string style, string look, string size)
    {
        var catalog = LevelCatalog.Load(repo);
        var disc = new Spyro2Disc(spyro2);
        var level = Spyro2Levels.Find(levelName.Replace('_', ' '));
        var options = new RandomLevelOptions
        {
            Seed = seed, Style = style == "-" ? null : Enum.Parse<LevelStyle>(style), Size = Enum.Parse<LevelSize>(size), Theme = look == "-" ? null : look,
            ForGame = SceneryGame.Spyro2, HostLevel = level.Name,
        };
        // Liquids only of the level's own kinds (as the Random Level window offers them).
        var grounds = Spyro2TerrainMap.Read(disc, level).Grounds;
        bool swim = grounds.Contains(Spyro2Ground.Water), sink = grounds.Contains(Spyro2Ground.Sink) || grounds.Contains(Spyro2Ground.DeadlySink), hot = grounds.Contains(Spyro2Ground.Hot);
        if (!swim && !sink && !hot) options = options with { Hazards = false, Rivers = false };
        else if (!swim && !sink) options = options with { Liquid = SurfaceRole.Lava };
        else options = options with { Liquid = SurfaceRole.Water };
        if (!swim) options = options with { Swimming = false };
        var made = RandomLevelGenerator.Generate(options, catalog, compile: false, source: RandomLevelCases.LookSource(), scenery: RandomLevelCases.Scenery());
        var compiled = Spyro2TerrainCompiler.Compile(disc, level, made.Scene, new Spyro2TerrainCompileOptions
        {
            MaterialColour = Spyro2CrossoverScenes.Spyro1Colours(catalog), Water = Spyro2WaterRule.Swim,
            Name = $"a random level ({made.Scene.Name}, seed {seed})", MaterialPicture = Spyro2TerrainCompiler.Pictures(spyro1),
        });
        var edits = new Spyro2Edits();
        var mine = edits.For(level);
        compiled.ApplyTo(mine);
        var arranged = Spyro2Scatter.Arrange(disc, level, mine, new Spyro2ScatterOptions { Seed = seed, UnderWater = true });
        arranged.ApplyTo(mine);
        var data = Spyro2Export.Preview(disc, level, mine).Level;
        Write(output, data, $"{made.Scene.Name} ({level.Name})", "ours", made.Report.Style.ToString(), made.Report.Theme, made.Report.Layout);
        Console.WriteLine($"{made.Report.Summary} | arranged {arranged.Placed.Count}, kept {arranged.Kept.Count}, gems {arranged.Gems}");
        // INSOMNIAC_BIN=<out.bin>: the level built into a playable image too (New Game as the game's own).
        if (Environment.GetEnvironmentVariable("INSOMNIAC_BIN") is { Length: > 0 } bin)
        {
            var built = Spyro2Export.Build(spyro2, edits, Path.GetFullPath(bin));
            Console.WriteLine($"wrote {built.BinPath}");
        }
        return 0;
    }

    /// <summary><c>--insomniac-placer &lt;out.jsonl&gt; &lt;uniform.json ...&gt;</c>: where along the walk from the start each level's
    /// gems, chests, enemies and dragons lie, measured with the walk Random objects itself uses (LevelFill's floor grid:
    /// cells of 32, steps up to a ledge, jumps and glides off edges), in tenths of the level's walk (to its 98th
    /// hundredth) - so the game's levels and the random ones are measured exactly as the placer sees them.</summary>
    public static int Placer(string output, IEnumerable<string> inputs)
    {
        using var w = StudyReport.Open(output);
        foreach (string path in inputs)
        {
            using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(path));
            var root = doc.RootElement;
            static Spyro.Editor.Core.Primitives.Vector3f V(System.Text.Json.JsonElement e) => new(e[0].GetSingle(), e[1].GetSingle(), e[2].GetSingle());
            var surfaces = new List<Spyro.Editor.Core.Editing.AuthoredSurface>();
            int n = 0;
            foreach (var f in root.GetProperty("floors").EnumerateArray())
            {
                if (f.TryGetProperty("w", out var wet) && wet.GetInt32() == 1 || f.TryGetProperty("h", out var hot) && hot.GetInt32() == 1) continue;
                var v = f.GetProperty("p").EnumerateArray().Select(V).ToArray();
                surfaces.Add(new Spyro.Editor.Core.Editing.AuthoredSurface($"f{n++}", v, new(128, 128, 128), null) { TwoSided = true });
            }
            var spawn = V(root.GetProperty("spawn"));
            var scene = Spyro.Editor.Core.Editing.SceneDocument.New("study") with { Surfaces = surfaces, Spawn = spawn };
            var grid = new Spyro.Editor.Core.Editing.LevelFill.FloorGrid(scene);
            var walk = grid.Walk(spawn);
            var level = walk.Keys.Where(grid.IsLevel).Select(c => walk[c]).Order().ToList();
            if (level.Count == 0) { w.WriteLine(System.Text.Json.JsonSerializer.Serialize(new { name = root.GetProperty("name").GetString(), error = "no walk" })); continue; }
            int reach = Math.Max(1, level[(int)(0.98 * (level.Count - 1))]);
            var tenths = new Dictionary<string, int[]>();
            int objects = 0, reached = 0;
            foreach (var o in root.GetProperty("objects").EnumerateArray())
            {
                string k = o.GetProperty("k").GetString()!;
                if (k is not ("gem" or "chest" or "enemy" or "dragon" or "exit" or "orb")) continue;
                objects++;
                var p = V(o.GetProperty("p"));
                // The walked floor under it (or a cell beside it), up to 120 under it.
                int? best = null; float bestD = float.MaxValue;
                for (int dx = -2; dx <= 2; dx++)
                    for (int dy = -2; dy <= 2; dy++)
                    {
                        var at = new Spyro.Editor.Core.Primitives.Vector3f(p.X + dx * Spyro.Editor.Core.Editing.LevelFill.Cell, p.Y + dy * Spyro.Editor.Core.Editing.LevelFill.Cell, p.Z - 30);
                        var c = grid.Nearest(at);
                        if (!walk.TryGetValue(c, out int d)) continue;
                        float dz = grid.Point(c).Z - p.Z;
                        if (dz > 40 || dz < -160) continue;
                        float score = dx * dx + dy * dy + Math.Abs(dz) / 40;
                        if (score < bestD) { bestD = score; best = d; }
                    }
                if (best is not int depth) continue;
                reached++;
                if (!tenths.TryGetValue(k, out var t)) tenths[k] = t = new int[10];
                t[Math.Min(9, 10 * depth / reach)]++;
            }
            w.WriteLine(System.Text.Json.JsonSerializer.Serialize(new
            {
                name = root.GetProperty("name").GetString(), game = root.GetProperty("game").GetString(), src = root.GetProperty("src").GetString(),
                kind = root.GetProperty("kind").GetString(), reach, objects, reached, tenths,
            }));
            w.Flush();
        }
        return 0;
    }

    private static string Slug(string name) => new([.. name.ToLowerInvariant().Where(char.IsLetterOrDigit)]);

    private static void Write(string path, Spyro2LevelData data, string name, string source, string kind, string? look = null, string? layout = null)
    {
        var floors = new List<object>();
        foreach (var t in data.Collision)
        {
            double ux = t.B.X - t.A.X, uy = t.B.Y - t.A.Y, uz = t.B.Z - t.A.Z, vx = t.C.X - t.A.X, vy = t.C.Y - t.A.Y, vz = t.C.Z - t.A.Z;
            double nx = uy * vz - uz * vy, ny = uz * vx - ux * vz, nz = ux * vy - uy * vx, len = Math.Sqrt(nx * nx + ny * ny + nz * nz);
            if (len <= 0 || Math.Abs(nz) / len < 0.7) continue;
            int type = t.Kind >= 0 && t.Kind < data.GroundKinds.Count ? data.GroundKinds[t.Kind].Type : -1;
            // w: swimming water; h: burning or sinking ground (not stood on).
            floors.Add(new { p = new[] { new[] { t.A.X, t.A.Y, t.A.Z }, new[] { t.B.X, t.B.Y, t.B.Z }, new[] { t.C.X, t.C.Y, t.C.Z } }, w = t.Water ? 1 : 0, h = type is 0 or 1 ? 1 : 0 });
        }
        var objects = new List<object>();
        foreach (var o in data.Objects.Where(o => !o.Removed))
        {
            var role = Spyro2Scatter.Role(o.Class);
            string? k = role switch
            {
                Spyro2ScatterRole.Gem => "gem", Spyro2ScatterRole.Holder => "chest", Spyro2ScatterRole.Enemy => "enemy", Spyro2ScatterRole.Fodder => "fodder",
                _ => Spyro2Classes.Find(o.Class).Category switch
                {
                    Spyro2ClassCategory.Orb => "orb", Spyro2ClassCategory.Talisman => "talisman", Spyro2ClassCategory.Portal => "portal",
                    Spyro2ClassCategory.Npc => "npc", Spyro2ClassCategory.Container => "chest", Spyro2ClassCategory.Gem => "gem", _ => null,
                },
            };
            if (k == null) continue;
            objects.Add(new { k, p = new[] { o.Position.X, o.Position.Y, o.Position.Z }, v = o.Gems, c = o.Class });
        }
        using var output = StudyReport.Open(path);
        output.Write(System.Text.Json.JsonSerializer.Serialize(new
        {
            name, game = "s2", src = source, kind, look, layout,
            spawn = new[] { data.Start.X, data.Start.Y, data.Start.Z }, heading = data.StartHeading, floors, objects,
        }));
    }
}
