using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Grounding;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Logic;
using Spyro.Editor.Core.Scene;
using Spyro.Editor.Core.Universal;
using Spyro.Editor.Core.Primitives;

/// <summary>The random levels' gaps to the games' own closed on 2026-11-30 (<see cref="LevelFeel"/>), checked without the
/// discs against the same levels made with the rules off: the land between parts farther apart is low too and more of
/// the edge looks out; from inside the levels Spyro sees farther; rooms grow where the faces allow; more side branches,
/// each end rewarded; dragons deeper along the walk; trees and rocks in clumps of four and more; the games' own bridges
/// (cut, measured, stretched to a gap, their deck's ends on the floor); every floor still reached; the same seed the same
/// level.</summary>
internal static class LevelFeelCases
{
    private static T Off<T>(Func<T> make)
    {
        LevelFeel.Off = true;
        try { return make(); }
        finally { LevelFeel.Off = false; }
    }

    private static void GroundColour(Action<bool, string> check)
    {
        var moss = new ColorRgba(64, 92, 32);
        var blue = new ColorRgba(8, 255, 255);
        var floor = new AuthoredSurface("grass", [new(0,0,0),new(100,0,0),new(100,100,0),new(0,100,0)], moss, null)
            { Job = SurfaceRole.Ground };
        var apron = new AuthoredSurface("ocean", [new(0,0,0),new(800,0,0),new(800,800,0),new(0,800,0)], blue, null)
            { Job = SurfaceRole.Water, NoCollision = true };
        var overhang = apron with { Job = SurfaceRole.Roof, NoCollision = false };
        var ceiling = overhang with { Job = SurfaceRole.Ground, FrontReversed = true };
        check(RandomLevelGenerator.GroundColour([floor, apron, ceiling, overhang]) == moss,
            "decorative water, roofs and down-facing tiles cannot tint grass");
        check(RandomLevelGenerator.GroundColour([apron with { Job = null }]) == null &&
            RandomLevelGenerator.GroundColour([apron with { NoCollision = false }]) == null,
            "non-solid scenery and untyped water panels are each excluded independently");
        var old = SceneDocument.New("coast") with { Surfaces = [floor, apron], Design = [new("start", default, default, 0)],
            SkyBelow = RandomLevelGenerator.GroundColour([floor, apron], legacy: true) };
        check(old.SkyBelow != moss && RandomLevelGenerator.ExportGroundColour(old) == moss,
            "a previous preview's sea-biased automatic tint can be repaired on export");
        var coast = old with { Swimming = true, Surfaces = [floor, apron,
            apron with { Kind = AuthoredSurfaceKind.SwimWater, NoCollision = false }] };
        var wet = NativeSwimming.Prepare(coast);
        check(wet.SkyBelow == moss && RandomLevelGenerator.ExportGroundColour(wet) == moss &&
            NativeSwimming.Prepare(coast with { SkyBelow = blue }).SkyBelow == blue && coast.SkyBelow == old.SkyBelow,
            "swimming export resolves the old tint before shading the bed, without changing the project");
        check(RandomLevelGenerator.ExportGroundColour(old with { SkyBelow = blue }) == blue &&
            RandomLevelGenerator.ExportGroundColour(old with { SkyBelow = null }) == null &&
            RandomLevelGenerator.ExportGroundColour(old with { Design = [] }) == old.SkyBelow,
            "explicit tints, open skies and hand-made scenes keep their choices");
    }

    private static void Chases(LevelCatalog catalog, Action<bool, string> check)
    {
        // Between waypoints, on slopes, across the closing leg and on a
        // separate storey. A row of blocked dots misses the diagonal.
        var lanes = new ChaseLanes();
        lanes.Add(new(0, 0, 0), [new(800, 0, 80), new(800, 800, 80), new(0, 800, 0)], 0);
        check(!lanes.Clear(new(400, 0, 145), 128) && lanes.Clear(new(400, 0, 165), 128) &&
            !lanes.Clear(new(400, 400, 40), 128) && lanes.Clear(new(200, 350, 0), 128),
            "a clear chase includes its approach and loop, leaving other storeys free");
        YotdThiefChase chase = new(4, 9, 11, new(0, 0, 0), new(0, 0, 0), 0,
            [new(600, 0, 0), new(600, 600, 0), new(0, 600, 0)], [new(-800, 0, 0), new(-800, 800, 0)]);
        var home = YearOfTheDragonThiefChase.Lanes([chase]);
        check(!home.Clear(new(300, 300, 0), 132) && !home.Clear(new(-800, 350, 0), 132)
            && home.Clear(new(-400, 400, 0), 132), "both homeworld runs protected, only the main one closes");

        // The thief changes tracks at main node 15, then reappears with
        // Spyro at the last main node to hatch the egg after a catch.
        var path = Enumerable.Repeat(new Vector3f(1500, 1000, 8), 50).ToArray();
        path[15] = new(0, 1000, 8);
        path[^2] = new(1520, 1000, 8);
        var crossing = chase with
        {
            TwoCircuits = true, Run = path,
            Alternate = Enumerable.Repeat(new Vector3f(0, 2000, 8), 169).ToArray(),
            Start = new(1500, 0, 8)
        };
        var bamboo = YearOfTheDragonThiefChase.Lanes([crossing]);
        check(!bamboo.Clear(new(0, 1500, 8), 32) && !bamboo.Clear(new(1600, 1000, 8), 32) &&
            YearOfTheDragonThiefChase.HatchStand(path) == new Vector3f(1604, 1000, 8) &&
            YearOfTheDragonThiefChase.HatchStand([path[0], path[0]]) == null,
            "Bamboo Terrace protects its branch and the final hatch landing, rejecting a zero-length tangent");
        check(!YearOfTheDragonNewGroundObjects.SafeForHatch(new(2232, 1000, 8), 0x233, [crossing]) &&
            YearOfTheDragonNewGroundObjects.SafeForHatch(new(2710, 1000, 8), 0x233, [crossing]) &&
            YearOfTheDragonNewGroundObjects.SafeForHatch(new(2232, 1000, 8), 0x233, [chase]) &&
            YearOfTheDragonClasses.Find(0x233).Kind == "enemy",
            "Bamboo Terrace leaves room for Pee-wee's hatch camera away from ranged attacks");

        var level = Spyro2Levels.Find("Shady Oasis");
        var edits = new Spyro2Edits().For(level);
        var start = new Vector3f(300, 300, 0);
        var guide = new Vector3f(900, 700, 0);
        Spyro2LampRun Run(int id, int n) => new(id, new(id * 100, 1100, 0), new Vector3f[n], new Vector3f[3]);
        var hunt = new Spyro2LampHunt(start, guide, [Run(35, 45), Run(34, 20), Run(13, 38)]);
        edits.Start = new() { Position = start };
        edits.NewGround = new() { LampHunt = hunt, CheckCompletion = true };
        edits.Move(12, guide);
        edits.Change(12).PlacesFollow = true;
        foreach (var t in hunt.Thieves)
        {
            edits.Move(t.Index, t.At);
            edits.Change(t.Index).PlacesFollow = true;
        }
        var lamps = Spyro2LampChase.Lanes(level, edits);
        check(!lamps.Clear(new(1750, 550, 0), 120), "the approach to the first lamp waypoint stays clear");
        Spyro2Rewards.PreviewPending(level, edits);
        Spyro2Rewards.PreviewPending(level, edits);
        check(Spyro2Rewards.Placed(level, edits).SetEquals(["shadyoasis.orb2", "shadyoasis.talisman"]) &&
            edits.Imported?.Objects.Count == 1 && edits.FromSpyro1?.Objects.Count == 1,
            "the writer trial counts Shady Oasis's displaced rewards once and leaves Bruno's orb with him");
        edits.Move(12, start);
        check(Spyro2LampChase.Lanes(level, edits).Clear(new(1750, 550, 0), 120),
            "moving Bruno releases the obsolete chase corridor");

        // A dragon whose scene stands Spyro far from the statue (the game's farthest: 417 units) goes where there is floor for it.
        foreach (var (seed, style, size) in new[] { (91001, LevelStyle.Islands, LevelSize.Small), (91056, LevelStyle.Canyon, LevelSize.Medium) })
        {
            var made = RandomLevelGenerator.Generate(new RandomLevelOptions { Seed = seed, Style = style, Size = size }, catalog, compile: false);
            var stage = new Spyro.Editor.Core.Universal.NativeDragonRescueCamera.Stage(0, 0, 417, 0, 60, 100);
            var plan = LevelScatter.Make(made.Scene, new LevelScatter.Request(seed, 12, 4, 400, 236) { Dragons = 4, RescueStages = [stage, stage, stage, stage], Exit = true, Eggs = 2 }, made.Scene.GemSpots);
            var dragons = plan.Items.Where(i => i.Kind == LevelScatter.Kind.Dragon).ToList();
            check(dragons.Count == 4 && dragons.All(d => stage.Stands(d.Yaw, (x, y) => plan.Grid!.Floors(d.Position.X + x, d.Position.Y + y).Any(f => f.Plain && Math.Abs(f.Z - d.Position.Z) <= 26))),
                $"{style} seed {seed}: Spyro has floor to stand on in every rescue");
        }

        // Formerly the last two mountain layouts could fold failed turns back onto the thief.
        foreach (var (seed, n) in new[] { (21197, 1), (21197, 16), (22396, 12), (23050, 24) })
        {
            var made = RandomLevelGenerator.Generate(new RandomLevelOptions
            {
                Seed = seed, Style = seed == 21197 ? LevelStyle.Valley : LevelStyle.Mountain, Size = LevelSize.Medium
            }, catalog, compile: false);
            var scene = made.Scene;
            var req = new LevelScatter.Request(seed, 8, 2, 400, 236)
            {
                ThiefRoutes = [n], Exit = true, Dragons = 3, ChestKinds = LevelScatter.Chests.ToHashSet(),
                ThiefCourses = [n switch
                {
                    1 => new ThiefCourse([new(138, 0, 0)], 0),
                    16 => new ThiefCourse([.. Enumerable.Range(0, n).Select(i =>
                        new Vector3f(1100 * MathF.Cos(i * MathF.Tau / n), 1100 * MathF.Sin(i * MathF.Tau / n), 0))], 3),
                    _ => null
                }]
            };
            LevelScatter.Plan Scatter() => LevelScatter.Make(scene, req, scene.GemSpots);
            var plan = Scatter();
            var thief = plan.Items.Single(i => i.Kind == LevelScatter.Kind.Thief);
            var route = thief.Route!;
            var grid = plan.Grid!;
            var walk = grid.Walk(scene.Spawn);
            check(route.Count == n && route.Distinct().Count() == n && !route.Contains(thief.Position),
                $"egg thief {seed} has all {n} distinct waypoints");
            check(plan.Gems.Sum(g => g.Value) + plan.Items.Sum(i => i.Reward) == 400,
                $"egg thief {seed} leaves room for the full gem budget");
            var sweep = new ChaseLanes();
            sweep.Add(thief.Position, [route[req.ThiefCourses[0]?.First ?? 0]]);
            if (n > 1) sweep.Add(route[^1], route);
            check(plan.Items.All(i => i.Kind == LevelScatter.Kind.Thief || sweep.Clear(i.Position, 128)),
                $"egg thief {seed} has no enemies or containers in its path");
            if (n == 16)
                check(route.Max(p => p.Z) - route.Min(p => p.Z) > 30 &&
                    route.Max(p => route.Max(q => MathF.Abs(p.X - q.X) + MathF.Abs(p.Y - q.Y))) > 1200,
                    "the valley chase spans a hillside instead of circling the starting point");
            var again = Scatter().Items.Single(i => i.Kind == LevelScatter.Kind.Thief);
            check(again.Position == thief.Position && route.SequenceEqual(again.Route!),
                $"egg thief {seed} keeps the same course on a second roll");
            bool open = true;
            for (int j = 0; j < n; j++)
            {
                var a = n == 1 ? thief.Position : route[j];
                var b = route[(j + 1) % n];
                float dx = b.X - a.X, dy = b.Y - a.Y;
                float length = MathF.Max(1, MathF.Sqrt(dx * dx + dy * dy));
                int steps = (int)MathF.Ceiling(length / 16);
                for (int i = 0; i <= steps; i++)
                    foreach (int side in new[] { -32, 0, 32 })
                    {
                        float t = i / (float)steps;
                        var at = new Vector3f(a.X + dx * t - side * dy / length, a.Y + dy * t + side * dx / length, a.Z + (b.Z - a.Z) * t);
                        open &= grid.Floors(at.X, at.Y).Any(f => f.Plain && MathF.Abs(at.Z - f.Z) <= 24)
                            && grid.Walls.Open(at, true) && walk.ContainsKey(grid.Nearest(at));
                    }
            }
            check(open, $"egg thief {seed} has room for Spyro on both sides of every bend");
        }
    }

    public static void Run(LevelCatalog catalog, Action<bool, string> check)
    {
        Chases(catalog, check);
        GroundColour(check);
        Rocks(check);
        var water = new TerrainPlan { Noise = new TerrainNoise(new LevelRandom(17)), LiquidRole = SurfaceRole.Water,
            LiquidKind = AuthoredSurfaceKind.DeadlyWater };
        var moat = new TerrainZone { Floor = SurfaceRole.Water, Liquid = water.LiquidKind };
        var lake = new TerrainZone { Floor = SurfaceRole.Water, Liquid = AuthoredSurfaceKind.SwimWater, Depth = 200 };
        water.Zones.Add(moat);
        SpyroPlanner.SeparateWater(water, SceneryGame.SpyroTheDragon, null);
        check(moat.Liquid == AuthoredSurfaceKind.DeadlyWater, "dry levels keep their original hazard choice");
        water.Zones.Add(lake);
        SpyroPlanner.SeparateWater(water, SceneryGame.SpyroTheDragon, SurfaceRole.Water);
        SpyroPlanner.SeparateWater(water, SceneryGame.Spyro2, null);
        SpyroPlanner.SeparateWater(water, SceneryGame.YearOfTheDragon, null);
        check(moat.Liquid == AuthoredSurfaceKind.DeadlyWater && water.LiquidRole == SurfaceRole.Water,
            "manual water and the sequels' liquid rules remain intact");
        SpyroPlanner.SeparateWater(water, SceneryGame.SpyroTheDragon, null);
        check(moat.Liquid == AuthoredSurfaceKind.DeadlyOoze && moat.Floor == SurfaceRole.Goo &&
            lake.Liquid == AuthoredSurfaceKind.SwimWater && lake.Floor == SurfaceRole.Water,
            "a swimming lake stays blue while a lethal bridge crossing becomes lethal ooze");
        check(RandomLevelMap.HeightRole(SurfaceRole.Water, AuthoredSurfaceKind.Water, true, true) == SurfaceRole.Goo &&
            RandomLevelMap.HeightRole(SurfaceRole.Water, lake.Liquid, true, true) == SurfaceRole.Water &&
            RandomLevelMap.HeightRole(SurfaceRole.Water, lake.Liquid, false, true) == SurfaceRole.Goo &&
            RandomLevelMap.HeightRole(SurfaceRole.Water, AuthoredSurfaceKind.Water, true, false) == SurfaceRole.Water,
            "the first game's blue height overlay is reserved for enabled swim surfaces");
        static bool CanCross(float rise, float length, bool avoidSlides, bool charging = false)
        {
            AuthoredSurface Strip(string id, float a, float b, float low, float high) => new(id,
                [new(a, 0, low), new(b, 0, high), new(b, 256, high), new(a, 256, low)], default, null);
            var start = new Vector3f(80, 112, 0);
            var top = new Vector3f(224 + length, 112, rise);
            var floor = new LevelFill.FloorGrid(new SceneDocument(1, "bank", "Bank", start, 0, default, 0,
                [Strip("in", 0, 160, 0, 0), Strip("rise", 160, 160 + length, 0, rise) with
                    { Kind = charging ? AuthoredSurfaceKind.Supercharge : null },
                 Strip("out", 160 + length, 320 + length, rise, rise)], [], new(1, [])));
            var walk = avoidSlides ? floor.RewardWalk(start, false) : floor.Walk(start, requireReturn: true);
            return walk.ContainsKey(floor.Nearest(top));
        }
        check(CanCross(176, 256, false) && !CanCross(176, 256, true),
            "a tall sliding bank cannot stand in for a staircase to a guest reward");
        check(!CanCross(256, 512, true) && CanCross(256, 512, true, true) && !CanCross(352, 512, true, true),
            "the steeper return route is only available on an actual charge ramp within the movement limit");
        check(CanCross(80, 256, true) && CanCross(40, 64, true),
            "a gentle ramp and a short bank cleared by one real jump remain connected");
        var divided = new SceneDocument(1, "wall", "Wall", new(80, 112, 0), 0, default, 0,
            [new("floor", [new(0,0,0), new(1024,0,0), new(1024,512,0), new(0,512,0)], default, null),
             new("wall", [new(512,0,0), new(512,512,0), new(512,512,300), new(512,0,300)], default, null)], [], new(1, []));
        var nearWall = new Vector3f(528, 240, 0);
        var strictReach = GroundReach.ForRewards(divided);
        check(GroundReach.From(divided).Near(nearWall, 48, 28) && !strictReach.Near(nearWall, 48, 28),
            "an adjacent reachable cell across a wall cannot stand in for the gem's actual cell");
        var generated = divided with { Design = [new("end", nearWall, default, 1)] };
        check(!GroundReach.From(generated).Near(nearWall, 48, 28),
            "reopening a generated level for export keeps the wall between the player and the reward");
        var upper = new Vector3f(688, 240, 664);
        var deck = generated with { Spawn = new(80, 112, 664), Surfaces =
            [new("lower", [new(0,0,547), new(1024,0,547), new(1024,512,547), new(0,512,547)], default, null),
             new("ledge", [new(0,0,664), new(1024,0,664), new(1024,512,664), new(0,512,664)], default, null)] };
        var savedReach = GroundReach.From(deck);
        check(savedReach.Near(upper, 48, 28) && !savedReach.Near(upper with { Z = 547 }, 48, 28),
            "the upper return route in a generated level does not authorize the storey beneath it");
        var gemAtWall = new GroundObject(0, nearWall, 0, 8, 20) { Reach = true };
        var corrected = ObjectGrounding.Ground(GroundFloor.From(divided), gemAtWall, reach: strictReach);
        check(corrected.Changed && corrected.After.Fits && corrected.Position.X < 512,
            "final snapping returns a stranded gem to the reachable side of the wall");
        var statue = new Moby { SourceByte36 = LevelCompletionCheck.DragonStatueClass, Position = new(800, 240, 0) };
        var moved = divided with { Design = [new("end", statue.Position, default, 0)], RandomObjects = ["statue"], Objects = [new("statue", statue)] };
        check(Spyro1RandomGameLogic.FromScene(moved, 11) is { Dragons: 0, RouteProblem: not null },
            "the campaign no longer counts a statue moved behind a wall after generation");
        statue.Position = new(288, 240, 0);
        check(Spyro1RandomGameLogic.FromScene(moved, 11) is { Dragons: 1, RouteProblem: null },
            "moving a statue back onto the route restores it to the campaign");
        var soldier = new Moby { SourceByte36 = 0xCB, Flag4B = 0x55, Position = new(288, 240, 54.5f) };
        var guarded = moved with { Objects = [new("soldier", soldier)] };
        check(Spyro1RandomGameLogic.FromScene(guarded, 11) is { Treasure: 5, RouteProblem: null },
            "a Tin Soldier drops its gem on the floor under its raised model");
        soldier.Position = new(800, 240, 54.5f);
        check(Spyro1RandomGameLogic.FromScene(guarded, 11) is { Treasure: 0, RouteProblem: not null },
            "a Tin Soldier behind the wall cannot count toward treasure");
        var bounded = LevelFill.Make(divided, 0, [], true, 10, [new(800, 240, 0)]);
        check(bounded.Exit?.Position.X < 512 && bounded.Gems.Count > 0 && bounded.Gems.All(g => g.Position.X < 512),
            "a collidable wall stops the route and an unreachable gem hint is replaced");
        var decorative = divided with { Surfaces = [divided.Surfaces[0], divided.Surfaces[1] with { NoCollision = true }] };
        check(new LevelFill.FloorGrid(decorative).RewardWalk(divided.Spawn, false).Keys.Any(p => p.X > 24),
            "a decorative face does not block the walk");
        check(!EncounterLayout.ClearStart(new(520,0,800), default, 520) &&
            !EncounterLayout.ClearStart(new(615,0,0), default, 520) &&
            EncounterLayout.ClearStart(new(618,0,0), default, 520),
            "a ledge or a final ground adjustment cannot spend the start clearance");
        var source = EncounterLayout.Measure([new(0,0,0), new(200,0,0), new(365,0,0),
            new(200,0,300), new(205,0,300), new(1000,0,0)]);
        check(source.Partners.SequenceEqual([-1, 2, 1, -1, -1, -1]),
            "nearest source partners stay disjoint, separate from stacked actors and other floors");
        check(EncounterLayout.Measure([new(0,0,0), new(120,0,91)]).Partners.All(i => i < 0) &&
            EncounterLayout.Measure([new(0,0,0), new(120,0,90)]).Partners.SequenceEqual([1, 0]),
            "height can separate two enemies that look close on a map");
        check(EncounterLayout.Measure([new(0,0,0), new(320,0,0)]).Spacing == 380 &&
            EncounterLayout.Measure([new(0,0,0), new(1500,0,0)]).Spacing == 560 &&
            EncounterLayout.Measure([]).Spacing == 460,
            "separate fights follow the source pace within bounds even for empty levels");
        check(EncounterLayout.RoomWeight(4, 5, 4, false) > EncounterLayout.RoomWeight(1, 5, 4, false) &&
            EncounterLayout.RoomWeight(4, 3, 4, false) == 0 && EncounterLayout.RoomWeight(4, 5, 3, false) == 0,
            "larger encounters need room in both the enemy budget and the difficulty limit");
        check(EncounterLayout.RoomWeight(3, 5, 4, true) == 0 && EncounterLayout.RoomWeight(0, 0, 3, true) == 1 &&
            EncounterLayout.RoomWeight(2, 2, 4, true) == 1, "a narrow path accepts treasure and pairs without attracting a pack");
        List<(char, Vector3f)> formation = [('E', new(0, 0, 0)), ('g', new(0, 200, 0)), ('B', new(200, 200, 0))];
        check(EncounterLayout.Together(formation, (a, b) => a.X == b.X || a.Y == b.Y) &&
            !EncounterLayout.Together(formation, (a, b) => a.X == b.X), "a formation can bend around an obstruction but never split across it");
        foreach (bool mirror in new[] { true, false })
        {
            var turn = EncounterLayout.Turn([('E', -100, 0), ('B', 100, 0)], mirror, default, new(150, 0, 0), false, 0);
            check((mirror ? 1 : -1) * Math.Sin(turn) > 0.999, "the guard stands on the near side of the reward even when mirrored");
        }
        check(Math.Abs(EncounterLayout.Turn([('g', 30, 0), ('g', 160, 0)], false, default, new(0, 100, 0), true, 2.1)) < 0.001,
            "a long gem trail follows the path direction");
        Plan(check);
        Levels(catalog, check);
        Bridges(catalog, check);
    }

    private static void Rocks(Action<bool, string> check)
    {
        var face = new SceneryFace([new(-100, 0, 0), new(100, 0, 0), new(70, 0, 380), new(-70, 0, 380)],
            1, [.. Enumerable.Repeat(new ColorRgba(120, 120, 120), 4)], false, false, true);
        var rock = new SceneryPiece("stack", SceneryGame.Spyro2, "test", "test", SceneryKind.Rock, SceneryLook.Dark,
            [face], 100, 380, 100, 1, default);
        TerrainPiece Place(SceneryPiece piece, int seed) =>
            SpyroStructures.PlaceReal(piece, 0, 0, 100, 8 * Math.PI, 0, "rock", new LevelRandom(seed)).Single();
        var one = Place(rock, 71);
        check(one.Collides && one.Natural && one.Scenery == 1 && one.Corners[0].Z == 100 &&
            Math.Abs(one.Corners[2].X) < 70 && one.Corners[2].Z <= 480, "rock retains collision, foot and natural material with a narrower top");
        check(one.Corners.SequenceEqual(Place(rock, 71).Corners) &&
            Enumerable.Range(0, 8).Select(seed => Place(rock, seed).Corners[2].Z).Distinct().Count() >= 4, "seeded variation in rock silhouettes");
        var wall = new SceneryPicture("wall", SceneryGame.SpyroTheDragon, "twilightharbor", 1, 14, default);
        var stone = RandomLevelGenerator.NaturalStone(one, wall);
        check(stone.Scenery == null && stone.Role == SurfaceRole.Rock && stone.Natural && stone.Collides &&
            stone.Corners == one.Corners && stone.Light.All(x => Math.Abs(x - 120.0 / 255) < 0.001),
            "a library rock loses masonry but keeps shadows and its collision mesh");
        check(RandomLevelGenerator.NaturalStone(one, wall with { Texture = 0 }) == one, "a measured rock retains its own texture");
        var building = Place(rock with { Kind = SceneryKind.Tower }, 71);
        check(RandomLevelGenerator.NaturalStone(building, wall) == building && !building.Natural && building.Corners[2].Z == 480, "tower geometry and material identity are preserved");
    }

    /// <summary>Two rooms <paramref name="apart"/> between their edges, floor 500.</summary>
    private static TerrainPlan TwoRooms(double apart)
    {
        var plan = new TerrainPlan { Noise = new TerrainNoise(new LevelRandom(5)), Kind = EnclosureKind.Bank, Rise = 280, BankWidth = 220, CapWidth = 140, Ripple = 0, Rough = 0 };
        foreach (double x in new[] { 0.0, 1000 + apart })
        {
            var z = new TerrainZone { Kind = "room", Z = 500, Z1 = 500, Wobble = 0, Blend = 0 };
            z.Discs.Add((x, 0, 500));
            plan.Add(z);
        }
        return plan;
    }

    private static void Plan(Action<bool, string> check)
    {
        // Rooms 1,300 apart: the land between them was as high as the level's edge, now seen over.
        var wide = TwoRooms(1300);
        double mid = wide.Height(TerrainPlan.Enclosure, 1150, 0), before = Off(() => wide.Height(TerrainPlan.Enclosure, 1150, 0));
        check(before > 500 + 180 && mid <= 500 + TerrainPlan.SeeOver + 15 && mid >= 500 + SpyroMoves.JumpHeight + 20,
            $"level feel: the land between rooms 1,300 apart stands {mid - 500:0} over their floor ({before - 500:0} before)");
        // More of the level's edge low enough to look out over (never under what a jump and glide reaches: TrueSpyroCases).
        int low = 0, lowBefore = 0, n = 0;
        for (double a = 0; a < 2 * Math.PI; a += Math.PI / 90)
        {
            double x = 1150 + Math.Cos(a) * 2000, y = Math.Sin(a) * 900;
            if (wide.Land(x, y) is <= 60 or > 400) continue;
            n++;
            double full = Off(() => { TrueSpyro.Off = true; try { return wide.Height(TerrainPlan.Enclosure, x, y); } finally { TrueSpyro.Off = false; } });
            if (wide.Height(TerrainPlan.Enclosure, x, y) < full - 40) low++;
            if (Off(() => wide.Height(TerrainPlan.Enclosure, x, y)) < full - 40) lowBefore++;
        }
        check(n > 40 && low > lowBefore && low >= 0.5 * n, $"level feel: more of the edge is low enough to look out over ({low} of {n} places, {lowBefore} before)");
    }

    private static void Levels(LevelCatalog catalog, Action<bool, string> check)
    {
        var specs = new (LevelStyle Style, long Seed)[] { (LevelStyle.Valley, 3), (LevelStyle.Lagoon, 1), (LevelStyle.Swamp, 3), (LevelStyle.Coast, 7), (LevelStyle.Valley, 1), (LevelStyle.Castle, 1) };
        var sightOn = new List<double>(); var sightOff = new List<double>();
        int branchesOn = 0, branchesOff = 0, bigger = 0, four = 0, pieces = 0, fourOff = 0, piecesOff = 0, ends = 0, rewarded = 0;
        var dragons = new double[10];
        foreach (var (style, seed) in specs)
        {
            var options = new RandomLevelOptions { Seed = seed, Style = style, Size = LevelSize.Medium };
            var on = RandomLevelGenerator.Generate(options, catalog, compile: false);
            var off = Off(() => RandomLevelGenerator.Generate(options, catalog, compile: false));
            string where = $"level feel: {style} {seed}";
            var geometry = on.Scene.ProjectGeometry();
            var saved = on.Scene.Capture(geometry, []);
            check(on.Scene.Surfaces.Any(f => f.NaturalJob) &&
                saved.Surfaces.Select(f => (f.Job, f.NaturalJob)).SequenceEqual(on.Scene.Surfaces.Select(f => (f.Job, f.NaturalJob))),
                $"{where}: saving keeps the jobs of natural ground, rocks and buildings");
            int index = on.Scene.Surfaces.Select((f, i) => (f, i)).First(pair => pair.f.NaturalJob && pair.f.Material != null).i;
            geometry.Polygons[index].ApplyTextureOverride(on.Scene.Surfaces[index].Material!.TextureId == 0 ? 1 : 0);
            var painted = on.Scene.Capture(geometry, []);
            check(painted.Surfaces[index] is { Job: null, NaturalJob: false } &&
                painted.Surfaces.Where((f, i) => i != index).Select(s => s.Job).SequenceEqual(saved.Surfaces.Where((f, i) => i != index).Select(s => s.Job)),
                $"{where}: manual material override clears only the selected face's job");
            check(on.Report is { RequiredFloors: > 0, Unreached: 0, NoWayBack: 0 }, $"{where}: every floor can be reached from the start and left again");
            sightOn.Add(TrueSpyroCases.Sight(on)); sightOff.Add(TrueSpyroCases.Sight(off));
            static int Branches(RandomLevelResult r) => r.Report.Counts.Where(c => c.Key is "alcove" or "nook up a side path" or "perch a jump up").Sum(c => c.Value);
            branchesOn += Branches(on); branchesOff += Branches(off);
            if (Floor(on) > 1.05 * Floor(off)) bigger++;
            var (f1, p1) = Fours(on); var (f0, p0) = Fours(off);
            four += f1; pieces += p1; fourOff += f0; piecesOff += p0;
            // Random objects on it: the dragons along the walk, and something at each side branch's end.
            var plan = RandomLevelCases.Scatter(on.Scene, seed, 300, LevelDifficulty.Medium);
            var f = InsomniacCases.Measure(on.Scene, plan);
            for (int t = 0; t < 10; t++) dragons[t] += f.Dragons[t];
            var treasure = plan.Gems.Select(g => g.Position).Concat(plan.Items.Where(i => LevelScatter.Chests.Contains(i.Kind)).Select(i => i.Position)).ToList();
            foreach (var end in on.Scene.Design?.Where(s => s.Kind == "end") ?? [])
            {
                if (MathF.Sqrt((end.At.X - on.Scene.Spawn.X) * (end.At.X - on.Scene.Spawn.X) + (end.At.Y - on.Scene.Spawn.Y) * (end.At.Y - on.Scene.Spawn.Y)) < 1200) continue;
                ends++;
                if (treasure.Any(p => (p.X - end.At.X) * (p.X - end.At.X) + (p.Y - end.At.Y) * (p.Y - end.At.Y) <= 320 * 320 && Math.Abs(p.Z - end.At.Z) <= 150)) rewarded++;
            }
            if (style == LevelStyle.Valley && seed == 3)
                check(on.Scene.Fingerprint() == RandomLevelGenerator.Generate(options, catalog, compile: false).Scene.Fingerprint(), $"{where}: the same seed makes the same level");
        }
        sightOn.Sort(); sightOff.Sort();
        double medOn = sightOn[sightOn.Count / 2], medOff = sightOff[sightOff.Count / 2];
        check(medOn >= 1.08 * medOff, $"level feel: from inside the levels Spyro sees farther (median {medOn:0} units, {medOff:0} before)");
        check(branchesOn >= 1.1 * branchesOff, $"level feel: more side branches ({branchesOn}, {branchesOff} before)");
        check(ends >= 6 && rewarded >= 0.7 * ends, $"level feel: the side branches' ends away from the start each have treasure ({rewarded} of {ends})");
        check(bigger >= 1, $"level feel: a level with faces to spare has bigger rooms ({bigger} of {specs.Length} levels)");
        check(pieces > 0 && four >= 0.12 * pieces && four * piecesOff > fourOff * pieces,
            $"level feel: trees and rocks in clumps of four and more ({four} of {pieces}, {fourOff} of {piecesOff} before)");
        double all = dragons.Sum(), early = dragons[0] + dragons[1] + dragons[2], mean = Enumerable.Range(0, 10).Sum(t => (t + 0.5) * dragons[t]) / Math.Max(1, all) / 10;
        check(all >= 12 && early <= 0.15 * all && mean >= 0.55, $"level feel: dragons stand deep along the walk (mean {mean:0.00} of it, {early} of {all} in its first three tenths)");
        double profile = Enumerable.Range(0, 10).Sum(t => (t + 0.5) / 10 * LevelScatter.DragonsDeep[t]);
        check(Math.Abs(LevelScatter.DragonsDeep.Sum() - 1) < 1e-9 && profile > 0.62, $"level feel: the dragons' share by tenths of the walk sums to one, its middle at {profile:0.00}");
    }

    /// <summary>The level's play floor's area (how big its rooms are).</summary>
    private static double Floor(RandomLevelResult r)
    {
        double area = 0;
        for (int f = 0; f < r.Scene.Surfaces.Count && f < r.PlayFloor.Count; f++)
            if (r.PlayFloor[f]) area += SceneryCutter.Area(r.Scene.Surfaces[f].Vertices);
        return area;
    }

    /// <summary>The level's trees and rocks (named groups, not buildings), and how many stand in clumps of four or more
    /// (chained within 400, as the study measures the games').</summary>
    private static (int Four, int Pieces) Fours(RandomLevelResult r)
    {
        var sums = new Dictionary<string, (double X, double Y, int N)>(StringComparer.Ordinal);
        for (int k = 0; k < r.Faces.Count && k < r.Scene.Surfaces.Count; k++)
        {
            if (r.Faces[k].Group is not { } g || !(g.StartsWith("tree", StringComparison.Ordinal) || g.StartsWith("rock", StringComparison.Ordinal))) continue;
            var s = sums.GetValueOrDefault(g);
            foreach (var v in r.Scene.Surfaces[k].Vertices) { s.X += v.X; s.Y += v.Y; s.N++; }
            sums[g] = s;
        }
        var pts = sums.Values.Where(s => s.N > 0).Select(s => (s.X / s.N, s.Y / s.N)).ToList();
        var parent = Enumerable.Range(0, pts.Count).ToArray();
        int Find(int a) { while (parent[a] != a) a = parent[a] = parent[parent[a]]; return a; }
        for (int i = 0; i < pts.Count; i++)
            for (int j = i + 1; j < pts.Count; j++)
                if ((pts[i].Item1 - pts[j].Item1) * (pts[i].Item1 - pts[j].Item1) + (pts[i].Item2 - pts[j].Item2) * (pts[i].Item2 - pts[j].Item2) <= 400 * 400) parent[Find(i)] = Find(j);
        var size = Enumerable.Range(0, pts.Count).GroupBy(Find).ToDictionary(g => g.Key, g => g.Count());
        return (Enumerable.Range(0, pts.Count).Count(i => size[Find(i)] >= 4), pts.Count);
    }

    private static CutFace Quad(float x0, float y0, float x1, float y1, float z, int picture, bool up = true) =>
        new(up ? [new(x0, y0, z), new(x1, y0, z), new(x1, y1, z), new(x0, y1, z)] : [new(x0, y1, z), new(x1, y1, z), new(x1, y0, z), new(x0, y0, z)],
            picture, [.. Enumerable.Repeat(new ColorRgba(128, 128, 128), 4)], false, false, true);
    private static CutFace Wall(float x0, float y0, float x1, float y1, float z0, float z1, int picture) =>
        new([new(x0, y0, z1), new(x1, y1, z1), new(x1, y1, z0), new(x0, y0, z0)], picture, [.. Enumerable.Repeat(new ColorRgba(128, 128, 128), 4)], true, false, true);

    /// <summary>Two floors of land (picture 1) with a drop between, a plank deck (picture 7) across, rails along it (picture 8);
    /// <paramref name="ground"/>: land under the deck too (a plank floor on the ground, no bridge).</summary>
    private static List<CutFace> Crossing(bool ground)
    {
        var faces = new List<CutFace>();
        for (float x = 0; x < 400; x += 100) for (float y = -400; y < 400; y += 100) faces.Add(Quad(x, y, x + 100, y + 100, 0, 1));
        for (float x = 900; x < 1300; x += 100) for (float y = -400; y < 400; y += 100) faces.Add(Quad(x, y, x + 100, y + 100, 0, 1));
        if (ground) for (float x = 400; x < 900; x += 100) for (float y = -400; y < 400; y += 100) faces.Add(Quad(x, y, x + 100, y + 100, -60, 1));
        else for (float x = 400; x < 900; x += 100) faces.Add(Wall(x, -400, x + 100, -400, -600, 0, 1));
        // The deck from one floor's edge to the other's, at their height, and its rails.
        for (float x = 400; x < 900; x += 100) { faces.Add(Quad(x, -60, x + 50, 60, 0, 7)); faces.Add(Quad(x + 50, -60, x + 100, 60, 0, 7)); }
        for (float x = 400; x < 900; x += 100) { faces.Add(Wall(x, -60, x + 100, -60, 0, 60, 8)); faces.Add(Wall(x + 100, 60, x, 60, 0, 60, 8)); }
        return faces;
    }

    private static void Bridges(LevelCatalog catalog, Action<bool, string> check)
    {
        // The cut: a plank deck over a drop between two floors is a bridge (its rails with it), along its way across;
        // the same planks lying on the ground are not.
        TextureRole Role(int p) => p == 7 ? TextureRole.Wood : p == 1 ? TextureRole.Ground : TextureRole.Unknown;
        var cut = SceneryCutter.Bridges(Crossing(false), _ => true, 1, Role);
        check(cut.Count == 1 && Math.Abs(Math.Cos(cut[0].Front!.Value)) > 0.99 && Math.Abs(cut[0].HalfDepth - 250) < 2 && Math.Abs(cut[0].HalfWidth - 60) < 2
            && cut[0].Faces.Count == 20 && Math.Abs(cut[0].At.X - 650) < 2 && Math.Abs(cut[0].At.Y) < 2,
            $"bridges: a deck over a drop between two floors is cut as a bridge with its rails ({string.Join("; ", cut.Select(c => $"{c.Faces.Count} faces {2 * c.HalfDepth:0}x{2 * c.HalfWidth:0} at {c.At}"))})");
        check(SceneryCutter.Bridges(Crossing(true), _ => true, 1, Role).Count == 0, "bridges: planks lying on the ground are no bridge");
        // Looked at one by one: the listed bridges are bridges.
        check(SceneryReview.Bridges.Length >= 4 && SceneryReview.Bridges.All(b => SceneryReview.Find(b.Game, b.Level, new Vector3f(b.X, b.Y, 0), true, b.Faces) is { Kind: SceneryKind.Bridge })
            && SceneryReview.Find(SceneryGame.SpyroTheDragon, "mistybog", new Vector3f(10435, 7660, 0), true, 10) == null,
            "bridges: the bridges looked at are found by game, level, foot and face count (and only so)");
        // Stood across a gap: stretched to it, each end of its deck exactly on the floor's height there.
        var c0 = cut[0];
        var piece = new SceneryPiece("s1:test:r0", SceneryGame.SpyroTheDragon, "mistybog", "Misty Bog", SceneryKind.Bridge, SceneryLook.Grassy,
            [.. c0.Faces.Select(f => new SceneryFace(f.Corners, 0, f.Paint, f.TwoSided, f.FrontReversed, f.Solid))], c0.Radius, c0.Height, c0.Trunk, 1, c0.At)
        { Reviewed = true, Front = c0.Front, HalfDepth = c0.HalfDepth, HalfWidth = c0.HalfWidth };
        check(RealBridges.Usable(piece) && RealBridges.Scale(piece, 1600) == null && RealBridges.Scale(piece, 120) == null, "bridges: a bridge is not stretched past what it can be");
        var s = RealBridges.Scale(piece, 380);
        check(s is { } sc && Math.Abs(sc.Along - (380 + 2 * RealBridges.Overlap) / 500.0) < 1e-6 && 120 * sc.Across >= RealBridges.MinDeck, $"bridges: stretched to the gap along its way, wide enough to cross ({s})");
        var from = (X: 1000.0, Y: 2000.0, Z: 500.0); var to = (X: 1000.0, Y: 2000.0 + 500 * s!.Value.Along, Z: 540.0);
        var stood = RealBridges.Stand(piece, s.Value, from, to, "bridge 1").ToList();
        var deck = stood.Where(p => p.Collides && Math.Abs(SceneryCutter.Up(p.Corners, p.FrontReversed)) >= 0.72).SelectMany(p => p.Corners).ToList();
        var near = deck.Where(v => v.Y <= from.Y + 4).ToList(); var far = deck.Where(v => v.Y >= to.Y - 4).ToList();
        check(stood.Count == 20 && near.Count > 0 && far.Count > 0 && near.All(v => Math.Abs(v.Z - from.Z) <= 1) && far.All(v => Math.Abs(v.Z - to.Z) <= 1)
            && deck.All(v => Math.Abs(v.X - from.X) <= 60 * s.Value.Across + 1) && stood.All(p => p.Group == "bridge 1"),
            $"bridges: stood across a gap, its deck's ends on the floor's heights ({near.Select(v => v.Z).DefaultIfEmpty().Min():0}..{far.Select(v => v.Z).DefaultIfEmpty().Max():0}), along the way across");
        // A board standing up across a deck's end (its own level's floor met it a step higher) is left out: here the floor
        // at the end is the deck's height, and the board would be a step Spyro cannot walk over.
        var riser = new SceneryFace([new(250, -60, 40), new(250, 60, 40), new(250, 60, 0), new(250, -60, 0)], 0, [.. Enumerable.Repeat(new ColorRgba(128, 128, 128), 4)], true, false, true);
        var withRiser = piece with { Faces = [.. piece.Faces, riser] };
        var stoodRiser = RealBridges.Stand(withRiser, s.Value, from, to, "bridge 1").ToList();
        check(stoodRiser.Count == stood.Count && stoodRiser.All(p => p.Corners.Max(v => v.Z) <= Math.Max(from.Z, to.Z) + 61),
            $"bridges: a board standing up across a deck's end is left out ({stoodRiser.Count} faces, {stood.Count} without it)");
        // In a level: islands' made bridges become the games' own where one fits.
        var pictures = new List<SceneryPicture> { new("s1:planks", SceneryGame.SpyroTheDragon, "mistybog", catalog.FindByKey("mistybog")!.SourceWadEntry, 7, new(120, 90, 50)) };
        var library = new SceneryLibrary { Spyro1Levels = ["mistybog"], Spyro2Levels = [], Pictures = pictures, Pieces = [piece with { Look = (SceneryLook)127 }] };
        var options = new RandomLevelOptions { Seed = 3, Style = LevelStyle.SkyIslands, Size = LevelSize.Medium, Theme = "mistybog" };
        var level = RandomLevelGenerator.Generate(options, catalog, compile: false, scenery: library);
        var before = Off(() => RandomLevelGenerator.Generate(options, catalog, compile: false, scenery: library));
        int real = level.Report.RealScenery.Where(k => k.Key.StartsWith("bridge", StringComparison.Ordinal)).Sum(k => k.Value);
        check(real > 0 && level.Report.MadeScenery.GetValueOrDefault("bridge") < before.Report.MadeScenery.GetValueOrDefault("bridge") + real
            && level.Scene.Surfaces.Any(f => f.Group is { } g && g.StartsWith("bridge ", StringComparison.Ordinal) && !f.NoCollision),
            $"bridges: in a level the games' own bridge stands where it fits ({real} real, {level.Report.MadeScenery.GetValueOrDefault("bridge")} made; {before.Report.MadeScenery.GetValueOrDefault("bridge")} made before)");
        // Under the games' bridges lies what lies beside them (2026-12-26): water, with its bed where Spyro swims, or a river; before,
        // nothing (the sky showed in the water beside the deck, and Spyro fell through).
        // (A shorter one for a river.)
        bool lengthwise = Math.Abs(Math.Cos(piece.Front!.Value)) > 0.7;
        var small = piece with { Id = "s1:test:r1", Look = (SceneryLook)127, HalfDepth = piece.HalfDepth / 2, Faces = [.. piece.Faces.Select(f => f with { Corners = [.. f.Corners.Select(v => lengthwise ? new Vector3f(v.X / 2, v.Y, v.Z) : new Vector3f(v.X, v.Y / 2, v.Z))] })] };
        foreach (var (what, o) in new[]
        {
            ("islands", new RandomLevelOptions { Seed = 5, Style = LevelStyle.Islands, Size = LevelSize.Medium, Theme = "mistybog" }),
            ("islands in water to swim in", new RandomLevelOptions { Seed = 5, Style = LevelStyle.Islands, Size = LevelSize.Medium, Theme = "mistybog", Swimming = true }),
            ("a coast", new RandomLevelOptions { Seed = 4, Style = LevelStyle.Coast, Size = LevelSize.Medium, Theme = "mistybog", Rivers = true }),
            ("the banks of a lagoon", new RandomLevelOptions { Seed = 16, Style = LevelStyle.Lagoon, Size = LevelSize.Medium, Theme = "mistybog", Rivers = true }),
        })
        {
            if (o.Rivers == true) library = new SceneryLibrary { Spyro1Levels = ["mistybog"], Spyro2Levels = [], Pictures = pictures, Pieces = [small] };
            var now = RandomLevelGenerator.Generate(o, catalog, compile: false, scenery: library); RandomLevelResult open;
            TerrainMesher.OpenUnderBridges = true; try { open = RandomLevelGenerator.Generate(o, catalog, compile: false, scenery: library); } finally { TerrainMesher.OpenUnderBridges = false; }
            var (spots, holes, bare) = UnderBridges(now.Scene.Surfaces); var (_, holesBefore, _) = UnderBridges(open.Scene.Surfaces);
            check(spots > 40 && holes == 0 && holesBefore > 10 && bare == 0, $"bridges: under the games' bridges ({what}) lies the water beside them ({spots} spots looked at, {holes} open and {bare} without a bed; {holesBefore} open before)");
        }
    }

    /// <summary>Spots on and beside the real bridges' decks: how many, over how many no ground or water lies, and at how many the
    /// water Spyro swims in has no bed.</summary>
    private static (int Spots, int Holes, int Bare) UnderBridges(IReadOnlyList<AuthoredSurface> all)
    {
        static bool Over(AuthoredSurface s, float x, float y)
        {
            bool left = false, right = false;
            for (int i = 0; i < s.Vertices.Length; i++)
            {
                var a = s.Vertices[i]; var b = s.Vertices[(i + 1) % s.Vertices.Length]; float side = (b.X - a.X) * (y - a.Y) - (b.Y - a.Y) * (x - a.X);
                left |= side > 0.5f; right |= side < -0.5f;
            }
            return !(left && right);
        }
        static bool Flat(AuthoredSurface s) => Math.Abs(SceneryCutter.Up(s.Vertices, s.FrontReversed)) > 0.3;
        int spots = 0, holes = 0, bare = 0; var ground = all.Where(s => s.Group == null && Flat(s)).ToList(); var seen = new HashSet<(int, int)>();
        foreach (var deck in all.Where(s => s.Group is { } g && g.StartsWith("bridge ", StringComparison.Ordinal) && !s.NoCollision && Flat(s)))
        {
            float x0 = deck.Vertices.Min(v => v.X) - 60, x1 = deck.Vertices.Max(v => v.X) + 60, y0 = deck.Vertices.Min(v => v.Y) - 60, y1 = deck.Vertices.Max(v => v.Y) + 60;
            var near = ground.Where(s => s.Vertices.Max(v => v.X) >= x0 && s.Vertices.Min(v => v.X) <= x1 && s.Vertices.Max(v => v.Y) >= y0 && s.Vertices.Min(v => v.Y) <= y1).ToList();
            for (float x = MathF.Ceiling(x0 / 24) * 24 + 0.37f; x <= x1; x += 24)
                for (float y = MathF.Ceiling(y0 / 24) * 24 + 0.59f; y <= y1; y += 24)
                {
                    if (!seen.Add(((int)x, (int)y))) continue;
                    var here = near.Where(s => Over(s, x, y)).ToList(); spots++;
                    if (here.Count == 0) holes++;
                    else if (here.Any(s => s.Kind == AuthoredSurfaceKind.SwimWater) && !here.Any(s => s.Kind == null)) bare++;
                }
        }
        return (spots, holes, bare);
    }
}
