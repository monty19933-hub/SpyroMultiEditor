using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Words written on the screen from the game's update (YearOfTheDragonScreenText), played with the game's own order of things: the
/// update, then a picture in the other half of the drawing memory, handed over once the chip has finished the one before.</summary>
static class ScreenTextFree
{
    private const uint Low = 0x80190000, Cursor = 0x8006C744, First = 0x8006FCDC, Second = 0x8006FD50, Code = 0x80100000;

    /// <summary>Programs that write (each calls the one before it), in the order they came into the level.</summary>
    private static uint Chain(ObjectivesCpu cpu, params string[][] programs)
    {
        uint at = Code, own = 0;
        foreach (string[] texts in programs)
        {
            var c = new NativeCaveAssembler().Code("Writer");
            c.Label("Frame").Addiu("sp", "sp", -24).Sw("ra", 20, "sp").Jal("TextFrame").Nop();
            if (own != 0) c.Jal(own).Nop();
            // The word in front of a program: how many of its texts it writes now.
            for (int i = 0; i < texts.Length; i++)
                c.La("t0", "Shown").Lw("t0", 0, "t0").Li("t1", i + 1).Sltu("t0", "t0", "t1").Bnez("t0", $"Skip{i}").Nop().La("a0", $"Words{i}").Li("a1", 256).Li("a2", 198).Jal("Text").Li("a3", 2).Label($"Skip{i}");
            c.Lw("ra", 20, "sp").Nop().Jr("ra").Addiu("sp", "sp", 24);
            YearOfTheDragonScreenText.Emit(c, YearOfTheDragonScreenText.Bytes(texts));
            c.Label("Shown").Word(0);
            for (int i = 0; i < texts.Length; i++) c.Label($"Words{i}").Bytes(System.Text.Encoding.ASCII.GetBytes(texts[i] + "\0"));
            c.Address = at;
            var labels = c.Labels.ToDictionary(p => p.Key, p => at + 4 * (uint)p.Value);
            var words = c.Encode(labels);
            cpu.Put(at, words); own = labels["Frame"]; Shown.Add(labels["Shown"]);
            at += 4 * (uint)words.Length;
        }
        return own;
    }

    private static readonly List<uint> Shown = [];

    /// <summary>How often a list was built over letters still waiting to be drawn, and what else went wrong, over many pictures.</summary>
    private static (int Broken, int Drawn, uint Size) Run(int seed, uint half, params string[][] programs)
    {
        Shown.Clear();
        var cpu = new ObjectivesCpu(); var random = new Random(seed);
        uint entry = Chain(cpu, programs);
        cpu.SetWord(YearOfTheDragonScreenText.FirstStart, Low); cpu.SetWord(YearOfTheDragonScreenText.SecondStart, Low + half); cpu.SetWord(YearOfTheDragonScreenText.Size, half);
        cpu.SetWord(YearOfTheDragonScreenText.Environment, First); cpu.SetWord(Cursor, Low);
        int broken = 0, drawn = 0;
        List<(uint From, uint To)> next = [], drawing = [];
        (uint From, uint To) list = (Low, Low);
        bool Meets((uint From, uint To) a, (uint From, uint To) b) => a.From < b.To && b.From < a.To;
        cpu.Handlers[YearOfTheDragonFlyIn.DrawCentred] = c =>
        {
            uint from = c.Word(Cursor), to = from + 12 + 20 * (uint)c.Text(c.Regs[4]).Count(ch => ch != ' ');
            // Not over the list being drawn, its letters, or letters already waiting; and inside the half the next picture is built in.
            uint start = c.Word(YearOfTheDragonScreenText.Environment) == First ? Low + half : Low;
            if (Meets((from, to), list) || drawing.Concat(next).Any(t => Meets(t, (from, to))) || from < start || to > start + half) broken++;
            next.Add((from, to)); c.SetWord(Cursor, to); drawn++;
            return 0;
        };
        for (int picture = 0; picture < 400; picture++)
        {
            foreach (uint word in Shown) if (random.Next(12) == 0) cpu.SetWord(word, (uint)random.Next(5));
            uint cursor = cpu.Word(Cursor);
            for (int updates = random.Next(20) == 0 ? 2 : 1; updates > 0; updates--) cpu.Call(entry);
            if (cpu.Word(Cursor) != cursor) broken++;
            // The picture: the other half, up to the end the game's size gives it (sometimes to the very end).
            bool second = cpu.Word(YearOfTheDragonScreenText.Environment) == First;
            uint from = second ? Low + half : Low, room = cpu.Word(YearOfTheDragonScreenText.Size), to = from + (random.Next(3) == 0 ? room : (uint)random.Next((int)room));
            if (room > half || next.Concat(drawing).Any(t => Meets(t, (from, to)))) broken++;
            cpu.SetWord(YearOfTheDragonScreenText.Environment, second ? Second : First); cpu.SetWord(Cursor, to);
            (list, drawing, next) = ((from, to), next, []);
        }
        foreach (uint word in Shown) cpu.SetWord(word, 0);
        for (int i = 0; i < 2; i++) { cpu.Call(entry); cpu.SetWord(YearOfTheDragonScreenText.Environment, cpu.Word(YearOfTheDragonScreenText.Environment) == First ? Second : First); }
        return (broken, drawn, cpu.Word(YearOfTheDragonScreenText.Size));
    }

    internal static void Run(Action<bool, string> check)
    {
        string[] fly = ["Entering Sunny Villa...", "Treasure Found", "400"], line = ["1 of 4 found"], sign = ["Dragonfly egg found"];
        foreach (var (what, programs) in new (string, string[][])[] { ("one line", [line]), ("the fly-in's three", [fly]), ("the fly-in's and a line", [fly, line]), ("three programs", [fly, line, sign]) })
        {
            var runs = Enumerable.Range(1, 5).Select(seed => Run(seed, 112 * 1024, programs)).ToList();
            check(runs.All(r => r.Broken == 0 && r.Drawn > 300), $"{what}: no list is built over letters the chip may still read ({string.Join(", ", runs.Select(r => $"{r.Broken} of {r.Drawn}"))})");
            check(runs.All(r => r.Size == 112 * 1024), $"{what}: without words on the screen the game's lists have their full size again");
        }
        check(YearOfTheDragonScreenText.Bytes("1 of 4 found") == 256 && YearOfTheDragonScreenText.Bytes(new string('0', 30)) == 768, "the bytes the letters take, in steps of 256");
    }
}
