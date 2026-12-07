using System.Buffers.Binary;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Logic;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Randomizer logic, stage 2, for Year of the Dragon without a disc: sub-area doorways on a new ground (their
/// conditions from the map, the portal rows a new ground keeps, every area's copy of a portal written), the door code that
/// keeps a friend's or Moneybags' condition (run on the test R3000), and the Random Game's checker on made games (tasks that
/// work or keep their level's own ground, doorways missing, the fix loop keeping a level's own ground, the route).</summary>
static class LogicStageFree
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

    public static int Run()
    {
        Gates();
        Rows();
        Patch();
        DoorCode();
        Tasks();
        Checker();
        Console.WriteLine($"YOTD_LOGIC_STAGE2_FREE_OK checks={checks}");
        return 0;
    }

    /// <summary>The conditions the map gives the doorways into sub-areas.</summary>
    static void Gates()
    {
        var map = LogicMap.Load("yotd");
        Check(YearOfTheDragonSubDoorways.Key(L(15)) == "sgtbyrdsbase" && YearOfTheDragonSubDoorways.Key(L(1)) == "sunnyvilla", "level keys as the map names them");
        Check(YearOfTheDragonSubDoorways.GateOf(L(1), 1, map) == (0xC0 | 6), "Sunny Villa's Sheila door: Sheila's Alp's first egg");
        Check(YearOfTheDragonSubDoorways.GateOf(L(1), 2, map) == YearOfTheDragonSubDoorways.NoGate, "Sunny Villa's skate park: open");
        Check(YearOfTheDragonSubDoorways.GateOf(L(3), 1, map) == (0xC0 | 15) && YearOfTheDragonSubDoorways.GateOf(L(3), 2, map) == (0x80 | 4), "Molten Crater: Sgt. Byrd's door, the thieves' gate (Moneybags row 4)");
        Check(YearOfTheDragonSubDoorways.GateOf(L(10), 2, map) == (0x80 | 3) && YearOfTheDragonSubDoorways.GateOf(L(19), 2, map) == (0x80 | 10) && YearOfTheDragonSubDoorways.GateOf(L(12), 1, map) == (0x80 | 1),
            "Icy Peak's rink (row 3), Frozen Altars' hockey (row 10), Spooky Swamp's door (row 1)");
        Check(YearOfTheDragonSubDoorways.GateOf(L(21), 2, map) == (0xC0 | 33) && YearOfTheDragonSubDoorways.GateOf(L(13), 2, map) == (0xC0 | 24), "Agent 9's and Bentley's doors");
        int gated = YearOfTheDragonLevels.All.Sum(l => Enumerable.Range(1, YearOfTheDragonAreas.SubAreaCount(l)).Count(a => YearOfTheDragonSubDoorways.GateOf(l, a, map) != YearOfTheDragonSubDoorways.NoGate));
        Check(gated == 16, $"16 doorways with a condition in the game ({gated})");
        Check(YearOfTheDragonSubDoorways.GateWords(0xC0 | 6).Contains("Sheila's Alp") && YearOfTheDragonSubDoorways.GateWords(0x84).Contains("moltencrater") && YearOfTheDragonSubDoorways.GateWords(0xFF) == "open", "conditions in words");
        Check(YearOfTheDragonSubDoorways.MoneybagsRows.Count == 12 && YearOfTheDragonSubDoorways.MoneybagsRows.Values.Distinct().Count() == 12 && map.Costs.All(c => YearOfTheDragonSubDoorways.MoneybagsRows.ContainsKey(c.Id)),
            "every Moneybags price of the map has its row in the game's table");
    }

    static int[] Words(Vector3f box, Vector3f back, int to, int partner) =>
        [(int)(box.X * 16), (int)(box.Y * 16), (int)(box.Z * 16), 1024, 819, 8, (int)(back.X * 16), (int)(back.Y * 16), (int)(back.Z * 16), 2560, 2560, 8, partner, to, 4096, 2000, 0, 0, -1];

    /// <summary>A doorway's rows: Spyro comes back out in front of the opening on its floor, facing out; the trigger box in
    /// the opening, turned so its length runs the way in; refused with no floor in front.</summary>
    static void Rows()
    {
        var door = new YotdSubDoor(112, 1, new(5235, 4008, 1248), 121, Words(new(5553, 3952, 1248), new(5474, 3959, 1248), 1, 113));
        Check(door.Box == new Vector3f(5553, 3952, 1248), "the trigger box's middle from words 0-2");
        var plan = new YearOfTheDragonSubDoorways.Plan(door, new(2000, 2000, 500), 64, 64, 190, 0, 22, 0xC6);
        Vector3f? Flat(float x, float y, float z) => new Vector3f(x, y, 500);
        var rows = YearOfTheDragonSubDoorways.Rows([plan], p => p, 0, Flat, "Test");
        var r = rows[0];
        Check(r.Length == 19 && r[0] == 1, "one row of 19 words, for sub-area 1");
        // In: 64 (+y); out: 192 (-y). Back out 190 in front: (2000, 1810), 22 over the floor.
        Check(r[1] == 2000 * 16 && r[2] == 1810 * 16 && r[3] == (500 + 22) * 16 && r[4] == 192, $"Spyro comes back out 190 in front, facing out ({r[1] / 16},{r[2] / 16},{r[3] / 16} h{r[4]})");
        Check(r[5] == 2000 * 16 && r[6] == 2000 * 16 && r[7] == 500 * 16 && r[10] == 192, "the trigger box stands in the opening, turned against the way in (256 - 64)");
        Check(r[8] == (int)(YearOfTheDragonSubDoorways.BoxDepth * 16) && r[9] == 64 * 16, "its half length the box's depth, its half width the opening's");
        Check(r[11] == 2000 * 16 && r[12] == (2000 - (int)YearOfTheDragonSubDoorways.BackOut) * 16 && r[14] == 2560 && r[15] == 2560 && r[16] == 192, "the second box in front, square, as large as the game's");
        Check(r[17] == 4096 && r[18] == 0xC6, "the reach kept (at least 2,000) and the condition carried");
        var turned = YearOfTheDragonSubDoorways.Rows([plan], p => new Vector3f(p.X + 100, p.Y + 50, p.Z), 64, Flat, "Test")[0];
        Check(turned[4] == 0 && turned[10] == 128 && turned[5] == 2100 * 16 && turned[6] == 2050 * 16, "turned a quarter with the ground: the way in 128, out 0, the box turned 128");
        Check(Refused(() => YearOfTheDragonSubDoorways.Rows([plan], p => p, 0, (x, y, z) => null, "Test"), "no floor in front of the doorway"), "refused: no floor to come back out onto");
        Vector3f? Cliff(float x, float y, float z) => y < 1900 ? new Vector3f(x, y, 300) : new Vector3f(x, y, 500);
        Check(Refused(() => YearOfTheDragonSubDoorways.Rows([plan], p => p, 0, Cliff, "Test"), "no floor in front"), "refused: the floor in front drops away (more than 64 down)");
        var near = YearOfTheDragonSubDoorways.Rows([plan], p => p, 0, (x, y, z) => y < 1830 ? null : new Vector3f(x, y, 500), "Test")[0];
        Check(near[2] == 1850 * 16, "nearer (150) when the floor ends sooner");
    }

    /// <summary>An object file with portals, and every copy of the moved portal written; the others kept.</summary>
    static void Patch()
    {
        List<byte> b = [];
        void W(int v) { Span<byte> t = stackalloc byte[4]; BinaryPrimitives.WriteInt32LittleEndian(t, v); b.AddRange(t.ToArray()); }
        for (int i = 0; i < 0x30; i++) b.Add(0);
        for (int k = 0; k < 12; k++) { W(8); W(0); }
        (int Own, int To)[] portals = [(0, 1), (0, 2), (1, 0)];
        int recordsAt = b.Count + 8, n = portals.Length + 1;
        int ownAt = recordsAt + 0x58 * n;
        W(8 + 0x58 * n); W(n);
        for (int i = 0; i < n; i++)
        {
            byte[] r = new byte[0x58];
            BinaryPrimitives.WriteInt32LittleEndian(r, i < portals.Length ? ownAt + 4 + 76 * i : ownAt + 4 + 76 * 2);
            BinaryPrimitives.WriteUInt16LittleEndian(r.AsSpan(0x36), (ushort)(i < portals.Length ? YearOfTheDragonSubDoorways.PortalClass : 0x15B));
            BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(0x0C), 16000 + i); r[0x50] = 0xFF;
            b.AddRange(r);
        }
        W(4 + 76 * portals.Length);
        foreach (var (own, to) in portals) foreach (int w in Words(new(100, 100, 100), new(90, 100, 100), to, 0).Select((v, k) => k == 16 ? own : v)) W(w);
        W(8); W(0);
        W(n); for (int i = 0; i < n; i++) W(recordsAt + 0x58 * i);
        byte[] logic = [.. b];
        var found = YearOfTheDragonSubDoorways.Portals(logic, "Test");
        Check(found.Count == 3 && found[0].Words[YearOfTheDragonSubDoorways.WTo] == 1 && found[2].Words[YearOfTheDragonSubDoorways.WOwn] == 1, "the file's portals and their words");
        Check(YearOfTheDragonSubDoorways.Doors(logic, "Test") is { Count: 2 } doors && doors[0].Area == 1 && doors[1].Area == 2, "the main area's doorways into sub-areas 1 and 2 (the one standing in sub-area 1 is not one)");
        int[] row = [2, 32000, 33000, 8000, 77, 31000, 30000, 7900, 768, 1024, 200, 31500, 30500, 7900, 2560, 2560, 200, 4096, 0x84];
        byte[] main = (byte[])logic.Clone(), sub = (byte[])logic.Clone();
        Check(YearOfTheDragonSubDoorways.Patch(main, "Test", [row], main: true) == 1 && YearOfTheDragonSubDoorways.Patch(sub, "Test", [row], main: false) == 1, "one copy written in each area's file");
        var after = YearOfTheDragonSubDoorways.Portals(main, "Test")[1];
        int rec = after.RecordAt;
        Check(BinaryPrimitives.ReadInt32LittleEndian(main.AsSpan(rec + 0x0C)) == 32000 && BinaryPrimitives.ReadInt32LittleEndian(main.AsSpan(rec + 0x14)) == 8000 && main[rec + 0x46] == 77,
            "the record: where Spyro comes back out and his heading");
        Check(after.Words.Take(12).SequenceEqual(row.Skip(5).Take(12)) && after.Words[YearOfTheDragonSubDoorways.WReach] == 4096 && after.Words[YearOfTheDragonSubDoorways.WTo] == 2 && after.Words[YearOfTheDragonSubDoorways.WPartner] == 0,
            "the boxes and the reach written; the partner and the way kept");
        Check(main[rec + YearOfTheDragonSubDoorways.GateByte] == 0x84 && sub[YearOfTheDragonSubDoorways.Portals(sub, "Test")[1].RecordAt + YearOfTheDragonSubDoorways.GateByte] == 0xFF,
            "the condition only in the main area's copy");
        var others = YearOfTheDragonSubDoorways.Portals(main, "Test");
        Check(others[0].Words.SequenceEqual(found[0].Words) && others[2].Words.SequenceEqual(found[2].Words), "the other portals kept");
        Check(Refused(() => YearOfTheDragonSubDoorways.Patch((byte[])logic.Clone(), "Test", [[2, 1, 2]], true), "not laid out"), "refused: a row of the wrong length");
    }

    /// <summary>The door code: one sector at the overlay's end, the portal class sent through it; run on the test R3000 it
    /// goes on to the game's portal code only when the condition is met.</summary>
    static void DoorCode()
    {
        const uint Base = YearOfTheDragonDoorGates.OverlayBase, Portal = Base + 0x2000;
        byte[] overlay = new byte[0x3000];
        uint end = Base + 0x2F00, table = Base + 0x1800;
        BinaryPrimitives.WriteUInt32LittleEndian(overlay.AsSpan(4), end);
        BinaryPrimitives.WriteUInt32LittleEndian(overlay.AsSpan(8), table);
        for (int c = 0; c < 1024; c++) BinaryPrimitives.WriteUInt32LittleEndian(overlay.AsSpan(0x1800 + 4 * c), (c == YearOfTheDragonSubDoorways.PortalClass ? Portal : c == 1 ? 0x80075000u : 0u) ^ end);
        Check(!YearOfTheDragonDoorGates.Carries(overlay), "the release's overlay carries no door code");
        byte[] added = YearOfTheDragonDoorGates.AddToOverlay(overlay, "Test");
        Check(added.Length == overlay.Length + YearOfTheDragonDoorGates.Sector && YearOfTheDragonDoorGates.Carries(added), "one sector added, the code's mark first");
        uint at = Base + (uint)overlay.Length;
        var after = YearOfTheDragonForeignWriter.ClassTable(added, "Test", out _);
        Check(after[YearOfTheDragonSubDoorways.PortalClass] == at + 4 && after[1] == 0x80075000u, "the portal class runs the door code; the others keep theirs");
        Check(YearOfTheDragonDoorGates.AddToOverlay(added, "Test").AsSpan().SequenceEqual(added), "added once only");
        bool threw = false;
        try { YearOfTheDragonDoorGates.AddToOverlay(overlay.AsSpan(0, 0x2F80).ToArray(), "Test"); } catch (InvalidDataException) { threw = true; }
        Check(threw, "an overlay that is not whole sectors is refused");
        var words = YearOfTheDragonDoorGates.Program(at, Portal);
        bool Runs(byte gate, Action<ObjectivesCpu> set)
        {
            var cpu = new ObjectivesCpu();
            cpu.Put(at, words);
            cpu.Stubs[Portal] = null;
            const uint Record = 0x80100000;
            cpu.SetByte(Record + YearOfTheDragonSubDoorways.GateByte, gate);
            set(cpu);
            cpu.Regs[4] = Record;
            cpu.Call(at + 4);
            return cpu.Calls.Any(c => c.At == Portal && c.A0 == Record);
        }
        Check(Runs(0xFF, _ => { }), "no condition: the game's portal code runs (with the portal)");
        Check(!Runs(0xC6, _ => { }), "Sheila's Alp's first egg missing: the portal does nothing");
        Check(Runs(0xC6, c => c.SetByte(YearOfTheDragonDoorGates.EggBits + 6, 1)), "Sheila's Alp's first egg in: the portal takes Spyro");
        Check(!Runs(0xC6, c => c.SetByte(YearOfTheDragonDoorGates.EggBits + 6, 2)) && !Runs(0xC6, c => c.SetByte(YearOfTheDragonDoorGates.EggBits + 7, 1)), "another egg of hers or of another level does not open it");
        Check(!Runs(0x84, _ => { }), "Moneybags not paid (row 4): shut");
        Check(Runs(0x84, c => c.SetByte(YearOfTheDragonDoorGates.PriceTable + 4 * 4 + 2, 1)), "Moneybags paid (row 4): open");
        Check(!Runs(0x84, c => c.SetByte(YearOfTheDragonDoorGates.PriceTable + 4 * 3 + 2, 1)), "another row paid does not open it");
        Check(YearOfTheDragonDoorGates.Needed(new YotdNewGround { SubDoors = [[1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0xC6]] })
            && !YearOfTheDragonDoorGates.Needed(new YotdNewGround { SubDoors = [[2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0xFF]] }) && !YearOfTheDragonDoorGates.Needed(null),
            "the code goes in only when a doorway keeps a condition");
    }

    /// <summary>What each level's tasks do on a new ground.</summary>
    static void Tasks()
    {
        var map = LogicMap.Load("yotd");
        Check(YearOfTheDragonRandomGameLogic.KeepsOwnGround(L(2), map) is { } cloud && cloud.Contains("clouds"), "Cloud Spires keeps its own ground: the bellows blow its own ground's clouds");
        Check(YearOfTheDragonRandomGameLogic.Tasks["cloudspires.egg0"].Evidence!.Contains("0x80021EFC"), "with the code that says so");
        Check(YearOfTheDragonRandomGameLogic.KeepsOwnGround(L(1), map) == null && YearOfTheDragonRandomGameLogic.KeepsOwnGround(L(3), map) == null, "Sunny Villa's and Molten Crater's first eggs work on a new ground (played)");
        Check(YearOfTheDragonRandomGameLogic.Tasks["sunnyvilla.egg0"].Evidence!.Contains("emulator") && YearOfTheDragonRandomGameLogic.Tasks["moltencrater.egg0"].On == YotdTaskOnNewGround.Works, "with the play that says so");
        Check(YearOfTheDragonRandomGameLogic.KeepsOwnGround(L(20), map) == null, "Lost Fleet: nothing on its main ground relies on it");
        Check(YearOfTheDragonRandomGameLogic.KeepsOwnGround(L(4), map) is { } seals && seals.Contains("hasn't been played"), "Seashell Shore: the seals' task untried");
        Check(YearOfTheDragonRandomGameLogic.KeepsOwnGround(L(22), map)!.Contains("steps") && YearOfTheDragonRandomGameLogic.KeepsOwnGround(L(28), map)!.Contains("bridge") && YearOfTheDragonRandomGameLogic.KeepsOwnGround(L(29), map)!.Contains("Tomb"),
            "Moneybags' gates made of ground: Charmed Ridge's steps, Crystal Islands' bridge, Desert Ruins' tomb");
        Check(YearOfTheDragonRandomGameLogic.KeepsOwnGround(L(13), map) is { } bamboo && (bamboo.Contains("drawbridge") || bamboo.Contains("thief")), "Bamboo Terrace: the pandas' drawbridge and its thief");
        Check(YearOfTheDragonRandomGameLogic.KeepsOwnGround(L(27), map) is { } mm && (mm.Contains("thief") || mm.Contains("chase")), $"Midnight Mountain: its thief and Moneybags' chase ({YearOfTheDragonRandomGameLogic.KeepsOwnGround(L(27), map)})");
        Check(YearOfTheDragonRandomGameLogic.KeepsOwnGround(L(18), map) is { } lake && lake.Contains("rocket"), "Evening Lake: only its rocket (all its eggs lie on the ground)");
        Check(YearOfTheDragonRandomGameLogic.KeepsOwnGround(L(6), map) != null, "Sheila's Alp: the goats' errands untried");
        var none = new LogicLocation("x.egg", "x.main", new Dictionary<string, int> { ["egg"] = 1 }, LogicNeed.Nothing);
        Check(YearOfTheDragonRandomGameLogic.TaskOf(none, "free") == null && YearOfTheDragonRandomGameLogic.TaskOf(none, "sub") == null, "an egg lying on the ground or in a sub-area: no task");
        Check(YearOfTheDragonRandomGameLogic.TaskOf(none, "thief")!.On == YotdTaskOnNewGround.OwnGround && YearOfTheDragonRandomGameLogic.TaskOf(none, "person")!.On == YotdTaskOnNewGround.Untried,
            "a thief's run is its ground's; a person's errand untried until played");
    }

    static YotdNewGround Ground(int level, params int[] subAreas) => new()
    {
        Name = "test", Level = level, Sectors = [1, 2, 3, 4], Collision = [1, 2, 3, 4],
        SubDoors = subAreas.Length == 0 ? null : [.. subAreas.Select(a => new[] { a, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 4096, 0xFF })],
    };

    /// <summary>The checker on made games, and the fix loop.</summary>
    static void Checker()
    {
        var map = LogicMap.Load("yotd");
        var plain = YearOfTheDragonRandomGameLogic.Check(new YotdEdits(), map: map);
        Check(plain.Finishable && plain.Required.Any(g => g.Id == "bonus") && plain.Required.Any(g => g.Id == "buzz") && plain.RequiredLevels.Count > 30, $"the game as shipped can be finished, the Super Bonus Round and Buzz required ({plain.Line})");
        var edits = new YotdEdits();
        edits.For(new YearOfTheDragonArea(L(1), 0)).NewGround = Ground(1, 1, 2);
        edits.For(new YearOfTheDragonArea(L(3), 0)).NewGround = Ground(3, 1, 2);
        edits.For(new YearOfTheDragonArea(L(20), 0)).NewGround = Ground(20, 1, 2);
        var good = YearOfTheDragonRandomGameLogic.Check(edits, map: map);
        Check(good.Finishable && good.Game.Remade.Count == 3, $"new grounds whose doorways stand and whose tasks work: finishable ({good.Line})");
        Check(RandomGameRoute.From(good).Finishable && RandomGameRoute.PathFor("/x", "yotd").EndsWith("random-game-route-yotd.json"), "the route kept as the shared file for Year of the Dragon");
        var old = new YotdEdits();
        old.For(new YearOfTheDragonArea(L(1), 0)).NewGround = Ground(1);
        var lost = YearOfTheDragonRandomGameLogic.Check(old, map: map);
        Check(!lost.Finishable && lost.Offending.Contains("sunnyvilla") && lost.Refusal.Contains("cannot be finished"), $"a ground made before doorways moved: the sub-areas lost, Sunny Villa to blame ({lost.Refusal})");
        Check(YearOfTheDragonRandomGameLogic.Breaks(L(1), old.Find(1, 0)!.NewGround, map).Count(b => b.Id.Contains(">sunnyvilla.sub")) == 2, "both of its doorways named");
        var cloud = new YotdEdits();
        cloud.For(new YearOfTheDragonArea(L(2), 0)).NewGround = Ground(2, 1, 2);
        var stuck = YearOfTheDragonRandomGameLogic.Check(cloud, map: map);
        Check(!stuck.Finishable && stuck.Offending.Contains("cloudspires") && !stuck.Result.Goal("buzz")!.Met, $"Cloud Spires on a new ground: its first egg lost, no balloon, no Buzz ({stuck.Refusal})");
        // The fix loop: another seed would not change a task; the level keeps its own ground.
        var host = new TestHost(cloud);
        var outcome = RandomGameLogic.Fix(host, YearOfTheDragonRandomGameLogic.Rules);
        Check(outcome.Finishable && host.Kept.SequenceEqual(["cloudspires"]) && host.Remade == 0 && outcome.Done.Any(d => d.Contains("Cloud Spires keeps its own ground")), $"fixed by keeping Cloud Spires' own ground ({outcome.Words})");
        var lake = new YotdEdits();
        lake.For(new YearOfTheDragonArea(L(18), 0)).NewGround = Ground(18);
        var rocket = YearOfTheDragonRandomGameLogic.Check(lake, map: map);
        Check(!rocket.Finishable && rocket.Offending.Contains("eveninglake") && !rocket.Result.Goal("scorch")!.Met, "Evening Lake on a new ground: its rocket untried, Scorch not reached");
        var plan = YearOfTheDragonRandomGameLogic.PlanOf(L(18), lake.Find(18, 0)!.NewGround, map).Plan;
        Check(plan.Gates is { } g && g.ContainsKey("rocket:eveninglake>scorchspit") && plan.KeepCosts && plan.Exit == "eveninglake.main", "the rocket's way given its new need as a gate; Moneybags kept");
        Check(YearOfTheDragonRandomGameLogic.LevelOf("sgtbyrdsbase")!.Index == 15 && YearOfTheDragonRandomGameLogic.LevelOf("nowhere") == null, "levels by key");
    }

    sealed class TestHost(YotdEdits edits) : IRandomGameLogicHost
    {
        public List<string> Kept { get; } = [];
        public int Remade;
        public RandomGameLogicGame Logic() => YearOfTheDragonRandomGameLogic.Game(edits);
        public Task<string?> MoveCollectiblesAsync(RandomGameLogicVerdict verdict) => Task.FromResult<string?>(null);
        public Task<string?> RemakeAsync(string level, int attempt, RandomGameLogicVerdict verdict)
        {
            if (YearOfTheDragonRandomGameLogic.LevelOf(level) is { } l && YearOfTheDragonRandomGameLogic.KeepsOwnGround(l) != null) return Task.FromResult<string?>(null);
            Remade++;
            return Task.FromResult<string?>(null);
        }
        public Task<string?> KeepOriginalAsync(string level, RandomGameLogicVerdict verdict)
        {
            var l = YearOfTheDragonRandomGameLogic.LevelOf(level)!;
            edits.Find(l.Index, 0)!.NewGround = null;
            Kept.Add(level);
            return Task.FromResult<string?>($"{l.Name} keeps its own ground.");
        }
    }
}
