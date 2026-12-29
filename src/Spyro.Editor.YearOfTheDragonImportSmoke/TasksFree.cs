using System.Buffers.Binary;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>The new objectives of Year of the Dragon's levels made anew, without a disc: their words, their program run frame by frame
/// against a few made-up objects (asking, animals found, creatures beaten, a friend looked up, a life lost in between, the egg won),
/// and their people and animals added to an object file.</summary>
static class TasksFree
{
    private static int _checks;
    private static void Check(bool ok, string what)
    {
        if (!ok) throw new InvalidOperationException("New objectives: " + what);
        _checks++;
    }

    // Where the game keeps things (USA Rev 1), as the program knows them.
    private const uint Mode = 0x8006E424, Objects = 0x8006C630, LevelIndex = 0x8006C66C, SubArea = 0x8006C6A8, LoadPhase = 0x8006C5F8, TasksDone = 0x8006C894, VisitEggs = 0x8006C70C,
        SavedEggs = 0x800703E0, Spyro = 0x80070408, ModelTable = 0x8006EF0C, Wants = 0x80037BE0, Start = 0x80051308, SetAnimation = 0x80034FA4, DrawCentred = 0x80020300, PlaySound = 0x8003BB74;
    private const uint ObjectsAt = 0x80180000, OwnAt = 0x80190000, CodeAt = 0x80120000, OwnFrame = 0x80100000;
    private const int Level = 3, Leo = 0, Doug = 1, Kiki = 2, Tobi = 3, Frogs = 4, Beasts = 7, Count = 10;

    public static int Run()
    {
        Words();
        Play();
        AtRest();
        File();
        Talk();
        ScreenTextFree.Run(Check);
        Console.WriteLine($"YOTD_TASKS_FREE_OK checks={_checks}");
        return 0;
    }

    private static void Words()
    {
        foreach (var kind in Enum.GetValues<Spyro2TaskKind>())
            for (int w = 0; w < Spyro2TaskWords.Wordings; w++)
            {
                var lines = YearOfTheDragonTasks.Lines(kind, 9, w, "baskets and vases", "Mayor Leo");
                Check(lines.Count == YearOfTheDragonTaskProgram.Heads(0).Length, $"{kind} {w}: a line for every head");
                Check(lines.All(l => l.Length is > 0 and <= Spyro2TaskWords.MostLetters + 10), $"{kind} {w}: every line fits the talk's box");
                Check(lines.Concat(YearOfTheDragonTasks.FriendLines(w, "Leo")).All(l => !l.Contains("orb")), $"{kind} {w}: no orbs in this game");
                Check(lines[2].Contains("egg"), $"{kind} {w}: the thanks name the egg");
            }
        Check(YearOfTheDragonTasks.Egg("I'll give you an orb!") == "I'll give you a dragon egg!" && YearOfTheDragonTasks.Egg("Take this orb") == "Take this egg", "the reward's words");
        Check(YearOfTheDragonTaskProgram.Heads(0)[2].SequenceEqual(new byte[] { 6, 2, 0x84, 35, 4, 4 }) && YearOfTheDragonTaskProgram.Heads(3)[2][1] == 5, "the thanks' head names the egg as the game does");
        Check(YearOfTheDragonTaskProgram.Heads(null).Length == 2, "a friend has two lines");
        Check(YearOfTheDragonTaskProgram.Heads(0, 1)[2].SequenceEqual(new byte[] { 8, 2, 0x84, 44, 1, 35, 4, 4 }) && YearOfTheDragonLevels.All.Where(l => YearOfTheDragonTasks.HatchSide(l) != null).Select(l => l.Index).SequenceEqual(new[] { 24 }),
            "Bentley's arm is not in front of the egg");
        // Where Sheila, Sgt. Byrd or Bentley plays, nobody is called Spyro.
        var all = Enum.GetValues<Spyro2TaskKind>().SelectMany(k => Enumerable.Range(0, Spyro2TaskWords.Wordings).SelectMany(w => YearOfTheDragonTasks.Lines(k, 9, w, "baskets", "Billy").Concat(YearOfTheDragonTasks.FriendLines(w, "Billy")))).ToList();
        var toFriend = YearOfTheDragonTasks.ToFriend(all);
        Check(all.Any(l => l.Contains("Spyro")) && toFriend.All(l => !l.Contains("Spyro") && !l.Contains("dragon who")) && toFriend.All(l => l[^1] is '.' or '!' or '?'), "the friends are not called Spyro");
        Check(YearOfTheDragonLevels.All.Where(YearOfTheDragonTasks.Offered).Select(l => l.Index).SequenceEqual(new[] { 1, 2, 3, 4, 6, 10, 11, 12, 13, 15, 19, 20, 21, 22, 24, 28, 29, 30, 31 }), "the sixteen levels on foot and three of the friends' ask for something new");
    }

    private static void Play()
    {
        List<Spyro2TaskProgram.Person> people =
        [
            new(Leo, 900, 0x0F9, 0, 3, 2, Spyro2TaskProgram.Count.Touched, 3, 0, [Frogs, Frogs + 1, Frogs + 2], 901, 0x0F1, "0 of 3 found", 0, "Go back to Mayor Leo"),
            new(Doug, 902, 0x13D, 0, 1, 0, Spyro2TaskProgram.Count.Gone, 2, 0, [Beasts, Beasts + 1, Beasts + 2], 0, 0, "0 of 2 creatures", 0, "Go back to Doug"),
            new(Kiki, 903, 0x131, 0, 1, 1, Spyro2TaskProgram.Count.Spoken, 1, 0, [], 0, 0, "Find Tobi", -1, "Go back to Kiki"),
            new(Tobi, 904, 0x014, 0, 1, null, Spyro2TaskProgram.Count.Spoken, 1, Kiki, [], 0, 0, "", -1, ""),
        ];
        var (words, entry) = YearOfTheDragonTaskProgram.Build(people, Level, CodeAt, OwnFrame);
        var cpu = new ObjectivesCpu();
        cpu.Put(CodeAt, words);
        int talker = -1, before = 0;
        cpu.Handlers[Wants] = c => talker >= 0 && c.Regs[4] == Rec(talker) ? 1u : 0u;
        cpu.Handlers[Start] = c => { c.SetWord(Mode, 1); return 0; };
        cpu.Handlers[OwnFrame] = _ => { before++; return 0; };
        cpu.Stubs[SetAnimation] = null; cpu.Stubs[DrawCentred] = null; cpu.Stubs[PlaySound] = null;
        foreach (int cls in new[] { 0x0F9, 0x0F1, 0x13D, 0x131, 0x014, 1 }) cpu.SetWord(ModelTable + 4 * (uint)cls, 0x80110000 + 16 * (uint)cls);

        cpu.SetWord(LevelIndex, Level); cpu.SetWord(LoadPhase, uint.MaxValue); Setup();
        cpu.SetWord(LoadPhase, 3); Frames(2); Check(before == 2 && !Enumerable.Range(0, Beasts).Any(There), "while the level loads only the level's own work is done");
        cpu.SetWord(LoadPhase, uint.MaxValue); cpu.SetWord(SubArea, 1); Frames(2); Check(!Enumerable.Range(0, Beasts).Any(There), "nor in a sub-area");
        Check(Enumerable.Range(0, Beasts).All(i => Class(i) == YearOfTheDragonForeign.InertClass), "until they are shown they have a class the game looks up no model for");
        cpu.SetWord(SubArea, 0); Frames(3); Sound("arrived");
        Check(before == 7, "the level's own per-frame work runs once a frame");
        Check(Enumerable.Range(0, Beasts).All(There), "the people and the animals are there");
        Check(Class(Leo) == 900 && Class(Frogs) == 901 && cpu.Word(ModelTable + 4 * 900) == cpu.Word(ModelTable + 4 * 0x0F9), "each has a free class with the model of the one they look like");
        Check(cpu.Calls.Any(c => c.At == SetAnimation && c.A0 == Rec(Leo)) && cpu.Word(TasksDone) == 0, "they stand as their kind does, and nothing is done yet");

        // Mayor Leo's frogs: two found, a life lost, the third, a life lost before the thanks.
        Check(SpeaksUp(Leo) == 1 && Line(Leo) == 0, "he speaks up by himself, with his first line");
        Talk(Leo); Find(Frogs); Find(Frogs + 1);
        Check(!There(Frogs) && !There(Frogs + 1) && There(Frogs + 2) && cpu.Word(TasksDone) == 0, "two frogs are found, the third is still out");
        Check(Said() == "2 of 3 found", $"the message says how many ({Said()})");
        Setup(); Frames(3); Sound("after a lost life");
        Check(!There(Frogs) && !There(Frogs + 1) && There(Frogs + 2), "the frogs found stay found after a lost life");
        Check(SpeaksUp(Leo) == 0 && Line(Leo) == 1, "he does not ask all over again, but reminds");
        Find(Frogs + 2);
        Check(cpu.Word(TasksDone) == 4 && SpeaksUp(Leo) == 1, "all three found: the egg's bit stands among the finished tasks, and he speaks up by himself");
        Check(Said() == "Go back to Mayor Leo", $"the message says whom to go back to ({Said()})");
        cpu.SetWord(TasksDone, 0); Frames(2); Check(cpu.Word(TasksDone) == 4, "what is done stays done, whatever the level does to its tasks");
        Setup(); cpu.SetWord(TasksDone, 0); Frames(3); Sound("done, then a lost life");
        Check(!Enumerable.Range(Frogs, 3).Any(There) && cpu.Word(TasksDone) == 4, "also after a lost life, and no frog comes back");
        cpu.SetByte(VisitEggs, 4); Setup(); cpu.SetWord(TasksDone, 0); Frames(3);
        Check(Line(Leo) == 3 && SpeaksUp(Leo) == 0 && cpu.Word(TasksDone) == 0, "with the egg won he only says his last line, and nothing is waiting to be thanked for");

        // Doug's creatures count from the first one beaten, but he asks first.
        cpu.SetByte(Rec(Beasts) + 0x48, 0xFD); Frames(2);
        Check((cpu.Word(TasksDone) & 1) == 0, "one of two beaten");
        cpu.SetByte(Rec(Beasts + 1) + 0x48, 0xFD); Frames(2);
        Check((cpu.Word(TasksDone) & 1) == 0, "beaten before he asked: he asks first");
        Talk(Doug); Frames(2);
        Check((cpu.Word(TasksDone) & 1) == 1, "then the next talk is the thanks");

        // Nothing hurts whoever plays while somebody talks or an egg hatches; in play the game's own time runs down.
        const uint safe = 0x8007068C;
        foreach (var (mode, held) in new[] { (1u, true), (15u, true), (0u, false), (4u, false) })
        {
            cpu.SetWord(safe, 3); cpu.SetWord(Mode, mode); Frames(1);
            Check(cpu.Word(safe) == (held ? 90u : 3u), $"what is happening {mode}: {(held ? "nothing hurts Spyro" : "the game's own time after a hit")}");
        }
        cpu.SetWord(Mode, 0); Frames(2);

        // Kiki's friend.
        Talk(Kiki); Check((cpu.Word(TasksDone) & 2) == 0, "nobody looked up yet");
        Talk(Tobi); Frames(2); Check((cpu.Word(TasksDone) & 2) == 2, "Tobi is looked up");

        // Another visit, with Mayor Leo's egg saved.
        cpu.SetByte(SavedEggs + Level, 4); Visit(); Frames(3); Sound("the next visit");
        Check(!Enumerable.Range(Frogs, 3).Any(There), "with the egg won no frog is lost any more");
        Check(Line(Leo) == 3 && There(Leo), "he only says his last line");

        // Without its model an animal is not there, instead of a game that stops.
        cpu.SetWord(ModelTable + 4 * 0x0F1, 0); cpu.SetByte(SavedEggs + Level, 0); Visit(); Frames(3);
        Check(!Enumerable.Range(Frogs, 3).Any(There) && There(Leo), "without its model an animal is not there");
        // A creature the game leaves out on this difficulty (gone when the level comes in) is not beaten; one it had there is.
        Visit(); cpu.SetByte(Rec(Beasts) + 0x53, 4); cpu.SetByte(Rec(Beasts) + 0x48, 0xFD); cpu.SetByte(Rec(Beasts + 2) + 0x53, 6); Frames(3); Talk(Doug);
        cpu.SetByte(Rec(Beasts + 1) + 0x48, 0xFD); Frames(2);
        Check(Said() == "1 of 2 creatures" && (cpu.Word(TasksDone) & 1) == 0, $"a creature the game left out is not beaten ({Said()})");
        cpu.SetByte(Rec(Beasts + 2) + 0x48, 0xFD); Frames(2);
        Check((cpu.Word(TasksDone) & 1) == 1, "one that was there on this difficulty counts");
        // While a level loads the address may still name something else.
        Visit(); cpu.SetWord(OwnAt + YearOfTheDragonTaskProgram.MagicAt, 0); Frames(2);
        Check(!Enumerable.Range(0, Beasts).Any(There), "nothing is touched in another level");

        static uint Rec(int i) => ObjectsAt + (uint)i * 0x58;
        void Put16(uint at, int v) { cpu.SetByte(at, (byte)v); cpu.SetByte(at + 1, (byte)(v >> 8)); }
        void Place(uint at, int x, int y, int z) { cpu.SetWord(at, (uint)(x * 16)); cpu.SetWord(at + 4, (uint)(y * 16)); cpu.SetWord(at + 8, (uint)(z * 16)); }
        void Frames(int n) { for (int i = 0; i < n; i++) cpu.Call(entry); }
        int Class(int i) => cpu.Byte(Rec(i) + 0x36) | cpu.Byte(Rec(i) + 0x37) << 8;
        bool There(int i) => cpu.Byte(Rec(i) + 0x48) != YearOfTheDragonTaskProgram.Gone;
        string Said() { int i = cpu.Calls.FindLastIndex(c => c.At == DrawCentred); return i < 0 ? "" : cpu.CallTexts[i]; }
        int Line(int who) => cpu.Byte(OwnAt + (uint)who * 0x200 + 2);
        int SpeaksUp(int who) => cpu.Byte(OwnAt + (uint)who * 0x200 + 5);
        void Find(int frog) { Place(Spyro, 1000 * (frog + 1) + 40, 30, 520); Frames(2); Place(Spyro, 0, 9000, 500); Frames(1); }
        void Talk(int who)
        {
            talker = who; Frames(1); talker = -1;
            Check(cpu.Word(Mode) == 1, $"person {who} talks");
            Frames(2); cpu.SetWord(Mode, 0); Frames(2);
        }
        // Nobody is ever there without a model: drawing one like that stops the game.
        void Sound(string when) => Check(Enumerable.Range(0, Beasts).All(i => !There(i) || cpu.Word(ModelTable + 4 * (uint)Class(i)) != 0), $"{when}: somebody is there without a model");
        // The level's code comes from the disc again.
        void Visit() { cpu.SetWord(TasksDone, 0); cpu.SetWord(VisitEggs, 0); cpu.Put(CodeAt, words); Setup(); }
        // The level's objects as the game sets them up when Spyro comes in, and again each time he loses a life.
        void Setup()
        {
            cpu.SetWord(Objects, ObjectsAt); cpu.SetWord(ObjectsAt - 4, Count);
            for (int i = 0; i < Count; i++)
            {
                bool beast = i >= Beasts;
                cpu.Put(Rec(i), new byte[0x58]);
                cpu.SetWord(Rec(i), OwnAt + (uint)i * 0x200);
                Place(Rec(i) + 0x0C, 1000 * (i + 1), 0, 500);
                Put16(Rec(i) + 0x36, beast ? 0x0FD : YearOfTheDragonForeign.InertClass);
                cpu.SetByte(Rec(i) + 0x53, 7);
                cpu.SetByte(Rec(i) + 0x48, (byte)(beast ? 0 : YearOfTheDragonTaskProgram.Gone));
            }
            foreach (var p in people)
                cpu.Put(OwnAt + (uint)p.Object * 0x200, YearOfTheDragonTaskProgram.Settings(new byte[0x10], p.Orb, "Somebody"u8.ToArray(), [.. YearOfTheDragonTaskProgram.Heads(p.Orb).Select(_ => "Hello.")]).Data);
            Place(Spyro, 0, 9000, 500);
        }
    }

    /// <summary>What a new objective puts into a level's file is not there yet for the game: put away, and of a class it looks up no model
    /// for (its table of models still names the last level's: an object of a listed class stopped the game as the level opened).</summary>
    private static void AtRest()
    {
        byte[] template = new byte[YotdAreaObject.RecordBytes]; template[0x36] = 0xF9; template[0x3C] = 4; template[0x53] = 2;
        byte[] r = YearOfTheDragonTasks.Placed(template, new(100, -200, 50), 64);
        Check(BinaryPrimitives.ReadUInt16LittleEndian(r.AsSpan(0x36)) == YearOfTheDragonForeign.InertClass && r[0x48] == YearOfTheDragonTaskProgram.Gone && r[0x3B] == 127 && r[0x46] == 64 && (r[0x53] & 7) == 7
            && BinaryPrimitives.ReadInt32LittleEndian(r.AsSpan(0x10)) == -3200 && template[0x36] == 0xF9, "people and animals of an objective lie in the file put away, in a class without a model");
    }

    /// <summary>Lines about what the old ground had: other words in the line's own bytes, and no recording of the old ones.</summary>
    private static void Talk()
    {
        const string old = "Nobody gets past the old mill unless it turns, my friend.", other = "Seven soup spoons are missing again.";
        byte[] logic = WriteFree.Logic(new(1000, 1000, 500), 0, [(0x0FD, new(1100, 1000, 500), 255, true)]);
        var (data, inner) = YearOfTheDragonTaskProgram.Settings(new byte[0x10], 0, "Feng"u8.ToArray(), [old, other, other, other]);
        data[0] = 4;
        byte[] record = new byte[YotdAreaObject.RecordBytes]; record[0x36] = 0x0B;
        logic = YearOfTheDragonTasks.Append(logic, [(record, data, inner)], "Test");
        const uint end = 0x800743B0 + 0x2F00, at = 0x2400;
        byte[] overlay = new byte[0x3000];
        void Word(int where, uint value) => BinaryPrimitives.WriteUInt32LittleEndian(overlay.AsSpan(where), value);
        Word(4, end); Word(0x0C, 0x800743B0 + at);
        (byte Speaker, byte Line)[] recordings = [(3, 0), (4, 0), (4, 1), (5, 0)];
        for (int i = 0; i < recordings.Length; i++) Word((int)at + 12 * i, (uint)(recordings[i].Speaker | recordings[i].Line << 8 | 0x7770000) ^ end);
        Word((int)at + 12 * recordings.Length, 0xFF ^ end);
        Check(YearOfTheDragonTalk.Recordings(overlay).Select(r => (r.Speaker, r.Line)).SequenceEqual(recordings), "a level's recordings are read");
        byte[] bytes = System.Text.Encoding.Latin1.GetBytes(old);
        YotdTalkRewrite rewrite = new(13, bytes.Length, Spyro2Talk.Hash(bytes), 0, 12, "lost in here", 45);
        var (words, code, changed) = YearOfTheDragonTalk.Apply(13, "Test", logic, overlay, new HashSet<int> { 0 }, [rewrite]);
        string Said(byte[] file, int number) { var l = YearOfTheDragonTalk.Lines(file, "Test").Single(x => x.Number == number); return System.Text.Encoding.Latin1.GetString(file, l.At + l.Head, l.Room); }
        Check(changed == 1 && Said(words, 0) == "Nobody gets lost in here, my friend." && Said(words, 1) == other && words.Length == logic.Length, $"a line about the old ground says something else ({Said(words, 0)})");
        Check(YearOfTheDragonTalk.Recordings(code).Select(r => (r.Speaker, r.Line)).SequenceEqual(new (byte, byte)[] { (3, 0), (YearOfTheDragonTalk.Muted, 0), (4, 1), (5, 0) }), "and only its recording is not played any more");
        Check(ReferenceEquals(YearOfTheDragonTalk.Apply(13, "Test", logic, overlay, new HashSet<int> { 1 }, [rewrite]).Logic, logic), "a task that still works keeps its words");
        Check(ReferenceEquals(YearOfTheDragonTalk.Apply(12, "Test", logic, overlay, new HashSet<int> { 0 }, [rewrite]).Logic, logic), "and so does another level");
        bool refused = false;
        try { YearOfTheDragonTalk.Apply(13, "Test", logic, overlay, new HashSet<int> { 0 }, [rewrite with { Words = new string('a', 60) }]); } catch (InvalidDataException) { refused = true; }
        Check(refused, "words with no room are refused");
        Check(YearOfTheDragonTalk.Table.All(r => r.Words.Length > 0 && r.Keep + r.Words.Length + (r.From < 0 ? 0 : r.Length - r.From) <= r.Length && r.From <= r.Length), "every new line fits its place");
        Check(YearOfTheDragonTalk.Table.Select(r => (r.Level, r.Hash)).Distinct().Count() == YearOfTheDragonTalk.Table.Count, "no line has two");
        // Whoever asks for a new objective looks like somebody of the level and has none of their recordings.
        Check(data[0] == 4 && YearOfTheDragonTaskProgram.Settings([4, .. new byte[15]], 0, "Olga"u8.ToArray(), [old, other, other, other]).Data[0] == YearOfTheDragonTaskProgram.NoRecording
            && YearOfTheDragonTaskProgram.NoRecording != YearOfTheDragonTalk.Muted, "whoever asks says new words, not an old recording");
    }

    /// <summary>People and animals after an object file's own objects: every pointer of the file and of theirs names what it named.</summary>
    private static void File()
    {
        byte[] logic = WriteFree.Logic(new(1000, 1000, 500), 0, [(0x0FD, new(1100, 1000, 500), 255, true), (1, new(1200, 1000, 500), 5, false), (0xC8, new(1300, 1000, 500), 2, true)]);
        var before = YearOfTheDragonLogicFile.Parse(logic, "Test");
        var (data, inner) = YearOfTheDragonTaskProgram.Settings(new byte[0x10], 3, "Mayor Leo"u8.ToArray(), ["Ask.", "Remind.", "Thanks!", "Bye."]);
        byte[] record = new byte[YotdAreaObject.RecordBytes]; record[0x36] = 0xF9;
        byte[] grown = YearOfTheDragonTasks.Append(logic, [(record, data, inner), (record, new byte[16], [])], "Test");
        var after = YearOfTheDragonLogicFile.Parse(grown, "Test");
        Check(after.ObjectCount == before.ObjectCount + 2 && after.SpareBytes == before.SpareBytes, "two objects more, and as much spare room as before");
        Check(after.Fixups.Count == before.Fixups.Count + 2 + inner.Count, "every new pointer is listed");
        int I(byte[] b, int at) => BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(at));
        var (oldOwn, oldLength) = before.Block(YearOfTheDragonLogicFile.OwnDataBlock); var (newOwn, newLength) = after.Block(YearOfTheDragonLogicFile.OwnDataBlock);
        Check(before.Fixups.Zip(after.Fixups).All(p => I(grown, p.Second) - newOwn == I(logic, p.First) - oldOwn), "the old pointers name what they named");
        int own = I(grown, after.Block(YearOfTheDragonLogicFile.ObjectBlock).At + 8 + before.ObjectCount * YotdAreaObject.RecordBytes);
        Check(own == newOwn + oldLength && newLength == oldLength + data.Length + 16, "their settings stand behind the old ones");
        string Text(int at) { int end = Array.IndexOf(grown, (byte)0, at); return System.Text.Encoding.Latin1.GetString(grown, at, end - at); }
        int thanks = I(grown, own + YearOfTheDragonTaskProgram.LinesAt + 8);
        Check(Text(I(grown, own + YearOfTheDragonTaskProgram.NameAt)) == "Mayor Leo" && Text(thanks + grown[thanks]) == "Thanks!" && grown[thanks + 1] == 5 && grown[thanks + 2] == 0x84, "a name and lines as the game reads them");
        var giver = YearOfTheDragonTasks.Givers(grown, "Test");
        Check(!YearOfTheDragonTasks.Gives(null, 3) && YearOfTheDragonTasks.Gives(new() { Tasks = [new() { Orb = 3 }] }, 3), "whose egg is given");
        Check(giver.Count == 0 || giver[before.ObjectCount].SetEquals([3]), "who gives which egg is read from the lines' heads");
    }
}
