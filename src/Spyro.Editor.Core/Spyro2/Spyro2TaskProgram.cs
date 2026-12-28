using System.Buffers.Binary;
using System.Text;
using Spyro.Editor.Core.Exporting;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>The new objectives of a Spyro 2 level made anew (<see cref="Spyro2LevelTask"/>), as the game runs them.
/// <list type="bullet">
/// <item>Whoever gives an orb is one of the level's own people from the player's disc: a copy of their object's record,
/// with settings of their own (block 9 of the level's object file) that say our words. The talk itself is the game's: it goes
/// through a person's lines, and a line whose script hands over an orb is taken as soon as that orb's bit stands in the
/// level's task mask (<see cref="TaskMask"/>). The talk then gives the orb, counts it, ticks the Guidebook and saves it,
/// as it does for the game's own objectives.</item>
/// <item>A small program at the end of the level's update sets that bit once the task is done: creatures beaten or
/// containers broken (their objects' state says so), animals found, a friend spoken to. It also begins the talks, as the
/// game's own people do: "does Spyro want to talk" (<see cref="Wants"/>), then "talk" (<see cref="Start"/>).</item>
/// <item>On the disc its people and animals have the class the game's object setup gives nothing
/// (<see cref="Spyro2FlyIn.InertClass"/>). The program gives each a free class that shares the model of the one it looks
/// like, so no code of the level runs for them.</item>
/// </list></summary>
internal static class Spyro2TaskProgram
{
    /// <summary>"TSK1": the program's data, and every task's person's settings (<see cref="MagicAt"/>), so that the program knows its own level.</summary>
    public const uint Magic = 0x314B5354;
    internal const int MagicAt = 0x20, LinesAt = 0x10, NameAt = 0x0C, WordsAt = 0x24;
    private const uint GameState = 0x800681C8, Objects = 0x80066F14, LevelIndex = 0x80066F54, Spyro = 0x80069FF0,
        TaskMask = 0x80067148, VisitOrbs = 0x80066FF0, SavedOrbs = 0x80069FD0, Airborne = 0x8006A230, ModelTable = 0x80068C94,
        Wants = 0x8003A98C, Start = 0x80015BE4, Settle = 0x80041438, Particles = 0x800670FC, PlaySound = 0x80050720;

    /// <summary>What finishes a task: objects of the level that are gone (beaten or broken), animals touched, or a friend spoken to.</summary>
    internal enum Count { Gone = 0, Touched = 2, Spoken = 3 }

    /// <summary>Somebody of a level's tasks: their object, the free class they are given and the one whose model it shares, how they
    /// move while they listen and talk, the orb they give (null: a friend, who finishes <paramref name="FriendOf"/>'s task), what
    /// is counted and how much of it, the objects counted, the classes of the animals, and the two short messages.</summary>
    internal sealed record Person(int Object, int Alias, int Source, int Idle, int Talk, int? Orb, Count Kind, int Need, int FriendOf,
        IReadOnlyList<int> List, int StrayAlias, int StraySource, string Progress, int Digit, string Finished);

    internal const int PersonBytes = 32, DataBytes = 24, MessageFrames = 150, MaxNeed = 9, TouchHalf = 1200, TouchHeight = 2200;
    /// <summary>An object's state when it is no longer there (not drawn, not run).</summary>
    internal const int Gone = 0xFD;
    private const int DMin = 4, DPeople = 8, DTimer = 12, DWho = 16;
    private const int Asked = 1, Done = 2, Had = 4, Talking = 8, Looked = 16;

    /// <summary>The lines of somebody who gives an orb, in their order: asking (the first time by themself), a reminder, the
    /// thanks that hand over the orb, and what they say afterwards. <paramref name="friend"/>: what they are told, and again.</summary>
    internal static byte[][] Scripts(int? orb) => orb is not int bit ? [[4, 35, 2, 2], [1]] :
        [[7, 43, 35, 2, 2, 39, (byte)(bit + 1)], [3, 39, (byte)(bit + 1)], [8, (byte)(bit + 2), 113, 39, (byte)(bit + 1), 35, 4, 4], [3, 39, (byte)(bit + 1)]];

    /// <summary>Somebody's settings: the first bytes as the level's own person has them (<paramref name="own"/>: how high the
    /// name stands over them), the orb they give, their name and our lines. <c>Inner</c>: the words that point into it.</summary>
    internal static (byte[] Data, List<(int Word, int Target)> Inner) Settings(ReadOnlySpan<byte> own, int? orb, byte[] name, IReadOnlyList<string> lines)
    {
        var scripts = Scripts(orb);
        if (lines.Count != scripts.Length) throw new ArgumentException($"A person of a task says {scripts.Length} lines, not {lines.Count}.", nameof(lines));
        List<byte> data = [.. own[..NameAt], .. new byte[WordsAt - NameAt]];
        data[1] = (byte)(orb is int bit ? 1 << bit : 0); data[2] = 0; data[3] = (byte)(lines.Count - 1); data[4] = 0; data[5] = 1; data[7] = 0;
        data[8] = 0xFF; data[9] = data[10] = data[11] = 0;
        List<(int, int)> inner = [(NameAt, data.Count)];
        data.AddRange(name); data.Add(0);
        int[] at = new int[lines.Count];
        for (int i = 0; i < lines.Count; i++) { at[i] = data.Count; data.AddRange(scripts[i]); data.AddRange(Encoding.Latin1.GetBytes(lines[i])); data.Add(0); }
        for (int i = 0; i < 4; i++) inner.Add((LinesAt + 4 * i, at[Math.Min(i, at.Length - 1)]));
        byte[] result = [.. data, .. new byte[-data.Count & 3]];
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(MagicAt), Magic);
        return (result, inner);
    }

    private static void Rec(NativeCaveAssembler.Block c, string dest, string index) =>
        c.Sll(dest, index, 6).Sll("t9", index, 4).Addu(dest, dest, "t9").Sll("t9", index, 3).Addu(dest, dest, "t9").Addu(dest, dest, "s6");

    /// <summary>The program and its data, put together to run at <paramref name="at"/>; it is entered at <c>Entry</c>.</summary>
    internal static (uint[] Words, uint Entry) Build(IReadOnlyList<Person> people, uint at)
    {
        if (people.Count is 0 or > 16 || people.Any(p => p.Need > MaxNeed)) throw new ArgumentException("A level's tasks are too many or too long for their program.", nameof(people));
        List<ushort> list = []; List<byte> texts = []; int longest = 0;
        int Text(string s) { int a = texts.Count; texts.AddRange(Encoding.ASCII.GetBytes(s)); texts.Add(0); longest = Math.Max(longest, Spyro2FlyIn.Letters(s)); return a; }
        static byte Left(string s) => (byte)(Math.Max(8, 256 - Spyro2FlyIn.CharWidth * s.Length / 2) / 2);
        var asm = new NativeCaveAssembler();
        var c = asm.Code("Tasks");
        c.Label("Data").Word(Magic).Word((uint)(1 + people.Max(p => Math.Max(p.Object, p.List.DefaultIfEmpty(0).Max())))).Word((uint)people.Count).Word(0).Word(0).Word(0);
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
                e[14] = Left(p.Progress); e[15] = Left(p.Finished);
                int text = Text(p.Progress); H(0x18, text); H(0x1C, Text(p.Finished));
                if (p.Digit >= 0) H(0x1A, text + p.Digit); else { H(0x1A, texts.Count); texts.Add(0); }
            }
            c.Bytes(e);
        }
        c.Label("List"); foreach (var pair in list.Append((ushort)0).Chunk(2)) c.Word((uint)(pair[0] | (pair.Length > 1 ? pair[1] : 0) << 16));
        while (texts.Count % 4 != 0 || texts.Count == 0) texts.Add(0);
        c.Label("Texts").Bytes([.. texts]);

        // ---- Once a frame, at the end of the level's update. s0 = a person's object, s1 = their entry, s5 = the game's state (0 =
        // being played, 1 = a talk), s6 = the level's objects, s7 = the data.
        c.Label("Entry").Addiu("sp", "sp", -56).Sw("ra", 52, "sp").Sw("s0", 48, "sp").Sw("s1", 44, "sp").Sw("s2", 40, "sp").Sw("s3", 36, "sp").Sw("s4", 32, "sp").Sw("s5", 28, "sp").Sw("s6", 24, "sp").Sw("s7", 20, "sp");
        c.La("s7", "Data").LuiHi("t0", Objects).LoLoad(0x23, "s6", "t0", Objects).LuiHi("t1", GameState).LoLoad(0x23, "s5", "t1", GameState).Beqz("s6", "Out").Nop();
        // Only this level's own objects (while a level loads the address may still name memory the new one fills): enough of them,
        // and the first person's settings are ours.
        c.Lw("t4", -4, "s6").Lw("t5", DMin, "s7").Nop().Slt("t6", "t4", "t5").Bnez("t6", "Out").La("s1", "People").Lhu("a0", 0, "s1").Nop();
        Rec(c, "s0", "a0");
        c.Lw("t1", 0, "s0").Li("t3", 0x400).Srl("t2", "t1", 21).Bne("t2", "t3", "Out").Andi("t2", "t1", 3).Bnez("t2", "Out").Nop();
        c.Lw("t2", MagicAt, "t1").Lw("t3", 0, "s7").Nop().Bne("t2", "t3", "Out").Lw("s2", DPeople, "s7");
        c.Label("Person").Lhu("a0", 0, "s1").Nop();
        Rec(c, "s0", "a0");
        c.Lhu("t0", 0x36, "s0").Li("t1", Spyro2FlyIn.InertClass).Bne("t0", "t1", "Known").Nop().Jal("Show").Nop();
        c.Label("Known").Jal("Look").Nop().Jal("Talk").Nop();
        c.Addiu("s2", "s2", -1).Bnez("s2", "Person").Addiu("s1", "s1", PersonBytes);
        c.Jal("Message").Nop();
        c.Label("Out").Lw("ra", 52, "sp").Lw("s0", 48, "sp").Lw("s1", 44, "sp").Lw("s2", 40, "sp").Lw("s3", 36, "sp").Lw("s4", 32, "sp").Lw("s5", 28, "sp").Lw("s6", 24, "sp").Lw("s7", 20, "sp");
        c.Jr("ra").Addiu("sp", "sp", 56);

        // ---- Show: a person as the level (re)starts: their look, the line they are at, and their animals.
        c.Label("Show").Addiu("sp", "sp", -32).Sw("ra", 28, "sp").Sw("s3", 24, "sp").Sw("s4", 20, "sp").Sw("s2", 16, "sp");
        c.Lhu("t0", 2, "s1").Lhu("t1", 4, "s1").Move("a0", "s0").Jal("Wear").Nop();
        c.Lw("t2", 0, "s0").Lbu("t3", 8, "s1").Lbu("t7", 12, "s1").Beqz("t3", "ShowOut").Nop();
        // Their orb was won before, in another visit or in this one: only their last line is left.
        c.LuiHi("t4", LevelIndex).LoLoad(0x23, "t4", "t4", LevelIndex).La("t5", SavedOrbs).Addu("t5", "t5", "t4").Lbu("t5", 0, "t5").LuiHi("t6", VisitOrbs).LoLoad(0x24, "t6", "t6", VisitOrbs).Nop();
        c.Or("t5", "t5", "t6").And("t5", "t5", "t3").Beqz("t5", "ShowOpen").Nop();
        c.Ori("t7", "t7", Had | Done).Sb("t7", 12, "s1").Li("t6", 3).Sb("t6", 2, "t2").B("ShowStrays").Sb("zero", 5, "t2");
        // Not yet: they ask (by themself until they have), or are reminded; a task done before Spyro lost a life stays done.
        c.Label("ShowOpen").Andi("t6", "t7", Asked).Sb("t6", 2, "t2").Xori("t6", "t6", 1).Sb("t6", 5, "t2");
        c.Andi("t6", "t7", Done).Beqz("t6", "ShowStrays").Li("t5", 1);
        c.Sb("t5", 5, "t2").LuiHi("t5", TaskMask).LoLoad(0x24, "t6", "t5", TaskMask).Nop().Or("t6", "t6", "t3").LoLoad(0x28, "t6", "t5", TaskMask);
        c.Label("ShowStrays").Lbu("t6", 9, "s1").Li("t5", (int)Count.Touched).Bne("t6", "t5", "ShowOut").Nop();
        c.Lhu("s3", 0x12, "s1").Lhu("s4", 0x10, "s1").La("t5", "List").Sll("s4", "s4", 1).Addu("s4", "s4", "t5");
        // (One found before Spyro lost a life is put away again, and all of them once the task is done or its orb won, in this visit or
        // an earlier one: the game has set them back to how they are on the disc, without a model, and drawing one would stop the game.)
        c.Label("ShowStray").Beqz("s3", "ShowOut").Lhu("t5", 0, "s4").Lbu("t6", 12, "s1").Andi("s2", "t5", 0x8000).Andi("t6", "t6", Had | Done).Or("s2", "s2", "t6").Andi("t5", "t5", 0x7FFF);
        Rec(c, "a0", "t5");
        c.Li("t6", Gone).Bnez("s2", "ShowNext").Sb("t6", 0x48, "a0");
        c.Lhu("t0", 0x14, "s1").Lhu("t1", 0x16, "s1").Jal("Wear").Nop();
        c.Label("ShowNext").Addiu("s3", "s3", -1).B("ShowStray").Addiu("s4", "s4", 2);
        c.Label("ShowOut").Lw("ra", 28, "sp").Lw("s3", 24, "sp").Lw("s4", 20, "sp").Lw("s2", 16, "sp").Jr("ra").Addiu("sp", "sp", 32);

        // ---- Wear(a0 object, t0 free class, t1 the class it looks like): the model, then the game's own setup of an object with one.
        c.Label("Wear").La("t2", ModelTable).Sll("t1", "t1", 2).Addu("t1", "t1", "t2").Lw("t3", 0, "t1").Sll("t4", "t0", 2).Addu("t4", "t4", "t2").Beqz("t3", "WearOut").Li("t5", 0xFF);
        c.Sw("t3", 0, "t4").Sh("t0", 0x36, "a0").Sb("zero", 0x48, "a0").Sb("t5", 0x52, "a0").La("t9", Settle).Jr("t9").Nop();
        c.Label("WearOut").Li("t5", Gone).Jr("ra").Sb("t5", 0x48, "a0");

        // ---- Look: how far a task is; the orb's bit in the level's task mask when it is done. What was done before anybody asked for
        // it counts, but they ask first: the talk after that one is the thanks.
        c.Label("Look").Addiu("sp", "sp", -40).Sw("ra", 36, "sp").Sw("s0", 32, "sp").Sw("s3", 28, "sp").Sw("s4", 24, "sp");
        c.Lbu("t0", 12, "s1").Lbu("t1", 8, "s1").Bnez("s5", "LookOut").Andi("t2", "t0", Done | Had).Beqz("t1", "LookOut").Nop().Bnez("t2", "LookOut").Lbu("t3", 9, "s1").Li("t4", (int)Count.Spoken).Beq("t3", "t4", "LookSum").Nop();
        c.Lhu("s3", 0x12, "s1").Lhu("s4", 0x10, "s1").La("t5", "List").Sll("s4", "s4", 1).Addu("s4", "s4", "t5");
        c.Label("LookLoop").Beqz("s3", "LookSum").Lhu("t5", 0, "s4").Nop().Andi("t6", "t5", 0x8000).Bnez("t6", "LookNext").Nop();
        Rec(c, "s0", "t5");
        c.Lbu("t3", 9, "s1").Li("t4", (int)Count.Touched).Beq("t3", "t4", "LookTouch").Lbu("t6", 0x48, "s0").Nop().Andi("t6", "t6", 0x80).Beqz("t6", "LookNext").Nop().B("LookMark").Nop();
        c.Label("LookTouch").Jal("Touching").Nop().Beqz("v0", "LookNext").Li("t6", Gone).Sb("t6", 0x48, "s0");
        c.LuiHi("t0", Particles).LoLoad(0x23, "t9", "t0", Particles).Li("a0", Spyro2ObjectiveExe.SparkleKind).Li("a1", Spyro2ObjectiveExe.SparkleCount).Beqz("t9", "LookSound").Nop().Li("a3", Spyro2ObjectiveExe.DragonSparkleColour).Jalr("t9").Move("a2", "s0");
        c.Label("LookSound").LuiHi("t0", ModelTable + 4).LoLoad(0x23, "t0", "t0", ModelTable + 4).Nop().Beqz("t0", "LookMark").Nop().Lbu("a0", 4, "t0").Li("t1", 0xFF).Beq("a0", "t1", "LookMark").Move("a1", "s0");
        c.Jal(PlaySound).Move("a2", "zero");
        c.Label("LookMark").Lhu("t5", 0, "s4").Lbu("t6", 11, "s1").Ori("t5", "t5", 0x8000).Sh("t5", 0, "s4").Addiu("t6", "t6", 1).Sb("t6", 11, "s1");
        c.Lbu("t0", 12, "s1").Nop().Andi("t0", "t0", Looked | Asked).Li("t1", Looked | Asked).Bne("t0", "t1", "LookNext").Li("t1", MessageFrames).Sw("t1", DTimer, "s7").Sw("s1", DWho, "s7");
        c.Label("LookNext").Addiu("s3", "s3", -1).B("LookLoop").Addiu("s4", "s4", 2);
        c.Label("LookSum").Lbu("t0", 12, "s1").Lbu("t1", 11, "s1").Lbu("t2", 10, "s1").Ori("t0", "t0", Looked).Sb("t0", 12, "s1").Andi("t3", "t0", Asked).Beqz("t3", "LookOut").Sltu("t3", "t1", "t2").Bnez("t3", "LookOut").Ori("t0", "t0", Done);
        c.Sb("t0", 12, "s1").Lw("s0", 32, "sp").Lbu("t3", 8, "s1").LuiHi("t5", TaskMask).LoLoad(0x24, "t6", "t5", TaskMask).Nop().Or("t6", "t6", "t3").LoLoad(0x28, "t6", "t5", TaskMask);
        c.Lw("t3", 0, "s0").Li("t4", 1).Sb("t4", 5, "t3").Li("t1", MessageFrames).Sw("t1", DTimer, "s7").Sw("s1", DWho, "s7");
        c.Label("LookOut").Lw("ra", 36, "sp").Lw("s0", 32, "sp").Lw("s3", 28, "sp").Lw("s4", 24, "sp").Jr("ra").Addiu("sp", "sp", 40);

        // ---- Touching(s0) -> v0: Spyro is at it (wider than an egg or a dragon: he only has to walk up to it, and
        // many are solid: he may as well land on its back).
        c.Label("Touching").La("t0", Spyro).Lw("t6", 0, "t0");
        for (int axis = 0; axis < 3; axis++)
        {
            int low = axis < 2 ? TouchHalf : Spyro2ObjectiveExe.TouchBelow, span = axis < 2 ? 2 * low : low + TouchHeight;
            c.Lw("t7", 0x0C + 4 * axis, "s0").Nop().Subu("t6", "t6", "t7").Addiu("t6", "t6", low);
            if (axis < 2) c.Sltiu("t6", "t6", span).Beqz("t6", "TouchingNot").Lw("t6", 4 * (axis + 1), "t0"); else c.Jr("ra").Sltiu("v0", "t6", span);
        }
        c.Label("TouchingNot").Jr("ra").Move("v0", "zero");

        // ---- Talk: as the game's own people: Spyro wants to talk, the talk, and back to how they stood.
        c.Label("Talk").Addiu("sp", "sp", -24).Sw("ra", 20, "sp").Lbu("t0", 12, "s1").Nop().Andi("t1", "t0", Talking).Beqz("t1", "TalkIdle").Li("t2", 1);
        c.Beq("s5", "t2", "TalkOut").Nop();
        c.Andi("t0", "t0", 0xFF & ~Talking).Ori("t0", "t0", Asked).Sb("t0", 12, "s1");
        c.Lbu("t3", 0x3D, "s0").Lbu("t4", 0x3F, "s0").Beqz("t3", "TalkOver").Li("t5", 0x72).Sb("t5", 0x40, "s0").Sb("t3", 0x3C, "s0").Sb("t4", 0x3E, "s0").Sb("zero", 0x3D, "s0").Sb("zero", 0x3F, "s0");
        c.Label("TalkOver").Lbu("t1", 8, "s1").Andi("t2", "t0", Done | Had).Beqz("t1", "TalkFriend").Nop().Bnez("t2", "TalkOut").Li("t1", MessageFrames).Sw("t1", DTimer, "s7").B("TalkOut").Sw("s1", DWho, "s7");
        c.Label("TalkFriend").Lbu("t1", 13, "s1").La("t2", "People").Sll("t1", "t1", 5).Addu("t1", "t1", "t2").Li("t3", 1).B("TalkOut").Sb("t3", 11, "t1");
        c.Label("TalkIdle").Bnez("s5", "TalkOut").LuiHi("t1", Airborne).LoLoad(0x23, "t1", "t1", Airborne).Nop().Bnez("t1", "TalkOut").Nop();
        c.Move("a0", "s0").Jal(Wants).Move("a1", "zero").Beqz("v0", "TalkOut").Move("a0", "s0").Lbu("a1", 6, "s1").Jal(Start).Lbu("a2", 7, "s1");
        c.Li("s5", 1).Sw("zero", DTimer, "s7").Lbu("t0", 12, "s1").Nop().Ori("t0", "t0", Talking).Sb("t0", 12, "s1");
        c.Label("TalkOut").Lw("ra", 20, "sp").Nop().Jr("ra").Addiu("sp", "sp", 24);

        // ---- Message: how far the task is, or that it is done, at the bottom of the screen for a while.
        c.Label("Message").Addiu("sp", "sp", -32).Sw("ra", 28, "sp").Lw("t0", DTimer, "s7").Lw("t1", DWho, "s7").Blez("t0", "MessageOut").Nop().Bnez("s5", "MessageOut").Addiu("t0", "t0", -1).Sw("t0", DTimer, "s7");
        c.Lbu("t3", 12, "t1").La("t2", "Texts").Andi("t3", "t3", Done).Bnez("t3", "MessageDone").Nop();
        c.Lhu("a0", 0x18, "t1").Lhu("t4", 0x1A, "t1").Lbu("t5", 11, "t1").Lbu("a1", 14, "t1").Addu("a0", "a0", "t2").Addu("t4", "t4", "t2").Addiu("t5", "t5", '0').B("MessageDraw").Sb("t5", 0, "t4");
        c.Label("MessageDone").Lhu("a0", 0x1C, "t1").Lbu("a1", 15, "t1").Nop().Addu("a0", "a0", "t2");
        c.Label("MessageDraw").Sll("a1", "a1", 1).Li("a2", Spyro2FlyIn.BottomY).Li("a3", Spyro2FlyIn.TextColour).Jal("Text").Sw("zero", 16, "sp");
        c.Label("MessageOut").Lw("ra", 28, "sp").Nop().Jr("ra").Addiu("sp", "sp", 32);
        int areaBytes = Spyro2FlyIn.LetterBytes * Math.Max(longest, 1);
        Spyro2FlyIn.EmitText(c, areaBytes, Math.Max(longest, 1));
        Spyro2FlyIn.EmitTextAreas(c, areaBytes);

        c.Address = at;
        Dictionary<string, uint> labels = [];
        foreach (var (label, index) in c.Labels) labels[label] = at + 4 * (uint)index;
        return (c.Encode(labels), labels["Entry"]);
    }
}
