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

    /// <summary>A synthetic Lost Fleet entry whose main area's object file is <paramref name="logic"/>.</summary>
    static byte[] Relaid(byte[] logic)
    {
        byte[] entry = WriteFree.Level(Fleet, 2);
        return YearOfTheDragonLevelWriter.Relayout(entry, YearOfTheDragonAreaData.Subfiles(entry, Fleet.Name), new Dictionary<int, byte[]> { [3] = logic }, Fleet.Name);
    }
}
