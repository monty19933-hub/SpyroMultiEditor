using System.Buffers.Binary;
using System.Text;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;
using Second = Spyro.Editor.Core.Spyro2.Spyro2FlyIn;
using Third = Spyro.Editor.Core.YearOfTheDragon.YearOfTheDragonFlyIn;

namespace Spyro.Editor.Core.Universal;

/// <summary>The Japanese bonus hunt on the two US sequels. These are passive models with a
/// small level-local update. They never call a host gem's credit or story reward routine.</summary>
internal static class JapanesePickups
{
    internal sealed record Item(int Index, int Class, int Bit, string? Message, float Height, int SourceClass);

    internal static byte[] SecondGame(byte[] overlay, uint updateReturn, int level, List<Item> items)
        => Append(overlay, (int)(updateReturn - Spyro2Overlay.Base), level, 0, items);

    internal static byte[] ThirdGame(byte[] overlay, YearOfTheDragonLevel level, byte[] entry, YotdForeignReport report, out int[] eggBits)
    {
        eggBits = [];
        var models = report.Kinds.Select(k => (k.Class, Kind: YearOfTheDragonForeign.Find(k.Kind)))
            .Where(p => p.Kind != null && CrossoverBonus.IsJapanese(p.Kind.SourceClass) && CrossoverBonus.IsBonus(p.Kind))
            .ToDictionary(p => p.Class, p => p.Kind!.SourceClass);
        if (models.Count == 0) return overlay;
        var area = new YearOfTheDragonArea(level, 0);
        var (offset, size) = YearOfTheDragonAreaData.Subfiles(entry, level.Name)[area.LogicSubfile];
        var file = YearOfTheDragonLogicFile.Parse(entry.AsSpan(offset, size).ToArray(), level.Name);
        int records = file.Block(YearOfTheDragonLogicFile.ObjectBlock).Item1 + 8;
        // Ask the story allocator for its actual choices, including all subareas, before
        // consuming any spare bits. Its real pass happens later on the unchanged entry.
        var used = YearOfTheDragonObjectives.UsedBits(level, entry);
        var (_, story) = YearOfTheDragonObjectives.AssignBits(level, entry, YearOfTheDragonObjectives.ClassesOf(report));
        used.UnionWith(story.Select(p => p.Bit));
        var spare = new Queue<int>(Enumerable.Range(0, 256).Reverse().Where(i => !used.Contains(i)));
        List<Item> items = [];
        var messages = new Queue<string?>(report.Messages);
        for (int i = 0; i < file.ObjectCount; i++)
        {
            int at = offset + records + i * YotdAreaObject.RecordBytes;
            int cls = BinaryPrimitives.ReadUInt16LittleEndian(entry.AsSpan(at + 0x36));
            if (!models.TryGetValue(cls, out int source) || entry[at + 0x48] == YearOfTheDragonLevelWriter.RemovedState) continue;
            int bit = -1;
            if (CrossoverBonus.IsEgg(source) && !spare.TryDequeue(out bit))
                throw new InvalidDataException($"{level.Name} needs a free save bit for each dragonfly egg. Place fewer bonus eggs.");
            string? text = source == CrossoverBonus.Sign && messages.TryDequeue(out var msg) ? msg : null;
            items.Add(new(i, cls, bit, text, BinaryPrimitives.ReadInt32LittleEndian(entry.AsSpan(at + 0x14)) / 16f, source));
        }
        eggBits = [.. items.Where(i => i.Bit >= 0).Select(i => i.Bit)];
        return Append(overlay, Third.FrameHookOffset, level.Index, records, items);
    }

    internal static byte[] Append(byte[] overlay, int hook, int level, int records, List<Item> items)
    {
        if (items.Count == 0) return overlay;
        bool third = records != 0;
        uint previous = BinaryPrimitives.ReadUInt32LittleEndian(overlay.AsSpan(hook));
        if (!third && previous != 0x03E00008 && previous >> 26 != 2)
            throw new InvalidDataException("Unexpected level update when adding the Japanese pickups.");
        int at = (overlay.Length + 3) & ~3;
        uint address = (third ? YearOfTheDragonObjectiveCode.OverlayBase : Spyro2Overlay.Base) + (uint)at;
        int eggs = items.Count(i => i.Bit >= 0);
        string HintOf(Item i) => i.Bit >= 0 ? "" : UniversalSpecialBehaviors.NormalizeSignLine(i.Message ?? "").Trim();
        // Each post speaks from its own altitude. Share identical strings, keeping
        // hand-written messages separate so they still work after the last pickup.
        var targets = items.Where(i => i.Bit >= 0).Select(i => (i.SourceClass, i.Height)).ToList();
        var custom = items.Select(HintOf).Where(h => h.Length > 0).Distinct().ToList();
        string Clue(Item i) => CrossoverBonus.HuntHint(targets, [i.Height]);
        var hints = items.Where(i => i.Bit < 0 && HintOf(i).Length == 0).Select(Clue).Distinct().ToList();
        int Post(Item i) => HintOf(i) is { Length: > 0 } h ? 1 + custom.IndexOf(h)
            : 1 + custom.Count + hints.IndexOf(Clue(i));
        uint bits = (third ? Third.Bits : Second.Bits) + (uint)(32 * level);
        var c = new NativeCaveAssembler().Code("JapaneseHunt");
        void Load(string rd, uint src) => c.LuiHi("t8", src).LoLoad(0x23, rd, "t8", src);
        void Require(uint src, int value)
        {
            Load("t0", src);
            c.Li("t1", value).Bne("t0", "t1", "Out").Nop();
        }
        // Reserve the standard argument home area and keep the prior hook's arguments intact.
        string[] save = ["ra","s0","s1","s2","s3","s4","s5","s6","s7","a0","a1","a2","a3","v0","v1"];
        c.Addiu("sp", "sp", -88);
        for (int i = 0; i < save.Length; i++) c.Sw(save[i], 20 + 4 * i, "sp");
        if (third) c.Jal("TextFrame").Nop();
        if (third && previous != 0) c.Jal(previous).Nop();
        if (third)
        {
            // The extra homeworld and its levels carry this level's code (YearOfTheDragonNewWorld): their eggs work there too,
            // each remembered in that place's own bits (84(sp): how far they are from this level's).
            const int first = YearOfTheDragonNewWorld.HomeIndex;
            Load("t0", Third.LevelWord);
            c.Li("t1", level).Beq("t0", "t1", "Here").Subu("t2", "t0", "t1");
            c.Addiu("t1", "t0", -first).Sltiu("t1", "t1", 1 + YearOfTheDragonNewWorld.MaxLevels).Beqz("t1", "Out").Nop();
            c.Label("Here").Sll("t2", "t2", 5).Sw("t2", 84, "sp");
        }
        else Require(Spyro2ObjectiveExe.Level, level);
        Require(third ? Third.Paused : Second.GameState, 0);
        if (third)
        {
            Require(Third.SubAreaWord, 0);
            Require(Third.LoadPhase, -1);
        }
        Load("s0", third ? Third.LogicFile : Second.Objects);
        c.Nop().Beqz("s0", "Out").Nop();
        if (third) c.La("t0", (uint)records).Addu("s0", "s0", "t0");
        c.La("s1", "Rows").La("s2", "End").La("s3", third ? Third.Spyro : Second.Spyro);
        c.La("s4", "Timer").Move("s5", "zero").Move("s6", "zero"); // eggs collected, sign in reach
        c.La("t2", 1856 * 1856).Sw("t2", 16, "sp");
        c.Label("Each").Lw("t0", 0, "s1").Lw("t1", 4, "s1").Addu("s7", "s0", "t0");
        c.Lhu("t2", 0x36, "s7").Lw("t3", 8, "s1").Bne("t2", "t1", "Next").Nop();
        c.Beqz("t3", "Distance").Lw("t4", 12, "s1");
        if (third) c.Lw("t6", 84, "sp").Nop().Addu("t3", "t3", "t6");
        c.Lw("t5", 0, "t3").Nop().And("t6", "t4", "t5").Bnez("t6", "Hide").Nop();
        c.Lbu("t0", 0x46, "s7").Nop().Addiu("t0", "t0", 2).Sb("t0", 0x46, "s7");
        // Check the vertical separation before the horizontal distance. A sign on a
        // balcony must not activate from a tunnel below it. Use the same units in both hosts.
        c.Label("Distance");
        foreach (int axis in new[] { 8, 0, 4 })
        {
            c.Lw("t0", 0x0C + axis, "s7").Lw("t1", axis, "s3").Nop().Subu("t0", "t0", "t1");
            c.Addiu("t1", "t0", 1856).Sltiu("t1", "t1", 3713).Beqz("t1", "Next").Nop();
            if (axis == 8) c.Move("t7", "t0");
            else
            {
                c.Word(0x01080018).Nop().Nop().Word(axis == 0 ? 0x00004812u : 0x00005012u); // mult t0,t0 and mflo t1/t2
                if (axis == 0) c.Move("t9", "t1");
            }
        }
        c.Addu("t2", "t9", "t2").Beqz("t3", "Sign").Nop();
        c.Addiu("t7", "t7", 1100).Sltiu("t7", "t7", 1900).Beqz("t7", "Next").Nop();
        c.La("t0", 800 * 800).Sltu("t0", "t2", "t0").Beqz("t0", "Next").Nop();
        c.Or("t5", "t5", "t4").Sw("t5", 0, "t3").Li("t0", 105).Sw("t0", 0, "s4").Sw("zero", 4, "s4");
        Load("t0", (third ? Third.ModelTable : Second.ModelTable) + 4);
        c.Nop().Beqz("t0", "Hide").Nop().Lbu("a0", 4, "t0").Li("t1", 255).Beq("a0", "t1", "Hide").Move("a1", "s7");
        c.Jal(third ? Third.PlaySound : Second.PlaySound).Move("a2", "zero");
        c.Label("Hide").Addiu("s5", "s5", 1).Li("t0", 0xFD).Sb("t0", 0x48, "s7").B("Next").Nop();
        // Keep the nearest sign in the flame cone, independent of the level's object order.
        c.Label("Sign").Lw("t0", 16, "sp").Nop().Sltu("t0", "t2", "t0").Beqz("t0", "Next").Nop();
        c.Addiu("t7", "t7", 1152).Sltiu("t7", "t7", 2304).Beqz("t7", "Next").Nop();
        c.Lw("a0", 0x0C, "s7").Lw("t0", 0, "s3").Lw("a1", 0x10, "s7").Lw("t1", 4, "s3");
        c.Subu("a0", "a0", "t0").Subu("a1", "a1", "t1");
        c.Sw("t2", 80, "sp").Jal(third ? 0x8004E8A4u : 0x8001B4B8u).Li("a2", 1);
        c.Lbu("t0", 0x0E, "s3").Srl("t1", "v0", 4).Subu("t1", "t1", "t0");
        c.Addiu("t1", "t1", 38).Andi("t1", "t1", 255).Sltiu("t1", "t1", 77);
        c.Beqz("t1", "Next").Lw("t2", 80, "sp");
        c.Lw("s6", 12, "s1").Sw("t2", 16, "sp");
        c.Label("Next").Addiu("s1", "s1", 16).Bne("s1", "s2", "Each").Nop();
        // The host's Circle input opens a temporary hint. A pickup takes priority.
        c.Lw("t0", 0, "s4").Lw("t1", 4, "s4").Bnez("t0", "Tick").Nop();
        c.Beqz("s6", "Out").Nop();
        Load("t0", third ? 0x8006E61Cu : 0x800683A4u);
        c.Nop().Andi("t0", "t0", 0x20).Beqz("t0", "Prompt").Nop();
        c.Li("t0", 120).Move("t1", "s6").Sw("t1", 4, "s4");
        c.Label("Tick").Addiu("t0", "t0", -1).Sw("t0", 0, "s4").Beqz("t1", "Found").Li("t0", eggs);
        for (int i = 0; i < custom.Count; i++)
            c.Li("t2", i + 1).Beq("t1", "t2", $"Custom{i}").Nop();
        // Custom messages win. A default sign acknowledges a completed hunt. With no
        // eggs present it gives a movement tip. No new save fields or timers are needed.
        if (eggs > 0) c.Beq("s5", "t0", "Found").Nop();
        for (int i = 1; i < hints.Count; i++)
            c.Li("t2", custom.Count + 1 + i).Beq("t1", "t2", $"Hint{i}").Nop();
        void Show(string id, string value)
        {
            c.Label(id).La("a0", id + "Text").Li("a1", third ? 256 : 256 - Second.CharWidth * value.Length / 2).B("Draw").Nop();
        }
        const string prompt = "Flame to read", found = "Dragonfly egg found", all = "All dragonfly eggs";
        for (int i = 0; i < hints.Count; i++) Show($"Hint{i}", hints[i]);
        Show("Prompt", prompt);
        for (int i = 0; i < custom.Count; i++) Show($"Custom{i}", custom[i]);
        if (eggs > 1) c.Label("Found").Li("t0", eggs).Bne("s5", "t0", "Single").Nop();
        Show(eggs > 1 ? "Complete" : "Found", eggs > 1 ? all : found);
        // One mutable digit is enough for every generated hunt. The live count
        // comes from the saved bits on this frame, including after a level reload.
        string progress = eggs <= 9 ? $"0 of {eggs} eggs found" : found;
        if (eggs > 1)
        {
            c.Label("Single");
            if (eggs <= 9) c.La("t1", "ProgressText").Addiu("t2", "s5", '0').Sb("t2", 0, "t1");
            Show("Progress", progress);
        }
        c.Label("Draw");
        c.Li("a2", 48).Jal("Text").Li("a3", third ? 6 : Second.TextColour);
        c.Label("Out");
        for (int i = 0; i < save.Length; i++) c.Lw(save[i], 20 + 4 * i, "sp");
        c.Addiu("sp", "sp", 88).Word(third ? 0x03E00008u : previous).Nop();
        // The letters: at the top of the next picture's half in Year of the Dragon, in two areas of our own in Spyro 2.
        string[] shown = [prompt, all, found, progress, .. hints, .. custom];
        if (third) YearOfTheDragonScreenText.Emit(c, shown.Max(t => YearOfTheDragonScreenText.Bytes(t)));
        else
        {
            int longest = shown.Max(Second.Letters);
            Second.EmitText(c, longest * Second.LetterBytes, longest);
            Second.EmitTextAreas(c, longest * Second.LetterBytes);
        }
        void Text(string label, string value)
        {
            c.Label(label + "Text");
            var bytes = Encoding.ASCII.GetBytes(value + "\0\0\0\0");
            for (int i = 0; i <= value.Length; i += 4) c.Word(BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(i)));
        }
        for (int i = 0; i < hints.Count; i++) Text($"Hint{i}", hints[i]);
        Text("Prompt", prompt);
        if (eggs <= 1) Text("Found", found);
        for (int i = 0; i < custom.Count; i++) Text($"Custom{i}", custom[i]);
        if (eggs > 1) { Text("Progress", progress); Text("Complete", all); }
        c.Label("Timer").Word(0).Word(0).Label("Rows");
        foreach (var item in items)
            c.Word((uint)(item.Index * 0x58)).Word((uint)item.Class)
                .Word(item.Bit < 0 ? 0 : bits + (uint)(item.Bit / 32 * 4)).Word(item.Bit < 0 ? (uint)Post(item) : 1u << (item.Bit & 31));
        c.Label("End");
        c.Address = address;
        var words = c.Encode(c.Labels.ToDictionary(e => e.Key, e => address + (uint)(4 * e.Value)));
        byte[] result = new byte[(at + 4 * words.Length + 2047) & ~2047];
        overlay.CopyTo(result, 0);
        for (int i = 0; i < words.Length; i++) BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(at + 4 * i), words[i]);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(hook), third ? address : 0x08000000u | ((address >> 2) & 0x03FFFFFF));
        return result;
    }
}
