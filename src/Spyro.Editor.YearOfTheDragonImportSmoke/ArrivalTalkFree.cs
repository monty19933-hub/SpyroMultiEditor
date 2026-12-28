using System.Buffers.Binary;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>People who speak to Spyro as he arrives (no disc; found 2026-11-22: a Random Game's Crystal Islands stayed black
/// with its pause menu dead): the game's test mirrored with the emulator's numbers (Crystal Islands' record 185 where the game
/// stands it, 60, no talk; where seed 2611's new ground stood it, 82, the talk that broke the arrival); a new ground turns
/// Crystal Islands' people to face the start on every seed (props keep their headings); Create BIN turns any such person whose
/// place, heading or the start was edited (old edits too, copies too), leaves the game's own and other kinds alone, and refuses
/// one standing too near the start for any heading to help.</summary>
static class ArrivalTalkFree
{
    static int checks;
    static void Check(bool ok, string what) { if (!ok) throw new InvalidOperationException("check failed: " + what); checks++; }
    static int I32(byte[] b, int at) => BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(at));
    static bool Refused(Action a, string words)
    {
        try { a(); return false; }
        catch (InvalidDataException e)
        {
            if (!e.Message.Contains(words, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException($"refused with other words: {e.Message} (wanted: {words})");
            return true;
        }
    }

    static readonly YearOfTheDragonLevel Villa = YearOfTheDragonLevels.All[1];
    const int Person = 0x21C;

    public static int Run()
    {
        GameRule();
        NewGround();
        CreateBin();
        ArrivalWalk();
        TalkGround();
        EndOfTheWay();
        Waits();
        DryStart();
        Console.WriteLine($"YOTD_ARRIVAL_TALK_FREE_OK checks={checks}");
        return 0;
    }

    /// <summary>The game's test with the numbers measured in the emulator (Crystal Islands, start 4081, 3121).</summary>
    static void GameRule()
    {
        Vector3f start = new(4081, 3121, 664);
        Check(YearOfTheDragonArrivalTalk.Difference(new(7106, 2527, 1056), 63, start) == 60 && !YearOfTheDragonArrivalTalk.Talks(new(7106, 2527, 1056), 63, start),
            "the game's own Crystal Islands: record 185 has the start ahead of its line (60, under 65: no talk; the original level arrives)");
        Check(YearOfTheDragonArrivalTalk.Difference(new(5392, 3440, 514), 63, start) == 82 && YearOfTheDragonArrivalTalk.Talks(new(5392, 3440, 514), 63, start),
            "seed 2611's new ground stood it at 5392, 3440 with its old heading: 82, it speaks as Spyro arrives (the black screen seen in the emulator)");
        int facing = YearOfTheDragonArrivalTalk.Facing(new(5392, 3440, 514), start);
        Check(YearOfTheDragonArrivalTalk.Difference(new(5392, 3440, 514), facing, start) == 0, "turned to face the start, the start lies straight ahead of its line");
        Check(YearOfTheDragonArrivalTalk.Talks(new(4081 + 200, 3121, 664), 128, start), "within the line's 256 units even facing the start it speaks (no heading helps)");
        Check(YearOfTheDragonArrivalTalk.Classes.SetEquals([Person]), "only Crystal Islands' people (class 0x21C) run the test (every level's code searched)");
        // The record test: class and own data type 2.
        byte[] file = new byte[0x100], record = new byte[0x58];
        BinaryPrimitives.WriteInt32LittleEndian(record, 0x80); BinaryPrimitives.WriteUInt16LittleEndian(record.AsSpan(0x36), Person);
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(0x80), 0x01000002);
        Check(YearOfTheDragonArrivalTalk.Watches(record, file, 0x40, 0x100), "a person whose own data is of type 2 (low three bytes) watches");
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(0x80), 0x01000001);
        Check(!YearOfTheDragonArrivalTalk.Watches(record, file, 0x40, 0x100), "one of another type does not");
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(0x80), 2); BinaryPrimitives.WriteUInt16LittleEndian(record.AsSpan(0x36), 0x0C9);
        Check(!YearOfTheDragonArrivalTalk.Watches(record, file, 0x40, 0x100), "nor another kind with the same own data");
    }

    /// <summary>A flat 2,400-unit ground with Crystal Islands' people among the objects: every seed turns them to face the start.</summary>
    static void NewGround()
    {
        byte[] entry = RandomFree.Level();
        List<AuthoredSurface> faces = [];
        for (int x = 0; x < 12; x++)
            for (int y = 0; y < 12; y++)
            {
                float x0 = 2000 + 200 * x, y0 = 2000 + 200 * y;
                faces.Add(new AuthoredSurface($"f{x}-{y}", [new(x0, y0, 100), new(x0 + 200, y0, 100), new(x0 + 200, y0 + 200, 100), new(x0, y0 + 200, 100)],
                    new ColorRgba(90, 160, 60), new AuthoredMaterial(11, 3)));
            }
        var scene = SceneDocument.New("ARRIVAL") with { Surfaces = faces, Spawn = new Vector3f(2300, 3200, 125), Heading = 0 };
        var r = YearOfTheDragonTerrainCompiler.Compile(Villa, entry, scene, new YotdTerrainCompileOptions { Seed = 3, Name = "arrival" }, null, fallHeight: 0);
        var floor = YearOfTheDragonNewGroundObjects.FloorOf(Spyro2Collision.Read(r.Ground.Collision, 0, "t"), YearOfTheDragonTerrainCompiler.Terrain(Villa, entry).Kinds);
        // Five people with the old headings that spoke on seed 2611 and others; a stone arch (a prop keeps its heading).
        List<YotdAreaObject> objects = [.. new[] { 63, 85, 78, 213, 220 }.Select((h, i) => new YotdAreaObject(i, Person, new(1, 2, 3), h, 0, 0)), new YotdAreaObject(5, 0x0B6, new(1, 2, 3), 64, 0, 0)];
        int people = 0, spoke = 0;
        for (long seed = 1; seed <= 40; seed++)
        {
            var placed = YearOfTheDragonNewGroundObjects.Place(objects, floor, r.Start, r.Heading, seed, "test", []);
            foreach (var p in placed.Where(p => p.Class == Person))
            {
                people++;
                if (YearOfTheDragonArrivalTalk.Talks(p.Position, p.Heading, r.Start, YearOfTheDragonArrivalTalk.Margin)) spoke++;
            }
            Check(placed.Single(p => p.Class == 0x0B6).Heading == 64, $"seed {seed}: a prop keeps its heading");
        }
        Check(people == 200 && spoke == 0, $"on 40 seeds all 200 of Crystal Islands' people face the start: none speaks as Spyro arrives ({spoke} would)");
        int before = 0;
        for (long seed = 1; seed <= 40; seed++)
            foreach (var p in YearOfTheDragonNewGroundObjects.Place(objects, floor, r.Start, r.Heading, seed, "test", []).Where(p => p.Class == Person))
                if (YearOfTheDragonArrivalTalk.Talks(p.Position, objects[p.Index].Heading, r.Start)) before++;
        Check(before > 0, $"with their old headings at the same places {before} of 200 would have spoken (the fault this guards)");
        Check(YearOfTheDragonNewGroundObjects.Place(objects, floor, r.Start, r.Heading, 9, "test", []).Where(p => p.Class == Person)
            .All(p => Dist(p.Position, r.Start) >= YearOfTheDragonNewGroundObjects.PeopleFromStart), "and they stand at least 700 from the start (well past the line's 256)");
    }

    static float Dist(Vector3f a, Vector3f b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    /// <summary>A synthetic Sunny Villa whose main area holds two of Crystal Islands' people (type 2 and type 1) facing away from
    /// the start (as a released level never stands them), written with edits.</summary>
    static void CreateBin()
    {
        Vector3f start = new(1100, 2100, 400);
        byte[] logic = WriteFree.Logic(start, 64, [(Person, new(1600, 2100, 360), 0, false), (Person, new(1600, 2500, 360), 0, false), (0x0C9, new(1300, 2050, 360), 10, false),
            (Person, new(1600, 1700, 360), 0, false)]);
        var parsed = YearOfTheDragonLogicFile.Parse(logic, "test");
        var (objectsAt, _) = parsed.Block(YearOfTheDragonLogicFile.ObjectBlock);
        void Own(int i, int type) => BinaryPrimitives.WriteInt32LittleEndian(logic.AsSpan(I32(logic, objectsAt + 8 + 0x58 * i)), type);
        Own(0, 0x01000002); Own(1, 0x01000001); Own(3, 0x01000002);
        byte[] entry = WriteFree.Level(Villa, 2);
        entry = YearOfTheDragonLevelWriter.Relayout(entry, YearOfTheDragonAreaData.Subfiles(entry, Villa.Name), new Dictionary<int, byte[]> { [3] = logic }, Villa.Name);
        IReadOnlyList<YotdAreaObject> Built(YotdAreaEdits e) =>
            YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(Villa, 0), YearOfTheDragonLevelWriter.Apply(Villa, entry, [e], null).Entry).Objects;
        YotdAreaEdits Edits() => new() { Level = Villa.Index, Area = 0 };

        // An unedited person stays as the level has it (another object edited).
        var e = Edits(); e.Move(2, new(1350, 2050, 360));
        var b = Built(e);
        Check(b[0].Heading == 0 && b[3].Heading == 0, "people nobody moved keep their headings (the game's own levels stand them right)");
        // Moved behind the start's side: turned to face it (as old Random Game edits are mended at Create BIN).
        e = Edits(); e.Move(0, new(1900, 2100, 360));
        b = Built(e);
        Check(b[0].Heading == 128 && !YearOfTheDragonArrivalTalk.Talks(b[0].Position, b[0].Heading, start), $"a person moved with its old heading is turned to face Spyro's start ({b[0].Heading})");
        // Its heading set by hand to one that speaks: turned too; one that does not: kept.
        e = Edits(); e.Turn(0, 10);
        Check(Built(e)[0].Heading == 128, "a heading set that would make it speak at the arrival is turned");
        e = Edits(); e.Turn(0, 140);
        Check(Built(e)[0].Heading == 140, "a heading that keeps the start ahead is kept");
        // Type 1 (no test) keeps whatever it is given.
        e = Edits(); e.Move(1, new(1900, 2500, 360));
        Check(Built(e)[1].Heading == 0, "a person of another own type keeps its heading");
        // The start moved: every watching person is checked.
        e = Edits(); e.SetStart(new(2600, 2100, 400), 64);
        b = Built(e);
        Check(b[0].Heading == 0 && b[3].Heading == 0, "a start moved ahead of the people leaves them as they are");
        e = Edits(); e.SetStart(new(700, 2100, 400), 64);
        b = Built(e);
        Check(b[0].Heading == YearOfTheDragonArrivalTalk.Facing(b[0].Position, new(700, 2100, 400)) && b[3].Heading == YearOfTheDragonArrivalTalk.Facing(b[3].Position, new(700, 2100, 400)),
            "a start moved behind them turns them to face it");
        // A copy of a watching person: turned at its new place.
        e = Edits(); e.Add(0, new(1900, 2600, 360), 0);
        b = Built(e);
        Check(b.Count == 5 && b[4].Class == Person && b[4].Heading == YearOfTheDragonArrivalTalk.Facing(new(1900, 2600, 360), start), "a copy of one is turned to face the start");
        // Too near the start for any heading.
        e = Edits(); e.Move(0, new(1250, 2100, 360));
        Check(Refused(() => Built(e), "would stay black"), "a person moved within 320 units of the start is refused with why (the level would stay black)");
        e = Edits(); e.Move(0, new(1250, 2100, 360)); e.Remove(0);
        Check(Built(e).Count == 4, "a removed one is not checked");
    }

    /// <summary>Floor in front of the people who talk (found 2026-12-21: the game stands Spyro 104 units in front of a person, 156
    /// for some lines, and never looks for a floor; on random grounds a third of them had none): read from their own data,
    /// turned at Create BIN, and stood where some way has floor.</summary>
    /// <summary>A level with a new ground ends as the game's do: the arch of the way home in the last room, its speaker beside it,
    /// and whoever greeted Spyro near the start greets him again.</summary>
    static void EndOfTheWay()
    {
        const int Friend = 0x0DE, Arch = YearOfTheDragonTerrainCompiler.HomeArch;
        var spires = YearOfTheDragonLevels.All[2];
        Vector3f start = new(950, 1950, 325);
        // 0 greets Spyro, 1 stands beside the arch (2), 3 someone on the way, 4 lends his data for a line.
        byte[] logic = WriteFree.Logic(start, 64, [(Friend, new(1000, 2230, 300), 0, false), (Friend, new(1380, 2300, 300), 0, false), (Arch, new(1200, 2380, 300), 0, false),
            (Friend, new(3000, 6000, 300), 0, false), (0x07F, new(950, 2350, 300), 0, false), (0x001, new(1050, 2050, 300), 5, false)]);
        var parsed = YearOfTheDragonLogicFile.Parse(logic, "test");
        var (objectsAt, _) = parsed.Block(YearOfTheDragonLogicFile.ObjectBlock);
        int Own(int i) => I32(logic, objectsAt + 8 + 0x58 * i);
        logic[Own(4)] = 3; logic[Own(4) + 1] = 1;
        for (int i = 0; i < 12; i++) logic[Own(4) + 3 + i] = (byte)('a' + i);
        foreach (int i in new[] { 0, 1, 3 }) BinaryPrimitives.WriteInt32LittleEndian(logic.AsSpan(Own(i) + 0x10), Own(4));
        byte[] entry = RandomFree.Level();
        entry = YearOfTheDragonLevelWriter.Relayout(entry, YearOfTheDragonAreaData.Subfiles(entry, spires.Name), new Dictionary<int, byte[]> { [3] = logic }, spires.Name);
        // Two rooms joined by a way.
        List<AuthoredSurface> faces = [];
        void Room(int x0, int y0, int x1, int y1)
        {
            for (int x = x0; x < x1; x += 200)
                for (int y = y0; y < y1; y += 200)
                    faces.Add(new AuthoredSurface($"f{x}-{y}", [new(x, y, 100), new(x + 200, y, 100), new(x + 200, y + 200, 100), new(x, y + 200, 100)], new ColorRgba(90, 160, 60), new AuthoredMaterial(11, 3)));
        }
        Room(2000, 2000, 3400, 3400); Room(3400, 2400, 5400, 3000); Room(5400, 1800, 7000, 3600);
        var scene = SceneDocument.New("END") with { Surfaces = faces, Spawn = new Vector3f(2500, 2700, 125), Heading = 0 };
        foreach (long seed in new long[] { 3, 8, 21 })
        {
            var r = YearOfTheDragonTerrainCompiler.Compile(spires, entry, scene, new YotdTerrainCompileOptions { Seed = seed, Name = "end" }, null, fallHeight: 0);
            var floor = YearOfTheDragonNewGroundObjects.FloorOf(Spyro2Collision.Read(r.Ground.Collision, 0, "t"), YearOfTheDragonTerrainCompiler.Terrain(spires, entry).Kinds);
            var survey = floor.Survey(r.Start, requireReturn: true);
            Vector3f At(int i) => r.Placed.Single(o => o.Index == i).Position;
            double Depth(int i) => floor.Under(At(i), 24, 48) is { } c && survey.Reached(c) ? survey.Depth(c) : -1;
            Check(Depth(2) >= 0.55, $"seed {seed}: the arch of the way home stands late on the way ({Depth(2):0.00})");
            Check(Dist(At(1), At(2)) is >= 90 and <= 310, $"seed {seed}: who stood by the arch stands by it again ({Dist(At(1), At(2)):0})");
            Check(survey.ClearWalk(survey.Arrival(At(2)), At(2)), $"seed {seed}: the arch is seen from the last stretch of the way");
            Check(Dist(At(0), r.Start) is >= 170 and <= 480, $"seed {seed}: who greeted Spyro at the start does so again ({Dist(At(0), r.Start):0})");
            Check(Dist(At(3), r.Start) >= YearOfTheDragonNewGroundObjects.PeopleFromStart, $"seed {seed}: the others stay well away from it");
        }
    }

    static void TalkGround()
    {
        const int Friend = 0x0F9, Silent = 0x0B6;
        Vector3f start = new(950, 1950, 325);
        // The made-up level's floor: 900-1400 across, 1900-2400 up it, at height 300. Objects 7-9 only lend their data for lines.
        byte[] logic = WriteFree.Logic(start, 64, [(Friend, new(1380, 2150, 300), 0, false), (Friend, new(1100, 2150, 300), 0, false), (Silent, new(1380, 2300, 300), 0, false),
            (0x110, new(1380, 2050, 300), 0, false), (Friend, new(1250, 2250, 300), 0, false), (Person, new(1390, 2380, 300), 0, false), (Friend, new(1380, 1950, 300), 0, false),
            (Silent, new(950, 2350, 300), 0, false), (Silent, new(950, 2350, 300), 0, false), (Silent, new(950, 2350, 300), 0, false)]);
        var parsed = YearOfTheDragonLogicFile.Parse(logic, "test");
        var (objectsAt, _) = parsed.Block(YearOfTheDragonLogicFile.ObjectBlock);
        var (ownAt, ownLength) = parsed.Block(YearOfTheDragonLogicFile.OwnDataBlock);
        int Record(int i) => objectsAt + 8 + 0x58 * i;
        int Own(int i) => I32(logic, Record(i));
        void Line(int from, params byte[] head)
        {
            logic[Own(from)] = (byte)(head.Length + 1); head.CopyTo(logic, Own(from) + 1);
            for (int i = 0; i < 12; i++) logic[Own(from) + 1 + head.Length + i] = (byte)('a' + i);
        }
        void Says(int i, int from) => BinaryPrimitives.WriteInt32LittleEndian(logic.AsSpan(Own(i) + 0x10), Own(from));
        Line(7, 1, 0); Line(8, 2, 0, 1, 1); Line(9, 1, 0);
        Says(0, 7); Says(1, 7); Says(3, 7); Says(4, 8); Says(5, 9);
        BinaryPrimitives.WriteInt32LittleEndian(logic.AsSpan(Own(5)), 0x01000002);
        float? Front(int i) => YearOfTheDragonTalkGround.Front(logic, Record(i), ownAt, ownAt + ownLength);
        Check(Front(0) == Spyro2TalkGround.InFront && Front(4) == YearOfTheDragonTalkGround.FarFront && Front(2) is null && Front(3) is null && Front(6) is null,
            "who talks is read from their own data: a line, one that asks for more room, none, the flying fairy, none");
        byte[] entry = RandomFree.Level();
        entry = YearOfTheDragonLevelWriter.Relayout(entry, YearOfTheDragonAreaData.Subfiles(entry, Villa.Name), new Dictionary<int, byte[]> { [3] = logic }, Villa.Name);
        var area = new YearOfTheDragonArea(Villa, 0);
        var before = YearOfTheDragonAreaData.Parse(area, entry);
        Check(YearOfTheDragonTalkGround.People(before, entry).Select(p => p.Person.Index).SequenceEqual([0, 1, 4, 5]), "the people of an area are those with lines");
        Check(YearOfTheDragonTalkGround.Blocked(before, entry).Select(p => p.Person.Index).SequenceEqual([0, 4, 5]), "the floor ends in front of three of them (one only for a line that asks for more room)");
        byte[] written = YearOfTheDragonTalkGround.Apply(Villa, entry);
        var after = YearOfTheDragonAreaData.Parse(area, written);
        var floor = YearOfTheDragonRandomObjects.FloorOf(after);
        Check(new[] { (0, 104f), (4, 156f), (5, 104f) }.All(p => Spyro2TalkGround.Clear(floor, after.Objects[p.Item1].Position, after.Objects[p.Item1].Heading, p.Item2)), "Create BIN turns them to where Spyro can stand");
        Check(!YearOfTheDragonArrivalTalk.Talks(after.Objects[5].Position, after.Objects[5].Heading, start), "the one who watches for Spyro's arrival stays quiet at it");
        Check(entry.Zip(written).Count(p => p.First != p.Second) == 3 && ReferenceEquals(YearOfTheDragonTalkGround.Apply(Villa, written), written), "nothing else changes, and nothing at all once they are turned");

        // A new ground: half of it islands with room for the person only, half open floor.
        var islands = Floor((x, y) => x < 24 && (x % 4 == 3 || y % 4 == 3));
        Vector3f here = new(2000, 1280, 100 + Spyro2TerrainCompiler.SpyroHeight);
        var spots = YearOfTheDragonTalkGround.Spots(before, entry, islands, here);
        List<YotdAreaObject> objects = [before.Objects[0], before.Objects[1], before.Objects[4], before.Objects[2]];
        int bad = 0, old = 0;
        for (long seed = 1; seed <= 20; seed++)
        {
            bad += YearOfTheDragonNewGroundObjects.Place(objects, islands, here, 64, seed, "test", [], canTalk: spots).Count(p => !spots(before.Objects[p.Index], p.Position));
            old += YearOfTheDragonNewGroundObjects.Place(objects, islands, here, 64, seed, "test", []).Count(p => !spots(before.Objects[p.Index], p.Position));
        }
        Check(bad == 0 && old > 0, $"on 20 seeds everyone who talks stands where some way has floor ({bad} do not; {old} did not before)");

        // A doorway's people come with the height they had over the old doorway's floor: 64 over the new floor, 60 under it, off it.
        Dictionary<int, (Vector3f At, int Heading)> carried = new() { [1] = (new(1500, 1280, 164), 0), [2] = (new(1700, 1280, 40), 7) };
        YearOfTheDragonTalkGround.StandAttached(before, entry, islands, here, [1, 2], carried, [(here, 344)]);
        Check(carried[1].At.Z == 100 && carried[2] == (new Vector3f(1700, 1280, 100), 7) && spots(before.Objects[1], carried[1].At), "a doorway's people stand on the new floor, not over or under it");
        // What says nothing and lies past the new floor's edge there comes back onto it (one of Enchanted Towers' beasts, 2026-12-23).
        Dictionary<int, (Vector3f At, int Heading)> over = new() { [2] = (new(2800, 1280, 100), 7) };
        Check(islands.Under(over[2].At, 200, 400) is null, "(a doorway place over a drop)");
        YearOfTheDragonTalkGround.StandAttached(before, entry, islands, here, [2], over, [(here, 344)]);
        Check(islands.Under(over[2].At, 8, 8) is not null && over[2].At.X >= 2320 && over[2].Heading == 7, $"a doorway's thing over a drop goes to the nearest floor beside it ({over[2].At})");
        Dictionary<int, (Vector3f At, int Heading)> island = new() { [1] = (new(1408, 1408, 100), 0) };
        var small = Floor((x, y) => x < 24 && (x % 3 == 2 || y % 3 == 2));
        var smallSpots = YearOfTheDragonTalkGround.Spots(before, entry, small, here);
        Check(!smallSpots(before.Objects[1], island[1].At), "(a doorway place with room for the person only)");
        YearOfTheDragonTalkGround.StandAttached(before, entry, small, here, [1], island, [(here, 344)]);
        Check(smallSpots(before.Objects[1], island[1].At) && MathF.Abs(island[1].At.X - 1408) + MathF.Abs(island[1].At.Y - 1408) <= 480, "whoever talks there goes to the nearest floor with room for Spyro too");
    }

    // ---------------------------------------------------------------------------------------------------------------------
    // Lost Fleet's Crazy Ed walks up to Spyro on his first arrival, and Spyro takes no input until Ed reaches him (found
    // 2026-11-29: a Random Game's Lost Fleet where Spyro "could not move from the start"; Ed stood 2,616 units away).

    static readonly YearOfTheDragonLevel Fleet = YearOfTheDragonLevels.All[20];
    const int Ed = 0x02C, Treasure = 0x18E, Egg = 0x084;

    /// <summary>A floor of 64-unit squares at height 100 over x, y in 0..2,560, without the squares <paramref name="hole"/> picks.</summary>
    static Spyro2ScatterFloor Floor(Func<int, int, bool>? hole = null)
    {
        List<(Vector3f, Vector3f, Vector3f, Spyro2ScatterFloor.Ground)> t = [];
        for (int x = 0; x < 40; x++)
            for (int y = 0; y < 40; y++)
            {
                if (hole?.Invoke(x, y) == true) continue;
                float x0 = 64 * x, y0 = 64 * y;
                t.Add((new(x0, y0, 100), new(x0 + 64, y0, 100), new(x0 + 64, y0 + 64, 100), Spyro2ScatterFloor.Ground.Plain));
                t.Add((new(x0, y0, 100), new(x0 + 64, y0 + 64, 100), new(x0, y0 + 64, 100), Spyro2ScatterFloor.Ground.Plain));
            }
        return new(t);
    }

    /// <summary>Whether every step (16 units) of the straight way from <paramref name="a"/> to <paramref name="b"/> has floor under it.</summary>
    static bool FloorAllTheWay(Spyro2ScatterFloor floor, Vector3f a, Vector3f b)
    {
        float d = Dist(a, b);
        for (float t = 0; t <= d; t += 16)
        {
            var p = new Vector3f(a.X + (b.X - a.X) * t / d, a.Y + (b.Y - a.Y) * t / d, 100);
            if (floor.Under(p with { Z = 124 }, 24, 48) is null) return false;
        }
        return true;
    }

    static void ArrivalWalk()
    {
        Check(YearOfTheDragonArrivalWalk.Class(Fleet.Index) == Ed && YearOfTheDragonArrivalWalk.Walks(20, Ed) && !YearOfTheDragonArrivalWalk.Walks(20, Treasure)
            && YearOfTheDragonArrivalWalk.Class(Villa.Index) == null, "Lost Fleet's Crazy Ed (class 0x02C) is the person who walks up to Spyro on his first arrival; no other level has one");
        Check(YearOfTheDragonArrivalWalk.Stand == 360 && YearOfTheDragonArrivalWalk.Nearest > 187 && YearOfTheDragonArrivalWalk.Reach < YearOfTheDragonNewGroundObjects.PeopleFromStart,
            "he stands about where the game's own Lost Fleet has him (374 from the start), past the game's proximity talk (187), nearer than the level's other people (700)");

        // A new ground: every seed stands Ed near the start on an open, straight way, facing it, his path along.
        var floor = Floor();
        Vector3f start = new(1280, 1280, 100 + Spyro2TerrainCompiler.SpyroHeight);
        List<YotdAreaObject> objects = [new(0, Ed, new(5713, 2989, 1509), 37, 0, 0), new(1, 0x0C6, new(1, 2, 3), 0, 0, 0), new(2, Egg, new(1, 2, 3), 0, 0, 0),
            new(3, 0x001, new(1, 2, 3), 0, 0, 5), new(4, 0x0B6, new(1, 2, 3), 64, 0, 0)];
        int near = 0, clear = 0, facing = 0, follow = 0;
        for (long seed = 1; seed <= 20; seed++)
        {
            var ed = YearOfTheDragonNewGroundObjects.Place(objects, floor, start, 64, seed, "Lost Fleet", [], level: Fleet.Index).Single(p => p.Index == 0);
            float d = Dist(ed.Position, start);
            if (d >= YearOfTheDragonArrivalWalk.Nearest - 1 && d <= YearOfTheDragonArrivalWalk.Stand + 1) near++;
            if (FloorAllTheWay(floor, ed.Position, start)) clear++;
            if (ed.Heading == Spyro2Scatter.Facing(ed.Position, start)) facing++;
            if (ed.PlacesFollow) follow++;
        }
        Check(near == 20 && clear == 20 && facing == 20 && follow == 20, $"on 20 seeds Crazy Ed stands {YearOfTheDragonArrivalWalk.Nearest:0}-{YearOfTheDragonArrivalWalk.Stand:0} units from Spyro's start ({near}), his straight way to it over floor ({clear}), facing it ({facing}), his path moved along ({follow})");
        var placedAhead = YearOfTheDragonNewGroundObjects.Place(objects, floor, start, 64, 5, "Lost Fleet", [], level: Fleet.Index).Single(p => p.Index == 0).Position;
        Check(MathF.Abs(placedAhead.X - start.X) < 2 && MathF.Abs(placedAhead.Y - (start.Y + YearOfTheDragonArrivalWalk.Stand)) < 2, $"with open floor all round he stands straight ahead of the start, where the player sees him come ({placedAhead})");
        int far = Enumerable.Range(1, 20).Count(seed => Dist(YearOfTheDragonNewGroundObjects.Place(objects, floor, start, 64, seed, "Lost Fleet", []).Single(p => p.Index == 0).Position, start) >= YearOfTheDragonNewGroundObjects.PeopleFromStart);
        Check(far == 20, $"placed as the level's other people (the way before) he stood 700 or more from the start on every seed ({far}): Spyro waited while he walked over (the fault)");
        far = Enumerable.Range(1, 20).Count(seed => Dist(YearOfTheDragonNewGroundObjects.Place(objects, floor, start, 64, seed, "Sunny Villa", [], level: Villa.Index).Single(p => p.Index == 0).Position, start) >= YearOfTheDragonNewGroundObjects.PeopleFromStart);
        Check(far == 20, "another level's class 0x02C is placed as before");

        // A trench across the way ahead (no floor 96-224 units ahead): he stands where his walk has floor all the way.
        var trench = Floor((x, y) => y * 64 >= 1280 + 96 && y * 64 < 1280 + 224);
        var spot = YearOfTheDragonArrivalWalk.Spot(trench, start, 64);
        Check(spot is { } s && FloorAllTheWay(trench, s.At, start) && Dist(s.At, start) >= YearOfTheDragonArrivalWalk.Nearest - 1 && MathF.Abs(s.At.Y - start.Y) < MathF.Abs(s.At.X - start.X) + 300,
            $"with a trench ahead he stands to a side with floor all the way ({spot?.At})");
        var islet = Floor((x, y) => Math.Abs(x * 64 + 32 - 1280) > 100 || Math.Abs(y * 64 + 32 - 1280) > 100);
        Check(YearOfTheDragonArrivalWalk.Spot(islet, start, 64) == null, "on a start with no floor round it there is no place (the level's own way of placing him is kept)");
        Check(YearOfTheDragonArrivalWalk.Behind(start, 64).At is var behind && MathF.Abs(behind.Y - (start.Y - YearOfTheDragonArrivalWalk.Stand)) < 1 && MathF.Abs(behind.Z - 100) < 1
            && YearOfTheDragonArrivalWalk.Behind(start, 64).Heading == 64, "Create BIN's place: 360 behind the start, on its floor, facing it");

        // Create BIN: a synthetic Lost Fleet main area with Ed far from the start, his treasure spot holding egg 2.
        Vector3f arrival = new(1100, 2100, 400);
        byte[] logic = WriteFree.Logic(arrival, 64, [(Ed, new(3700, 2100, 374), 0, true), (Treasure, new(1500, 2500, 374), 0, false), (Egg, new(1500, 2500, 374), 0, false), (0x001, new(1200, 2200, 374), 5, false)]);
        var parsed = YearOfTheDragonLogicFile.Parse(logic, "test");
        var (objectsAt, _) = parsed.Block(YearOfTheDragonLogicFile.ObjectBlock);
        BinaryPrimitives.WriteInt32LittleEndian(logic.AsSpan(I32(logic, objectsAt + 8 + 0x58 * 1)), 2);
        Check(YearOfTheDragonEverythingNew.HiddenEggs(Fleet, logic, YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(Fleet, 0), Relaid(logic)).Objects) is [{ Index: 1, Class: Treasure }]
            && YearOfTheDragonEverythingNew.HiddenEggs(Villa, logic, YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(Fleet, 0), Relaid(logic)).Objects).Count == 0,
            "a new ground leaves out Lost Fleet's treasure spot that hides one of its eggs (no other level's)");
        byte[] entry = Relaid(logic);
        (byte[] Logic, IReadOnlyList<YotdAreaObject> Objects) Built(YotdAreaEdits e)
        {
            byte[] built = YearOfTheDragonLevelWriter.Apply(Fleet, entry, [e], null).Entry;
            var (o, sz) = YearOfTheDragonAreaData.Subfiles(built, Fleet.Name)[3];
            return (built.AsSpan(o, sz).ToArray(), YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(Fleet, 0), built).Objects);
        }
        byte State(byte[] l, int i) { var f = YearOfTheDragonLogicFile.Parse(l, "t"); return l[f.Block(YearOfTheDragonLogicFile.ObjectBlock).At + 8 + 0x58 * i + 0x48]; }
        YotdAreaEdits Edits(bool ground)
        {
            var e = new YotdAreaEdits { Level = Fleet.Index, Area = 0 };
            if (ground) { e.NewGround = new YotdNewGround { Level = Fleet.Index, Sectors = [1] }; e.SetStart(arrival, 64); }
            return e;
        }
        var (l1, b1) = Built(Edits(true));
        var expect = YearOfTheDragonArrivalWalk.Behind(arrival, 64);
        Check(Dist(b1[0].Position, expect.At) < 1 && b1[0].Heading == expect.Heading, $"an older edit's Ed 2,600 from a new ground's start is stood 360 behind it, facing it ({b1[0].Position})");
        int edOwn = I32(l1, YearOfTheDragonLogicFile.Parse(l1, "t").Block(YearOfTheDragonLogicFile.ObjectBlock).At + 8);
        Check(I32(l1, edOwn) == (int)(expect.At.X * 16) && I32(l1, edOwn + 4) == (int)(expect.At.Y * 16), "and the places in his own data (his path) move with him");
        Check(State(l1, 1) == YearOfTheDragonLevelWriter.RemovedState && b1[1].Position.Z < -10000 && State(l1, 2) == 0,
            "the treasure spot is put away (its code never runs): the egg it hid lies to pick up (state 0)");
        var (l2, b2) = Built(Edits(false));
        Check(Dist(b2[0].Position, new(3700, 2100, 0)) < 1 && State(l2, 1) == 0, "on the level's own ground an Ed nobody moved and the treasure spot stay as the level has them");
        var moved = Edits(false); moved.Move(0, new(3800, 2100, 374));
        Check(Refused(() => Built(moved), "cannot move until he arrives"), "Ed dragged far from the start on the level's own ground is refused with why");
        var nearEdit = Edits(true); nearEdit.Move(0, new(1100, 2400, 374));
        Check(Dist(Built(nearEdit).Objects[0].Position, new(1100, 2400, 0)) < 1, "an Ed within 600 of a new ground's start stays where he was put");
    }

    /// <summary>Seashell Shore's dry start (<see cref="YearOfTheDragonDryStart"/>): its routine run for whoever asks for a new state.</summary>
    static void DryStart()
    {
        const uint at = 0x800A0000, someone = 0x80054B28, own = YearOfTheDragonDryStart.Enter;
        var (words, entry) = YearOfTheDragonDryStart.Routine(at, own);
        (uint Asked, uint S5) Runs(uint asker, uint area, uint state)
        {
            var cpu = new ObjectivesCpu(); cpu.Put(at, words); cpu.Stubs[own] = null;
            cpu.SetWord(ObjectivesCpu.Stack + YearOfTheDragonDryStart.Asker, asker); cpu.SetWord(YearOfTheDragonDryStart.SubArea, area);
            cpu.Regs[4] = cpu.Regs[21] = state;
            cpu.Call(entry);
            return (cpu.Calls.Single().A0, cpu.Regs[21]);
        }
        Check(Runs(YearOfTheDragonDryStart.LevelStart, 0, 41) == (20, 0), "as the level begins Spyro stands (state 0, by the level's own case for standing)");
        Check(Runs(YearOfTheDragonDryStart.LevelStart, 2, 41) == (41, 41), "a sub-area that begins under water still does");
        Check(new uint[] { 40, 41, 42 }.All(n => Runs(someone, 0, n) == (n, n)), "Spyro who goes into the water swims and dives as ever");
        Check(Runs(YearOfTheDragonDryStart.LevelStart, 0, 0) == (0, 0) && Runs(YearOfTheDragonDryStart.LevelStart, 0, 42) == (42, 42), "any other state the level begins with is left alone");
        byte[] shore = new byte[0x9000];
        void Put(int offset, uint word) => BinaryPrimitives.WriteUInt32LittleEndian(shore.AsSpan(offset), word);
        Put(YearOfTheDragonDryStart.Hook, own); Put((int)(YearOfTheDragonDryStart.Cases - YearOfTheDragonForeignWriter.OverlayBase), YearOfTheDragonDryStart.Standing);
        byte[] sinks = (byte[])shore.Clone(); BinaryPrimitives.WriteUInt32LittleEndian(sinks.AsSpan(YearOfTheDragonDryStart.Hook), 0x800A1234); // (the sinking's routine came before it)
        byte[] dry = YearOfTheDragonDryStart.Apply(sinks, shore);
        Check(dry.Length == shore.Length + 0x800 && ReferenceEquals(YearOfTheDragonDryStart.Apply(dry, shore), dry) && dry.AsSpan(0, shore.Length).ToArray().Zip(sinks).Count(x => x.First != x.Second) is > 0 and <= 4
            && U32(dry, YearOfTheDragonDryStart.Hook) == YearOfTheDragonForeignWriter.OverlayBase + (uint)shore.Length + 4 && Enumerable.Range(shore.Length / 4, 0x200).Any(k => U32(dry, 4 * k) == (2u << 26 | 0x800A1234 >> 2 & 0x03FFFFFF)),
            "the routine stands behind the level's code, once; only the header's word changes, and what it named comes next");
        Check(Refused(() => YearOfTheDragonDryStart.Apply(new byte[0x30000], new byte[0x30000]), "differs from the release's") && Refused(() => YearOfTheDragonDryStart.Apply([], []), "differs from the release's"), "other code is refused with why");
    }

    /// <summary>People who wait for what a new ground no longer has (<see cref="YearOfTheDragonWaits"/>).</summary>
    static void Waits()
    {
        // Enchanted Towers' last speaker (own data: kind 2, word 11 the thing he waits for: object 1, a statue).
        var towers = YearOfTheDragonLevels.All[11];
        Vector3f start = new(1100, 2100, 400);
        byte[] logic = WriteFree.Logic(start, 64, [(0x131, new(3700, 2100, 374), 0, false), (0x21E, new(1500, 2500, 374), 0, false), (0x001, new(1200, 2200, 374), 5, false)]);
        int OwnOf(byte[] l, int k) => I32(l, YearOfTheDragonLogicFile.Parse(l, "t").Block(YearOfTheDragonLogicFile.ObjectBlock).At + 8 + 0x58 * k);
        void Kind(byte kind, int thing) { logic[OwnOf(logic, 0)] = kind; BinaryPrimitives.WriteInt32LittleEndian(logic.AsSpan(OwnOf(logic, 0) + 44), thing); }
        byte KindOf(YearOfTheDragonLevel level, bool ground, bool away)
        {
            byte[] entry = WriteFree.Level(level, 2);
            entry = YearOfTheDragonLevelWriter.Relayout(entry, YearOfTheDragonAreaData.Subfiles(entry, level.Name), new Dictionary<int, byte[]> { [3] = logic }, level.Name);
            var e = new YotdAreaEdits { Level = level.Index, Area = 0 };
            if (ground) { e.NewGround = new YotdNewGround { Level = level.Index, Sectors = [1] }; e.SetStart(start, 64); }
            if (away) e.Remove(1); else e.Move(2, new(1210, 2200, 374));
            byte[] built = YearOfTheDragonLevelWriter.Apply(level, entry, [e], null).Entry;
            var (o, sz) = YearOfTheDragonAreaData.Subfiles(built, level.Name)[3];
            byte[] l = built.AsSpan(o, sz).ToArray();
            return l[OwnOf(l, 0)];
        }
        Kind(2, 1);
        Check(KindOf(towers, true, true) == 0, "a person who fetches Spyro once a thing is done is a plain speaker when the new ground put that thing away");
        Check(KindOf(towers, true, false) == 2, "with the thing standing on the new ground he waits for it as ever");
        Check(KindOf(towers, false, true) == 2, "on the level's own ground nothing of his changes");
        Check(KindOf(YearOfTheDragonLevels.All[10], true, true) == 2, "another level's class 0x131 is left alone");
        Kind(2, 2); Check(KindOf(towers, true, true) == 2, "he waits for another thing than the one put away: left alone");
        Kind(3, 1); Check(KindOf(towers, true, true) == 3, "another kind of speaker is left alone");
        Kind(2, 9999); Check(KindOf(towers, true, true) == 2, "a word that names no object is left alone");

        // The way home: open from the start on a new ground, its light from nothing; put away or on the level's own ground as it was.
        (byte State, int Light) Arch(bool ground, bool away)
        {
            byte[] arch = WriteFree.Logic(start, 64, [(YearOfTheDragonTerrainCompiler.HomeArch, new(3700, 2100, 374), 0, false), (0x001, new(1200, 2200, 374), 5, false)]);
            BinaryPrimitives.WriteInt32LittleEndian(arch.AsSpan(OwnOf(arch, 0)), 77);
            byte[] entry = WriteFree.Level(towers, 2);
            entry = YearOfTheDragonLevelWriter.Relayout(entry, YearOfTheDragonAreaData.Subfiles(entry, towers.Name), new Dictionary<int, byte[]> { [3] = arch }, towers.Name);
            var e = new YotdAreaEdits { Level = towers.Index, Area = 0 };
            if (ground) { e.NewGround = new YotdNewGround { Level = towers.Index, Sectors = [1] }; e.SetStart(start, 64); }
            if (away) e.Remove(0); else e.Move(1, new(1210, 2200, 374));
            byte[] built = YearOfTheDragonLevelWriter.Apply(towers, entry, [e], null).Entry;
            var (o, sz) = YearOfTheDragonAreaData.Subfiles(built, towers.Name)[3];
            byte[] l = built.AsSpan(o, sz).ToArray();
            int record = YearOfTheDragonLogicFile.Parse(l, "t").Block(YearOfTheDragonLogicFile.ObjectBlock).At + 8;
            return (l[record + 0x48], I32(l, OwnOf(l, 0)));
        }
        Check(Arch(true, false) == (YearOfTheDragonWaits.ArchOpen, 0), "the way home of a new ground stands open from the start, its light beginning from nothing");
        Check(Arch(true, true).State == YearOfTheDragonLevelWriter.RemovedState, "one put away stays away");
        Check(Arch(false, false).State == 0 && Arch(false, false).Light == 77, "on the level's own ground it opens as the game has it");

        // A level's code: the question for a moving piece's state (stored XORed with the end word, as the game stores it).
        const uint ask = 0x0C000000 | (YearOfTheDragonWaits.Question >> 2 & 0x03FFFFFF), test = 0x30420002, keep = 0x00401821, late = 0x30620002, frame = 0x304200FF;
        const uint overlayBase = YearOfTheDragonForeignWriter.OverlayBase;
        const int tableAt = 0x7800, first = 0x7800 - 0x1800;
        uint end = overlayBase + 0x8800;
        byte[] Code(params (int At, uint[] Words)[] pieces)
        {
            byte[] made = new byte[0x9000];
            BinaryPrimitives.WriteUInt32LittleEndian(made.AsSpan(4), end); BinaryPrimitives.WriteUInt32LittleEndian(made.AsSpan(8), overlayBase + tableAt);
            for (int at = YearOfTheDragonForeignWriter.XorStart; at < 0x8800; at += 4) BinaryPrimitives.WriteUInt32LittleEndian(made.AsSpan(at), end);
            foreach (var (at, words) in pieces) for (int k = 0; k < words.Length; k++) BinaryPrimitives.WriteUInt32LittleEndian(made.AsSpan(at + 4 * k), words[k] ^ end);
            return made;
        }
        (int, uint[]) Class(int cls, int routine) => (tableAt + 4 * cls, [overlayBase + (uint)routine]);
        Check(YearOfTheDragonWaits.AsksForPieces(Code((first, [ask, 0, test]))) && YearOfTheDragonWaits.AsksForPieces(Code((first, [ask, 0, keep, 0, 0, 0, late]))), "a level that asks if a piece has come to rest is known, tested straight away or later");
        Check(!YearOfTheDragonWaits.AsksForPieces(Code((first, [ask, 0x00442021, test]), (first + 0x100, [ask, 0, frame]), (first + 0x200, [0x0C000000, 0, test]))) && !YearOfTheDragonWaits.AsksForPieces(new byte[0x100]),
            "one that asks how far a piece is, or something else, is not");

        // The answer: one piece at rest in the new ground's lists, whose old pieces are gone.
        byte[] Lists(params int[] lengths)
        {
            byte[] file = WriteFree.Logic(start, 64, [(0x001, new(1200, 2200, 374), 5, false)]);
            List<byte> made = [.. file.AsSpan(0, YearOfTheDragonLogicFile.HeaderBytes + 8)];
            foreach (int length in lengths) { byte[] list = new byte[length]; list.AsSpan(4).Fill(0x5A); BinaryPrimitives.WriteInt32LittleEndian(list, length); BinaryPrimitives.WriteInt32LittleEndian(list.AsSpan(4), 0); made.AddRange(list); }
            byte[] entry = WriteFree.Level(towers, 2);
            return YearOfTheDragonLevelWriter.Relayout(entry, YearOfTheDragonAreaData.Subfiles(entry, towers.Name), new Dictionary<int, byte[]> { [3] = [.. made, .. new byte[-made.Count & 0x7FF]] }, towers.Name);
        }
        foreach (int[] lengths in new int[][] { [8, 8, 48, 8, 8, 8, 8], [8, 12, 12, 16, 8, 8, 8], [64, 8, 8, 8, 8, 8, 8] })
        {
            byte[] before = Lists(lengths), after = YearOfTheDragonWaits.WithPieceAtRest(before, towers);
            var (o, sz) = YearOfTheDragonAreaData.Subfiles(after, towers.Name)[3];
            byte[] l = after.AsSpan(o, sz).ToArray();
            List<(int At, int Length, int Count)> read = [];
            for (int k = 0, at = YearOfTheDragonLogicFile.HeaderBytes + 8; k < 7; at += read[k++].Length) read.Add((at, I32(l, at), I32(l, at + 4)));
            int piece = read[0].At + 4 + I32(l, read[0].At + 8);
            Check(read.Sum(x => x.Length) == lengths.Sum() && read.Skip(1).All(x => x is { Length: >= 8, Count: 0 }) && read[0].Count == 1 && piece + 12 <= read[1].At
                && l[piece] == YearOfTheDragonWaits.RestingPiece && l[piece + 1] == 2 && l.AsSpan(piece + 2, 10).IndexOfAnyExcept((byte)0) < 0
                && after.Length == before.Length && after.AsSpan(0, o).SequenceEqual(before.AsSpan(0, o)) && l.AsSpan(read[0].At + lengths.Sum()).SequenceEqual(before.AsSpan(o, sz)[(read[0].At + lengths.Sum())..]),
                $"one piece at rest, and the lists ({string.Join(", ", lengths)}) keep their length together");
        }
        Check(Refused(() => YearOfTheDragonWaits.WithPieceAtRest(Lists(8, 8, 8, 8, 8, 12, 8), towers), "has no room for the piece at rest"), "lists without room are refused");

        // Somebody waits for every Zoe near by, and a snowman for the breath an altar of the old ground gave Spyro: routines behind the
        // level's code, which the class table names; its own code stays as it is.
        uint[] waits = [0x24060110, 0x24050500, 0x84620036, 0, 0x14460006, 0, 0xAEC30034, 0x94620048, 0, 0x144502D3, 0], other = [.. waits[..9], 0x8C830000, 0];
        uint[] melt = [0x8E220018, 0x3C031000, 0x00431024, 0x10400061, 0, 0x9222004F, 0, 0x14400002, 0x24020020, 0xA222004F, 0x9223004F, 0, 0x2C6200A0], another = [.. melt[..5], 0x92220048, .. melt[6..]];
        const int princess = first + 0x100, snowman = first + 0x400, bystander = first + 0x800;
        byte[] code = Code(Class(0x183, princess), (princess + 0x40, waits), Class(0x43, snowman), (snowman + 0x40, melt), Class(0x99, bystander), (bystander + 0x40, other), (bystander + 0x100, another));
        byte[] with = YearOfTheDragonWaits.AddRoutines(code, "t");
        var named = YearOfTheDragonForeignWriter.ClassTable(with, "t", out _);
        uint[] added = [.. Enumerable.Range(code.Length / 4, (with.Length - code.Length) / 4).Select(k => U32(with, 4 * k))];
        Check(with.Length == code.Length + 0x800 && with.AsSpan(0, tableAt).SequenceEqual(code.AsSpan(0, tableAt)) && named[0x99] == overlayBase + bystander && named[0x183] > overlayBase + (uint)code.Length && named[0x43] > overlayBase + (uint)code.Length,
            "whoever waits for Zoe or for that breath gets a routine behind the level's code; the code itself and everybody else stay as they are");
        Check(ReferenceEquals(YearOfTheDragonWaits.AddRoutines(with, "t"), with) && YearOfTheDragonWaits.AddRoutines(new byte[0x100], "t").Length == 0x100
            && Code() is var none && ReferenceEquals(YearOfTheDragonWaits.AddRoutines(none, "t"), none), "added once; a level without such a wait gets none");
        Check(Refused(() => YearOfTheDragonWaits.AddRoutines(Code(Class(0x183, princess), (princess + 0x20, [0x03E00008]), (princess + 0x40, waits)), "t"), "doesn't know who asks"), "a question behind the end of a routine is nobody's the editor knows");
        ObjectivesCpu With() { var cpu = new ObjectivesCpu(); cpu.Put(overlayBase + (uint)code.Length, added); return cpu; }
        const uint near = 0x8006E868, someObject = 0x80150000;
        uint[] stages = [0x0000, 0x0100, 0x0200, 0x0403, 0x0500, 0x0100];
        {
            var cpu = With(); uint[] seen = [];
            for (int k = 0; k < stages.Length; k++)
            {
                uint o = someObject + 0x58 * (uint)k; cpu.SetWord(near + 4 * (uint)k, o);
                cpu.SetWord(o + 0x34, k == 5 ? 0x01110000u : 0x01100000u); cpu.SetWord(o + 0x48, stages[k] | 0xABCD0000);
            }
            uint Stage(int k) => cpu.Word(someObject + 0x58 * (uint)k + 0x48);
            cpu.Handlers[overlayBase + princess] = c => { seen = [.. stages.Select((_, k) => Stage(k))]; return 7; };
            cpu.Regs[4] = 0x80151234;
            cpu.Call(named[0x183]);
            Check(cpu.Calls.Single().A0 == 0x80151234 && seen.SequenceEqual([0xABCD0500, 0xABCD0500, 0xABCD0200, 0xABCD0403, 0xABCD0500, 0xABCD0100]),
                "while whoever waits looks round, a Zoe who has not appeared (stage 0 or 1) passes for one who has finished; any other, and everybody else, is seen as they are");
            Check(stages.Select((s, k) => Stage(k) == (s | 0xABCD0000)).All(x => x) && cpu.Regs[2] == 7, "afterwards every Zoe is as she was");
        }
        (uint Hits, byte Melted) Snow(uint hits, byte melted)
        {
            var cpu = With(); cpu.Stubs[overlayBase + snowman] = null; cpu.SetWord(someObject + 0x18, hits); cpu.SetByte(someObject + 0x4F, melted); cpu.Regs[4] = someObject;
            cpu.Call(named[0x43]);
            return cpu.Calls.Single().A0 == someObject ? (cpu.Word(someObject + 0x18), cpu.Byte(someObject + 0x4F)) : default;
        }
        Check(Snow(0x10000, 0) == (0x10010000, 0) && Snow(0x10000, 34) == (0x10010000, 160) && Snow(0x20000, 34) == (0x20000, 34) && Snow(0, 0) == (0, 0),
            "a snowman melts in one ordinary flame where the altars are put away; nothing else melts it");
    }
    static uint U32(byte[] b, int at) => BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(at));

    /// <summary>A synthetic Lost Fleet entry whose main area's object file is <paramref name="logic"/>.</summary>
    static byte[] Relaid(byte[] logic)
    {
        byte[] entry = WriteFree.Level(Fleet, 2);
        return YearOfTheDragonLevelWriter.Relayout(entry, YearOfTheDragonAreaData.Subfiles(entry, Fleet.Name), new Dictionary<int, byte[]> { [3] = logic }, Fleet.Name);
    }
}
