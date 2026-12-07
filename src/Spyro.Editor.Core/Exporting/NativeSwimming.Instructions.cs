using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.Exporting;

public static partial class NativeSwimming
{
    /// <summary>Schedules local instruction sequences before their label fixups are applied.
    /// Each label is a boundary, including those for pose tables and other embedded data.</summary>
    private static void ScheduleInstructions(List<UniversalAsmItem> items, HashSet<string> dataLabels)
    {
        bool executable = true;
        foreach (var item in items)
        {
            if (item.Label is { } label) executable = !dataLabels.Contains(label);
            else if (executable && item.Word is uint word && UniversalMips.IsPcRelative(word)
                && item.Fix.Kind != UniversalFixKind.BranchLabel)
                return;
        }

        List<UniversalAsmItem> scheduled = new(items.Count);
        int start = 0;
        uint preceding = 0;
        bool afterWrapper = false;
        executable = false; // Keep the entry wrapper identical for existing overlay readers.
        for (int end = 0; end <= items.Count; end++)
        {
            if (end < items.Count && items[end].Label == null) continue;
            var block = items.GetRange(start, end - start);
            if (executable && block.Count > 0) ScheduleBlock(block, preceding);
            if (block.Count > 0) preceding = executable ? block[^1].Word!.Value : 0;
            scheduled.AddRange(block);
            if (end == items.Count) break;
            string label = items[end].Label!;
            scheduled.Add(items[end]);
            afterWrapper |= label == "swim";
            executable = afterWrapper && !dataLabels.Contains(label);
            start = end + 1;
        }
        items.Clear();
        items.AddRange(scheduled);
    }

    private static void ScheduleBlock(List<UniversalAsmItem> block, uint preceding)
    {
        uint Word(int i) => i >= 0 ? block[i].Word!.Value : i == -1 ? preceding : 0;

        // Absolute loads in one block often use the same $at high half.
        int? high = null;
        for (int i = 0; i < block.Count; i++)
        {
            uint word = Word(i), previous = Word(i - 1);
            if (UniversalMips.IsBranch(previous) || !RegisterUse(word, out _, out uint writes))
                high = null;
            else if (UniversalMips.Op(word) == 15 && UniversalMips.Rt(word) == At && block[i].Fix.Kind == UniversalFixKind.None)
            {
                int value = UniversalMips.Imm(word);
                if (high == value && !CoprocessorOrMultiply(previous) && !CoprocessorOrMultiply(Word(i - 2)) &&
                    (!HasLoadDelay(previous) || i + 1 < block.Count && AllowsLoad(UniversalMips.Rt(previous), Word(i + 1))))
                {
                    block.RemoveAt(i--);
                    continue;
                }
                high = value;
            }
            else if ((writes & Register(At)) != 0 || UniversalMips.IsBranch(word))
                high = null;
        }

        // A following instruction can already occupy the load delay if it uses other registers.
        for (int i = 0; i + 2 < block.Count; i++)
        {
            uint load = Word(i), previous = Word(i - 1);
            if (OrdinaryLoad(load) && Word(i + 1) == 0 && !UniversalMips.IsBranch(previous)
                && !CoprocessorOrMultiply(previous) && AllowsLoad(UniversalMips.Rt(load), Word(i + 2)))
                block.RemoveAt(i + 1);
        }

        // The preceding instruction can sometimes fill a delay slot. Branches still
        // see the values they originally tested, and a jump's link register stays live.
        for (int i = 1; i + 1 < block.Count; i++)
        {
            uint word = Word(i), prior = Word(i - 1), before = Word(i - 2);
            if (Word(i + 1) != 0 || prior == 0 || UniversalMips.IsBranch(before) || HasLoadDelay(before)
                || CoprocessorOrMultiply(before) || !RegisterUse(prior, out uint priorReads, out uint priorWrites)
                || !RegisterUse(word, out uint reads, out uint writes))
                continue;
            bool arithmetic = Alu(prior);
            bool branch = UniversalMips.IsBranch(word);
            if (branch ? !(arithmetic || Store(prior)) : !(arithmetic && OrdinaryLoad(word))) continue;
            if (((priorWrites & (reads | writes)) | (writes & (priorReads | priorWrites))) != 0) continue;
            (block[i - 1], block[i]) = (block[i], block[i - 1]);
            block.RemoveAt(i + 1);
        }
    }

    private static bool AllowsLoad(int target, uint next) => RegisterUse(next, out uint reads, out uint writes)
        && ((reads | writes) & Register(target)) == 0;

    private static uint Register(int index) => index == 0 ? 0 : 1u << index;
    private static bool OrdinaryLoad(uint word) => UniversalMips.Op(word) is 32 or 33 or 35 or 36 or 37;
    private static bool Store(uint word) => UniversalMips.Op(word) is 40 or 41 or 43;
    private static bool Alu(uint word) => UniversalMips.Op(word) is >= 9 and <= 15
        || UniversalMips.Op(word) == 0 && UniversalMips.Fn(word) is 0 or 2 or 3 or 4 or 6 or 7
            or 0x21 or 0x23 or 0x24 or 0x25 or 0x26 or 0x27 or 0x2A or 0x2B;
    private static bool HasLoadDelay(uint word) => UniversalMips.IsLoad(word) || UniversalMips.Op(word) is >= 0x10 and <= 0x13;
    private static bool CoprocessorOrMultiply(uint word) => UniversalMips.Op(word) is >= 0x10 and <= 0x13
        || UniversalMips.Op(word) == 0 && UniversalMips.Fn(word) is >= 0x10 and <= 0x1B;

    private static bool RegisterUse(uint word, out uint reads, out uint writes)
    {
        uint rs = Register(UniversalMips.Rs(word)), rt = Register(UniversalMips.Rt(word));
        reads = writes = 0;
        switch (UniversalMips.Op(word))
        {
            case 0:
                int function = UniversalMips.Fn(word);
                if (function is 8 or 9)
                {
                    reads = rs;
                    if (function == 9) writes = Register(UniversalMips.Rd(word));
                    return true;
                }
                if (!Alu(word)) return false;
                reads = function is 0 or 2 or 3 ? rt : rs | rt;
                writes = Register(UniversalMips.Rd(word));
                return true;
            case 1 when UniversalMips.IsPcRelative(word):
                reads = rs;
                if (UniversalMips.Rt(word) is 16 or 17) writes = Register(Ra);
                return true;
            case 2: return true;
            case 3: writes = Register(Ra); return true;
            case 4 or 5: reads = rs | rt; return true;
            case 6 or 7: reads = rs; return true;
            case 15: writes = rt; return true;
            case >= 9 and <= 14 or 32 or 33 or 35 or 36 or 37:
                reads = rs;
                writes = rt;
                return true;
            case 40 or 41 or 43:
                reads = rs | rt;
                return true;
            default: return false;
        }
    }
}
