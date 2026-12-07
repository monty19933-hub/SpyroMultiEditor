using System.Buffers.Binary;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>Copies one of Spyro's movement states, as a level's own code does it, from that level (the donor) into a program
/// for a level whose code lacks it. Spyro 2 (USA) and Year of the Dragon (USA Rev 1) do Spyro's special states in each
/// level's own code: the executable's state setter calls the level's enter hook with the new state, and the executable's
/// per-frame state switches call the level's per-frame hooks (speeds, moves, checks; Year of the Dragon one more), each a
/// function of the level's overlay that switches on the state through a jump table (<see cref="SinkProgram"/> measured
/// this for sinking). A state a level's switches send to their common end does nothing there, and Spyro stands frozen or
/// the game stops.
/// <para>For each hook and state the copy is: the donor function's start (its stack frame, the registers it saves and sets
/// up, its switch's bound test) with the jump through the table made a jump straight to the copied case; the case itself
/// (to the next case of the switch); and the function's common end (its registers back, its return). Branches and jumps
/// inside these three are re-aimed; calls into the executable stay as they are (it is the same in every level); anything
/// else (a call into the donor's other code, its data, a second jump table) is refused, so a copy never reaches code it
/// did not bring.</para></summary>
public static class StateCopy
{
    /// <summary>A function's state switch: the state less <see cref="K"/> under <see cref="N"/>, its table's entries, the
    /// instruction that loads the entry and the jr that goes through it.</summary>
    public sealed record Switch(uint Function, int K, int N, uint[] Entries, uint TableLoad, uint Jr, uint Default);

    /// <summary>The copied words (to run at the address given) and where each copied state's start lies.</summary>
    public sealed record Copy(uint[] Words, IReadOnlyDictionary<int, uint> Starts);

    private static int Simm(uint w) => (short)(w & 0xFFFF);

    /// <summary>The state switch of the function at <paramref name="function"/> (null: none where the editor looks).</summary>
    public static Switch? Find(Func<uint, uint?> word, uint function)
    {
        for (uint a = function + 4; a < function + 0x400; a += 4)
        {
            if (word(a) is not { } x) return null;
            if (x >> 26 != 11 || ((x >> 16) & 31) != 2) continue;
            uint p = word(a - 4) ?? 0;
            int k = p >> 26 == 9 && ((p >> 16) & 31) == ((x >> 21) & 31) ? -Simm(p) : 0;
            int n = (int)(x & 0xFFFF);
            uint? hi = null;
            for (uint b = a + 4; b < a + 48; b += 4)
            {
                if (word(b) is not { } y) return null;
                if (y >> 26 == 15 && ((y >> 16) & 31) == 1) hi = (y & 0xFFFF) << 16;
                else if (y >> 26 == 35 && ((y >> 21) & 31) == 1 && ((y >> 16) & 31) == 2 && hi is { } h)
                {
                    uint table = (uint)(h + Simm(y));
                    var entries = new uint[n];
                    for (int i = 0; i < n; i++) { if (word(table + 4 * (uint)i) is not { } e) return null; entries[i] = e; }
                    for (uint c = b + 4; c < b + 16; c += 4)
                        if (word(c) is { } z && z >> 26 == 0 && (z & 63) == 8 && ((z >> 21) & 31) == 2)
                        {
                            uint common = entries.GroupBy(e => e).OrderByDescending(g => g.Count()).First().Key;
                            return new(function, k, n, entries, b, c, common);
                        }
                    return null;
                }
            }
            return null;
        }
        return null;
    }

    /// <summary>Whether the function's switch has a case of its own for <paramref name="state"/>.</summary>
    public static bool Has(Switch s, int state) => state - s.K >= 0 && state - s.K < s.N && s.Entries[state - s.K] != s.Default;

    /// <summary>Copies the <paramref name="states"/>' cases of the function at <paramref name="function"/> (with its start
    /// and end) to run at <paramref name="at"/>. A case that goes on into code it shares with other cases (a common tail:
    /// a sound, the state setter, a store before the end) brings that code too, up to its own jump or the function's end.
    /// <paramref name="overlayStart"/>/<paramref name="overlayEnd"/>: the donor's code (what is not the executable);
    /// <paramref name="sharedData"/>: addresses in it every level holds the same (Year of the Dragon's overlay header),
    /// which the copy may still read. Refused (<see cref="InvalidDataException"/>) when a case reaches anything else.</summary>
    public static Copy Port(Func<uint, uint?> word, uint function, IReadOnlyList<int> states, uint at, uint overlayStart, uint overlayEnd, Func<uint, bool>? sharedData = null)
    {
        var sw = Find(word, function) ?? throw new InvalidDataException($"The donor's state hook at 0x{function:X8} has no state switch where the editor looks.");
        uint W(uint a) => word(a) ?? throw new InvalidDataException($"The donor's code at 0x{a:X8} can't be read.");
        // The function's common end: from the switch's default to its jr ra (and the delay slot).
        uint end = sw.Default;
        while (W(end) != 0x03E00008)
        {
            uint e = W(end);
            if (IsBranch(e) || e >> 26 is 2 or 3 || end > sw.Default + 4 * 32) throw new InvalidDataException("The donor's state hook does not end the way the editor expects.");
            end += 4;
        }
        uint epilogueEnd = end + 8, prologueEnd = sw.Jr + 8;
        var cases = new HashSet<uint>(sw.Entries);
        var words = new List<uint>();
        var starts = new Dictionary<int, uint>();
        var fixups = new List<(int Index, uint Source)>();   // words aimed at the function's end, fixed once its copy's place is known
        bool Leaves(uint w) => w >> 26 == 2 || (w >> 26 == 4 && ((w >> 16) & 31) == 0 && ((w >> 21) & 31) == 0) || (w >> 26 == 0 && (w & 63) == 8);
        static uint? Target(uint source, uint w)
        {
            if (IsBranch(w)) return (uint)(source + 4 + 4 * Simm(w));
            if (w >> 26 == 2) return (source & 0xF0000000) | ((w & 0x03FFFFFF) << 2);
            return null;
        }
        foreach (int state in states)
        {
            if (!Has(sw, state)) throw new InvalidDataException($"The donor's state hook at 0x{function:X8} has no case for state {state}.");
            uint caseStart = sw.Entries[state - sw.K];
            uint caseEnd = sw.Entries.Where(e => e > caseStart).DefaultIfEmpty(overlayEnd).Min();
            if (caseEnd - caseStart > 4 * 600) throw new InvalidDataException($"The donor's case for state {state} is longer than the editor copies.");
            if (caseEnd != sw.Default && !Leaves(W(caseEnd - 8)))
                throw new InvalidDataException($"The donor's case for state {state} runs on into another case.");
            // The blocks to copy: the case, then every shared tail it reaches (each up to its own jump, the function's end,
            // or another block it runs on into).
            var blocks = new List<(uint Start, uint End, uint? FallTo)> { (caseStart, caseEnd, caseEnd == sw.Default ? sw.Default : null) };
            bool Inside(uint t) => t >= function && t < prologueEnd || t >= sw.Default && t < epilogueEnd || blocks.Any(b => t >= b.Start && t < b.End);
            for (int k = 0; k < blocks.Count; k++)
                for (uint s = blocks[k].Start; s < blocks[k].End; s += 4)
                {
                    if (Target(s, W(s)) is not { } t || t < overlayStart || Inside(t)) continue;
                    if (t < function || t >= overlayEnd || blocks.Count > 24) throw new InvalidDataException($"The donor's state {state} code goes to code the editor does not copy (0x{s:X8}).");
                    uint e = t; uint? fall = null;
                    while (true)
                    {
                        if (e == sw.Default) { fall = sw.Default; break; }
                        if (e != t && blocks.FirstOrDefault(b => b.Start == e) is { End: > 0 }) { fall = e; break; }
                        if (e - t > 4 * 128) throw new InvalidDataException($"The donor's state {state} code goes to a long stretch of code the editor does not copy (0x{t:X8}).");
                        if (Leaves(W(e))) { e += 8; break; }
                        e += 4;
                    }
                    blocks.Add((t, e, fall));
                }
            uint proAt = at + 4 * (uint)words.Count;
            starts[state] = proAt;
            // Where each block's copy lies: the prologue, then the blocks in order (each that runs on gets a jump and a nop).
            var places = new List<uint>();
            uint place = proAt + (prologueEnd - function);
            foreach (var b in blocks) { places.Add(place); place += b.End - b.Start + (b.FallTo is null ? 0u : 8u); }
            uint caseAt = places[0];
            uint? Map(uint t)
            {
                if (t >= function && t < prologueEnd) return proAt + (t - function);
                for (int k = 0; k < blocks.Count; k++)
                    if (t >= blocks[k].Start && t < blocks[k].End) return places[k] + (t - blocks[k].Start);
                return null;
            }
            void Aim(uint target)
            {
                if (target >= sw.Default && target < epilogueEnd) { fixups.Add((words.Count, target)); words.Add(0x08000000u); }
                else words.Add(0x08000000u | ((Map(target)!.Value >> 2) & 0x03FFFFFF));
            }
            void Emit(uint source, uint w)
            {
                uint dest = at + 4 * (uint)words.Count;
                if (source == sw.TableLoad) { words.Add(0); return; }
                if (source == sw.Jr) { words.Add(0x08000000u | ((caseAt >> 2) & 0x03FFFFFF)); return; }
                if (IsBranch(w))
                {
                    uint t = (uint)(source + 4 + 4 * Simm(w));
                    if (t >= sw.Default && t < epilogueEnd) { fixups.Add((words.Count, t)); words.Add(w); return; }
                    uint m = Map(t) ?? throw new InvalidDataException($"The donor's state {state} code branches out of what the editor copies (0x{source:X8}).");
                    words.Add(WithBranch(w, dest, m)); return;
                }
                uint op = w >> 26;
                if (op is 2 or 3)
                {
                    uint t = (source & 0xF0000000) | ((w & 0x03FFFFFF) << 2);
                    if (t < overlayStart) { words.Add(w); return; }   // the executable
                    if (op == 2 && (t >= sw.Default && t < epilogueEnd || Map(t) is not null)) { Aim(t); return; }
                    throw new InvalidDataException($"The donor's state {state} code calls or jumps into code the editor does not copy (0x{source:X8}).");
                }
                if (op == 0 && (w & 63) == 8 && ((w >> 21) & 31) != 31)
                    throw new InvalidDataException($"The donor's state {state} code jumps through a table the editor does not copy (0x{source:X8}).");
                words.Add(w);
            }
            for (uint s = function; s < prologueEnd; s += 4) Emit(s, W(s));
            foreach (var b in blocks)
            {
                for (uint s = b.Start; s < b.End; s += 4)
                {
                    uint w = W(s);
                    CheckData(word, s, w, b.End, overlayStart, overlayEnd, sharedData, state);
                    Emit(s, w);
                }
                if (b.FallTo is { } fall) { Aim(fall); words.Add(0); }
            }
        }
        uint epilogueAt = at + 4 * (uint)words.Count;
        for (uint s = sw.Default; s < epilogueEnd; s += 4) words.Add(W(s));
        foreach (var (index, target) in fixups)
        {
            uint dest = at + 4 * (uint)index, mapped = epilogueAt + (target - sw.Default), w = words[index];
            words[index] = IsBranch(w) ? WithBranch(w, dest, mapped) : 0x08000000u | ((mapped >> 2) & 0x03FFFFFF);
        }
        return new([.. words], starts);
    }

    /// <summary>Refuses a case that reads or writes the donor's own data through a hi/lo pair (other than shared data).</summary>
    private static void CheckData(Func<uint, uint?> word, uint s, uint w, uint caseEnd, uint overlayStart, uint overlayEnd, Func<uint, bool>? shared, int state)
    {
        if (w >> 26 != 15) return;
        uint rt = (w >> 16) & 31;
        for (uint y = s + 4; y < Math.Min(s + 40, caseEnd); y += 4)
        {
            if (word(y) is not { } v) return;
            if (((v >> 21) & 31) == rt && (v >> 26) is 9 or 32 or 33 or 35 or 36 or 37 or 40 or 41 or 43)
            {
                uint t = (uint)(((w & 0xFFFF) << 16) + Simm(v));
                if (t >= overlayStart && t < overlayEnd && !(shared?.Invoke(t) ?? false))
                    throw new InvalidDataException($"The donor's state {state} code uses data of its own level (0x{t:X8}) the editor does not copy.");
                return;
            }
            if (((v >> 16) & 31) == rt && v >> 26 != 43 && v >> 26 != 40 && v >> 26 != 41) return;   // the register is set again
        }
    }

    internal static bool IsBranch(uint w)
    {
        uint op = w >> 26;
        return op is 4 or 5 or 6 or 7 || (op == 1 && ((w >> 16) & 31) is 0 or 1 or 16 or 17);
    }

    private static uint WithBranch(uint w, uint at, uint target)
    {
        int off = (int)(target - (at + 4)) / 4;
        if (off is < short.MinValue or > short.MaxValue) throw new InvalidDataException("A copied branch would reach too far.");
        return (w & 0xFFFF0000) | (ushort)off;
    }
}
