using System.Buffers.Binary;
using Spyro.Editor.Core.Logic;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>"Everything new" (Year of the Dragon) without a disc: the plan for a level's tasks (eggs to pick up, thieves and
/// ground-gate Moneybags left out, a homeworld doorway that stops waiting for the old ground), the eggs written as the game's
/// own placed eggs, the Insomniac-style places, the homeworld groups kept whole and the chase's run, and the checker on an
/// all-new game (every boss, 100%, the Super Bonus Round).</summary>
static class AllNewFree
{
    static int checks;
    static void Check(bool ok, string what) { if (!ok) throw new InvalidOperationException("check failed: " + what); checks++; }
    static bool Refused(Action a, string words)
    {
        try { a(); return false; }
        catch (InvalidDataException e)
        {
            if (!e.Message.Contains(words, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException($"refused with other words: {e.Message} (wanted: {words})");
            return true;
        }
    }
    static YearOfTheDragonLevel L(int i) => YearOfTheDragonLevels.All[i];
    static int I32(byte[] b, int at) => BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(at));

    public static int Run()
    {
        Egg();
        Plans();
        OldThings();
        Writer();
        Places();
        DoorPeople();
        Groups();
        Chase();
        Logic();
        Options();
        Console.WriteLine($"YOTD_ALLNEW_FREE_OK checks={checks}");
        return 0;
    }

    /// <summary>What only the old ground gave a reason is put away, by its kind; what holds gems, people and plain scenery stay.</summary>
    static void OldThings()
    {
        static YotdAreaObject O(int i, int cls, int gems = 255, float z = 500) => new(i, cls, new(1000, 1000, z), 0, 0, gems);
        YotdAreaObject[] all = [O(0, 0x07B), O(1, 0x15A), O(2, 0x283), O(3, 0x162), O(4, 0x0FC), O(5, 0x048), O(6, 0x02D, 1), O(7, 0x0D0, 10), O(8, 0x037, 5), O(9, 0x210, 255, -4000), O(10, 0x001, 1), O(11, 0x084)];
        var gone = YearOfTheDragonOldThings.On(L(2), all);
        Check(gone.Select(g => g.Index).SequenceEqual([0, 1, 2, 3]), "old things: a wall's button, a gate, a task's cannon and seaweed are put away: " + string.Join(",", gone.Select(g => g.Index)));
        Check(gone.Select(g => g.Why).Distinct().Count() == 4, "old things: each with its own reason");
        Check(YearOfTheDragonOldThings.Why(O(8, 0x037, 5)) == null && YearOfTheDragonOldThings.Why(O(8, 0x037)) != null, "old things: whatever holds gems stays, they are part of the level's total");
        Check(YearOfTheDragonOldThings.On(L(0), all).Count == 0, "old things: a homeworld's machines and doorways move whole");
        // What takes hold of Spyro (a cannon and its seat, a current, a stretch that holds him, a whirlwind) goes in every level
        // and homeworld; a ride that only something else starts stays.
        YotdAreaObject[] holds = [O(0, 0x043), O(1, 0x3F5), O(2, 0x3FA), O(3, 0x3E5), O(4, 0x3FF), O(5, 0x3F4), O(6, 0x07B)];
        Check(YearOfTheDragonOldThings.On(L(19), holds).Select(g => g.Index).SequenceEqual([0, 1, 2, 3, 4, 6]), "old things: what takes hold of Spyro is put away");
        Check(YearOfTheDragonOldThings.On(L(0), holds).Select(g => g.Index).SequenceEqual([0, 1, 2, 3, 4]), "old things: in a homeworld what takes hold of Spyro goes too, and only that");
        IReadOnlySet<int>[] kinds = [YearOfTheDragonOldThings.Hung, YearOfTheDragonOldThings.Shut, YearOfTheDragonOldThings.Worked, YearOfTheDragonOldThings.Wet, YearOfTheDragonOldThings.TakesHold];
        Check(kinds.Sum(k => k.Count) == kinds.SelectMany(k => k).Distinct().Count(), "old things: no kind has two reasons");
        Check(kinds.SelectMany(k => k).All(c => YearOfTheDragonClasses.Find(c).Kind is not ("gem" or "container" or "egg" or "character")), "old things: never a gem, a gem holder, an egg or a person");
    }

    /// <summary>An object file (the shape WriteFree.Logic makes) whose objects carry the own-data words given.</summary>
    static byte[] Logic(IReadOnlyList<(int Class, Vector3f At, int[] Own)> objects)
    {
        byte[] logic = WriteFree.Logic(new(1000, 1000, 400), 0, [.. objects.Select(o => (o.Class, o.At, 0, false))]);
        var file = YearOfTheDragonLogicFile.Parse(logic, "Test");
        var (objectsAt, _) = file.Block(YearOfTheDragonLogicFile.ObjectBlock);
        for (int i = 0; i < objects.Count; i++)
        {
            int own = I32(logic, objectsAt + 8 + i * YotdAreaObject.RecordBytes);
            for (int k = 0; k < Math.Min(6, objects[i].Own.Length); k++) BinaryPrimitives.WriteInt32LittleEndian(logic.AsSpan(own + 4 * k), objects[i].Own[k]);
        }
        return logic;
    }

    static List<YotdAreaObject> Objects(IReadOnlyList<(int Class, Vector3f At, int[] Own)> objects) =>
        [.. objects.Select((o, i) => new YotdAreaObject(i, o.Class, o.At, 0, 0, 0))];

    /// <summary>The egg's own data and the map's egg ids.</summary>
    static void Egg()
    {
        var own = YearOfTheDragonEverythingNew.EggOwnData(3);
        Check(own.Length == 24 && I32(own, 0) == 3 && I32(own, 4) == -1 && I32(own, 8) == 0 && I32(own, 20) == 0, "an egg's own data: [its number, -1, 0, 0, 0, 0] (as every placed egg in the game)");
        Check(YearOfTheDragonEverythingNew.EggOf("seashellshore.egg0", "seashellshore") == 0 && YearOfTheDragonEverythingNew.EggOf("crystalislands.egg5", "crystalislands") == 5
            && YearOfTheDragonEverythingNew.EggOf("midnightmountain.moneybagschase", "midnightmountain") == null && YearOfTheDragonEverythingNew.EggOf("sunnyvilla.egg0", "seashellshore") == null,
            "an egg's number from the map's id; the chase is no numbered egg");
        Check(Throws(() => YearOfTheDragonEverythingNew.EggOwnData(9)), "eggs are numbered 0-7");
        Check(YearOfTheDragonRandomGameLogic.RequiredGoals.Contains("hundred") && YearOfTheDragonRandomGameLogic.RequiredGoals.Contains("bonus") && YearOfTheDragonRandomGameLogic.RequiredGoals.Contains("ending"),
            "the checker asks for every boss, the Super Bonus Round and 100%");
    }

    static bool Throws(Action a) { try { a(); return false; } catch (ArgumentException) { return true; } }

    /// <summary>What a level's tasks become.</summary>
    static void Plans()
    {
        var map = LogicMap.Load("yotd");
        // Crystal Islands: the crystal tower (Moneybags' bridge, row 11) and the flying thief become eggs; its two own eggs (3, 4) lie.
        (int, Vector3f, int[])[] ci = [(0x084, new(2000, 2000, 400), [3, -1]), (0x084, new(2100, 2000, 400), [4, -1]), (0x0C6, new(2200, 2000, 400), [0x078B00 | 0x03, 0x5A0100]),
            (0x0C6, new(2300, 2000, 400), [0x0384 << 0, 0]), (0x001, new(2400, 2000, 400), [0])];
        var plan = YearOfTheDragonEverythingNew.Plan(L(28), Logic(ci), Objects(ci), map);
        Check(plan.Eggs.Select(e => e.Egg).Order().SequenceEqual([0, 5]) && plan.Lying.SequenceEqual([3, 4]), $"Crystal Islands: eggs 0 and 5 to pick up, 3 and 4 its own ({string.Join(",", plan.Eggs.Select(e => e.Egg))})");
        Check(plan.Eggs.First(e => e.Egg == 0).Name == "Reach the crystal tower" && plan.Eggs.First(e => e.Egg == 0).Why.Contains("bridge"), "each egg says the game's name and why");
        Check(plan.TakenOut.Count == 1 && plan.TakenOut[0].Index == 2 && plan.OpenedRows.SequenceEqual([11]) && plan.TakenOut[0].Why.Contains("1,000 gems"),
            "Moneybags selling the bridge (row 11) is left out; Moneybags selling no ground piece stays");
        Check(plan.Words.Count == 3 && plan.Words.Any(w => w.Contains("Moneybags is left out")), "the plan in words");
        // Sunny Villa: the mayor's errand works on a new ground: no egg to pick up.
        (int, Vector3f, int[])[] sv = [(0x084, new(2000, 2000, 400), [4, -1]), (0x084, new(2100, 2000, 400), [5, -1])];
        Check(YearOfTheDragonEverythingNew.Plan(L(1), Logic(sv), Objects(sv), map).Eggs.Count == 0, "Sunny Villa: the mayor's task stays a task (played on a new ground)");
        // Bamboo Terrace: the pandas' path becomes an egg; the thief (0x246) is left out, his egg (5) lies.
        (int, Vector3f, int[])[] bt = [(0x084, new(2000, 2000, 400), [5, -1]), (0x084, new(2100, 2000, 400), [3, -1]), (0x084, new(2200, 2000, 400), [4, -1]), (0x246, new(2000, 2000, 400), [0])];
        var btPlan = YearOfTheDragonEverythingNew.Plan(L(13), Logic(bt), Objects(bt), map);
        Check(btPlan.Eggs.Select(e => e.Egg).SequenceEqual([0]) && btPlan.TakenOut.Single().Index == 3 && btPlan.TakenOut[0].What == "the egg thief" && btPlan.OpenedRows.Count == 0,
            "Bamboo Terrace: the pandas' egg to pick up, the thief left out (his egg lies on the ground)");
        var keptThief = YearOfTheDragonEverythingNew.Plan(L(13), Logic(bt), Objects(bt), map, new HashSet<int> { 3 });
        Check(keptThief.Eggs.Select(e => e.Egg).SequenceEqual([0]) && keptThief.TakenOut.Count == 0
            && keptThief.Lying.Count(e => e == 5) == 1, "the generated course keeps the native thief and its single carried egg");
        // Sheila's Alp: no egg of its own: all three goats' eggs to pick up.
        Check(YearOfTheDragonEverythingNew.Plan(L(6), Logic([(0x001, new(2000, 2000, 400), [0])]), Objects([(0x001, new(2000, 2000, 400), [0])]), map).Eggs.Select(e => e.Egg).SequenceEqual([0, 1, 2]),
            "Sheila's Alp: the three goats' eggs to pick up (the game runs eggs in every level)");
        // Midday Garden: Enchanted Towers' doorway (marker own [22, 0, 0, 21, 0]) stops waiting for the doodad.
        (int, Vector3f, int[])[] mg = [(YearOfTheDragonTerrainCompiler.DoorwayMarker, new(3000, 3000, 600), [22, 0, 0, 21, 0]), (YearOfTheDragonTerrainCompiler.DoorwayMarker, new(4000, 3000, 600), [26, 0, 0, 17, 4]),
            (0x084, new(2000, 2000, 400), [0, -1]), (0x084, new(2000, 2100, 400), [1, -1]), (0x084, new(2000, 2200, 400), [2, -1]), (0x084, new(2000, 2300, 400), [4, -1]), (0x207, new(2000, 2200, 400), [0, 2])];
        var mgPlan = YearOfTheDragonEverythingNew.Plan(L(9), Logic(mg), Objects(mg), map);
        Check(mgPlan.OwnWords.Count == 1 && mgPlan.OwnWords[0] == (0, YearOfTheDragonEverythingNew.MarkerFlagWord, -1), "Enchanted Towers' doorway marker: its door flag cleared (it opens on its eggs)");
        Check(mgPlan.Eggs.Select(e => e.Egg).SequenceEqual([3]) && mgPlan.TakenOut.Single().Index == 6, "Midday Garden: the flowerpots' egg to pick up, the thief left out, Sgt. Byrd's doorway (a friend's) kept as it is");
        Check(YearOfTheDragonEverythingNew.Plan(L(18), Logic(sv), Objects(sv), map) is { Eggs.Count: 0, TakenOut.Count: 0, OwnWords.Count: 0 }, "Evening Lake: every egg of its own lies on the ground already: nothing to do");
    }

    /// <summary>The eggs to pick up and the own-data words written by the level writer.</summary>
    static void Writer()
    {
        var level = L(1);
        byte[] entry = WriteFree.Level(level, 2);
        var area = new YearOfTheDragonArea(level, 0);
        int count = YearOfTheDragonAreaData.Parse(area, entry).Objects.Count;
        var edits = new YotdAreaEdits { Level = 1, Area = 0, NewGround = new YotdNewGround { Level = 1, TaskEggs = [[2, 1500 * 16, 2500 * 16, 360 * 16, 77], [3, 1600 * 16, 2500 * 16, 360 * 16, 12]], OwnWords = [[1, 2, 1234]] } };
        var written = YearOfTheDragonLevelWriter.Apply(level, entry, [edits], null);
        var back = YearOfTheDragonAreaData.Parse(area, written.Entry);
        Check(back.Objects.Count == count + 2, $"two eggs added after the area's objects ({count} -> {back.Objects.Count})");
        var eggs = back.Objects.Skip(count).ToList();
        Check(eggs.All(e => e.Class == YearOfTheDragonEverythingNew.EggClass) && eggs[0].Position == new Vector3f(1500, 2500, 360) && eggs[0].Heading == 77, "each a placed egg at its place and heading");
        var subs = YearOfTheDragonAreaData.Subfiles(written.Entry, level.Name);
        byte[] logic = written.Entry.AsSpan(subs[3].Offset, subs[3].Size).ToArray();
        var own = YearOfTheDragonEverythingNew.OwnWords(logic, level.Name, 2);
        Check(own[count][0] == 2 && own[count][1] == -1 && own[count + 1][0] == 3, "their own data names the egg (2, 3) as the game's own placed eggs do");
        Check(YearOfTheDragonEverythingNew.OwnWords(logic, level.Name, 3)[1][2] == 1234, "a new ground's own-data word written (object 1, word 2)");
        Check(written.Gems == written.ReleaseGems, "eggs carry no gems: the level's gems still add up");
        // The synthetic level's own egg (object 5) is egg 0: a second egg 0 is refused.
        var twice = new YotdAreaEdits { Level = 1, Area = 0, NewGround = new YotdNewGround { Level = 1, TaskEggs = [[0, 1500 * 16, 2500 * 16, 360 * 16, 0]] } };
        Check(Refused(() => YearOfTheDragonLevelWriter.Apply(level, entry, [twice], null), "egg 0 twice"), "refused: an egg the level already places");
        var bad = new YotdAreaEdits { Level = 1, Area = 0, NewGround = new YotdNewGround { Level = 1, OwnWords = [[1, 99, 5]] } };
        Check(Refused(() => YearOfTheDragonLevelWriter.Apply(level, entry, [bad], null), "no data word"), "refused: a word past an object's own data");
        // A ground without eggs writes the level as before.
        var plain = YearOfTheDragonLevelWriter.Apply(level, entry, [new YotdAreaEdits { Level = 1, Area = 0, NewGround = new YotdNewGround { Level = 1 } }], null);
        Check(YearOfTheDragonAreaData.Parse(area, plain.Entry).Objects.Count == count, "no eggs to pick up: no objects added");
    }

    /// <summary>A floor: a main way along x and a side way up y from its middle.</summary>
    static Spyro2ScatterFloor Floor(bool narrowAlcove = false)
    {
        List<(Vector3f, Vector3f, Vector3f, Spyro2ScatterFloor.Ground)> t = [];
        void Rect(float x0, float y0, float x1, float y1, float z)
        {
            t.Add((new(x0, y0, z), new(x1, y0, z), new(x1, y1, z), Spyro2ScatterFloor.Ground.Plain));
            t.Add((new(x0, y0, z), new(x1, y1, z), new(x0, y1, z), Spyro2ScatterFloor.Ground.Plain));
        }
        Rect(1000, 1000, 5000, 1300, 400);
        Rect(2850, 1300, 3150, 3000, 400);
        if (narrowAlcove) Rect(2976, 3000, 3024, 4300, 400);
        return new Spyro2ScatterFloor(t);
    }

    /// <summary>Insomniac-style places: reached, at the end of the side way, far from other eggs, never on another object.</summary>
    static void Places()
    {
        var floor = Floor();
        var start = new Vector3f(1100, 1150, 400);
        List<string> notes = [];
        var placed = new List<YotdPlacement> { new(1, 0x084, "egg", new(4900, 1150, 400), 0, true), new(2, 0x0FD, "enemy", new(3000, 2900, 400), 0, true) };
        var eggs = YearOfTheDragonNewGroundObjects.PlaceTaskEggs(floor, start, [0], placed, [], 7, "Test", notes);
        Check(eggs.Count == 1 && eggs[0].Egg == 0, "one egg placed");
        var at = eggs[0].At;
        Check(at.Y > 2400 && MathF.Abs(at.X - 3000) < 200, $"at the end of the side way, off the main way ({at.X:0},{at.Y:0})");
        var returnable = floor.Survey(start, requireReturn: true);
        var treasure = Enumerable.Range(0, 30).Select(i => new YotdAreaObject(i, 1,
            new(1300 + i * 114, 1150, 400), 0, 0, (byte)(i < 20 ? 1 : 5))).ToList();
        var tip = new Vector3f(3000, 2912, 400);
        var sites = new Spyro.Editor.Core.Editing.DesignSpot[] {
            new("top", new(4840, 1150, 400), default, 1),
            new("end", tip, default, 2),
            new("end", tip with { Z = 650 }, default, 3) };
        var stops = returnable.Detours(sites, _ => true, true).ToArray();
        Check(stops.Length == 2 && floor.Point(stops[0]).Y > 2800, "a real branch takes priority over a lookout and a floor on the wrong storey");
        Check(returnable.ApproachGem(stops[0], 144) is { } cue && cue.Y < 2800 &&
            returnable.ClearWalk(cue, floor.Point(stops[0])), "the cue leads up the branch on continuous floor");
        List<YotdPlacement> Scatter(int seed) => YearOfTheDragonNewGroundObjects.Place(treasure, floor, start, 0,
            seed, "Fork", [], landmarks: sites, survey: returnable, sourceStart: start);
        for (int seed = 1; seed <= 12; seed++)
        {
            var given = Scatter(seed);
            Check(given.SequenceEqual(Scatter(seed)) && given.Select(p => p.Index).Order().SequenceEqual(Enumerable.Range(0, treasure.Count)),
                "repeated branch placements keep every original gem exactly once");
            Check(given.Count(p => p.Position.Y > 2680) >= 2 && given.All(p => returnable.Reached(floor.Under(p.Position, 4, 4)!.Value)),
                "both gems are on the last stretch of the branch and every placement has a way back");
            Check(given.Count(p => Math.Pow(p.Position.X - start.X, 2) + Math.Pow(p.Position.Y - start.Y, 2) < 960 * 960)
                is >= 1 and <= 7, "the opening has a cue and leaves later groups a share of the treasure");
        }
        bool FacesWalk(Vector3f p, int heading)
        {
            var angle = heading * Math.Tau / 256;
            int arrival = Spyro2Scatter.Facing(p, returnable.Arrival(p));
            var near = new Vector3f(p.X + 64 * (float)Math.Cos(angle), p.Y + 64 * (float)Math.Sin(angle), p.Z);
            return Math.Abs(((arrival - heading + 128) & 255) - 128) < 32 && returnable.ClearWalk(near, p);
        }
        Check(FacesWalk(at, eggs[0].Heading), "the task egg accepts the approach along the side path");
        var native = YearOfTheDragonNewGroundObjects.Place([new(0, 0x84, default, 0, 0, 0)], floor, start, 0, 37, "Test", []).Single();
        Check(FacesWalk(native.Position, native.Heading), "the native egg faces its incoming walk on generated ground");
        // The test walk reaches the middle of this small island but no side
        // has room for a standing approach to the egg.
        var islet = new Spyro2ScatterFloor([
            (new(0, 0, 0), new(32, 0, 0), new(32, 32, 0), Spyro2ScatterFloor.Ground.Plain),
            (new(0, 0, 0), new(32, 32, 0), new(0, 32, 0), Spyro2ScatterFloor.Ground.Plain)]);
        var centre = new Vector3f(16, 16, 0);
        Check(YearOfTheDragonNewGroundObjects.EggHeading(islet.Survey(centre, requireReturn: true), centre) == null,
            "no pickup direction points out over the edge of an isolated perch");
        Check(MathF.Abs(at.Z - 400) < 1 && floor.Under(at) is { } spot && returnable.Reached(spot)
            && notes.Count == 1 && notes[0].Contains("1 by a creature"),
            "the guarded egg stands on floor with a route back to the start");
        var again = YearOfTheDragonNewGroundObjects.PlaceTaskEggs(floor, start, [0], placed, [], 7, "Test", []);
        Check(again[0].At == at && again[0].Heading == eggs[0].Heading, "the same seed, the same place");
        var two = YearOfTheDragonNewGroundObjects.PlaceTaskEggs(floor, start, [0, 5], placed, [], 7, "Test", []);
        Check(MathF.Sqrt((two[0].At.X - two[1].At.X) * (two[0].At.X - two[1].At.X) + (two[0].At.Y - two[1].At.Y) * (two[0].At.Y - two[1].At.Y)) >= YearOfTheDragonNewGroundObjects.TaskEggApart / 2 - 1,
            "two eggs stand apart");
        var survey = floor.Survey(start);
        Check(two.All(e => floor.Under(e.At with { Z = e.At.Z + 24 }, 24, 48) is { } c && survey.Reached(c)), "every egg on floor Spyro reaches from his start");
        Check(two.All(e => placed.All(p => MathF.Abs(p.Position.X - e.At.X) + MathF.Abs(p.Position.Y - e.At.Y) >= YearOfTheDragonNewGroundObjects.TaskEggClear)), "never on another object's place");
        var alcove = Floor(narrowAlcove: true);
        var hatch = YearOfTheDragonNewGroundObjects.PlaceTaskEggs(alcove, start, [0], placed, [], 7, "Test", []).Single().At;
        Check(alcove.Under(hatch, 24, 48) is { } site && alcove.Openness(site, 3) == 3 && hatch.Y < 3000,
            "an egg has room for the hatch camera even when the walk reaches a narrow alcove");
        var crowded = survey.Order.Select((c, i) => new YotdPlacement(i, 1, "gem", floor.Point(c), 0, true)).ToList();
        Check(Refused(() => YearOfTheDragonNewGroundObjects.PlaceTaskEggs(floor, start, [0], crowded, [], 7, "Test", []),
            "clear of the other objects"), "a packed floor refuses the egg instead of placing it inside another object");
    }

    /// <summary>A gate attendant's old doorway offset may now land beyond the edge of its platform.</summary>
    static void DoorPeople()
    {
        var floor = Floor();
        var start = new Vector3f(2870, 1150, 422);
        int[] door = [2, 3120 * 16, 1660 * 16, 400 * 16, 64, 3120 * 16, 1500 * 16, 400 * 16];
        var attached = new Dictionary<int, int> { [4] = 2, [5] = 2 };
        var standing = (new Vector3f(2992, 2180, 400), 85);
        var places = new Dictionary<int, (Vector3f At, int Heading)> { [4] = (new(3220, 1760, 400), 128), [5] = standing };
        Check(floor.Under(places[4].At, 16, 32) == null, "the old offset is over a drop beside the new doorway");
        YearOfTheDragonSubDoorways.StandAttachedPeople(floor, start, [door], attached, places, "Test");
        var (at, facing) = places[4];
        Check(floor.Under(at, 16, 32) is { } cell && floor.Survey(start, requireReturn: true).Reached(cell)
            && at.Y >= 1580 && MathF.Abs(at.X - 3120) < 200 && facing == 128,
            "the attendant stays at its doorway on reachable floor and keeps its facing");
        Check(places[5] == standing, "an attendant already on the approach keeps its exact placement");
        var beside = new Vector3f(2980, 1680, 422);
        places[4] = (new(3008, 1728, 400), 96);
        YearOfTheDragonSubDoorways.StandAttachedPeople(floor, beside, [door], attached, places, "Test");
        Check(MathF.Abs(places[4].At.Y - beside.Y) > 300 && places[4].Heading == 96,
            "a gate message cannot start before Spyro can move");
        var approach = new Vector3f(256, 944, 422);
        var open = new Spyro2ScatterFloor([
            (new(0,0,400), new(3200,0,400), new(3200,1920,400), Spyro2ScatterFloor.Ground.Plain),
            (new(0,0,400), new(3200,1920,400), new(0,1920,400), Spyro2ScatterFloor.Ground.Plain)]);
        var walk = open.Survey(approach, requireReturn: true);
        // The shared detour planner must respect storeys and direction of travel.
        Spyro.Editor.Core.Editing.DesignSpot[] sites = [
            new("end", new(1680, 944, 400), default, 0), new("nook", new(1720, 944, 400), default, 1),
            new("top", new(2896, 944, 400), default, 2), new("end", new(2288, 944, 800), default, 3),
            new("end", approach, default, 4), new("start", new(2272, 944, 400), default, 5)];
        var detours = walk.Detours(sites, _ => true).Select(open.Point).ToList();
        Check(detours.Count == 2 && detours[0].X > 2800 && detours[1].X is > 1600 and < 1800,
            "distant lookouts first, one reward per bend, no wrong storey or start");
        Check(!walk.Detours(sites, _ => false).Any() && !walk.Detours(null, _ => true).Any(),
            "a reserved area or a missing survey never forces a side reward");
        var clearing = walk.FindFinish([]) ?? throw new InvalidOperationException("No clearing on an open floor");
        Check(clearing == walk.FindFinish([]) && clearing.Gate.X > 1800, "a repeatable late finish");
        Check(walk.ClearWalk(clearing.Gate, clearing.Approach) && walk.ClearWalk(clearing.Speaker, clearing.Guard),
            "the entire last approach to the speaker is clear");
        // Only a diagonal approach fits between the two reserved strips. The
        // shortest route comes from the other side of the clearing.
        static bool Lane(Vector3f p) => p.X is >= 2100 and <= 2700 && p.Y is >= 300 and <= 920
            && Math.Abs(p.X + p.Y - 3056) <= 112;
        var diagonal = walk.FindFinish([], Lane);
        Check(diagonal != null && diagonal.Approach.Y - diagonal.Gate.Y >= 224 &&
            diagonal.Gate.X - diagonal.Approach.X >= 224 &&
            new[] { diagonal.Gate, diagonal.Speaker, diagonal.Guard, diagonal.Approach }.All(Lane) &&
            walk.ClearWalk(diagonal.Gate, diagonal.Approach) && walk.ClearWalk(diagonal.Speaker, diagonal.Guard),
            "the whole finish can turn to face a clear approach between two reserved strips");
        Check(walk.FindFinish([], p => Lane(p) && Math.Abs(p.X + p.Y - 3056) <= 16) == null,
            "the finish still requires room for a speaker beside the route");
        var moved = walk.FindFinish([clearing.Gate]);
        Check(moved != null && moved.Gate != clearing.Gate, "a reserved doorway displaces the whole encounter");
        Check(open.Survey(new(-8000,-8000,422), requireReturn: true).FindFinish([]) == null, "no encounter without a route");
        int[] musicDoor = [1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 3200 * 16, 1500 * 16, 400 * 16, 64 * 16, 256 * 16, 64, 0, 0];
        Check(YearOfTheDragonSubDoorways.NearMusicPause(musicDoor, new(3500, 1500, 400), 96)
            && !YearOfTheDragonSubDoorways.NearMusicPause(musicDoor, new(3200, 1750, 400), 96),
            "a rescue approach allows for the widened, rotated portal music pause box");
        int[] skate = [2, 2707 * 16, 4410 * 16, 400 * 16, 0, 2514 * 16, 4410 * 16, 400 * 16, 768, 1024, 0,
            2594 * 16, 4410 * 16, 400 * 16, 2560, 2560, 0, 4096, 255];
        Check(YearOfTheDragonSubDoorways.InApproach([skate], new(2320, 4592, 400), 128)
            && !YearOfTheDragonSubDoorways.InApproach([skate], new(2320, 4592, 700), 128)
            && !YearOfTheDragonSubDoorways.InApproach([skate], new(3220, 4500, 400), 128),
            "Sunny Villa's skate return and trigger stay clear for an egg approach, independently of another storey");
    }

    /// <summary>A homeworld's pieces kept whole: the vehicle (Sunrise Spring's three pieces at one spot, Midday Garden's
    /// apart) and Midnight Mountain's way to the Sorceress; placed with their offsets on floor.</summary>
    static void Groups()
    {
        List<YotdAreaObject> ss = [new(0, 0x28B, new(4053, 2622, 1328), 235, 0, 0), new(1, 0x204, new(4053, 2622, 1328), 235, 0, 0), new(2, 0x202, new(4053, 2622, 1328), 0, 0, 0),
            new(3, 0x0C6, new(4100, 2500, 1328), 0, 0, 0), new(4, 0x110, new(4100, 2650, 1328), 0, 0, 0), new(5, 0x001, new(4060, 2630, 1340), 0, 0, 5), new(6, YearOfTheDragonTerrainCompiler.DoorwayMarker, new(4000, 2600, 1340), 0, 0, 0)];
        var groups = YearOfTheDragonEverythingNew.Groups(L(0), ss, new HashSet<int> { 6 });
        Check(groups.Count == 1 && groups[0].Kind == "vehicle" && groups[0].Leader == 1, "Sunrise Spring: one group, its vehicle, led by where Spyro boards");
        Check(groups[0].Members.Select(m => m.Index).Order().SequenceEqual([0, 1, 2, 3]), "the vehicle's pieces and the person at it; not Zoe, a gem or a doorway marker");
        Check(YearOfTheDragonEverythingNew.Groups(L(1), ss, new HashSet<int>()).Count == 0, "an ordinary level keeps nothing together");
        List<YotdAreaObject> mm = [new(0, YearOfTheDragonEverythingNew.SorceressGate, new(4990, 6855, 1264), 192, 0, 0), new(1, YearOfTheDragonEverythingNew.SorceressPortal, new(4988, 7649, 1264), 192, 0, 0),
            new(2, YearOfTheDragonEverythingNew.Bianca, new(5189, 6514, 1264), 96, 0, 0), new(3, YearOfTheDragonEverythingNew.Bianca, new(2890, 3619, 815), 100, 0, 0), new(4, 0x204, new(2120, 2609, 647), 48, 0, 0)];
        var mmGroups = YearOfTheDragonEverythingNew.Groups(L(27), mm, new HashSet<int>());
        var portal = mmGroups.Single(g => g.Kind == "portal");
        Check(portal.Leader == 0 && portal.Members.Select(m => m.Index).Order().SequenceEqual([0, 1, 2]), "Midnight Mountain: the gate, the portal and the Bianca beside them (not the other Bianca)");
        // Placed on a wide flat floor: the offsets kept, each on the floor at its height over it.
        List<(Vector3f, Vector3f, Vector3f, Spyro2ScatterFloor.Ground)> t = [(new(1000, 1000, 800), new(9000, 1000, 800), new(9000, 9000, 800), Spyro2ScatterFloor.Ground.Plain), (new(1000, 1000, 800), new(9000, 9000, 800), new(1000, 9000, 800), Spyro2ScatterFloor.Ground.Plain)];
        var floor = new Spyro2ScatterFloor(t);
        var data = Area(mm);
        var start = new Vector3f(1500, 1500, 822);
        var at = YearOfTheDragonEverythingNew.Place(portal, data, floor, floor.Survey(start), start, [new(8000, 8000, 800)], 5);
        Check(at is { Count: 3 }, "the way to the Sorceress finds room on the floor");
        var gate = at![0].At; var door = at[1].At;
        Check(MathF.Abs(door.X - gate.X - (4988 - 4990)) < 1 && MathF.Abs(door.Y - gate.Y - (7649 - 6855)) < 1 && at[0].Heading == 192 && at[2].Heading == 96, "the portal stands where it stood from the gate; headings kept");
        Check(MathF.Abs(gate.Z - (800 + 1264 - 1264)) < 1, "each as high over the new floor as over the old (no old floor: on it)");
        var tiny = new Spyro2ScatterFloor([(new(1000, 1000, 800), new(1400, 1000, 800), new(1400, 1400, 800), Spyro2ScatterFloor.Ground.Plain), (new(1000, 1000, 800), new(1400, 1400, 800), new(1000, 1400, 800), Spyro2ScatterFloor.Ground.Plain)]);
        Check(YearOfTheDragonEverythingNew.Place(portal, data, tiny, tiny.Survey(new(1100, 1100, 822)), new(1100, 1100, 822), [], 5) == null, "no room: null (the homeworld is made again)");
    }

    /// <summary>A stand-in area for the groups' old floors (none: objects stand on their own height).</summary>
    static YearOfTheDragonAreaData Area(IReadOnlyList<YotdAreaObject> objects)
    {
        var level = L(1);
        byte[] entry = WriteFree.Level(level, 2);
        return YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(level, 0), entry) is var d ? d : throw new InvalidOperationException();
    }

    /// <summary>Moneybags' chase laid over the new ground: two runs found by their headers, the first a loop out and back,
    /// the second one way out, every point on the floor, the steps small.</summary>
    static void Chase()
    {
        // A chase with 24 bytes of own data holds no run: nothing written. Then a hand-made file with two runs (ChaseLogic).
        byte[] logic = WriteFree.Logic(new(1000, 1000, 400), 0, [(YearOfTheDragonEverythingNew.ChaseClass, new Vector3f(1100, 1150, 400), 0, false)]);
        var floor = Floor();
        var none = YearOfTheDragonEverythingNew.ChasePath(logic, "Test", 0, new(1100, 1150, 400), floor, floor.Survey(new(1100, 1150, 422)));
        Check(none.Count == 0, "no runs in the chase's data: nothing written");
        byte[] blob = ChaseLogic(out int index, out _);
        var words = YearOfTheDragonEverythingNew.ChasePath(blob, "Test", index, new(1100, 1150, 400), floor, floor.Survey(new(1100, 1150, 422)));
        Check(words.Count == 3 * (8 + 3), $"both runs rewritten: 8 + 3 points, x y z each ({words.Count / 3})");
        var pts = Enumerable.Range(0, 8).Select(k => new Vector3f(words.First(w => w.Word == 8 + 4 * k).Value / 16f, words.First(w => w.Word == 8 + 4 * k + 1).Value / 16f, words.First(w => w.Word == 8 + 4 * k + 2).Value / 16f)).ToList();
        Check(MathF.Abs(pts[0].X - 1100) < 40 && MathF.Abs(pts[0].Y - 1150) < 40, "the run starts where the chase stands");
        Check(pts.All(p => MathF.Abs(p.Z - 400) < 1), "every point on the floor");
        Check(pts[4].X > pts[1].X && MathF.Abs(pts[7].X - pts[1].X) < 40, "out to the far end and back (a loop)");
        Check(words.All(w => w.Word >= 8 && w.Word < 8 + 4 * 8 || w.Word >= 44 && w.Word < 44 + 4 * 3), "only the points' words: the headers and every fourth word kept");
        // An L of floor: Moneybags runs straight from point to point, so every leg turns the corner over the floor (none cuts
        // across the empty inside of the L, where he ran off a ledge in the emulator).
        List<(Vector3f, Vector3f, Vector3f, Spyro2ScatterFloor.Ground)> t = [];
        void Rect(float x0, float y0, float x1, float y1)
        {
            t.Add((new(x0, y0, 400), new(x1, y0, 400), new(x1, y1, 400), Spyro2ScatterFloor.Ground.Plain));
            t.Add((new(x0, y0, 400), new(x1, y1, 400), new(x0, y1, 400), Spyro2ScatterFloor.Ground.Plain));
        }
        Rect(1000, 1000, 1300, 3000); Rect(1000, 2700, 3200, 3000);
        var ell = new Spyro2ScatterFloor(t);
        var turn = YearOfTheDragonEverythingNew.ChasePath(blob, "Test", index, new(1150, 1100, 400), ell, ell.Survey(new(1150, 1100, 422)));
        var legs = Enumerable.Range(0, 8).Select(k => new Vector3f(turn.First(w => w.Word == 8 + 4 * k).Value / 16f, turn.First(w => w.Word == 8 + 4 * k + 1).Value / 16f, 400)).ToList();
        Check(turn.Count == 3 * (8 + 3) && legs.Max(p => p.X) > 1400 && Enumerable.Range(0, 7).All(k => Enumerable.Range(1, 15).All(s =>
            ell.Under(new Vector3f(legs[k].X + (legs[k + 1].X - legs[k].X) * s / 16f, legs[k].Y + (legs[k + 1].Y - legs[k].Y) * s / 16f, 440), 8, 80) != null)),
            "round a corner every leg of the run lies over the floor all the way");
    }

    /// <summary>An object file with one chase record whose own data holds two runs: [4 words], header 1 (word 4: count 8, 0,
    /// 0x10000, offset of word 8), 8 points, header 2 (word 40: count 3, 0, 0x10000, offset of word 44), 3 points.</summary>
    static byte[] ChaseLogic(out int index, out int ownAt)
    {
        index = 0;
        List<byte> b = [];
        void W(int v) { var x = new byte[4]; BinaryPrimitives.WriteInt32LittleEndian(x, v); b.AddRange(x); }
        W(1100 * 16); W(1150 * 16); W(400 * 16); b.AddRange([0, 0, 0, 0]);
        while (b.Count < 0x30) b.Add(0);
        for (int k = 0; k < 12; k++) { W(8); W(0); }
        int recordsAt = b.Count + 8;
        W(8 + 0x58 + YearOfTheDragonLogicFile.SpareRoom); W(1);
        int ownStart = recordsAt + 0x58 + YearOfTheDragonLogicFile.SpareRoom + 4;
        byte[] r = new byte[0x58];
        BinaryPrimitives.WriteInt32LittleEndian(r, ownStart);
        BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(0x0C), 1100 * 16); BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(0x10), 1150 * 16); BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(0x14), 400 * 16);
        BinaryPrimitives.WriteUInt16LittleEndian(r.AsSpan(0x36), YearOfTheDragonEverythingNew.ChaseClass);
        r[0x3B] = 126;
        b.AddRange(r);
        b.AddRange(new byte[YearOfTheDragonLogicFile.SpareRoom]);
        int[] own = new int[56];
        own[4] = 8; own[5] = 0; own[6] = 0x10000; own[7] = ownStart + 4 * 8;
        for (int k = 0; k < 8; k++) { own[8 + 4 * k] = 9999; own[9 + 4 * k] = 9999; own[10 + 4 * k] = 9999; }
        own[40] = 3; own[41] = 0; own[42] = 0x10000; own[43] = ownStart + 4 * 44;
        for (int k = 0; k < 3; k++) { own[44 + 4 * k] = 9999; own[45 + 4 * k] = 9999; own[46 + 4 * k] = 9999; }
        W(4 + 4 * own.Length); foreach (int v in own) W(v);
        W(8); W(0);
        int[] fixups = [recordsAt, ownStart + 4 * 7, ownStart + 4 * 43];
        W(fixups.Length); foreach (int f in fixups) W(f);
        while (b.Count % 0x800 != 0) b.Add(0);
        ownAt = ownStart;
        return [.. b];
    }

    /// <summary>The checker on an all-new game: every level and homeworld with a new ground made "everything new" (its eggs
    /// lying, the gate Moneybags left out, the homeworld groups kept whole) can be finished to every boss, 100% and the Super
    /// Bonus Round; without the chase's run, or with a vehicle not kept whole, it can't.</summary>
    static void Logic()
    {
        var map = LogicMap.Load("yotd");
        YotdEdits Game(Func<YearOfTheDragonLevel, bool> made, Func<YearOfTheDragonLevel, List<string>?> together)
        {
            var edits = new YotdEdits();
            foreach (var level in YearOfTheDragonLevels.All.Where(made))
            {
                string key = YearOfTheDragonSubDoorways.Key(level);
                var eggs = map.Locations.Where(l => l.Region == key + ".main" && l.Kind == "egg").Select(l => YearOfTheDragonEverythingNew.EggOf(l.Id, key)).OfType<int>().ToList();
                var rows = YearOfTheDragonEverythingNew.GroundGates.Where(g => map.Costs.Any(c => c.Id == g.Value && c.Region == key + ".main")).Select(g => g.Key).ToList();
                var area = edits.For(new YearOfTheDragonArea(level, 0));
                area.NewGround = new YotdNewGround
                {
                    Level = level.Index, Sectors = [1], Eggs = eggs, OpenedRows = rows.Count > 0 ? rows : null, Together = together(level),
                    SubDoors = [.. Enumerable.Range(1, YearOfTheDragonAreas.SubAreaCount(level)).Select(a => new[] { a })],
                    OwnWords = level.Index == 9 ? [[160, 3, -1]] : null,
                };
            }
            return edits;
        }
        bool Proven(YearOfTheDragonLevel l) => l.Index is 0 or 9 or 18 or 27;
        List<string>? Kept(YearOfTheDragonLevel l) => l.Index switch { 0 or 9 or 18 => ["vehicle"], 27 => ["portal", "chase"], _ => null };
        // Every level made anew and all four homeworlds (each vehicle kept whole: the balloon, the whirligig, the rocket).
        var all = Game(l => YotdRandomGame.NewGroundLevels.Contains(l.Index) || Proven(l), Kept);
        var verdict = YearOfTheDragonRandomGameLogic.Check(all, 2611, map);
        Check(verdict.Finishable, "an all-new game can be finished: " + verdict.Line);
        Check(verdict.Required.Any(g => g.Id == "hundred") && verdict.Required.Any(g => g.Id == "bonus") && verdict.Required.Any(g => g.Id == "ending"), "100%, the Super Bonus Round and the Sorceress were asked for and met");
        Check(YearOfTheDragonRandomGameLogic.Words(new RandomGameLogicOutcome(verdict, [])).Contains("100% in the Atlas"), "its line names 100%");
        var game = YearOfTheDragonRandomGameLogic.Game(all, 2611, map);
        Check(!game.Map.Costs.Any(c => c.Id is "crystalislands.moneybags.bridge" or "charmedridge.moneybags.steps" or "desertruins.moneybags.tomb" or "cloudspires.moneybags.bellows")
            && game.Map.Costs.Any(c => c.Id == "moltencrater.moneybags.thieves"), "the ground-gate prices are gone with their Moneybags; the others stay");
        Check(game.Map.Locations.First(l => l.Id == "crystalislands.egg0").Needs is LogicAll { Parts.Count: 0 } && game.Map.Locations.First(l => l.Id == "crystalislands.egg5").Needs is LogicAll { Parts.Count: 0 },
            "Crystal Islands' tower and thief eggs lie on the ground (nothing needed)");
        // Without the chase's run: no refund, no 150th egg: the Super Bonus Round can't open.
        var noChase = YearOfTheDragonRandomGameLogic.Check(Game(l => YotdRandomGame.NewGroundLevels.Contains(l.Index) || Proven(l), l => l.Index == 27 ? ["portal"] : Kept(l)), 2611, map);
        Check(!noChase.Finishable && noChase.Problems.Any(p => p.Words.Contains("Super Bonus", StringComparison.OrdinalIgnoreCase) || p.Words.Contains("150", StringComparison.Ordinal) || p.Words.Contains("everything", StringComparison.OrdinalIgnoreCase) || p.Id == "bonus"),
            "without the chase on the new ground the Super Bonus Round is refused: " + noChase.Line);
        // Midday Garden made anew without its whirligig kept whole (a ground made before): refused (the fix loop keeps its own ground).
        var mg = YearOfTheDragonRandomGameLogic.Check(Game(l => l.Index == 9, l => null), 2611, map);
        Check(!mg.Finishable && mg.Offending.Contains("middaygarden"), "Midday Garden's whirligig not kept whole on its new ground: the game is refused, Midday Garden blamed");
        // A level made before "everything new" (no eggs list) judges its tasks one by one, as before.
        var old = new YotdEdits();
        old.For(new YearOfTheDragonArea(L(28), 0)).NewGround = new YotdNewGround { Level = 28, Sectors = [1], SubDoors = [[1], [2]] };
        Check(!YearOfTheDragonRandomGameLogic.Check(old, 1, map).Finishable, "a ground without the eggs list: Crystal Islands' tower still needs its old ground");
        Check(YearOfTheDragonRandomGameLogic.TogetherKind("balloon:sunrisespring>buzzsdungeon") == "vehicle" && YearOfTheDragonRandomGameLogic.TogetherKind("whirligig:middaygarden>spikesarena") == "vehicle"
            && YearOfTheDragonRandomGameLogic.TogetherKind("rocket:eveninglake>scorchspit") == "vehicle" && YearOfTheDragonRandomGameLogic.TogetherKind("buzzsdungeon>middaygarden") == null
            && YearOfTheDragonRandomGameLogic.TogetherKind("midnightmountain>sorceressslair") == "portal" && YearOfTheDragonRandomGameLogic.TogetherEvidence.Count == 3
            && YearOfTheDragonRandomGameLogic.TogetherEvidence["vehicle"].Contains("whirligig") && YearOfTheDragonRandomGameLogic.TogetherEvidence["vehicle"].Contains("rocket"),
            "the balloon, the whirligig and the rocket (all played on new grounds) and the way to the Sorceress count as kept whole");
        // The eggs the new ground lays to pick up, as the editor lists them among the area's objects (named as the Atlas names them).
        var shown = YearOfTheDragonEverythingNew.TaskEggsOf(L(28), new YotdNewGround { TaskEggs = [[0, 3200 * 16, 1600 * 16, 480 * 16, 64], [5, 100, 200, 300, 7]] });
        Check(shown.Count == 2 && shown[0].Egg == 0 && shown[0].Name == map.Locations.First(l => l.Id == "crystalislands.egg0").Name && shown[0].At == new Vector3f(3200, 1600, 480) && shown[0].Heading == 64
            && shown[1].Name == map.Locations.First(l => l.Id == "crystalislands.egg5").Name && YearOfTheDragonEverythingNew.TaskEggsOf(L(28), null).Count == 0 && YearOfTheDragonEverythingNew.EggName(L(28), 7) == "egg 7",
            "the laid eggs are listed with their Atlas names and places (editor units), none without a new ground");
    }

    /// <summary>The Random Game's choice and record.</summary>
    static void Options()
    {
        var o = new YotdRandomGameOptions { Game = new() { Seed = 77 }, EverythingNew = true, Homeworlds = true };
        var record = YotdRandomGameRecord.From(o) with { TaskEggs = ["Crystal Islands: 'Reach the crystal tower' is an egg to pick up."] };
        var back = YotdRandomGameRecord.FromJson(record.ToJson())!;
        Check(back.EverythingNew && back.Options().EverythingNew && back.Options().Homeworlds && back.TaskEggs!.Count == 1, "\"everything new\" and its words kept in random-game-yotd.json");
        Check(!YotdRandomGameRecord.From(o with { NewGrounds = false }).EverythingNew, "everything new needs new grounds");
        Check(YotdRandomGameRecord.FromJson("{\"seed\":5}")!.Options().EverythingNew == false, "an older record: not everything new");
    }
}
