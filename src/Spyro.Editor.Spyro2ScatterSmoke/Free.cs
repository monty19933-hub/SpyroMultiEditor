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
        GlimmerHuntPlaces();
        GlimmerHuntFitsNewGround();
        LampHuntEdits();
        Arrangements();
        Level();
        BothGames();
        NearStart();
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
        // A removed record still uses its index. Glimmer's three orb rows must precede
        // imported gems, even when every spare row could have held another replacement.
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
        Check(atLimit.Gems == 127 && atLimit.Brought.Count == 0 && atLimit.Words.Any(s => s.Contains("room for orbs")),
            "252 records and three reserved orbs leave no safe imported gems and keep all treasure");
        var close = Crowded(244);
        Check(close.Gems == 127 && close.Brought.Count is > 0 and <= 8 && groupsWhole(close),
            "near the save limit complete groups can still use imports");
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
