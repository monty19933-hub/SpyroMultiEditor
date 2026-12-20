using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.YearOfTheDragon;
using Spyro.Editor.Core.Primitives;

internal static class OpeningCases
{
    private static void TrailCases(Action<bool, string> check)
    {
        int[] colours = [.. Enumerable.Repeat(0x53, 45), .. Enumerable.Repeat(0x54, 9)];
        var source = LevelScatter.GemTrail.Measure(colours.Append(0x153), 200);
        check(source != null && Math.Abs(source.Share - 63 / 200.0) < 0.0001 &&
            source.Match(54, 63).SequenceEqual(colours.Select(v => v == 0x53 ? 1 : 2)),
            "a matching trail preserves the loose treasure mix and ignores unrelated classes");
        var reduced = source?.Match(25, 29) ?? [];
        check(reduced.Length == 25 && reduced.Sum() == 29 && reduced.All(g => g is 1 or 2),
            "fewer available save slots still allow a trail of reds and greens");
        check(LevelScatter.GemTrail.Measure(colours, 62) == null &&
            LevelScatter.GemTrail.Measure(colours.Take(4), 200) == null,
            "an inconsistent or tiny sample uses the generic treasure mix");
    }

    private static void RecoveryCases(Action<bool, string> check)
    {
        Vector3f[] original = [new(720, 0, 0), new(820, 0, 0)];
        Vector3f[] danger = [new(800, 0, 0)];
        Vector3f[] floor = [new(200, 0, 0), new(800, 0, 0), new(1520, 0, 0),
            new(1760, 0, 0), new(2000, 0, 0), new(2440, 0, 0)];
        Vector3f[] Try(bool open, bool joined) =>
            EncounterLayout.RestStops(73, default, floor, original, danger, [1, 0],
                p => p, p => p.X / 3200, (_, p) => open && p.X != 1760,
                (_, _) => joined);
        // One valid seat in a wide, crowded floor. At least one seat is
        // outside the normal 768 samples for this seed.
        var field = Enumerable.Range(0, 1024).ToArray();
        var seen = new HashSet<int>();
        Vector3f[] Refuge(int target) => EncounterLayout.RestStops(73, default, field, [original[0]], danger, [-1],
            i => new(1600 + i, 0, 0), _ => 0.5, (_, i) => { seen.Add(i); return i == target; }, (_, _) => true);
        var random = new LevelRandom(73 ^ 0x535041524B53);
        var sampled = Enumerable.Range(0, 768).Select(j => random.Next(j * 1024 / 768, (j + 1) * 1024 / 768)).ToHashSet();
        int refuge = field.First(i => !sampled.Contains(i));
        check(Refuge(refuge)[0].X == 1600 + refuge && seen.Count > 768,
            "a threatened animal can find the only legal refuge between samples");
        var pair = Try(true, true);
        check(pair.SequenceEqual(Try(true, true)) && pair.All(p => p.X >= 1520 && p.X != 1760) &&
            original[0].X == 720, "healing stops are repeatable, legal and clear of the opening fight");
        check(Try(false, true).SequenceEqual(original), "no suitable ground leaves both original placements intact");
        check(!EncounterLayout.Nearby(new(800, 0, 170), danger) && EncounterLayout.Nearby(original[0], danger),
            "a fight on another floor does not close the clearing");
        Vector3f[] meadow = [new(1480, 0, 0), new(1720, 0, 0), new(2440, 0, 0)];
        Vector3f[] Group(bool connected) =>
            EncounterLayout.RestStops(73, default, meadow, original, danger, [1, 0],
                p => p, _ => 0.5, (_, _) => true, (_, _) => connected);
        var together = Group(true);
        var apart = Group(false);
        check(Math.Abs(together[0].X - together[1].X) == 240 &&
            Math.Abs(apart[0].X - apart[1].X) >= 720,
            "the pairing bonus requires a continuous patch of floor");
        List<Vector3f> solo = [new(720, 0, 0), new(2740, 0, 0)];
        Vector3f[] loot = [solo[0], solo[1]];
        EncounterLayout.SpaceFights(8, meadow, loot, solo.ToList(), [loot[1]], solo,
            i => i == 0, p => p, _ => 0.5, (_, p) => p.X == 1480, (i, p) => solo[i] = p);
        check(solo[0].X == 1480 && solo[1] == loot[1], "only an excess solo guard leaves the gem trail");

        Vector3f Patrol(bool connected, bool permitted = true)
        {
            Vector3f[] guards = [new(800, 0, 0), new(2120, 0, 0)];
            Vector3f[] sites = [new(1900, 0, 0)];
            EncounterLayout.SpaceFights(12, sites, [guards[0]], [sites[0], guards[1]], [], guards,
                i => i == 0 && permitted, p => p, _ => 0.5, (_, _) => true,
                (i, p) => guards[i] = p, (_, _) => connected, p => new(p.X, -500, 0));
            return guards[0];
        }
        check(Patrol(true).X == 1900 && Patrol(false).X == 800 && Patrol(true, false).X == 800,
            "a guard can form a pair only across open floor and only if its formation permits it");
    }

    public static void Test(Action<bool, string> check)
    {
        Vector3f[] fights = [new(0, 0, 0), new(200, 0, 0), new(900, 0, 0), new(1250, 0, 0)];
        check(EncounterLayout.ApproachCounts(fights, [new(1000, 0, 0)], 4) == (2, 1) &&
            EncounterLayout.ApproachCounts(fights, [new(1000, 0, 180)], 4) == (3, 1) &&
            EncounterLayout.ApproachCounts(fights, [new(1000, 0, 0)], 8) == (3, 1) &&
            EncounterLayout.ApproachCounts(fights, [], 4) == default,
            "Approach fights respect original guards, storeys, team size and missing treasure samples");
        check(EncounterLayout.ApproachCounts([default, default], [new(800, 0, 0)], 4).Pairs == 0,
            "Stacked actors never suggest a fighting pair");
        StairCases(check);
        RecoveryCases(check);
        TrailCases(check);
        check(YearOfTheDragonNewGroundObjects.OpeningGems([new(480, 0, 100), new(310, 0, 40), new(0, 120, 210), new(1000, 0, 0)], default) == 2 &&
            YearOfTheDragonNewGroundObjects.OpeningGems([], default) == 1 &&
            YearOfTheDragonNewGroundObjects.OpeningGems(Enumerable.Repeat(new Vector3f(320, 0, 0), 15), default) == 8,
            "the source opening ignores other storeys and keeps room for a cue and treasure beyond the start");
        static Vector3f[] Rect(int x0, int y0, int x1, int y1, int z = 0) =>
            [new(x0,y0,z), new(x1,y0,z), new(x1,y1,z), new(x0,y1,z)];
        var ramp = Rect(0, 0, 120, 30);
        ramp[1] = ramp[1] with { Z = 120 }; ramp[2] = ramp[2] with { Z = 120 };
        var floors = new (Vector3f[], SurfaceRole)[]
        {
            (ramp, SurfaceRole.Ground), (Rect(0, 0, 120, 60, -20), SurfaceRole.Water),
            (Rect(30, 30, 60, 60, 45), SurfaceRole.Goo), (Rect(60, 30, 90, 60, 55), SurfaceRole.Lava),
            (Rect(0, 30, 30, 60, 60), SurfaceRole.Path),
            (Rect(30, 0, 30, 30, 200), SurfaceRole.Path)
        };
        var deck = new AuthoredSurface("deck", Rect(0, 0, 120, 60), new(90, 100, 110), null);
        check(RandomLevelMap.ExtraFloor(deck with { Kind = AuthoredSurfaceKind.Supercharge }, null) &&
            RandomLevelMap.ExtraFloor(deck, "bridge 1") && !RandomLevelMap.ExtraFloor(deck, "arch") &&
            !RandomLevelMap.ExtraFloor(deck with { FrontReversed = true }, "bridge 1") &&
            !RandomLevelMap.ExtraFloor(deck with { NoCollision = true }, "bridge 1") &&
            !RandomLevelMap.ExtraFloor(deck with { Vertices = ramp }, "bridge 1"),
            "the height layer includes supercharge and bridge decks without their underside, walls or decoration");
        var height = RandomLevelMap.Elevation(5, 2, 0, 0, floors);
        check(height.SequenceEqual(RandomLevelMap.Elevation(5, 2, 0, 0, floors.Reverse())),
            "overlapping floors take the top surface in either draw order");
        check(height[5].G < height[6].G && height[6].G < height[7].G && height[7].G < height[8].G,
            "a ramp gets lighter along its length and ignores the water below");
        check(height[1] == height[2] && height[1].R == 255 && height[3].B == 238 && height[0].G > height[3].G && height[4].R == 24,
            "north is up and the map shows the bridge, both hazards, open water and a clear margin");
        var plan = new TerrainPlan { Noise = new TerrainNoise(new LevelRandom(19)) };
        var room = plan.Add(new TerrainZone { Flat = true, Wobble = 0 });
        room.Discs.Add((0, 0, 600));
        var pool = plan.Add(new TerrainZone { Priority = 10, Flat = true, Wobble = 0, Kind = "pond" });
        pool.Discs.Add((0, 0, 120));
        var detour = SpyroPlanner.AroundObstacle(plan, room.Id, (-430, 0), (430, 0));
        check(detour is { Count: > 4 } && detour[0] == (-430, 0) && detour[^1] == (430, 0) &&
            detour.All(p => p.X * p.X + p.Y * p.Y > 144 * 144), "the path skirts the pond and rejoins its destination");
        pool.Discs[0] = (0, 0, 375);
        check(SpyroPlanner.AroundObstacle(plan, room.Id, (-430,0), (430,0)) == null, "a blocked path never paints a false crossing");
        var open = Rect(-500, -600, 650, 600);
        var straight = OpeningRoute.Choose(default, 0, [open]);
        check(straight.Heading == 0 && straight.Before == 600, "an open entry keeps its designed sightline");
        var edge = Rect(-500, -600, 210, 600);
        var pond = OpeningRoute.Choose(default, 0, [edge, Rect(210,50,650,600), Rect(210,-600,650,-50)]);
        check(pond.Heading != 0 && pond.Before < 220 && pond.After >= 560 && pond.BackAfter == 336,
            "the first run skirts a hole while keeping room behind the camera");
        var stair = OpeningRoute.Choose(default, 0, [edge, Rect(210,-600,650,600,56)]);
        check(stair.Heading == 0 && stair.After < 220, "an unavoidable jump keeps its original approach");
        var blind = OpeningRoute.Choose(default, 0, [Rect(-500,-24,0,24),Rect(0,-600,210,600),Rect(210,50,650,600)]);
        check(blind.Heading == 0 && blind.BackAfter == 336, "a better run cannot sacrifice camera space");
    }

    private static void StairCases(Action<bool, string> check)
    {
        var gems = Enumerable.Range(0, 8).Select(i => new Vector3f(0, i * 148, 0)).ToArray();
        check(YearOfTheDragonNewGroundObjects.GemPattern(gems.Concat(gems).Append(new(0, 10, 250))).Step == 148 &&
            YearOfTheDragonNewGroundObjects.GemPattern(gems.Reverse()).Step == 148,
            "native Spyro 3 trail spacing ignores duplicate and overhead positions and object order");
        check(YearOfTheDragonNewGroundObjects.GemPattern([]).Step == 152 &&
            YearOfTheDragonNewGroundObjects.GemPattern(gems.Select(p => p with { Y = p.Y / 2 })).Step == 104 &&
            YearOfTheDragonNewGroundObjects.GemPattern(gems.Select(p => p with { Y = p.Y * 1.6f })).Step == 208,
            "sparse, cramped and widely spaced native gems give bounded trails");
        check(YearOfTheDragonNewGroundObjects.GemPattern(gems.Select(p => p with { Y = p.Y * 2 })).SoloChance >
            YearOfTheDragonNewGroundObjects.GemPattern(gems).SoloChance, "widely spaced original rewards lead to more individual stops");
        var steps = (from x in Enumerable.Range(0, 15) from y in Enumerable.Range(-3, 7)
            select new Vector3f(x * 32 + 16, y * 32 + 16, x / 5 * 56)).ToList();
        List<Vector3f[]> Find(IEnumerable<Vector3f> points, int budget = 10, Func<Vector3f, bool>? clear = null,
            Func<int, int, float, bool>? wall = null, Func<int, int, float, float, bool>? lip = null) =>
            StairTrails.Find(points, new(80, 16, 0), budget, clear ?? (_ => true), wall ?? ((_, _, _) => false), lip);
        var one = Find(steps);
        check(one.Count == 1 && one[0].SequenceEqual(new Vector3f[] { new(80, 16, 0), new(240, 16, 56), new(400, 16, 112) }),
            "a broad staircase gets one centred line with a takeoff and two landings");
        check(Find(steps.AsEnumerable().Reverse(), 3).Single().SequenceEqual(one.Single()) && Find(steps, 2).Count == 0,
            "stair lines are deterministic and never spend an incomplete group");
        check(Find(steps.Select(p => p with { Z = p.Z * 2 })).Count == 0 && Find(steps.Where(p => p.Z < 100)).Count == 0,
            "a cliff or single jump does not get a stair line");
        check(Find(steps.Where(p => p.Y == 16)).Count == 0 && Find(steps, clear: p => p.Z != 56).Count == 0,
            "no narrow, occupied or unsupported landings");
        check(Find(steps, wall: (x, _, _) => x == 6).Count == 0 &&
            Find(steps.Concat(steps.Where(p => p.X == 208).Select(p => p with { Z = 500 }))).Count == 0,
            "a solid wall or a second storey breaks the line");
        var missing = steps.Where(p => p.X != 144);
        check(Find(missing).Count == 0 && Find(missing, lip: (x, _, bottom, top) => x == 4 && bottom == 0 && top == 56).Count == 1 &&
            Find(missing, wall: (x, _, _) => x == 4, lip: (_, _, _, _) => true).Count == 0,
            "only confirmed dry collision below a clear riser can bridge a missing walk cell");
        var pair = steps.Concat(steps.Select(p => p with { Y = p.Y + 800 }));
        check(Find(pair, 6).Count == 2 && Find(pair, 5).Count == 1, "separate climbs share the same gem allowance");
    }

    public static int Sample(LevelCatalog catalog)
    {
        int failures = 0;
        void Check(bool ok, string message)
        {
            Console.WriteLine((ok ? "OK " : "FAIL ") + message);
            if (!ok) failures++;
        }
        Test(Check);
        var looks = RandomLevelCases.Looks();
        var scenery = RandomLevelCases.Scenery();
        var source = RandomLevelCases.LookSource();
        foreach (var game in new[]{ SceneryGame.SpyroTheDragon, SceneryGame.Spyro2, SceneryGame.YearOfTheDragon })
        {
            var options = new RandomGameOptions { Seed = 3379, Looks = LookGames.AllGames, Kinds = LookGames.AllGames,
                Sources = RandomSources.Everything(SourceGames.All, BonusAssets.None, game) };
            var settings = Enumerable.Range(1, 24).Select(i => (i, new RandomLevelOptions { Seed = RandomGamePlanner.SlotSeed(options.Seed, (int)game * 100 + i),
                Size = i % 2 == 0 ? LevelSize.Medium : LevelSize.Small, ForGame = game, Kinds = options.Kinds, Looks = options.Looks,
                Doorways = i % 12 == 0 ? 5 : 0, Swimming = i % 3 == 0 ? null : false, SceneryFrom = SceneryFrom.AllGames })).ToList();
            var deal = RandomGameDeal.Deal(options, settings, looks);
            int paths = 0, gaps = 0, climbs = 0, detours = 0, turns = 0, before = 0, after = 0, faults = 0, doors = 0;
            foreach (var d in deal)
            {
                var result = RandomLevelGenerator.Generate(d.Options, catalog, compile: false, source: source, looks: looks, scenery: scenery);
                detours += result.ReroutedTrails;
                var r = result.Opening;
                if (r.Original != r.Heading)
                {
                    turns++; before += r.Before; after += r.After;
                    Console.WriteLine($"{game} slot {d.Place} seed {d.Options.Seed} lane {r.Before} -> {r.After} camera {r.BackBefore} -> {r.BackAfter}");
                }
                int delta = Math.Abs(((r.Heading - r.Original + 128) & 255) - 128);
                if (r.After < r.Before || r.BackAfter < r.BackBefore || delta > 22 || result.Scene.Heading != r.Heading) failures++;
                if (result.Report.Unreached + result.Report.NoWayBack > 0)
                    Console.WriteLine($"  floor warning {game} {d.Place} seed {d.Options.Seed} {result.Report.Layout}");
                faults += result.Report.Unreached + result.Report.NoWayBack;
                doors += result.Doorways.Count;
                if (result.Doorways.Count != d.Options.Doorways) failures++;
                var plain = result.Map.ToArray();
                var annotated = RandomLevelMap.Annotate(result, true);
                var (routes, traces) = RandomLevelMap.Survey(result.Scene);
                paths += traces.Count;
                foreach (var route in traces)
                {
                    if (route.Points.Length < 2 || route.Water && !result.Scene.Swimming ||
                        route.Points.Zip(route.Points.Skip(1)).Count(p => RandomLevelMap.Route.Crossing(p.First, p.Second)) != route.Crossings)
                        failures++;
                    gaps += route.Crossings;
                }
                if (traces.Count == 0) failures++;
                else
                {
                    var p = traces[^1].Points[^1];
                    double x = (p.X - result.Scene.Surfaces.Min(f => f.Vertices.Min(v => v.X))) / RandomLevelMap.Units;
                    double y = result.MapHeight - (p.Y - result.Scene.Surfaces.Min(f => f.Vertices.Min(v => v.Y))) / RandomLevelMap.Units;
                    if (RandomLevelMap.Pick(result, traces, result.MapWidth * 2 + 110, result.MapHeight * 2, x * 2 + 55, y * 2) != traces.Count - 1 ||
                        RandomLevelMap.Pick(result, traces, result.MapWidth * 2, result.MapHeight * 2 + 80, x * 2, y * 2 + 40) != traces.Count - 1 ||
                        RandomLevelMap.Pick(result, traces, result.MapWidth, result.MapHeight + 80, x, 5) != -1) failures++;
                    var overlay = RandomLevelMap.Annotate(result, true, true, routes, traces[^1]);
                    if (!overlay.Any(v => v is { R: 75, G: 229, B: 255 }) ||
                        plain.Where((v,i) => (v is { R: 255, G: 0, B: 0 } or { R: 255, G: 236, B: 96 }) && overlay[i] != v).Any()) failures++;
                }
                climbs += routes.Count;
                var relief = RandomLevelMap.Annotate(result, true, true, routes);
                if (routes.Any(r => r.Length < 3 || r.Zip(r.Skip(1)).Any(pair =>
                    pair.Second.Z - pair.First.Z is < 36 or > SpyroMoves.MaxLedge))) failures++;
                if (routes.Count > 0 && !relief.Any(p => p is { R: 194, G: 255, B: 76 })) failures++;
                if (annotated.SequenceEqual(relief) || plain.Where((p,i) =>
                    (p is { R: 255, G: 0, B: 0 } or { R: 255, G: 236, B: 96 }) && relief[i] != p).Any()) failures++;
                if (!result.Map.SequenceEqual(plain) || !annotated.Any(p => p.R == 80 && p.G == 246 && p.B == 255)) failures++;
            }
            Check(faults == 0 && doors == 10 && climbs > 0, $"{game} {deal.Count} levels, {doors} portals, {paths} route previews, {gaps} gap segments, {climbs} possible climbs, {faults} floor warnings, {detours} trails reconnected, {turns} entries adjusted ({before} -> {after} total units across adjusted entries)");
        }
        Console.WriteLine($"Opening failures={failures}");
        return failures == 0 ? 0 : 1;
    }
}
