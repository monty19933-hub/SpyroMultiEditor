using System.Buffers.Binary;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>What one source level contributes to a destination's code: the classes whose update case is copied and the
/// classes whose spawn set-up is copied.</summary>
public sealed record Spyro2CodeSource(Spyro2Overlay Overlay, IReadOnlySet<int> UpdateClasses, IReadOnlySet<int> SpawnClasses);

/// <summary>The destination overlay with the copied code, and what was copied.</summary>
public sealed record Spyro2CodeBundleResult(byte[] Overlay, int BundleBytes, uint BundleAddress, IReadOnlyList<(Spyro2Level Level, int Bytes, IReadOnlyList<int> Classes)> Sources)
{
    /// <summary>Per source level: where each copied source instruction went (a switch's tree start maps to its compare
    /// chain) and where the source's data block went. For checks.</summary>
    public IReadOnlyList<(Spyro2Overlay Source, IReadOnlyDictionary<uint, uint> Map, uint DataAt)> Copies { get; init; } = [];
}

/// <summary>Brings object code from other levels into a destination level's overlay. For each source level, a pruned
/// copy of the source's update function is appended to the destination overlay (after its whole entry, so the
/// overlay's own padding is never touched): the same prologue, frame, loop and epilogue, but its class switch is
/// replaced by a short compare chain over the copied classes only (each replaying the instructions the original tree
/// ran on the way to that case: constant loads and delay slots), and the per-frame work the destination's own update
/// already did (building the active list 0x80040E94, stepping animations 0x80041068) is left out, so the copy walks the
/// same active list after the destination's update has run. The destination's update returns into the first copy
/// (its jr ra becomes a jump), each copy into the next, the last one to the game.
/// When copied code makes objects whose set-up only the source level has, a pruned copy of the source's spawn function
/// comes too, and the copied code calls a small wrapper (through a word of its own instead of the spawn global) that
/// sends those classes to the copy and every other class to the destination's own spawn function.
/// Relocation: PC-relative branches and jumps are re-aimed through the address map; jump tables are copied with the
/// source overlay's data (which moves as one block); hi/lo address pairs into that data, into copied code or onto the
/// spawn global are rewritten; calls into the executable stay as they are (it is the same in every level).</summary>
public static class Spyro2CodeBundle
{
    private static readonly int[] TempOrder = [1, 2, 8, 9, 10, 11, 12, 13, 14, 15, 24, 25, 3, 4, 5, 6, 7];

    private sealed class Piece
    {
        public required Spyro2CodeSource Source;
        public HashSet<uint> Code = [];
        public List<Spyro2JumpTable> Tables = [];
        public List<Spyro2AddressPair> Pairs = [];
        public uint DataAt, CodeAt;
        public Dictionary<uint, uint> Map = [];
        public Dictionary<uint, int> Dispatch = [];   // tree start -> dispatch size (words)
        public int DataBytes;
    }

    public static Spyro2CodeBundleResult Build(Spyro2Overlay destination, byte[] destinationBytes, IReadOnlyList<Spyro2CodeSource> sources)
    {
        string dest = destination.Level.Name;
        if (sources.Count == 0 || sources.All(s => s.UpdateClasses.Count == 0 && s.SpawnClasses.Count == 0))
            return new((byte[])destinationBytes.Clone(), 0, 0, []);
        uint bundle = Spyro2Overlay.Base + (uint)destinationBytes.Length;
        List<Piece> pieces = [];
        foreach (var src in sources.Where(s => s.UpdateClasses.Count > 0 || s.SpawnClasses.Count > 0))
        {
            var o = src.Overlay;
            string from = o.Level.Name;
            var p = new Piece { Source = src };
            if (src.UpdateClasses.Count > 0)
            {
                var update = Spyro2CodeReach.Reach(o, [o.Update.Function], o.Update, src.UpdateClasses);
                Fail(update.Problems, from, dest);
                p.Code.UnionWith(update.Code); p.Tables.AddRange(update.Tables);
                // The frame work around the cases: only the two routines the destination's update already ran may be called.
                var caseCode = Spyro2CodeReach.Reach(o, src.UpdateClasses.Select(c => o.Update.Cases[c]), o.Update, [], new HashSet<uint> { o.Update.Default });
                foreach (uint a in update.Code.Where(a => !caseCode.Code.Contains(a) && a >= o.Update.Function && a < o.Update.End))
                {
                    uint w = o.Word(a);
                    if (UniversalMips.IsJal(w) && UniversalMips.BranchTarget(w, a) is not (Spyro2Overlay.BuildActiveList or Spyro2Overlay.StepAnimations))
                        throw new InvalidDataException($"Objects from {from} can't be brought into {dest}: {from}'s object update does more every frame than the editor can repeat (it calls 0x{UniversalMips.BranchTarget(w, a):X8}).");
                }
            }
            if (src.SpawnClasses.Count > 0)
            {
                var spawn = Spyro2CodeReach.Reach(o, [o.Spawn.Function], o.Spawn, src.SpawnClasses);
                Fail(spawn.Problems, from, dest);
                p.Code.UnionWith(spawn.Code); p.Tables.AddRange(spawn.Tables);
            }
            p.Pairs = Spyro2CodeReach.Pairs(o, p.Code);
            pieces.Add(p);
        }

        // Layout: per piece, the source's data block, then its code in address order with the dispatch chains at the
        // switches' tree starts; then the spawn wrapper and its word.
        uint at = bundle;
        foreach (var p in pieces)
        {
            var o = p.Source.Overlay;
            p.DataBytes = (int)(o.CodeStart - Spyro2Overlay.Base);
            p.DataAt = at;
            at += (uint)((p.DataBytes + 15) & ~15);
            p.CodeAt = at;
            List<uint> order = [.. p.Code];
            if (p.Source.UpdateClasses.Count > 0) { order.Add(o.Update.TreeStart); p.Dispatch[o.Update.TreeStart] = DispatchWords(o.Update, p.Source.UpdateClasses); }
            if (p.Source.SpawnClasses.Count > 0) { order.Add(o.Spawn.TreeStart); p.Dispatch[o.Spawn.TreeStart] = DispatchWords(o.Spawn, p.Source.SpawnClasses); }
            order.Sort();
            foreach (uint a in order)
            {
                p.Map[a] = at;
                at += p.Dispatch.TryGetValue(a, out int n) ? 4u * (uint)n : 4u;
            }
        }
        bool wrapper = pieces.Any(p => p.Source.SpawnClasses.Count > 0);
        uint wrapperAt = at, wrapperSlot = 0;
        if (wrapper)
        {
            at += 4u * (uint)(3 * pieces.Sum(p => p.Source.SpawnClasses.Count) + 5);
            wrapperSlot = at;
            at += 4;
        }
        int bundleBytes = (int)(at - bundle);
        byte[] result = new byte[(destinationBytes.Length + bundleBytes + 2047) / 2048 * 2048];
        destinationBytes.CopyTo(result, 0);
        void Put(uint address, uint word) => BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan((int)(address - Spyro2Overlay.Base)), word);

        foreach (var p in pieces)
        {
            var o = p.Source.Overlay;
            string from = o.Level.Name;
            uint Map(uint a, uint site)
            {
                if (p.Map.TryGetValue(a, out uint n)) return n;
                throw new InvalidDataException($"Objects from {from} can't be brought into {dest}: their code at 0x{site:X8} reaches 0x{a:X8}, which was not copied.");
            }
            // Data block (jump tables re-aimed below).
            o.Bytes[..p.DataBytes].CopyTo(result.AsSpan((int)(p.DataAt - Spyro2Overlay.Base)));
            foreach (var t in p.Tables)
                for (int i = 0; i < t.Count; i++)
                {
                    uint entry = t.Table + 4 * (uint)i;
                    Put(entry - Spyro2Overlay.Base + p.DataAt, Map(o.Word(entry), t.Jr));
                }
            // Address pairs.
            Dictionary<uint, uint> rewritten = [];
            foreach (var pair in p.Pairs)
            {
                if (pair.Uses.Count == 0) continue;
                List<(uint At, uint Old, uint New)> uses = [];
                foreach (var (use, address) in pair.Uses)
                {
                    uint w = o.Word(use);
                    uint moved = address;
                    if (address >= Spyro2Overlay.Base && address < o.CodeStart) moved = address - Spyro2Overlay.Base + p.DataAt;
                    else if (o.Contains(address))
                    {
                        if (!p.Map.TryGetValue(address, out moved))
                            throw new InvalidDataException($"Objects from {from} can't be brought into {dest}: their code at 0x{use:X8} points into a part of {from}'s program that does not travel.");
                    }
                    else if (address == Spyro2Overlay.SpawnGlobal && wrapper && UniversalMips.Op(w) == 35) moved = wrapperSlot;
                    uses.Add((use, address, moved));
                }
                if (uses.All(u => u.Old == u.New)) continue;
                uint lui = o.Word(pair.Lui);
                int hi = UniversalMips.Hi(uses[0].New);
                foreach (var u in uses)
                {
                    uint w = o.Word(u.At);
                    long lo = (long)u.New - ((long)hi << 16);
                    bool ori = UniversalMips.Op(w) == 13;
                    if (ori ? lo is < 0 or > 0xFFFF : lo is < short.MinValue or > short.MaxValue)
                        throw new InvalidDataException($"Objects from {from} can't be brought into {dest}: an address in their code (0x{pair.Lui:X8}) cannot be moved.");
                    rewritten[u.At] = UniversalMips.WithImm(w, (int)lo);
                }
                rewritten[pair.Lui] = UniversalMips.WithImm(lui, hi);
            }
            // Code.
            foreach (uint a in p.Code)
            {
                uint na = p.Map[a];
                uint w = rewritten.TryGetValue(a, out uint r) ? r : o.Word(a);
                int op = UniversalMips.Op(w);
                bool inUpdate = a >= o.Update.Function && a < o.Update.End;
                if (inUpdate && UniversalMips.IsJal(w) && UniversalMips.BranchTarget(w, a) is Spyro2Overlay.BuildActiveList or Spyro2Overlay.StepAnimations)
                    w = UniversalMips.Nop;
                else if (UniversalMips.IsPcRelative(w) || (op == 1 && UniversalMips.Rt(w) is 16 or 17))
                    w = UniversalMips.WithBranchTarget(w, na, Map(UniversalMips.BranchTarget(w, a), a));
                else if (op is 2 or 3)
                {
                    uint t = UniversalMips.BranchTarget(w, a);
                    if (o.Contains(t)) w = UniversalMips.WithJumpTarget(w, Map(t, a));
                }
                Put(na, w);
            }
            // Dispatch chains.
            if (p.Source.UpdateClasses.Count > 0) EmitDispatch(o.Update, p.Source.UpdateClasses, p.Map[o.Update.TreeStart], a => Map(a, o.Update.TreeStart), Put, from, dest);
            if (p.Source.SpawnClasses.Count > 0) EmitDispatch(o.Spawn, p.Source.SpawnClasses, p.Map[o.Spawn.TreeStart], a => Map(a, o.Spawn.TreeStart), Put, from, dest);
        }

        // Chain: the destination's update, then each copy in turn.
        var updates = pieces.Where(p => p.Source.UpdateClasses.Count > 0).ToList();
        if (updates.Count > 0) Put(destination.UpdateReturn, UniversalMips.EncodeJ(2, updates[0].Map[updates[0].Source.Overlay.Update.Function]));
        for (int i = 0; i + 1 < updates.Count; i++)
            Put(updates[i].Map[updates[i].Source.Overlay.UpdateReturn], UniversalMips.EncodeJ(2, updates[i + 1].Map[updates[i + 1].Source.Overlay.Update.Function]));

        if (wrapper)
        {
            uint w = wrapperAt;
            foreach (var p in pieces)
                foreach (int c in p.Source.SpawnClasses.Order())
                {
                    Put(w, UniversalMips.EncodeI(9, 0, 1, c)); w += 4;                                       // addiu at, zero, c
                    Put(w, UniversalMips.WithBranchTarget(UniversalMips.EncodeI(4, 4, 1, 0), w, p.Map[p.Source.Overlay.Spawn.Function])); w += 4; // beq a0, at
                    Put(w, 0); w += 4;
                }
            Put(w, UniversalMips.EncodeI(15, 0, 25, UniversalMips.Hi(Spyro2Overlay.SpawnGlobal))); w += 4;    // lui t9
            Put(w, UniversalMips.EncodeI(35, 25, 25, UniversalMips.Lo(Spyro2Overlay.SpawnGlobal))); w += 4;   // lw t9, lo(t9)
            Put(w, 0); w += 4;
            Put(w, 0x03200008); w += 4;                                                                      // jr t9
            Put(w, 0); w += 4;
            Put(wrapperSlot, wrapperAt);
        }
        return new(result, bundleBytes, bundle, [.. pieces.Select(p => (p.Source.Overlay.Level, p.Code.Count * 4 + p.DataBytes, (IReadOnlyList<int>)[.. p.Source.UpdateClasses.Union(p.Source.SpawnClasses).Order()]))])
        {
            Copies = [.. pieces.Select(p => (p.Source.Overlay, (IReadOnlyDictionary<uint, uint>)p.Map, p.DataAt))],
        };
    }

    private static void Fail(List<string> problems, string from, string dest)
    {
        if (problems.Count > 0) throw new InvalidDataException($"Objects from {from} can't be brought into {dest}: {problems[0]}.");
    }

    private static int DispatchWords(Spyro2Switch sw, IReadOnlySet<int> classes) => classes.Sum(c => 5 + sw.Traces[c].Length) + 2;

    /// <summary>The compare chain: for each class, addiu T, zero, class; bne class-register, T, next; nop; the tree's own
    /// instructions on the way to that case; j case; nop. Then j default; nop. T is dead at the tree's start: the
    /// assembler temporary, or a register every one of those traces writes before it reads.</summary>
    private static void EmitDispatch(Spyro2Switch sw, IReadOnlySet<int> classes, uint at, Func<uint, uint> map, Action<uint, uint> put, string from, string dest)
    {
        // The assembler temporary (at) never carries a value from one compiled statement to the next, so it is free at the
        // tree's start unless the tree itself reads it first; any other register must be one every trace writes before reading.
        int temp = sw.ClassRegister != 1 && classes.All(c => !ReadFirst(sw.Traces[c], 1)) ? 1
            : TempOrder.Where(r => r != sw.ClassRegister).FirstOrDefault(r => classes.All(c => WrittenFirst(sw.Traces[c], r)), -1);
        if (temp < 0) throw new InvalidDataException($"Objects from {from} can't be brought into {dest}: {from}'s class switch leaves no free register.");
        uint pc = at;
        foreach (int c in classes.Order())
        {
            var trace = sw.Traces[c];
            uint next = pc + 4u * (uint)(5 + trace.Length);
            put(pc, UniversalMips.EncodeI(9, 0, temp, c)); pc += 4;
            put(pc, UniversalMips.WithBranchTarget(UniversalMips.EncodeI(5, sw.ClassRegister, temp, 0), pc, next)); pc += 4;
            put(pc, 0); pc += 4;
            foreach (uint w in trace)
            {
                if (UniversalMips.Op(w) == 15 && UniversalMips.Imm(w) >= 0x8007)
                    throw new InvalidDataException($"Objects from {from} can't be brought into {dest}: {from}'s class switch sets up an address the editor cannot move.");
                put(pc, w); pc += 4;
            }
            put(pc, UniversalMips.EncodeJ(2, map(sw.Cases[c]))); pc += 4;
            put(pc, 0); pc += 4;
        }
        put(pc, UniversalMips.EncodeJ(2, map(sw.Default))); pc += 4;
        put(pc, 0);
    }

    /// <summary>True when the first instruction of <paramref name="trace"/> that touches <paramref name="reg"/> writes it
    /// without reading it.</summary>
    private static bool WrittenFirst(uint[] trace, int reg)
    {
        foreach (uint w in trace)
        {
            if (Reads(w, reg)) return false;
            if (WritesReg(w, reg)) return true;
        }
        return false;
    }

    /// <summary>True when <paramref name="trace"/> reads <paramref name="reg"/> before writing it.</summary>
    private static bool ReadFirst(uint[] trace, int reg)
    {
        foreach (uint w in trace)
        {
            if (Reads(w, reg)) return true;
            if (WritesReg(w, reg)) return false;
        }
        return false;
    }

    private static bool Reads(uint w, int reg)
    {
        if (w == 0) return false;
        int op = UniversalMips.Op(w);
        if (op == 15) return false;
        if (op == 0) return UniversalMips.Rs(w) == reg || UniversalMips.Rt(w) == reg;
        if (UniversalMips.IsStore(w)) return UniversalMips.Rs(w) == reg || UniversalMips.Rt(w) == reg;
        return UniversalMips.Rs(w) == reg;
    }

    private static bool WritesReg(uint w, int reg)
    {
        if (w == 0) return false;
        int op = UniversalMips.Op(w);
        if (op == 0) return UniversalMips.Fn(w) is not (0x08 or 0x18 or 0x19 or 0x1A or 0x1B or 0x11 or 0x13 or 0x0C or 0x0D) && UniversalMips.Rd(w) == reg;
        if (UniversalMips.IsStore(w)) return false;
        return UniversalMips.Rt(w) == reg;
    }
}
