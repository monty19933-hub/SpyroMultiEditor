using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Grounding;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Scene;
using Spyro.Editor.Core.Spyro2ToSpyro1;
using Spyro.Editor.Core.Universal;

/// <summary>Objects always stand on the floor (2026-11-28), checked without the discs: the shipped table of the three
/// games' resting heights; the check's verdicts on made floors (on it, half in it, over it, on a slope, over an edge, in a
/// wall, over a drop, in water); the grounding pass (heights set, moved a little to flat floor, hovering and free things
/// left to their own rules, the same each time, standing what it stood leaves it alone); a drag keeping an object on the
/// floor; and Random Level with Random objects on Spyro the Dragon's tab, its own kinds and Spyro 2's and Year of the
/// Dragon's, placed as the editor places them, in every kind of level of the three games: objects outside the tolerance
/// before the pass (the old code), none after it.</summary>
internal static class GroundingCases
{
    public static void Run(LevelCatalog catalog, Action<bool, string> check)
    {
        Table(check);
        Verdicts(check);
        Pass(check);
        WorldUnitPlacement(check);
        Linked(check);
        RandomLevels(catalog, check);
    }

    static void Table(Action<bool, string> check)
    {
        check(ObjectRest.Count > 1000, $"grounding: the table holds the three games' classes ({ObjectRest.Count})");
        check(new[] { (RestGame.Spyro1, 0x53), (RestGame.Spyro2, 1), (RestGame.Yotd, 1) }.All(c => ObjectRest.Find(c.Item1, c.Item2) is { Free: false } r && Math.Abs(r.Rest) <= 0.5f && r.Copies > 500),
            "grounding: the three games' gems rest on the floor (measured over hundreds of copies)");
        check(ObjectRest.Find(RestGame.Spyro2, Spyro2Grounding.FreeOrbClass) is { Hovers: true } orb && Math.Abs(orb.Rest - 19.2f) < 0.5f,
            "grounding: Spyro 2's free orb floats 19 units over the floor, as Spyro2Rewards puts it");
        check(ObjectRest.Find(RestGame.Yotd, 272) is { Hovers: true } zoe && Math.Abs(zoe.Rest - 96) < 1, "grounding: Year of the Dragon's Zoe hovers 96 units over the floor");
        check(ObjectRest.Find(RestGame.Spyro1, 0x0AD) is { Hovers: true } key && Math.Abs(key.Rest - (UniversalGroundOffsets.For(0x0AD) ?? 0)) < 1,
            "grounding: Spyro the Dragon's key floats as the editor's own ground offsets have it");
        check(ObjectRest.Find(RestGame.Spyro1, 0x0FA) is { Free: true }, "grounding: a dragon (on its pedestal, another object) has no height of its own over the floor: left alone");
        check(ObjectRest.Find(RestGame.Yotd, 43) is { Hovers: false } rhynoc && ObjectRest.Own(0, RestGame.Yotd, 43, default).Rest < 1,
            "grounding: a class seen over the floor in one level only (standing on something there) stands on the floor");
        check(ObjectRest.Find(RestGame.Spyro1, 0x0CB) is { } tin && tin.Rest > 50 && Math.Abs(tin.Clearance) < 6,
            "grounding: a model whose middle is high over its feet (Tin Soldier) rests with its feet on the floor");
        check(ObjectRest.Own(0, RestGame.Spyro2, 99999, default, model: new ModelExtent(-20, 20, 10)).Rest == 20, "grounding: a class not measured stands with its model's lowest point on the floor");
    }

    // A made floor: a flat square at height 100, a 30° slope beside it, a ledge 200 high, a wall, a pool.
    static GroundFloor Made()
    {
        List<(Vector3f, Vector3f, Vector3f, GroundSurface)> t = [];
        void Quad(Vector3f a, Vector3f b, Vector3f c, Vector3f d, GroundSurface s = GroundSurface.Plain) { t.Add((a, b, c, s)); t.Add((a, c, d, s)); }
        Quad(new(0, 0, 100), new(1000, 0, 100), new(1000, 1000, 100), new(0, 1000, 100));
        float rise = MathF.Tan(30 * MathF.PI / 180) * 400;
        Quad(new(1000, 0, 100), new(1400, 0, 100 + rise), new(1400, 1000, 100 + rise), new(1000, 1000, 100));
        Quad(new(0, 1000, 300), new(1000, 1000, 300), new(1000, 1400, 300), new(0, 1400, 300));
        Quad(new(0, 1000, 100), new(1000, 1000, 100), new(1000, 1000, 300), new(0, 1000, 300));
        Quad(new(500, 200, 100), new(500, 400, 100), new(500, 400, 260), new(500, 200, 260));
        Quad(new(-600, 0, 60), new(-200, 0, 60), new(-200, 400, 60), new(-600, 400, 60));
        Quad(new(-600, 0, 90), new(-200, 0, 90), new(-200, 400, 90), new(-600, 400, 90), GroundSurface.Liquid);
        return new(t);
    }

    static void Verdicts(Action<bool, string> check)
    {
        var f = Made();
        GroundVerdict V(float x, float y, float z, float rest = 0, float r = 20, float h = 40) => ObjectGrounding.Check(f, new(x, y, z), rest, r, h).Verdict;
        check(V(300, 600, 100) == GroundVerdict.Fits, "grounding: an object on flat floor fits");
        check(V(300, 600, 90) == GroundVerdict.Sunk && V(300, 600, 112) == GroundVerdict.Floating, "grounding: 10 units in the floor is sunk, 12 over it floating");
        check(V(300, 600, 119, rest: 19, r: 10, h: 19) == GroundVerdict.Fits && V(300, 600, 100, rest: 19, r: 10, h: 19) == GroundVerdict.Sunk, "grounding: a hovering kind fits at its height, on the floor it is sunk");
        check(V(1200, 500, 100 + MathF.Tan(30 * MathF.PI / 180) * 200, r: 40) == GroundVerdict.Slope, "grounding: a chest on a 30° slope straddles it");
        check(V(990, 500, 100, r: 40) == GroundVerdict.Slope, "grounding: at the foot of the slope the slope rises into it");
        check(V(300, 1395, 300, r: 30) == GroundVerdict.Edge, "grounding: half over the ledge's edge hangs over it");
        check(V(500, 300, 100, r: 30) == GroundVerdict.Wall, "grounding: a wall through the middle of it");
        check(V(5000, 5000, 100) == GroundVerdict.NoFloor, "grounding: over nothing there is no floor");
        check(V(-400, 200, 60) == GroundVerdict.Liquid, "grounding: on a pool's bed (or in it) is not judged");
        // Out of Spyro's reach: the made floor reached only on its flat square (not the ledge, not past the slope's top).
        var reach = new GroundReach(Enumerable.Range(0, 30).SelectMany(i => Enumerable.Range(0, 30).Select(j => new Vector3f(16 + i * 32, 16 + j * 32, 100)))) { DeathZ = 80 };
        GroundVerdict R(float x, float y, float z) => ObjectGrounding.Check(f, new GroundObject(0, new(x, y, z), 0, 10, 16) { Reach = true }, new(x, y, z), reach).Verdict;
        check(R(300, 600, 100) == GroundVerdict.Fits && R(300, 1200, 300) == GroundVerdict.OutOfBounds && R(-400, 200, 60) == GroundVerdict.Liquid,
            "grounding: a gem on floor Spyro reaches fits; on the ledge he can't get to it is out of bounds; in swimming water it is his to swim to");
        check(R(5000, 5000, 100) == GroundVerdict.OutOfBounds, "grounding: a gem past the level's edge is out of bounds");
        var moved = ObjectGrounding.Ground(f, [new GroundObject(0, new(300, 1200, 300), 0, 10, 16) { Reach = true }], reach).Objects[0];
        check(moved.After.Fits && moved.Position.Z == 100 && reach.Near(moved.Position, 40, 4), $"grounding: an out-of-bounds gem goes to the nearest floor Spyro reaches ({moved.Position})");
        check(ObjectGrounding.Check(f, [new GroundObject(0, new(300, 600, 100), 0, 10, 16) { Reach = true }], new GroundReach(reach.Around(new(300, 600, 100), 5000)) { DeathZ = 120 }).Count(GroundVerdict.OutOfBounds) == 1,
            "grounding: a gem under the level's death height is out of bounds");
        check(ObjectGrounding.Tolerance(8) == 2 && ObjectGrounding.Tolerance(36) == 6 && ObjectGrounding.Tolerance(200) == 8, "grounding: the tolerance is a sixth of the object's height, 2 to 8 units");
    }

    static void WorldUnitPlacement(Action<bool, string> check)
    {
        const float floorAtGem = 100.027f, slope = 0.428f;
        var a = new Vector3f(0, 0, floorAtGem - 100 * slope);
        var b = new Vector3f(200, 0, floorAtGem + 100 * slope);
        var c = b with { Y = 200 };
        var d = a with { Y = 200 };
        var floor = new GroundFloor([(a, b, c, GroundSurface.Plain), (a, c, d, GroundSurface.Plain)]);
        var gem = new GroundObject(0, new(100, 100, 90), 0, 10.1f, 15.6f) { Reach = true };
        var reach = new GroundReach([new(100, 100, floorAtGem)]);
        var placed = ObjectGrounding.Ground(floor, gem, reach: reach);
        check(placed.Position == new Vector3f(100, 100, 100.0625f) && placed.After.Fits
            && ObjectGrounding.Check(floor, gem, placed.Position, reach).Fits,
            "grounding: a gem fits at its encoded height and stays in place on the trail");
        var again = ObjectGrounding.Ground(floor, gem with { Position = placed.Position }, reach: reach);
        check(!again.Changed && again.Before.Fits, "grounding: its saved world coordinates already fit");
    }

    static void Pass(Action<bool, string> check)
    {
        var f = Made();
        GroundObject O(int k, float x, float y, float z, float rest = 0, float r = 20, float h = 40) => new(k, new(x, y, z), rest, r, h);
        var sunk = ObjectGrounding.Ground(f, O(0, 300, 600, 80));
        check(sunk.After.Fits && sunk.Position == new Vector3f(300, 600, 100) && sunk.Before.Verdict == GroundVerdict.Sunk, "grounding: a sunk object is raised to its resting height");
        var slope = ObjectGrounding.Ground(f, O(0, 1010, 500, 100, r: 40));
        check(slope.Before.Verdict == GroundVerdict.Slope && slope.After.Fits && slope.Moved is > 0 and <= ObjectGrounding.MaxShift && slope.Position.Z == 100,
            $"grounding: one at the foot of a slope moves a little onto the flat floor ({slope.Moved:0} units)");
        var edge = ObjectGrounding.Ground(f, O(0, 300, 1395, 300, r: 30));
        check(edge.After.Fits && edge.Position.Y < 1395 && Math.Abs(edge.Position.Z - 300) < 0.5f, "grounding: one over the ledge's edge moves back onto the ledge, at its height");
        var drop = ObjectGrounding.Ground(f, O(0, 1430, 500, 330, r: 10, h: 16));
        check(drop.Before.Verdict == GroundVerdict.NoFloor && drop.After.Fits && drop.Moved <= ObjectGrounding.MaxShift, "grounding: one put just past the floor's end comes back onto it");
        var stay = ObjectGrounding.Ground(f, O(0, 1010, 500, 100, r: 40) with { MaxShift = 0 });
        check(stay.Position.X == 1010 && stay.Position.Y == 500, "grounding: one that may not move sideways keeps its place");
        var free = ObjectGrounding.Ground(f, O(0, 300, 600, 400) with { Free = true });
        check(!free.Changed && free.After.Fits, "grounding: a free object (a flier, a swimmer) is left where it is");
        var orb = ObjectGrounding.Ground(f, O(0, 990, 500, 300, rest: 19, r: 10, h: 19));
        check(orb.Position == new Vector3f(990, 500, 119), "grounding: a hovering orb is set to its height over the floor under it, not moved");
        var water = ObjectGrounding.Ground(f, O(0, -400, 200, 60));
        check(!water.Changed, "grounding: what lies in water is left alone");
        // A gem under swimming water floats over the bed (NativeSwimming.TreasureOverBed), where a swimmer reaches it: kept there.
        var swimGem = ObjectGrounding.Ground(f, [new GroundObject(0, new(-400, 200, 60 + Spyro.Editor.Core.Exporting.NativeSwimming.TreasureOverBed), 0, 10, 16) { Reach = true }],
            new GroundReach([new Vector3f(-100, 200, 100)])).Objects[0];
        check(!swimGem.Changed && swimGem.Before.Verdict == GroundVerdict.Liquid, "grounding: a gem floating over a swimming lake's bed stays over the bed (never set onto it)");
        // Several together: none moved onto another; the same each time; standing what it stood changes nothing.
        var many = Enumerable.Range(0, 12).Select(i => O(i, 1005 + (i % 3) * 3, 300 + i * 30, 100, r: 30)).ToList();
        var a = ObjectGrounding.Ground(f, many);
        var b = ObjectGrounding.Ground(f, many);
        check(a.Objects.Select(o => o.Position).SequenceEqual(b.Objects.Select(o => o.Position)), "grounding: the same objects are stood the same way each time");
        check(a.WrongAfter == 0 && a.Objects.All(o => a.Objects.Where(q => q != o).All(q => MathF.Abs(q.Position.X - o.Position.X) + MathF.Abs(q.Position.Y - o.Position.Y) > 1)), "grounding: moved ones keep clear of each other");
        var again = ObjectGrounding.Ground(f, [.. a.Objects.Select(o => o.Object with { Position = o.Position })]);
        check(again.Changed == 0, "grounding: standing objects that stand right changes nothing");
        check(a.Words(after: false) is { } words && words.Contains("slope") && !words.Contains("0x") && a.Words(after: true) == null, "grounding: the check says what is wrong in plain words, and nothing once stood");
        // A drag: one that stood on the floor keeps its resting height there; one raised on purpose keeps its height over the ground.
        var standing = O(0, 300, 600, 100);
        check(ObjectGrounding.Follow(f, standing, standing.Position, new(300, 1200, 290)) is float up && Math.Abs(up - 300) < 0.5f, "grounding: dragged up onto the ledge, it stands on the ledge");
        check(ObjectGrounding.Follow(f, standing, new(300, 600, 160), new(300, 700, 160)) == null, "grounding: one raised on purpose keeps the height it was given");
    }

    private static void Linked(Action<bool, string> check)
    {
        List<(Vector3f, Vector3f, Vector3f, GroundSurface)> triangles = [];
        void Slab(float x, float end, float y, float back, float z)
        {
            Vector3f a = new(x, y, z), b = new(end, y, z), c = new(end, back, z), d = new(x, back, z);
            triangles.Add((a, b, c, GroundSurface.Plain));
            triangles.Add((a, c, d, GroundSurface.Plain));
        }

        Slab(0, 210, 0, 65, 90);
        Slab(210, 400, 0, 65, 135);
        Slab(0, 400, 65, 260, 100);
        var floor = new GroundFloor(triangles);
        var members = new[]
        {
            new Moby { Position = new(125.03125f, 40, 90), SourceByte36 = Spyro1Grounding.GemClass },
            new Moby { Position = new(299.03125f, 40, 90), SourceByte36 = Spyro1Grounding.GemClass },
        };
        check(Spyro1Grounding.FitLinked(floor, members, [], null, 0) == null,
            "grounding: one member's floor cannot set the height of a linked group on two different tiers");
        var offset = Spyro1Grounding.FitLinked(floor, members, [], null, 120);
        check(offset is { Y: > 0 }, $"grounding: a linked group finds a nearby floor that holds both members ({offset})");
        if (offset is not { } shift) return;
        static int Raw(float x) => (int)MathF.Round(x * 16);
        int spacing = Raw(members[1].Position.X) - Raw(members[0].Position.X);
        foreach (var m in members)
        {
            m.Position = Spyro1Grounding.LinkedPosition(m.Position, shift);
            check(ObjectGrounding.Check(floor, Spyro1Grounding.For(0, m), m.Position, null).Fits,
                "grounding: each linked member fits after the common translation");
        }
        check(Raw(members[1].Position.X) - Raw(members[0].Position.X) == spacing
            && Spyro1Grounding.FitLinked(floor, members, [], null, 120) == default(Vector3f),
            "grounding: both native spacing and the second pass are stable");
        // A dragon set down at the floor's height, its pedestal 7.7 under it (as in the games): the pedestal comes to stand on
        // the floor, not in it, and the dragon as far over it as before.
        const float pedestal = 123 / 16f;
        var dragon = new[]
        {
            new Moby { Position = new(200, 160, 100), SourceByte36 = 0xFA },
            new Moby { Position = new(200, 160, 100 - pedestal), SourceByte36 = 0x4B, SourceByte37 = 1 },
        };
        var up = Spyro1Grounding.FitLinked(floor, dragon, [], null, 120);
        check(up is { X: 0, Y: 0 } lift && MathF.Abs(lift.Z - pedestal) < 0.07f, $"grounding: a dragon's pedestal stands on the floor, not in it (moved {up})");
    }

    /// <summary>Random Level + Random objects on Spyro the Dragon's tab, placed as the editor places them (the planned
    /// spot 16 over, snapped to the face nearest that height, then the class's ground offset: AddUniversalMobyCoreAsync),
    /// with a class of each kind and Spyro 2's and Year of the Dragon's kinds among them, in every kind of level.</summary>
    static void RandomLevels(LevelCatalog catalog, Action<bool, string> check)
    {
        int levels = 0, objects = 0, before = 0, after = 0, foreign = 0, moved = 0, outBefore = 0, outAfter = 0, reached = 0;
        var otherKinds = Spyro2IntoSpyro1.Kinds.Concat(YotdIntoSpyro1.Kinds).Where(k => k.Offered && k.Category != Spyro2IntoSpyro1Category.Gem).ToList();
        foreach (var style in LevelKinds.Spyro1.Concat(LevelKinds.Spyro2).Concat(LevelKinds.Yotd))
            for (int k = 0; k < 3; k++)
            {
                long seed = 7000 + (int)style * 17 + k;
                RandomLevelResult r;
                try { r = RandomLevelGenerator.Generate(new() { Seed = seed, Style = style }, catalog, compile: false); }
                catch (InvalidDataException) { continue; }
                var scene = r.Scene;
                var plan = LevelScatter.Make(scene, new LevelScatter.Request(seed, 8, 5, 300, 220)
                {
                    Exit = true, Dragons = 4, Eggs = 2, ChestKinds = LevelScatter.Chests.ToHashSet(),
                    Scenery = new Dictionary<LevelScatter.Kind, int> { [LevelScatter.Kind.Tree] = 10, [LevelScatter.Kind.Light] = 8, [LevelScatter.Kind.Plant] = 10 },
                }, scene.GemSpots);
                var polygons = scene.ProjectGeometry().Polygons;
                var floor = GroundFloor.From(scene);
                List<Moby> mobys = [];
                int n = 0;
                void Add(int cls, Vector3f at, Spyro2IntoSpyro1Kind? other = null)
                {
                    var q = at with { Z = at.Z + 16 };
                    var p = TerrainSnapper.TryFindZAt(polygons, q.X, q.Y, q.Z, out float z) ? q with { Z = z } : q;
                    p = p with { Z = p.Z + (other == null ? UniversalGroundOffsets.For(cls) ?? 0 : 0) };
                    mobys.Add(new Moby { SourceByte36 = cls & 0xFF, SourceByte37 = cls >> 8, Position = p, Label = other?.Name ?? $"class 0x{cls:X3}",
                        CrossLevelSourceLevelKey = other?.SourceKey ?? "", CrossLevelSourceTrueIndex = other?.DonorRow ?? -1 });
                }
                foreach (var it in plan.Items)
                {
                    if (it.Kind == LevelScatter.Kind.WallLight) continue;
                    int i = n++;
                    // About a third of the chests, enemies and animals are another game's (Random objects with all three games).
                    var other = it.Kind is LevelScatter.Kind.Basket or LevelScatter.Kind.Enemy or LevelScatter.Kind.Animal && i % 3 == 0 && otherKinds.Count > 0 ? otherKinds[(i / 3 + k) % otherKinds.Count] : null;
                    if (other != null) foreign++;
                    Add(ClassOf(it.Kind, i), it.Position, other);
                }
                foreach (var g in plan.Gems) Add(Spyro1Grounding.GemClass, g.Position);
                // What Spyro must reach: everything but scenery and animals.
                var reach = GroundReach.ForRewards(scene);
                bool Must(Moby m) => m.ClassId is not (0xCD or 0x192 or 0x1D2 or 0x0A);
                var was = Spyro1Grounding.Ground(floor, mobys, check: true, reach: reach, mustReach: Must);
                var stood = Spyro1Grounding.Ground(floor, mobys, reach: reach, mustReach: Must);
                var now = ObjectGrounding.Check(floor, [.. stood.Objects.Select(o => o.Object with { Position = o.Position })], reach);
                levels++; objects += was.Checked; before += was.WrongBefore; after += now.WrongAfter; moved += stood.Objects.Count(o => o.Moved > 0.5f);
                outBefore += was.Count(GroundVerdict.OutOfBounds); outAfter += now.Count(GroundVerdict.OutOfBounds, after: true); reached += was.Objects.Count(o => o.Object.Reach);
                foreach (var w in now.Wrong.Take(3)) Console.WriteLine($"  still wrong in {style} {seed}: {w.Object.Name} {w.After.Verdict} at {w.Position}");
            }
        Console.WriteLine($"grounding: {levels} random levels, {objects} objects ({foreign} of other games): {before} not standing right as placed, {after} after the pass ({moved} moved a little); out of Spyro's reach: {outBefore} of {reached} he must reach as placed, {outAfter} after");
        check(levels >= 30 && objects > 3000 && foreign > 100, $"grounding: random levels of every kind with other games' objects ({levels} levels, {objects} objects)");
        check(before > 0, $"grounding: as placed before the pass, objects stand outside the tolerance ({before}): the old code fails");
        check(after == 0, $"grounding: after the pass no object of any random level stands outside the tolerance ({after})");
        check(outAfter == 0 && reached > 2000, $"grounding: after the pass every gem, chest, key, egg and enemy is where Spyro reaches it ({outAfter} out of bounds; {outBefore} as placed)");
    }

    static int ClassOf(LevelScatter.Kind k, int i) => k switch
    {
        LevelScatter.Kind.Basket => 0xC2, LevelScatter.Kind.StrongChest or LevelScatter.Kind.LockedChest or LevelScatter.Kind.LifeChest => 0xC3,
        LevelScatter.Kind.FlameChest or LevelScatter.Kind.Firework or LevelScatter.Kind.SpringChest or LevelScatter.Kind.MetalChest => 0x149,
        LevelScatter.Kind.Enemy => new[] { 0x1C, 0xA5, 0x09, 0x24, 0xCB }[i % 5],
        LevelScatter.Kind.Animal => new[] { 0x1A5, 0x0A }[i % 2],
        LevelScatter.Kind.Key => 0xAD, LevelScatter.Kind.Exit or LevelScatter.Kind.Egg => 0x186, LevelScatter.Kind.Thief => 0x1A5,
        LevelScatter.Kind.Tree => 0xCD, LevelScatter.Kind.Light => 0x192, LevelScatter.Kind.Dragon => 0x186,
        _ => 0x1D2,
    };
}
