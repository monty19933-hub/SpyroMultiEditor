using Spyro.Editor.Core.Spyro2;

/// <summary>The new objectives of Spyro 2's levels made anew, without a disc: their words, and their program run frame by frame
/// against a few made-up objects: asking, animals found, creatures beaten, a friend looked up, a life lost in between, the orb won.</summary>
static class TaskTest
{
    private static int _checks;
    private static void Check(bool ok, string what)
    {
        if (!ok) throw new InvalidOperationException("New objectives: " + what);
        _checks++;
    }

    // Where the game keeps things (USA), as the program knows them.
    private const uint GameState = 0x800681C8, Objects = 0x80066F14, LevelIndex = 0x80066F54, Spyro = 0x80069FF0, TaskMask = 0x80067148, VisitOrbs = 0x80066FF0,
        SavedOrbs = 0x80069FD0, ModelTable = 0x80068C94, Wants = 0x8003A98C, Start = 0x80015BE4, Settle = 0x80041438;
    private const uint ObjectsAt = 0x80180000, OwnAt = 0x80190000, CodeAt = 0x80120000;
    private const int Level = 3, Professor = 0, Kipp = 1, Kiki = 2, Tobi = 3, Goats = 4, Beasts = 7, Count = 10;

    public static int Run()
    {
        Words();
        Play();
        return _checks;
    }

    private static void Words()
    {
        foreach (var kind in Enum.GetValues<Spyro2TaskKind>())
            for (int w = 0; w < Spyro2TaskWords.Wordings; w++)
            {
                var lines = Spyro2TaskWords.Lines(kind, 9, w, "baskets and vases", "Foreman Bob");
                Check(lines.Count == Spyro2TaskProgram.Scripts(0).Length, $"{kind} {w}: a line for every script");
                Check(lines.All(l => l.Length is > 0 and <= Spyro2TaskWords.MostLetters), $"{kind} {w}: every line fits the talk's box");
                Check(kind is not (Spyro2TaskKind.Strays or Spyro2TaskKind.Containers) || lines[0].Contains("baskets and vases"), $"{kind} {w}: says what is lost or to be broken");
                Check(kind != Spyro2TaskKind.Friend || lines[0].Contains("Foreman Bob"), $"{kind} {w}: says who is to be looked up");
                Check(lines[2].Contains("orb"), $"{kind} {w}: the thanks name the orb");
            }
        Check(Spyro2TaskWords.FriendLines(0, "Kiki").Count == Spyro2TaskProgram.Scripts(null).Length, "a friend has two lines");
        Check(Spyro2TaskWords.Short("Kanga the Gemcutter") == "Kanga" && Spyro2TaskWords.Short("Professor") == "Professor", "short names");
        var (text, digit) = Spyro2TaskWords.Progress(Spyro2TaskKind.Creatures, 3, "");
        Check(text[digit] == '0' && text.Contains("of 3"), "the count's place in its message");
        Check(Spyro2TaskWords.Progress(Spyro2TaskKind.Containers, 4, "", Spyro2TaskWords.Containers(true, true)).Text == "0 of 4 baskets and vases"
            && Spyro2TaskWords.Containers(true, false) == "baskets" && Spyro2TaskWords.Containers(false, true) == "vases", "what the level's containers are called");
    }

    private static void Play()
    {
        List<Spyro2TaskProgram.Person> people =
        [
            new(Professor, 900, 403, 0, 1, 2, Spyro2TaskProgram.Count.Touched, 3, 0, [Goats, Goats + 1, Goats + 2], 901, 273, "0 of 3 goats", 0, "Go back to Professor"),
            new(Kipp, 902, 271, 0, 1, 0, Spyro2TaskProgram.Count.Gone, 2, 0, [Beasts, Beasts + 1, Beasts + 2], 0, 0, "0 of 2 creatures", 0, "Go back to Brother Kipp"),
            new(Kiki, 903, 562, 0, 1, 1, Spyro2TaskProgram.Count.Spoken, 1, 0, [], 0, 0, "Look for Tobi", -1, "Go back to Kiki"),
            new(Tobi, 904, 292, 0, 2, null, Spyro2TaskProgram.Count.Spoken, 1, Kiki, [], 0, 0, "", -1, ""),
        ];
        var (words, entry) = Spyro2TaskProgram.Build(people, CodeAt);
        var cpu = new Cpu();
        cpu.Put(CodeAt, words);
        int talker = -1;
        cpu.Handlers[Wants] = c => talker >= 0 && c.Regs[4] == Rec(talker) ? 1u : 0u;
        cpu.Handlers[Start] = c => { c.SetWord(GameState, 1); return 0; };
        cpu.Stubs[Settle] = null;
        // The game's DrawText: a letter's bytes each, and behind the last one the start of another.
        uint tail = 0x801D6E44, after = CodeAt + 4 * (uint)words.Length; bool inside = true; int drawn = 0;
        cpu.Handlers[Spyro2FlyIn.DrawText] = c =>
        {
            uint to = c.Word(Spyro2FlyIn.PrimitivePointer), end = to + (uint)(Spyro2FlyIn.LetterBytes * Spyro2FlyIn.Letters(c.Text(c.Regs[4])));
            inside &= to >= CodeAt && end + Spyro2FlyIn.AfterAt + 2 <= after; drawn++;
            for (uint k = to; k < end; k += 4) c.SetWord(k, 0x4C4C4C4C);
            c.SetByte(end + Spyro2FlyIn.AfterAt, Spyro2FlyIn.AfterValue & 0xFF); c.SetByte(end + Spyro2FlyIn.AfterAt + 1, Spyro2FlyIn.AfterValue >> 8);
            c.SetWord(Spyro2FlyIn.PrimitivePointer, end); return 0;
        };
        // (The game builds each frame in the other of its two buffers.)
        int buffer = 0;
        void Buffer() { buffer ^= 1; cpu.SetWord(Spyro2FlyIn.PrimitivePointer, tail - (uint)buffer * 0x20000); cpu.SetWord(Spyro2FlyIn.PrimitiveEnd, tail + 0x3600 - (uint)buffer * 0x20000); }
        foreach (int cls in new[] { 403, 273, 271, 562, 292 }) cpu.SetWord(ModelTable + 4 * (uint)cls, 0x80110000 + (uint)cls);

        cpu.SetWord(LevelIndex, Level); Setup(); Sound("before the first frame");
        Frames(3); Sound("arrived");
        Check(Enumerable.Range(0, Beasts).All(There), "the people and the animals are there");
        Check(Class(Professor) == 900 && Class(Goats) == 901 && cpu.Word(ModelTable + 4 * 900) == cpu.Word(ModelTable + 4 * 403), "each has a free class with the model of the one they look like");
        Check(cpu.Word(TaskMask) == 0, "nothing is done yet");

        // The Professor's goats: two found, a life lost, the third, a life lost before the thanks.
        Talk(Professor); Find(Goats); Find(Goats + 1);
        Check(!There(Goats) && !There(Goats + 1) && There(Goats + 2) && cpu.Word(TaskMask) == 0, "two goats are found, the third is still out");
        Check(Said() == "2 of 3 goats", $"the message says how many ({Said()})");
        Setup(); Frames(3); Sound("after a lost life");
        Check(!There(Goats) && !There(Goats + 1) && There(Goats + 2), "the goats found stay found after a lost life");
        Check(SpeaksUp(Professor) == 0, "he does not ask all over again");
        Find(Goats + 2);
        Check(cpu.Word(TaskMask) == 4 && SpeaksUp(Professor) == 1, "all three found: the orb's bit stands in the task mask, and he speaks up by himself");
        Check(Said() == "Go back to Professor", $"the message says whom to go back to ({Said()})");
        Setup(); Frames(3); Sound("done, then a lost life");
        Check(!Enumerable.Range(Goats, 3).Any(There) && cpu.Word(TaskMask) == 4, "done stays done after a lost life, and no goat comes back");

        // Brother Kipp's creatures count from the first one beaten, but he asks first.
        cpu.SetByte(Rec(Beasts) + 0x48, 0x81); Frames(2);
        Check((cpu.Word(TaskMask) & 1) == 0, "one of two beaten");
        cpu.SetByte(Rec(Beasts + 1) + 0x48, 0x81); Frames(2);
        Check((cpu.Word(TaskMask) & 1) == 0, "beaten before he asked: he asks first");
        Talk(Kipp); Frames(2);
        Check((cpu.Word(TaskMask) & 1) == 1, "then the next talk is the thanks");

        // Kiki's friend.
        Talk(Kiki); Check((cpu.Word(TaskMask) & 2) == 0, "nobody looked up yet");
        Talk(Tobi); Frames(2); Check((cpu.Word(TaskMask) & 2) == 2, "Tobi is looked up");

        // Another visit, with the Professor's orb won and saved.
        cpu.SetByte(SavedOrbs + Level, 4); Visit(); Frames(3); Sound("the next visit");
        Check(!Enumerable.Range(Goats, 3).Any(There), "with the orb won no goat is lost any more");
        Check(Line(Professor) == 3 && There(Professor), "he only says his last line");
        Setup(); Frames(3); Sound("the next visit, a lost life");
        Check(!Enumerable.Range(Goats, 3).Any(There), "nor after a lost life");

        // Without its model an animal is not there, instead of a game that stops.
        cpu.SetWord(ModelTable + 4 * 273, 0); cpu.SetByte(SavedOrbs + Level, 0); Visit(); Frames(3);
        Check(!Enumerable.Range(Goats, 3).Any(There) && There(Professor), "without its model an animal is not there");
        // While a level loads the address may still name something else.
        Visit(); cpu.SetWord(OwnAt + Spyro2TaskProgram.MagicAt, 0); Frames(2);
        Check(!Enumerable.Range(0, Beasts).Any(There), "nothing is touched in another level");

        Check(drawn > 4 && inside, $"the message's letters, and what the game writes behind the last one, stay in the program's own areas ({drawn} drawn)");

        static uint Rec(int i) => ObjectsAt + (uint)i * 0x58;
        void Put16(uint at, int v) { cpu.SetByte(at, (byte)v); cpu.SetByte(at + 1, (byte)(v >> 8)); }
        void Place(uint at, int x, int y, int z) { cpu.SetWord(at, (uint)(x * 16)); cpu.SetWord(at + 4, (uint)(y * 16)); cpu.SetWord(at + 8, (uint)(z * 16)); }
        void Frames(int n) { for (int i = 0; i < n; i++) { Buffer(); cpu.Call(entry); } }
        int Class(int i) => cpu.Byte(Rec(i) + 0x36) | cpu.Byte(Rec(i) + 0x37) << 8;
        bool There(int i) => cpu.Byte(Rec(i) + 0x48) != Spyro2TaskProgram.Gone;
        string Said() { int i = cpu.Calls.FindLastIndex(c => c.At == Spyro2FlyIn.DrawText); return i < 0 ? "" : cpu.CallTexts[i]; }
        int Line(int who) => cpu.Byte(OwnAt + (uint)who * 0x200 + 2);
        int SpeaksUp(int who) => cpu.Byte(OwnAt + (uint)who * 0x200 + 5);
        void Find(int goat) { Place(Spyro, 1000 * (goat + 1) + 40, 30, 520); Frames(2); Place(Spyro, 0, 9000, 500); Frames(1); }
        void Talk(int who)
        {
            talker = who; Frames(1); talker = -1;
            Check(cpu.Word(GameState) == 1, $"person {who} talks");
            Frames(2); cpu.SetWord(GameState, 0); Frames(2);
        }
        // Nobody is ever there without a model: drawing one like that stops the game.
        void Sound(string when) => Check(Enumerable.Range(0, Beasts).All(i => !There(i) || Class(i) != Spyro2FlyIn.InertClass && cpu.Word(ModelTable + 4 * (uint)Class(i)) != 0), $"{when}: somebody is there without a model");
        // The level's code comes from the disc again.
        void Visit() { cpu.SetWord(TaskMask, 0); cpu.SetWord(VisitOrbs, 0); cpu.Put(CodeAt, words); Setup(); }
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
                Put16(Rec(i) + 0x36, beast ? 33 : Spyro2FlyIn.InertClass);
                cpu.SetByte(Rec(i) + 0x48, (byte)(beast ? 0 : Spyro2TaskProgram.Gone));
            }
            foreach (var p in people)
                cpu.Put(OwnAt + (uint)p.Object * 0x200, Spyro2TaskProgram.Settings(new byte[0x10], p.Orb, "Somebody"u8.ToArray(), [.. Spyro2TaskProgram.Scripts(p.Orb).Select(_ => "Hello.")]).Data);
            Place(Spyro, 0, 9000, 500);
        }
    }
}
