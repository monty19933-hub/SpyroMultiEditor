using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Primitives;

/// <summary>Side branches off the way and the games' own arches round a homeworld's doorways (2026-11-22), checked
/// without the discs.
/// <para>Measured with the study's walk (work/insomniac-study-20261121 insomniac.py), Spyro the Dragon's own levels on foot
/// have 24 dead ends off the main route (median), Spyro 2's 13.5; the random levels had 10 and 5 (2cb1a3dc). Every kind
/// of both games' lists now has side branches (a path out to a nook, an alcove, a perch a jump up): dead ends of the plan,
/// apart from each other, reached and left again, each with its reward; as many as the level's faces allow.</para>
/// <para>The arches: a made-up arch (two legs and a top) holds a doorway opening, a wall and a post hold none; a
/// homeworld made with it stands it round every doorway, the doorway's opening fitting inside it and no made frame of
/// its own; without one the doorways keep their made frames, counted as made, and so are the level's bridges.</para></summary>
internal static class BranchCases
{
    /// <summary>CrossGameCases' pinned levels as they were before side branches (2cb1a3dc): made with none asked for
    /// (SPYRO_RANDOM_BRANCHES=0), every one is the level it was, so the branches are laid on a level as it was before.</summary>
    private static readonly (long Seed, LevelStyle Style, LevelSize Size, string? Theme, string? Host, string Fingerprint)[] Before =
    [
        (11, LevelStyle.Valley, LevelSize.Small, null, null, "cd76c4b68460874a9bce373fa6ab78d0044626324e06e6eef750a34e3ff85e5c"),
        (12, LevelStyle.Islands, LevelSize.Small, null, null, "754d0c2036cdcef700adbe42c73c72ab8062d07f16c86133893e90d7efb74636"),
        (13, LevelStyle.SkyIslands, LevelSize.Small, null, null, "a15ce9f5f619c45a06d58f7d26a4dd64007e8f79c9e49e8371be57fc6438ccb8"),
        (14, LevelStyle.Caverns, LevelSize.Small, null, null, "66ef4fd9cc85fb9377a794d1391be0b49b303d21e3a0504d922b69a8bc6f5eaf"),
        (15, LevelStyle.Canyon, LevelSize.Small, null, null, "6e40b4c609957b818b4e49b3f1bdee87064bc7bfebb1c56a5d067c7448cfdc55"),
        (16, LevelStyle.Castle, LevelSize.Small, null, null, "8741ef8b2f3465d9c8d1c4a0c99cf850b846879f23a2b6a086830cffcd37823a"),
        (21, LevelStyle.Valley, LevelSize.Medium, "artisans", null, "308cb0a171b4345db0970a999c3fbd3158102f0187ee049c7a2a387f1d3b1b14"),
        (31, LevelStyle.Valley, LevelSize.Small, null, "Glimmer", "3b48b3291e5c84bf7f1e6a16b950d1d63a3b224a3375c696129620f19593f030"),
        (33, LevelStyle.Islands, LevelSize.Small, "stonehill", "Summer Forest", "cf5045dddab23c2c0b71c7e70d1f84f602881fcc3bc8216bb5ca7622109369bf"),
    ];

    /// <summary><c>--repin &lt;repo&gt;</c> (study): CrossGameCases' pinned levels made as before (no branches, trodden paths
    /// as before) and as now: faces, the side branches added and the new fingerprint, for re-pinning them on purpose.</summary>
    public static int Repin(LevelCatalog catalog)
    {
        foreach (var (seed, style, size, theme, host, fingerprint) in CrossGameCases.Pinned)
        {
            var options = new RandomLevelOptions { Seed = seed, Style = style, Size = size, Theme = theme, ForGame = host == null ? SceneryGame.SpyroTheDragon : SceneryGame.Spyro2, HostLevel = host,
                TextureMix = TextureMix.AnythingGoes, Paths = LevelPaths.Always };
            string? asked = Environment.GetEnvironmentVariable("SPYRO_RANDOM_BRANCHES");
            Environment.SetEnvironmentVariable("SPYRO_RANDOM_BRANCHES", "0"); TerrainPlan.TrailsOnOtherFloors = true;
            RandomLevelResult old;
            try { old = RandomLevelGenerator.Generate(options, catalog, compile: host == null); }
            finally { Environment.SetEnvironmentVariable("SPYRO_RANDOM_BRANCHES", asked); TerrainPlan.TrailsOnOtherFloors = false; }
            var now = RandomLevelGenerator.Generate(options, catalog, compile: host == null);
            Console.WriteLine($"{seed} {style} {size} {theme ?? "-"} {host ?? "-"}: before {(old.Scene.Fingerprint() == fingerprint ? "as pinned" : "NOT AS PINNED")}, {old.Report.Faces} faces, {old.Report.Areas} areas; now {now.Report.Faces} faces, {now.Report.Areas} areas, {Branches(now)} branches ({string.Join(", ", new[] { "nook up a side path", "alcove", "perch a jump up" }.Select(k => $"{k} {now.Report.Counts.GetValueOrDefault(k)}"))}); {now.Scene.Fingerprint()}");
        }
        return 0;
    }

    private static int Branches(RandomLevelResult r) =>
        r.Report.Counts.GetValueOrDefault("nook up a side path") + r.Report.Counts.GetValueOrDefault("alcove") + r.Report.Counts.GetValueOrDefault("perch a jump up");

    public static void Run(LevelCatalog catalog, Action<bool, string> check, string temp)
    {
        // 1. Additive: with no branches asked for (and trodden paths wearing lower floors beyond a step, as they did), a level
        // is the one it was before; with the trodden paths kept to their own floor's height, it differs only there (a few
        // faces beyond steps take their own floor back, the mesh no longer split along the path's edge there).
        string? asked = Environment.GetEnvironmentVariable("SPYRO_RANDOM_BRANCHES");
        Environment.SetEnvironmentVariable("SPYRO_RANDOM_BRANCHES", "0");
        try
        {
            foreach (var (seed, style, size, theme, host, fingerprint) in Before)
            {
                var options = new RandomLevelOptions { Seed = seed, Style = style, Size = size, Theme = theme, ForGame = host == null ? SceneryGame.SpyroTheDragon : SceneryGame.Spyro2, HostLevel = host,
                TextureMix = TextureMix.AnythingGoes, Paths = LevelPaths.Always };
                // (And as before the natural hills rule of 2026-11-24, TextureNature.RuleOff: CrossGameCases checks the faces
                // the rule draws otherwise.)
                TerrainPlan.TrailsOnOtherFloors = true; TextureNature.RuleOff = true;
                RandomLevelResult old;
                try { old = RandomLevelGenerator.Generate(options, catalog, compile: false); }
                finally { TerrainPlan.TrailsOnOtherFloors = false; TextureNature.RuleOff = false; }
                string where = $"{style} {seed}{(host != null ? " on Spyro 2's " + host : "")}";
                check(old.Scene.Fingerprint() == fingerprint && Branches(old) == 0, $"branches: {where} with none asked for is the level it was before");
                // (Both as made before 2026-11-28: TrueSpyro's lower land, start and clumps move faces; TrueSpyroCases checks those.)
                RandomLevelResult now;
                TrueSpyro.Off = true;
                try { now = RandomLevelGenerator.Generate(options, catalog, compile: false); }
                finally { TrueSpyro.Off = false; }
                var oldFaces = old.Scene.Surfaces.Select(s => string.Join(";", s.Vertices.Select(v => $"{v.X},{v.Y},{v.Z}"))).ToHashSet(StringComparer.Ordinal);
                int differ = now.Scene.Surfaces.Count(s => !oldFaces.Contains(string.Join(";", s.Vertices.Select(v => $"{v.X},{v.Y},{v.Z}"))));
                check(differ <= 0.02 * old.Scene.Surfaces.Count, $"branches: {where} with its trodden paths on their own floors differs only there ({differ} of {old.Scene.Surfaces.Count} faces laid otherwise)");
            }
        }
        finally { Environment.SetEnvironmentVariable("SPYRO_RANDOM_BRANCHES", asked); }

        // 2. Every kind of both games' lists, two seeds each: branches, dead ends of the plan, apart, reached, rewarded.
        int levels = 0, branches = 0, ends = 0, rewarded = 0, early = 0;
        var kinds = new Dictionary<string, int>();
        foreach (var style in LevelKinds.Spyro1.Concat(LevelKinds.Spyro2))
            foreach (long seed in new long[] { 8101, 8102 })
            {
                var options = new RandomLevelOptions { Seed = seed, Style = style, Size = LevelSize.Medium };
                var r = RandomLevelGenerator.Generate(options, catalog, compile: false);
                levels++;
                int made = Branches(r);
                branches += made;
                foreach (var k in new[] { "nook up a side path", "alcove", "perch a jump up" }) kinds[k] = kinds.GetValueOrDefault(k) + r.Report.Counts.GetValueOrDefault(k);
                var tips = (r.Scene.Design ?? []).Where(s => s.Kind == "end").ToList();
                check(tips.Count <= made && tips.Count >= made - 2, $"branches {style} {seed}: each branch's dead end is marked for Random objects ({tips.Count} of {made})");
                check(r.Report.Unreached + r.Report.NoWayBack == 0, $"branches {style} {seed}: every floor reached and left again ({r.Report.Unreached} + {r.Report.NoWayBack} of {r.Report.RequiredFloors})");
                bool apart = tips.All(a => tips.All(b => a == b || Math.Abs(a.At.Z - b.At.Z) >= 300 || Math.Sqrt(Math.Pow(a.At.X - b.At.X, 2) + Math.Pow(a.At.Y - b.At.Y, 2)) >= SpyroPlanner.BranchApart - 2 * 0.45 * 320));
                check(apart, $"branches {style} {seed}: the dead ends lie apart, each its own");
                // Random objects: a reward at the dead ends past the start's stretch of the walk.
                var plan = RandomLevelCases.Scatter(r.Scene, seed, 300, options.Difficulty);
                var start = r.Scene.Spawn;
                foreach (var tip in tips)
                {
                    ends++;
                    bool near = plan.Gems.Any(g => Math.Abs(g.Position.Z - tip.At.Z) < 200 && Math.Pow(g.Position.X - tip.At.X, 2) + Math.Pow(g.Position.Y - tip.At.Y, 2) < 350 * 350)
                        || plan.Items.Any(i => i.Reward > 0 && Math.Abs(i.Position.Z - tip.At.Z) < 200 && Math.Pow(i.Position.X - tip.At.X, 2) + Math.Pow(i.Position.Y - tip.At.Y, 2) < 350 * 350);
                    if (near) rewarded++;
                    else if (Math.Pow(start.X - tip.At.X, 2) + Math.Pow(start.Y - tip.At.Y, 2) < 1800 * 1800) early++;
                }
            }
        Console.WriteLine($"branches: {branches} over {levels} levels ({string.Join(", ", kinds.Select(k => $"{k.Key} {k.Value}"))}); {rewarded} of {ends} dead ends rewarded ({early} unrewarded by the start)");
        check(branches >= 5 * levels, $"branches: the levels have side branches as the game's levels have dead ends ({branches / (double)levels:0.0} a level)");
        check(kinds.Values.All(v => v >= levels / 4), $"branches: paths out to nooks, alcoves and perches all come ({string.Join(", ", kinds.Select(k => $"{k.Key} {k.Value}"))})");
        check(rewarded >= 0.6 * ends, $"branches: Random objects rewards the dead ends ({rewarded} of {ends})");

        // 3. A homeworld's doorways in the games' own arches.
        var grey = new ColorRgba(128, 128, 128);
        SceneryFace Quad(Vector3f a, Vector3f b, Vector3f c, Vector3f d) => new([a, b, c, d], 0, [grey, grey, grey, grey], false, false, true);
        // A box from (x0, y0, z0) to (x1, y1, z1): its four sides and its top.
        IEnumerable<SceneryFace> Box(float x0, float y0, float z0, float x1, float y1, float z1)
        {
            yield return Quad(new(x0, y0, z0), new(x1, y0, z0), new(x1, y0, z1), new(x0, y0, z1));
            yield return Quad(new(x1, y1, z0), new(x0, y1, z0), new(x0, y1, z1), new(x1, y1, z1));
            yield return Quad(new(x0, y1, z0), new(x0, y0, z0), new(x0, y0, z1), new(x0, y1, z1));
            yield return Quad(new(x1, y0, z0), new(x1, y1, z0), new(x1, y1, z1), new(x1, y0, z1));
            yield return Quad(new(x0, y0, z1), new(x1, y0, z1), new(x1, y1, z1), new(x0, y1, z1));
        }
        SceneryPiece Piece(string id, IEnumerable<SceneryFace> faces)
        {
            var list = faces.ToList();
            var corners = list.SelectMany(f => f.Corners).ToList();
            float r = corners.Max(v => MathF.Sqrt(v.X * v.X + v.Y * v.Y)), h = corners.Max(v => v.Z);
            return new(id, SceneryGame.SpyroTheDragon, "artisans", "Artisans", SceneryKind.Arch, SceneryLook.Grassy | SceneryLook.Castle, list, r, h, r, 1, new(1000, 1000, 0))
            { Reviewed = true, Front = 0, HalfWidth = r, HalfDepth = 40 };
        }
        // Legs 70 wide either side of an opening 200 wide and 240 high, 60 deep (along y), and a top over it.
        var arch = Piece("s1:test:arch", Box(-170, -30, 0, -100, 30, 240).Concat(Box(100, -30, 0, 170, 30, 240)).Concat(Box(-170, -30, 240, 170, 30, 300)));
        var wall = Piece("s1:test:wall", Box(-170, -30, 0, 170, 30, 300));
        var post = Piece("s1:test:post", Box(-30, -30, 0, 30, 30, 300));
        var fit = RealArches.Measure(arch);
        check(fit != null && fit.Scale >= DoorwayShapes.MinScale && fit.Shape.Width * fit.Scale <= 200 && fit.Shape.Height * fit.Scale <= 240 && Math.Abs(fit.U) < 8
            && Math.Abs(Math.Abs(SpyroPlanner.Sin(fit.Axis)) - 1) < 0.02,
            $"arches: a made-up arch holds a doorway opening inside its own, its way through the thin way ({fit?.Shape.Id} x{fit?.Scale:0.00}, {fit?.Shape.Width * fit?.Scale:0} by {fit?.Shape.Height * fit?.Scale:0})");
        check(RealArches.Measure(wall) == null && RealArches.Measure(post) == null, "arches: a wall and a post hold no doorway");
        // (2026-12-26: Sunrise Spring's arch, shut with a wooden door, stood in a room before an orb.)
        var shut = Piece("s1:test:shut", arch.Faces.Concat(Box(-100, -10, 0, 100, 10, 240)));
        check(RealArches.Leads(arch) && !RealArches.Leads(shut) && RealArches.Leads(shut with { Kind = SceneryKind.Statue }), "arches: one shut with a door leads nowhere, an open one and a statue may stand in a room");
        // The opening is cut to the arch: from the front and from either side nothing of the level shows between stone and sky
        // (2026-12-23: a hex gate's or a round top's opening left it showing in the corners). A round arch the same, in at most ten
        // points, and one with thin legs; one with a narrow shaft over its way through, which no convex opening fills, keeps the shape that fits.
        IEnumerable<SceneryFace> Round(int parts)
        {
            Vector3f P(double radius, int k, float y) => new((float)(radius * SpyroPlanner.Cos(Math.PI * k / parts)), y, (float)(120 + radius * SpyroPlanner.Sin(Math.PI * k / parts)));
            for (int k = 0; k < parts; k++)
            {
                yield return Quad(P(100, k, -30), P(150, k, -30), P(150, k + 1, -30), P(100, k + 1, -30));
                yield return Quad(P(150, k, 30), P(100, k, 30), P(100, k + 1, 30), P(150, k + 1, 30));
                yield return Quad(P(100, k, 30), P(100, k, -30), P(100, k + 1, -30), P(100, k + 1, 30));
                yield return Quad(P(150, k, -30), P(150, k, 30), P(150, k + 1, 30), P(150, k + 1, -30));
            }
        }
        var rounded = Piece("s1:test:round", Box(-150, -30, 0, -100, 30, 120).Concat(Box(100, -30, 0, 150, 30, 120)).Concat(Round(16)));
        var thin = Piece("s1:test:thin", Box(-104, -30, 0, -100, 30, 240).Concat(Box(100, -30, 0, 104, 30, 240)).Concat(Box(-104, -30, 240, 104, 30, 244)));
        var shaft = Piece("s1:test:shaft", Box(-104, -30, 0, -100, 30, 160).Concat(Box(100, -30, 0, 104, 30, 160)).Concat(Box(-104, -30, 160, -20, 30, 164)).Concat(Box(20, -30, 160, 104, 30, 164))
            .Concat(Box(-24, -30, 160, -20, 30, 400)).Concat(Box(20, -30, 160, 24, 30, 400)).Concat(Box(-24, -30, 400, 24, 30, 404)));
        foreach (var (piece, name) in new[] { (arch, "square"), (rounded, "round"), (thin, "thin") })
        {
            var held = RealArches.Measure(piece);
            if (held?.Cut is not { } cut) { check(false, $"arches: a {name} arch has an opening cut to it"); continue; }
            var was = new[] { -40, 0, 40 }.Select(v => ArchSheet.See(held, ArchSheet.Fitted(held), v)).ToList(); var now = new[] { -40, 0, 40 }.Select(v => ArchSheet.See(held, cut, v)).ToList();
            check(cut.Count <= DoorwayShapes.MaxOutlinePoints && DoorwayShapes.Check(cut) == null && was.All(v => v.Open > 500 && v.Gap > 0.05 * v.Open) && now.All(v => v.Open > 500 && v.Gap == 0),
                $"arches: no gap between a {name} arch's stone and the sky ({string.Join(", ", now.Select(v => v.Gap))} of {string.Join(", ", now.Select(v => v.Open))}; the shape that fits left {string.Join(", ", was.Select(v => v.Gap))}), in {cut.Count} points");
        }
        check(RealArches.Measure(shaft) is { Cut: null, Shape: not null }, "arches: where no convex opening fills it, an arch keeps the shape that fits");
        if (fit != null)
        {
            // Stood round a doorway at (5000, 4000) on the floor at 600, Spyro walking in along +x: its legs either side of
            // the way in, nothing in the opening.
            var stood = RealArches.Stand(fit, 5000, 4000, 600, 1, 0, "doorway arch 1").ToList();
            double half = fit.Shape.Width * fit.Scale / 2, high = fit.Shape.Height * fit.Scale;
            bool clear = stood.All(p => p.Corners.All(c => Math.Abs(c.Y - 4000) >= half - 2 || c.Z - 600 + RealArches.Sink >= high - 2 || Math.Abs(c.X - 5000) > 40));
            bool legs = stood.Any(p => p.Corners.Average(c => c.Y) > 4000 + half) && stood.Any(p => p.Corners.Average(c => c.Y) < 4000 - half);
            check(stood.Count == arch.Faces.Count && clear && legs && stood.All(p => p.Collides), "arches: stood round a doorway, its legs either side of the way in, its opening clear, solid");
        }
        // A homeworld made with it (a library of the made-up arch and a house): every doorway in it, no made frame.
        SceneryPicture[] pictures = [new("s1:rock", SceneryGame.SpyroTheDragon, "artisans", catalog.FindByKey("artisans")!.SourceWadEntry, 61, new(113, 104, 107))];
        var library = new SceneryLibrary { Spyro1Levels = ["artisans"], Pictures = pictures, Pieces = [arch, wall, post] };
        var carriers = new PictureCarriers([.. Enumerable.Range(0, 60).Select(k => (10 + 2 * (k % 30), 100 + k))], Path.Combine(temp, "arch-pictures"));
        RandomLevelResult? home = null;
        DoorwayStyles.Off = true; // (as before each doorway had the look of the level behind it: DoorwayStyleCases below)
        for (long seed = 8200; seed < 8212 && home == null; seed++)
        {
            var o = new RandomLevelOptions { Seed = seed, Style = LevelStyle.Valley, Size = LevelSize.Medium, Theme = "artisans", Doorways = 5, SceneryFrom = SceneryFrom.ThisGame };
            var r = RandomLevelGenerator.Generate(o, catalog, carriers, compile: false, scenery: library);
            if (r.Doorways.Count >= 4) home = r;
        }
        check(home != null, "arches: a homeworld with its doorways");
        if (home == null) { DoorwayStyles.Off = false; return; }
        check(home.Doorways.All(d => d.Arch == "an arch of Artisans (Spyro the Dragon)" && d.Shape == fit?.Shape.Id && Math.Abs(d.Scale - fit.Scale) < 0.001)
            && home.Report.RealScenery.GetValueOrDefault("arch (Spyro the Dragon)") >= home.Doorways.Count && !home.Report.MadeScenery.ContainsKey("doorway arch"),
            $"arches: every doorway stands in the games' own arch, its opening the one that fits ({string.Join(", ", home.Doorways.Select(d => $"{d.Shape} x{d.Scale:0.00}"))})");
        var arches = home.Scene.Surfaces.Where(s => s.Group is { } g && g.StartsWith("doorway arch ", StringComparison.Ordinal)).GroupBy(s => s.Group).ToList();
        check(arches.Count == home.Doorways.Count && arches.All(g => g.Count() == arch.Faces.Count), $"arches: one arch in the level round each doorway ({arches.Count} of {home.Doorways.Count})");
        var destinations = Enumerable.Range(71, Math.Min(4, home.Doorways.Count)).Select(id => new DoorwayDestination(id, "LEVEL " + (id - 70), false, null)).ToArray();
        var (built, added, problems) = SceneDoorways.AddAll(home.Scene with { WorldLevelId = NewWorldDocument.Homeworld }, home.Doorways, destinations,
            LevelThemes.DoorwayShape(home.Report.Theme), home.DoorwayMaterial!);
        var ids = built.Surfaces.Select(s => s.Id).ToHashSet(StringComparer.Ordinal);
        check(added.Count == destinations.Length && built.Portals!.All(p => p.Shape == fit?.Shape.Id && (p.FrameFaces ?? []).All(f => !ids.Contains(f))),
            $"arches: the doorways are built with the opening that fits and no made frame ({added.Count} of {destinations.Length}; {string.Join(" ", problems)})");
        check(fit?.Cut is { } own && built.Portals!.All(p => p.Opening is { } o && o.Count == own.Count && o.Zip(own).All(q => Math.Abs(q.First.U - q.Second.U) < 0.06 && Math.Abs(q.First.V - q.Second.V) < 0.06)),
            "arches: each doorway keeps the opening cut to its arch");
        var first = built.Portals![0]; var again = System.Text.Json.JsonSerializer.Deserialize<SceneDocument>(built.Serialize())!;
        again.Validate();
        check(again.Serialize().AsSpan().SequenceEqual(built.Serialize())
            && SceneDoorways.Find(SceneDoorways.Update(built, first.DestinationLevelId, first with { Heading = (first.Heading + 64) & 255 }), first.DestinationLevelId)!.Opening != null
            && SceneDoorways.Find(SceneDoorways.Update(built, first.DestinationLevelId, first with { Shape = "hex-gate" }), first.DestinationLevelId)!.Opening == null,
            "arches: saved, read back and turned a doorway keeps it; another shape takes its place");
        // Without an arch that fits, the made frames, counted; the level's bridges are made too, counted.
        var plain = RandomLevelGenerator.Generate(new RandomLevelOptions { Seed = 8200, Style = LevelStyle.Valley, Size = LevelSize.Medium, Theme = "artisans", Doorways = 5, SceneryFrom = SceneryFrom.ThisGame },
            catalog, carriers, compile: false, scenery: new SceneryLibrary { Spyro1Levels = ["artisans"], Pictures = pictures, Pieces = [wall, post] });
        check(plain.Doorways.Count > 0 && plain.Doorways.All(d => d.Arch == null) && plain.Report.MadeScenery.GetValueOrDefault("doorway arch") == plain.Doorways.Count,
            $"arches: with no arch that fits, the doorways' frames are made, counted ({plain.Report.MadeScenery.GetValueOrDefault("doorway arch")} of {plain.Doorways.Count})");
        DoorwayStyles.Off = false;
        var islands = RandomLevelGenerator.Generate(new RandomLevelOptions { Seed = 8300, Style = LevelStyle.Islands, Size = LevelSize.Medium, Theme = "artisans", Bridges = true, SceneryFrom = SceneryFrom.ThisGame },
            catalog, carriers, compile: false, scenery: library);
        int bridges = islands.Report.Counts.GetValueOrDefault("bridge") + islands.Report.Counts.GetValueOrDefault("river with a bridge") + islands.Report.Counts.GetValueOrDefault("marsh with a boardwalk");
        check(islands.Report.MadeScenery.GetValueOrDefault("bridge") == bridges, $"bridges: the level's bridges are made ones, counted ({islands.Report.MadeScenery.GetValueOrDefault("bridge")} of {bridges})");
        DoorwayStyleCases.Run(catalog, arch, library, carriers, check);
    }
}
