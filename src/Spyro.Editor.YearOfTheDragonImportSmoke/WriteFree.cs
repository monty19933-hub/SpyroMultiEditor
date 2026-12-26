using System.Buffers.Binary;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>The Year of the Dragon write side on a synthetic level laid out as the game's (no disc): the edits file (round
/// trip, refusals of unknown levels and areas); the object file (15 blocks, fix-ups, own data) parsed and rebuilt byte for
/// byte; moves, turns, gem values, removals (remembered: state 0xFD and dropped; others sent away with their home and put away), Spyro's
/// start (main area only); copies within an area, from another area of the level and from another level, with their own
/// data and inner pointers; the refusals (no model in this area, code the level hasn't got, gem values on non-gems, the
/// 255-object rule, memory); the entry re-laid out when an object file grows (table and model registrations follow);
/// the gem balance; the memory room's arithmetic; Add Object's choices.</summary>
static class WriteFree
{
    static int checks;
    static void Check(bool ok, string what) { if (!ok) throw new InvalidOperationException("check failed: " + what); checks++; }
    static int I32(byte[] b, int at) => BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(at));
    static void W32(List<byte> b, int v) { b.Add((byte)v); b.Add((byte)(v >> 8)); b.Add((byte)(v >> 16)); b.Add((byte)(v >> 24)); }
    static bool Refused(Action a, string words)
    {
        try { a(); return false; }
        catch (InvalidDataException e)
        {
            if (!e.Message.Contains(words, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException($"refused with other words: {e.Message} (wanted: {words})");
            return true;
        }
    }

    static readonly YearOfTheDragonLevel Villa = YearOfTheDragonLevels.All[1];   // two sub-areas in the release
    static readonly YearOfTheDragonLevel Speedway = YearOfTheDragonLevels.All[5]; // none

    public static int Run()
    {
        EditsFile();
        byte[] entry = Level(Villa, 2);
        LogicRoundTrip(entry);
        InPlace(entry);
        Copies(entry);
        Growth(entry);
        Memory(entry);
        Choices(entry);
        Keeper();
        Console.WriteLine($"YOTD_WRITE_FREE_OK checks={checks}");
        return 0;
    }

    /// <summary>An object file as the game lays one out: header (start, heading), blocks 0-11 empty, block 12 the records and
    /// 10,240 spare bytes, block 13 each record's own data (a creature's 32 bytes hold its home x, y, z and a pointer to its
    /// own path a little further in), block 14 empty, the fix-ups (every record's +0x00, the inner pointers).</summary>
    internal static byte[] Logic(Vector3f start, int heading, IReadOnlyList<(int Class, Vector3f At, int Value, bool Creature)> objects)
    {
        List<byte> b = [];
        W32(b, (int)(start.X * 16)); W32(b, (int)(start.Y * 16)); W32(b, (int)(start.Z * 16)); b.AddRange([0, 0, (byte)heading, 0]);
        while (b.Count < 0x30) b.Add(0);
        for (int k = 0; k < 12; k++) { W32(b, 8); W32(b, 0); }
        int recordsAt = b.Count + 8, ownAt = recordsAt + 0x58 * objects.Count + YearOfTheDragonLogicFile.SpareRoom;
        W32(b, 8 + 0x58 * objects.Count + YearOfTheDragonLogicFile.SpareRoom); W32(b, objects.Count);
        List<int> fixups = [];
        List<byte> own = [];
        List<(int Word, int Target)> inner = [];
        foreach (var o in objects)
        {
            byte[] r = new byte[0x58];
            int data = ownAt + 4 + own.Count;
            BinaryPrimitives.WriteInt32LittleEndian(r, data);
            fixups.Add(recordsAt + 0x58 * (b.Count - recordsAt) / 0x58);
            int x = (int)(o.At.X * 16), y = (int)(o.At.Y * 16), z = (int)(o.At.Z * 16);
            BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(0x0C), x); BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(0x10), y); BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(0x14), z);
            BinaryPrimitives.WriteUInt16LittleEndian(r.AsSpan(0x36), (ushort)o.Class);
            var kind = YearOfTheDragonClasses.Find(o.Class).Kind;
            r[0x3B] = (byte)(kind is "gem" or "container" ? 125 : 127); r[0x50] = (byte)o.Value;
            b.AddRange(r);
            if (o.Creature)
            {
                W32(own, x); W32(own, y); W32(own, z); W32(own, data + 16 - 0); inner.Add((data + 12, data + 16));
                W32(own, x + 100); W32(own, y); W32(own, z); W32(own, 0);
            }
            else { for (int i = 0; i < 6; i++) W32(own, 0); }
        }
        // The fix-ups name each record's +0x00 (at its place in block 12).
        fixups = [.. Enumerable.Range(0, objects.Count).Select(i => recordsAt + 0x58 * i)];
        b.AddRange(new byte[YearOfTheDragonLogicFile.SpareRoom]);
        W32(b, 4 + own.Count); b.AddRange(own);
        W32(b, 8); W32(b, 0);
        fixups.AddRange(inner.Select(p => p.Word));
        W32(b, fixups.Count);
        foreach (int f in fixups) W32(b, f);
        while (b.Count % 0x800 != 0) b.Add(0);
        return [.. b];
    }

    /// <summary>A level entry (the synthetic one of the tab's reader) with object files the writer can read.</summary>
    internal static byte[] Level(YearOfTheDragonLevel level, int subAreas)
    {
        byte[] entry = AreasFree.Entry(subAreas);
        var subs = YearOfTheDragonAreaData.Subfiles(entry, level.Name);
        Dictionary<int, byte[]> logic = new()
        {
            [3] = Logic(new(1100, 2100, 400), 64, [(0x001, new(1050, 2050, 360), 5, false), (0x0C9, new(1300, 2050, 360), 10, false), (0x3F3, new(1200, 2200, 360), 0, false),
                (0x0F1, new(1250, 2300, 360), 0, true), (0x001, new(1150, 2350, 360), 2, false), (0x084, new(1350, 2350, 360), 0, false)]),
        };
        for (int n = 1; n <= subAreas; n++)
            logic[3 + 2 * n] = Logic(new(1100, 2100, 400), 64, [(0x0C9, new(5100, 6100, 600), 2, false), (YearOfTheDragonAreaData.StartClass, new(5050, 6050, 540), 0, false), (0x0F1, new(5200, 6200, 600), 0, true)]);
        return YearOfTheDragonLevelWriter.Relayout(entry, subs, logic, level.Name);
    }

    static byte[] Logic(byte[] entry, YearOfTheDragonLevel level, int area)
    {
        var subs = YearOfTheDragonAreaData.Subfiles(entry, level.Name);
        var (o, s) = subs[new YearOfTheDragonArea(level, area).LogicSubfile];
        return entry.AsSpan(o, s).ToArray();
    }

    static IReadOnlyList<YotdAreaObject> Objects(byte[] entry, YearOfTheDragonLevel level, int area) =>
        YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(level, area), entry).Objects;

    static YotdAreaEdits Edits(int area = 0, YearOfTheDragonLevel? level = null) => new() { Level = (level ?? Villa).Index, Area = area };

    static void EditsFile()
    {
        var edits = new YotdEdits();
        var area = edits.For(new YearOfTheDragonArea(Villa, 1));
        area.Move(3, new(10, 20, 30)); area.Add(1, new(1, 2, 3), 64, 5, fromLevel: 1, fromArea: 0);
        Check(edits.Find(1, 1) == area && edits.Find(1, 0) == null && area.Added[0] is { FromLevel: 1, FromArea: 0, Copied: false }, "an area's edits are found by level and area; a copy names where it comes from");
        var same = edits.For(new YearOfTheDragonArea(Villa, 0)).Add(2, new(1, 2, 3), 0, fromLevel: 1, fromArea: 0);
        Check(same.Copied && same.FromLevel == null, "a copy from its own area names no other place");
        Check(Throws<InvalidOperationException>(() => area.SetStart(new(1, 1, 1), 0)), "a sub-area has no start the editor moves");
        string path = Path.Combine(Path.GetTempPath(), "yotd-write-free-" + Guid.NewGuid().ToString("N"), YotdEdits.FileName);
        try
        {
            edits.Write(path);
            var back = YotdEdits.Read(path);
            Check(back.ToJson() == edits.ToJson() && back.Areas.Count == 2 && back.Areas[0].AreaName == "Sunny Villa" && back.Areas[1].AreaName == "Sunny Villa – sub-area 1",
                "the edits file reads back as written (names for people reading it)");
            File.WriteAllText(path, """{"version":1,"areas":[{"level":1,"area":3}]}""");
            Check(Refused(() => YotdEdits.Read(path), "area 3 of Sunny Villa"), "an area the level does not have is refused");
            File.WriteAllText(path, """{"version":1,"areas":[{"level":40,"area":0}]}""");
            Check(Refused(() => YotdEdits.Read(path), "level 40"), "a level the game does not have is refused");
            Check(YotdEdits.Read(path + ".missing").IsEmpty, "no file: no edits");
        }
        finally { Directory.Delete(Path.GetDirectoryName(path)!, true); }
        Check(YotdEdits.WorkspacePath("/p") == Path.Combine("/p", "_local", "yotd", "yotd-edits.json"), "kept in the project under _local/yotd");
    }

    static bool Throws<T>(Action a) where T : Exception { try { a(); return false; } catch (T) { return true; } }

    static void LogicRoundTrip(byte[] entry)
    {
        foreach (int area in new[] { 0, 1, 2 })
        {
            byte[] logic = Logic(entry, Villa, area);
            var file = YearOfTheDragonLogicFile.Parse(logic, "test");
            Check(file.Build().AsSpan().SequenceEqual(logic) && file.Blocks.Count == 15 && file.SpareBytes == YearOfTheDragonLogicFile.SpareRoom,
                $"area {area}'s object file parses into 15 blocks and rebuilds byte for byte");
        }
        var none = YearOfTheDragonLevelWriter.Apply(Villa, entry, [], null);
        Check(ReferenceEquals(none.Entry, entry) && none.Gems == none.ReleaseGems && none.ReleaseGems == 5 + 10 + 2 + 2 + 2, "no edits: the entry as it was; the level's placed gems counted over every area");
        Check(Refused(() => YearOfTheDragonLevelWriter.Apply(Speedway, entry, [], null), "sub-areas"), "an entry with other sub-areas than the release's is refused");
    }

    static void InPlace(byte[] entry)
    {
        var e = Edits();
        e.Move(0, new(1060, 2070, 365)); e.Turn(0, 100); e.SetGemValue(1, 25);
        var r = YearOfTheDragonLevelWriter.Apply(Villa, entry, [e], null);
        var o = Objects(r.Entry, Villa, 0);
        Check(o[0].Position == new Vector3f(1060, 2070, 365) && o[0].Heading == 100 && o[1].Byte50 == 25, "a move, a turn and a gem value are written into the records");
        Check(r.Entry.Length == entry.Length && r.Gems == r.ReleaseGems + 15 && r.Areas.Single().Gems == 5 + 25 + 2, "the gem sum follows the new value");
        Check(Refused(() => YearOfTheDragonExport.CheckGems(r), "add up to 36, not 21"), "an unbalanced level is refused with its sums");
        int changed = Enumerable.Range(0, entry.Length).Count(i => entry[i] != r.Entry[i]);
        Check(changed is > 0 and <= 12, $"only the changed bytes differ ({changed})");

        var bad = Edits(); bad.Change(2).GemValue = 5;
        Check(Refused(() => YearOfTheDragonLevelWriter.Apply(Villa, entry, [bad], null), "holds no gems"), "a gem value on an object that holds none is refused");
        var far = Edits(); far.Move(0, new(-5, 0, 0));
        Check(Refused(() => YearOfTheDragonLevelWriter.Apply(Villa, entry, [far], null), "outside the level"), "a place outside the object grid is refused");
        var none = Edits(); none.Move(9, new(1, 1, 1));
        Check(Refused(() => YearOfTheDragonLevelWriter.Apply(Villa, entry, [none], null), "no object 9"), "an object the area does not place is refused");

        var gone = Edits(); gone.Remove(0); gone.Remove(3);
        r = YearOfTheDragonLevelWriter.Apply(Villa, entry, [gone], null);
        byte[] logic = Logic(r.Entry, Villa, 0);
        var file = YearOfTheDragonLogicFile.Parse(logic, "t");
        var (at, _) = file.Block(YearOfTheDragonLogicFile.ObjectBlock);
        byte[] gem = logic.AsSpan(at + 8, 0x58).ToArray(), frog = logic.AsSpan(at + 8 + 3 * 0x58, 0x58).ToArray();
        Check(gem[0x48] == YearOfTheDragonLevelWriter.RemovedState && I32(gem, 0x14) == 360 * 16 - YearOfTheDragonLevelWriter.RemovedDrop && r.Areas[0].Gems == 10 + 2,
            "a removed gem keeps its number, takes the collected state and drops below the level (no longer counted)");
        int home = I32(frog, 0);
        int px = I32(frog, 0x0C), py = I32(frog, 0x10); float reach = Spyro.Editor.Core.Spyro2.Spyro2TerrainCompiler.ParkBeside;
        var others = new[] { 1, 2, 4, 5 }.Select(k => (X: I32(logic, at + 8 + k * 0x58 + 0x0C) / 16f, Y: I32(logic, at + 8 + k * 0x58 + 0x10) / 16f)).ToList();
        Check(frog[0x48] == YearOfTheDragonLevelWriter.RemovedState && I32(logic, home) == px && I32(logic, home + 4) == py
            && others.All(o => MathF.Max(MathF.Abs(o.X - px / 16f), MathF.Abs(o.Y - py / 16f)) >= reach - 1) && others.Min(o => MathF.Max(MathF.Abs(o.X - px / 16f), MathF.Abs(o.Y - py / 16f))) <= reach + 1,
            "a removed creature is sent away whole (its record and the home its own data keeps, to a place beside the ground) and put away, so its code never runs");

        var start = Edits(); start.SetStart(new(1111, 2222, 444), 200);
        r = YearOfTheDragonLevelWriter.Apply(Villa, entry, [start], null);
        var main = YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(Villa, 0), r.Entry);
        Check(main.Start == new Vector3f(1111, 2222, 444) && main.StartHeading == 200, "Spyro's start is the main area's header");
        var subStart = Edits(1); subStart.Start = new YotdStartChange { Position = new(1, 1, 1) };
        Check(Refused(() => YearOfTheDragonLevelWriter.Apply(Villa, entry, [subStart], null), "only Sunny Villa's main area"), "a sub-area's start is refused in words");
    }

    /// <summary>An animal the area's keeper brings back to life (class 0x3EA, its own data's first word the animal's class) is put
    /// away under a class nothing in the game knows: kept as a frog, the keeper linked it into the object grid a second time and
    /// Sunny Villa never opened (black screen, emulator 2026-11-29). An animal no keeper looks after keeps its class.</summary>
    static void Keeper()
    {
        // Main area: a frog (0), the keeper of frogs (1), a second frog (2), a gem (3); the keeper's own data names the frog class.
        byte[] main = Logic(new(1100, 2100, 400), 64, [(0x0F1, new(1250, 2300, 360), 0, true), (YearOfTheDragonLevelWriter.KeeperClass, new(1200, 2200, 360), 0, false),
            (0x0F1, new(1300, 2300, 360), 0, true), (0x001, new(1050, 2050, 360), 5, false)]);
        var mainFile = YearOfTheDragonLogicFile.Parse(main, "k");
        var (objectsAt, _) = mainFile.Block(YearOfTheDragonLogicFile.ObjectBlock);
        BinaryPrimitives.WriteInt32LittleEndian(main.AsSpan(I32(main, objectsAt + 8 + YotdAreaObject.RecordBytes)), 0x0F1);
        byte[] baseEntry = AreasFree.Entry(0);
        byte[] entry = YearOfTheDragonLevelWriter.Relayout(baseEntry, YearOfTheDragonAreaData.Subfiles(baseEntry, Speedway.Name), new Dictionary<int, byte[]> { [3] = main }, Speedway.Name);
        var gone = Edits(0, Speedway); gone.Remove(0);
        var r = YearOfTheDragonLevelWriter.Apply(Speedway, entry, [gone], null);
        byte[] logic = Logic(r.Entry, Speedway, 0);
        var (at, _) = YearOfTheDragonLogicFile.Parse(logic, "k").Block(YearOfTheDragonLogicFile.ObjectBlock);
        int Cls(int i) => BinaryPrimitives.ReadUInt16LittleEndian(logic.AsSpan(at + 8 + i * YotdAreaObject.RecordBytes + 0x36));
        byte State(int i) => logic[at + 8 + i * YotdAreaObject.RecordBytes + 0x48];
        Check(State(0) == YearOfTheDragonLevelWriter.RemovedState && Cls(0) == YearOfTheDragonForeign.FreeClasses[^1] && Cls(1) == YearOfTheDragonLevelWriter.KeeperClass && Cls(2) == 0x0F1 && State(2) == 0,
            $"a removed frog the keeper brings back to life is put away under a class nothing knows (0x{Cls(0):X}); the keeper and the other frog are kept");
        var both = Edits(0, Speedway); both.Remove(0); both.Remove(1);
        r = YearOfTheDragonLevelWriter.Apply(Speedway, entry, [both], null);
        logic = Logic(r.Entry, Speedway, 0);
        Check(Cls(0) == 0x0F1 && State(0) == YearOfTheDragonLevelWriter.RemovedState, "with its keeper taken out too, a removed frog keeps its class (nothing brings it back)");
        // The put-away class is one no other object of the area uses (objects of other games take theirs from the start).
        var withForeign = Edits(0, Speedway); withForeign.Remove(2);
        withForeign.Add(3, new(1060, 2060, 360), 0).Patch = new YotdRecordPatch(YearOfTheDragonForeign.FreeClasses[^1], false);
        r = YearOfTheDragonLevelWriter.Apply(Speedway, entry, [withForeign], null);
        logic = Logic(r.Entry, Speedway, 0);
        Check(Cls(2) == YearOfTheDragonForeign.FreeClasses[^2] && Cls(4) == YearOfTheDragonForeign.FreeClasses[^1], "a put-away frog never takes a class an object of another game has in the area");
    }

    static void Copies(byte[] entry)
    {
        // A copy of a gem and of the creature in the main area.
        var e = Edits();
        e.Add(0, new(1400, 2400, 360), 10); e.Add(3, new(1500, 2500, 360), 20);
        var r = YearOfTheDragonLevelWriter.Apply(Villa, entry, [e], null);
        var o = Objects(r.Entry, Villa, 0);
        Check(o.Count == 8 && o[6] is { Class: 0x001, Byte50: 5, Heading: 10 } && o[6].Position == new Vector3f(1400, 2400, 360) && o[7] is { Class: 0x0F1 },
            "copies follow the placed objects with their class, value, place and heading");
        Check(r.Gems == r.ReleaseGems + 5, "a copied gem counts");
        byte[] logic = Logic(r.Entry, Villa, 0);
        var file = YearOfTheDragonLogicFile.Parse(logic, "t");
        var (at, _) = file.Block(YearOfTheDragonLogicFile.ObjectBlock);
        var (ownAt, ownLength) = file.Block(YearOfTheDragonLogicFile.OwnDataBlock);
        int copy = I32(logic, at + 8 + 7 * 0x58), source = I32(logic, at + 8 + 3 * 0x58);
        Check(file.Fixups.Contains(at + 8 + 6 * 0x58) && file.Fixups.Contains(at + 8 + 7 * 0x58) && copy > ownAt && copy < ownAt + ownLength && copy != source,
            "each copy's record has a fix-up and its own data, copied into block 13");
        Check(I32(logic, copy + 12) == copy + 16 && file.Fixups.Contains(copy + 12) && I32(logic, source + 12) == source + 16,
            "a pointer inside the copied own data points into the copy (and has a fix-up); the original's still points into its own");
        Check(file.SpareBytes == YearOfTheDragonLogicFile.SpareRoom, "the area keeps its 10,240 bytes of dynamic slots");
        Check(file.Fixups.All(f => f < file.FixupsAt) && file.Fixups.All(f => I32(logic, f) >= 0 && I32(logic, f) < file.FixupsAt), "every fix-up names a pointer into the file");

        // From the level's sub-area 1: its vase into the main area (the level runs vases; the main area has no vase model).
        var fromSub = Edits(); fromSub.Add(0, new(1300, 2300, 360), 0, fromLevel: 1, fromArea: 1);
        Check(Refused(() => YearOfTheDragonLevelWriter.Apply(Villa, entry, [fromSub], null), "does not hold its model"), "a kind whose model this area doesn't hold is refused");
        // The main area's vase into sub-area 1 (which holds the vase's model): a copy with its own data.
        var intoSub = Edits(1); intoSub.Add(1, new(5150, 6150, 600), 0, fromLevel: 1, fromArea: 0);
        r = YearOfTheDragonLevelWriter.Apply(Villa, entry, [intoSub], null);
        var sub = Objects(r.Entry, Villa, 1);
        Check(sub.Count == 4 && sub[3] is { Class: 0x0C9, Byte50: 10 } && sub[3].Position == new Vector3f(5150, 6150, 600) && r.Gems == r.ReleaseGems + 10,
            "an object from another area of the level comes in where this area can draw it");
        // From another level: a gem of Mushroom Speedway into Sunny Villa (the level has gems and the area their model).
        byte[] speedway = Level(Speedway, 0);
        var fromOther = Edits(); fromOther.Add(4, new(1000, 2000, 360), 0, fromLevel: Speedway.Index, fromArea: 0);
        r = YearOfTheDragonLevelWriter.Apply(Villa, entry, [fromOther], null, l => l == Speedway ? speedway : throw new InvalidOperationException());
        Check(Objects(r.Entry, Villa, 0)[6] is { Class: 0x001, Byte50: 2 }, "an object of another level comes in as a copy");
        // Eggs: moved, never taken out or copied (the game counts each level's eggs).
        var egg = Edits(); egg.Move(5, new(1360, 2360, 360));
        Check(Objects(YearOfTheDragonLevelWriter.Apply(Villa, entry, [egg], null).Entry, Villa, 0)[5].Position == new Vector3f(1360, 2360, 360), "an egg can be moved");
        egg.Remove(5);
        Check(Refused(() => YearOfTheDragonLevelWriter.Apply(Villa, entry, [egg], null), "not taken out"), "an egg can't be taken out");
        var eggCopy = Edits(); eggCopy.Add(5, new(1400, 2400, 360), 0);
        Check(Refused(() => YearOfTheDragonLevelWriter.Apply(Villa, entry, [eggCopy], null), "not copied"), "an egg can't be copied");
        Check(Refused(() => YearOfTheDragonLevelWriter.Apply(Villa, entry, [fromOther], null), "open the Year of the Dragon disc"), "another level's object needs the disc");
        // A kind the level never runs (its code is in another level's overlay) is refused.
        byte[] other = Level(Speedway, 0);
        var logicOther = Logic(new(1, 1, 1), 0, [(0x2D0, new(10, 10, 10), 0, false)]);
        other = YearOfTheDragonLevelWriter.Relayout(other, YearOfTheDragonAreaData.Subfiles(other, "x"), new Dictionary<int, byte[]> { [3] = logicOther }, "x");
        var ladybird = Edits(); ladybird.Add(0, new(1000, 2000, 360), 0, fromLevel: Speedway.Index, fromArea: 0);
        Check(Refused(() => YearOfTheDragonLevelWriter.Apply(Villa, entry, [ladybird], null, _ => other), "has no Ladybird anywhere"), "a kind the level's own code can't run is refused");

        // 255: gems, holders and eggs only among an area's first 255 objects.
        var many = Edits();
        for (int i = 0; i < 249; i++) many.Add(2, new(1000 + i, 2000, 360), 0);
        many.Add(0, new(1000, 2100, 360), 0);   // object 255
        Check(Refused(() => YearOfTheDragonLevelWriter.Apply(Villa, entry, [many], null), "first 255"), "a gem numbered 255 or more is refused");
    }

    static void Growth(byte[] entry)
    {
        var e = Edits();
        for (int i = 0; i < 40; i++) e.Add(3, new(1000 + 10 * i, 2600, 360), 0);
        var before = YearOfTheDragonAreaData.Subfiles(entry, "x");
        var r = YearOfTheDragonLevelWriter.Apply(Villa, entry, [e], null);
        var after = YearOfTheDragonAreaData.Subfiles(r.Entry, "x");
        Check(after[3].Size > before[3].Size && after[3].Size % 0x800 == 0 && r.MemoryGrowth == after[3].Size - before[3].Size, $"the object file grows by whole sectors ({before[3].Size:N0} → {after[3].Size:N0})");
        Check(after[4].Offset == before[4].Offset + (after[3].Size - before[3].Size) && Enumerable.Range(4, after.Length - 4).All(k => after[k].Size == before[k].Size && (after[k].Size == 0 || r.Entry.AsSpan(after[k].Offset, after[k].Size).SequenceEqual(entry.AsSpan(before[k].Offset, before[k].Size)))),
            "the sub-files after it move up whole, and the table says where");
        Check(I32(r.Entry, 0xA4) == I32(entry, 0xA4) && YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(Villa, 0), r.Entry).FindModel(0x001) != null,
            "the main area's model registrations still name its models");
        Check(YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(Villa, 2), r.Entry).Objects.Count == 3 && Objects(r.Entry, Villa, 0).Count == 46, "every area still reads");
        Check(Refused(() => YearOfTheDragonLevelWriter.Apply(Villa, entry, [e], memoryRoom: 1000), "no memory left"), "growth past the level's memory room is refused in words");
        Check(YearOfTheDragonLevelWriter.Apply(Villa, entry, [e], memoryRoom: r.MemoryGrowth + YearOfTheDragonLevelWriter.MemoryMargin).Entry.Length == r.Entry.Length, "growth within the room is written");
    }

    static void Memory(byte[] entry)
    {
        byte[] exe = new byte[YearOfTheDragonMemory.BufferTableOffset + 64];
        exe[YearOfTheDragonMemory.BufferTableOffset + Villa.Index] = 112;
        byte[] shared = new byte[8]; BinaryPrimitives.WriteInt32LittleEndian(shared, 0x226F0);
        Check(YearOfTheDragonMemory.LowerBuffer(exe, shared, Villa) == 0x801A2508 && YearOfTheDragonMemory.LowerBuffer(exe, shared, Villa, new YearOfTheDragonArea(Villa, 1)) == 0x801A4508,
            "the lower drawing buffer as the release's (0x801A2508; a sub-area's 8 KB higher)");
        int margin = YearOfTheDragonLevelWriter.MemoryMargin;
        Check(YearOfTheDragonMemory.DrawingSize(112, margin + 2047) == 112 &&
            YearOfTheDragonMemory.DrawingSize(112, margin + 2048) == 113 &&
            YearOfTheDragonMemory.DrawingSize(112, margin + 65536) == 144 &&
            YearOfTheDragonMemory.DrawingSize(149, margin + 65536) == 149,
            "new ground grows both frame lists together, keeping the level margin and larger native buffers");
        var subs = YearOfTheDragonAreaData.Subfiles(entry, "x");
        long main = YearOfTheDragonMemory.LogicAddress(0x1000, entry, subs, new YearOfTheDragonArea(Villa, 0));
        long expected = YearOfTheDragonMemory.OverlayAddress + 0x1000 + YearOfTheDragonMemory.Kept(entry.AsSpan(subs[1].Offset, subs[1].Size)) + subs[2].Size;
        Check(main == expected, "the main area's object file loads after the overlay, the ground as kept and the models");
        // A model file ending in a picture: the object file loads over the picture's pixels.
        byte[] pictured = (byte[])entry.Clone();
        int m = subs[2].Offset, record = 4;
        BinaryPrimitives.WriteInt32LittleEndian(pictured.AsSpan(m), record);
        foreach (var (k, v) in new[] { (8, 16), (12, 16), (16, 0x20) }) BinaryPrimitives.WriteInt32LittleEndian(pictured.AsSpan(m + record + k), v);
        Check(YearOfTheDragonMemory.LogicAddress(0x1000, pictured, subs, new YearOfTheDragonArea(Villa, 0)) == expected - subs[2].Size + record + 0x10 + 0x20,
            "with a picture at the end of the models the object file loads at its pixels");
        int room = YearOfTheDragonMemory.Room(exe, shared, 0x1000, Villa, entry);
        Check(room > 0 && room < 0x200000, $"the room is what lies between ({room:N0} bytes)");
    }

    static void Choices(byte[] entry)
    {
        var own = YearOfTheDragonObjectChoices.For(Villa, entry, 0, Villa, entry, 0);
        Check(own.Count == 5 && own.All(c => c.Refusal == null == (c.Kind != "egg")) && own.First(c => c.Class == 0x001) is { Placed: 2, FirstObject: 0 }, "this area's own kinds: one row each, all but the egg can be copied");
        var fromSub = YearOfTheDragonObjectChoices.For(Villa, entry, 0, Villa, entry, 1);
        Check(fromSub.All(c => c.Class != YearOfTheDragonAreaData.StartClass) && fromSub.First(c => c.Class == 0x0C9).Refusal!.Contains("model") && fromSub.Count == 2,
            "from a sub-area: the start is never offered, a kind without its model here is refused");
        var intoSub = YearOfTheDragonObjectChoices.For(Villa, entry, 1, Villa, entry, 0);
        Check(intoSub.First(c => c.Class == 0x0C9).Refusal == null && intoSub.First(c => c.Class == 0x001).Refusal!.Contains("model"), "into a sub-area: its own models decide");
    }
}
