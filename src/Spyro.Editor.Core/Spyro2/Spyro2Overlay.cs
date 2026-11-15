using System.Buffers.Binary;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>A compiled class switch of a level overlay function: the register holding the class, where the switch's
/// compare tree starts, the label every class without a case reaches, each class's case entry and the instructions
/// the tree executes on the way there (replayed by a pruned copy), and every address the tree occupies.</summary>
public sealed record Spyro2Switch(uint Function, uint End, uint TreeStart, int ClassRegister, uint Default,
    IReadOnlyDictionary<int, uint> Cases, IReadOnlyDictionary<int, uint[]> Traces, IReadOnlySet<uint> Tree)
{
    public bool Handles(int cls) => Cases.ContainsKey(cls);
}

/// <summary>A Spyro 2 level's code overlay (WAD entry 14 + 2i, loaded at 0x8006D264, USA) read the way the game uses
/// it. Every level carries its own copy of every object behaviour it needs, compiled into a few functions the
/// executable calls through globals:
/// <list type="bullet">
/// <item>the update function (global 0x800670F0): builds the active-object list (0x80040E94), steps every object's
/// animation (0x80041068), then walks the list and runs each object's code from one big class switch (a compare tree on
/// the record's class, +0x36); a class without a case is skipped;</item>
/// <item>the spawn function (global 0x800670B4; class in a0, parent object in a1): takes a free dynamic slot
/// (0x80041290), clears it, sets the class and the parent's number, then sets the new object up from a second class
/// switch (gems a vase drops, the butterfly a fodder animal turns into, a creature's shots);</item>
/// <item>the particle update and particle spawn functions (globals 0x800670F8 / 0x800670FC): a jump table over the
/// game's particle kinds (83; 80 in Skelos Badlands), numbered the same in every level, each level implementing the
/// kinds it uses;</item>
/// <item>before the first function: the overlay's data (the switches' jump tables and constants).</item>
/// </list>
/// Nothing in the executable is indexed by class except the model table (0x80068C94 + 4 x class, filled from the
/// level's model registrations), so a class's behaviour is exactly its cases in these switches.</summary>
public sealed class Spyro2Overlay
{
    public const uint Base = 0x8006D264;
    public const uint BuildActiveList = 0x80040E94, StepAnimations = 0x80041068, TakeDynamicSlot = 0x80041290, TakeParticle = 0x80041C50;
    public const uint UpdateGlobal = 0x800670F0, SpawnGlobal = 0x800670B4, ParticleSpawnGlobal = 0x800670FC, ParticleUpdateGlobal = 0x800670F8;
    /// <summary>The executable's globals that hold pointers into the level overlay (read in Glimmer's running game).
    /// Object code that calls through one of them calls the destination level's version.</summary>
    public static readonly IReadOnlySet<uint> OverlayGlobals = new HashSet<uint>
    {
        0x80066FC4, 0x80067010, 0x80067014, 0x80067040, 0x80067070, 0x80067074, 0x80067078, 0x8006709C, 0x800670A8,
        0x800670AC, 0x800670B4, 0x800670F0, 0x800670F8, 0x800670FC, 0x80067154, 0x80067158, 0x800670D4,
    };
    public const int MaxClass = 1200;

    private readonly byte[] _bytes;
    public Spyro2Level Level { get; }
    public uint End => Base + (uint)_bytes.Length;
    /// <summary>The bytes before the zero padding (rounded to a word).</summary>
    public int UsedBytes { get; }
    /// <summary>The first function: the overlay's data lies before it.</summary>
    public uint CodeStart { get; }
    /// <summary>Function starts (prologues), in address order.</summary>
    public IReadOnlyList<uint> Functions { get; }
    public Spyro2Switch Update { get; }
    /// <summary>The update function's one return (its jr ra).</summary>
    public uint UpdateReturn { get; }
    public Spyro2Switch Spawn { get; }
    public uint ParticleSpawner { get; }
    /// <summary>Particle kinds the particle spawner implements (its jump table's entries other than the shared default).</summary>
    public IReadOnlySet<int> ParticleKinds { get; }
    public int ParticleKindCount { get; }

    public ReadOnlySpan<byte> Bytes => _bytes;
    public bool Contains(uint a) => a >= Base && a < End;
    public uint Word(uint a) => Contains(a) && a + 4 <= End && (a & 3) == 0
        ? BinaryPrimitives.ReadUInt32LittleEndian(_bytes.AsSpan((int)(a - Base)))
        : throw new InvalidDataException($"{Level.Name}'s program has no word at 0x{a:X8}.");

    /// <summary>The function a code address belongs to (the last prologue at or before it).</summary>
    public uint FunctionOf(uint a)
    {
        uint f = 0;
        foreach (uint s in Functions) { if (s > a) break; f = s; }
        return f;
    }

    /// <summary>Where function <paramref name="f"/> ends (the next prologue, or the end of the code).</summary>
    public uint FunctionEnd(uint f)
    {
        foreach (uint s in Functions) if (s > f) return s;
        return Base + (uint)UsedBytes;
    }

    private Spyro2Overlay(Spyro2Level level, byte[] bytes)
    {
        Level = level; _bytes = bytes;
        string name = level.Name;
        int used = bytes.Length;
        while (used > 0 && bytes[used - 1] == 0) used--;
        UsedBytes = (used + 3) & ~3;
        List<uint> functions = [];
        for (int o = 0; o + 4 <= UsedBytes; o += 4)
        {
            uint w = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(o));
            if (w >> 16 == 0x27BD && (w & 0x8000) != 0) functions.Add(Base + (uint)o);
        }
        if (functions.Count < 4) throw new InvalidDataException($"{name}'s program is not laid out as the game's.");
        Functions = functions;
        CodeStart = functions[0];

        // The update function: the one that builds the active list.
        uint build = UniversalMips.EncodeJ(3, BuildActiveList);
        uint? site = null;
        for (uint a = CodeStart; a + 4 <= Base + (uint)UsedBytes; a += 4) if (Word(a) == build) { site = a; break; }
        if (site is null) throw new InvalidDataException($"{name}'s program has no object update.");
        uint update = FunctionOf(site.Value), updateEnd = FunctionEnd(update);
        Update = ReadUpdateSwitch(update, updateEnd);
        var returns = Range(update, updateEnd).Where(a => Word(a) == UniversalMips.JrRa).ToList();
        if (returns.Count != 1) throw new InvalidDataException($"{name}'s object update does not end the way the game's do.");
        UpdateReturn = returns[0];

        // The three functions after it: spawn, particle update, particle spawn.
        var after = functions.Where(f => f >= updateEnd).ToList();
        if (after.Count < 3) throw new InvalidDataException($"{name}'s program is not laid out as the game's.");
        uint spawn = after[0];
        if (!Range(spawn, FunctionEnd(spawn)).Any(a => Word(a) == UniversalMips.EncodeJ(3, TakeDynamicSlot)))
            throw new InvalidDataException($"{name}'s program has no spawn function where the game keeps it.");
        Spawn = ReadSpawnSwitch(spawn, FunctionEnd(spawn));
        ParticleSpawner = after[^1];
        if (!Range(ParticleSpawner, FunctionEnd(ParticleSpawner)).Any(a => Word(a) == UniversalMips.EncodeJ(3, TakeParticle)))
            throw new InvalidDataException($"{name}'s program has no particle spawner where the game keeps it.");
        (ParticleKinds, ParticleKindCount) = ReadParticleKinds(ParticleSpawner, FunctionEnd(ParticleSpawner));
    }

    public static Spyro2Overlay Parse(Spyro2Level level, byte[] overlay) => new(level, overlay);

    public static Spyro2Overlay Read(Spyro2Disc disc, Spyro2Level level) => Parse(level, Spyro2Levels.ReadOverlay(disc, level));

    internal IEnumerable<uint> Range(uint from, uint to) { for (uint a = from; a < to; a += 4) yield return a; }

    private Spyro2Switch ReadUpdateSwitch(uint f, uint end)
    {
        string name = Level.Name;
        // The loop head: state check (sltiu v0, v0, 128; beq v0, zero, next) then the class load (lh/lhu r, 54(obj)).
        uint? classLoad = null; uint? skip = null; uint skipAt = 0;
        for (uint a = f; a < Math.Min(end, f + 0x600); a += 4)
        {
            uint w = Word(a);
            if (UniversalMips.Op(w) == 11 && UniversalMips.Imm(w) == 128 && UniversalMips.Op(Word(a + 4)) == 4 && UniversalMips.Rt(Word(a + 4)) == 0)
            { skip = UniversalMips.BranchTarget(Word(a + 4), a + 4); skipAt = a + 4; }
            if (skip is not null && UniversalMips.Op(w) is 33 or 37 && UniversalMips.Imm(w) == 0x36) { classLoad = a; break; }
        }
        if (classLoad is null || skip is null) throw new InvalidDataException($"{name}'s object update is not laid out as the game's.");
        int creg = UniversalMips.Rt(Word(classLoad.Value));
        // Constants the loop head sets between the state check and the class load (Metropolis loads its first compare
        // value in the state check's delay slot) are known at the tree's start.
        var head = new UniversalMipsState();
        for (uint a = skipAt + 4; a < classLoad.Value; a += 4)
        {
            uint w = Word(a);
            if (UniversalMips.IsBranch(w)) throw new InvalidDataException($"{name}'s object update is not laid out as the game's.");
            head.Apply(w);
        }
        var seeds = head.Snapshot();
        seeds.Remove(0);
        var sw = Walk(f, end, classLoad.Value + 4, creg, skip.Value, seeds);
        if (sw.Default != skip) throw new InvalidDataException($"{name}'s object update skips unknown objects in a way the editor does not know.");
        return sw;
    }

    private Spyro2Switch ReadSpawnSwitch(uint f, uint end)
    {
        string name = Level.Name;
        // The class arrives in a0 and is kept in a saved register (addu sN, a0, zero) for the switch after the slot is set up.
        int? creg = null;
        for (uint a = f; a < f + 0x60; a += 4)
        {
            uint w = Word(a);
            if (UniversalMips.Op(w) == 0 && UniversalMips.Fn(w) == 0x21 && UniversalMips.Rs(w) == 4 && UniversalMips.Rt(w) == 0) { creg = UniversalMips.Rd(w); break; }
        }
        if (creg is null) throw new InvalidDataException($"{name}'s spawn function is not laid out as the game's.");
        // The tree starts at the first equality compare of that register, with the constant load before it.
        for (uint a = f; a + 8 < end; a += 4)
        {
            uint w = Word(a), b = Word(a + 4);
            if (UniversalMips.Op(w) == 9 && UniversalMips.Rs(w) == 0 && UniversalMips.Op(b) is 4 or 5 &&
                ((UniversalMips.Rs(b) == creg && UniversalMips.Rt(b) == UniversalMips.Rt(w)) || (UniversalMips.Rt(b) == creg && UniversalMips.Rs(b) == UniversalMips.Rt(w))))
            {
                var sw = Walk(f, end, a, creg.Value, null);
                return sw;
            }
        }
        throw new InvalidDataException($"{name}'s spawn function is not laid out as the game's.");
    }

    /// <summary>Runs the compare tree from <paramref name="start"/> for every class 0..<see cref="MaxClass"/> with the
    /// class in <paramref name="creg"/> and every other register unknown. The tree is made of constant loads, slti/sltiu
    /// and addiu on the class (or a value derived from it), beq/bne on those and on their results, and jumps; the first
    /// instruction of anything else (or the target of a taken equality compare) is where that class's case starts. Before
    /// the first compare the loop head's own instructions run (the lead-in). The label most classes reach is the
    /// default.</summary>
    private Spyro2Switch Walk(uint f, uint end, uint start, int creg, uint? knownDefault, IReadOnlyDictionary<int, uint>? seeds = null)
    {
        string name = Level.Name;
        Dictionary<uint, int> reached = [];
        Dictionary<int, (uint Target, uint[] Trace)> results = [];
        HashSet<uint> tree = [];
        for (int c = 0; c <= MaxClass; c++)
        {
            var initial = seeds is null ? new Dictionary<int, uint>() : new Dictionary<int, uint>(seeds);
            initial[creg] = (uint)c;
            var state = new UniversalMipsState(initial);
            HashSet<int> compare = [creg], results2 = [];
            List<uint> trace = [], visited = [];
            uint pc = start;
            bool leadIn = true;
            uint? target = null;
            for (int step = 0; step < 600 && target is null; step++)
            {
                if (pc < f || pc >= end) throw new InvalidDataException($"{name}'s class switch leaves its function.");
                if (knownDefault == pc) { target = pc; break; }
                uint w = Word(pc);
                bool isTree = IsTree(pc, w, compare, results2);
                if (!isTree)
                {
                    if (!leadIn) { target = pc; break; }
                    if (UniversalMips.IsBranch(w)) throw new InvalidDataException($"{name}'s class switch is not laid out as the game's.");
                    visited.Add(pc); state.Apply(w); trace.Add(w); pc += 4; continue;
                }
                leadIn = false;
                visited.Add(pc);
                int op = UniversalMips.Op(w);
                if (!UniversalMips.IsBranch(w))
                {
                    if (op is 10 or 11) results2.Add(UniversalMips.Rt(w));
                    else if (op == 9 && UniversalMips.Rs(w) != 0 && compare.Contains(UniversalMips.Rs(w))) compare.Add(UniversalMips.Rt(w));
                    state.Apply(w); trace.Add(w); pc += 4; continue;
                }
                bool? taken = state.Condition(w);
                if (taken is null) throw new InvalidDataException($"{name}'s class switch compares something other than the class (class {c} at 0x{pc:X8}).");
                bool equality = op is 4 or 5 && (compare.Contains(UniversalMips.Rs(w)) || compare.Contains(UniversalMips.Rt(w)))
                    && !results2.Contains(UniversalMips.Rs(w)) && !results2.Contains(UniversalMips.Rt(w)) && UniversalMips.Rs(w) != UniversalMips.Rt(w);
                uint slot = Word(pc + 4);
                if (UniversalMips.IsBranch(slot)) throw new InvalidDataException($"{name}'s class switch has a branch in a delay slot.");
                visited.Add(pc + 4);
                // A delay slot that computes a compare value keeps it known for the next step.
                int sop = UniversalMips.Op(slot);
                if (sop is 10 or 11 && compare.Contains(UniversalMips.Rs(slot))) results2.Add(UniversalMips.Rt(slot));
                state.Apply(slot); trace.Add(slot);
                uint next = taken.Value ? UniversalMips.BranchTarget(w, pc) : pc + 8;
                if (equality && ((op == 4 && taken.Value) || (op == 5 && !taken.Value))) { target = next; break; }
                pc = next;
            }
            if (target is null) throw new InvalidDataException($"{name}'s class switch does not end where expected (class {c}).");
            foreach (uint v in visited) tree.Add(v);
            results[c] = (target.Value, [.. trace]);
            reached[target.Value] = reached.GetValueOrDefault(target.Value) + 1;
        }
        uint def = knownDefault ?? reached.OrderByDescending(kv => kv.Value).First().Key;
        Dictionary<int, uint> cases = [];
        Dictionary<int, uint[]> traces = [];
        foreach (var (c, r) in results)
        {
            if (r.Target == def) continue;
            cases[c] = r.Target;
            traces[c] = r.Trace;
        }
        foreach (uint t in cases.Values) tree.Remove(t);
        tree.Remove(def);
        return new(f, end, start, creg, def, cases, traces, tree);
    }

    /// <summary>True for an instruction of a compare tree (see <see cref="Walk"/>).</summary>
    private bool IsTree(uint pc, uint w, HashSet<int> compare, HashSet<int> results)
    {
        if (w == 0) return true;
        int op = UniversalMips.Op(w), rs = UniversalMips.Rs(w), rt = UniversalMips.Rt(w);
        switch (op)
        {
            case 2: return true;
            case 10: case 11: return compare.Contains(rs);
            case 9:
                if (rs != 0) return compare.Contains(rs);
                {
                    // A constant load is part of the tree when the next instruction compares it with the class.
                    uint n = Word(pc + 4);
                    return UniversalMips.Op(n) is 4 or 5 && ((UniversalMips.Rs(n) == rt && compare.Contains(UniversalMips.Rt(n))) || (UniversalMips.Rt(n) == rt && compare.Contains(UniversalMips.Rs(n))));
                }
            case 4: case 5:
                if (compare.Contains(rs) || compare.Contains(rt)) return true;
                return (results.Contains(rs) && rt == 0) || (results.Contains(rt) && rs == 0);
            case 6: case 7: return compare.Contains(rs);
            case 1: return UniversalMips.Rt(w) is 0 or 1 && compare.Contains(rs);
        }
        return false;
    }

    /// <summary>The particle spawner's jump table (sltiu on the kind, then a table load): kinds whose entry differs from
    /// the table's commonest one (the default).</summary>
    private (IReadOnlySet<int>, int) ReadParticleKinds(uint f, uint end)
    {
        string name = Level.Name;
        for (uint a = f; a + 4 < end; a += 4)
        {
            uint w = Word(a);
            if (UniversalMips.Op(w) != 11) continue;
            int count = UniversalMips.Imm(w);
            uint? table = null;
            for (uint b = a; b < a + 0x30 && table is null; b += 4)
            {
                uint lui = Word(b);
                if (UniversalMips.Op(lui) != 15) continue;
                for (uint c = b + 4; c < b + 0x18; c += 4)
                {
                    uint lw = Word(c);
                    if (UniversalMips.Op(lw) == 35 && UniversalMips.Rs(lw) == UniversalMips.Rt(lui))
                    { table = (uint)((UniversalMips.Imm(lui) << 16) + UniversalMips.SImm(lw)); break; }
                }
            }
            if (table is not { } t || !Contains(t) || !Contains(t + 4 * (uint)count - 4)) continue;
            var entries = Enumerable.Range(0, count).Select(i => Word(t + 4 * (uint)i)).ToList();
            uint common = entries.GroupBy(e => e).OrderByDescending(g => g.Count()).First().Key;
            return (entries.Select((e, i) => (e, i)).Where(x => x.e != common).Select(x => x.i).ToHashSet(), count);
        }
        throw new InvalidDataException($"{name}'s particle spawner is not laid out as the game's.");
    }
}
