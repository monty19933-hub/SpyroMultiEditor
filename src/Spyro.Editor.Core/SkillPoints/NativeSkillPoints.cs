using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.SkillPoints;

/// <summary>Skill points in Spyro the Dragon (USA), whole game: one small challenge a level.
/// <list type="bullet">
/// <item>Each level carries its own <see cref="Record"/> (what to do, its words, and what has happened since Spyro came) as the last
/// <see cref="RecordBytes"/> bytes in front of its copy buffer, so a fresh visit starts it anew.</item>
/// <item>The program lies in routines of the executable the game never uses (<see cref="Caves"/>), so levels need no memory for it.
/// It runs once a picture while Spyro plays (<see cref="PlaySite"/>, in front of whatever is called there) and once a picture on the
/// pause screen (<see cref="PauseSite"/>).</item>
/// <item>An earned one is saved in the last of the level's 256 saved-object bits (<see cref="SavedBits"/>), which the memory card, Load
/// Game and New Game already look after; a level that uses its 256th row gets no skill point.</item>
/// <item>It gives a life and shows its name; the pause screen shows the level's, and how many there are.</item>
/// </list></summary>
public static class NativeSkillPoints
{
    public const uint Magic = 0x54504B53;                   // "SKPT"
    public const int RecordBytes = 160, SavedRow = 255;
    // Record offsets.
    internal const int RKind = 4, RCount = 5, RFlags = 6, REnd = 7, RClasses = 8, RGap = 16, RSpot = 20, RReach = 32, RDone = 36, RFailed = 38, RHealth = 39,
        RMask = 40, RLast = 44, RAnchor = 48, RStarted = 56, RLives = 57, RNameX = 58, RName = 60, RHintX = 86, RHint = 88, RRows = 128;
    internal const int FlagUnhurt = 1;

    // Game addresses (USA).
    public const uint PlaySite = 0x8001F008, PauseSite = 0x8001C574, FlushHudText = 0x80018880, DrawWorldAndHud = 0x80019698;
    public const uint SavedBits = 0x80077908, LevelIndex = 0x80075964, Lives = 0x8007582C, Health = 0x80078BBC, State = 0x80078AD0,
        GameState = 0x800757D8, PausePage = 0x800757C8, FrameTicks = 0x800756CC, Mobys = 0x80075828, MobysEnd = 0x80075890, FlightCounts = 0x80078630,
        HudLetters = 0x80075710, WobbleTable = 0x8006CC78, SpyroPosition = 0x80078A58, FlightMode = 0x80075690;
    internal const uint SpawnText = 0x800181AC, Sprintf = 0x80062FD4, Magnitude = 0x800171FC, CopyBuffer = UniversalExeBindings.CopyBufferGlobal;
    /// <summary>Movement states in the air: jump, fall, glide, drop, slow glide.</summary>
    internal const uint AirStates = 1u << 5 | 1u << 6 | 1u << 15 | 1u << 16 | 1u << 23;
    /// <summary>States from here on: drowning, falling out of the level, flying.</summary>
    internal const int GroundStates = 24;
    public const int MessageTicks = 300, MostLives = 99, Levels = 36, FlightKinds = 4;

    /// <summary>How far into the safety margin below the draw buffers (<see cref="UniversalMobyComposer.RamSafetyMargin"/>) a level with its
    /// record may reach: Twilight Harbor as the game has it is 324 bytes in already.</summary>
    private const int MarginUse = 512;

    /// <summary>Unused routines of the executable (nothing calls, jumps to or points at them; see <see cref="NativeExecutableCaves"/>).</summary>
    public static IReadOnlyList<NativeExecutableCaves.Cave> Caves { get; } =
    [
        new(0x80067948, 0x80067B28, nameof(NativeSkillPoints)),
        new(0x80066840, 0x800669C0, nameof(NativeSkillPoints)),
        new(0x8003BED8, 0x8003BFC0, nameof(NativeSkillPoints)),
        new(0x80066C18, 0x80066CD8, nameof(NativeSkillPoints)),
        new(0x80067BC0, 0x80067C7C, nameof(NativeSkillPoints)),
        new(0x80069378, 0x80069420, nameof(NativeSkillPoints)),
        new(0x8005F4A0, 0x8005F53C, nameof(NativeSkillPoints)),
        new(0x8005C62C, 0x8005C6C8, nameof(NativeSkillPoints)),
    ];

    // The game's letters: a step to the next, their depth, and what the words' first letters look like (as the pause menu's).
    internal const int LetterStep = 0x12, LetterDepth = 0x1100, SmallStep = 0x0F, SmallDepth = 0x1700, NormalStyle = 0xB, ScreenMiddle = 256;

    /// <summary>Where the words' first letter goes, so that they stand in the middle. The game's own spacing: a word's first letter
    /// and digits take <paramref name="step"/>, the smaller letters after it 2 less, a space three quarters of that.</summary>
    internal static int Left(string text, int step)
    {
        int width = 0, last = 0; bool big = true;
        foreach (char c in text)
        {
            if (c == ' ') { width += last = (step - 2) * 3 / 4; big = true; continue; }
            width += last = big || c is '!' or '?' ? step : step - 2;
            big = char.IsAsciiDigit(c);
        }
        return ScreenMiddle - (width - last) / 2;
    }

    /// <summary>A level's record. <paramref name="rows"/>: the level's objects that count for a <see cref="SkillPointKind.Defeat"/>.</summary>
    public static byte[] Record(SkillPoint point, IReadOnlyList<int> rows)
    {
        if (point.Problem() is { } wrong) throw new InvalidDataException($"The skill point \"{point.Name}\" can't be used: {wrong}.");
        byte[] r = new byte[RecordBytes];
        BinaryPrimitives.WriteUInt32LittleEndian(r, Magic);
        r[RKind] = (byte)point.Kind; r[RCount] = (byte)point.Count; r[RFlags] = (byte)(point.Unhurt ? FlagUnhurt : 0);
        r[REnd] = (byte)(point.EndState < 0 ? 0xFF : point.EndState);
        for (int i = 0; i < FlightKinds; i++) BinaryPrimitives.WriteUInt16LittleEndian(r.AsSpan(RClasses + 2 * i), (ushort)(point.Kind == SkillPointKind.Flight && (point.Only < 0 || point.Only == i) ? 8 : 0));
        if (rows.Count > SkillPoint.MaxCount || rows.Any(i => i is < 0 or > 255)) throw new InvalidDataException("A skill point counts at most 32 of a level's first 256 objects.");
        foreach (int i in rows) r[RRows + i / 8] |= (byte)(1 << i % 8);
        BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(RGap), point.Seconds * 60);
        BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(RSpot), point.Spot.X);
        BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(RSpot + 4), point.Spot.Y);
        BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(RSpot + 8), point.Spot.Z);
        BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(RReach), point.Kind == SkillPointKind.Glide ? point.Distance : point.Radius);
        r[RHealth] = 0xFF;
        BinaryPrimitives.WriteInt16LittleEndian(r.AsSpan(RNameX), (short)Left(point.Name, LetterStep));
        BinaryPrimitives.WriteInt16LittleEndian(r.AsSpan(RHintX), (short)Left(point.Hint, SmallStep));
        Encoding.ASCII.GetBytes(point.Name).CopyTo(r, RName);
        Encoding.ASCII.GetBytes(point.Hint).CopyTo(r, RHint);
        return r;
    }

    /// <summary>The program: its blocks placed in the caves. <paramref name="bits"/>: for each of the game's 36 places the saved bit of
    /// its level that says its skill point is earned (0: it has none).
    /// <paramref name="play"/> and <paramref name="pause"/> are what the two call sites called before.</summary>
    public static (IReadOnlyList<(uint Address, uint[] Words)> Code, IReadOnlyDictionary<string, uint> Labels) Program(IReadOnlyList<byte> bits, uint play, uint pause)
    {
        var asm = new NativeCaveAssembler();
        const string Zero = "zero";

        // Every picture in play.
        var c = asm.Code("play");
        c.Label("Play").Addiu("sp", "sp", -40).Sw("ra", 36, "sp").Sw("s0", 32, "sp");
        c.LuiHi("t0", FrameTicks).LoLoad(0x23, "t0", "t0", FrameTicks).La("t2", "Data").Lw("t1", 0, "t2").Nop().Addu("t1", "t1", "t0").Sw("t1", 0, "t2");
        c.Jal("Find").Nop().Beqz("v0", "Shown").Move("s0", "v0");
        c.Jal("Earned").Nop().Bnez("v0", "Shown").Nop();
        // Hurt since he came? (the first look at his health only remembers it)
        c.LuiHi("t0", Health).LoLoad(0x23, "t0", "t0", Health).Lbu("t1", RHealth, "s0").Li("t2", 0xFF);
        c.Slti("t3", "t0", 0).Beqz("t3", "Alive").Nop().Move("t0", Zero);
        c.Label("Alive").Beq("t1", "t2", "Unhurt").Sltu("t3", "t0", "t1").Beqz("t3", "Unhurt").Li("t2", 1).Sb("t2", RFailed, "s0");
        c.Label("Unhurt").Sb("t0", RHealth, "s0");
        c.Lbu("t0", RFlags, "s0").Lbu("t1", RFailed, "s0").Andi("t0", "t0", FlagUnhurt).And("t0", "t0", "t1").Bnez("t0", "Shown").Nop();
        c.Lbu("t0", RKind, "s0").Li("t1", (int)SkillPointKind.Defeat).Bne("t0", "t1", "NotDefeat").Li("t1", (int)SkillPointKind.Flight);
        c.Jal("Defeat").Nop().B("Decide").Nop();
        c.Label("NotDefeat").Bne("t0", "t1", "NotFlight").Nop();
        // The flight's four counts, each as asked.
        c.La("t0", FlightCounts).Move("t1", "s0").Addiu("t2", "s0", 2 * FlightKinds).Move("v0", Zero);
        c.Label("Kinds").Lhu("t3", RClasses, "t1").Lw("t4", 0, "t0").Addiu("t1", "t1", 2).Bne("t3", "t4", "Decide").Addiu("t0", "t0", 4).Bne("t1", "t2", "Kinds").Nop();
        c.B("Decide").Li("v0", 1);
        c.Label("NotFlight").Jal("Spot").Nop();
        c.Label("Decide").Beqz("v0", "Shown").Nop().Jal("Award").Nop();
        c.Label("Shown").Jal("Message").Nop();
        c.Lw("s0", 32, "sp").Lw("ra", 36, "sp").J(play).Addiu("sp", "sp", 40);

        // v0 = the level's record (0: none).
        c = asm.Code("find");
        c.Label("Find").LuiHi("v0", CopyBuffer).LoLoad(0x23, "v0", "v0", CopyBuffer).Lui("t1", unchecked((int)(Magic >> 16)));
        c.Srl("t0", "v0", 23).Li("t2", 0x100).Bne("t0", "t2", "FindNone").Ori("t1", "t1", unchecked((int)(Magic & 0xFFFF)));
        c.Addiu("v0", "v0", -RecordBytes).Lw("t0", 0, "v0").Nop().Bne("t0", "t1", "FindNone").Nop();
        // A life lost brings the level's creatures back, so everything starts anew.
        c.LuiHi("t0", Lives).LoLoad(0x23, "t0", "t0", Lives).Lbu("t1", RLives, "v0").Nop().Sltu("t1", "t0", "t1").Beqz("t1", "FindDone").Sb("t0", RLives, "v0");
        c.Lui("t0", unchecked((short)0xFF00)).Sw("t0", RDone, "v0").Sw(Zero, RMask, "v0").Jr("ra").Sb(Zero, RStarted, "v0");
        c.Label("FindNone").Move("v0", Zero);
        c.Label("FindDone").Jr("ra").Nop();
        c = asm.Code("earned");
        // v0 = whether this level's is earned already, v1 = where that is saved, a2 = its bit there. "Saved": the same for level a1.
        c.Label("Earned").LuiHi("a1", LevelIndex).LoLoad(0x23, "a1", "a1", LevelIndex);
        c.Label("Saved").La("v0", "Bits").Addu("v0", "v0", "a1").Lbu("v0", 0, "v0").Sll("v1", "a1", 5).Beqz("v0", "NoneThere").Srl("a0", "v0", 3).Addu("v1", "v1", "a0");
        c.La("a0", SavedBits).Addu("v1", "v1", "a0").Andi("v0", "v0", 7).Li("a2", 1).Sllv("a2", "a2", "v0").Lbu("v0", 0, "v1").Nop();
        c.Label("NoneThere").Jr("ra").And("v0", "v0", "a2");

        // The level's objects that count (a bit for each row): how many have gone (state 0x80 or more), one after another in time when that is asked.
        c = asm.Code("defeat");
        c.Label("Defeat").LuiHi("t0", Mobys).LoLoad(0x23, "t0", "t0", Mobys).LuiHi("t9", MobysEnd).LoLoad(0x23, "t9", "t9", MobysEnd);
        c.Li("t1", 1).Move("t2", Zero).Move("t3", Zero).Lw("t8", RMask, "s0").Move("t6", Zero).Move("a1", "s0");
        c.Label("Row").Sltu("t4", "t0", "t9").Beqz("t4", "Counted").Andi("t5", "t6", 31).Bnez("t5", "SameWord").Addiu("t6", "t6", 1).Lw("a2", RRows, "a1").Addiu("a1", "a1", 4);
        c.Label("SameWord").Andi("t5", "a2", 1).Srl("a2", "a2", 1).Beqz("t5", "NextRow").Lbu("t4", 0x48, "t0");
        c.Lbu("t7", REnd, "s0").And("t5", "t8", "t1").Beq("t4", "t7", "Gone").Sltiu("t4", "t4", 0x80).Bnez("t4", "Stands").Nop();
        c.Label("Gone").Or("t2", "t2", "t1").Bnez("t5", "Stands").Nop().Addiu("t3", "t3", 1);
        c.Label("Stands").Sll("t1", "t1", 1);
        c.Label("NextRow").B("Row").Addiu("t0", "t0", 0x58);
        c.Label("Counted").J("Count").Nop();
        c = asm.Code("count");
        c.Label("Count").Sw("t2", RMask, "s0").Lbu("t4", RStarted, "s0").Li("t5", 1).Sb("t5", RStarted, "s0").Bnez("t4", "Began").Lw("t6", RGap, "s0");
        c.Move("t3", Zero);                                                                                // gone before he came
        c.Label("Began").Lhu("t7", RDone, "s0").Beqz("t6", "Add").Move("v0", Zero).Beqz("t3", "NotYet").Nop();
        c.La("t0", "Data").Lw("t0", 0, "t0").Lw("t1", RLast, "s0").Sw("t0", RLast, "s0").Subu("t1", "t0", "t1").Sltu("t1", "t6", "t1").Beqz("t1", "Add").Nop().Move("t7", Zero);
        c.Label("Add").Addu("t7", "t7", "t3").Sh("t7", RDone, "s0").Lbu("t0", RCount, "s0").Nop().Sltu("v0", "t7", "t0");
        c.Jr("ra").Word(0x38420001);                                                                      // xori v0, v0, 1
        c.Label("NotYet").Jr("ra").Nop();

        // A long way through the air, or a place reached.
        c = asm.Code("spot");
        c.Label("Spot").Addiu("sp", "sp", -40).Sw("ra", 32, "sp");
        c.LuiHi("t0", State).LoLoad(0x23, "t0", "t0", State).Lui("t1", unchecked((int)(AirStates >> 16))).Ori("t1", "t1", unchecked((int)(AirStates & 0xFFFF)));
        c.Srlv("t1", "t1", "t0").Andi("t1", "t1", 1).Sltiu("t2", "t0", GroundStates).Beqz("t2", "Lost").La("t5", SpyroPosition);
        c.Bnez("t1", "SpotOut").Move("v0", Zero).Lbu("t3", RKind, "s0").Li("t4", (int)SkillPointKind.Place).Bne("t3", "t4", "Glide").Nop().J("AtPlace").Nop();
        // On the ground: how far from where he stood last? He counts as landed only here, so that nothing is earned on the way into the sea.
        c.Label("Glide").Lbu("t2", RStarted, "s0").Lw("t6", 0, "t5").Lw("t7", 4, "t5").Lw("t0", RAnchor, "s0").Lw("t1", RAnchor + 4, "s0").Sw("t6", RAnchor, "s0").Sw("t7", RAnchor + 4, "s0");
        c.Li("t3", 1).Beqz("t2", "SpotOut").Sb("t3", RStarted, "s0").Subu("t0", "t6", "t0").Subu("t1", "t7", "t1").Sra("t0", "t0", 4).Sra("t1", "t1", 4);
        c.Sw("t0", 16, "sp").Sw("t1", 20, "sp").Sw(Zero, 24, "sp").Addiu("a0", "sp", 16).Jal(Magnitude).Move("a1", Zero);
        c.Lw("t0", RReach, "s0").B("SpotOut").Sltu("v0", "t0", "v0");
        c.Label("Lost").Sb(Zero, RStarted, "s0").Move("v0", Zero);
        c.Label("SpotOut").Lw("ra", 32, "sp").Nop().Jr("ra").Addiu("sp", "sp", 40);
        c = asm.Code("place");
        c.Label("AtPlace");
        for (int i = 0; i < 3; i++) c.Lw("t0", 4 * i, "t5").Lw("t1", RSpot + 4 * i, "s0").Sra("t0", "t0", 4).Subu("t0", "t0", "t1").Sw("t0", 16 + 4 * i, "sp");
        c.Addiu("a0", "sp", 16).Jal(Magnitude).Li("a1", 1).Lw("t0", RReach, "s0").J("SpotOut").Sltu("v0", "v0", "t0");

        // Earned: saved, a life, and its name for a while (kept here: a flight leaves its level at once).
        c = asm.Code("award");
        c.Label("Award").Addiu("sp", "sp", -24).Sw("ra", 16, "sp").Jal("Earned").Nop();
        c.Lbu("t0", 0, "v1").Nop().Or("t0", "t0", "a2").Sb("t0", 0, "v1");
        c.LuiHi("t1", Lives).LoLoad(0x23, "t0", "t1", Lives).Nop().Slti("t2", "t0", MostLives).Addu("t0", "t0", "t2").LoLoad(0x2B, "t0", "t1", Lives);
        c.La("t0", "Data").Li("t1", MessageTicks).Sw("t1", 4, "t0").Lh("t1", RNameX, "s0").Li("t2", 24).Sw("t1", 8, "t0");
        c.Label("CopyName").Addu("t3", "s0", "t2").Lw("t4", RName, "t3").Addu("t3", "t0", "t2").Sw("t4", 12, "t3").Bnez("t2", "CopyName").Addiu("t2", "t2", -4);
        c.Lui("a0", unchecked((short)0x8007)).Lw("a0", 0x61D4, "a0").Li("a2", 16).Lbu("a0", AwardSound, "a0").Move("a1", Zero).Jal(NativeSwimming.PlaySound).Move("a3", Zero);
        c.Lw("ra", 16, "sp").Nop().Jr("ra").Addiu("sp", "sp", 24);

        // The words over the game while they last, each letter swaying.
        c = asm.Code("message");
        c.Label("Message").La("t0", "Data").Lw("t1", 4, "t0").LuiHi("t2", FrameTicks).LoLoad(0x23, "t2", "t2", FrameTicks);
        c.Beqz("t1", "NoMessage").Subu("t1", "t1", "t2").Slti("t2", "t1", 0).Beqz("t2", "StillOn").Nop().Move("t1", Zero);
        c.Label("StillOn").Sw("t1", 4, "t0").Addiu("sp", "sp", -32).Sw("ra", 28, "sp").Sw("s0", 24, "sp");
        c.LuiHi("s0", HudLetters).LoLoad(0x23, "s0", "s0", HudLetters);
        c.La("a0", "Earned text").Li("a1", Left(EarnedText, LetterStep)).Jal("Words").Li("a2", 44);
        c.La("a0", "Data", 12).Lw("a1", -4, "a0").Jal("Words").Li("a2", 66);
        // Letters are put down from here on, lower and lower.
        c.LuiHi("t9", HudLetters).LoLoad(0x23, "t9", "t9", HudLetters).La("t8", "Data").Lw("t8", 0, "t8").La("t7", WobbleTable);
        c.Label("Sway").Addiu("s0", "s0", -0x58).Sltu("t0", "s0", "t9").Bnez("t0", "Swayed").Sll("t0", "t8", 1).Andi("t0", "t0", 0x1FE).Addu("t0", "t0", "t7").Lh("t0", 0, "t0");
        c.Addiu("t8", "t8", 12).Sra("t0", "t0", 8).B("Sway").Sb("t0", 0x46, "s0");
        c.Label("Swayed").Jal(FlushHudText).Nop();
        c.Lw("s0", 24, "sp").Lw("ra", 28, "sp").Nop().Jr("ra").Addiu("sp", "sp", 32);
        c.Label("NoMessage").Jr("ra").Nop();
        // a0 the text, a1 its left end, a2 its height: the pause menu's letters (small ones: WordsSmall).
        c = asm.Code("words");
        c.Label("WordsSmall").Li("a3", SmallStep).B("WordsAt").Li("t0", SmallDepth);
        c.Label("Words").Li("a3", LetterStep).Li("t0", LetterDepth);
        c.Label("WordsAt").Addiu("sp", "sp", -56).Sw("ra", 52, "sp").Sw("a1", 24, "sp").Sw("a2", 28, "sp").Sw("t0", 32, "sp");
        c.Addiu("t1", "a3", -2).Li("t2", 1).Sw("t1", 36, "sp").Sw("t2", 40, "sp").Addiu("t0", "t0", 0x300).Sw("t0", 44, "sp").Li("t0", NormalStyle).Sw("t0", 16, "sp");
        c.Addiu("a1", "sp", 24).Jal(SpawnText).Addiu("a2", "sp", 36);
        c.Lw("ra", 52, "sp").Nop().Jr("ra").Addiu("sp", "sp", 56);

        // The pause screen: the level's skill point, what to do for it, and how many are earned.
        c = asm.Code("pause");
        c.Label("Pause").Addiu("sp", "sp", -72).Sw("ra", 68, "sp").Sw("s0", 64, "sp");
        c.LuiHi("t0", GameState).LoLoad(0x23, "t0", "t0", GameState).Li("t1", 2).Bne("t0", "t1", "PauseOut").LuiHi("t0", PausePage);
        c.LoLoad(0x23, "t0", "t0", PausePage).Nop().Bnez("t0", "PauseOut").Nop();
        c.Jal("Find").Nop().Beqz("v0", "Total").Move("s0", "v0");
        c.Lh("a1", RNameX, "s0").Addiu("a0", "s0", RName).Jal("Words").Li("a2", 192);
        c.Jal("Earned").Nop().Lh("a1", RHintX, "s0").Beqz("v0", "Hint").Addiu("a0", "s0", RHint);
        c.La("a0", "Done text").Li("a1", Left(DoneText, SmallStep));
        c.Label("Hint").Jal("WordsSmall").Li("a2", 212);
        c.Label("Total").J("Count up").Nop();
        c.Label("PauseOut").Lw("s0", 64, "sp").Lw("ra", 68, "sp").J(pause).Addiu("sp", "sp", 72);
        c = asm.Code("total");
        c.Label("Count up").Li("a1", Levels - 1).Move("t7", Zero);
        c.Label("AddUp").Jal("Saved").Nop().Sltu("v0", Zero, "v0").Addu("t7", "t7", "v0").Bnez("a1", "AddUp").Addiu("a1", "a1", -1);
        c.Move("a2", "t7").Addiu("a0", "sp", 24).La("a1", "Total text").Jal(Sprintf).Li("a3", bits.Count(b => b != 0));
        c.Addiu("a0", "sp", 24).Li("a1", Left(TotalText.Replace("%d", "10"), SmallStep)).Jal("WordsSmall").Li("a2", 57);
        c.J("PauseOut").Nop();

        // Data: the clock (ticks played), the words' time left, the name's left end and the name.
        asm.Data("data").Label("Data").Bytes(new byte[12 + 28]);
        asm.Data("bits").Label("Bits").Bytes([.. Enumerable.Range(0, Levels).Select(i => i < bits.Count ? bits[i] : (byte)0)]);
        asm.Data("texts").Label("Earned text").Bytes(Encoding.ASCII.GetBytes(EarnedText + "\0")).Label("Total text").Bytes(Encoding.ASCII.GetBytes(TotalText + "\0"))
            .Label("Done text").Bytes(Encoding.ASCII.GetBytes(DoneText + "\0"));

        var labels = asm.Place(Caves);
        return ([.. asm.Blocks.Select(b => (b.Address, b.Encode(labels)))], labels);
    }

    private static int Off(uint address) => checked((int)(address - UniversalExeBindings.ExeBase));
    private static uint Word(ReadOnlySpan<byte> exe, uint address) => BinaryPrimitives.ReadUInt32LittleEndian(exe[Off(address)..]);
    private static uint? CallAt(ReadOnlySpan<byte> exe, uint site) =>
        Word(exe, site) >> 26 == 3 && Word(exe, site + 4) == 0 ? 0x80000000 | (Word(exe, site) & 0x03FFFFFF) << 2 : null;

    /// <summary>Whether the game has the program already.</summary>
    public static bool Installed(ReadOnlySpan<byte> exe) => CallAt(exe, PauseSite) is { } to && Caves.Any(c => to >= c.Start && to < c.End);

    /// <summary>The program in the executable (<paramref name="bits"/> as <see cref="Program"/>).</summary>
    internal static void InstallProgram(byte[] exe, IReadOnlyList<byte> bits)
    {
        if (Installed(exe)) throw new InvalidDataException("The game has skill points already.");
        if (Word(exe, SpawnText) != 0x27BDFFD0 || Word(exe, Magnitude) != 0xC8890000 || Word(exe, FlushHudText) != 0x3C048007 ||
            CallAt(exe, PlaySite) is not { } play || CallAt(exe, PauseSite) is not { } pause || Convert.ToHexStringLower(SHA256.HashData(CaveBytes(exe))) != CavesSha256)
            throw new InvalidDataException("The game's program is not the USA game's, so it can't have skill points.");
        var (code, labels) = Program(bits, play, pause);
        foreach (var (address, words) in code)
            for (int i = 0; i < words.Length; i++) BinaryPrimitives.WriteUInt32LittleEndian(exe.AsSpan(Off(address) + 4 * i), words[i]);
        BinaryPrimitives.WriteUInt32LittleEndian(exe.AsSpan(Off(PlaySite)), UniversalMips.EncodeJ(3, labels["Play"]));
        BinaryPrimitives.WriteUInt32LittleEndian(exe.AsSpan(Off(PauseSite)), UniversalMips.EncodeJ(3, labels["Pause"]));
    }

    private static byte[] CaveBytes(byte[] exe) => [.. Caves.SelectMany(c => exe.AsSpan(Off(c.Start), c.Length).ToArray())];
    /// <summary>The unused routines as the USA game has them.</summary>
    private const string CavesSha256 = "9ee1b22cd4d6ef050793d8dfb773049ff3f5faf47c4b5fc39c45643338191f64";

    /// <summary>A level with its record: its new overlay, with its copy buffer in <paramref name="exe"/> behind it. Null (and
    /// <paramref name="why"/>) when it can't have one. <paramref name="bit"/>: which of the level's 256 saved bits says it is earned:
    /// the last one none of its objects uses.</summary>
    internal static byte[]? InstallLevel(byte[] exe, int levelId, byte[] overlay, byte[] levelData, SkillPoint point, out byte bit, out string why)
    {
        why = ""; bit = 0;
        var bindings = UniversalExeBindings.Read(exe, levelId);
        var ov = new UniversalOverlay(overlay, bindings);
        var data = new UniversalLevelData(levelData);
        int count = data.Scene().RowCount;
        HashSet<int> taken = NativeMobySaveMap.Rows(overlay, ov.Update) is { } map ? [.. map.Select(m => (int)m)] : [.. Enumerable.Range(0, count)];
        bit = (byte)Enumerable.Range(0, SavedRow + 1).LastOrDefault(b => !taken.Contains(b));
        if (count > SavedRow || bit == 0) { why = "too many objects"; return null; }
        int[] rows = point.Kind == SkillPointKind.Defeat ? [.. SkillPointPicker.Rows(data).Select((r, i) => (r.Class, i)).Where(r => point.Classes.Contains(r.Class)).Select(r => r.i).Take(SkillPoint.MaxCount)] : [];
        if (point.Kind == SkillPointKind.Defeat && rows.Length < point.Count) { why = "what it asks for is gone"; return null; }
        uint start = (ov.CopyBuffer + 15) & ~15u, copy = start + RecordBytes;
        if (!GameRam.HasRoomFor(levelId, data, ov.CopyBuffer, copy, MarginUse)) { why = "no memory to spare"; return null; }
        byte[] bytes = new byte[UniversalLevelData.Align(checked((int)(copy - UniversalOverlay.Base)), 0x800)];
        overlay.AsSpan(0, checked((int)(ov.CopyBuffer - UniversalOverlay.Base))).CopyTo(bytes);
        Record(point, rows).CopyTo(bytes, checked((int)(start - UniversalOverlay.Base)));
        UniversalExeBindings.Patch(exe, bindings[UniversalExeBindings.CopyBufferGlobal], copy);
        GameRam.Current?.AddedByChoice(levelId, (long)UniversalMobyComposer.RuntimeEnd(data, copy) - UniversalMobyComposer.RuntimeEnd(data, ov.CopyBuffer), inMargin: true);
        return bytes;
    }

    // ---- Setting (an export scope, opened by Create BIN with the project's setting) ----
    private static Scope? s_scope;
    public static bool Enabled => Volatile.Read(ref s_scope) is { On: true };
    /// <summary>Skill points in the games made while this is open.</summary>
    public static Scope Use(bool on) => new(on);
    public sealed class Scope : IDisposable
    {
        private readonly Scope? _previous;
        internal bool On { get; }
        internal List<string> LevelsWithout { get; } = [];
        internal Dictionary<int, SkillPoint> Chosen { get; } = [];
        /// <summary>By level and class number: which class of the game an object brought in from another level is.</summary>
        internal System.Collections.Concurrent.ConcurrentDictionary<(string Level, int Class), int> BroughtIn { get; } = [];
        internal Scope(bool on) { On = on; _previous = Interlocked.Exchange(ref s_scope, this); }
        public void Dispose() => Interlocked.CompareExchange(ref s_scope, _previous, this);
    }
    /// <summary>Levels of the export in progress that can't have one, each with why.</summary>
    public static IReadOnlyList<string> CurrentLevelsWithout => Volatile.Read(ref s_scope)?.LevelsWithout ?? [];
    /// <summary>What Create BIN says about levels without one (nothing when every level has one).</summary>
    public static string WithoutNote(IReadOnlyCollection<string> levels) => levels.Count == 0 ? "" : $" No skill point in {string.Join(", ", levels)}.";
    /// <summary>By level number: the skill points of the export in progress.</summary>
    public static IReadOnlyDictionary<int, SkillPoint> CurrentSkillPoints => Volatile.Read(ref s_scope)?.Chosen ?? [];

    /// <summary>Told by the object writer: which of the game's classes the numbers in a level it wrote stand for.</summary>
    internal static void NoteClasses(string levelKey, IEnumerable<(int Class, int Original)> classes)
    {
        if (Volatile.Read(ref s_scope) is not { On: true } scope) return;
        foreach (var (c, original) in classes) scope.BroughtIn[(levelKey.ToLowerInvariant(), c)] = original;
    }

    /// <summary>The export step, after everything else that changes the levels' code: every level gets its skill point
    /// (<see cref="SkillPointPicker"/>), then the executable the program. Nothing happens with the setting off.</summary>
    /// <param name="original">The game's own WAD entries.</param>
    public static void ApplyForExport(IDictionary<int, byte[]> replacements, Func<int, byte[]> entryBytes, byte[] exe, IEnumerable<LevelDefinition> levels, Func<int, byte[]> original)
    {
        if (Volatile.Read(ref s_scope) is not { On: true } scope || Installed(exe)) return;
        scope.LevelsWithout.Clear(); scope.Chosen.Clear();
        HashSet<string> names = []; byte[] bits = new byte[Levels];
        byte[] Current(int entry) => replacements.TryGetValue(entry, out var bytes) ? bytes : entryBytes(entry);
        // The game's own first: a level made anew takes a name they leave.
        foreach (var level in levels.Where(l => l.SourceWadEntry >= 1 && (l.LevelId / 10 - 1) * 6 + l.LevelId % 10 is >= 0 and < Levels)
            .OrderBy(l => Current(l.SourceWadEntry).AsSpan().SequenceEqual(original(l.SourceWadEntry)) ? 0 : 1).ThenBy(l => l.LevelId))
        {
            var data = new UniversalLevelData(Current(level.SourceWadEntry));
            bool retail = SkillPointCatalog.Original.ContainsKey(level.LevelId);
            var point = SkillPointPicker.For(level.LevelId, data, retail ? new UniversalLevelData(original(level.SourceWadEntry)) : null,
                c => scope.BroughtIn.TryGetValue((level.Key.ToLowerInvariant(), c), out int known) ? known : c, names);
            string why = "nothing in it makes one";
            if (point != null && InstallLevel(exe, level.LevelId, Current(level.SourceWadEntry - 1), data.Bytes, point, out byte bit, out why) is { } added)
            { replacements[level.SourceWadEntry - 1] = added; bits[(level.LevelId / 10 - 1) * 6 + level.LevelId % 10] = bit; scope.Chosen[level.LevelId] = point; }
            else scope.LevelsWithout.Add($"{level.DisplayName} ({why})");
        }
        if (scope.Chosen.Count > 0) InstallProgram(exe, bits);
    }

    internal const string EarnedText = "SKILL POINT!", TotalText = "SKILL POINTS %d OF %d", DoneText = "DONE!";
    internal const int AwardSound = 0x23;
}
