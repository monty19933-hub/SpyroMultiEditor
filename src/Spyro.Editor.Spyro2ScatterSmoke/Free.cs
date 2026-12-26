using System.Buffers.Binary;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Spyro2;
using static Spyro.Editor.Spyro2ScatterSmoke.Synthetic;

namespace Spyro.Editor.Spyro2ScatterSmoke;

/// <summary>Random objects for Spyro 2 without a disc: the floor model (walk, jumps, glides, walls, water, openness,
/// kinds of place, doorways), a creature's places in its own data, a whole arrangement of a made-up level (what moves,
/// what stays, where things go, the gem total, the options, the seed), the edits it writes and the level writer moving a
/// creature's home and path with it.</summary>
internal static class Free
{
    private static int _checks, _failed;
    private static void Check(bool ok, string what)
    {
        _checks++;
        if (!ok) { _failed++; Console.WriteLine("FAILED: " + what); }
    }

    private static void Refused(Action action, string contains, string what)
    {
        try { action(); Check(false, what + " (not refused)"); }
        catch (Exception e) when (e is InvalidDataException or ArgumentException) { Check(e.Message.Contains(contains, StringComparison.Ordinal), $"{what}: {e.Message}"); }
    }

    public static int Run()
    {
        FloorModel();
        Places();
        PeoplesPlacesStayOnTheFloor();
        GlimmerHuntPlaces();
        GlimmerHuntFitsNewGround();
        TreasureInOrder();
        BalloonsInReach();
        OldThingsOnNewGround();
        KindsByArea();
        LampHuntEdits();
        Arrangements();
        Level();
        BothGames();
        NearStart();
        TalkGroundCases.Run(Check);
        Console.WriteLine(_failed == 0 ? $"SPYRO2_SCATTER_FREE_OK checks={_checks}" : $"SPYRO2_SCATTER_FREE_FAILED {_failed} of {_checks}");
        return _failed == 0 ? 0 : 1;
    }

    /// <summary>A new ground's start is not crowded with gems (2026-11-30): a wide floor with a level's worth of gems, all
    /// arranged afresh on a new ground; no more than <see cref="Spyro2Scatter.NearStartGems"/> lie within a walk of
    /// <see cref="Spyro2Scatter.NearStartCells"/> cells of the start (Spyro 2's own levels have four within 900 of it).</summary>
    private static void NearStart()
    {
        var level = Spyro2Levels.Find("Glimmer");
        var start = new Vector3f(1600, 1600, 325.6f);
        var ground = Floor(0, 0, 6400, 3200, 300).ToList();
        List<Obj> objects = [new(0, start)];
        for (int i = 0; i < 90; i++) objects.Add(new(1, new(1400 + i % 10 * 40, 1400 + i / 10 * 40, 300), 1));
        var data = Spyro2LevelData.Parse(level, Entry(ground, objects, start));
        var edits = new Spyro2LevelEdits { Level = level.Index, LevelName = level.Name, NewGround = new Spyro2NewGround { Name = "made-up", Sectors = [1] } };
        var floor = new Spyro2ScatterFloor(ground.Select(t => (t.A, t.B, t.C, Spyro2ScatterFloor.Ground.Plain)));
        var survey = floor.Survey(data.Start);
        int most = 0, all = 0;
        foreach (long seed in new long[] { 3, 4, 5, 6 })
        {
            var r = Spyro2Scatter.Arrange(level, data, data, edits, new Spyro2ScatterOptions { Seed = seed });
            var gems = r.Placed.Where(p => p.Role == Spyro2ScatterRole.Gem).ToList();
            all += gems.Count;
            most = Math.Max(most, gems.Count(p => floor.Under(p.Position with { Z = p.Position.Z + 16 }, 16, 64) is { } u && survey.Walk.TryGetValue(u, out int w) && w <= Spyro2Scatter.NearStartCells));
        }
        Check(all >= 200 && most <= Spyro2Scatter.NearStartGems, $"a new ground keeps its gems off the start: at most {most} within a walk of {Spyro2Scatter.NearStartCells} cells ({all} gems placed over four seeds)");
    }

    // The made-up level (editor units): a floor at 300 with a pool, a ledge (+50), a plateau (+170, out of reach), a
    // wall, an island a glide away and one too far.
    private static readonly Vector3f Start = new(400, 400, 325.6f);
    private static List<Tri> Ground()
    {
        List<Tri> t = [];
        t.AddRange(Floor(200, 200, 1800, 2200, 300));
        t.AddRange(Floor(1800, 600, 2200, 2200, 300));
        t.AddRange(Floor(1800, 200, 2200, 600, 290, water: true));
        t.AddRange(Floor(1400, 1400, 1700, 1700, 350));
        foreach (var (x0, y0, x1, y1) in new[] { (1400f, 1400f, 1700f, 1400f), (1700f, 1400f, 1700f, 1700f), (1700f, 1700f, 1400f, 1700f), (1400f, 1700f, 1400f, 1400f) })
            t.AddRange(Wall(x0, y0, x1, y1, 300, 350));
        t.AddRange(Floor(250, 1850, 550, 2150, 470));
        foreach (var (x0, y0, x1, y1) in new[] { (250f, 1850f, 550f, 1850f), (550f, 1850f, 550f, 2150f), (550f, 2150f, 250f, 2150f), (250f, 2150f, 250f, 1850f) })
            t.AddRange(Wall(x0, y0, x1, y1, 300, 470));
        t.AddRange(Wall(900, 200, 900, 1200, 300, 450));
        t.AddRange(Floor(2300, 1000, 2500, 1200, 290));
        t.AddRange(Floor(3100, 1000, 3300, 1200, 300));
        return t;
    }

    private static Spyro2ScatterFloor.Ground G(Tri t) => t.Water ? Spyro2ScatterFloor.Ground.Water : Spyro2ScatterFloor.Ground.Plain;

    private static void FloorModel()
    {
        var floor = new Spyro2ScatterFloor(Ground().Select(t => (t.A, t.B, t.C, G(t))));
        var walk = floor.Walk(Start);
        bool Reached(float x, float y, float z) => floor.Under(new(x, y, z + 2), 4, 4) is { } p && walk.ContainsKey(p);
        Check(Reached(400, 400, 300) && Reached(1700 - 50, 300, 300) && Reached(2100, 2100, 300), "the walk covers the floor");
        Check(Reached(1550, 1550, 350), "a ledge half a jump up is reached");
        Check(!Reached(400, 2000, 470), "a plateau 170 up is out of reach");
        Check(floor.Under(new(2000, 400, 292), 4, 4) is { } pool && floor.GroundAt(pool) == Spyro2ScatterFloor.Ground.Water && !walk.ContainsKey(pool), "water is not walked on");
        Check(Reached(2400, 1100, 290), "an island a glide away is reached");
        Check(!Reached(3200, 1100, 300), "an island too far for a glide is not");
        // Through the wall at x 900 (y 200-1200) there is no way: from one side to the other the walk goes round its end.
        var west = floor.Under(new(850, 600, 302), 4, 4)!.Value; var east = floor.Under(new(950, 600, 302), 4, 4)!.Value;
        Check(walk.ContainsKey(east) && walk[east] - walk[west] > 10, $"the walk goes round a wall ({walk.GetValueOrDefault(west)} -> {walk.GetValueOrDefault(east)})");
        Check(floor.Blocked(Spyro2ScatterFloor.CellOf(900, 600).X, Spyro2ScatterFloor.CellOf(900, 600).Y, 300), "a wall's cell is blocked");
        Check(floor.NearestWall(new(840, 600, 300), 200) is { D: < 80 }, "the nearest wall is found");
        Check(floor.NearestWall(new(600, 1600, 300), 200) is null, "no wall in the open");
        Check(floor.Openness(floor.Under(new(600, 1600, 302), 4, 4)!.Value) >= 6, "the open floor is open");
        Check(floor.Openness(floor.Under(new(880, 600, 302), 4, 4)!.Value) == 0, "beside a wall is not open");
        var survey = floor.Survey(Start);
        Check(survey.Spot(floor.Under(new(600, 1600, 302), 4, 4)!.Value).At == Spyro2ScatterWhere.Open, "open floor is Open");
        Check(survey.Spot(floor.Under(new(1550, 1550, 352), 4, 4)!.Value).At == Spyro2ScatterWhere.Raised, "the ledge is Raised");
        var byWall = survey.Spot(floor.Under(new(840, 600, 302), 4, 4)!.Value);
        Check(byWall.At is Spyro2ScatterWhere.Wall or Spyro2ScatterWhere.Corner && byWall.Wall && byWall.OutX < -0.9f, $"beside the wall: {byWall}");
        Check(survey.Order.All(p => floor.IsPlain(p) && floor.IsLevel(p) && survey.Reached(p)), "the places in order are plain, level and reached");
        var trips = floor.Survey(Start, requireReturn: true);
        Check(trips.BranchCoverage(null) == (0, 0) && trips.BranchCoverage([
            new("end", new(600, 1600, 300), default, 1), new("end", new(600, 1600, 580), default, 2),
            new("end", new(3200, 1100, 300), default, 3), new("top", new(600, 1600, 300), default, 4)]) == (1, 3),
            "compiled branch check requires a return at the intended height, skips isolated ground and ignores other landmarks");
        static bool OnOtherSide(float rise, float length, bool hint)
        {
            var strips = new List<(Vector3f, Vector3f, Vector3f, Spyro2ScatterFloor.Ground)>();
            void Strip(float x, float end, float a, float b)
            {
                strips.Add((new(x, 0, a), new(end, 0, b), new(x, 256, a), Spyro2ScatterFloor.Ground.Plain));
                strips.Add((new(end, 256, b), new(end, 0, b), new(x, 256, a), Spyro2ScatterFloor.Ground.Plain));
            }
            Strip(0, 160, 0, 0);
            Strip(160, 160 + length, 0, rise);
            Strip(160 + length, 352 + length, rise, rise);
            var f = new Spyro2ScatterFloor(strips);
            var goal = new Vector3f(240 + length, 112, rise);
            return f.Walk(new(80, 112, 0), hint ? [goal] : null, requireReturn: true).ContainsKey(f.Under(goal)!.Value);
        }
        Check(!OnOtherSide(176, 256, false) && !OnOtherSide(176, 256, true) && !OnOtherSide(-176, 256, false),
            "a long sliding bank is not a staircase, a return route or a shortcut via a reference gem");
        Check(OnOtherSide(80, 256, false) && OnOtherSide(40, 64, false), "a gentle ramp and a single short jump still work");
        // Same size and height, both beds within a glide of land. Only one pool is
        // connected to a shore. An enclosing wall must also cut the connection.
        var pools = Floor(0, 0, 320, 320, 300).ToList();
        foreach (int left in new[] { 320, 608 })
        {
            pools.AddRange(Floor(left, 0, left + 224, 320, 180));
            pools.AddRange(Floor(left, 0, left + 224, 320, 300, water: true));
        }
        var inlet = new Spyro2ScatterFloor(pools.Select(t => (t.A, t.B, t.C, G(t))));
        var dive = inlet.DiveSites(inlet.Walk(new(80, 160, 300), requireReturn: true));
        Check(dive.Contains(inlet.Under(new(496, 160, 180))!.Value) && !dive.Contains(inlet.Under(new(624, 160, 180))!.Value),
            "underwater treasure needs a continuous swim from a reachable shore");
        pools.AddRange(Wall(320, 0, 320, 320, 160, 440));
        inlet = new Spyro2ScatterFloor(pools.Select(t => (t.A, t.B, t.C, G(t))));
        Check(inlet.DiveSites(inlet.Walk(new(80, 160, 300), requireReturn: true)).Count == 0, "a wall seals the only shore");
        Check(trips.ClearWalk(new(400, 600, 300), new(650, 600, 300)), "a clear run-up on one layer");
        Check(!trips.ClearWalk(floor.Point(west), floor.Point(east)), "the two sides of a wall are not a single run-up");
        Check(!trips.ClearWalk(new(2100, 1100, 300), new(2400, 1100, 290)), "a glide is not a walking gem trail");
        var bend = trips.Order.Select(floor.Point).Where(p => p.X > 920 && p.X < 1090 && p.Y < 1200 &&
            !trips.ClearWalk(p, trips.Approach(p))).ToList();
        Check(bend.Any(p => trips.ClearWalk(p, trips.Arrival(p)) && trips.Arrival(p) != p),
            "guards see the final approach instead of aiming through a corner");
        var hunt = new Spyro2Hunt(trips, 71, [new("top", new(1550, 1550, 350), Start, 0),
            new("end", new(400, 2000, 470), Start, 1)]);
        var egg = hunt.Find(true, (_, _) => true);
        Check(egg is { } e && e.At.Z == 350 && trips.ClearWalk(e.At, e.Approach), "egg uses the reachable ledge");
        var guide = hunt.Find(false, (_, _) => true);
        Check(guide is { } s && trips.ClearWalk(s.At, s.Approach) && Spyro2Scatter.Facing(s.At, s.Approach) == s.Heading &&
            trips.Depth(floor.Under(s.At)!.Value) < 0.5, "guide faces an open flame stance early in the walk");
        Check(hunt.Find(false, (_, space) => space != 78) == null, "no sign when only its stance is obstructed");
        Check(hunt.Find(true, (_, _) => true) == egg && hunt.Find(false, (_, _) => true) == guide, "hunt results do not depend on call order");
        Check(Enumerable.Range(1, 8).Select(seed => new Spyro2Hunt(trips, seed, null).Find(true, (_, _) => true))
            .Distinct().Count() >= 3, "hunt seed changes the detour");
        var trio = hunt.Plan(true, 3, (_, _) => true);
        Check(trio.Count == 3 && trio.SequenceEqual(hunt.Plan(true, 3, (_, _) => true)) &&
            trio.All(a => trips.ClearWalk(a.At, a.Approach) && a.At.Z != 470 &&
                trio.All(b => a == b || Math.Pow(a.At.X - b.At.X, 2) + Math.Pow(a.At.Y - b.At.Y, 2) >= 440 * 440)),
            "three reproducible detours with clear approaches and no isolated plateau");
        Check(hunt.Plan(true, 8, (_, _) => false).Count == 0 && hunt.Plan(true, 0, (_, _) => true).Count == 0,
            "a blocked hunt and a disabled hunt leave no pickups");
        // Seeds: the plateau is reached from a seed on it, and counts as farther than anything from the start.
        var seeded = floor.Survey(Start, [new Vector3f(400, 2000, 470)]);
        var top = floor.Under(new(400, 2000, 472), 4, 4)!.Value;
        Check(seeded.Reached(top) && seeded.Depth(top) > 0.8 && !survey.Reached(top), $"a seed's floor is reached and far along ({seeded.Reached(top)}, {seeded.Depth(top):0.00})");
        // Doorways: a doorway's floor keeps things away.
        var door = new Spyro2ScatterFloor(Floor(0, 0, 1000, 1000, 100).Select(t => (t.A, t.B, t.C, Spyro2ScatterFloor.Ground.Plain))
            .Concat(Floor(400, 400, 500, 500, 101).Select(t => (t.A, t.B, t.C, Spyro2ScatterFloor.Ground.Doorway))));
        Check(door.NearDoorway(new(300, 450, 100), 200) && !door.NearDoorway(new(900, 900, 100), 200), "near a doorway");
    }

    // A lizard's own data: a pointer, words, 65536 (not a place), its count and eight (x, y, z, 0) points.
    private static int[] LizardData(Vector3f at)
    {
        List<int> w = [0, 67115008, 0, 0, -1, 0, -1, 8, 0, 65536];
        for (int k = 0; k < 8; k++) w.AddRange([(int)((at.X + 40 * k - 140) * 16), (int)((at.Y + 30) * 16), (int)(at.Z * 16), 0]);
        return [.. w];
    }

    private static void LampHuntEdits()
    {
        var level = Spyro2Levels.Find("Shady Oasis");
        var edits = new Spyro2Edits().For(level);
        var start = new Vector3f(300, 300, 0);
        var guide = new Vector3f(900, 700, 0);
        Spyro2LampRun Run(int id, int n) => new(id, new(id * 100, 1100, 0), new Vector3f[n], new Vector3f[3]);
        var hunt = new Spyro2LampHunt(start, guide, [Run(35, 45), Run(34, 20), Run(13, 38)]);
        edits.Start = new() { Position = start };
        edits.NewGround = new() { LampHunt = hunt };
        edits.Move(12, guide);
        edits.Change(12).PlacesFollow = true;
        foreach (var t in hunt.Thieves)
        {
            edits.Move(t.Index, t.At);
            edits.Change(t.Index).PlacesFollow = true;
        }
        bool Carries() => Spyro2Rewards.NativeTasks(level, edits).SetEquals(["shadyoasis.orb1"]);
        Check(Carries(), "the three lamps earn Bruno's orb only");
        edits.Move(12, start);
        Check(!Carries(), "moving Bruno reopens the lamp reward");
        edits.Move(12, guide);
        edits.Change(34).PlacesFollow = false;
        Check(!Carries(), "a detached thief cannot complete the lamp route");
        edits.Change(34).PlacesFollow = true;
        edits.NewGround.LampHunt = hunt with { Thieves = [Run(35, 44), hunt.Thieves[1], hunt.Thieves[2]] };
        Check(!Carries(), "a truncated path cannot claim a lamp reward");
        edits.NewGround.LampHunt = hunt;
        edits.Start.Position = guide;
        Check(!Carries(), "a changed entrance invalidates the fitted route");
    }

    private static void GlimmerHuntPlaces()
    {
        var level = Spyro2Levels.Find("Glimmer");
        var first = new Vector3f(1100, 1000, 300);
        var second = new Vector3f(1500, 1000, 300);
        int[] Trail(Vector3f at)
        {
            var words = LizardData(at);
            words[7] = 0x10002;
            return words[..22];
        }

        var entry = Entry(Ground(), [new(559, first, Own: Trail(first)), new(574, first, Own: [0]), new(559, second, Own: Trail(second))], Start);
        var original = Spyro2LevelData.Parse(level, entry);
        int sub = Spyro2LevelData.Subfile(entry, level.Name)[3].Offset;
        int holeRecord = sub + original.ObjectBlockOffset + 8 + Spyro2Object.RecordBytes;
        BinaryPrimitives.WriteUInt32LittleEndian(entry.AsSpan(holeRecord), original.Objects[2].PropertiesOffset);
        var paths = Spyro2ScatterPlaces.Of(level, entry);
        Check(paths.Keys.Order().SequenceEqual([0, 2]) && paths.Values.All(p => p.Count == 2),
            "Glimmer takes exactly the authored waypoints and attributes the shared path to the lizard");

        var edits = new Spyro2Edits().For(level);
        edits.Move(0, first with { X = first.X + 128 });
        edits.Change(0).PlacesFollow = true;
        edits.Move(1, first with { X = first.X + 320 });
        edits.Change(1).PlacesFollow = true;
        edits.Move(2, second with { Y = second.Y - 128 });
        edits.Change(2).PlacesFollow = true;
        var moved = Spyro2LevelWriter.Apply(level, entry, edits, null).Entry;
        var after = Spyro2ScatterPlaces.Of(level, moved);
        Check(after.TryGetValue(0, out var firstPath) && firstPath.SequenceEqual(paths[0].Select(p => (p.X + 128 * 16, p.Y, p.Z))),
            "Glimmer's first lizard takes its own path with it");
        Check(after.TryGetValue(2, out var secondPath) && secondPath.SequenceEqual(paths[2].Select(p => (p.X, p.Y - 128 * 16, p.Z))),
            "moving the hole never adds its displacement to the second lizard's shared path");
        var reloaded = Spyro2LevelData.Parse(level, moved);
        int pathStart = Spyro2LevelData.Subfile(moved, level.Name)[3].Offset + (int)reloaded.Objects[2].PropertiesOffset;
        var unrelated = moved.AsSpan(pathStart + 18 * 4, 4 * 4);
        Check(BinaryPrimitives.ReadInt32LittleEndian(unrelated) == Trail(second)[18] &&
            BinaryPrimitives.ReadInt32LittleEndian(unrelated[4..]) == Trail(second)[19], "words after the authored path remain untouched");
    }

    /// <summary>The places a person's script sends them to have floor on a new ground too (Brother Ned of Colossus stood at
    /// the bottom of the sea with the level's talisman).</summary>
    private static void PeoplesPlacesStayOnTheFloor()
    {
        var level = Spyro2Levels.Find("Colossus");
        Vector3f from = new(800, 800, 300), to = new(1000, 800, 300);
        static (int, int, int) Raw(Vector3f p) => ((int)(p.X * 16), (int)(p.Y * 16), (int)(p.Z * 16));
        Spyro2ScatterFloor FloorOf(IEnumerable<Tri> ground) => Spyro2ScatterFloor.From(Spyro2LevelData.Parse(level, Entry(ground.ToList(), [new(271, from)], Start)));
        var before = FloorOf(Floor(200, 200, 3400, 2900, 300));
        (float Share, Vector3f[] Places) Fitted(Spyro2ScatterFloor now, params Vector3f[] places)
        {
            var own = new byte[16 + places.Length * 16];
            for (int i = 0; i < places.Length; i++)
            {
                var (x, y, z) = Raw(places[i]);
                BinaryPrimitives.WriteInt32LittleEndian(own.AsSpan(16 + i * 16), x);
                BinaryPrimitives.WriteInt32LittleEndian(own.AsSpan(20 + i * 16), y);
                BinaryPrimitives.WriteInt32LittleEndian(own.AsSpan(24 + i * 16), z);
            }
            byte[] block = [.. new byte[8], .. own];
            float share = Spyro2ScatterPlaces.Fit(level, 271, block, 0, [8, block.Length], [], 8, Raw(from), Raw(to), before, now, now.Walk(to, requireReturn: true));
            return (share, [.. places.Select((_, i) => new Vector3f(BinaryPrimitives.ReadInt32LittleEndian(block.AsSpan(24 + i * 16)) / 16f,
                BinaryPrimitives.ReadInt32LittleEndian(block.AsSpan(28 + i * 16)) / 16f, BinaryPrimitives.ReadInt32LittleEndian(block.AsSpan(32 + i * 16)) / 16f))]);
        }
        Vector3f aside = new(1500, 800, 300), before2 = new(1500, 1000, 300);
        var wide = Fitted(before, aside, before2);
        Check(wide.Share == 1 && wide.Places[0] == new Vector3f(1700, 800, 300) && wide.Places[1] == new Vector3f(1700, 1000, 300), "a person's places on floor move by the person's own step, unchanged");
        var small = FloorOf(Floor(200, 200, 1400, 2900, 300));
        var drawn = Fitted(small, aside, before2);
        Check(drawn.Share is > 0 and < 1 && drawn.Places.All(p => small.Under(p, 24, 64) is not null) && drawn.Places[0].X > to.X, "places that would lie past the edge draw in until each has floor");
        var (dx, dy) = (drawn.Places[0].X - to.X, drawn.Places[1].Y - drawn.Places[0].Y);
        Check(Math.Abs(dx / 700 - drawn.Share) < 0.01 && Math.Abs(dy / 200 - drawn.Share) < 0.01, "they draw in together, by one share");
        var higher = FloorOf([.. Floor(200, 200, 1200, 2900, 300), .. Floor(1200, 200, 3400, 2900, 340)]);
        Check(Fitted(higher, aside).Places[0] is { Z: 340 }, "a place takes the height of the new floor");
        var gap = FloorOf([.. Floor(200, 200, 1200, 2900, 300), .. Floor(1600, 200, 3400, 2900, 300)]);
        Check(Fitted(gap, aside).Places[0].X < 1200, "no way across a gap: the place stays on the person's side");
        Check(Fitted(small, aside with { Z = 900 }).Places[0] is { Z: 900 }, "a place high in the air (a camera's) has no floor to keep to");
        // Which words are places: across a whole level when there was floor under them, a route's rows in the air too.
        byte[] Words(params float[] units) => [.. units.SelectMany(u => BitConverter.GetBytes((int)(u * 16)))];
        List<int> FindIn(byte[] own, Spyro2ScatterFloor? ground) => Spyro2ScatterPlaces.Find(own, 0, own.Length, _ => false, Raw(from), ground);
        byte[] far = Words(3300, 2700, 300, 0);
        Check(FindIn(far, null).Count == 0 && FindIn(far, before) is [0], "a place 3,100 units away counts when it stood on the old floor");
        byte[] counted = Words(4096, 3300, 2700, 300, 0);
        Check(FindIn(counted, before) is [4], "a count before a place is not taken for its x");
        byte[] hops = Words(3300, 2700, 300, 0, 3350, 2700, 700, 0, 3390, 2600, 700, 0, 9, 8, 700, 0);
        Check(FindIn(hops, before) is [0, 16, 32], "the rows of a route in the air belong to it, a row of other numbers does not");
    }

    private static void GlimmerHuntFitsNewGround()
    {
        var level = Spyro2Levels.Find("Glimmer");
        var start = new Vector3f(400, 400, 326);
        var wide = Floor(200, 200, 3400, 2900, 300).ToList();
        List<Obj> actors = [new(578, new(800, 400, 300))];
        for (int i = 0; i < 6; i++)
        {
            int hole = actors.Count;
            var at = new Vector3f(1280 + i % 3 * 640, 5200 + i / 3 * 640, 700);
            int[] route = LizardData(at with { Z = 700 })[..22];
            route[5] = hole;
            route[7] = 2;
            actors.Add(new(574, at, Own: [0]));
            actors.Add(new(559, at with { Y = at.Y + 16, Z = 712.75f }, Own: route));
        }

        var entry = Entry(wide, actors, start);
        var original = Spyro2LevelData.Parse(level, entry);
        SceneDocument Scene(List<Tri> triangles) => SceneDocument.New("A floor for Glimmer's hunt") with
        {
            Surfaces = triangles.Select((t, i) => new AuthoredSurface($"ground{i}", [t.A, t.B, t.C], new(90, 85, 60), null)).ToList(),
            Spawn = start,
        };
        var built = Spyro2TerrainCompiler.Compile(level, entry, Scene(wide), null, null);
        Check(built.Report.Notes.Any(n => n.Contains("six lizards and their burrows")),
            "all six Glimmer burrows and lizards fit a replacement ground with room to run");
        var edits = new Spyro2Edits().For(level);
        built.ApplyTo(edits);
        var written = Spyro2LevelWriter.Apply(level, entry, edits, null).Entry;
        var edited = Spyro2LevelData.Parse(level, written);
        var paths = Spyro2ScatterPlaces.Of(level, written);
        var floor = Spyro2ScatterFloor.From(edited);
        var walk = floor.Walk(edited.Start);
        foreach (int i in original.Objects.Where(o => o.Class == 559).Select(o => o.Index))
        {
            var at = edited.Objects[i].Position;
            var hole = edited.Objects[i - 1].Position;
            Check(at.X == hole.X && at.Y - hole.Y == 16 && at.Z - hole.Z == 12.75f, $"lizard {i} keeps its distance from its burrow");
            Check(paths.TryGetValue(i, out var trail) && trail.Count == 2 && trail.All(p => floor.Under(new(p.X / 16f, p.Y / 16f, p.Z / 16f),
                18, 26) is { } cell && walk.ContainsKey(cell)), $"lizard {i} keeps both native waypoints on reachable ground");
        }
        var narrow = Spyro2TerrainCompiler.Compile(level, entry, Scene(Floor(200, 200, 450, 450, 300).ToList()), null, null);
        Check(narrow.Report.Notes.All(n => !n.Contains("six lizards and their burrows")),
            "a floor without room uses the compiler's normal placement");
        var cleared = Spyro2TerrainCompiler.Compile(level, entry, Scene(wide), new Spyro2TerrainCompileOptions { Objects = Spyro2ObjectsOnNewGround.ClearAll }, null);
        Check(cleared.TakenOut.Contains(2) && cleared.Report.Notes.All(n => !n.Contains("six lizards and their burrows")),
            "clearing the objects keeps the lizards out");
    }

    /// <summary>A new ground under a level's own things (Spyro2OldThings): the scenery of the old ground goes, a fairy floats
    /// over reached floor, fish and sea plants need deep water, and the way out with its speaker stands at the end of the way.</summary>
    /// <summary>An area of a level has one kind of enemy (two where areas meet), not a bit of everything everywhere.</summary>
    private static void KindsByArea()
    {
        // Two rooms 3,000 apart, six enemies in each, dealt out of two kinds in turn; the second kind lives early in its own level.
        List<Vector3f> sites = [];
        for (int i = 0; i < 12; i++) sites.Add(new(1000 + (i / 6) * 3000 + 200 * (i % 3), 1000 + 200 * (i % 6 / 3), 300));
        int[] kinds = [.. Enumerable.Range(0, 12).Select(i => 40 + i % 2)];
        double[] along = [.. sites.Select(p => p.X / 5000.0)], home = [.. kinds.Select(k => k == 41 ? 0.2 : 0.8)];
        int[] who = Spyro.Editor.Core.Generation.EncounterLayout.Territories(sites, kinds, along, home, (_, _) => true);
        Check(who.Order().SequenceEqual(Enumerable.Range(0, 12)), "areas: every enemy still stands once");
        Check(Enumerable.Range(0, 6).All(i => kinds[who[i]] == 41) && Enumerable.Range(6, 6).All(i => kinds[who[i]] == 40), "areas: each room has one kind, the early kind in the first room");
        Check(Spyro.Editor.Core.Generation.EncounterLayout.Territories(sites, kinds, along, home, (_, _) => false).SequenceEqual(Enumerable.Range(0, 12)), "areas: an enemy whose round fits nowhere else stays");
        int[] areas = Spyro.Editor.Core.Generation.EncounterLayout.Areas(sites, new(800, 900, 300), 3);
        Check(areas.Take(6).All(a => a == 0) && areas.Skip(6).All(a => a == 1), "areas: the first kind is met first, and two rooms take no more than two kinds");
    }

    /// <summary>A gem balloon floats: a jump meets it only right over the floor, so a made level has it there, with what it holds.</summary>
    private static void BalloonsInReach()
    {
        var level = Spyro2Levels.Find("Glimmer");
        byte[] entry = Entry(Floor(200, 200, 3200, 1200, 300).ToList(), [new(208, new(1500, 700, 379), 5, [0, 0]), new(208, new(2000, 700, 310), 2, [0, 0]), new(208, new(2500, 5000, 900), 1, [0, 0])], new(400, 700, 326));
        var before = Spyro2LevelData.Parse(level, entry);
        Check(Spyro2Containers.Locked(before, entry, ownGround: false).Select(l => (l.Container, l.Gems)).SequenceEqual([(0, 5), (2, 1)]), "balloons: one 79 units up and one over no floor keep their gems, the low one doesn't");
        byte[] made = Spyro2Containers.Settle(level, entry);
        var after = Spyro2LevelData.Parse(level, made);
        Check(Spyro2Containers.Locked(after, made, ownGround: false).Count == 0 && MathF.Abs(after.Objects[0].Position.Z - 300) < 2 && after.Objects[0].Position.X == before.Objects[0].Position.X, "balloons: the high one hangs over its own floor, where a jump meets it");
        Check(after.Objects[1].Record.AsSpan().SequenceEqual(before.Objects[1].Record) && after.Objects[2].Position.Y < 1200, "balloons: the low one stays, the lost one comes to the walk");
    }

    /// <summary>Treasure put in order: containers in little groups, gems in rows that lead somewhere, nothing lost or in the way.</summary>
    private static void TreasureInOrder()
    {
        // A second kind where two areas meet, no further than asked.
        List<Vector3f> sites = [];
        for (int i = 0; i < 16; i++) sites.Add(new(1000 + (i / 8) * 1400 + 200 * (i % 4), 1000 + 220 * (i % 8 / 4), 300));
        int[] kinds = [.. Enumerable.Range(0, 16).Select(i => 40 + i / 8)];
        double[] along = [.. sites.Select(p => p.X / 3600.0)], home = [.. kinds.Select(k => k == 40 ? 0.3 : 0.7)];
        var pure = Spyro.Editor.Core.Generation.EncounterLayout.Territories(sites, kinds, along, home, (_, _) => true);
        var mixed = Spyro.Editor.Core.Generation.EncounterLayout.Territories(sites, kinds, along, home, (_, _) => true, 0.6);
        double Own(int[] who) => Spyro.Editor.Core.Generation.EncounterLayout.OwnKindShare(sites, [.. who.Select(w => kinds[w])]);
        Check(Own(pure) > 0.95 && Own(mixed) is > 0.45 and < 0.75 && mixed.Order().SequenceEqual(Enumerable.Range(0, 16)), $"areas: a second kind stands in no further than asked ({Own(pure):0.00} -> {Own(mixed):0.00})");

        // A long hall with a side room at its end: twelve vases and twenty gems scattered singly, a reward in the side room.
        var floor = new Spyro2ScatterFloor(Floor(200, 200, 6200, 1400, 300).Concat(Floor(5400, 1400, 6200, 2600, 300)).Concat(Wall(200, 200, 6200, 200, 300, 600)).Concat(Wall(200, 1400, 5400, 1400, 300, 600))
            .Select(t => (t.A, t.B, t.C, Spyro2ScatterFloor.Ground.Plain)));
        var start = new Vector3f(500, 800, 326);
        var survey = floor.Survey(start, requireReturn: true);
        List<Spyro.Editor.Core.Generation.TreasureLayout.Thing> Things() =>
            [.. Enumerable.Range(0, 12).Select(i => new Spyro.Editor.Core.Generation.TreasureLayout.Thing(new(1000 + 400 * i, 500 + 560 * (i % 2), 300), 200 + i % 3 / 2, true)),
             .. Enumerable.Range(0, 20).Select(i => new Spyro.Editor.Core.Generation.TreasureLayout.Thing(new(900 + 245 * i, i % 2 == 0 ? 780 : 1290, 300), 1, false))];
        var reward = new Vector3f(5800, 2400, 300);
        var blocked = new Vector3f(3000, 300, 300);
        bool Fits(Vector3f p) => MathF.Abs(p.X - blocked.X) + MathF.Abs(p.Y - blocked.Y) > 200;
        List<Spyro.Editor.Core.Generation.TreasureLayout.Thing> Order(long seed)
        {
            var things = Things();
            Spyro.Editor.Core.Generation.TreasureLayout.Compose(seed, survey, things, [reward], [], [], (_, p) => Fits(p));
            return things;
        }
        var made = Order(5);
        float Gap(Vector3f a, Vector3f b) => Spyro.Editor.Core.Generation.TreasureLayout.Gap(a, b);
        var boxes = made.Where(t => t.Holder).ToList(); var gems = made.Where(t => !t.Holder).ToList();
        int grouped = boxes.Count(b => boxes.Any(o => o != b && Gap(o.At, b.At) <= 220)), before = Things().Where(t => t.Holder).ToList() is var raw ? raw.Count(b => raw.Any(o => o != b && Gap(o.At, b.At) <= 220)) : 0;
        Check(before == 0 && grouped >= 9, $"treasure: three in four containers stand in a group ({before} -> {grouped} of 12)");
        Check(boxes.All(b => boxes.Count(o => Gap(o.At, b.At) <= 220) <= 6) && boxes.All(b => boxes.Where(o => Gap(o.At, b.At) <= 130).Select(o => o.Kind).Distinct().Count() <= 2), "treasure: a group is small, of one or two kinds");
        int alone = gems.Count(g => made.All(o => o == g || Gap(o.At, g.At) > 220));
        Check(alone <= 3, $"treasure: hardly a gem lies alone ({alone} of 20)");
        var led = gems.Where(g => Gap(g.At, reward) < 700).ToList();
        Check(led.Count >= 3 && led.All(g => Gap(g.At, reward) >= 120), $"treasure: a row of gems leads to the reward and leaves it its room ({led.Count})");
        Check(made.All(t => floor.Under(t.At, 24, 48) is { } c && survey.Reached(c)) && made.Where(t => t.Moved).All(t => Fits(t.At)), "treasure: everything stands where Spyro walks, off what is kept clear");
        Check(made.All(t => made.All(o => o == t || Gap(o.At, t.At) >= 56)), "treasure: no two in one place");
        Check(Order(5).Select(t => t.At).SequenceEqual(made.Select(t => t.At)) && !Order(6).Select(t => t.At).SequenceEqual(made.Select(t => t.At)), "treasure: the same seed gives the same places, another seed others");
    }

    private static void OldThingsOnNewGround()
    {
        var level = Spyro2Levels.Find("Glimmer");
        var start = new Vector3f(400, 400, 326);
        // Its own ground: a long floor. Then: 0 a miner before the start, 1 a miner far off, 2 a fairy 96 over the floor,
        // 3 a lamp, 4 a sea plant, 5 the way out, 6 the miner beside it, 7 a strong chest, 8 an unseen helper, 9 a miner over
        // no floor at all, 10 a whirlwind and 11 a push nobody sees, both right on the way.
        var ground = Floor(200, 200, 6200, 1200, 300).ToList();
        List<Obj> things =
        [
            new(554, new(700, 420, 300)), new(554, new(3300, 700, 300)), new(272, new(3000, 700, 396)), new(540, new(2000, 700, 300)),
            new(165, new(2400, 700, 300)), new(426, new(5600, 700, 300)), new(554, new(5750, 760, 300)), new(202, new(4000, 700, 300)), new(1031, new(1000, 5000, 900)), new(554, new(3300, 5000, 100)),
            new(1024, new(700, 2000, 300)), new(1051, new(900, 4000, 300)),
        ];
        var entry = Entry(ground, things, start);
        SceneDocument Scene(List<Tri> triangles) => SceneDocument.New("A new ground") with
        {
            Surfaces = triangles.Select((t, i) => new AuthoredSurface($"ground{i}", [t.A, t.B, t.C], new(90, 85, 60), null)).ToList(),
            Spawn = start,
        };
        // Another ground: two rooms joined by a way, and a roof nobody reaches right where the old things stood.
        List<Tri> fresh = [.. Floor(200, 200, 1200, 1200, 300), .. Floor(500, 1200, 850, 3200, 300), .. Floor(200, 3200, 1700, 4700, 300), .. Floor(2000, 450, 6200, 950, 900)];
        var built = Spyro2TerrainCompiler.Compile(level, entry, Scene(fresh), null, null);
        var edits = new Spyro2Edits().For(level);
        built.ApplyTo(edits);
        var after = Spyro2LevelData.Parse(level, Spyro2LevelWriter.Apply(level, entry, edits, null).Entry);
        var floor = Spyro2ScatterFloor.From(after);
        var walk = floor.Walk(after.Start);
        bool On(int i, float over) => floor.Under(after.Objects[i].Position, 16, over + 64) is { } at && walk.ContainsKey(at) && MathF.Abs(after.Objects[i].Position.Z - over - floor.Point(at).Z) <= 12;
        float Far(int i, Vector3f to) => MathF.Sqrt((after.Objects[i].Position.X - to.X) * (after.Objects[i].Position.X - to.X) + (after.Objects[i].Position.Y - to.Y) * (after.Objects[i].Position.Y - to.Y));
        Check(new[] { 0, 1, 6, 7, 5 }.All(i => On(i, 0)), "people, a chest and the way out stand on floor Spyro reaches, not on a roof under their old places");
        Check(On(2, 96), $"a checkpoint fairy floats as high over reached floor as she did ({after.Objects[2].Position})");
        Check(built.TakenOut.Contains(3) && built.TakenOut.Contains(4), "a lamp of the old ground and a sea plant without water are put away");
        Check(built.TakenOut.Contains(9), "someone who stood on no floor at all is put away, not brought before Spyro");
        Check(built.TakenOut.Contains(10) && built.TakenOut.Contains(11), "whirlwinds and pushes of the old ground, which nothing shows, are put away");
        Check(!built.TakenOut.Contains(8) && after.Objects[8].Position == things[8].At, "an unseen helper stays where its script wants it");
        Check(Far(0, after.Start) is >= 150 and <= 620, $"who stood before Spyro at the start still greets him ({Far(0, after.Start):0} away)");
        Check(Far(5, after.Start) > 2600 && Far(6, after.Objects[5].Position) is >= 90 and <= 420, $"the way out stands in the last room with its speaker beside it ({Far(5, after.Start):0}, {Far(6, after.Objects[5].Position):0})");
        // The same ground brought back edited: nothing that stands right is moved.
        var same = Spyro2TerrainCompiler.Compile(level, entry, Scene(ground), null, null);
        Check(same.TakenOut.All(i => i is 4 or 9), "a level's own ground keeps its scenery");
        Check(same.Moved.All(m => m.Index is 4 or 8 or 9), "a level's own ground keeps its people where they stood");
        // Deep water: a sea plant is planted at its bottom, and a shark wants more of it than a pond has.
        List<Tri> lake = [.. Floor(200, 200, 1200, 1200, 600), .. Floor(200, 1200, 1700, 2700, 560, water: true), .. Floor(200, 1200, 1700, 2700, 360)];
        var pond = new Spyro2NewPlaces(Spyro2ScatterFloor.From(Spyro2LevelData.Parse(level, Entry(lake, things, start with { Z = 626 }))), start with { Z = 626 }, 0);
        Check(pond.Pool(150, 1) is { } bed && bed.Bed.Z == 360 && bed.Top == 560, "a sea plant stands on the bottom of deep water");
        Check(pond.Pool(260, 2) is null, "a shark finds no pond deep enough");
        Vector3f[] round = [new(0, 0, 0), new(240, 0, 40)];
        Check(pond.Pool(150, 3, round) is { } swum && swum.Bed.X is > 200 and < 1460 && Spyro2NewPlaces.Swims(swum.Bed, swum.Top, round) is > 360 and < 520, "a fish swims its whole round under the surface");
        Check(pond.Pool(150, 3, [new(0, 0, 0), new(3000, 0, 0)]) is null, "a fish whose round leaves the water finds no place there");
    }

    private static void Places()
    {
        var at = new Vector3f(1100, 1000, 300);
        int[] words = LizardData(at);
        byte[] bytes = new byte[words.Length * 4];
        for (int k = 0; k < words.Length; k++) BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(4 * k), words[k]);
        var home = ((int)(at.X * 16), (int)(at.Y * 16), (int)(at.Z * 16));
        var found = Spyro2ScatterPlaces.Find(bytes, 0, bytes.Length, k => k == 0, home);
        Check(found.Count == 8 && found[0] == 40 && found.All(k => (k - 40) % 16 == 0), $"a lizard's eight points are its places ({string.Join(",", found)})");
        var ladybird = new int[] { home.Item1, home.Item2, home.Item3, -1, 0, 0, 0, 0, 0, -1 };
        byte[] lb = new byte[ladybird.Length * 4];
        for (int k = 0; k < ladybird.Length; k++) BinaryPrimitives.WriteInt32LittleEndian(lb.AsSpan(4 * k), ladybird[k]);
        Check(Spyro2ScatterPlaces.Find(lb, 0, lb.Length, _ => false, home) is [0], "a ladybird's home");
        Check(Spyro2ScatterPlaces.Find(lb, 0, lb.Length, k => k == 4, home).Count == 0, "a pointer is never a place");
        Check(Spyro2ScatterPlaces.Find(lb, 0, lb.Length, _ => false, (home.Item1, home.Item2, home.Item3 + 9000)).Count == 0, "a place far above is not one");
        // Crystal Glacier's green bug near the world's corner (1,528, 1,649): its data keeps its home, a pointer and
        // (48, 67, 2), the numbers of the objects it looks after. Those lie within the reaches of its home but are not a
        // place: moved as one they named objects far past the level's last and the game stopped as the level started.
        (int, int, int) bugHome = (24453, 26389, 6125);
        int[] bug = [0, 0, 0, bugHome.Item1, bugHome.Item2, bugHome.Item3, 0, 0, 0x47, 0, unchecked((int)0x8014855C), 0, 48, 67, 2, 0];
        byte[] bb = new byte[bug.Length * 4];
        for (int k = 0; k < bug.Length; k++) BinaryPrimitives.WriteInt32LittleEndian(bb.AsSpan(4 * k), bug[k]);
        Check(Spyro2ScatterPlaces.Find(bb, 0, bb.Length, k => k == 40, bugHome) is [12], "a green bug's numbers of other objects are not a place; its home is");
        Check(Spyro2ScatterPlaces.Find(bb, 0, bb.Length, k => k == 40, bugHome).Count == 1 && Spyro2ScatterPlaces.Least == 256, "small numbers (counts, object numbers) are never places");
        // The release's lowest real place: Zephyr's armadillos' path at height 2,058.
        int[] armadillo = [159191, 42527, 2058, 0];
        byte[] ab = new byte[armadillo.Length * 4];
        for (int k = 0; k < armadillo.Length; k++) BinaryPrimitives.WriteInt32LittleEndian(ab.AsSpan(4 * k), armadillo[k]);
        Check(Spyro2ScatterPlaces.Find(ab, 0, ab.Length, _ => false, (150000, 40000, 2100)) is [0], "a low real place (Zephyr's armadillos' path, height 2,058) still is one");
    }

    private static void Arrangements()
    {
        Check(Spyro2Arrangements.All.Count >= 1000, $"the game's groups are kept ({Spyro2Arrangements.All.Count})");
        Check(Enum.GetValues<Spyro2ScatterWhere>().All(w => Spyro2Arrangements.By[w].Any()), "groups at every kind of place");
        Check(Spyro2Arrangements.All.All(a => a.Members.Length > 0 && a.Members.All(m => "gBVCEA".Contains(m.Kind))), "members are gems, holders, enemies, fodder");
        Check(Spyro2Arrangements.All.Where(a => a.Members.All(m => m.Kind == 'g')).Sum(a => a.Members.Length) > 1000, "most of the groups' members are gems");
        var parsed = Spyro2Arrangements.Parse("c88:B,37,125;g2,-37,51\nr999:E,0,0");
        Check(parsed.Count == 2 && parsed[0].At == Spyro2ScatterWhere.Corner && parsed[0].FromWall && parsed[0].Members[1] == new Spyro2Arrangements.Member('g', 2, -37, 51) && !parsed[1].FromWall, "a group line reads");
        Check(Spyro2Scatter.Role(1) == Spyro2ScatterRole.Gem && Spyro2Scatter.Role(201) == Spyro2ScatterRole.Holder && Spyro2Scatter.Role(208) == Spyro2ScatterRole.Fixed &&
              Spyro2Scatter.Role(496) == Spyro2ScatterRole.Enemy && Spyro2Scatter.Role(189) == Spyro2ScatterRole.Fodder && Spyro2Scatter.Role(272) == Spyro2ScatterRole.Fixed &&
              Spyro2Scatter.Role(143) == Spyro2ScatterRole.Fixed && Spyro2Scatter.Role(559) == Spyro2ScatterRole.Fixed && Spyro2Scatter.Role(95) == Spyro2ScatterRole.Fixed &&
              Spyro2Scatter.Role(300) == Spyro2ScatterRole.Fodder, "roles (fish stay in their water)");
        Check(Spyro2Scatter.Refusal(Spyro2Levels.Find("Glimmer")) is null && Spyro2Scatter.Refusal(Spyro2Levels.Find("Summer Forest")) is null, "levels and homeworlds are arranged");
        Check(Spyro2Scatter.Refusal(Spyro2Levels.Find("Ocean Speedway"))!.Contains("speedway") && Spyro2Scatter.Refusal(Spyro2Levels.Find("Crush's Dungeon"))!.Contains("boss")
              && Spyro2Scatter.Refusal(Spyro2Levels.Find("Dragon Shores"))!.Contains("bonus"), "speedways, bosses and the bonus level are refused");
    }

    private static List<Obj> Objects()
    {
        List<Obj> o = [new(3, Start)];
        int[] values = [1, 1, 1, 1, 1, 1, 1, 1, 2, 2, 2, 2, 2, 2, 5, 5, 5, 5, 10, 25];
        for (int k = 0; k < values.Length; k++) o.Add(new(1, new(300 + 70 * k, 1300 + 30 * (k % 3), 300), values[k]));
        int[] baskets = [2, 5, 5, 10];
        for (int k = 0; k < baskets.Length; k++) o.Add(new(200, new(1200 + 60 * k, 300, 300), baskets[k]));
        o.Add(new(201, new(600, 300, 300), 2)); o.Add(new(201, new(660, 300, 300), 25));
        o.Add(new(555, new(1200, 1500, 300)));
        o.Add(new(496, new(1100, 1000, 300), Own: LizardData(new(1100, 1000, 300)), Pointers: [(0, 7)]));
        o.Add(new(189, new(700, 1700, 300), Own: [700 * 16, 1700 * 16, 300 * 16, -1, 0, 0, 0, 0, 0, -1]));
        o.Add(new(272, new(700, 700, 300)));
        o.Add(new(540, new(1000, 1800, 300)));
        o.Add(new(1, new(2000, 400, 292), 1));
        o.Add(new(95, new(1900, 450, 290)));
        o.Add(new(1, new(400, 2000, 470), 2));
        return o;
    }

    private const int Lizard = 28, Ladybird = 29, Zoe = 30, Lamp = 31, WetGem = 32, Fish = 33, TopGem = 34;

    private static void Level()
    {
        var level = Spyro2Levels.Find("Glimmer");
        var objects = Objects();
        byte[] entry = Entry(Ground().ToList(), objects, Start);
        var data = Spyro2LevelData.Parse(level, entry);
        Check(data.Objects.Count == objects.Count && data.PlacedGems == 127, $"the made-up level reads ({data.Objects.Count} objects, {data.PlacedGems} gems)");
        var places = Spyro2ScatterPlaces.Of(level, entry);
        Check(places.TryGetValue(Lizard, out var lp) && lp.Count == 8 && places.TryGetValue(Ladybird, out var hp) && hp.Count == 1 && places.Count == 2, "the creatures' places are read from the level");

        Spyro2ScatterResult Arrange(Spyro2ScatterOptions o, Spyro2LevelEdits? e = null) => Spyro2Scatter.Arrange(level, data, data, e, o, null, places);
        var r = Arrange(new() { Seed = 5 });
        var placed = r.Placed.ToDictionary(p => p.Index);
        Check(Enumerable.Range(1, 29).All(placed.ContainsKey), $"every gem, holder, enemy and fodder on the floor is placed (not: {string.Join(",", Enumerable.Range(1, 29).Where(i => !placed.ContainsKey(i)))}; {string.Join(" ", r.Words.Skip(3))})");
        Check(!placed.ContainsKey(0) && !placed.ContainsKey(Zoe) && !placed.ContainsKey(Lamp) && !placed.ContainsKey(WetGem) && !placed.ContainsKey(Fish), "Spyro's marker, Zoe, the lamp, the gem over water and the fish stay");
        Check(placed.ContainsKey(TopGem), "the gem on the plateau (reached in the game) is placed too");
        var floor = new Spyro2ScatterFloor(Ground().Select(t => (t.A, t.B, t.C, G(t))));
        var survey = floor.Survey(data.Start, data.Objects.Where(o => o.Gems > 0).Select(o => o.Position));
        foreach (var p in r.Placed)
        {
            var under = floor.Under(p.Position, 2, 70);
            Check(under is { } u && floor.IsPlain(u) && floor.IsLevel(u) && survey.Reached(u) && floor.Openness(u) >= 1, $"object {p.Index} stands on open, plain floor Spyro reaches ({p.Position})");
            if (p.Role == Spyro2ScatterRole.Gem) Check(!floor.WallNear(p.Position, 20, 6, 60), $"gem {p.Index} is clear of walls");
            Check(Dist(p.Position, Start) >= Spyro2Scatter.StartRoom - 1 && Dist(p.Position, new(700, 700, 300)) >= Spyro2Scatter.PeopleRoom - 1, $"object {p.Index} keeps away from the start and from Zoe");
        }
        Check(r.Placed.All(p => r.Placed.All(q => q.Index == p.Index || Dist(p.Position, q.Position) >= 39)), "nothing stands on anything else");
        // The gems: the same values dealt out again, so the same total.
        var loose = r.Placed.Where(p => p.Role == Spyro2ScatterRole.Gem && p.Index != TopGem).Select(p => p.GemValue!.Value).Order().ToList();
        Check(r.Gems == 127 && loose.Concat([placed[TopGem].GemValue!.Value]).Order().SequenceEqual(new[] { 1, 1, 1, 1, 1, 1, 1, 1, 2, 2, 2, 2, 2, 2, 5, 5, 5, 5, 10, 25, 2 }.Order()), $"the loose gems' values are the level's own ({r.Gems})");
        Check(r.Placed.Where(p => p.Role == Spyro2ScatterRole.Holder).Select(p => p.GemValue!.Value).Order().SequenceEqual(new[] { 2, 5, 5, 10, 2, 25 }.Order()), "the holders' values are the level's own");
        Check(r.Placed.Where(p => p.Role is Spyro2ScatterRole.Enemy or Spyro2ScatterRole.Fodder).All(p => p.GemValue is null), "creatures have no gem value");
        Check(r.Words[0].Contains("add up to 127") && r.Words.Any(w => w.StartsWith("Left where they are", StringComparison.Ordinal) && w.Contains("Zoe")), "the words say the total and what stays");
        Check(r.Words.Any(w => w.Contains("over water")), "the words say the gem over water stays");
        Check(r.Words.Any(w => w.Contains("live in the water") && w.Contains("Fish")), "the words say the fish stays in its water");
        // The seed.
        var again = Arrange(new() { Seed = 5 });
        Check(again.Placed.SequenceEqual(r.Placed), "the same seed gives the same arrangement");
        var other = Arrange(new() { Seed = 6 });
        Check(!other.Placed.Select(p => p.Position).SequenceEqual(r.Placed.Select(p => p.Position)), "another seed another");
        // Options.
        var keepAll = Arrange(new() { Seed = 5, KeepTreasure = 1 });
        Check(keepAll.Placed.All(p => p.Role is Spyro2ScatterRole.Enemy or Spyro2ScatterRole.Fodder) && keepAll.Kept.Count >= 26, $"all the treasure can stay where it is ({keepAll.Kept.Count} kept)");
        var half = Arrange(new() { Seed = 5, KeepTreasure = 0.5 });
        int halfTreasure = half.Placed.Count(p => p.Role is Spyro2ScatterRole.Gem or Spyro2ScatterRole.Holder);
        Check(halfTreasure is >= 11 and <= 16 && half.Gems == 127, $"half of it can ({halfTreasure} placed)");
        var keepEnemies = Arrange(new() { Seed = 5, Enemies = Spyro2ScatterCreatures.Keep, Fodder = Spyro2ScatterCreatures.Keep });
        Check(keepEnemies.Placed.All(p => p.Role is Spyro2ScatterRole.Gem or Spyro2ScatterRole.Holder) && keepEnemies.Kept.Contains(Lizard) && keepEnemies.Kept.Contains(Ladybird), "enemies and fodder can stay");
        var noEnemies = Arrange(new() { Seed = 5, Enemies = Spyro2ScatterCreatures.TakeOut });
        Check(noEnemies.TakenOut.Order().SequenceEqual([27, Lizard]) && !noEnemies.Placed.Any(p => p.Role == Spyro2ScatterRole.Enemy), "enemies can be taken out");
        var fromStart = Arrange(new() { Seed = 5, FromStartOnly = true });
        Check(fromStart.Placed.All(p => floor.Survey(data.Start).Reached(floor.Under(p.Position, 2, 70)!.Value)), "only where Spyro walks from his start, when asked");
        Refused(() => Arrange(new() { KeepTreasure = 1.5 }), "0 to 1", "a share over 1");
        // A new ground (Random Level Here): every gem, holder and creature is placed afresh, the gem over water too (the
        // ground's compiler leaves what no longer stands on it in a heap at the nearest floor); enemies keep their distance
        // from the start, as Spyro 2's own levels' enemies do; the treasure follows Spyro 2's levels along the walk.
        var fresh = new Spyro2Edits().For(level);
        fresh.NewGround = new Spyro2NewGround { Level = level.Index, Name = "made-up", Sectors = [1] };
        var anew = Arrange(new() { Seed = 5 }, fresh);
        var anewPlaced = anew.Placed.ToDictionary(p => p.Index);
        // A flying saucer whose patrol could not be relocated in a small Metropolis.
        var saucer = new Spyro2Object(35, 594, new(6224, 5136, 580), 0, new byte[Spyro2Object.RecordBytes]);
        var arrival = new Vector3f(5740, 5307, 597);
        Check(Spyro2Scatter.ArrivalConflict(arrival, [saucer]) == saucer &&
            Spyro2Scatter.ArrivalConflict(arrival, [saucer with { Class = 1 }]) == null &&
            Spyro2Scatter.ArrivalConflict(arrival, [saucer with { Position = new(6260, 5307, 597) }]) == null,
            "the final arrival check includes retained patrols, allows gems and accepts the exact safe distance");
        saucer.Record[0x48] = Spyro2LevelWriter.RemovedState;
        Check(Spyro2Scatter.ArrivalConflict(arrival, [saucer]) == null, "actors removed from the level do not block the start");
        Check(anewPlaced.ContainsKey(WetGem) && Enumerable.Range(1, 29).All(anewPlaced.ContainsKey) && anew.Gems == 127, $"on a new ground every gem, holder and creature is placed, the one over water too ({anew.Placed.Count} placed)");
        Check(anew.Placed.Where(p => p.Role == Spyro2ScatterRole.Enemy).All(p => Dist(p.Position, Start) >= Spyro2Scatter.NewGroundEnemyRoom - 1) && anew.Placed.Any(p => p.Role == Spyro2ScatterRole.Enemy),
            $"on a new ground enemies keep {Spyro2Scatter.NewGroundEnemyRoom} from the start ({string.Join(", ", anew.Placed.Where(p => p.Role == Spyro2ScatterRole.Enemy).Select(p => $"{Dist(p.Position, Start):0}"))})");
        Check(Math.Abs(Spyro2Scatter.NewGroundAlong.Sum() - 1) < 0.02 && Spyro2Scatter.NewGroundAlong[9] < Spyro2Scatter.NewGroundAlong[6], "Spyro 2's levels' shares along the walk");
        Check(Arrange(new() { Seed = 5 }, fresh).Placed.SequenceEqual(anew.Placed), "a new ground's arrangement is the same for the same seed");

        // The edits and the writer: moves, turns, values; a creature's home and path move with it.
        var edits = new Spyro2Edits().For(level);
        r.ApplyTo(edits);
        Check(edits.Find(Lizard) is { PlacesFollow: true } && edits.Find(Ladybird) is { PlacesFollow: true } && edits.Find(1) is { PlacesFollow: null, GemValue: not null }, "creatures move with their places, gems with their values");
        var json = Spyro2Edits.FromJson(new Spyro2Edits { Levels = [edits] }.ToJson()).Levels[0];
        Check(json.Find(Lizard)?.PlacesFollow == true && json.Find(1)?.PlacesFollow is null, "the edits file keeps it");
        var written = Spyro2LevelWriter.Apply(level, entry, edits, null);
        var back = Spyro2LevelData.Parse(level, written.Entry);
        Check(written.Gems == 127 && written.AddedObjects == 0 && back.Objects.Count == objects.Count, $"written: {written.Gems} gems, no objects added");
        Check(r.Placed.All(p => Dist(back.Objects[p.Index].Position, p.Position) < 0.1f && back.Objects[p.Index].Heading == p.Heading && (p.GemValue is null || back.Objects[p.Index].Byte50 == p.GemValue)), "every placed object is written where it was placed");
        var newPlaces = Spyro2ScatterPlaces.Of(level, written.Entry);
        var (lx, ly, lz) = back.Objects[Lizard].WorldPosition;
        var (ox, oy, oz) = data.Objects[Lizard].WorldPosition;
        Check(newPlaces.TryGetValue(Lizard, out var moved) && moved.Count == 8 && moved.Zip(places[Lizard]).All(m => m.First.X - m.Second.X == lx - ox && m.First.Y - m.Second.Y == ly - oy && m.First.Z - m.Second.Z == lz - oz),
            "the lizard's path moved with it, point by point");
        Check(newPlaces.TryGetValue(Ladybird, out var lbHome) && lbHome[0] == back.Objects[Ladybird].WorldPosition, "the ladybird's home is its new place");
        byte[] OwnWords(byte[] e, int index, int n)
        {
            var d = Spyro2LevelData.Parse(level, e); var s = Spyro2LevelData.Subfile(e, level.Name)[3];
            return e.AsSpan(s.Offset + (int)d.Objects[index].PropertiesOffset, 4 * n).ToArray();
        }
        byte[] before = OwnWords(entry, Lizard, 10), after = OwnWords(written.Entry, Lizard, 10);
        Check(before.SequenceEqual(after), "the lizard's pointer, count and 65536 are untouched");
        // Without PlacesFollow (a drag in the Objects tab) the own data is untouched, as before.
        var plain = new Spyro2Edits().For(level);
        plain.Move(Lizard, placed[Lizard].Position);
        var plainWritten = Spyro2LevelWriter.Apply(level, entry, plain, null);
        Check(OwnWords(plainWritten.Entry, Lizard, 42).SequenceEqual(OwnWords(entry, Lizard, 42)), "a plain move leaves the own data alone");
        // Taken out: the creatures are sent away (the writer's removal), the rest as placed.
        var outEdits = new Spyro2Edits().For(level);
        noEnemies.ApplyTo(outEdits);
        Check(outEdits.Find(27) is { Removed: true } && outEdits.Find(Lizard) is { Removed: true }, "enemies taken out are removed in the edits");
        Check(Spyro2LevelWriter.Apply(level, entry, outEdits, null).Gems == 127, "and the gems still add up");
        Refused(() => r.ApplyTo(new Spyro2Edits().For(Spyro2Levels.Find("Colossus"))), "made for Glimmer", "an arrangement for another level");
        // Arranging again over an arrangement (the edits as they are) works and keeps the total.
        var twice = Spyro2Scatter.Arrange(level, data, back, edits, new() { Seed = 9 }, null, places);
        Check(twice.Gems == 127 && twice.Placed.Count == r.Placed.Count, "an arranged level arranges again");
    }

    /// <summary>Random objects with both games on the made-up level: Spyro the Dragon's enemies and animals join the
    /// level's own in the game's groups, a share of the treasure groups become Spyro the Dragon's gems and chests holding
    /// the same gems (the own ones they stand in for are taken out), the level still adds up, and the next arrangement
    /// takes them out again; without Spyro the Dragon's kinds the arrangement is the one this game alone makes.</summary>
    private static void BothGames()
    {
        var level = Spyro2Levels.Find("Glimmer");
        var objects = Objects();
        byte[] entry = Entry(Ground().ToList(), objects, Start);
        var data = Spyro2LevelData.Parse(level, entry);
        var places = Spyro2ScatterPlaces.Of(level, entry);
        Spyro2ScatterResult Arrange(Spyro2ScatterOptions o, Spyro2LevelEdits? e = null) => Spyro2Scatter.Arrange(level, data, data, e, o, null, places);
        Spyro2Spyro1Choice C(int cls, int host, string source = "") => new(Spyro2Spyro1Catalog.Find(cls)!, source, host, Spyro2Classes.Find(host).Name, "Glimmer", null);
        List<Spyro2Spyro1Choice> offer = [C(0x53, 1), C(0x54, 1), C(0x55, 1), C(0x56, 1), C(0x57, 1), C(0x0C2, 200, "stonehill"), C(0x0C3, 201, "stonehill"), C(0x186, 201, "highcaves"),
            C(0x00A, 300, "stonehill"), C(0x0C1, 300, "peacekeepers"), C(0x072, 496, "artisans"), C(0x079, 496, "stonehill"),
            new(Spyro2Spyro1Catalog.Find(0x0EC)!, "drycanyon", 0, "", "", "No room.")];
        var alone = Arrange(new() { Seed = 5 });
        var none = Arrange(new() { Seed = 5, Spyro1 = [] });
        Check(none.Placed.SequenceEqual(alone.Placed) && none.Brought.Count == 0, "with no kinds of Spyro the Dragon's the arrangement is this game's own");
        // What stands in for one of the level's own takes over its number (2026-12-23), so neither the three orb rows Glimmer gets nor
        // a level with all its numbers used keeps it out.
        var newEdits = new Spyro2Edits().For(level);
        newEdits.NewGround = new Spyro2NewGround { Level = level.Index, Name = "full", Sectors = [1], CheckCompletion = true };
        var many = new Spyro2ScatterOptions { Seed = 5, Spyro1 = offer, Spyro1Share = 1, Spyro1Enemies = false, Spyro1Fodder = false };
        Spyro2ScatterResult Crowded(int used)
        {
            var full = Spyro2LevelData.Parse(level, Entry(Ground().ToList(), [.. objects,
                .. Enumerable.Repeat(new Obj(540, new(1000, 1800, 300)), used - objects.Count)], Start));
            return Spyro2Scatter.Arrange(level, data, full, newEdits, many, null, places);
        }
        var atLimit = Crowded(252);
        bool TakesOver(Spyro2ScatterResult r)
        {
            var e = new Spyro2LevelEdits { Level = level.Index, LevelName = level.Name }; r.ApplyTo(e);
            return r.Brought.Count > 0 && r.Brought.All(b => b.Replaces is >= 0 and < 255) && r.Brought.Select(b => b.Replaces).Distinct().Count() == r.Brought.Count
                && e.FromSpyro1!.Objects.All(o => o.InPlace == true && e.Find(o.Replaces!.Value) is { Removed: true });
        }
        Check(atLimit.Gems == 127 && TakesOver(atLimit), "252 records and three reserved orbs: imports take over the numbers of the treasure they stand in for");
        var close = Crowded(244);
        Check(close.Gems == 127 && TakesOver(close) && groupsWhole(close) && close.Brought.Count == atLimit.Brought.Count, "as many in a level with a few numbers left, group by group");
        Check(close.Brought.SequenceEqual(Crowded(244).Brought), "the same crowded level has the same imported groups");
        newEdits.NewGround.CheckCompletion = false;
        Check(Crowded(252).Brought.Count > 0, "a free arrangement without task conversions reserves no orb rows");
        var both = Arrange(new() { Seed = 5, Spyro1 = offer, Spyro1Share = 0.5 });
        var creatures = both.Brought.Where(b => b.Replaces is null).ToList();
        var treasure = both.Brought.Where(b => b.Replaces is not null).ToList();
        Check(creatures.Count(b => Spyro2Spyro1Catalog.Find(b.Spyro1Class)!.Role == Spyro2Spyro1Role.Enemy) >= 1 && creatures.Count(b => Spyro2Spyro1Catalog.Find(b.Spyro1Class)!.Role == Spyro2Spyro1Role.Fodder) >= 2,
            $"Spyro the Dragon's enemies and animals join the level's own ({string.Join(", ", creatures.Select(b => $"0x{b.Spyro1Class:X3}"))})");
        Check(creatures.All(b => b.Spyro1Class != 0x0EC), "a kind the level can't take is never brought");
        Check(treasure.Count > 0 && treasure.All(b => b.GemValue is 1 or 2 or 5 or 10 or 25), $"a share of the treasure groups are Spyro the Dragon's ({treasure.Count} gems and chests)");
        var replaced = treasure.Select(b => b.Replaces!.Value).ToHashSet();
        Check(replaced.All(i => !both.Placed.Any(p => p.Index == i)), "the level's own gems they stand in for are not placed");
        Check(treasure.All(b => alone.Placed.First(p => p.Index == b.Replaces).GemValue == b.GemValue || both.Gems == 127), "each holds the gems of the one it stands in for");
        int gemsBrought = treasure.Sum(b => b.GemValue!.Value);
        Check(both.Gems == 127, $"the level still adds up to 127 ({both.Gems}; {gemsBrought} of it in Spyro the Dragon's)");
        Check(treasure.All(b => Spyro2Spyro1Catalog.Find(b.Spyro1Class)!.Role is Spyro2Spyro1Role.Gem or Spyro2Spyro1Role.Basket or Spyro2Spyro1Role.Vase or Spyro2Spyro1Role.StrongChest)
            && treasure.Where(b => Spyro2Spyro1Catalog.Find(b.Spyro1Class)!.Role == Spyro2Spyro1Role.Gem).All(b => Spyro2Spyro1Catalog.GemValue(b.Spyro1Class) == b.GemValue),
            "gems are Spyro the Dragon's gems of their own colour, holders its baskets and chests");
        var whole = groupsWhole(both);
        Check(whole, "a group's treasure is all one game's");
        var floor = new Spyro2ScatterFloor(Ground().Select(t => (t.A, t.B, t.C, G(t))));
        var survey = floor.Survey(data.Start, data.Objects.Where(o => o.Gems > 0).Select(o => o.Position));
        foreach (var b in creatures)
            Check(floor.Under(b.Position, 2, 70) is { } u && floor.IsPlain(u) && survey.Reached(u), $"Spyro the Dragon's 0x{b.Spyro1Class:X3} stands on floor Spyro reaches ({b.Position})");
        Check(both.Words.Any(w => w.StartsWith("From Spyro the Dragon", StringComparison.Ordinal) && w.Contains("still adds up to 127")), "the words say what came from Spyro the Dragon and that the gems add up");
        // All the chests the level can take, and a locked chest only with its key.
        List<Spyro2Spyro1Choice> chests = [.. offer, C(0x138, 200, "stonehill"), C(0x0AE, 200, "stonehill"), C(0x0AD, 0, "stonehill")];
        int pairs = 0, wrong = 0; HashSet<int> seen = [];
        for (int seed = 1; seed <= 24; seed++)
        {
            var mix = Arrange(new() { Seed = seed, Spyro1 = chests, Spyro1Share = 1, Spyro1Enemies = false, Spyro1Fodder = false });
            var lockedChest = mix.Brought.Where(b => b.Spyro1Class == ChestGuard.LockedChest).ToList(); var key = mix.Brought.Where(b => b.Spyro1Class == ChestGuard.ChestKey).ToList();
            foreach (var b in mix.Brought) seen.Add(b.Spyro1Class);
            pairs += lockedChest.Count;
            if (mix.Gems != 127 || lockedChest.Count != key.Count || lockedChest.Count > 1) wrong++;
            // Taken out for the next arrangement, the chest gives back its own gems and the key the gem's, each once.
            var remade = new Spyro2Edits().For(level);
            mix.ApplyTo(remade); Spyro2Scatter.TakeOutBrought(remade);
            if (Spyro2LevelWriter.Apply(level, entry, remade, null).Gems != 127) wrong++;
            if (lockedChest.Count == 1 && key.Count == 1)
            {
                float dx = lockedChest[0].Position.X - key[0].Position.X, dy = lockedChest[0].Position.Y - key[0].Position.Y;
                if (dx * dx + dy * dy < ChestGuard.KeyAway * ChestGuard.KeyAway || key[0].GemValue != null || objects[key[0].Replaces!.Value].Class != 1) wrong++;
            }
            var plain = Arrange(new() { Seed = seed, Spyro1 = chests, Spyro1Share = 1, Spyro1Enemies = false, Spyro1Fodder = false, Spyro1WideHolders = false });
            if (plain.Gems != 127 || plain.Brought.Any(b => b.Spyro1Class is 0x138 or 0x0AE or 0x0AD)) wrong++;
        }
        Check(wrong == 0 && pairs > 0, $"a locked chest and its key come together, far apart, and the level still adds up ({pairs} of 24 levels, {wrong} wrong)");
        // The key stands only where Spyro walks from his start and back, not on an island with treasure that takes more than that
        // (a gate paid with gems, an ability learnt later).
        List<Obj> ledge = [new(3, Start), .. Enumerable.Range(0, 6).Select(k => new Obj(200, new(1200 + 60 * k, 300, 300), 1)), .. Enumerable.Range(0, 24).Select(k => new Obj(1, new(k % 2 == 0 ? 300 + 60 * k : 6300 + 60 * k, 1300, 300), 1))];
        List<Tri> island = [.. Ground(), .. Floor(6200, 200, 8200, 2200, 300)];
        var ledgeData = Spyro2LevelData.Parse(level, Entry(island, ledge, Start));
        var islandPlaces = Spyro2ScatterPlaces.Of(level, Entry(island, ledge, Start));
        Spyro2ScatterResult Ledge(int seed) => Spyro2Scatter.Arrange(level, ledgeData, ledgeData, null, new() { Seed = seed, Spyro1 = chests, Spyro1Share = 1, Spyro1Enemies = false, Spyro1Fodder = false }, null, islandPlaces);
        var ways = Spyro2ScatterFloor.From(ledgeData).Walk(Start, requireReturn: true);
        int keys = 0, away = 0;
        for (int seed = 1; seed <= 60; seed++)
            foreach (var b in Ledge(seed).Brought.Where(b => b.Spyro1Class == ChestGuard.ChestKey))
            {
                keys++;
                if (Spyro2ScatterFloor.From(ledgeData).Under(b.Position, 24, 96) is not { } at || !ways.ContainsKey(at)) away++;
            }
        Check(away == 0 && keys > 5, $"a chest key stands only where Spyro walks from his start and back ({keys} keys, {away} elsewhere)");
        // The finished level's route check asks for the key too, or the chest's gems would count behind a lock nobody opens.
        var bare = Spyro2LevelData.Parse(level, Entry(island, [new(3, Start)], Start));
        string Route(Vector3f chestKey)
        {
            var e = new Spyro2Edits().For(level);
            e.NewGround = new Spyro2NewGround { Level = level.Index, Name = "made-up", Sectors = [1], CheckCompletion = true };
            e.FromSpyro1 = new();
            e.FromSpyro1.Add(ChestGuard.LockedChest, "stonehill", new(1200, 300, 300), 0, 10); e.FromSpyro1.Add(ChestGuard.ChestKey, "stonehill", chestKey, 0);
            try { Spyro2Rewards.CheckRoute(level, e, bare); return ""; } catch (InvalidDataException x) { return x.Message; }
        }
        Check(Route(new(6600, 1300, 300)).Contains("no return route to chest key") && !Route(new(600, 1300, 300)).Contains("no return route"), "a locked chest whose key is out of reach stops the finished level");
        Check(new[] { 0x0C2, 0x0C3, 0x186, 0x138 }.All(seen.Contains), $"every kind of chest the level can take is used ({string.Join(", ", seen.Select(c => $"0x{c:X3}"))})");
        var again = Arrange(new() { Seed = 5, Spyro1 = offer, Spyro1Share = 0.5 });
        Check(again.Brought.SequenceEqual(both.Brought) && again.Placed.SequenceEqual(both.Placed), "the same seed brings the same");
        // The edits: Spyro the Dragon's objects marked as Random objects', the own ones they stand in for taken out.
        var edits = new Spyro2Edits().For(level);
        both.ApplyTo(edits);
        Check(edits.FromSpyro1 is { } mine && mine.Objects.Count == both.Brought.Count && mine.Objects.All(o => o.Random == true)
            && mine.Objects.Count(o => o.Replaces != null) == treasure.Count, "the edits hold Spyro the Dragon's objects, marked as Random objects'");
        Check(replaced.All(i => edits.Find(i) is { Removed: true }), "the own gems and holders they stand in for are taken out");
        var written = Spyro2LevelWriter.Apply(level, entry, edits, null);
        int own = written.Gems, theirs = edits.FromSpyro1!.Objects.Sum(Spyro2Spyro1Catalog.Gems);
        Check(own + theirs == 127, $"written: the level's own {own} and Spyro the Dragon's {theirs} make 127");
        var json = Spyro2Edits.FromJson(new Spyro2Edits { Levels = [edits] }.ToJson()).Levels[0];
        Check(json.FromSpyro1!.Objects.Count(o => o.Random == true) == both.Brought.Count && json.FromSpyro1.Objects.Count(o => o.Replaces != null) == treasure.Count, "the edits file keeps them");
        // A user's own object from Spyro the Dragon stays when Random objects takes its own out again.
        edits.FromSpyro1!.Add(0x0DE, "artisans", new(600, 600, 300), 0);
        Spyro2Scatter.TakeOutBrought(edits);
        Check(edits.FromSpyro1 is { } left && left.Objects.Count == 1 && left.Objects[0].Class == 0x0DE && left.Objects[0].Random is null, "the next arrangement takes out only what Random objects brought");
        Check(replaced.All(i => edits.Find(i) is not { Removed: true }), "and puts the level's own gems back");
        Check(Spyro2LevelWriter.Apply(level, entry, edits, null).Gems == 127, "so the level adds up to 127 on its own again");
    }

    private static bool groupsWhole(Spyro2ScatterResult r)
    {
        var groups = r.Placed.Where(p => p.Role is Spyro2ScatterRole.Gem or Spyro2ScatterRole.Holder).Select(p => p.Group).ToHashSet();
        return r.Brought.Where(b => b.Replaces != null).All(b => !groups.Contains(b.Group));
    }

    private static float Dist(Vector3f a, Vector3f b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y) + (a.Z - b.Z) * (a.Z - b.Z));
}
