using System.Buffers.Binary;
using System.Text;
using Spyro.Editor.Core.Spyro2;

/// <summary>What people say on a new ground (Spyro2Talk): a test object file with a talker saying made-up lines and a
/// made-up table of their rewrites, the release table's form; and (with the disc) the whole release measured. No line of
/// the game is quoted here or in the table: the release's lines are known by length and hash and read from the disc.</summary>
static class Talk
{
    static int _checks;
    static void Check(bool ok, string what)
    {
        _checks++;
        if (!ok) throw new InvalidOperationException("FAILED: " + what);
    }

    // Made-up lines (our own words) in the form of the game's: a line about a place, a question, a task's thanks.
    const string Wall = "A shiny thing waits up on that old cliff. You will have to learn to @4climb@0 before you can reach it.";
    const string Ask = "Shall I send you to a land with a new talisman in it? &Go there now?&Yes&No";
    const string Thanks = "Well run! You beat my best time by a mile. Here is an orb for your trouble.";
    static readonly byte[][] Scripts = [[6, 0x28, 43, 35, 3, 3], [8, 0x28, 46, 37, 5, 6, 255, 255], [8, 0x28, 16, 2, 113, 35, 10, 10]];
    static byte[] Bytes(string text) => Encoding.Latin1.GetBytes(text);
    static ulong Hash(string text) => Spyro2Talk.Hash(Bytes(text));

    /// <summary>The made-up lines' rewrites, as the release table writes them: the place line in our words, keeping its own
    /// last words from the disc; the thanks keeping its first words and borrowing a piece of the speaker's other line.</summary>
    static readonly int Climb = Wall.IndexOf("@4climb@0", StringComparison.Ordinal), Keep = Wall.IndexOf("You will", StringComparison.Ordinal);
    static readonly IReadOnlyList<Spyro2TalkRewrite> MadeUp =
    [
        new(0, Wall.Length, Hash(Wall), Spyro2Talk.Place, ["Something shiny lies out of reach. ", new(null, Keep, Climb - Keep), "@4climb@0 first."]),
        new(0, Thanks.Length, Hash(Thanks), "summerforest.orb1", [new(null, 0, 10), "Next time, ", new(null, Climb, 9, Wall.Length, Hash(Wall)), " with me!"]),
    ];
    const string WallSays = "Something shiny lies out of reach. You will have to learn to @4climb@0 first.";
    const string ThanksSays = "Well run! Next time, @4climb@0 with me!";

    /// <summary>A Spyro 2 object file (sub-file 3) with one talker (Elora: three lines) and a prop.</summary>
    static byte[] Logic()
    {
        var own = new List<byte>();
        void W(int v) => own.AddRange(BitConverter.GetBytes(v));
        void Align() { while (own.Count % 4 != 0) own.Add(0); }
        const int blocks8 = 0x2C + 8 * 8, records = 2, block8 = 8 + records * 0x58, block9 = blocks8 + block8;
        int ownStart = block9 + 8;
        // Settings: a header word, the name's pointer, three lines' pointers; then the strings.
        W(0x12345678); for (int i = 0; i < 4; i++) W(0);
        int nameAt = ownStart + own.Count; own.AddRange(Encoding.ASCII.GetBytes("Elora\0")); Align();
        List<int> lineAt = [];
        string[] texts = [Wall, Ask, Thanks];
        for (int i = 0; i < 3; i++) { lineAt.Add(ownStart + own.Count); own.AddRange(Scripts[i]); own.AddRange(Encoding.ASCII.GetBytes(texts[i])); own.Add(0); Align(); }
        int[] pointers = [nameAt, .. lineAt];
        for (int i = 0; i < 4; i++) BinaryPrimitives.WriteInt32LittleEndian(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(own)[(4 + 4 * i)..], pointers[i]);
        var file = new List<byte>(new byte[0x2C]);
        for (int k = 0; k < 8; k++) { file.AddRange(BitConverter.GetBytes(8)); file.AddRange(BitConverter.GetBytes(0)); }
        file.AddRange(BitConverter.GetBytes(block8)); file.AddRange(BitConverter.GetBytes(records));
        byte[] talker = new byte[0x58], prop = new byte[0x58];
        BinaryPrimitives.WriteInt32LittleEndian(talker, ownStart); BinaryPrimitives.WriteUInt16LittleEndian(talker.AsSpan(0x36), 365);
        file.AddRange(talker); file.AddRange(prop);
        file.AddRange(BitConverter.GetBytes(8 + own.Count)); file.AddRange(BitConverter.GetBytes(0)); file.AddRange(own);
        file.AddRange(BitConverter.GetBytes(8)); file.AddRange(BitConverter.GetBytes(0));
        int[] fixups = [blocks8 + 8, .. Enumerable.Range(0, 4).Select(i => ownStart + 4 + 4 * i)];
        file.AddRange(BitConverter.GetBytes(fixups.Length)); foreach (int f in fixups) file.AddRange(BitConverter.GetBytes(f));
        file.AddRange(BitConverter.GetBytes(0));
        while (file.Count % 2048 != 0) file.Add(0);
        return [.. file];
    }

    public static int Run()
    {
        byte[] logic = Logic();
        var lines = Spyro2Talk.Lines(0, logic, "Summer Forest");
        Check(lines.Count == 3 && lines.All(l => l.Speaker == "Elora" && l.Voiced && l.Objects.SequenceEqual([0])), "the talker's three lines are read with their speaker");
        Check(lines[0].Text == Wall && lines[0].Script == 6 && lines[0].Room == Wall.Length && lines[1].Text == Ask && lines[2].Text == Thanks, "each line's script and words");
        // A line is known by its length and the hash of its bytes (64-bit FNV-1a), whole: never by its words.
        Check(Spyro2Talk.Hash([]) == 0xCBF29CE484222325 && Spyro2Talk.Hash("a"u8) == 0xAF63DC4C8601EC8C && Spyro2Talk.Hash("foobar"u8) == 0x85944171F73967E8,
            "the hash is 64-bit FNV-1a (its published values)");
        Check(Spyro2Talk.RewriteOf(0, Wall, MadeUp) is { IsPlace: true } && Spyro2Talk.RewriteOf(0, Wall + " ", MadeUp) is null && Spyro2Talk.RewriteOf(0, Wall[..40], MadeUp) is null
            && Spyro2Talk.RewriteOf(0, Wall.Replace("cliff", "Cliff"), MadeUp) is null && Spyro2Talk.RewriteOf(1, Wall, MadeUp) is null,
            "a line is recognised whole (not one byte more or less or other, not in another level)");
        // Nothing placed: the line that points at the old cliff says other words; the question and the task's thanks stay.
        var (none, n0) = Spyro2Talk.ApplyToLogic(0, "Summer Forest", logic, new HashSet<string>(), MadeUp);
        Check(n0 == 1 && MadeUp[0].Words(Wall) == WallSays, "a new ground with no reward placed: the cliff's line alone, its kept words read from the line itself");
        int at = lines[0].At, old = 6 + Wall.Length + 1;
        byte[] said = [4, 35, 3, 3, .. Encoding.ASCII.GetBytes(WallSays), 0];
        Check(none.AsSpan(at, said.Length).SequenceEqual(said) && none.AsSpan(at + said.Length, old - said.Length).IndexOfAnyExcept((byte)0) < 0,
            "its new words in its own bytes: the script without the recorded speech (count 6 -> 4), the words, zeros to the old end");
        Check(none.Length == logic.Length && Diff(logic, none).All(i => i >= at && i < at + old), "nothing else in the file changes");
        Check(Spyro2Talk.Lines(0, none, "Summer Forest") is { Count: 3 } again && again[0].Text == WallSays && !again[0].Voiced && again[1].Text == Ask && again[2].Text == Thanks,
            "read back: the new words, without a voice; the others as they were");
        // The task's reward placed on the new ground: the giver's thanks say other words too (no orb handed over twice), with a
        // piece of the speaker's other line read from the file as it was.
        var (placed, n1) = Spyro2Talk.ApplyToLogic(0, "Summer Forest", logic, new HashSet<string> { "summerforest.orb1" }, MadeUp);
        Check(n1 == 2 && Spyro2Talk.Lines(0, placed, "Summer Forest")[2].Text == ThanksSays && !ThanksSays.Contains("orb"), "the placed orb's task: its thanks without the orb, a piece borrowed from the other line");
        byte[] script = placed.AsSpan(lines[2].At, 6).ToArray();
        Check(script.AsSpan(0, 4).SequenceEqual(new byte[] { 4, 35, 10, 10 }), "its script keeps the rest, the speech and the award left out (the orb lies on the ground)");
        // Who hands over what, and a line that keeps its words: the award alone is taken out, the voice stays.
        var forest = Spyro2Levels.All[0];
        byte[] thanks = logic.AsSpan(lines[2].At, lines[2].Script).ToArray();
        Check(Spyro2Talk.Gives(thanks) == 0 && Spyro2Talk.GivenId(forest, thanks) == "summerforest.orb1" && Spyro2Talk.Gives(logic.AsSpan(lines[0].At, lines[0].Script)) is null
            && Spyro2Talk.Gives([5, 40, 9, 1, 0xD8]) == -1 && Spyro2Talk.Gives([5, 40, 9, 1, 40]) is null && Spyro2Talk.Gives([4, 40, 9, 2]) is null, "what a line hands over is read from its script");
        // (One line of the release sets a flag before it gives: found, and taken out from behind the flag.)
        Check(Spyro2Talk.Gives([7, 0x28, 16, 0x27, 3, 4, 113]) == 2 && Spyro2Talk.Gives([8, 0x28, 16, 0x23, 4, 113, 0x26, 0x26]) is null, "a giving behind a flag is seen, and another command's own bytes are never taken for one");
        byte[] flagged = [.. logic];
        new byte[] { 8, 0x28, 16, 0x27, 3, 2, 113, 0x26 }.CopyTo(flagged, lines[2].At);
        var (unflagged, n3) = Spyro2Talk.ApplyToLogic(0, "Summer Forest", flagged, new HashSet<string> { "summerforest.orb1" }, []);
        Check(n3 == 1 && Spyro2Talk.Givers(forest, flagged).Count == 1 && Spyro2Talk.Givers(forest, unflagged).Count == 0 && unflagged.AsSpan(lines[2].At, 6).SequenceEqual(new byte[] { 6, 0x28, 16, 0x27, 3, 0x26 }),
            "the flag and the voice stay, only the giving goes");
        Check(Spyro2Talk.Givers(forest, logic) is { Count: 1 } givers && givers[0].SetEquals(["summerforest.orb1"]), "the talker hands over the level's first orb");
        Check(Spyro2Talk.Givers(forest, placed).Count == 0, "with the orb laid out nobody hands it over");
        var (kept, n2) = Spyro2Talk.ApplyToLogic(0, "Summer Forest", logic, new HashSet<string> { "summerforest.orb1" }, []);
        Check(n2 == 1 && Spyro2Talk.Lines(0, kept, "Summer Forest")[2] is { Voiced: true } said2 && said2.Text == Thanks && said2.Script == lines[2].Script - 2 && Spyro2Talk.Givers(forest, kept).Count == 0,
            "a line whose words stay keeps its voice and gives nothing");
        Check(Throws(() => MadeUp[1].Words(Thanks)) && Throws(() => MadeUp[0].Words(Wall[..60])), "a kept piece whose line is missing or too short is refused, never guessed");
        // Another level, or a level the table doesn't name: the same array; the release table knows none of the made-up lines.
        // Somebody hands the placed orb over for a new objective: words that send nobody looking for it, where the table has some.
        var orb1 = new HashSet<string> { "summerforest.orb1" };
        IReadOnlyList<Spyro2TalkRewrite> other = [MadeUp[0], MadeUp[1] with { Asked = [new(null, 0, 9), " See you!"] }];
        Check(Spyro2Talk.Lines(0, Spyro2Talk.ApplyToLogic(0, "Summer Forest", logic, orb1, other, asked: orb1).Logic, "Summer Forest")[2].Text == "Well run! See you!"
            && Spyro2Talk.Lines(0, Spyro2Talk.ApplyToLogic(0, "Summer Forest", logic, orb1, other).Logic, "Summer Forest")[2].Text == ThanksSays
            && Spyro2Talk.Lines(0, Spyro2Talk.ApplyToLogic(0, "Summer Forest", logic, orb1, MadeUp, asked: orb1).Logic, "Summer Forest")[2].Text == ThanksSays, "an orb somebody hands over: the words for that, only then, and only where there are some");
        // A task that is no more shows no difficulty; a line about a place keeps what it has.
        byte[] stars = [.. logic];
        new byte[] { 8, 0x28, 16, 2, 113, 0x2D, 4, 0x26 }.CopyTo(stars, lines[2].At); new byte[] { 6, 0x28, 43, 0x2D, 3, 0x26 }.CopyTo(stars, lines[0].At);
        var (plain, n4) = Spyro2Talk.ApplyToLogic(0, "Summer Forest", stars, orb1, MadeUp);
        Check(n4 == 2 && plain.AsSpan(lines[2].At, 2).SequenceEqual(new byte[] { 2, 0x26 }) && plain.AsSpan(lines[0].At, 4).SequenceEqual(new byte[] { 4, 0x2D, 3, 0x26 }), "the stars of a task that is no more go with it");
        Check(Spyro2Talk.DifficultyAt([5, 0x28, 0x2D, 0x27, 1]) == -1 && Spyro2Talk.DifficultyAt([5, 0x28, 6, 0x2D, 2]) == 3, "a speech's number is never taken for stars");
        Check(ReferenceEquals(Spyro2Talk.ApplyToLogic(7, "Ocean Speedway", logic, new HashSet<string>(), MadeUp).Logic, logic), "a level whose lines stay (a speedway): the same bytes");
        Check(Spyro2Talk.RewriteOf(0, Ask, MadeUp) is null && ReferenceEquals(Spyro2Talk.ApplyToLogic(0, "Summer Forest", logic, new HashSet<string> { "summerforest.talisman" }).Logic, logic),
            "the question stays; the release table changes none of the made-up lines, and nobody hands over what is laid out");
        // The release table: each reason a place or a reward the all-new game places; our own words the game's font draws;
        // each line named once; kept pieces inside their lines; the new words lines, not fragments.
        var table = Spyro2Talk.Table;
        Check(table.Count == 165 && table.All(r => r.Level is >= 0 and < 29 && r.Length is > 0 and < 400 && r.Pieces.Count > 0), "165 lines, each of a level, with its length and new words");
        Check(table.All(r => r.IsPlace || Spyro2Rewards.CanPlace(r.Why)), "every line's reason is a place or a placeable reward");
        Check(table.All(r => r.OwnWords.All(c => char.IsAsciiLetterOrDigit(c) || " !',-./:?%@&[^<>{}".Contains(c))), "our words use only the characters the game's lines use");
        Check(table.All(r => r.Pieces.Concat(r.Asked ?? []).All(p => p.Words is { Length: > 0 } || p.Length > 0 && p.Start >= 0 && p.Start + p.Length <= (p.LineLength > 0 ? p.LineLength : r.Length))),
            "each kept piece lies inside its line");
        Check(table.All(r => r.Asked is null || r.Why.Contains(".orb")), "only an orb is handed over for a new objective");
        foreach (var words in new Func<Spyro2TalkRewrite, IReadOnlyList<Spyro2TalkPiece>>[] { r => r.Pieces, r => r.Asked ?? r.Pieces })
        {
            Check(table.All(r => words(r).Sum(p => p.Words?.Length ?? p.Length) is >= 8 and <= 300), "the new words are lines, not fragments");
            Check(table.All(r => words(r).Sum(p => p.Words?.Length ?? p.Length) <= r.Length + 2), "the new words fit the line's room (the speech's two bytes freed at most)");
        }
        Check(table.GroupBy(r => (r.Level, r.Length, r.Hash)).All(g => g.Count() == 1), "no line is named twice");
        return _checks;
    }

    static bool Throws(Action a) { try { a(); return false; } catch (InvalidDataException) { return true; } }
    static IEnumerable<int> Diff(byte[] a, byte[] b) => Enumerable.Range(0, a.Length).Where(i => a[i] != b[i]);

    /// <summary>Lab (--talk SPYRO2.bin [out.tsv]): every line of the release read and classed (kept / place / task), each
    /// table entry matched, every new line fitting its room and keeping its question's answers, an orb's thanks naming the
    /// orb the line hands out. The TSV (made on the user's own disc) shows each line and its new words.</summary>
    public static void Lab(string discPath, string? tsv)
    {
        var disc = new Spyro2Disc(discPath);
        var rows = new List<string> { "level\tname\tline\tspeaker\tobjects\tclass\twhy\troom\tnew\ttext\tnew words" };
        int total = 0, place = 0, task = 0, problems = 0;
        HashSet<Spyro2TalkRewrite> used = [];
        foreach (var level in Spyro2Levels.Read(disc))
        {
            byte[] entry = disc.WadEntry(level.DataEntry);
            var subs = Spyro2LevelData.Subfile(entry, level.Name);
            byte[] logic = entry.AsSpan(subs[3].Offset, subs[3].Size).ToArray();
            var lines = Spyro2Talk.Lines(level.Index, logic, level.Name);
            for (int k = 0; k < lines.Count; k++)
            {
                var l = lines[k];
                total++;
                var r = Spyro2Talk.RewriteOf(level.Index, l.Text);
                string cls = r is null ? "kept" : r.IsPlace ? "place" : "task";
                string? words = null;
                if (r is not null)
                {
                    used.Add(r);
                    if (r.IsPlace) place++; else task++;
                    words = r.Words(l.Text, lines.Select(o => o.Text));
                    int room = l.Script + l.Room + 1, need = Spyro2Talk.Said(logic.AsSpan(l.At, l.Script), words).Length;
                    if (need > room) { problems++; Console.WriteLine($"TOO LONG {level.Name}: line {k} ({need} of {room})"); }
                    static int Questions(string t) => t.Split('&').Skip(1).Count(p => !p.StartsWith('['));
                    if (Questions(l.Text) != Questions(words)) { problems++; Console.WriteLine($"QUESTION {level.Name}: line {k}"); }
                    byte[] script = logic.AsSpan(l.At + 1, l.Script - 1).ToArray();
                    byte first = script.Length >= 2 && script[0] == Spyro2Talk.SpeechCommand ? (script.Length > 2 ? script[2] : (byte)0) : script.Length > 0 ? script[0] : (byte)0;
                    if (first is >= 2 and <= 9 && !r.IsPlace && r.Why.Contains(".orb") && Spyro2Rewards.OrbBits.TryGetValue(r.Why, out int bit) && bit != first - 2)
                    { problems++; Console.WriteLine($"ORB {level.Name}: line {k} hands out orb {first - 2}, not {r.Why}'s {bit}"); }
                }
                rows.Add($"{level.Index}\t{level.Name}\t{k}\t{l.Speaker}\t{string.Join(",", l.Objects)}\t{cls}\t{r?.Why ?? ""}\t{l.Room}\t{words?.Length.ToString() ?? ""}\t{l.Text}\t{words ?? ""}");
            }
        }
        foreach (var r in Spyro2Talk.Table.Where(r => !used.Contains(r))) { problems++; Console.WriteLine($"NO LINE {r.Level}: {r.Length} bytes, hash {r.Hash:X16}"); }
        if (tsv is not null) File.WriteAllLines(tsv, rows);
        Console.WriteLine($"TALK lines {total}, said in other words on a new ground: {place} pointing at places, {task} about tasks whose rewards are placed; problems {problems}");
    }
}
