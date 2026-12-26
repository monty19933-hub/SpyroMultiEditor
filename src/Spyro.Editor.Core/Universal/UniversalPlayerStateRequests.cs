namespace Spyro.Editor.Core.Universal;

/// <summary>A place where a level's object code puts Spyro in a state of his own.</summary>
public sealed record UniversalPlayerStateRequest(uint Pc, int State);

/// <summary>Object code can put Spyro in a state without hurting him, and each state plays one of his animations
/// (the game's table at 0x8006C470). Not every level has every animation: playing one it does not have reads through a
/// null pointer and stops the game. The ways, all found in the USA game's level code:
/// <list type="bullet">
/// <item>The contact flags at 0x80078C4C: 0x1000 lets Spyro push the object (Peace Keepers' and Dream Weavers' cannons,
/// 0x80086AA0 and 0x8007F624), which is state 26 (0x80040458), animation 27: only those two levels have it.</item>
/// <item>The state asked for at 0x80078C70, which contact flag 0x100 hands to Spyro (0x8003FEFC): High Caves asks for 8
/// and 17, Dark Passage for 35.</item>
/// <item>A direct call of the game's set-state routines (0x8003EA68, 0x8003FDC8).</item>
/// </list>
/// States caused by hits are <see cref="UniversalPlayerDamageDependencies"/>. The values are constants in every level;
/// a value this cannot follow is reported, never guessed.</summary>
public static class UniversalPlayerStateRequests
{
    public const uint ContactFlags = 0x80078C4C, RequestedState = 0x80078C70, CurrentState = 0x80078AD0;
    public const uint SetState = 0x8003EA68, SetStateIfAlive = 0x8003FDC8;
    public const uint PushFlag = 0x1000;
    public const int PushState = 26, StateCount = 45;

    /// <summary>The values a register can hold (null: not known). <c>Added</c>: they are the contact flags read back with
    /// these set on top; the flags that were there before came from another write, which is looked at by itself.</summary>
    private readonly record struct Known(uint[]? Values, bool Added = false)
    {
        private const int Most = 16;
        public static Known Of(IEnumerable<uint> values, bool added = false)
        {
            uint[] all = [.. values.Distinct().Order()];
            return all.Length <= Most ? new(all, added) : default;
        }
        public Known Or(Known other) => Values == null || other.Values == null ? default : Same(other) ? this : Of(Values.Concat(other.Values), Added || other.Added);
        public bool Same(Known other) => Added == other.Added && (Values == other.Values || Values != null && other.Values != null && Values.AsSpan().SequenceEqual(other.Values));
    }

    /// <summary>The states this code can ask for, and the instructions whose state or contact flags it cannot tell.
    /// <paramref name="entries"/>: where the code is entered from outside it (nothing is known there); places no
    /// instruction of the code leads to count as such by themselves.</summary>
    public static (IReadOnlyList<UniversalPlayerStateRequest> Requests, IReadOnlyList<uint> Unknown) Analyze(UniversalOverlay source,
        IEnumerable<uint> instructions, IEnumerable<uint>? entries = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        SortedSet<uint> code = [.. instructions];
        HashSet<uint> slots = [.. code.Where(pc => code.Contains(pc - 4) && UniversalMips.IsBranch(source.Word(pc - 4)))], targets = [];
        Dictionary<uint, uint[]> next = [];
        foreach (uint pc in code)
        {
            uint word = source.Word(pc); uint[] to;
            if (!UniversalMips.IsBranch(word)) to = [pc + 4];
            else if (UniversalMips.IsJal(word) || UniversalMips.IsJalr(word)) to = [pc + 8];
            else if (UniversalMips.IsJr(word)) to = UniversalMips.Rs(word) == 31 ? [] : [.. UniversalDispatchAnalysis.ResolveJumpTable(source, pc)?.Targets ?? []];
            else to = UniversalMips.IsUnconditionalBranch(word) ? [UniversalMips.BranchTarget(word, pc)] : [UniversalMips.BranchTarget(word, pc), pc + 8];
            next[pc] = to = [.. to.Where(code.Contains).Distinct()];
            if (!slots.Contains(pc)) targets.UnionWith(to); // (a delay slot belongs to its jump; what follows it is not reached from it)
        }
        Dictionary<uint, Known[]> before = []; Queue<uint> work = new();
        foreach (uint pc in code.Where(pc => !targets.Contains(pc) && !slots.Contains(pc)).Concat(entries ?? []).Where(code.Contains).Distinct())
        { before[pc] = Nothing(); work.Enqueue(pc); }
        // Follow every path until nothing changes; where paths meet, a register can hold what either brings.
        while (work.TryDequeue(out uint pc))
        {
            var after = Run(pc, (Known[])before[pc].Clone(), null, null);
            // On the way a comparison finds two registers equal, one that is known tells the other.
            uint at = source.Word(pc); (uint To, int Register, Known Is)? equal = null;
            if (UniversalMips.Op(at) is 4 or 5 && UniversalMips.BranchTarget(at, pc) is var target && target != pc + 8)
            {
                int a = UniversalMips.Rs(at), b = UniversalMips.Rt(at); var known = before[pc]; uint slot = source.Contains(pc + 4) ? source.Word(pc + 4) : 0;
                int written = UniversalMips.IsStore(slot) || UniversalMips.IsBranch(slot) ? 0 : UniversalMips.Op(slot) == 0 ? UniversalMips.Rd(slot) : UniversalMips.Rt(slot);
                foreach (var (which, other) in new[] { (a, b), (b, a) })
                    if (known[which].Values == null && known[other] is { Values: not null, Added: false } && written != which) equal = (UniversalMips.Op(at) == 4 ? target : pc + 8, which, known[other]);
            }
            var straight = after;
            foreach (uint to in next[pc])
            {
                after = straight;
                if (equal is { } e && e.To == to) { after = (Known[])straight.Clone(); after[e.Register] = e.Is; }
                if (!before.TryGetValue(to, out var old)) { before[to] = (Known[])after.Clone(); work.Enqueue(to); continue; }
                bool changed = false;
                for (int r = 1; r < 32; r++) { var both = old[r].Or(after[r]); if (!both.Same(old[r])) { old[r] = both; changed = true; } }
                if (changed) work.Enqueue(to);
            }
        }
        List<UniversalPlayerStateRequest> requests = []; List<uint> unknown = [];
        foreach (var (pc, known) in before) Run(pc, (Known[])known.Clone(), requests, unknown);
        return ([.. requests.Distinct().OrderBy(r => r.Pc).ThenBy(r => r.State)], [.. unknown.Distinct().Order()]);

        static Known[] Nothing() { var r = new Known[32]; r[0] = new([0]); return r; }

        // One instruction, or a jump with its delay slot (which runs before the jump is taken).
        Known[] Run(uint pc, Known[] registers, List<UniversalPlayerStateRequest>? asked, List<uint>? unclear)
        {
            uint word = source.Word(pc);
            if (!UniversalMips.IsBranch(word)) { Step(pc, word); return registers; }
            if (source.Contains(pc + 4) && !UniversalMips.IsBranch(source.Word(pc + 4))) Step(pc + 4, source.Word(pc + 4));
            if (UniversalMips.IsJal(word) && UniversalMips.BranchTarget(word, pc) is SetState or SetStateIfAlive) Ask(pc, registers[4]);
            if (UniversalMips.IsJal(word) || UniversalMips.IsJalr(word))
                for (int r = 1; r < 32; r++) if (r is not (>= 16 and <= 23) and not (>= 28 and <= 30)) registers[r] = default; // (a call keeps s0-s7, gp, sp, fp)
            return registers;

            void Ask(uint at, Known state)
            {
                if (state.Values == null || state.Added || state.Values.Any(s => s >= StateCount)) { unclear?.Add(at); return; }
                foreach (uint s in state.Values) asked?.Add(new(at, (int)s));
            }
            void Step(uint at, uint w)
            {
                int rs = UniversalMips.Rs(w), rt = UniversalMips.Rt(w), op = UniversalMips.Op(w), fn = UniversalMips.Fn(w);
                bool Reaches(params uint[] addresses) => registers[rs] is { Values: { } bases, Added: false } && bases.Any(b => addresses.Contains(unchecked(b + (uint)UniversalMips.SImm(w))));
                if (UniversalMips.IsStore(w))
                {
                    if (Reaches(RequestedState, CurrentState)) Ask(at, registers[rt]);
                    else if (Reaches(ContactFlags))
                    {
                        if (registers[rt].Values is not { } flags) unclear?.Add(at);
                        else if (flags.Any(f => (f & PushFlag) != 0)) asked?.Add(new(at, PushState));
                    }
                    return;
                }
                if (op is 0x10 or 0x12 && rs is not (0 or 2) || op == 0x32) return; // (coprocessor writes: no register of the CPU changes)
                int written = op == 0 ? UniversalMips.Rd(w) : rt;
                if (written == 0) return;
                if (op == 35 && Reaches(ContactFlags)) { registers[written] = new([0], true); return; }
                bool two = op == 0, added = registers[rs].Added || two && registers[rt].Added;
                bool keeps = op is 12 or 13 || two && fn is 0x24 or 0x25 || two && fn == 0x21 && (rs == 0 || rt == 0); // (and/or of flags, or a plain copy)
                List<uint> results = [];
                foreach (uint? left in Each(registers[rs]))
                    foreach (uint? right in two ? Each(registers[rt]) : [null])
                    {
                        UniversalMipsState values = new(); values[rs] = left; if (two && rt != rs) values[rt] = right;
                        if (written != rs && !(two && written == rt)) values[written] = null;
                        values.Apply(w);
                        if (added && !keeps || values[written] is not uint v) { registers[written] = default; return; }
                        results.Add(v);
                    }
                registers[written] = Known.Of(results, added);
            }
            static IEnumerable<uint?> Each(Known k) => k.Values == null ? [null] : k.Values.Select(v => (uint?)v);
        }
    }

    /// <summary>The animations of Spyro's that these states play, by the game's own table.</summary>
    public static IReadOnlyList<int> AnimationIds(IEnumerable<int> states, byte[] originalExecutable) =>
        UniversalPlayerDamageDependencies.MapStates(states, originalExecutable);
}
