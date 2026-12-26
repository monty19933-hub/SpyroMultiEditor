using System.Diagnostics;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Levels;

/// <summary>Random Level generator checks without the disc: every style over several seeds and sizes is generated and
/// compiled as Create BIN compiles it; reachability, the game's limits, determinism and variety are checked.</summary>
internal static class RandomLevelCases
{
    private static string OtherProcessFingerprint(long seed, LevelStyle style, LevelSize size, string repo)
    {
        var info = new ProcessStartInfo(Environment.ProcessPath!) { RedirectStandardOutput = true, UseShellExecute = false };
        string dll = typeof(RandomLevelCases).Assembly.Location;
        if (Path.GetFileNameWithoutExtension(Environment.ProcessPath!) == "dotnet") info.ArgumentList.Add(dll);
        foreach (string a in new[] { "--fingerprint", seed.ToString(), style.ToString(), size.ToString(), repo }) info.ArgumentList.Add(a);
        using var process = Process.Start(info)!;
        string output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return output.Split('\n').FirstOrDefault(l => l.StartsWith("FINGERPRINT ", StringComparison.Ordinal))?[12..].Trim() ?? "none";
    }

    /// <summary>How far (on the map) <paramref name="p"/> is from the nearest upright face, measured to the part of
    /// it that stands between Spyro's knees and his head there (a face that only passes under the floor or overhead
    /// does not count).</summary>
    public static float WallDistance(SceneDocument scene, Spyro.Editor.Core.Primitives.Vector3f p)
    {
        float best = float.MaxValue, lo = p.Z + 20, hi = p.Z + 90;
        var part = new List<Spyro.Editor.Core.Primitives.Vector3f>(8); var next = new List<Spyro.Editor.Core.Primitives.Vector3f>(8);
        foreach (var s in scene.Surfaces)
        {
            var v = s.Vertices;
            if (v.Max(q => q.Z) <= lo || v.Min(q => q.Z) >= hi) continue;
            float nx = 0, ny = 0, nz = 0;
            for (int k = 0; k < v.Length; k++)
            {
                var a = v[k]; var b = v[(k + 1) % v.Length];
                nx += (a.Y - b.Y) * (a.Z + b.Z); ny += (a.Z - b.Z) * (a.X + b.X); nz += (a.X - b.X) * (a.Y + b.Y);
            }
            float len = MathF.Sqrt(nx * nx + ny * ny + nz * nz);
            if (len <= 0 || Math.Abs(nz) / len >= 0.6f) continue;
            // The face cut down to the band of height that matters.
            part.Clear(); part.AddRange(v);
            foreach (var (level, above) in new[] { (lo, true), (hi, false) })
            {
                next.Clear();
                for (int k = 0; k < part.Count; k++)
                {
                    var a = part[k]; var b = part[(k + 1) % part.Count];
                    bool ina = above ? a.Z >= level : a.Z <= level, inb = above ? b.Z >= level : b.Z <= level;
                    if (ina) next.Add(a);
                    if (ina != inb) { float t = (level - a.Z) / (b.Z - a.Z); next.Add(new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, level)); }
                }
                (part, next) = (next, part);
            }
            for (int k = 0; k < part.Count; k++)
            {
                var a = part[k]; var b = part[(k + 1) % part.Count];
                float dx = b.X - a.X, dy = b.Y - a.Y, l2 = dx * dx + dy * dy;
                float t = l2 <= 0 ? 0 : Math.Clamp(((p.X - a.X) * dx + (p.Y - a.Y) * dy) / l2, 0, 1);
                float ex = a.X + t * dx - p.X, ey = a.Y + t * dy - p.Y;
                best = Math.Min(best, MathF.Sqrt(ex * ex + ey * ey));
            }
        }
        return best;
    }

    /// <summary>The wall distance as study/objects.py measures it in the game's own levels (to any upright face whose
    /// height span reaches between Spyro's knees and his head, wherever along the face that is), so that
    /// <c>--scatter-facts</c> sets like beside like.</summary>
    public static float WallDistanceAsStudied(SceneDocument scene, Spyro.Editor.Core.Primitives.Vector3f p)
    {
        float best = float.MaxValue;
        foreach (var s in scene.Surfaces)
        {
            var v = s.Vertices;
            if (v.Max(q => q.Z) <= p.Z + 20 || v.Min(q => q.Z) >= p.Z + 90) continue;
            float nx = 0, ny = 0, nz = 0;
            for (int k = 0; k < v.Length; k++)
            {
                var a = v[k]; var b = v[(k + 1) % v.Length];
                nx += (a.Y - b.Y) * (a.Z + b.Z); ny += (a.Z - b.Z) * (a.X + b.X); nz += (a.X - b.X) * (a.Y + b.Y);
            }
            float len = MathF.Sqrt(nx * nx + ny * ny + nz * nz);
            if (len <= 0 || Math.Abs(nz) / len >= 0.6f) continue;
            for (int k = 0; k < v.Length; k++)
            {
                var a = v[k]; var b = v[(k + 1) % v.Length];
                float dx = b.X - a.X, dy = b.Y - a.Y, l2 = dx * dx + dy * dy;
                float t = l2 <= 0 ? 0 : Math.Clamp(((p.X - a.X) * dx + (p.Y - a.Y) * dy) / l2, 0, 1);
                float ex = a.X + t * dx - p.X, ey = a.Y + t * dy - p.Y;
                best = Math.Min(best, MathF.Sqrt(ex * ex + ey * ey));
            }
        }
        return best;
    }

    /// <summary>RANDOM_LOOK_CACHE: a project's editor-cache folder, so the looks' own towers, trees and rocks stand in
    /// the levels (without it they get built towers only, and the checks need no disc).</summary>
    public static Func<string, LevelPropSource?>? LookSource() => Environment.GetEnvironmentVariable("RANDOM_LOOK_CACHE") is { Length: > 0 } cache
        ? key => File.Exists(Path.Combine(cache, key + "-runtime-scene-editor-overlay.json"))
            ? LevelPropSource.FromGeometry(key, Spyro.Editor.Core.Scene.GeometryOverlayLoader.LoadFirstCandidate(Path.Combine(cache, key + "-runtime-scene-editor-overlay.json")))
            : null
        : null;

    /// <summary>RANDOM_SCENERY: a scenery library's folder (<see cref="SceneryLibrary"/>, made by <c>--scenery-library</c> from
    /// the user's discs); else the library in RANDOM_LOOK_CACHE's scenery-library folder, when there is one. Without it the
    /// levels' trees and rocks are made ones (and the checks need no disc).</summary>
    public static SceneryLibrary? Scenery() =>
        Environment.GetEnvironmentVariable("RANDOM_SCENERY") is { Length: > 0 } folder ? SceneryLibrary.Load(folder)
        : Environment.GetEnvironmentVariable("RANDOM_LOOK_CACHE") is { Length: > 0 } cache ? SceneryLibrary.Load(SceneryLibrary.FolderIn(cache)) : null;

    /// <summary>RANDOM_LOOKS: a folder of Spyro 2's looks (<see cref="Spyro2Looks"/>, made by <c>--spyro2-looks</c> from the
    /// user's Spyro 2 disc); else the one in RANDOM_LOOK_CACHE's spyro2-looks folder. Null: Spyro the Dragon's looks.</summary>
    /// <remarks>RANDOM_YOTD_LOOKS: a folder of Year of the Dragon's looks (<see cref="YearOfTheDragonLooks"/>, made by
    /// <c>--yotd-looks</c>); else the one in RANDOM_LOOK_CACHE's yotd-looks folder.</remarks>
    public static RandomLevelLooks? Looks()
    {
        string? cache = Environment.GetEnvironmentVariable("RANDOM_LOOK_CACHE") is { Length: > 0 } c ? c : null;
        var spyro2 = Environment.GetEnvironmentVariable("RANDOM_LOOKS") is { Length: > 0 } folder ? Spyro2Looks.Load(folder) : cache != null ? Spyro2Looks.Load(Spyro2Looks.FolderIn(cache)) : null;
        var yotd = Environment.GetEnvironmentVariable("RANDOM_YOTD_LOOKS") is { Length: > 0 } third ? YearOfTheDragonLooks.Load(third) : cache != null ? YearOfTheDragonLooks.Load(YearOfTheDragonLooks.FolderIn(cache)) : null;
        return spyro2 == null && yotd == null ? null : RandomLevelLooks.From(spyro2, yotd);
    }

    /// <summary>RANDOM_LOOK_GAMES: SpyroTheDragon, Spyro2, BothGames or Mixed (unset: Spyro the Dragon's, as before).</summary>
    public static LookGames? LookGamesFromEnvironment() => Enum.TryParse<LookGames>(Environment.GetEnvironmentVariable("RANDOM_LOOK_GAMES"), out var games) ? games : null;

    /// <summary>RANDOM_SCENERY_FROM: ThisGame or BothGames (unset: the default).</summary>
    /// <summary>RANDOM_TEXTURES=matching|anything and RANDOM_PATHS=usual|always|never (unset: the usual).</summary>
    public static RandomLevelOptions TextureAndPathChoices(RandomLevelOptions options) => options with
    {
        TextureMix = Environment.GetEnvironmentVariable("RANDOM_TEXTURES") is "anything" ? TextureMix.AnythingGoes : options.TextureMix,
        Paths = Environment.GetEnvironmentVariable("RANDOM_PATHS") switch { "always" => LevelPaths.Always, "never" => LevelPaths.Never, "usual" => LevelPaths.Usual, _ => options.Paths },
    };
    public static SceneryFrom? SceneryFromEnvironment() => Enum.TryParse<SceneryFrom>(Environment.GetEnvironmentVariable("RANDOM_SCENERY_FROM"), out var from) ? from : null;

    /// <summary>Variety: the seed decides how a level is laid out, how many rooms it has, how big they are and how high
    /// the level climbs. Two dozen seeds of every kind (not compiled; the checks above compile theirs) must differ in
    /// all of these, every floor of every one must be reachable, every layout must turn up, and every layout can be
    /// asked for by name. Homeworlds vary the same way and still have a place for each of their five doorways.</summary>
    public static void Variety(LevelCatalog catalog, Func<string, LevelPropSource?>? source, Action<bool, string> check, int seeds = 24, bool print = true, SceneryLibrary? scenery = null)
    {
        static T At<T>(List<T> sorted, double q) => sorted[Math.Min(sorted.Count - 1, (int)(q * sorted.Count))];
        var seen = new Dictionary<string, int>();
        List<RandomLevelResult> Make(Func<int, RandomLevelOptions> options, int count)
        {
            var made = new RandomLevelResult?[count];
            // The generator's working state is per thread: levels are made side by side.
            Parallel.For(0, count, k =>
            {
                try { made[k] = RandomLevelGenerator.Generate(options(k), catalog, compile: false, source: source, scenery: scenery); }
                catch (Exception e) when (e is InvalidDataException or InvalidOperationException or ArgumentException) { }
            });
            return [.. made.OfType<RandomLevelResult>()];
        }
        string Line(string what, List<RandomLevelResult> made)
        {
            var rooms = made.Select(r => r.Report.Areas).Order().ToList(); var heights = made.Select(r => r.Report.HeightSpan).Order().ToList(); var faces = made.Select(r => r.Report.Faces).Order().ToList();
            return $"variety {what,-18} rooms {rooms[0]}-{At(rooms, .5)}-{rooms[^1]}, height {heights[0]}-{At(heights, .5)}-{heights[^1]}, faces {faces[0]}-{At(faces, .5)}-{faces[^1]}; " +
                string.Join(", ", made.GroupBy(r => r.Report.Layout).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).Select(g => $"{g.Key} {g.Count()}"));
        }
        // (Spyro the Dragon's kinds; Spyro 2's have checks of their own, KindCases.)
        foreach (var style in LevelKinds.Spyro1)
        {
            var made = Make(k => new RandomLevelOptions { Seed = 7000 + (int)style * 100 + k, Style = style }, seeds);
            check(made.Count == seeds, $"variety {style}: {seeds - made.Count} of {seeds} seeds made no level");
            if (made.Count == 0) continue;
            if (print) Console.WriteLine(Line(style.ToString(), made));
            var layouts = made.GroupBy(r => r.Report.Layout).ToDictionary(g => g.Key, g => g.Count());
            foreach (var (layout, n) in layouts) seen[layout] = seen.GetValueOrDefault(layout) + n;
            var rooms = made.Select(r => r.Report.Areas).Order().ToList(); var heights = made.Select(r => r.Report.HeightSpan).Order().ToList(); var faces = made.Select(r => r.Report.Faces).Order().ToList();
            bool low = style is LevelStyle.Islands;
            check(layouts.Count >= 4 && layouts.Values.Max() <= seeds / 2, $"variety {style}: layouts {string.Join(", ", layouts.Select(l => $"{l.Key} {l.Value}"))}");
            check(rooms[^1] - rooms[0] >= 5 && rooms[^1] >= 1.6 * rooms[0], $"variety {style}: rooms only from {rooms[0]} to {rooms[^1]}");
            check(heights[^1] >= 2.5 * Math.Max(1, heights[0]) && At(heights, .5) >= (low ? 150 : 300) && heights[^1] >= (low ? 300 : 600), $"variety {style}: heights {heights[0]}, {At(heights, .5)}, {heights[^1]}");
            // (Half as many again: every level has its trees and boulders now, a few hundred faces in the smallest too.)
            check(faces[^1] >= 1.5 * faces[0], $"variety {style}: faces only from {faces[0]} to {faces[^1]}");
            var unreachable = made.Where(r => r.Report.RequiredFloors == 0 || r.Report.Unreached + r.Report.NoWayBack > 0.03 * r.Report.RequiredFloors).Select(r => r.Report.Seed).ToList();
            check(unreachable.Count == 0, $"variety {style}: floors out of reach in seeds {string.Join(", ", unreachable)}");
            check(made.Select(r => r.Scene.Fingerprint()).Distinct().Count() == made.Count, $"variety {style}: two seeds made the same level");
            check(made.All(r => r.Report.Faces <= RandomLevelGenerator.FaceTarget(LevelSize.Medium) + SpyroStructuresFaces + SceneryFaces), $"variety {style}: a level of {faces[^1]} faces");
            // Each tree, boulder and piece of the games' own is one group of faces, named by what it is (the editor selects,
            // moves and removes it whole).
            var ungrouped = made.Where(r => r.Scene.Surfaces.Where(f => f.Group != null).Select(f => f.Group!).Distinct().GroupBy(g => g[..g.LastIndexOf(' ')])
                .Any(g => r.Report.Counts.GetValueOrDefault(g.Key) != g.Count()) || !r.Report.Counts.ContainsKey("tree") && !r.Report.Counts.ContainsKey("rock") && r.Scene.Surfaces.Any(f => f.Group != null)).Select(r => r.Report.Seed).ToList();
            check(ungrouped.Count == 0, $"variety {style}: each tree and rock is one group of faces (not in seeds {string.Join(", ", ungrouped)})");
            // Saved by the editor (shown in the view, then captured), a level keeps every face setting the generator gave.
            var shownScene = made[0].Scene with { LevelSourceEntry = _ => 0 };
            var saved = shownScene.Capture(shownScene.ProjectGeometry(), []);
            check(saved.Surfaces.Count == shownScene.Surfaces.Count && saved.Surfaces.Zip(shownScene.Surfaces).All(f => f.First.CloseDetail == f.Second.CloseDetail && f.First.Group == f.Second.Group
                && f.First.Sector == f.Second.Sector && f.First.NoCollision == f.Second.NoCollision && (f.First.DistantColors ?? []).SequenceEqual(f.Second.DistantColors ?? [])),
                $"variety {style}: saved by the editor, a level keeps its faces' close-up cutting, scenery groups and distant colours");
        }
        check(SpyroPlannerLayouts.All(l => seen.GetValueOrDefault(l) >= 5), $"variety: layouts over all kinds {string.Join(", ", seen.OrderBy(l => l.Key, StringComparer.Ordinal).Select(l => $"{l.Key} {l.Value}"))}");
        // Every layout by name, in every size.
        foreach (string layout in SpyroPlannerLayouts)
        {
            var made = Make(k => new RandomLevelOptions { Seed = 7900 + k, Style = k % 2 == 0 ? LevelStyle.Valley : LevelStyle.Castle, Size = (LevelSize)(k % 3), Layout = layout }, 6);
            check(made.Count == 6 && made.Count(r => r.Report.Layout == layout) >= 5 && made.All(r => r.Report.Unreached + r.Report.NoWayBack <= 0.03 * r.Report.RequiredFloors),
                $"variety: asked for {layout}, got {string.Join(", ", made.Select(r => r.Report.Layout))}");
        }
        // Sizes: a large level has more floor than a small one of the same seed, as a rule.
        var small = Make(k => new RandomLevelOptions { Seed = 7950 + k, Style = LevelStyle.Valley, Size = LevelSize.Small }, 12);
        var large = Make(k => new RandomLevelOptions { Seed = 7950 + k, Style = LevelStyle.Valley, Size = LevelSize.Large }, 12);
        check(small.Count == 12 && large.Count == 12 && large.Average(r => r.Report.Faces) >= 1.35 * small.Average(r => r.Report.Faces),
            $"variety: large levels average {(large.Count > 0 ? large.Average(r => r.Report.Faces) : 0):0} faces, small ones {(small.Count > 0 ? small.Average(r => r.Report.Faces) : 0):0}");
        // Houses, castle walls and rivers asked for: they come in most levels that have the room, every floor is still
        // reached both ways, and ooze asked for is what the water is.
        {
            var built = Make(k => new RandomLevelOptions { Seed = 7700 + k, Style = new[] { LevelStyle.Valley, LevelStyle.Castle, LevelStyle.Canyon }[k % 3], Houses = true, Walls = true, Rivers = true, Hazards = true, Liquid = SurfaceRole.Goo }, 18);
            int With(string what) => built.Count(r => r.Report.Counts.GetValueOrDefault(what) > 0);
            if (print) Console.WriteLine($"built: {built.Count} levels, houses in {With("house")}, castle walls in {With("castle wall")}, battlements in {With("battlement")}, rivers in {With("river with a bridge")}, marshes in {With("marsh with a boardwalk") + With("marsh with stepping stones")}");
            check(built.Count == 18 && With("house") >= 12, $"built: houses in only {With("house")} of {built.Count} levels");
            check(With("castle wall") + With("battlement") >= 12 && built.Where(r => r.Report.Style == LevelStyle.Castle).All(r => r.Report.Counts.GetValueOrDefault("battlement") > 0), $"built: castle walls in {With("castle wall")}, battlements in {With("battlement")} of {built.Count}");
            check(With("river with a bridge") >= 6, $"built: rivers in only {With("river with a bridge")} of {built.Count} levels");
            var wet = built.Where(r => r.Report.Counts.Keys.Any(k => k.StartsWith("river") || k.StartsWith("marsh") || k is "pool" or "moat round an island")).ToList();
            // (A hazard floor's second parameter: 0 water, 1 lava, 2 ooze.)
            check(wet.Count > 0 && wet.All(r => r.Scene.Surfaces.Any(f => f.Kind is { Type: 0, Param2: 2 }) && !r.Scene.Surfaces.Any(f => f.Kind is { Type: 0, Param2: 0 or 1 })),
                $"built: ooze asked for, the water of {wet.Count(r => !r.Scene.Surfaces.Any(f => f.Kind is { Type: 0, Param2: 2 }))} levels is not ooze");
            check(built.All(r => r.Report.Unreached + r.Report.NoWayBack <= 0.03 * r.Report.RequiredFloors), $"built: floors out of reach in seeds {string.Join(", ", built.Where(r => r.Report.Unreached + r.Report.NoWayBack > 0.03 * r.Report.RequiredFloors).Select(r => r.Report.Seed))}");
        }
        // Homeworlds.
        foreach (var style in new[] { LevelStyle.Valley, LevelStyle.Castle, LevelStyle.Islands, LevelStyle.Canyon, LevelStyle.Caverns, LevelStyle.SkyIslands })
        {
            var homes = Make(k => new RandomLevelOptions { Seed = 7600 + (int)style * 100 + k, Style = style, Doorways = 5 }, 12);
            if (print && homes.Count > 0) Console.WriteLine(Line("homeworld " + style, homes));
            var kinds = homes.Select(r => r.Report.Layout).Distinct().ToList();
            check(homes.Count == 12 && kinds.Count >= (style == LevelStyle.Caverns ? 2 : 3), $"variety {style} homeworlds: layouts {string.Join(", ", kinds)}");
            check(homes.All(r => r.Doorways.Count == 5), $"variety {style} homeworlds: doorway places {string.Join(", ", homes.Select(r => r.Doorways.Count))}");
            check(homes.All(r => r.Report.Unreached + r.Report.NoWayBack <= 0.03 * r.Report.RequiredFloors), $"variety {style} homeworlds: floors out of reach");
            // Every doorway place of every one of them keeps the doorway rules (three checks a doorway, as one).
            foreach (var home in homes)
            {
                List<string> wrong = [];
                DoorwayFloors(home, $"{style} {home.Report.Seed}", (ok, problem) => { if (!ok) wrong.Add(problem); });
                check(wrong.Count == 0, string.Join("; ", wrong));
            }
        }
    }

    /// <summary>Every doorway place of a homeworld has level floor both ways while its room lasts (Spyro comes out in
    /// front of a doorway, or with some homeworlds' doorways just behind it), floor of some kind on to 720 in front (a
    /// path's slope), and no wall near the way in and out.</summary>
    public static void DoorwayFloors(RandomLevelResult home, string what, Action<bool, string> check)
    {
        var floors = new LevelFill.FloorGrid(home.Scene);
        foreach (var door in home.Doorways)
        {
            var (fx, fy) = DoorwayShapes.Facing(door.Heading);
            var walk = Enumerable.Range(-(int)(Math.Min(door.ClearBehind, 420) / 60), (int)(door.ClearFront / 60) + (int)(Math.Min(door.ClearBehind, 420) / 60) + 1)
                .Select(n => new Spyro.Editor.Core.Primitives.Vector3f(door.Position.X - (float)fx * n * 60, door.Position.Y - (float)fy * n * 60, door.Position.Z)).ToList();
            // (The doorway may stand up two low steps, on its platform: the ground round it lies so much lower.)
            check(door.ClearFront >= 480 && door.ClearBehind >= 150 && floors.Holds(walk, DoorCourt.On ? 30 + 2 * (float)DoorCourt.Step : 30), $"{what} homeworld doorway at {door.Position}: no level floor in front of it ({door.ClearFront:0}) or behind it ({door.ClearBehind:0})");
            var beyond = Enumerable.Range(0, 13).Select(n => new Spyro.Editor.Core.Primitives.Vector3f(door.Position.X - (float)fx * n * 60, door.Position.Y - (float)fy * n * 60, door.Position.Z)).ToList();
            check(floors.Holds(beyond, 200), $"{what} homeworld doorway at {door.Position}: no floor 720 in front of it");
            float wall = walk.Min(q => WallDistance(home.Scene, q));
            var worst = walk.MinBy(q => WallDistance(home.Scene, q));
            check(wall >= 50, $"{what} homeworld doorway at {door.Position} (heading {door.Heading}, clear {door.ClearFront:0} in front, {door.ClearBehind:0} behind{(door.Plaza ? ", in the plaza" : "")}): a wall {wall:0} units from its way in at {worst}");
        }
    }

    /// <summary>Random objects as the card asks for them at a treasure and difficulty: every kind of chest, the way
    /// out, three dragons and a thief.</summary>
    public static LevelScatter.Plan Scatter(SceneDocument scene, long seed, int treasure, LevelDifficulty difficulty, bool highGems = false) =>
        LevelScatter.Make(scene, new LevelScatter.Request(seed, LevelScatter.EnemiesFor(treasure, difficulty), LevelScatter.AnimalsFor(difficulty), treasure, 236)
        {
            Exit = true, Dragons = 3, ThiefRoutes = [6], ChestKinds = LevelScatter.Chests.ToHashSet(), Difficulty = difficulty, TealGems = highGems, RainbowGems = highGems,
            Scenery = new Dictionary<LevelScatter.Kind, int> { [LevelScatter.Kind.Tree] = 12, [LevelScatter.Kind.Light] = 10, [LevelScatter.Kind.WallLight] = 6, [LevelScatter.Kind.Plant] = 16 },
        }, scene.GemSpots);

    /// <summary>The kind names study/objects2.py groups objects by.</summary>
    public static string StudyKind(LevelScatter.Kind kind) => kind switch
    {
        LevelScatter.Kind.Enemy => "enemy", LevelScatter.Kind.Animal => "fodder", LevelScatter.Kind.Exit => "exit", LevelScatter.Kind.Dragon => "dragon", LevelScatter.Kind.Thief => "thief",
        LevelScatter.Kind.Key => "key", LevelScatter.Kind.LifeChest => "chest:life", LevelScatter.Kind.LockedChest => "chest:locked", LevelScatter.Kind.Egg => "egg",
        LevelScatter.Kind.Tree => "prop:tree", LevelScatter.Kind.Light or LevelScatter.Kind.WallLight => "prop:light", LevelScatter.Kind.Plant => "prop:plant", _ => "chest:any",
    };

    private static readonly string[] SpyroPlannerLayouts = ["journey", "loop", "hub", "arena", "climb", "gorge", "web", "field", "plateaus", "terraces", "courts"];
    /// <summary>The faces a level's towers and trees may add to its land.</summary>
    private const int SpyroStructuresFaces = 900;
    /// <summary>What made trees, boulders and spires may add on top of that (SpyroStructures.SceneryFaces).</summary>
    private const int SceneryFaces = 860;

    /// <summary>The parts of the whole run, each on its own with --part: the gate runs them side by side. Together they
    /// make every check of a run without --part, once.</summary>
    public static readonly string[] Parts = ["levels", "variety", "scenery", "cross-game", "yotd-looks", "swim", "kinds", "paths", "insomniac", "branches", "textures-paths", "supercharge", "grounding", "three-games", "liquids", "true-levels", "feel", "texture-roles", "paint", "places"];

    public static async Task<int> Run(string repo, string? maps, int seedsPerStyle, string? only = null, string? part = null)
    {
        if (part != null && (only != null || !Parts.Contains(part))) { Console.WriteLine($"FAIL no part called {part}: {string.Join(", ", Parts)}"); return 1; }
        // Whether this run makes the section's checks (a run of one style makes only that style's levels).
        bool Section(string name) => only == null && (part == null || part == name);
        var clock = Stopwatch.StartNew(); double told = 0;
        void Took(string name) { double now = clock.Elapsed.TotalSeconds; if (now - told >= 0.5) Console.WriteLine($"section {name}: {now - told:0.0} s"); told = now; }
        var catalog = LevelCatalog.Load(repo);
        var source = LookSource();
        var library = Scenery();
        if (library != null) Console.WriteLine($"scenery library: {library.Pieces.Count} pieces, {library.Pieces.Count(p => p.Reviewed)} looked at");
        int checks = 0, failures = 0;
        // RANDOM_LEVEL_SAY=1: the checks that pass say what they measured too.
        bool say = Environment.GetEnvironmentVariable("RANDOM_LEVEL_SAY") is { Length: > 0 };
        void Check(bool ok, string what) { checks++; if (!ok) { failures++; Console.WriteLine("FAIL " + what); } else if (say) Console.WriteLine("ok   " + what); }
        // A full save table can put less treasure in actual enemy drops than the plan expected.
        if (Section("levels"))
        {
        int[] cramped = [.. Enumerable.Repeat(25, 19), .. Enumerable.Repeat(2, 5)];
        int[] fitted = LevelScatter.FitPlacedTreasure(cramped, 11, 500);
        Check(fitted.Sum() == 500 && fitted.Take(11).All(v => v == 25) &&
              fitted.Skip(11).All(v => LevelScatter.Colours.Contains(v)),
            "a full gem and reward layout reaches 500 after five enemies start with green drops");
        Check(LevelScatter.FitPlacedTreasure([25, 10], 1, 49).SequenceEqual([25, 10]),
            "keep the nearest reachable reward total below a request that needs another slot");
        }
        var fingerprints = new HashSet<string>();
        double highAway = 0, looseAway = 0; int highCount = 0, looseCount = 0;
        var styles = LevelKinds.Spyro1.ToArray();
        var sizes = Enum.GetValues<LevelSize>();
        var themesSeen = new HashSet<string>();
        if (maps != null) Directory.CreateDirectory(maps);
        if (Section("levels"))
        {
            // Every doorway shape at every size and turn: the destination's sky, which the game draws in the opening,
            // fits its frame: the frame's front begins at the opening's edge all the way round (but the floor), and
            // covers next to none of the opening (a keystone and the footings lap a few units over it).
            static bool Inside(List<(double U, double V)> polygon, double u, double v)
            {
                bool inside = false;
                for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
                    if (polygon[i].V > v != polygon[j].V > v && u < polygon[i].U + (polygon[j].U - polygon[i].U) * (v - polygon[i].V) / (polygon[j].V - polygon[i].V)) inside = !inside;
                return inside;
            }
            foreach (var shape in DoorwayShapes.All)
                foreach (double scale in new[] { 0.75, 0.9, 1.0, 1.15, 1.3, 1.5 })
                    foreach (int heading in new[] { 0, 37, 64, 150, 233 })
                    {
                        var at = new Spyro.Editor.Core.Primitives.Vector3f(4000, 4000, 500);
                        var (fx, fy) = DoorwayShapes.Facing(heading);
                        var opening = DoorwayShapes.Opening(shape, scale).ToList();
                        double depth = shape.FrameDepth * scale;
                        var fronts = DoorwayShapes.Frame(shape, scale, at, heading).Where(f => f.Part == DoorwayFramePart.Face &&
                            f.Corners.All(c => (c.X - at.X) * fx + (c.Y - at.Y) * fy < -depth + 1.5))
                            .Select(f => f.Corners.Select(c => (U: -(c.X - at.X) * fy + (c.Y - at.Y) * fx, V: (double)(c.Z - at.Z))).ToList()).ToList();
                        int samples = 0, covered = 0;
                        double width = opening.Max(q => q.U), height = opening.Max(q => q.V);
                        for (double u = -width; u <= width; u += 4)
                            for (double v = 2; v <= height; v += 4)
                            {
                                if (!Inside(opening, u, v)) continue;
                                // Three units in from the opening's edge: the frame's corners are whole units, so its
                                // inner edge may lie a unit to either side of the opening's.
                                bool edge = false;
                                for (int e = 0; e + 1 < opening.Count && !edge; e++)
                                {
                                    var a = opening[e]; var b = opening[e + 1];
                                    double du = b.U - a.U, dv = b.V - a.V, l = Math.Sqrt(du * du + dv * dv);
                                    edge = ((u - a.U) * -dv + (v - a.V) * du) / l < 3;
                                }
                                if (edge) continue;
                                samples++;
                                if (fronts.Any(f => Inside(f, u, v))) covered++;
                            }
                        int open = 0;
                        for (int e = 0; e + 1 < opening.Count; e++)
                        {
                            var a = opening[e]; var b = opening[e + 1];
                            double du = b.U - a.U, dv = b.V - a.V, l = Math.Sqrt(du * du + dv * dv), mu = (a.U + b.U) / 2 + dv / l * 4, mv = (a.V + b.V) / 2 - du / l * 4;
                            if (mv > 3 && !fronts.Any(f => Inside(f, mu, mv))) open++;
                        }
                        Check(DoorwayShapes.Check(opening) == null && samples > 200 && covered <= 0.02 * samples && open == 0,
                            $"doorway {shape.Id} at {scale} heading {heading}: the frame covers {covered} of {samples} of the opening and leaves {open} of its edges open");
                    }
        }
        foreach (var style in styles.Where(x => Section("levels") || x.ToString() == only))
            for (int k = 0; k < seedsPerStyle; k++)
            {
                long seed = 1000 + (int)style * 100 + k;
                var options = new RandomLevelOptions { Seed = seed, Style = style, Size = sizes[k % sizes.Length],
                    ChargePaths = Environment.GetEnvironmentVariable("RANDOM_CHARGE") == "1" ? true : null };
                var watch = Stopwatch.StartNew();
                RandomLevelResult r;
                try { r = RandomLevelGenerator.Generate(options, catalog, source: source, scenery: library); }
                catch (Exception e) when (e is InvalidDataException or InvalidOperationException or ArgumentException)
                { Check(false, $"{style} seed {seed}: {e.Message}"); continue; }
                long ms = watch.ElapsedMilliseconds;
                var rep = r.Report;
                themesSeen.Add(rep.Theme);
                Console.WriteLine($"{style,-10} seed {seed} {options.Size,-6} {rep.Theme,-9} {rep.Faces,5} faces {rep.Materials,2} tex areas {rep.Areas,2} " +
                    $"req {rep.RequiredFloors,6} unreached {rep.Unreached,4} noback {rep.NoWayBack,4} traps {rep.Traps,4} glideOnly {rep.GlideOnlyAreas} tries {rep.Attempts} {ms} ms | {rep.Features}");
                Console.WriteLine("    " + string.Join(", ", rep.Counts.Select(c => $"{c.Key} {c.Value}")) + (rep.DrawPlan != null ? " | " + rep.DrawPlan : ""));
                foreach (var note in rep.Notes) Console.WriteLine("    note: " + note);
                try { r.Scene.Validate(); Check(true, ""); } catch (InvalidDataException e) { Check(false, $"{style} {seed} validate: {e.Message}"); }
                Check(rep.Faces <= SceneDocument.MaxSurfaces, $"{style} {seed} faces {rep.Faces}");
                Check(rep.Materials <= 127, $"{style} {seed} materials {rep.Materials}");
                double bad = rep.RequiredFloors == 0 ? 1 : (rep.Unreached + rep.NoWayBack) / (double)rep.RequiredFloors;
                Check(rep.RequiredFloors > 0 && bad <= 0.03, $"{style} {seed} reachability: {rep.Unreached} unreached, {rep.NoWayBack} without a way back of {rep.RequiredFloors}");
                float lowest = r.Scene.Surfaces.Min(s => s.Vertices.Min(v => v.Z));
                Check(lowest >= 64 + 32, $"{style} {seed} lowest face {lowest}");
                Check(NewWorldDocument.IsValidName(r.Scene.Name), $"{style} {seed} name '{r.Scene.Name}'");
                try { NativeAuthoredSpawn.RequirePortalArrivalSupported(r.Scene); Check(true, ""); } catch (InvalidDataException e) { Check(false, $"{style} {seed} spawn: {e.Message}"); }
                Check(fingerprints.Add(r.Scene.Fingerprint()), $"{style} {seed} same level as another seed");
                if (k == 0)
                {
                    // The same level again in this process, and in a process of its own (cells kept in hash sets
                    // enumerate in a different order in every process; the level must not depend on it).
                    var again = RandomLevelGenerator.Generate(options, catalog, source: source, scenery: library);
                    string other = OtherProcessFingerprint(seed, style, options.Size, repo);
                    Check(again.Scene.Fingerprint() == r.Scene.Fingerprint() && other == r.Scene.Fingerprint(), $"{style} {seed} not the same level every time ({other})");
                }
                if (k == 0)
                {
                    // Fill In What the Level Needs works on it: dragons, a way home and gems find floor to stand on.
                    var fill = LevelFill.Make(r.Scene, 3, [4], true, 300, r.Scene.GemSpots);
                    Check(fill.Dragons.Count == 3 && fill.Exit != null, $"{style} {seed} Fill In placed {fill.Dragons.Count} dragons, exit {fill.Exit != null}: {string.Join(" ", fill.Notes)}");
                    Check(fill.Gems.Count >= 10 && fill.ReachableCells > 200, $"{style} {seed} Fill In placed {fill.Gems.Count} gems over {fill.ReachableCells} cells");
                    // Random objects: the way out, dragons, a thief, enemies, animals, every kind of chest, a key,
                    // dragonfly eggs and gems find places; the treasure is exactly what was asked for, in every
                    // colour; a seed gives the same arrangement again and another seed another.
                    var want = new LevelScatter.Request(seed, 10, 5, 300, 200)
                    { Dragons = 3, ThiefRoutes = [6], Exit = true, ChestKinds = LevelScatter.Chests.ToHashSet(), Eggs = 2 };
                    var scatter = LevelScatter.Make(r.Scene, want, r.Scene.GemSpots);
                    var scarce = new LevelScatter.Request(seed, 20, 0, 200, 18) { EnemySaveRows = 3 };
                    var sparse = LevelScatter.Make(r.Scene, scarce, r.Scene.GemSpots);
                    int usedRows = sparse.Gems.Count + sparse.Items.Sum(item => item.Kind == LevelScatter.Kind.Enemy ? scarce.EnemySaveRows : 1);
                    Check(usedRows <= scarce.MaxObjects && sparse.Treasure > 0,
                        $"{style} {seed} a crowded level budgets enemy helpers and leaves room for treasure");
                    if (style == LevelStyle.Caverns)
                    {
                        var busy = LevelScatter.Make(r.Scene, new LevelScatter.Request(seed, 16, 8, 500, 28)
                        { Dragons = 2, Exit = true, Eggs = 21, ChestKinds = LevelScatter.Chests.ToHashSet() }, r.Scene.GemSpots);
                        var reachable = busy.Grid!.Walk(r.Scene.Spawn, requireReturn: true, swim: r.Scene.Swimming);
                        Check(busy.Of(LevelScatter.Kind.Egg).Count() == 21 &&
                            busy.Items.All(item => reachable.ContainsKey(busy.Grid.Nearest(item.Position))),
                            $"{style} {seed} optional encounters leave room for the requested crossover pickups on returnable floor");
                    }
                    int Of(LevelScatter.Kind kind) => scatter.Of(kind).Count();
                    // (An egg or orb is something to go and find, not in view of the start: 2026-12-26.)
                    double nearestReward = scatter.Of(LevelScatter.Kind.Egg).Select(e => Math.Sqrt(Math.Pow(e.Position.X - r.Scene.Spawn.X, 2) + Math.Pow(e.Position.Y - r.Scene.Spawn.Y, 2))).DefaultIfEmpty(0).Min();
                    Check(Of(LevelScatter.Kind.Exit) == 1 && Of(LevelScatter.Kind.Dragon) == 3 && Of(LevelScatter.Kind.Thief) == 1 && Of(LevelScatter.Kind.Enemy) >= 5 &&
                        Of(LevelScatter.Kind.Animal) >= 2 && Of(LevelScatter.Kind.Basket) >= 2 && Of(LevelScatter.Kind.StrongChest) >= 1 && Of(LevelScatter.Kind.LifeChest) == 1 &&
                        Of(LevelScatter.Kind.LockedChest) == Of(LevelScatter.Kind.Key) && Of(LevelScatter.Kind.Egg) == 2 && nearestReward >= 700 && scatter.Gems.Count >= 12,
                        $"{style} {seed} random objects: {string.Join(", ", scatter.Items.GroupBy(i => i.Kind).Select(g => g.Count() + " " + g.Key))}, {scatter.Gems.Count} gems in {scatter.Rooms} rooms, the nearest egg {nearestReward:0} from the start: {string.Join(" ", scatter.Notes)}");
                    Check(scatter.Treasure == 300, $"{style} {seed} random objects' treasure is {scatter.Treasure}, not 300: {string.Join(" ", scatter.Notes)}");
                    Check(LevelScatter.Colours.All(c => scatter.Gems.Any(g => g.Value == c)), $"{style} {seed} gem colours: {string.Join(",", scatter.Gems.Select(g => g.Value).Distinct().Order())}");
                    string Shape(LevelScatter.Plan plan) => string.Join(";", plan.Items.Select(x => x.Kind + "@" + x.Position + "=" + x.Reward).Concat(plan.Gems.Select(g => g.Position + "=" + g.Value)));
                    Check(Shape(LevelScatter.Make(r.Scene, want, r.Scene.GemSpots)) == Shape(scatter), $"{style} {seed} random objects differ for the same seed");
                    Check(Shape(LevelScatter.Make(r.Scene, want with { Seed = seed + 1 }, r.Scene.GemSpots)) != Shape(scatter), $"{style} {seed} random objects the same for another seed");
                    var all = scatter.Items.Select(x => x.Position).Concat(scatter.Gems.Select(g => g.Position)).ToList();
                    Check(scatter.Grid != null && scatter.Grid.Holds(all, 200), $"{style} {seed} random objects off the floor");
                    // Nothing stands in a wall, a tower or a tree: every upright face keeps its distance.
                    float tight = all.Count == 0 ? 0 : all.Min(q => WallDistance(r.Scene, q));
                    Check(tight >= 20, $"{style} {seed} a random object stands {tight:0} units from a wall");
                    Check(scatter.Of(LevelScatter.Kind.Enemy).All(e => MathF.Sqrt((e.Position.X - r.Scene.Spawn.X) * (e.Position.X - r.Scene.Spawn.X) + (e.Position.Y - r.Scene.Spawn.Y) * (e.Position.Y - r.Scene.Spawn.Y)) >= 400),
                        $"{style} {seed} an enemy stands at the start");
                    // Small and odd totals come out exact too.
                    foreach (int treasure in new[] { 57, 123, 500 })
                    {
                        var other = LevelScatter.Make(r.Scene, want with { Treasure = treasure, Seed = seed + treasure }, r.Scene.GemSpots);
                        Check(other.Treasure == treasure, $"{style} {seed} treasure {other.Treasure}, not {treasure}: {string.Join(" ", other.Notes)}");
                    }
                    // Scenery: trees, torches, wall lamps and flowers find places on the floor (wall lamps on a wall
                    // over it), none where Spyro arrives or on top of anything else, and the treasure is as exact with
                    // them as without.
                    {
                        var withScenery = want with { Scenery = new Dictionary<LevelScatter.Kind, int> { [LevelScatter.Kind.Tree] = 6, [LevelScatter.Kind.Light] = 6, [LevelScatter.Kind.WallLight] = 4, [LevelScatter.Kind.Plant] = 8 } };
                        var dressed = LevelScatter.Make(r.Scene, withScenery, r.Scene.GemSpots);
                        var scenery = dressed.Items.Where(i => i.Kind is LevelScatter.Kind.Tree or LevelScatter.Kind.Light or LevelScatter.Kind.WallLight or LevelScatter.Kind.Plant).ToList();
                        var others = dressed.Items.Except(scenery).Select(i => i.Position).Concat(dressed.Gems.Select(g => g.Position)).ToList();
                        // Apart on the floor; things a storey apart in height are apart too.
                        float Flat(Spyro.Editor.Core.Primitives.Vector3f a, Spyro.Editor.Core.Primitives.Vector3f b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y) + (a.Z - b.Z) * (a.Z - b.Z) / 4);
                        Check(scenery.Count >= 10 && scenery.Count(i => i.Kind == LevelScatter.Kind.Plant) >= 3 && scenery.Count(i => i.Kind == LevelScatter.Kind.Tree) >= 1 &&
                            scenery.Count(i => i.Kind == LevelScatter.Kind.Tree) <= 6 && scenery.Count(i => i.Kind == LevelScatter.Kind.Plant) <= 8,
                            $"{style} {seed} scenery: {string.Join(", ", scenery.GroupBy(i => i.Kind).Select(g => g.Count() + " " + g.Key))}");
                        Check(dressed.Treasure == 300 && dressed.Grid!.Holds(scenery.Select(i => i.Position), 200), $"{style} {seed} scenery: treasure {dressed.Treasure}, or a piece of it off the floor");
                        Check(scenery.All(i => Flat(i.Position, r.Scene.Spawn) >= 250) && scenery.Where(i => i.Kind != LevelScatter.Kind.WallLight).All(i => others.All(o => Flat(o, i.Position) >= 60)),
                            $"{style} {seed} scenery stands where Spyro arrives or on another object: " + string.Join("; ", scenery.Where(i => Flat(i.Position, r.Scene.Spawn) < 250 || i.Kind != LevelScatter.Kind.WallLight && others.Any(o => Flat(o, i.Position) < 60))
                                .Select(i => $"{i.Kind} at {i.Position.X:0},{i.Position.Y:0},{i.Position.Z:0}, {Flat(i.Position, r.Scene.Spawn):0} from the start, {others.Min(o => Flat(o, i.Position)):0} from {dressed.Items.Except(scenery).OrderBy(o => Flat(o.Position, i.Position)).First().Kind}")));
                        // What stands on the floor keeps off the walls like everything else; a wall lamp is at a wall.
                        var standing = scenery.Where(i => i.Kind != LevelScatter.Kind.WallLight).ToList();
                        float close = standing.Count == 0 ? 99 : standing.Min(i => WallDistance(r.Scene, i.Position));
                        var lamps = scenery.Where(i => i.Kind == LevelScatter.Kind.WallLight).ToList();
                        float lampWall = lamps.Count == 0 ? 0 : lamps.Max(i => WallDistance(r.Scene, i.Position with { Z = i.Position.Z - 90 }));
                        Check(close >= 20 && lampWall <= 48, $"{style} {seed} scenery: a tree or a torch {close:0} from a wall, a wall lamp {lampWall:0} from its wall");
                        Check(Shape(LevelScatter.Make(r.Scene, withScenery, r.Scene.GemSpots)) == Shape(dressed), $"{style} {seed} scenery differs for the same seed");
                    }
                    // Teal (50) and rainbow (100) gems: off unless asked for; asked for, a rare few take their part of
                    // the treasure, each alone at a hard place far from the start, and the total is still exact.
                    Check(scatter.HighGems.Count == 0, $"{style} {seed} teal or rainbow gems that were not asked for");
                    foreach (var (treasure, teal, rainbow) in new[] { (300, true, true), (500, true, true), (1000, true, true), (300, true, false), (300, false, true), (120, true, true) })
                    {
                        var rich = LevelScatter.Make(r.Scene, want with { Treasure = treasure, TealGems = teal, RainbowGems = rainbow, Seed = seed + 7 * treasure }, r.Scene.GemSpots);
                        var (teals, rainbows) = LevelScatter.HighGemsFor(treasure, teal, rainbow);
                        float Flat(Spyro.Editor.Core.Primitives.Vector3f a, Spyro.Editor.Core.Primitives.Vector3f b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
                        Check(rich.Treasure == treasure && rich.HighGems.Count(g => g.Value == 50) == teals && rich.HighGems.Count(g => g.Value == 100) == rainbows && rich.HighGems.All(g => g.Value is 50 or 100),
                            $"{style} {seed} treasure {treasure} with teal {teal} rainbow {rainbow}: {rich.Treasure}, gems {string.Join(",", rich.HighGems.Select(g => g.Value))} (wanted {teals} teal, {rainbows} rainbow): {string.Join(" ", rich.Notes)}");
                        Check(rich.HighGems.All(g => Flat(g.Position, r.Scene.Spawn) >= 480 && rich.Gems.All(o => Flat(o.Position, g.Position) >= 150) && rich.Items.All(o => Flat(o.Position, g.Position) >= 120)) &&
                            rich.Grid!.Holds(rich.HighGems.Select(g => g.Position), 40) && rich.HighGems.All(g => WallDistance(r.Scene, g.Position) >= 20),
                            $"{style} {seed} treasure {treasure}: a teal or rainbow gem is not alone on open floor away from the start");
                        if (treasure == 1000)
                        {
                            // The hardest places: further from the start than the level's loose gems are as a rule.
                            double Away(Spyro.Editor.Core.Primitives.Vector3f p) => Flat(p, r.Scene.Spawn);
                            highAway += rich.HighGems.Sum(g => Away(g.Position)); highCount += rich.HighGems.Count;
                            looseAway += rich.Gems.Sum(g => Away(g.Position)); looseCount += rich.Gems.Count;
                        }
                    }
                    // An easy and a Kaizo arrangement: the treasure is still exact, and no enemy stands at the start.
                    foreach (var hard in new[] { LevelDifficulty.Easy, LevelDifficulty.Kaizo })
                    {
                        var other = LevelScatter.Make(r.Scene, want with { Difficulty = hard, Enemies = hard == LevelDifficulty.Kaizo ? 24 : 6, Animals = hard == LevelDifficulty.Kaizo ? 0 : 8 }, r.Scene.GemSpots);
                        int foes = other.Of(LevelScatter.Kind.Enemy).Count();
                        Check(other.Treasure == 300 && foes >= (hard == LevelDifficulty.Kaizo ? 8 : 3) && (hard != LevelDifficulty.Kaizo || !other.Of(LevelScatter.Kind.Animal).Any()) &&
                            other.Of(LevelScatter.Kind.Enemy).All(e => MathF.Sqrt((e.Position.X - r.Scene.Spawn.X) * (e.Position.X - r.Scene.Spawn.X) + (e.Position.Y - r.Scene.Spawn.Y) * (e.Position.Y - r.Scene.Spawn.Y)) >= 400),
                            $"{style} {seed} {hard} objects: treasure {other.Treasure}, {foes} enemies: {string.Join(" ", other.Notes)}");
                    }
                    // The joins the in-game route checks play are in the report.
                    Check(rep.Links.Count >= rep.Areas - 1, $"{style} {seed} {rep.Links.Count} links for {rep.Areas} areas");
                }
                if (k == 0)
                {
                    // A homeworld of this seed: a place for each of five doorways, on the floor, with open level floor in
                    // front for Spyro to come back out onto; every floor still reachable; with the doorways built (a new
                    // world's: four levels and the way back) it is a level the game can hold; random objects keep out of
                    // the doorways' way.
                    try
                    {
                        var home = RandomLevelGenerator.Generate(options with { Doorways = 5 }, catalog, source: source, scenery: library);
                        var h = home.Report;
                        Console.WriteLine($"    homeworld {h.Faces,5} faces areas {h.Areas,2} doorways {home.Doorways.Count} req {h.RequiredFloors,5} unreached {h.Unreached} noback {h.NoWayBack} | {string.Join(", ", h.Counts.Select(c => $"{c.Key} {c.Value}"))}");
                        Check(home.Doorways.Count == 5, $"{style} {seed} homeworld has {home.Doorways.Count} doorway places: {string.Join(" ", h.Notes)}");
                        Check(h.RequiredFloors > 0 && (h.Unreached + h.NoWayBack) <= 0.03 * h.RequiredFloors, $"{style} {seed} homeworld: {h.Unreached} unreached, {h.NoWayBack} without a way back of {h.RequiredFloors}");
                        DoorwayFloors(home, $"{style} {seed}", Check);
                        var destinations = new[] { 71, 72, 73, 74 }.Select(id => new DoorwayDestination(id, "LEVEL " + (id - 70), false, null))
                            .Append(new DoorwayDestination(10, "Artisans", false, SceneDoorways.WayBackNote)).ToArray();
                        var (built, added, problems) = SceneDoorways.AddAll(home.Scene with { WorldLevelId = NewWorldDocument.Homeworld }, home.Doorways, destinations,
                            LevelThemes.DoorwayShape(h.Theme), home.DoorwayMaterial!);
                        Check(added.Count == home.Doorways.Count && built.Portals?.Count == added.Count, $"{style} {seed} homeworld built {added.Count} doorways: {string.Join(" ", problems)}");
                        Check(built.Portals!.All(d => d.FrameFaces is { Count: > 20 }), $"{style} {seed} a homeworld doorway has no frame");
                        // Each doorway in the look dealt to it (since 2026-12-22 by the level behind it, DoorwayStyles: here none is
                        // known, so any of the shapes), a size of its own, framed in the level's own stone, hardly two alike; and
                        // it has room where it stands (no wall within its frame's reach).
                        Check(home.Doorways.Select((d, k) => d.Shape == home.DoorwayLooks[k].Shape.Id && DoorwayShapes.Find(d.Shape) != null).All(own => own) && home.Doorways.Select(d => d.Shape).Distinct().Count() >= 4
                            && home.Doorways.All(d => d.Scale is >= 0.9f and <= 1.3f && d.Face != null && home.Materials.Contains(d.Face) && d.FaceTint != null),
                            $"{style} {seed} homeworld doorway looks: {string.Join(", ", home.Doorways.Select(d => $"{d.Shape} x{d.Scale}"))}");
                        Check(built.Portals!.Zip(home.Doorways.OrderBy(d => d.Position.X)).Count() == home.Doorways.Count && built.Portals!.All(d => home.Doorways.Any(x => x.Position == d.Position && x.Shape == d.Shape)),
                            $"{style} {seed} a homeworld doorway was not built in its own look");
                        float reach = float.MaxValue;
                        foreach (var d in built.Portals!)
                        {
                            var shape = DoorwayShapes.Find(d.Shape)!;
                            var (fx, fy) = DoorwayShapes.Facing(d.Heading);
                            float half = (float)((shape.Width / 2 + shape.FrameWidth + 16) * d.SizeScale);
                            foreach (float side in new[] { -half, 0, half })
                                reach = Math.Min(reach, WallDistance(home.Scene, new(d.Position.X - (float)fy * side, d.Position.Y + (float)fx * side, d.Position.Z)));
                        }
                        Check(reach >= 24, $"{style} {seed} a homeworld doorway's frame stands {reach:0} units from a wall");
                        Console.WriteLine($"    doorways: {string.Join(", ", built.Portals!.Select(d => $"{d.DestinationLevelId} {d.Shape} x{d.SizeScale:0.00}"))}");
                        try { NativeAuthoredMesh.Compile(built, [.. built.Surfaces.Select(f => f.Material).OfType<AuthoredMaterial>().Distinct()]); Check(true, ""); }
                        catch (InvalidDataException e) { Check(false, $"{style} {seed} homeworld with its doorways: {e.Message}"); }
                        var things = LevelScatter.Make(built, new LevelScatter.Request(seed, 6, 5, 200, 150) { ChestKinds = LevelScatter.Chests.ToHashSet(), Exit = true }, built.GemSpots);
                        var stand = things.Items.Select(x => x.Position).Concat(things.Gems.Select(g => g.Position)).ToList();
                        float nearest = float.MaxValue;
                        foreach (var door in built.Portals!)
                        {
                            var (fx, fy) = DoorwayShapes.Facing(door.Heading);
                            foreach (var q in stand)
                                for (int n = -4; n <= 11; n++)
                                    nearest = Math.Min(nearest, MathF.Sqrt(MathF.Pow(q.X - (door.Position.X - (float)fx * n * 60), 2) + MathF.Pow(q.Y - (door.Position.Y - (float)fy * n * 60), 2)));
                        }
                        Check(stand.Count >= 20 && nearest >= 60, $"{style} {seed} homeworld: {stand.Count} random objects, the nearest {nearest:0} units from a doorway's way in");
                    }
                    catch (Exception e) when (e is InvalidDataException or InvalidOperationException or ArgumentException) { Check(false, $"{style} {seed} homeworld: {e.Message}"); }
                }
                if (k == 1)
                {
                    // Every difficulty of this seed is a level the game can hold whose every floor is reachable, and
                    // each is another level.
                    foreach (var difficulty in new[] { LevelDifficulty.Easy, LevelDifficulty.Hard, LevelDifficulty.Kaizo })
                    {
                        try
                        {
                            var other = RandomLevelGenerator.Generate(options with { Difficulty = difficulty }, catalog);
                            var o = other.Report;
                            Console.WriteLine($"    {difficulty,-6} {o.Faces,5} faces areas {o.Areas,2} req {o.RequiredFloors,5} unreached {o.Unreached} noback {o.NoWayBack} | {string.Join(", ", o.Counts.Select(c => $"{c.Key} {c.Value}"))}");
                            Check(o.RequiredFloors > 0 && (o.Unreached + o.NoWayBack) <= 0.03 * o.RequiredFloors, $"{style} {seed} {difficulty}: {o.Unreached} unreached, {o.NoWayBack} without a way back of {o.RequiredFloors}");
                            Check(other.Scene.Fingerprint() != r.Scene.Fingerprint(), $"{style} {seed} {difficulty} is the medium level");
                        }
                        catch (Exception e) when (e is InvalidDataException or InvalidOperationException or ArgumentException) { Check(false, $"{style} {seed} {difficulty}: {e.Message}"); }
                    }
                }
                if (maps != null)
                {
                    // Three times larger, so it can be looked at.
                    int w = r.MapWidth * 3, h = r.MapHeight * 3;
                    var big = new Rgba32[w * h];
                    for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) big[y * w + x] = r.Map[(y / 3) * r.MapWidth + x / 3];
                    await TerrainTexturePngWriter.WriteRgbaAsync(Path.Combine(maps, $"{style}-{seed}.png"), w, h, big);
                }
            }
        Took("levels");
        if (Section("levels")) Check(themesSeen.Count >= 4, $"only {themesSeen.Count} themes across the styles");
        if (Section("levels"))
        {
            Check(highCount >= 12 && highAway / highCount >= 1.15 * looseAway / Math.Max(1, looseCount),
                $"teal and rainbow gems lie {highAway / Math.Max(1, highCount):0} from the start on average, loose gems {looseAway / Math.Max(1, looseCount):0}: not the harder places");
            // How many of them a treasure gets.
            (int, bool, bool, int, int)[] allotments = [(99, true, false, 0, 0), (100, true, false, 1, 0), (300, true, false, 1, 0), (1000, true, false, 4, 0), (199, false, true, 0, 0), (200, false, true, 0, 1),
                (700, false, true, 0, 2), (2000, false, true, 0, 3), (149, true, true, 0, 0), (150, true, true, 1, 0), (299, true, true, 1, 0), (300, true, true, 1, 1), (500, true, true, 1, 1), (800, true, true, 2, 2),
                (2000, true, true, 3, 2), (500, false, false, 0, 0)];
            foreach (var (treasure, teal, rainbow, teals, rainbows) in allotments)
                Check(LevelScatter.HighGemsFor(treasure, teal, rainbow) == (teals, rainbows), $"a treasure of {treasure} (teal {teal}, rainbow {rainbow}) gets {LevelScatter.HighGemsFor(treasure, teal, rainbow)}, not ({teals}, {rainbows})");
        }
        if (Section("variety")) Variety(catalog, source, Check, scenery: library);
        Took("variety");
        // The games' own scenery (a library made here from made shapes: the same checks with or without the level cache).
        if (Section("scenery")) SceneryCases.Run(catalog, Check);
        Took("scenery");
        // Both games' looks (made-up Spyro 2 measurements; levels made without them pinned to their fingerprints from before).
        if (Section("cross-game")) CrossGameCases.Run(catalog, Check, pinned: source == null && library == null);
        Took("cross-game");
        // Year of the Dragon's looks (made-up measurements of Sunny Villa): the third game's looks, all three games, mixes.
        if (Section("yotd-looks")) YotdLookCases.Run(catalog, Check);
        Took("yotd-looks");
        // Swimming: lakes and seas to swim in, in both games.
        if (Section("swim")) { SwimCases.Run(catalog, Check); FarSeaCases.Run(catalog, Check); }
        Took("swim");
        // Spyro 2's kinds of level, measured as its own levels were.
        if (Section("kinds")) { KindCases.Run(catalog, Check); RimCases.Run(catalog, Check); }
        Took("kinds");
        // Paths: laid in the ground in one piece, flush, without cracks, on gentle ground, with nothing standing in them.
        if (Section("paths")) PathCases.Run(catalog, Check);
        Took("paths");
        if (Section("insomniac")) InsomniacCases.Run(catalog, Check);
        Took("insomniac");
        // Side branches off the way, and the games' own arches round a homeworld's doorways.
        if (Section("branches"))
        {
            string branchTemp = Path.Combine(Path.GetTempPath(), "spyro-branches-" + Guid.NewGuid().ToString("N"));
            try { BranchCases.Run(catalog, Check, branchTemp); }
            finally { if (Directory.Exists(branchTemp)) Directory.Delete(branchTemp, true); }
        }
        Took("branches");
        // Matching textures and levels without paths (2026-11-22).
        if (Section("textures-paths"))
        {
            string textureTemp = Path.Combine(Path.GetTempPath(), "spyro-textures-paths-" + Guid.NewGuid().ToString("N"));
            try { TexturePathCases.Run(catalog, Check, textureTemp); }
            finally { if (Directory.Exists(textureTemp)) Directory.Delete(textureTemp, true); }
        }
        Took("textures-paths");
        // Supercharge tracks down to metal chests.
        if (Section("supercharge")) SuperchargeCases.Run(catalog, Check);
        Took("supercharge");
        // Objects always stand on the floor (2026-11-28).
        if (Section("grounding")) GroundingCases.Run(catalog, Check);
        Took("grounding");
        if (Section("three-games")) ThreeGamesCases.Run(catalog, Check);
        Took("three-games");
        // Liquids are liquids (2026-11-24): water, lava and ooze drawn only with liquids of their kind, banks and beds natural.
        if (Section("liquids"))
        {
            string liquidTemp = Path.Combine(Path.GetTempPath(), "spyro-liquids-" + Guid.NewGuid().ToString("N"));
            try { LiquidCases.Run(catalog, Check, liquidTemp); }
            finally { if (Directory.Exists(liquidTemp)) Directory.Delete(liquidTemp, true); }
        }
        Took("liquids");
        // Random levels read as the games' own (2026-11-28): low land between parts and at the edge where safe, the start
        // at the first room's edge, trees and rocks in clumps.
        if (Section("true-levels")) TrueSpyroCases.Run(catalog, Check);
        Took("true-levels");
        // Painted, lit and dressed as the games' own are (2026-12-21).
        if (Section("paint")) PaintCases.Run(catalog, Check);
        Took("paint");
        // Whole rooms of the three games in a level (2026-12-21).
        if (Section("places")) PlaceCases.Run(catalog, Check);
        Took("places");
        // The gaps to the games' own closed (2026-11-30): views, rooms, side branches, dragons, clumps, the games' bridges.
        if (Section("feel")) LevelFeelCases.Run(catalog, Check);
        Took("feel");
        // Textures do only the jobs they are for (2026-11-29): no trim, door, window, emblem or eye on the hills.
        if (Section("texture-roles"))
        {
            string roleTemp = Path.Combine(Path.GetTempPath(), "spyro-texture-roles-" + Guid.NewGuid().ToString("N"));
            try { TextureRoleCases.Run(catalog, Check, roleTemp); }
            finally { if (Directory.Exists(roleTemp)) Directory.Delete(roleTemp, true); }
        }
        Took("texture-roles");
        if (part != null) Console.WriteLine(failures == 0 ? $"RANDOM_LEVEL_PART_OK part={part} checks={checks}" : $"RANDOM_LEVEL_PART_FAILED part={part} failures={failures} checks={checks}");
        else Console.WriteLine(failures == 0 ? $"RANDOM_LEVEL_SMOKE_OK checks={checks}" : $"RANDOM_LEVEL_SMOKE_FAILED failures={failures} checks={checks}");
        return failures == 0 ? 0 : 1;
    }
}
