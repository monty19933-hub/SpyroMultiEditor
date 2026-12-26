using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>A jump table a copied piece of code reads (the table's address in the source overlay's data and its
/// entry count) and the jr that uses it.</summary>
public sealed record Spyro2JumpTable(uint Jr, uint Table, int Count);

/// <summary>A hi/lo address pair in copied code: the lui, the instructions that complete the address from its
/// register, and the full address each forms.</summary>
public sealed record Spyro2AddressPair(uint Lui, IReadOnlyList<(uint At, uint Address)> Uses)
{
    /// <summary>True when the register is set again (or is the assembler temporary, used once) before the code leaves
    /// the straight run that was searched: then no use was missed.</summary>
    public bool Closed { get; init; } = true;
}

/// <summary>What a class's code in one level reaches and needs. <see cref="Code"/>: every instruction address of the
/// source overlay its update case (and spawn case, when <see cref="SpawnCode"/> is asked for) runs, the shared
/// tails it jumps to included; calls into the executable are shared by every level and need nothing.</summary>
public sealed class Spyro2ClassCode
{
    public required int Class { get; init; }
    public required Spyro2Level Level { get; init; }
    public uint? UpdateEntry { get; init; }
    public uint? SpawnEntry { get; init; }
    public required IReadOnlySet<uint> Code { get; init; }
    /// <summary>Functions of the source overlay the code calls (they travel with it).</summary>
    public required IReadOnlySet<uint> OverlayCalls { get; init; }
    public required IReadOnlyList<Spyro2JumpTable> JumpTables { get; init; }
    public required IReadOnlyList<Spyro2AddressPair> Pairs { get; init; }
    /// <summary>Classes the code makes (constant class handed to the spawn function).</summary>
    public required IReadOnlySet<int> Spawns { get; init; }
    /// <summary>Classes the code turns an object into (a constant stored to +0x36).</summary>
    public required IReadOnlySet<int> BecomesClasses { get; init; }
    /// <summary>Classes whose model the code reads straight from the model table.</summary>
    public required IReadOnlySet<int> ModelReads { get; init; }
    public required IReadOnlySet<int> ParticleKinds { get; init; }
    /// <summary>Sound descriptors the code plays by number (0x80050720 with a constant), with the instruction that sets it.</summary>
    public required IReadOnlyList<(uint At, int Sound)> Sounds { get; init; }
    /// <summary>Overlay globals other than the spawn and particle functions that the code calls through.</summary>
    public required IReadOnlySet<uint> OtherGlobals { get; init; }
    /// <summary>Why the code cannot travel (empty: it can).</summary>
    public required IReadOnlyList<string> Problems { get; init; }
    /// <summary>Calls through the spawn function whose class is not a constant.</summary>
    public int UnknownSpawns { get; init; }
    public int Bytes => Code.Count * 4;
}

/// <summary>Follows a level overlay's code the way the CPU would: branches, jumps, jump tables (sltiu on the index, a
/// table address from lui/addu, lw, jr) and calls into the same overlay, stopping at the update function's "next
/// object" label and at returns. A class switch met on the way is not entered: the caller says which of its cases to
/// follow. Also finds the hi/lo address pairs of the code reached (a lui and the addiu/ori/load/store that complete
/// it from the same register, an addu of an index in between allowed).</summary>
public static class Spyro2CodeReach
{
    public const uint ModelTable = 0x80068C94, PlaySound = 0x80050720;

    public sealed class Walk
    {
        public HashSet<uint> Code { get; } = [];
        public HashSet<uint> Calls { get; } = [];
        public List<Spyro2JumpTable> Tables { get; } = [];
        public List<string> Problems { get; } = [];
    }

    /// <summary>Everything reached from <paramref name="roots"/>. Entering <paramref name="sw"/>'s tree start follows
    /// only <paramref name="cases"/> (and the default); any other entry into the tree is a problem. Code of other
    /// overlay functions that is called is walked too (from their entries, as functions).</summary>
    public static Walk Reach(Spyro2Overlay o, IEnumerable<uint> roots, Spyro2Switch? sw, IReadOnlyCollection<int> cases, ISet<uint>? stops = null)
    {
        var walk = new Walk();
        Stack<uint> work = new(roots);
        HashSet<uint> functionsDone = [];
        uint codeEnd = Spyro2Overlay.Base + (uint)o.UsedBytes;
        while (work.Count > 0)
        {
            uint pc = work.Pop();
            for (int guard = 0; guard < 100000; guard++)
            {
                if (walk.Code.Contains(pc) || (stops?.Contains(pc) ?? false)) break;
                if (sw is not null && pc == sw.TreeStart)
                {
                    foreach (int c in cases)
                        if (sw.Cases.TryGetValue(c, out uint e)) work.Push(e);
                        else walk.Problems.Add($"class {c} has no case");
                    work.Push(sw.Default);
                    break;
                }
                if (sw is not null && sw.Tree.Contains(pc)) { walk.Problems.Add($"code at 0x{pc:X8} jumps into the class switch"); break; }
                if (pc < o.CodeStart || pc >= codeEnd) { walk.Problems.Add($"code at 0x{pc:X8} lies outside the program's code"); break; }
                walk.Code.Add(pc);
                uint w = o.Word(pc);
                int op = UniversalMips.Op(w);
                if (op == 3 || (op == 1 && UniversalMips.Rt(w) is 16 or 17))
                {
                    uint t = UniversalMips.BranchTarget(w, pc);
                    if (o.Contains(t))
                    {
                        walk.Calls.Add(t);
                        if (functionsDone.Add(t)) work.Push(t);
                    }
                    pc += 4; continue;
                }
                if (op == 2)
                {
                    Slot(o, walk, pc);
                    uint t = UniversalMips.BranchTarget(w, pc);
                    if (o.Contains(t)) work.Push(t); else walk.Problems.Add($"jump at 0x{pc:X8} leaves the program");
                    break;
                }
                if (UniversalMips.IsPcRelative(w))
                {
                    Slot(o, walk, pc);
                    work.Push(UniversalMips.BranchTarget(w, pc));
                    if (UniversalMips.IsUnconditionalBranch(w)) break;
                    pc += 8; continue;
                }
                if (UniversalMips.IsJr(w))
                {
                    Slot(o, walk, pc);
                    if (w == UniversalMips.JrRa) break;
                    if (Table(o, pc) is { } table)
                    {
                        walk.Tables.Add(table);
                        for (int i = 0; i < table.Count; i++) work.Push(o.Word(table.Table + 4 * (uint)i));
                    }
                    else walk.Problems.Add($"code at 0x{pc:X8} jumps through a register the editor cannot follow");
                    break;
                }
                pc += 4;
            }
        }
        return walk;
    }

    private static void Slot(Spyro2Overlay o, Walk walk, uint pc)
    {
        uint d = o.Word(pc + 4);
        if (UniversalMips.IsBranch(d)) walk.Problems.Add($"a branch at 0x{pc + 4:X8} sits in a delay slot");
        walk.Code.Add(pc + 4);
    }

    /// <summary>A jump table jr: lw rX, lo(rB) with rB = lui hi + addu index, an sltiu on the index giving the count.</summary>
    public static Spyro2JumpTable? Table(Spyro2Overlay o, uint jr)
    {
        // jr rX <- lw rX, off(rB); rB = lui hi (+ addu index), or rB = addu index, rT with rT = lui hi + addiu lo.
        int reg = UniversalMips.Rs(o.Word(jr));
        uint? lwAt = null;
        for (uint a = jr - 4; a >= jr - 0x28 && a >= o.CodeStart; a -= 4)
        {
            uint w = o.Word(a);
            if (UniversalMips.Op(w) == 35 && UniversalMips.Rt(w) == reg) { lwAt = a; break; }
            if (Writes(w, reg)) return null;
        }
        if (lwAt is not { } at) return null;
        uint lw = o.Word(at);
        int b = UniversalMips.Rs(lw);
        uint? hi = null; uint lo = 0; uint from = at;
        for (uint c = at - 4; c >= at - 0x30 && c >= o.CodeStart && hi is null; c -= 4)
        {
            uint u = o.Word(c);
            if (UniversalMips.Op(u) == 15 && UniversalMips.Rt(u) == b) { hi = (uint)UniversalMips.Imm(u) << 16; from = c; break; }
            if (UniversalMips.Op(u) == 0 && UniversalMips.Fn(u) is 0x20 or 0x21 && UniversalMips.Rd(u) == b)
            {
                // One side is the index, the other the table base (lui + addiu), or b itself carries the lui.
                foreach (int side in new[] { UniversalMips.Rs(u), UniversalMips.Rt(u) })
                {
                    if (side == b) continue;
                    for (uint d = c - 4; d >= c - 0x20 && d >= o.CodeStart; d -= 4)
                    {
                        uint v = o.Word(d);
                        if (UniversalMips.Op(v) == 9 && UniversalMips.Rt(v) == side && UniversalMips.Rs(v) == side)
                        {
                            for (uint e2 = d - 4; e2 >= d - 0x20 && e2 >= o.CodeStart; e2 -= 4)
                            {
                                uint x = o.Word(e2);
                                if (UniversalMips.Op(x) == 15 && UniversalMips.Rt(x) == side) { hi = (uint)UniversalMips.Imm(x) << 16; lo = (uint)UniversalMips.SImm(v); from = e2; break; }
                            }
                            break;
                        }
                        if (Writes(v, side)) break;
                    }
                    if (hi is not null) break;
                }
                if (hi is not null) break;
                if (UniversalMips.Rs(u) != b && UniversalMips.Rt(u) != b) return null;
                continue;
            }
            if (Writes(u, b)) return null;
        }
        if (hi is not { } h) return null;
        uint table = h + lo + (uint)UniversalMips.SImm(lw);
        for (uint d = from - 4; d >= from - 0x40 && d >= o.CodeStart; d -= 4)
        {
            uint s = o.Word(d);
            if (UniversalMips.Op(s) == 11 && UniversalMips.Imm(s) is > 0 and < 512)
            {
                int n = UniversalMips.Imm(s);
                if (table >= Spyro2Overlay.Base && table + 4 * (uint)n <= o.CodeStart) return new(jr, table, n);
                return null;
            }
        }
        return null;
    }

    private static bool Writes(uint w, int reg)
    {
        int op = UniversalMips.Op(w);
        if (w == 0) return false;
        if (op == 0) return UniversalMips.Fn(w) is not (0x08 or 0x18 or 0x19 or 0x1A or 0x1B or 0x11 or 0x13 or 0x0C or 0x0D) && UniversalMips.Rd(w) == reg;
        if (op == 3) return reg == 31;
        if (op is 2 or 4 or 5 or 6 or 7 or 1) return op == 1 && UniversalMips.Rt(w) is 16 or 17 && reg == 31;
        if (UniversalMips.IsStore(w) || op == 58) return false;
        if (op is 0x10 or 0x12) return UniversalMips.Rs(w) is 0 or 2 && UniversalMips.Rt(w) == reg;
        return UniversalMips.Rt(w) == reg;
    }

    /// <summary>The hi/lo pairs of the code: each lui and, along the straight run after it (through one branch's delay
    /// slot and its fall-through, until the register is set again), the uses that complete its address.</summary>
    public static List<Spyro2AddressPair> Pairs(Spyro2Overlay o, IReadOnlySet<uint> code)
    {
        List<Spyro2AddressPair> pairs = [];
        foreach (uint a in code.Order())
        {
            uint w = o.Word(a);
            if (UniversalMips.Op(w) != 15) continue;
            int r = UniversalMips.Rt(w);
            uint hi = (uint)UniversalMips.Imm(w) << 16;
            List<(uint, uint)> uses = [];
            int branches = 0;
            bool stopAfterSlot = false, inSlot = false, closed = false;
            for (uint b = a + 4; b < a + 4 * 48 && code.Contains(b); b += 4)
            {
                uint v = o.Word(b);
                int op = UniversalMips.Op(v);
                if (UniversalMips.Rs(v) == r && (op is 9 or 13 || UniversalMips.IsLoad(v) || UniversalMips.IsStore(v) || op is 50 or 58))
                {
                    uses.Add((b, op == 13 ? hi | (uint)UniversalMips.Imm(v) : (uint)(hi + UniversalMips.SImm(v))));
                    // The compiler uses the assembler temporary for one access only.
                    if (r == 1) { closed = true; break; }
                }
                // addu r, r, x keeps the high part (an index added to a table address).
                bool keeps = op == 0 && UniversalMips.Fn(v) is 0x20 or 0x21 && UniversalMips.Rd(v) == r && (UniversalMips.Rs(v) == r || UniversalMips.Rt(v) == r);
                if (Writes(v, r) && !keeps) { closed = true; break; }
                if (inSlot && stopAfterSlot) break;
                inSlot = false;
                if (UniversalMips.IsBranch(v) && !UniversalMips.IsJal(v) && !UniversalMips.IsJalr(v) && !(op == 1 && UniversalMips.Rt(v) is 16 or 17))
                {
                    inSlot = true;
                    if (++branches > 1 || UniversalMips.IsUnconditionalBranch(v) || op == 2 || UniversalMips.IsJr(v)) stopAfterSlot = true;
                }
            }
            pairs.Add(new(a, uses) { Closed = closed });
        }
        return pairs;
    }

    /// <summary>The routine that plays one of an object's own sounds: PlaySlot(object, slot) plays its model's byte 4 + slot.</summary>
    public const uint PlaySlot = 0x80050648;

    /// <summary>The sound slots of its model that a class's own code plays (a slot it works out while running is left out).</summary>
    public static HashSet<int> OwnSlots(Spyro2Overlay o, int cls)
    {
        const int slotRegister = 5;
        var code = Analyse(o, cls, withSpawn: false).Code;
        HashSet<int> slots = [];
        foreach (uint a in code)
        {
            uint w = o.Word(a);
            if (!UniversalMips.IsJal(w) || UniversalMips.BranchTarget(w, a) != PlaySlot) continue;
            slots.UnionWith(ConstantsAt(o, code, a, slotRegister).Values);
            // Slot 0 is set from the zero register.
            for (uint s = a + 4; s + 0x20 > a && code.Contains(s); s -= 4)
                if (s != a && Copy(o.Word(s), slotRegister) == 0) { slots.Add(0); break; }
                else if (s != a && Writes(o.Word(s), slotRegister)) break;
        }
        return slots;
    }

    /// <summary>The constant a register holds at <paramref name="at"/> (an addiu/ori from zero in the few instructions
    /// before it, or in its delay slot), null when it is not a constant.</summary>
    public static int? ConstantAt(Spyro2Overlay o, IReadOnlySet<uint> code, uint at, int reg)
    {
        var (values, complete) = ConstantsAt(o, code, at, reg);
        return complete && values.Count == 1 ? values[0] : null;
    }

    /// <summary>The constants a register may hold at <paramref name="at"/>: a constant set just before it (or in its
    /// delay slot), or every constant a saved register it was copied from is set to in the code; <c>complete</c> is
    /// false when the register may also hold something else.</summary>
    public static (List<int> Values, bool Complete) ConstantsAt(Spyro2Overlay o, IReadOnlySet<uint> code, uint at, int reg)
    {
        // The delay slot of a call executes before the callee.
        if (code.Contains(at + 4))
        {
            uint d = o.Word(at + 4);
            if (Const(d, reg) is int slot) return ([slot], true);
            if (Copy(d, reg) is int from) return Saved(o, code, from);
        }
        for (uint a = at - 4; a + 0x20 > at && code.Contains(a); a -= 4)
        {
            uint w = o.Word(a);
            if (Const(w, reg) is int v) return ([v], true);
            if (Copy(w, reg) is int from) return Saved(o, code, from);
            if (Writes(w, reg) || UniversalMips.IsBranch(w)) return ([], false);
        }
        return ([], false);
    }

    /// <summary>addu reg, src, zero: the source register.</summary>
    private static int? Copy(uint w, int reg) =>
        UniversalMips.Op(w) == 0 && UniversalMips.Fn(w) is 0x21 or 0x20 && UniversalMips.Rd(w) == reg && UniversalMips.Rt(w) == 0 ? UniversalMips.Rs(w) : null;

    /// <summary>A saved register (s0-s7, fp) that the code only ever sets to one constant.</summary>
    private static (List<int>, bool) Saved(Spyro2Overlay o, IReadOnlySet<uint> code, int reg)
    {
        if (reg is not (>= 16 and <= 23 or 30)) return ([], false);
        List<int> values = [];
        bool complete = true;
        foreach (uint a in code.Order())
        {
            uint w = o.Word(a);
            if (!Writes(w, reg)) continue;
            if (Const(w, reg) is int v) { if (!values.Contains(v)) values.Add(v); }
            else complete = false;
        }
        return (values, complete && values.Count > 0);
    }

    private static int? Const(uint w, int reg)
    {
        int op = UniversalMips.Op(w);
        if (op == 9 && UniversalMips.Rs(w) == 0 && UniversalMips.Rt(w) == reg) return UniversalMips.SImm(w);
        if (op == 13 && UniversalMips.Rs(w) == 0 && UniversalMips.Rt(w) == reg) return UniversalMips.Imm(w);
        return null;
    }

    /// <summary>The code of class <paramref name="cls"/> in <paramref name="o"/>: its update case (null when the level's
    /// update has none) and, when <paramref name="withSpawn"/>, its spawn case; with the facts that decide whether it can
    /// travel.</summary>
    public static Spyro2ClassCode Analyse(Spyro2Overlay o, int cls, bool withSpawn)
    {
        var problems = new List<string>();
        uint? update = o.Update.Cases.TryGetValue(cls, out uint u) ? u : null;
        uint? spawn = withSpawn && o.Spawn.Cases.TryGetValue(cls, out uint s) ? s : null;
        var code = new HashSet<uint>();
        var calls = new HashSet<uint>();
        var tables = new List<Spyro2JumpTable>();
        if (update is { } ue)
        {
            var w = Reach(o, [ue], o.Update, [], new HashSet<uint> { o.Update.Default });
            code.UnionWith(w.Code); calls.UnionWith(w.Calls); tables.AddRange(w.Tables); problems.AddRange(w.Problems);
        }
        if (spawn is { } se)
        {
            // A spawn case runs to the end of the spawn function (its shared tail returns the new object).
            var w = Reach(o, [se], o.Spawn, [], null);
            code.UnionWith(w.Code); calls.UnionWith(w.Calls); tables.AddRange(w.Tables); problems.AddRange(w.Problems);
        }
        var pairs = Pairs(o, code);
        HashSet<int> spawns = [], becomes = [], models = [], particles = [];
        HashSet<uint> others = [];
        List<(uint, int)> sounds = [];
        int unknownSpawns = 0;
        // Registers loaded from a global (lw r, lo(lui)) and called with jalr.
        Dictionary<uint, uint> globalLoads = [];
        foreach (var p in pairs)
            foreach (var (at, address) in p.Uses)
            {
                uint w = o.Word(at);
                if (UniversalMips.Op(w) == 35 && Spyro2Overlay.OverlayGlobals.Contains(address)) globalLoads[at] = address;
                if (address >= ModelTable && address < ModelTable + 4 * 768 && (address - ModelTable) % 4 == 0 && UniversalMips.IsLoad(w))
                    models.Add((int)((address - ModelTable) / 4));
                if (o.Contains(address) && address >= o.CodeStart && !o.Functions.Contains(address) && !calls.Contains(address))
                    problems.Add($"code at 0x{at:X8} points into the middle of the level's program (0x{address:X8})");
                if (address >= o.End && address < 0x80200000 && address >= 0x80070000)
                    problems.Add($"code at 0x{at:X8} points straight into the level's own data (0x{address:X8})");
                if (!p.Closed && (o.Contains(address) || address == Spyro2Overlay.SpawnGlobal))
                    problems.Add($"an address set at 0x{p.Lui:X8} is used further on than the editor can follow");
            }
        foreach (uint a in code.Order())
        {
            uint w = o.Word(a);
            // jalr through a global loaded a few instructions before.
            if (UniversalMips.IsJalr(w))
            {
                int r = UniversalMips.Rs(w);
                uint? g = null;
                for (uint b = a - 4; b + 0x30 > a && code.Contains(b); b -= 4)
                {
                    uint v = o.Word(b);
                    if (UniversalMips.Op(v) == 35 && UniversalMips.Rt(v) == r) { g = globalLoads.TryGetValue(b, out uint x) ? x : 0; break; }
                    if (Writes(v, r)) { g = 0; break; }
                }
                if (g == Spyro2Overlay.SpawnGlobal)
                {
                    var (made, complete) = ConstantsAt(o, code, a, 4);
                    spawns.UnionWith(made.Where(c => c is > 0 and < 768));
                    if (!complete) unknownSpawns++;
                }
                else if (g == Spyro2Overlay.ParticleSpawnGlobal)
                {
                    if (ConstantAt(o, code, a, 5) is int k) particles.Add(k);
                }
                else if (g is uint other && other != 0) others.Add(other);
            }
            if (UniversalMips.IsJal(w) && UniversalMips.BranchTarget(w, a) == PlaySound && ConstantAt(o, code, a, 4) is int snd)
            {
                // Where the constant is set.
                uint setAt = code.Contains(a + 4) && Const(o.Word(a + 4), 4) is not null ? a + 4 : Back(o, code, a, 4);
                sounds.Add((setAt, snd));
            }
            // sh rT, 54(rO) with rT a constant: the object becomes another class.
            if (UniversalMips.Op(w) == 41 && UniversalMips.Imm(w) == 0x36 && ConstantBefore(o, code, a, UniversalMips.Rt(w)) is int nc && nc > 0 && nc < 768)
                becomes.Add(nc);
        }
        foreach (uint g in others) problems.Add($"it calls a part of the level's program that differs per level (global 0x{g:X8})");
        return new Spyro2ClassCode
        {
            Class = cls, Level = o.Level, UpdateEntry = update, SpawnEntry = spawn, Code = code, OverlayCalls = calls,
            JumpTables = tables, Pairs = pairs, Spawns = spawns, BecomesClasses = becomes, ModelReads = models, ParticleKinds = particles,
            Sounds = sounds, OtherGlobals = others, Problems = problems, UnknownSpawns = unknownSpawns,
        };
    }

    private static uint Back(Spyro2Overlay o, IReadOnlySet<uint> code, uint at, int reg)
    {
        for (uint a = at - 4; a + 0x20 > at && code.Contains(a); a -= 4) if (Const(o.Word(a), reg) is not null) return a;
        return 0;
    }

    private static int? ConstantBefore(Spyro2Overlay o, IReadOnlySet<uint> code, uint at, int reg)
    {
        for (uint a = at - 4; a + 0x20 > at && code.Contains(a); a -= 4)
        {
            uint w = o.Word(a);
            if (Const(w, reg) is int v) return v;
            if (Writes(w, reg) || UniversalMips.IsBranch(w)) return null;
        }
        return null;
    }
}
