using System.Buffers.Binary;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Supercharge tracks and metal chests on the Spyro 2 and Year of the Dragon tabs (source-free): a state's cases
/// copied from a donor's hook with its shared tail and re-aimed (<see cref="StateCopy"/>), the wrappers that send states 61
/// and 25 to the copies and every other state on to the level's own hook (<see cref="SuperchargeProgram"/>), Spyro 2's
/// per-frame routine (a charging Spyro on a track supercharged; a supercharged hit on Sunny Beach's metal box made one it
/// breaks on), Year of the Dragon's metal chest guard, the tracks' runs and the logic rule, and the wiring in the editor's
/// source. The programs run on the test R3000 (FlyInSmoke's), whose load delays caught a real slip.</summary>
internal static class HostedChecks
{
    const uint B = 0x80100000;
    static uint I(int op, int rs, int rt, int imm) => ((uint)op << 26) | ((uint)rs << 21) | ((uint)rt << 16) | ((uint)imm & 0xFFFF);
    static uint R(int rs, int rt, int rd, int sh, int fn) => ((uint)rs << 21) | ((uint)rt << 16) | ((uint)rd << 11) | ((uint)sh << 6) | (uint)fn;
    static uint J(uint t) => 0x08000000u | ((t >> 2) & 0x03FFFFFF);
    static uint Jal(uint t) => 0x0C000000u | ((t >> 2) & 0x03FFFFFF);
    const int V0 = 2, V1 = 3, A0 = 4, T0 = 8, T1 = 9, T2 = 10, S0 = 16, Sp = 29, Ra = 31, At = 1;
    static int Hi(uint a) => (int)((a + 0x8000) >> 16);
    static int Lo(uint a) => (short)(a & 0xFFFF);

    /// <summary>A donor overlay at <see cref="B"/>: one hook function switching on the state word (less 10, under 52) through a
    /// table, case 61 storing 0x61 then going on to a tail shared with another case (which stores 7), case 25 storing 0x25,
    /// the common end; and (with <paramref name="callsOverlay"/>) case 61 calling code of the overlay instead.</summary>
    static (byte[] Code, uint Function) Donor(uint stateWord, uint mark, bool callsOverlay = false, bool readsOwnData = false)
    {
        var w = new List<uint>();
        uint At2(int k) => B + 4 * (uint)k;
        // Function: 0..14
        uint fn = B;
        w.AddRange([I(9, Sp, Sp, -24), I(43, Sp, Ra, 16), I(15, 0, V0, Hi(stateWord)), I(35, V0, V0, Lo(stateWord)), 0,
            I(9, V0, V1, -10), I(11, V1, V0, 52), 0 /* beq v0,zero,DEF */, I(43, Sp, S0, 20), R(0, V1, V0, 2, 0),
            0 /* lui at,hi(T) */, R(At, V0, At, 0, 0x21), 0 /* lw v0,lo(T)(at) */, 0, R(V0, 0, 0, 0, 8), 0]);
        int case61 = w.Count;
        w.AddRange([I(15, 0, T0, Hi(mark)), I(9, 0, T1, 0x61), I(43, T0, T1, Lo(mark)), callsOverlay ? Jal(B + 0x400) : 0, 0, 0 /* j TAIL */, 0]);
        if (readsOwnData) { w[case61 + 3] = I(15, 0, T2, Hi(B + 0x310)); w[case61 + 4] = I(35, T2, T2, Lo(B + 0x310)); }   // lw t2, own data
        int case25 = w.Count;
        w.AddRange([I(15, 0, T0, Hi(mark)), I(9, 0, T1, 0x25), I(43, T0, T1, Lo(mark)), 0 /* j DEF */, 0]);
        int other = w.Count;
        w.AddRange([I(9, 0, T2, 3), 0 /* j DEF */, 0]);
        int tail = w.Count;
        w.AddRange([I(15, 0, T0, Hi(mark + 4)), I(9, 0, T2, 7), I(43, T0, T2, Lo(mark + 4)), 0 /* j DEF */, 0]);
        int def = w.Count;
        w.AddRange([I(35, Sp, Ra, 16), I(35, Sp, S0, 20), R(Ra, 0, 0, 0, 8), I(9, Sp, Sp, 24)]);
        int table = w.Count;
        for (int s = 10; s < 62; s++) w.Add(s == 61 ? At2(case61) : s == 25 ? At2(case25) : s == 40 ? At2(other) : s == 41 ? At2(tail) : At2(def));
        uint T = At2(table);
        w[7] = I(4, V0, 0, (int)(At2(def) - (At2(7) + 4)) / 4);
        w[10] = I(15, 0, At, Hi(T)); w[12] = I(35, At, V0, Lo(T));
        w[case61 + 5] = J(At2(tail));
        w[case25 + 3] = J(At2(def)); w[other + 1] = J(At2(def)); w[tail + 3] = J(At2(def));
        byte[] code = new byte[4 * w.Count + 0x800];
        for (int k = 0; k < w.Count; k++) BinaryPrimitives.WriteUInt32LittleEndian(code.AsSpan(4 * k), w[k]);
        return (code, fn);
    }

    public static int Run(Action<bool, string> check, Action<Action, string> refuse)
    {
        int before = 0;
        const uint State = 0x80070450, Mark = 0x80060000;
        uint? Word(byte[] code, uint a) => a >= B && a + 4 <= B + (uint)code.Length ? BinaryPrimitives.ReadUInt32LittleEndian(code.AsSpan((int)(a - B))) : null;

        // ---- StateCopy: the cases of 61 and 25 copied with the prologue, the shared tail and the common end.
        var (donor, fn) = Donor(State, Mark);
        var sw = StateCopy.Find(a => Word(donor, a), fn);
        check(sw is { K: 10, N: 52 } && StateCopy.Has(sw, 61) && StateCopy.Has(sw, 25) && !StateCopy.Has(sw, 30), "the donor's switch: state less 10 under 52, cases for 61 and 25, none for 30");
        const uint At0 = 0x80200000;
        var copy = StateCopy.Port(a => Word(donor, a), fn, [61, 25], At0, B, B + (uint)donor.Length);
        var cpu = new Cpu();
        cpu.Put(At0, copy.Words);
        cpu.SetWord(State, 61); cpu.SetWord(Mark, 0); cpu.SetWord(Mark + 4, 0);
        cpu.Call(copy.Starts[61]);
        check(cpu.Word(Mark) == 0x61 && cpu.Word(Mark + 4) == 7, "state 61's copy runs its case and the tail it shares with another case, then returns");
        check(cpu.Regs[Sp] == Cpu.Stack, "the copy's end puts the stack back");
        cpu.SetWord(State, 25); cpu.SetWord(Mark, 0); cpu.SetWord(Mark + 4, 0);
        cpu.Call(copy.Starts[25]);
        check(cpu.Word(Mark) == 0x25 && cpu.Word(Mark + 4) == 0, "state 25's copy runs its own case only");
        check(copy.Words.All(w => !(w >> 26 == 2 && (((w & 0x03FFFFFF) << 2) | 0x80000000) is >= B and < 0x80200000)), "no copied jump leads back into the donor's code");
        var (calls, cfn) = Donor(State, Mark, callsOverlay: true);
        refuse(() => StateCopy.Port(a => Word(calls, a), cfn, [61], At0, B, B + (uint)calls.Length), "a case calling the donor's other code is refused");
        var (reads, rfn) = Donor(State, Mark, readsOwnData: true);
        refuse(() => StateCopy.Port(a => Word(reads, a), rfn, [61], At0, B, B + (uint)reads.Length), "a case reading the donor's own data is refused");
        check(StateCopy.Port(a => Word(reads, a), rfn, [61], At0, B, B + (uint)reads.Length, a => a >= B + 0x300 && a < B + 0x400).Words.Length > 0,
            "data every level holds alike (the overlay header) may be read");

        // ---- The wrappers: 61 and 25 to the copies; any other state does what the hook did (Spyro 2: its two first words
        // moved, then the rest of the hook; Year of the Dragon: the hook itself).
        const uint Hook = 0x80300000, Prog = 0x80310000, Seen = 0x80060010;
        uint[] hookCode = [I(15, 0, T2, Hi(Seen)), I(9, 0, T0, 0x77), I(43, T2, T0, Lo(Seen)), R(Ra, 0, 0, 0, 8), 0];
        var (words, wrappers) = SuperchargeProgram.Assemble(a => Word(donor, a),
            [new SuperchargeProgram.Hook(fn, false, Hook, [hookCode[0], hookCode[1]]), new SuperchargeProgram.Hook(fn, true, 0)], State, Prog, B, B + (uint)donor.Length);
        cpu = new Cpu(); cpu.Put(Prog, words); cpu.Put(Hook, hookCode);
        check(BinaryPrimitives.ReadUInt32LittleEndian(BitConverter.GetBytes(words[0])) == SuperchargeProgram.Magic && words[^1] == SuperchargeProgram.EndMark, "the program starts with its magic and ends with its mark");
        cpu.SetWord(State, 61); cpu.Call(wrappers[0]);
        check(cpu.Word(Mark) == 0x61 && cpu.Word(Seen) == 0, "on state 61 the wrapper runs the copy, not the level's hook");
        cpu.SetWord(State, 13); cpu.SetWord(Mark, 0); cpu.Call(wrappers[0]);
        check(cpu.Word(Seen) == 0x77 && cpu.Word(Mark) == 0, "on another state the wrapper does the hook's moved words and the rest of the hook");
        cpu.SetWord(Mark, 0); cpu.Regs[A0] = 25; cpu.SetWord(State, 0);
        var enter = new Cpu(); enter.Put(Prog, words); enter.Regs[A0] = 25; enter.SetWord(State, 25); enter.Call(wrappers[1]);
        check(enter.Word(Mark) == 0x25, "the enter hook's wrapper reads the new state from its argument");
        enter = new Cpu(); enter.Put(Prog, words); enter.Regs[A0] = 7; enter.Call(wrappers[1]);
        check(enter.Word(Mark) == 0, "an enter hook with no own function returns on other states");

        // ---- Another power's states through the same program (superfly: Spyro2Superfly), after this one's wrappers.
        var (asBefore, _) = SuperchargeProgram.Assemble(a => Word(donor, a), [new SuperchargeProgram.Hook(fn, false, Hook, [hookCode[0], hookCode[1]]), new SuperchargeProgram.Hook(fn, true, 0)],
            State, Prog, B, B + (uint)donor.Length, states: SuperchargeProgram.States, magic: SuperchargeProgram.Magic, endMark: SuperchargeProgram.EndMark);
        check(asBefore.SequenceEqual(words), "the supercharge's program is the same word for word");
        const uint Second = 0x80320000;
        var (flying, over) = SuperchargeProgram.Assemble(a => Word(donor, a), [new SuperchargeProgram.Hook(fn, false, Hook, [J(wrappers[0]), 0])], State, Second, B, B + (uint)donor.Length,
            states: [40, 41, 25], magic: Spyro2Superfly.Magic, endMark: Spyro2Superfly.EndMark);
        check(flying[0] == Spyro2Superfly.Magic && flying[^1] == Spyro2Superfly.EndMark, "with marks of its own");
        byte[] bytes = [.. flying.SelectMany(BitConverter.GetBytes)];
        check(SuperchargeProgram.Find(bytes, Spyro2Superfly.Magic) == 0 && SuperchargeProgram.Find(bytes) < 0, "and not taken for the supercharge's");
        foreach (var (state, first, second, hook, what) in new (uint, uint, uint, uint, string)[] { (41, 0, 7, 0, "its second state"), (25, 0x25, 0, 0, "its third"), (61, 0x61, 7, 0, "the supercharge's, through its wrapper"), (13, 0, 0, 0x77, "any other, the level's own hook") })
        {
            var both = new Cpu(); both.Put(Prog, words); both.Put(Second, flying); both.Put(Hook, hookCode);
            both.SetWord(State, state); both.Call(over[0]);
            check(both.Word(Mark) == first && both.Word(Mark + 4) == second && both.Word(Seen) == hook, $"state {state}: {what}");
        }

        // ---- Spyro 2's per-frame routine: tracks and metal boxes.
        var tri = new SuperchargeGround.Triangle(1000, 1000, 1400, 1000, 1000, 1400, 500, 560);
        uint ret = 0x03E00008;
        uint[] routine = Spyro2Supercharge.TrackRoutine(Prog, ret, [tri], boxes: true);
        Cpu Frame(int state, int medium, (int X, int Y, int Z) spyro, params (int Class, int State, uint Hit)[] objects)
        {
            var c = new Cpu(); c.Put(Prog, routine);
            c.SetWord(Spyro2Supercharge.StateWord, (uint)state); c.SetWord(Spyro2Supercharge.Medium, (uint)medium);
            c.SetWord(Spyro2Supercharge.SpyroPosition, (uint)(spyro.X * 16)); c.SetWord(Spyro2Supercharge.SpyroPosition + 4, (uint)(spyro.Y * 16)); c.SetWord(Spyro2Supercharge.SpyroPosition + 8, (uint)(spyro.Z * 16));
            const uint Objects = 0x80150000;
            c.SetWord(Spyro2Supercharge.Objects, Objects); c.SetWord(Objects - 4, (uint)objects.Length);
            for (int k = 0; k < objects.Length; k++)
            {
                uint r = Objects + 0x58 * (uint)k;
                c.SetByte(r + 0x36, (byte)objects[k].Class); c.SetByte(r + 0x37, (byte)(objects[k].Class >> 8)); c.SetByte(r + 0x48, (byte)objects[k].State); c.SetWord(r + 0x18, objects[k].Hit);
            }
            c.Call(Prog);
            return c;
        }
        uint Supercharged(Cpu c) => c.Word(Spyro2Supercharge.GoSupercharged) | c.Word(Spyro2Supercharge.StaySupercharged);
        check(Supercharged(Frame(12, 4, (1100, 1100, 550))) == 1 && Frame(12, 4, (1100, 1100, 550)).Word(Spyro2Supercharge.StaySupercharged) == 1,
            "a charging Spyro on a track gets the supercharge gate's flags");
        check(Supercharged(Frame(12, 4, (1300, 1300, 550))) == 0, "beside the track (outside its triangle): nothing");
        check(Supercharged(Frame(12, 4, (1100, 1100, 900))) == 0, "far above the track: nothing");
        check(Supercharged(Frame(0, 0, (1100, 1100, 550))) == 0 && Supercharged(Frame(12, 1, (1100, 1100, 550))) == 0, "standing, or charging in the air, on it: nothing");
        var boxes = Frame(0, 0, (0, 0, 0), (186, 0, 0x60000), (186, 0, 0x20000), (186, 0xFD, 0x60000), (200, 0, 0x60000));
        uint R0(int k) => boxes.Word(0x80150000 + 0x58 * (uint)k + 0x18);
        check(R0(0) == (0x60000 | Spyro2Supercharge.SuperflameHit), "a metal box a supercharged Spyro hit gets the bit it breaks on (0x100000)");
        check(R0(1) == 0x20000 && R0(2) == 0x60000 && R0(3) == 0x60000, "a charged box, a broken one and another kind stay as they were");
        check(routine.Contains(ret), "the routine ends with the word the level's update ended with");

        // ---- Year of the Dragon's metal chest: its basket code runs with the hit word cleared unless Spyro is supercharged.
        const uint Basket = 0x80250000, Chest = 0x80160000;
        uint[] guard = YearOfTheDragonSupercharge.Guard(Prog, Basket);
        foreach (var (state, keeps) in new[] { (13, false), (61, true), (25, true), (0, false) })
        {
            var c = new Cpu(); c.Put(Prog, guard); c.Stubs[Basket] = null;
            c.SetWord(YearOfTheDragonSupercharge.StateWord, (uint)state); c.SetWord(Chest + 0x18, 0x20000); c.Regs[A0] = Chest;
            c.Call(Prog);
            check(c.Calls.Any(x => x.At == Basket && x.A0 == Chest) && (c.Word(Chest + 0x18) == 0x20000) == keeps,
                $"state {state}: the basket's code runs with the hit {(keeps ? "kept (supercharged)" : "cleared")}");
        }

        // ---- A track's run and the logic rule.
        List<SuperchargeGround.Triangle> ramp = [];
        for (int k = 0; k < 8; k++)
        {
            short y0 = (short)(2000 + 100 * k), y1 = (short)(y0 + 100), z0 = (short)(800 - 30 * k), z1 = (short)(770 - 30 * k);
            ramp.Add(new(1000, y0, 1250, y0, 1000, y1, z1, z0)); ramp.Add(new(1250, y0, 1250, y1, 1000, y1, z1, z0));
        }
        var runs = SuperchargeGround.Runs(ramp);
        check(runs.Count == 1 && runs[0].Top.Z == 800 && runs[0].Foot.Z == 560 && runs[0].Foot.Y > runs[0].Top.Y, "one run, from its top down to its foot");
        check(Math.Abs(runs[0].Chest.Y - (2800 + SuperchargeGround.ChestPastFoot)) < 1 && runs[0].Chest.Z == 560 && runs[0].ChestHeading is >= 60 and <= 68 or >= 188 and <= 196,
            "the chest stands past the run's far end, facing back up it");
        check(SuperchargeRules.HostedMetalChestBreakable(runs, runs[0].Chest) && !SuperchargeRules.HostedMetalChestBreakable(runs, runs[0].Top)
            && !SuperchargeRules.HostedMetalChestBreakable([], runs[0].Chest), "the logic: a chest at a track's foot can be broken; elsewhere, or with no track, not");
        var boxed = new Spyro2LevelEdits { Level = 1, Imported = new() };
        Spyro.Editor.Core.Powers.Spyro2Powers.AddMetalBox(boxed.Imported, runs[0].Chest, 0);
        var other = Spyro.Editor.Core.Powers.Spyro2Powers.AddMetalBox(boxed.Imported, runs[0].Top, 0);
        check(Spyro2Supercharge.TakeOutTrackBoxes(boxed, runs) == 1 && boxed.Imported.Objects.Single().Id == other.Id && Spyro2Supercharge.TakeOutTrackBoxes(boxed, []) == 0,
            "Spyro 2: the metal box at a track's foot goes with the track's ground; one placed elsewhere stays");
        check(SuperchargeGround.Kind.Type == 2 && SuperchargeGround.Kind.Parameters.Count == 0, "supercharge ground is kind type 2 without parameters (as Molten Crater's)");
        check(SuperchargeRules.MetalChestClass(SceneryGame.Spyro2) == 186 && SuperchargeRules.MetalChestClass(SceneryGame.SpyroTheDragon) == 0x191, "the metal chests by game");
        check(SuperchargeRules.Spyro2TracksRefusal(Spyro2Levels.All[7]) is not null && SuperchargeRules.Spyro2TracksRefusal(Spyro2Levels.All[1]) is null, "Spyro 2: no tracks in a speedway, tracks in Glimmer");
        check(SuperchargeRules.YotdTracksRefusal(YearOfTheDragonLevels.All[6]) is not null && SuperchargeRules.YotdTracksRefusal(YearOfTheDragonLevels.All[5]) is not null
            && SuperchargeRules.YotdTracksRefusal(YearOfTheDragonLevels.All[1]) is null, "Year of the Dragon: none for a friend or in a speedway, tracks in Sunny Villa");
        check(Spyro2Supercharge.Supported(1) && !Spyro2Supercharge.Supported(4) && Spyro2Supercharge.Native.SetEquals([2, 4, 7, 14, 18, 19, 24, 25, 28]),
            "Spyro 2: the levels with a supercharge of their own (measured) get none brought");
        check(Spyro.Editor.Core.Powers.PowerSupport.PlaceRefusal(Spyro.Editor.Core.Powers.PowerGame.Spyro2, Spyro.Editor.Core.Powers.PowerKind.Supercharge, 1) is null,
            "a supercharge power-up may go into Glimmer now (its code comes with it)");

        // ---- The wiring, in the editor's own source.
        string root = Root();
        string Src(string path) => File.ReadAllText(Path.Combine(root, path));
        string s2export = Src("src/Spyro.Editor.Core/Spyro2/Spyro2Export.cs"), y3export = Src("src/Spyro.Editor.Core/YearOfTheDragon/YearOfTheDragonExport.cs");
        check(s2export.IndexOf("Spyro2Supercharge.Apply", StringComparison.Ordinal) > s2export.IndexOf("Spyro2SinkDeath.Apply", StringComparison.Ordinal) && s2export.Contains("Spyro2Supercharge.Wanted(level, edits)"),
            "Spyro 2's Create BIN gives the supercharge after the sinking (its wrappers go on to the sinking's)");
        check(y3export.IndexOf("YearOfTheDragonSupercharge.Apply", StringComparison.Ordinal) > y3export.IndexOf("YearOfTheDragonSinkDeath.Apply", StringComparison.Ordinal)
            && y3export.Contains("YearOfTheDragonSupercharge.GuardChests") && y3export.Contains("YearOfTheDragonFlyIn.AddToOverlay"),
            "Year of the Dragon's Create BIN gives the supercharge, guards the metal chests and writes the fly-in");
        string window = Src("src/Spyro.Editor.App/Views/MainWindow.RandomLevel.cs");
        check(!window.Contains("Not on this tab yet: supercharge tracks") && window.Contains("RandomLevelTracksRefusal(spyro2, yotd)"), "the Random Level window offers supercharge tracks on the Spyro 2 and Year of the Dragon tabs");
        check(Src("src/Spyro.Editor.Core/Generation/RandomGame.cs").Contains("SuperchargeRules.Spyro2TracksRefusal") && Src("src/Spyro.Editor.Core/YearOfTheDragon/YearOfTheDragonRandomGame.cs").Contains("SuperchargeRules.YotdTracksRefusal"),
            "both Random Games leave supercharge tracks to the seed");
        check(Src("src/Spyro.Editor.App/Views/MainWindow.Spyro2Scatter.cs").Contains("GiveSpyro2MetalChestsAsync") && Src("src/Spyro.Editor.App/Views/MainWindow.YearOfTheDragonNewGround.cs").Contains("GiveYotdMetalChestsAsync"),
            "Random objects put a metal chest at each track's foot on both tabs");
        string[] y3Views = [.. Directory.GetFiles(Path.Combine(root, "src/Spyro.Editor.App/Views"), "*.cs").Select(File.ReadAllText)];
        check(!y3Views.Any(v => v.Contains("YearOfTheDragonRandomObjects.Unmix(")) && y3Views.Sum(v => v.Split("YotdGroundGoes(level,").Length - 1) == 6
            && Src("src/Spyro.Editor.App/Views/MainWindow.Spyro2NewGround.cs").Split("Spyro2Supercharge.TakeOutTrackBoxes(").Length == 3,
            "wherever a ground goes on either tab, its tracks' metal chests go with it");
        check(Src("src/Spyro.Editor.Core/Spyro2/Spyro2ScatterFloor.cs").Contains("SuperchargeGround.KindType => Ground.Hazard") && Src("src/Spyro.Editor.Core/YearOfTheDragon/YearOfTheDragonNewGroundObjects.cs").Contains("SuperchargeGround.KindType => Spyro2ScatterFloor.Ground.Hazard"),
            "nothing is placed on a track's way down");
        check(Src("src/Spyro.Editor.Core/YearOfTheDragon/YearOfTheDragonRandomGameLogic.cs").Contains("YearOfTheDragonSupercharge.ChestProblem"), "the Year of the Dragon checker asks the metal chest rule");
        check(Src("src/Spyro.Editor.App/Views/MainWindow.YearOfTheDragonForeign.cs").Contains("YotdMetalChestRefusal(key, here)"), "Add Object refuses a metal chest where no supercharge ground is");
        return before;
    }

    static string Root()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d != null && !File.Exists(Path.Combine(d.FullName, "CHANGELOG.md"))) d = d.Parent;
        return d?.FullName ?? Environment.CurrentDirectory;
    }
}
