using System.Buffers.Binary;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Random homeworlds in Year of the Dragon without a disc (<see cref="YearOfTheDragonHomeworlds"/>): the executable's
/// return places (where Spyro walks out to coming back out of each level, by the level's slot, and back from the boss) read,
/// written and refused as the game keeps them, written only after the checked code; level ids and slots; a homeworld's fixed
/// places carried onto a new ground as rigid pieces (its doorway with the people and gates at it, the boss's place), the
/// return places carried with them; objects at one spot kept together; Random Game's "homeworlds too".</summary>
static class HomeworldsFree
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
    static bool Near(float a, float b, float within = 0.6f) => MathF.Abs(a - b) <= within;
    static readonly YearOfTheDragonLevel Sunrise = YearOfTheDragonLevels.All[0], Villa = YearOfTheDragonLevels.All[1], Midnight = YearOfTheDragonLevels.All[27];
    static readonly byte[] Slots = [0, 0, 1, 2, 3, 4, 5, 0, 0, 0, 6, 7, 8, 9, 10, 11, 0, 0, 0, 12, 13, 14, 15, 16, 17, 0, 0, 0, 18, 19, 20, 21, 22, 23, 0, 0, 24];

    public static int Run()
    {
        Tables();
        Places();
        Anchoring();
        RandomGame();
        Console.WriteLine($"YOTD_HOMEWORLDS_FREE_OK checks={checks}");
        return 0;
    }

    /// <summary>An executable laid out as the release's where the return places lie: the slots, Sunny Villa's place
    /// (1707.25, 2922.5, 1248.5) facing 216, Sheila's Alp's, and Sunrise Spring's boss place (4570, 2007, 1318).</summary>
    static byte[] Exe()
    {
        byte[] exe = new byte[0x5D000];
        Slots.CopyTo(exe, YearOfTheDragonHomeworlds.Offset(YearOfTheDragonHomeworlds.SlotTable));
        int place = YearOfTheDragonHomeworlds.Offset(YearOfTheDragonHomeworlds.PlaceTable), heading = YearOfTheDragonHomeworlds.Offset(YearOfTheDragonHomeworlds.HeadingTable);
        foreach (var (slot, x, y, z, h) in new[] { (0, 6829, 11690, 4994, 216), (5, 9180, 15508, 5338, 191) })
        {
            BinaryPrimitives.WriteInt16LittleEndian(exe.AsSpan(place + 8 * slot), (short)x); BinaryPrimitives.WriteInt16LittleEndian(exe.AsSpan(place + 8 * slot + 2), (short)y);
            BinaryPrimitives.WriteInt16LittleEndian(exe.AsSpan(place + 8 * slot + 4), (short)z); exe[heading + slot] = (byte)h;
        }
        int boss = YearOfTheDragonHomeworlds.Offset(YearOfTheDragonHomeworlds.BossTable);
        foreach (var (k, v) in new[] { (0, 4570 * 16), (1, 2007 * 16), (2, 1318 * 16), (3, 2048) }) BinaryPrimitives.WriteInt32LittleEndian(exe.AsSpan(boss + 4 * k), v);
        return exe;
    }

    static void Tables()
    {
        byte[] exe = Exe();
        Check(YearOfTheDragonHomeworlds.ReturnOf(exe, Villa) is var (at, h, flag) && Near(at.X, 1707.25f, 0.01f) && Near(at.Y, 2922.5f, 0.01f) && Near(at.Z, 1248.5f, 0.01f) && h == 216 && flag == 0,
            "Sunny Villa's return place is read from its slot (16-bit quarters of world units) with its heading");
        Check(YearOfTheDragonHomeworlds.ReturnOf(exe, YearOfTheDragonLevels.All[6]) is var (sheila, sh, _) && Near(sheila.X, 2295) && sh == 191, "Sheila's Alp's is slot 5");
        Check(YearOfTheDragonHomeworlds.ReturnOf(exe, YearOfTheDragonLevels.All[7]) == null && YearOfTheDragonHomeworlds.ReturnOf(exe, YearOfTheDragonLevels.All[8]) == null && YearOfTheDragonHomeworlds.ReturnOf(exe, Sunrise) == null,
            "a boss, Sparx's level and a homeworld have no return place of their own");
        Check(YearOfTheDragonHomeworlds.BossReturnOf(exe, Sunrise) is var (b, bh) && Near(b.X, 4570) && Near(b.Z, 1318) && bh == 2048 && YearOfTheDragonHomeworlds.BossReturnOf(exe, Villa) == null,
            "the homeworld's boss place is read (world words, the game's heading word)");
        byte[] other = (byte[])exe.Clone(); other[YearOfTheDragonHomeworlds.Offset(YearOfTheDragonHomeworlds.SlotTable) + 2] = 9;
        Check(Refused(() => YearOfTheDragonHomeworlds.ReturnOf(other, Villa), "differ from the USA Rev 1"), "an executable whose slots are not the release's is refused");
        byte[] w = (byte[])exe.Clone();
        BinaryPrimitives.WriteInt16LittleEndian(w.AsSpan(YearOfTheDragonHomeworlds.Offset(YearOfTheDragonHomeworlds.PlaceTable) + 6), 1);
        YearOfTheDragonHomeworlds.Write(w, [1, 40000, 60000, 20000, 77]);
        Check(YearOfTheDragonHomeworlds.ReturnOf(w, Villa) is var (wa, wh, wf) && Near(wa.X, 2500) && Near(wa.Y, 3750) && Near(wa.Z, 1250) && wh == 77 && wf == 0,
            "a return place is written as the game keeps it, Spyro walking out to it (Evening Lake's jump-down word cleared)");
        YearOfTheDragonHomeworlds.Write(w, [0, 16000, 32000, 8000, 2048 | 30]);
        Check(YearOfTheDragonHomeworlds.BossReturnOf(w, Sunrise) is var (wb, wbh) && Near(wb.X, 1000) && Near(wb.Y, 2000) && Near(wb.Z, 500) && wbh == (2048 | 30), "and the boss place");
        Check(Refused(() => YearOfTheDragonHomeworlds.Write(w, [7, 1, 1, 1, 0]), "no return place") && Refused(() => YearOfTheDragonHomeworlds.Write(w, [1, -400, 1, 1, 0]), "outside the game's space")
            && Refused(() => YearOfTheDragonHomeworlds.Write(w, [1, 1, 1]), "not laid out"), "a place for a level without one, outside the game's space, or laid out wrong is refused");
        var edits = new YotdEdits();
        Check(ReferenceEquals(YearOfTheDragonHomeworlds.Executable(exe, edits), exe), "without new homeworld grounds the executable is the same array");
        edits.For(new YearOfTheDragonArea(Sunrise, 0)).NewGround = new YotdNewGround { Level = 0, Sectors = [1], Returns = [[1, 40000, 60000, 20000, 77], [0, 16000, 32000, 8000, 0]] };
        byte[] built = YearOfTheDragonHomeworlds.Executable(exe, edits);
        var changed = Enumerable.Range(0, exe.Length).Where(i => built[i] != exe[i]).ToList();
        Check(!ReferenceEquals(built, exe) && changed.Count > 0 && changed.All(i => 0x80010000u + (uint)(i - 0x800) > YearOfTheDragonSongs.ChecksummedCodeEnd)
            && YearOfTheDragonHomeworlds.ReturnOf(built, Villa)!.Value.Heading == 77 && YearOfTheDragonHomeworlds.ReturnOf(exe, Villa)!.Value.Heading == 216,
            "a new homeworld ground's return places go into a copy of the executable, every byte after the code the game checks");
    }

    static void Places()
    {
        Check(YearOfTheDragonHomeworlds.IndexOfId(11) == 1 && YearOfTheDragonHomeworlds.IndexOfId(16) == 6 && YearOfTheDragonHomeworlds.IndexOfId(21) == 10 && YearOfTheDragonHomeworlds.IndexOfId(36) == 24
            && YearOfTheDragonHomeworlds.IndexOfId(46) == 33 && YearOfTheDragonHomeworlds.IndexOfId(50) == 36 && YearOfTheDragonHomeworlds.IndexOfId(10) == null && YearOfTheDragonHomeworlds.IndexOfId(59) == null,
            "doorway records' level ids are level indices (Super Bonus Round 50)");
        Check(YearOfTheDragonHomeworlds.LevelsOf(Sunrise).Select(l => l.Index).SequenceEqual([1, 2, 3, 4, 5, 6]) && YearOfTheDragonHomeworlds.LevelsOf(Midnight).Select(l => l.Index).SequenceEqual([28, 29, 30, 31, 32, 33, 36])
            && YearOfTheDragonHomeworlds.HomeOf(YearOfTheDragonLevels.All[36]).Index == 27, "a homeworld's doorway levels are those with a return place (Midnight Mountain's seventh the Super Bonus Round)");
        Check(YearOfTheDragonHomeworlds.Places(Sunrise) == 7 && YearOfTheDragonHomeworlds.Places(Midnight) == 7 && YearOfTheDragonHomeworlds.Places(Villa) == 0,
            "a homeworld's random level keeps a place for each doorway and one for the way back from its boss");
        var a = new YearOfTheDragonHomeworlds.Anchor(new(0, 0, 100), 100, 0, new(1000, 1000, 500), 500, 64);
        Check(a.Map(new(100, 0, 120)) is var m && Near(m.X, 1000) && Near(m.Y, 1100) && Near(m.Z, 520) && a.MapHeading(10) == 74 && a.MapHeading(250) == 58,
            "a fixed place is carried as one rigid piece, turned by the change of its way out, at its new floor");
    }

    /// <summary>A synthetic Sunrise Spring: Sunny Villa's own doorway (its record), Moneybags beside it, a doorway marker in
    /// it, a gem and an unseen helper near it, a two-part balloon and an egg on its stand elsewhere, a sign by the boss place.</summary>
    static void Anchoring()
    {
        byte[] entry = AreasFree.Entry(0);
        var subs = YearOfTheDragonAreaData.Subfiles(entry, Sunrise.Name);
        var logic = new Dictionary<int, byte[]>
        {
            [3] = WriteFree.Logic(new(2400, 1000, 1112), 64, [(0x0C6, new(1700, 2900, 1240), 0, true), (YearOfTheDragonTerrainCompiler.DoorwayMarker, new(1620, 3057, 1290), 0, false),
                (0x001, new(1650, 3000, 1240), 5, false), (0x3F8, new(1600, 3000, 1240), 0, false), (0x204, new(4054, 2622, 1328), 0, false), (0x202, new(4054, 2622, 1328), 0, false),
                (0x3D7, new(1631, 3904, 1472), 0, false), (0x084, new(1631, 3904, 1440), 0, false), (0x145, new(4467, 1933, 1296), 0, false)]),
        };
        entry = YearOfTheDragonLevelWriter.Relayout(entry, subs, logic, Sunrise.Name);
        var data = YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(Sunrise, 0), entry);
        Check(data.Objects.Count == 9, "the synthetic homeworld reads back");
        // Its ground file with a doorway table: Sunny Villa's record.
        var villa = YearOfTheDragonTerrainCompiler.Terrain(Villa, RandomFree.Level());
        int sky = BinaryPrimitives.ReadInt32LittleEndian(villa.Rest);
        byte[] table = new byte[8 + 68];
        BinaryPrimitives.WriteInt32LittleEndian(table, table.Length); BinaryPrimitives.WriteInt32LittleEndian(table.AsSpan(4), 1);
        int[] own = [1568, 3023, 1225, 1568, 3023, 1314, 1620, 3059, 1369, 1673, 3096, 1314, 1673, 3096, 1225];
        for (int k = 0; k < 15; k++) BinaryPrimitives.WriteInt32LittleEndian(table.AsSpan(8 + 4 * k), own[k] * 16);
        BinaryPrimitives.WriteInt32LittleEndian(table.AsSpan(8 + 64), 11 << 16);
        byte[] rest = [.. villa.Rest.AsSpan(0, sky), .. table, .. villa.Rest.AsSpan(sky)];
        var file = YearOfTheDragonTerrainFile.Parse([.. villa.TextureBlock, .. villa.SectorBlock, .. villa.KindBlock, .. villa.AnimationBlock, .. villa.Words, .. villa.CollisionBlock, .. rest], "test");
        Check(file.PortalLevel(0) == 11, "a doorway record names its level's id");
        var outline = file.PortalOutline(0);
        var door = new YotdDoorway(0, 0, new(1620, 3060, 1290), 1225, 1369, 0, outline);
        // Two doorways one over the other, their middles nearer to the other's marker (Evening Lake's Honey Speedway and Bentley's
        // Outpost): a marker goes with the doorway to the level it names; without its own word to the nearest.
        byte[] pair = new byte[8 + 2 * 68];
        table.CopyTo(pair, 0); table.AsSpan(8).CopyTo(pair.AsSpan(8 + 68));
        BinaryPrimitives.WriteInt32LittleEndian(pair, pair.Length); BinaryPrimitives.WriteInt32LittleEndian(pair.AsSpan(4), 2);
        BinaryPrimitives.WriteInt32LittleEndian(pair.AsSpan(8 + 68 + 64), 12 << 16);
        var two = YearOfTheDragonTerrainFile.Parse([.. villa.TextureBlock, .. villa.SectorBlock, .. villa.KindBlock, .. villa.AnimationBlock, .. villa.Words, .. villa.CollisionBlock, .. villa.Rest.AsSpan(0, sky), .. pair, .. villa.Rest.AsSpan(sky)], "test");
        YotdDoorway[] stacked = [door, new(1, 0, new(1620, 3060, 2090), 2025, 2169, 1, outline)];
        int marker = data.Objects.First(o => o.Class == YearOfTheDragonTerrainCompiler.DoorwayMarker).Index;
        Check(YearOfTheDragonTerrainCompiler.MarkerDoorways(data.Objects, stacked, two, new Dictionary<int, int[]> { [marker] = [12] }) is { Count: 1 } byName && byName[marker] == 1
            && YearOfTheDragonTerrainCompiler.MarkerDoorways(data.Objects, stacked, two, new Dictionary<int, int[]> { [marker] = [11] })[marker] == 0
            && YearOfTheDragonTerrainCompiler.MarkerDoorways(data.Objects, stacked, two, new Dictionary<int, int[]> { [marker] = [77] })[marker] == 0
            && YearOfTheDragonTerrainCompiler.MarkerDoorways(data.Objects, stacked, two, new Dictionary<int, int[]>())[marker] == 0,
            "a doorway's marker (its level's name, the eggs it needs) goes with the doorway to the level it names, not the nearest");
        // The new opening: 1,000 units over, turned a quarter (its way out 216 + 64).
        IReadOnlyList<Vector3f> moved = [.. outline.Select(p => new Vector3f(2620 + (3059.5f - p.Y), 2000 + (p.X - 1620.5f), p.Z - 200))];
        var openings = new Dictionary<int, (Vector3f At, int Heading, IReadOnlyList<Vector3f> Outline)> { [0] = (new(2620, 2000, 1090), (216 + 64) & 0xFF, moved) };
        byte[] exe = Exe();
        Check(Refused(() => YearOfTheDragonHomeworlds.Anchors(Sunrise, data, file, exe, [door], openings, null), "no place for the way back from its boss"),
            "a homeworld's random level without a place for the way back from its boss (nor a start) is refused");
        var (_, byStart, _) = YearOfTheDragonHomeworlds.Anchors(Sunrise, data, file, exe, [door], openings, null, (new Vector3f(5000, 5000, 700), 64));
        Check(byStart.Single(r => r.Level == 0) is var bs && Near(bs.At.X, 5000, 1) && Near(bs.At.Y, 5000, 1) && (bs.Heading & 0xFF) == 64 && Near(bs.Front.X, 5000) && Near(bs.Front.Z, 700 + bs.Above),
            "without a place of its own the way back from the boss goes by Spyro's start (Midnight Mountain's seven doorways take every place)");
        var (attached, returns, notes) = YearOfTheDragonHomeworlds.Anchors(Sunrise, data, file, exe, [door], openings, new DoorwaySpot(new(6000, 6000, 800), 0, true));
        var back = returns.Single(r => r.Level == 1);
        // Sunny Villa's place lay 160 in front of its doorway's bottom middle: it still does, turned with the doorway.
        var (target, _, _) = YearOfTheDragonHomeworlds.ReturnOf(exe, Villa)!.Value;
        float before = MathF.Sqrt((target.X - 1620.5f) * (target.X - 1620.5f) + (target.Y - 3059.5f) * (target.Y - 3059.5f));
        float after = MathF.Sqrt((back.At.X - 2620) * (back.At.X - 2620) + (back.At.Y - 2000) * (back.At.Y - 2000));
        Check(Near(before, after, 1) && back.Heading == (216 + 64 & 0xFF) && Near(back.At.Z, target.Z - 200, 1) && Near(back.Above, target.Z - 1225, 1) && back.Above is >= YearOfTheDragonHomeworlds.WalkOutLow and <= YearOfTheDragonHomeworlds.WalkOutHigh,
            "Sunny Villa's return place moves with its doorway: as far in front, turned with it, as high over its floor");
        Check(Near(MathF.Sqrt((back.Front.X - 2620) * (back.Front.X - 2620) + (back.Front.Y - 2000) * (back.Front.Y - 2000)), YearOfTheDragonHomeworlds.FrontDistance, 1)
            && (back.Front.X - 2620) * MathF.Cos((216 + 64 & 0xFF) / 256f * MathF.PI * 2) + (back.Front.Y - 2000) * MathF.Sin((216 + 64 & 0xFF) / 256f * MathF.PI * 2) > 160,
            "and where the game's own place has no floor, it goes straight out in front of the doorway");
        var boss = returns.Single(r => r.Level == 0);
        Check(Near(boss.At.X, 6000, 1) && Near(boss.At.Y, 6000, 1) && (boss.Heading & 0xFF) == 128 && (boss.Heading & ~0xFF) == 2048, "the boss place moves to its own place (the heading word's other bits kept)");
        Check(attached.ContainsKey(0) && attached[0].Heading == (data.Objects[0].Heading + 64 & 0xFF) && !attached.ContainsKey(1) && !attached.ContainsKey(2) && !attached.ContainsKey(3),
            "Moneybags beside the doorway moves with it; its marker, a gem and an unseen helper there do not (they have their own places)");
        Check(attached.ContainsKey(8) && !attached.ContainsKey(4) && notes.Count == 1, "a sign by the boss place moves with it; a balloon far from both does not");
        var stacks = YearOfTheDragonHomeworlds.Stacks(data.Objects, attached.Keys.ToHashSet());
        Check(stacks.Count == 2 && stacks[5] == 4 && stacks[6] == 7, "the balloon stays together and the lowest egg supports its cover above ground");
        var loose = YearOfTheDragonHomeworlds.Stacks(data.Objects, new HashSet<int> { 6 });
        Check(!loose.ContainsKey(7), "a removed leader cannot carry the pickup back to its original coordinates");
    }

    static void RandomGame()
    {
        var o = new YotdRandomGameOptions { Game = new RandomGameOptions { Seed = 5 } };
        Check(!YotdRandomGame.Plan(o).Any(p => YotdRandomGame.IsHomeworld(p.Level)) && YotdRandomGame.Kept(Sunrise)!.Contains("homeworlds too"),
            "without \"homeworlds too\" the homeworlds stay, saying how to make them anew");
        var home = YotdRandomGame.Plan(o with { Homeworlds = true });
        Check(home.Where(p => YotdRandomGame.IsHomeworld(p.Level)).Select(p => p.Level.Index).SequenceEqual([0, 9, 18, 27]) && home.Where(p => YotdRandomGame.IsHomeworld(p.Level)).All(p => p.Way == YotdRandomGameWay.NewGround && p.Ground.Size == LevelSize.Medium)
            && home.Count == YotdRandomGame.Plan(o).Count + 4, "with it the four homeworlds get new grounds too (medium, room for their doorways)");
        Check(!YotdRandomGame.Plan(o with { Homeworlds = true, NewGrounds = false }).Any(p => YotdRandomGame.IsHomeworld(p.Level))
            && YotdRandomGame.Plan(o with { Homeworlds = true, Game = o.Game with { Levels = [0, 1] } }).Select(p => p.Level.Index).SequenceEqual([0, 1]),
            "a homeworld is only made anew with a new ground, and only when ticked");
        Check(YotdRandomGameRecord.From(o with { Homeworlds = true }).Options().Homeworlds && !YotdRandomGameRecord.From(o).Options().Homeworlds, "the game's record keeps the choice");
    }
}
