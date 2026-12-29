using System.Buffers.Binary;
using System.Text;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.Core.YearOfTheDragon;

/// <summary>The new objectives of a Year of the Dragon level made anew (<see cref="Spyro2LevelTask"/>), as the game runs them (USA Rev 1).
/// <list type="bullet">
/// <item>Whoever gives an egg is one of the level's own people from the player's disc: a copy of their object's record, with
/// settings of their own (block 13 of the area's object file) that say our words. The talk itself is the game's: it goes through
/// a person's lines, and a line whose head names an egg ([number + 2, 132]) is taken as soon as that egg's bit stands among the
/// level's finished tasks (<see cref="TasksDone"/>). The talk then hatches the egg, counts it, ticks the Atlas and saves it, as
/// it does for the game's own tasks.</item>
/// <item>A small program after the level's per-frame function sets that bit once the task is done: creatures beaten or baskets
/// broken (their objects' state says so), animals found, a friend spoken to. It also begins the talks, as the game's own people
/// do: "does Spyro want to talk" (<see cref="Wants"/>), then "talk" (<see cref="Start"/>).</item>
/// <item>Its people and animals have a class no level uses (<see cref="YearOfTheDragonForeign.FreeClasses"/>), whose entry in the
/// level's class table is empty, so no code of the level runs for them; the game moves every object's animation along by itself.
/// On the disc they are put away and have a class nothing knows (<see cref="YearOfTheDragonForeign.InertClass"/>: the game would look
/// for their model as it sets the level up); the program gives them theirs, that class the model of the one they look like, and
/// shows them.</item>
/// </list>
/// The program stands in whole sectors after the level's code, outside what the game adds up
/// (<see cref="YearOfTheDragonExport.CheckCode"/>).</summary>
internal static class YearOfTheDragonTaskProgram
{
    /// <summary>"TSK3": the program's data, and every task's person's settings (<see cref="MagicAt"/>), so that the program knows its own level.</summary>
    public const uint Magic = 0x334B5354;
    internal const int MagicAt = 0x20, LinesAt = 0x10, NameAt = 0x0C, WordsAt = 0x24;
    /// <summary>What is happening (0: play, 1: a talk, 4: the pause menu), the level's objects, its index and sub-area, how far it is
    /// loaded (-1: all), its finished tasks and the eggs won in this visit (a bit each), the eggs won before (a byte a level).</summary>
    private const uint Mode = 0x8006E424, Objects = 0x8006C630, LevelIndex = 0x8006C66C, SubArea = 0x8006C6A8, LoadPhase = 0x8006C5F8,
        TasksDone = 0x8006C894, VisitEggs = 0x8006C70C, SavedEggs = 0x800703E0, Spyro = YearOfTheDragonFlyIn.Spyro, ModelTable = YearOfTheDragonFlyIn.ModelTable;
    /// <summary>After a hit nothing hurts whoever plays (Spyro and his friends alike: 0x800409B8) until this has run down to 0; a hit sets
    /// it to <see cref="SafeTicks"/>. The game goes on while somebody talks, and an egg hatches: a seal that throws balls from afar
    /// beat Bentley to the last while he was given his egg. So it is held up in every talk of the level.</summary>
    private const uint SafeTime = 0x8007068C;
    private const int SafeTicks = 90, InTalk = 1, Hatching = 15;
    private const uint Wants = 0x80037BE0, Start = 0x80051308, SetAnimation = 0x80034FA4, ParticleHook = 0x800743C4;

    internal const int PersonBytes = 32, DataBytes = 28, MessageFrames = 150, MaxNeed = Spyro2TaskProgram.MaxNeed, TouchHalf = 1200, TouchBelow = 1200, TouchHeight = 2200, ScreenMiddle = 256;
    /// <summary>An object's state when it is no longer there (not drawn, not run).</summary>
    internal const int Gone = 0xFD;
    private const int DMin = 4, DPeople = 8, DTimer = 12, DWho = 16, DLevel = 20, DOwn = 24;
    /// <summary>A speaker's number no level has a recording for (word 3 of a level's code: its table of recordings, 12 bytes each, by the
    /// speaker's number and the line's; 0xFF ends it). With the number of whoever they look like, the game would play that one's old words
    /// (0x800507A0) to our new ones.</summary>
    internal const byte NoRecording = 0xFE;
    /// <summary>In the list of what a task counts: the game left this one out itself (0x8000: counted).</summary>
    private const int LeftOut = 0x4000;
    private const int Asked = 1, Done = 2, Had = 4, Talking = 8, Looked = 16;

    /// <summary>The heads of the lines of somebody who gives an egg, in their order: asking (the next line follows), a reminder, the
    /// thanks that hand over the egg, and what they say afterwards. A friend: what they are told, and again. <paramref name="side"/>: the
    /// side the camera watches the egg hatch from (1 or 2, the game's command 44; null: as the game picks it).</summary>
    internal static byte[][] Heads(int? egg, int? side = null) => egg is not int bit ? [[4, 35, 2, 2], [1]]
        : [[4, 35, 2, 2], [1], side is int s ? [8, (byte)(bit + 2), 132, 44, (byte)s, 35, 4, 4] : [6, (byte)(bit + 2), 132, 35, 4, 4], [1]];

    /// <summary>Somebody's settings: the first bytes as the level's own person has them (<paramref name="own"/>), the egg they give,
    /// their name and our lines. <c>Inner</c>: the words that point into it.</summary>
    internal static (byte[] Data, List<(int Word, int Target)> Inner) Settings(ReadOnlySpan<byte> own, int? egg, byte[] name, IReadOnlyList<string> lines, int? side = null)
    {
        var heads = Heads(egg, side);
        if (lines.Count != heads.Length) throw new ArgumentException($"A person of a task says {heads.Length} lines, not {lines.Count}.", nameof(lines));
        List<byte> data = [.. own[..NameAt], .. new byte[WordsAt - NameAt]];
        data[0] = NoRecording; data[1] = (byte)(egg is int bit ? 1 << bit : 0); data[2] = 0; data[3] = (byte)(lines.Count - 1); data[4] = 0; data[5] = 1; data[7] = 0;
        data[8] = 0xFF; data[9] = data[10] = data[11] = 0;
        List<(int, int)> inner = [(NameAt, data.Count)];
        data.AddRange(name); data.Add(0);
        int[] at = new int[lines.Count];
        for (int i = 0; i < lines.Count; i++) { at[i] = data.Count; data.AddRange(heads[i]); data.AddRange(Encoding.Latin1.GetBytes(lines[i])); data.Add(0); }
        for (int i = 0; i < 4; i++) inner.Add((LinesAt + 4 * i, at[Math.Min(i, at.Length - 1)]));
        byte[] result = [.. data, .. new byte[-data.Count & 3]];
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(MagicAt), Magic);
        return (result, inner);
    }

    private static void Rec(NativeCaveAssembler.Block c, string dest, string index) =>
        c.Sll(dest, index, 6).Sll("t9", index, 4).Addu(dest, dest, "t9").Sll("t9", index, 3).Addu(dest, dest, "t9").Addu(dest, dest, "s6");

    /// <summary>The level's code with the program after it, run after the level's per-frame function.</summary>
    internal static byte[] AddToOverlay(byte[] overlay, string name, int level, IReadOnlyList<Spyro2TaskProgram.Person> people)
    {
        const int sector = YearOfTheDragonFlyIn.Sector, hook = YearOfTheDragonFlyIn.FrameHookOffset;
        if (overlay.Length % sector != 0 || overlay.Length < 0x40) throw new InvalidDataException($"{name}'s code is not a whole number of sectors.");
        var (words, entry) = Build(people, level, YearOfTheDragonForeignWriter.OverlayBase + (uint)overlay.Length, BinaryPrimitives.ReadUInt32LittleEndian(overlay.AsSpan(hook)));
        byte[] result = new byte[overlay.Length + (4 * words.Length + sector - 1) / sector * sector];
        overlay.CopyTo(result, 0);
        for (int i = 0; i < words.Length; i++) BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(overlay.Length + 4 * i), words[i]);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(hook), entry);
        return result;
    }

    /// <summary>The program and its data, put together to run at <paramref name="at"/>; it is entered at <c>Entry</c>.
    /// <paramref name="own"/>: the level's own per-frame function (0: none), which runs first.</summary>
    internal static (uint[] Words, uint Entry) Build(IReadOnlyList<Spyro2TaskProgram.Person> people, int level, uint at, uint own)
    {
        if (people.Count is 0 or > 16 || people.Any(p => p.Need > MaxNeed)) throw new ArgumentException("A level's tasks are too many or too long for their program.", nameof(people));
        List<ushort> list = []; List<byte> texts = [];
        int Text(string s) { int a = texts.Count; texts.AddRange(Encoding.ASCII.GetBytes(s)); texts.Add(0); return a; }
        var asm = new NativeCaveAssembler();
        var c = asm.Code("YotdTasks");
        c.Label("Data").Word(Magic).Word((uint)(1 + people.Max(p => Math.Max(p.Object, p.List.DefaultIfEmpty(0).Max())))).Word((uint)people.Count).Word(0).Word(0).Word((uint)level).Word(own);
        c.Label("People");
        foreach (var p in people)
        {
            byte[] e = new byte[PersonBytes];
            void H(int o, int v) => BinaryPrimitives.WriteUInt16LittleEndian(e.AsSpan(o), checked((ushort)v));
            H(0, p.Object); H(2, p.Alias); H(4, p.Source); e[6] = (byte)p.Idle; e[7] = (byte)p.Talk; e[8] = (byte)(p.Orb is int b ? 1 << b : 0); e[9] = (byte)p.Kind; e[10] = (byte)p.Need;
            e[13] = (byte)p.FriendOf; H(0x10, list.Count); H(0x12, p.List.Count); H(0x14, p.StrayAlias); H(0x16, p.StraySource);
            foreach (int o in p.List) list.Add(checked((ushort)o));
            if (p.Orb != null)
            {
                int text = Text(p.Progress); H(0x18, text); H(0x1C, Text(p.Finished));
                if (p.Digit >= 0) H(0x1A, text + p.Digit); else { H(0x1A, texts.Count); texts.Add(0); }
            }
            c.Bytes(e);
        }
        c.Label("List"); foreach (var pair in list.Append((ushort)0).Chunk(2)) c.Word((uint)(pair[0] | (pair.Length > 1 ? pair[1] : 0) << 16));
        while (texts.Count % 4 != 0 || texts.Count == 0) texts.Add(0);
        c.Label("Texts").Bytes([.. texts]);

        // ---- Once a frame, after the level's own per-frame function (a0 kept for it). s0 = a person's object, s1 = their entry, s5 =
        // what is happening (0 = play, 1 = a talk), s6 = the level's objects, s7 = the data.
        c.Label("Entry").Addiu("sp", "sp", -56).Sw("ra", 52, "sp").Sw("s0", 48, "sp").Sw("s1", 44, "sp").Sw("s2", 40, "sp").Sw("s3", 36, "sp").Sw("s4", 32, "sp").Sw("s5", 28, "sp").Sw("s6", 24, "sp").Sw("s7", 20, "sp");
        c.Jal("TextFrame").Nop().La("s7", "Data").Lw("t0", DOwn, "s7").Nop().Beqz("t0", "Ours").Nop().Jalr("t0").Nop();
        // Only this level's main area, all of it loaded, with enough objects, the first person's settings ours.
        c.Label("Ours").LuiHi("t0", LevelIndex).LoLoad(0x23, "t0", "t0", LevelIndex).Lw("t1", DLevel, "s7").LuiHi("t2", SubArea).LoLoad(0x23, "t2", "t2", SubArea).Bne("t0", "t1", "Out").Nop().Bnez("t2", "Out").Nop();
        c.LuiHi("t0", LoadPhase).LoLoad(0x23, "t0", "t0", LoadPhase).Li("t1", -1).Bne("t0", "t1", "Out").Nop();
        c.LuiHi("t0", Objects).LoLoad(0x23, "s6", "t0", Objects).LuiHi("t1", Mode).LoLoad(0x23, "s5", "t1", Mode).Beqz("s6", "Out").Nop();
        c.Li("t2", InTalk).Beq("s5", "t2", "Safe").Li("t2", Hatching).Bne("s5", "t2", "Unsafe").Nop();
        c.Label("Safe").Li("t2", SafeTicks).LuiHi("t3", SafeTime).LoLoad(0x2B, "t2", "t3", SafeTime);
        c.Label("Unsafe");
        c.Lw("t4", -4, "s6").Lw("t5", DMin, "s7").Nop().Slt("t6", "t4", "t5").Bnez("t6", "Out").La("s1", "People").Lhu("a0", 0, "s1").Nop();
        Rec(c, "s0", "a0");
        c.Lw("t1", 0, "s0").Li("t3", 0x400).Srl("t2", "t1", 21).Bne("t2", "t3", "Out").Andi("t2", "t1", 3).Bnez("t2", "Out").Nop();
        c.Lw("t2", MagicAt, "t1").Lw("t3", 0, "s7").Nop().Bne("t2", "t3", "Out").Lw("s2", DPeople, "s7");
        c.Label("Person").Lhu("a0", 0, "s1").Nop();
        Rec(c, "s0", "a0");
        // Put away: as the level (re)starts, or Spyro comes back into it.
        c.Lbu("t0", 0x48, "s0").Li("t1", Gone).Bne("t0", "t1", "Known").Nop().Jal("Show").Nop();
        c.Lbu("t0", 0x48, "s0").Nop().Bnez("t0", "Next").Nop();
        c.Label("Known").Jal("Look").Nop().Jal("Talk").Nop();
        c.Label("Next").Addiu("s2", "s2", -1).Bnez("s2", "Person").Addiu("s1", "s1", PersonBytes);
        c.Jal("Message").Nop();
        c.Label("Out").Lw("ra", 52, "sp").Lw("s0", 48, "sp").Lw("s1", 44, "sp").Lw("s2", 40, "sp").Lw("s3", 36, "sp").Lw("s4", 32, "sp").Lw("s5", 28, "sp").Lw("s6", 24, "sp").Lw("s7", 20, "sp");
        c.Jr("ra").Addiu("sp", "sp", 56);

        // ---- Show: a person as the level (re)starts: their look, how they stand, the line they are at, and their animals.
        c.Label("Show").Addiu("sp", "sp", -32).Sw("ra", 28, "sp").Sw("s3", 24, "sp").Sw("s4", 20, "sp").Sw("s2", 16, "sp");
        c.Lhu("t0", 2, "s1").Lhu("t1", 4, "s1").Lbu("a1", 6, "s1").Jal("Wear").Move("a0", "s0");
        c.Lw("t2", 0, "s0").Lbu("t3", 8, "s1").Lbu("t7", 12, "s1").Beqz("t3", "ShowOut").Nop();
        // Their egg was won before, in another visit or in this one: only their last line is left.
        c.LuiHi("t4", LevelIndex).LoLoad(0x23, "t4", "t4", LevelIndex).La("t5", SavedEggs).Addu("t5", "t5", "t4").Lbu("t5", 0, "t5").LuiHi("t6", VisitEggs).LoLoad(0x24, "t6", "t6", VisitEggs).Nop();
        c.Or("t5", "t5", "t6").And("t5", "t5", "t3").Beqz("t5", "ShowOpen").Nop();
        c.Ori("t7", "t7", Had | Done).Sb("t7", 12, "s1").Li("t6", 3).Sb("t6", 2, "t2").B("ShowStrays").Sb("zero", 5, "t2");
        // Not yet: they ask (by themself until they have), or are reminded; a task done before Spyro lost a life stays done.
        c.Label("ShowOpen").Andi("t6", "t7", Asked).Sb("t6", 2, "t2").Xori("t6", "t6", 1).Sb("t6", 5, "t2");
        c.Andi("t6", "t7", Done).Beqz("t6", "ShowStrays").Li("t5", 1);
        c.Sb("t5", 5, "t2").LuiHi("t5", TasksDone).LoLoad(0x24, "t6", "t5", TasksDone).Nop().Or("t6", "t6", "t3").LoLoad(0x28, "t6", "t5", TasksDone);
        c.Label("ShowStrays").Lbu("t6", 9, "s1").Li("t5", (int)Spyro2TaskProgram.Count.Touched);
        c.Lhu("s3", 0x12, "s1").Lhu("s4", 0x10, "s1").La("t7", "List").Sll("s4", "s4", 1).Bne("t6", "t5", "ShowLeft").Addu("s4", "s4", "t7");
        // (One found before stays put away, and all of them once the task is done or its egg won.)
        c.Label("ShowStray").Beqz("s3", "ShowOut").Lhu("t5", 0, "s4").Lbu("t6", 12, "s1").Andi("s2", "t5", 0x8000).Andi("t6", "t6", Had | Done).Or("s2", "s2", "t6").Andi("t5", "t5", 0x7FFF);
        Rec(c, "a0", "t5");
        c.Li("t6", Gone).Bnez("s2", "ShowNext").Sb("t6", 0x48, "a0");
        c.Lhu("t0", 0x14, "s1").Lhu("t1", 0x16, "s1").Jal("Wear").Move("a1", "zero");
        c.Label("ShowNext").Addiu("s3", "s3", -1).B("ShowStray").Addiu("s4", "s4", 2);
        // Of the creatures and baskets, those that are not there as the level starts and are not there on every difficulty: the game left them
        // out itself (its difficulty goes up and down while Spyro plays, so this is asked now and not later). Nobody beat them.
        c.Label("ShowLeft").Beqz("s3", "ShowOut").Lhu("t5", 0, "s4").Nop().Andi("t5", "t5", 0xFFFF & ~LeftOut).Andi("t6", "t5", LeftOut - 1);
        Rec(c, "a0", "t6");
        c.Lbu("t6", 0x48, "a0").Lbu("t7", 0x49, "a0").Lbu("t0", 0x53, "a0").Li("t1", Gone).Bne("t6", "t1", "ShowLeftNext").Andi("t0", "t0", 7).Bnez("t7", "ShowLeftNext").Li("t1", 7).Beq("t0", "t1", "ShowLeftNext").Nop().Ori("t5", "t5", LeftOut);
        c.Label("ShowLeftNext").Sh("t5", 0, "s4").Addiu("s3", "s3", -1).B("ShowLeft").Addiu("s4", "s4", 2);
        c.Label("ShowOut").Lw("ra", 28, "sp").Lw("s3", 24, "sp").Lw("s4", 20, "sp").Lw("s2", 16, "sp").Jr("ra").Addiu("sp", "sp", 32);

        // ---- Wear(a0 object, a1 how it stands, t0 its class, t1 the class it looks like): the model, then there it is. Without that
        // model it stays put away (drawn, it would stop the game).
        c.Label("Wear").La("t2", ModelTable).Sll("t1", "t1", 2).Addu("t1", "t1", "t2").Lw("t3", 0, "t1").Sll("t4", "t0", 2).Addu("t4", "t4", "t2").Beqz("t3", "WearOut").Li("t5", 0xFF);
        c.Sw("t3", 0, "t4").Sh("t0", 0x36, "a0").Sb("t5", 0x3C, "a0").Sb("zero", 0x48, "a0").Sb("zero", 0x49, "a0").La("t9", SetAnimation).Jr("t9").Nop();
        c.Label("WearOut").Jr("ra").Nop();

        // ---- Look: how far a task is; the egg's bit among the level's finished tasks when it is done. What was done before anybody asked
        // for it counts, but they ask first: the talk after that one is the thanks.
        c.Label("Look").Addiu("sp", "sp", -40).Sw("ra", 36, "sp").Sw("s0", 32, "sp").Sw("s3", 28, "sp").Sw("s4", 24, "sp");
        c.Lbu("t0", 12, "s1").Lbu("t1", 8, "s1").Bnez("s5", "LookOut").Andi("t2", "t0", Done | Had).Beqz("t1", "LookOut").Nop().Bnez("t2", "LookKeep").Lbu("t3", 9, "s1").Li("t4", (int)Spyro2TaskProgram.Count.Spoken).Beq("t3", "t4", "LookSum").Nop();
        c.Lhu("s3", 0x12, "s1").Lhu("s4", 0x10, "s1").La("t5", "List").Sll("s4", "s4", 1).Addu("s4", "s4", "t5");
        c.Label("LookLoop").Beqz("s3", "LookSum").Lhu("t5", 0, "s4").Nop().Andi("t6", "t5", 0x8000 | LeftOut).Bnez("t6", "LookNext").Nop();
        Rec(c, "s0", "t5");
        c.Lbu("t3", 9, "s1").Li("t4", (int)Spyro2TaskProgram.Count.Touched).Beq("t3", "t4", "LookTouch").Lbu("t6", 0x48, "s0").Nop().Andi("t6", "t6", 0x80).Beqz("t6", "LookNext").Nop().B("LookMark").Nop();
        c.Label("LookTouch").Jal("Touching").Nop().Beqz("v0", "LookNext").Li("t6", Gone).Sb("t6", 0x48, "s0");
        c.LuiHi("t0", ParticleHook).LoLoad(0x23, "t9", "t0", ParticleHook).Li("a0", YearOfTheDragonObjectiveCode.SparkleKind).Li("a1", YearOfTheDragonObjectiveCode.SparkleCount).Beqz("t9", "LookSound").Nop().Li("a3", YearOfTheDragonObjectiveCode.DragonSparkleColour).Jalr("t9").Move("a2", "s0");
        c.Label("LookSound").LuiHi("t0", ModelTable + 4).LoLoad(0x23, "t0", "t0", ModelTable + 4).Nop().Beqz("t0", "LookMark").Nop().Lbu("a0", 4, "t0").Li("t1", 0xFF).Beq("a0", "t1", "LookMark").Move("a1", "s0");
        c.Jal(YearOfTheDragonFlyIn.PlaySound).Move("a2", "zero");
        c.Label("LookMark").Lhu("t5", 0, "s4").Lbu("t6", 11, "s1").Ori("t5", "t5", 0x8000).Sh("t5", 0, "s4").Addiu("t6", "t6", 1).Sb("t6", 11, "s1");
        c.Lbu("t0", 12, "s1").Nop().Andi("t0", "t0", Looked | Asked).Li("t1", Looked | Asked).Bne("t0", "t1", "LookNext").Li("t1", MessageFrames).Sw("t1", DTimer, "s7").Sw("s1", DWho, "s7");
        c.Label("LookNext").Addiu("s3", "s3", -1).B("LookLoop").Addiu("s4", "s4", 2);
        c.Label("LookSum").Lbu("t0", 12, "s1").Lbu("t1", 11, "s1").Lbu("t2", 10, "s1").Ori("t0", "t0", Looked).Sb("t0", 12, "s1").Andi("t3", "t0", Asked).Beqz("t3", "LookOut").Sltu("t3", "t1", "t2").Bnez("t3", "LookOut").Ori("t0", "t0", Done);
        c.Sb("t0", 12, "s1").Lw("s0", 32, "sp").Lbu("t3", 8, "s1").LuiHi("t5", TasksDone).LoLoad(0x24, "t6", "t5", TasksDone).Nop().Or("t6", "t6", "t3").LoLoad(0x28, "t6", "t5", TasksDone);
        c.Lw("t3", 0, "s0").Li("t4", 1).Sb("t4", 5, "t3").Li("t1", MessageFrames).Sw("t1", DTimer, "s7").B("LookOut").Sw("s1", DWho, "s7");
        // (What is done stays done until the egg is won, whatever the level's own code does to those bits.)
        c.Label("LookKeep").Andi("t2", "t0", Had).Bnez("t2", "LookOut").LuiHi("t5", TasksDone).LoLoad(0x24, "t6", "t5", TasksDone).Nop().Or("t6", "t6", "t1").LoLoad(0x28, "t6", "t5", TasksDone);
        c.Label("LookOut").Lw("ra", 36, "sp").Lw("s0", 32, "sp").Lw("s3", 28, "sp").Lw("s4", 24, "sp").Jr("ra").Addiu("sp", "sp", 40);

        // ---- Touching(s0) -> v0: Spyro is at it (he only has to walk up to it).
        c.Label("Touching").La("t0", Spyro).Lw("t6", 0, "t0");
        for (int axis = 0; axis < 3; axis++)
        {
            int low = axis < 2 ? TouchHalf : TouchBelow, span = axis < 2 ? 2 * low : low + TouchHeight;
            c.Lw("t7", 0x0C + 4 * axis, "s0").Nop().Subu("t6", "t6", "t7").Addiu("t6", "t6", low);
            if (axis < 2) c.Sltiu("t6", "t6", span).Beqz("t6", "TouchingNot").Lw("t6", 4 * (axis + 1), "t0"); else c.Jr("ra").Sltiu("v0", "t6", span);
        }
        c.Label("TouchingNot").Jr("ra").Move("v0", "zero");

        // ---- Talk: as the game's own people: Spyro wants to talk, then the talk (whose end stands them back as they stood).
        c.Label("Talk").Addiu("sp", "sp", -24).Sw("ra", 20, "sp").Lbu("t0", 12, "s1").Nop().Andi("t1", "t0", Talking).Beqz("t1", "TalkIdle").Li("t2", 1);
        c.Beq("s5", "t2", "TalkOut").Nop();
        c.Andi("t0", "t0", 0xFF & ~Talking).Ori("t0", "t0", Asked).Sb("t0", 12, "s1");
        c.Lbu("t1", 8, "s1").Andi("t2", "t0", Done | Had).Beqz("t1", "TalkFriend").Nop().Bnez("t2", "TalkOut").Li("t1", MessageFrames).Sw("t1", DTimer, "s7").B("TalkOut").Sw("s1", DWho, "s7");
        c.Label("TalkFriend").Lbu("t1", 13, "s1").La("t2", "People").Sll("t1", "t1", 5).Addu("t1", "t1", "t2").Li("t3", 1).B("TalkOut").Sb("t3", 11, "t1");
        c.Label("TalkIdle").Bnez("s5", "TalkOut").Move("a0", "s0").Jal(Wants).Move("a1", "zero").Beqz("v0", "TalkOut").Move("a0", "s0").Lbu("a1", 6, "s1").Jal(Start).Lbu("a2", 7, "s1");
        c.Li("s5", 1).Sw("zero", DTimer, "s7").Lbu("t0", 12, "s1").Nop().Ori("t0", "t0", Talking).Sb("t0", 12, "s1");
        c.Label("TalkOut").Lw("ra", 20, "sp").Nop().Jr("ra").Addiu("sp", "sp", 24);

        // ---- Message: how far the task is, or that it is done, at the bottom of the screen for a while.
        c.Label("Message").Addiu("sp", "sp", -32).Sw("ra", 28, "sp").Lw("t0", DTimer, "s7").Lw("t1", DWho, "s7").Blez("t0", "MessageOut").Nop().Bnez("s5", "MessageOut").Addiu("t0", "t0", -1).Sw("t0", DTimer, "s7");
        c.Lbu("t3", 12, "t1").La("t2", "Texts").Andi("t3", "t3", Done).Bnez("t3", "MessageDone").Nop();
        c.Lhu("a0", 0x18, "t1").Lhu("t4", 0x1A, "t1").Lbu("t5", 11, "t1").Addu("a0", "a0", "t2").Addu("t4", "t4", "t2").Addiu("t5", "t5", '0').B("MessageDraw").Sb("t5", 0, "t4");
        c.Label("MessageDone").Lhu("a0", 0x1C, "t1").Nop().Addu("a0", "a0", "t2");
        c.Label("MessageDraw").Li("a1", ScreenMiddle).Li("a2", YearOfTheDragonFlyIn.BottomY).Li("a3", YearOfTheDragonFlyIn.TextColour).Jal("Text").Nop();
        c.Label("MessageOut").Lw("ra", 28, "sp").Nop().Jr("ra").Addiu("sp", "sp", 32);
        YearOfTheDragonScreenText.Emit(c, people.Where(p => p.Orb != null).SelectMany(p => new[] { p.Progress, p.Finished }).Select(t => YearOfTheDragonScreenText.Bytes(t)).DefaultIfEmpty(256).Max());

        c.Address = at;
        Dictionary<string, uint> labels = [];
        foreach (var (label, index) in c.Labels) labels[label] = at + 4 * (uint)index;
        return (c.Encode(labels), labels["Entry"]);
    }
}
