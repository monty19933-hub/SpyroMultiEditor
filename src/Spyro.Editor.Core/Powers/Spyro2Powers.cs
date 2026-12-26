using System.Buffers.Binary;
using System.Text.Json;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.Core.Powers;

/// <summary>Power-ups and power shrines in Spyro 2: Ripto's Rage! (USA), on the game's own power-up gate.
/// <para><b>The gate</b> (class 460; measured 2026-11-22, see docs/research/power-ups-20261122.md): its own data holds
/// the power at +0x60 (0 invincibility, 1 supercharge, 2 superfly, 3 superflame, 7 superfreeze, 10 superflame for good;
/// 6 and anything past 10 do nothing), how long at +0x58 (in the game's ticks, 60 a second) and how many enemies Spyro
/// must have defeated in the level at +0x64. It lights once the level's count of defeated enemies (0x80066EFC, the
/// remembered ones included) reaches that number, and gives its power when Spyro passes through it. Its code is
/// compiled into every ground level's program; the editor brings it with the gate (<see cref="Spyro2ObjectImport"/>)
/// from Dragon Shores (object 99: the smallest gate: no trails, 13.5 KB in all).</para>
/// <para><b>Spyro's power timers</b> (every level): superfly 0x8006A1B8 on + 0x8006A1B4 time (its ceiling 0x8006A0F0 from
/// the per-level table 0x800601B4), invincibility 0x8006A1C4, superflame 0x8006A1C8, ice breath 0x8006A1CC; the
/// executable keeps invincibility up while the byte 0x800698B8 is set and gives superflame while 0x800698BB is set
/// (Dragon Shores' reward for everything). Ice breath and supercharge need code only Cloud Temples / Idol Springs,
/// Hurricos and Robotica Farms have (elsewhere the game stopped).</para>
/// <para><b>Shrines</b>: a gate whose power is <see cref="ShrineType"/> + the power (inert for the game's own code) and
/// whose enemies are 0, its +0x58 naming one of the game's requirement sets. The editor's program (in every level's
/// overlay, after the update: <see cref="AddToOverlay"/>) keeps a shrine dark until the game's counts reach its set, then
/// lets it light; Spyro walking into a lit shrine sets the power's bit in <see cref="PowerBits"/> — a byte the memory
/// card saves (the orb bits' block, 0x80069FD0 + level, has room for 32 levels and the game has 29; this is level 31's)
/// — with sparkles and the gem's sound. Every frame the program keeps the powers whose bits are set: superflame and
/// invincibility through the game's own flags, superfly by keeping its timer full.</para></summary>
public static class Spyro2Powers
{
    public const int GateClass = 460;
    public const int DonorLevel = 27, DonorIndex = 99;
    /// <summary>Sunny Beach's metal box (class 186, its object 9): only superflame breaks it (Advisor Gromit's turtles are
    /// boxed in these); normal flame and a charge bounce off.</summary>
    public const int MetalBoxClass = 186, MetalBoxLevel = 6, MetalBoxIndex = 9;
    public const string MetalBoxName = "Metal box (only superflame or a supercharge breaks it)";

    public static bool IsMetalBox(Spyro2ImportedObject o) => o.SourceLevel == MetalBoxLevel && o.SourceIndex == MetalBoxIndex;

    /// <summary>Adds Sunny Beach's metal box to a level's brought objects.</summary>
    public static Spyro2ImportedObject AddMetalBox(Spyro2ImportEdits imports, Primitives.Vector3f position, int heading) =>
        imports.Add(Spyro2Levels.All[MetalBoxLevel], MetalBoxIndex, position, heading);
    /// <summary>Own data words (index = byte offset / 4).</summary>
    public const int TimeWord = 0x58 / 4, PowerWord = 0x60 / 4, EnemiesWord = 0x64 / 4;
    public const int ShrineType = 0x40;
    public const int TicksPerSecond = 60;
    public const int MaxEnemies = 99, MaxSeconds = 600;

    // Game addresses (USA).
    public const uint PowerBits = 0x80069FEF;
    public const uint Objects = 0x80066F14, Level = 0x80066F54, Spyro = 0x80069FF0, GameState = 0x800681C8, ParticleGlobal = 0x800670FC,
        ModelTable = 0x80068C94, PlaySound = 0x80050720, Bits = 0x8006AC84, LevelGems = 0x8006AC04, OrbCount = 0x8006702C, TalismanCount = 0x80067108;
    public const uint SuperflameFlag = 0x800698BB, InvincibleFlag = 0x800698B8, SuperflyOn = 0x8006A1B8, SuperflyTime = 0x8006A1B4,
        SuperflyCeiling = 0x8006A0F0, CeilingTable = 0x800601B4, Defeated = 0x80066EFC;
    public const uint InvincibleTime = 0x8006A1C4, SuperflameTime = 0x8006A1C8, SuperfreezeTime = 0x8006A1CC;
    public const int Levels = 29;
    /// <summary>Touch box of a lit shrine: Spyro within this many units across, and from below to above it.</summary>
    public const int TouchHalf = 520, TouchBelow = 600, TouchAbove = 1600;

    /// <summary>The gate's power number for a kind (temporary).</summary>
    public static int GateType(PowerKind kind) => kind switch
    {
        PowerKind.Invincibility => 0, PowerKind.Supercharge => 1, PowerKind.Superfly => 2, PowerKind.Superflame => 3, PowerKind.Superfreeze => 7,
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    public static PowerKind? KindOfType(int type) => type switch
    {
        0 => PowerKind.Invincibility, 1 => PowerKind.Supercharge, 2 => PowerKind.Superfly, 3 => PowerKind.Superflame, 7 => PowerKind.Superfreeze,
        10 => PowerKind.Superflame, _ => null,
    };

    /// <summary>The bit a power has in <see cref="PowerBits"/> (and the shrine type's offset).</summary>
    public static int Bit(PowerKind kind) => (int)kind;

    /// <summary>How long the game's own gates of a kind last (seconds): superfly 25 (Glimmer), superflame 30 (Scorch), ice
    /// breath 33 (Cloud Temples); invincibility 20 (none placed by the game; the editor's choice).</summary>
    public static int DefaultSeconds(PowerKind kind) => kind switch
    {
        PowerKind.Superfly => 25, PowerKind.Superflame => 30, PowerKind.Superfreeze => 33, PowerKind.Invincibility => 20, _ => 0,
    };

    /// <summary>The own data words of a power-up gate.</summary>
    public static Dictionary<int, int> GateWords(PowerKind kind, int seconds, int enemies) => new()
    {
        [PowerWord] = GateType(kind),
        [TimeWord] = kind == PowerKind.Supercharge ? 0 : Math.Clamp(seconds, 1, MaxSeconds) * TicksPerSecond,
        [EnemiesWord] = Math.Clamp(enemies, 0, MaxEnemies),
    };

    /// <summary>The own data words of a shrine (its requirement set's number is filled in at Create BIN: <see cref="Prepare"/>).</summary>
    public static Dictionary<int, int> ShrineWords(PowerKind kind, int set) => new()
    {
        [PowerWord] = ShrineType + Bit(kind), [TimeWord] = set, [EnemiesWord] = 0,
    };

    /// <summary>A brought object that is a power-up gate placed by the editor: its power and settings, else null.</summary>
    public static (PowerKind Kind, int Seconds, int Enemies)? GateOf(Spyro2ImportedObject o)
    {
        if (o.Shrine is not null || o.OwnWords is not { } w || !w.TryGetValue(PowerWord, out int type) || KindOfType(type) is not { } kind) return null;
        return (kind, (w.TryGetValue(TimeWord, out int t) ? t : 0) / TicksPerSecond, w.TryGetValue(EnemiesWord, out int e) ? e : 0);
    }

    /// <summary>Words for a row and the status line.</summary>
    public static string Words(Spyro2ImportedObject o)
    {
        if (o.Shrine is { } s) return "Power shrine: " + s.Words();
        if (IsMetalBox(o)) return MetalBoxName;
        if (GateOf(o) is { } g)
            return $"{PowerSupport.Name(g.Kind)} power-up" + (g.Kind == PowerKind.Supercharge ? "" : $" for {g.Seconds} s") +
                (g.Enemies > 0 ? $", lit after {g.Enemies} enem{(g.Enemies == 1 ? "y" : "ies")} defeated in the level" : ", lit from the start");
        return "";
    }

    /// <summary>Adds a power-up gate (or, with <paramref name="shrine"/>, a power shrine) to a level's brought objects.</summary>
    public static Spyro2ImportedObject Add(Spyro2ImportEdits imports, PowerKind kind, Primitives.Vector3f position, int heading, int seconds, int enemies, PowerShrine? shrine = null)
    {
        var added = imports.Add(Spyro2Levels.All[DonorLevel], DonorIndex, position, heading);
        if (shrine is not null)
        {
            shrine.Power = PowerSupport.Id(kind);
            added.Shrine = shrine;
            added.OwnWords = ShrineWords(kind, 0);
        }
        else added.OwnWords = GateWords(kind, seconds, enemies);
        return added;
    }

    /// <summary>Every shrine of the edits (level index, the brought object).</summary>
    public static IEnumerable<(int Level, Spyro2ImportedObject Shrine)> Shrines(Spyro2Edits edits) =>
        edits.Levels.Where(l => l.Imported is { IsEmpty: false }).SelectMany(l => l.Imported!.Objects.Where(o => o.Shrine is not null).Select(o => (l.Level, o)));

    public static IEnumerable<(int Level, Spyro2ImportedObject Gate)> Gates(Spyro2Edits edits) =>
        edits.Levels.Where(l => l.Imported is { IsEmpty: false }).SelectMany(l => l.Imported!.Objects.Where(o => GateOf(o) is not null).Select(o => (l.Level, o)));

    /// <summary>The edits Create BIN writes, with each shrine's requirement set numbered (sets that ask the same share a
    /// number), and the sets in that order. The edits given are not changed.</summary>
    public static (Spyro2Edits Edits, IReadOnlyList<PowerNeeds> Sets) Prepare(Spyro2Edits edits)
    {
        if (!Shrines(edits).Any()) return (edits, []);
        var copy = Spyro2Edits.FromJson(edits.ToJson());
        List<PowerNeeds> sets = [];
        foreach (var (_, shrine) in Shrines(copy))
        {
            string key = JsonSerializer.Serialize(shrine.Shrine!.Needs.Counts.Where(kv => kv.Value > 0).OrderBy(kv => kv.Key).ToArray());
            int at = sets.FindIndex(s => JsonSerializer.Serialize(s.Counts.Where(kv => kv.Value > 0).OrderBy(kv => kv.Key).ToArray()) == key);
            if (at < 0) { at = sets.Count; sets.Add(shrine.Shrine.Needs); }
            shrine.OwnWords = ShrineWords(shrine.Shrine.Kind, at);
        }
        return (copy, sets);
    }

    /// <summary>Why the edits' power-ups and shrines can't be built (null: they can).</summary>
    public static string? Refusal(Spyro2Edits edits, IReadOnlyDictionary<string, int>? totals = null)
    {
        foreach (var (level, gate) in Gates(edits))
            if (PowerSupport.PlaceRefusal(PowerGame.Spyro2, GateOf(gate)!.Value.Kind, level) is { } why) return $"{Spyro2Levels.All[level].Name}: {why}";
        foreach (var (level, shrine) in Shrines(edits))
        {
            if (PowerSupport.ShrineRefusal(PowerGame.Spyro2, shrine.Shrine!.Kind) is { } why) return $"{Spyro2Levels.All[level].Name}: {why}";
            if (totals is not null && PowerRequirementKinds.Refusal(PowerGame.Spyro2, shrine.Shrine.Needs, totals) is { } need) return $"{Spyro2Levels.All[level].Name}'s shrine: {need}";
        }
        if (Prepare(edits).Sets.Count > MaxSets) return $"A Spyro 2 game can hold at most {MaxSets} different shrine requirements.";
        return null;
    }

    public const int MaxSets = 32;

    /// <summary><paramref name="count"/> requirement sets standing for a game's shrines whose needs are not dealt yet (the
    /// program's size depends only on how many sets it holds), for measuring a level before its shrines are placed.</summary>
    public static IReadOnlyList<PowerNeeds> PlaceholderSets(int count) =>
        [.. Enumerable.Range(1, Math.Clamp(count, 1, MaxSets)).Select(k => new PowerNeeds { Counts = new() { ["orb"] = k } })];
    private const int SetWords = 8;
    /// <summary>The order of a requirement set's words in the program's table.</summary>
    private static readonly string[] SetOrder = ["orb", "talisman", "gem", "dragon", "yotd-egg"];

    private static uint R(int rs, int rt, int rd, int sh, int fn) => (uint)((rs << 21) | (rt << 16) | (rd << 11) | (sh << 6) | fn);
    private const int ZERO = 0, AT = 1, V0 = 2, V1 = 3, A0 = 4, T0 = 8, T1 = 9, T2 = 10, T3 = 11, T4 = 12, T5 = 13, T6 = 14, T7 = 15, S0 = 16, S1 = 17, S2 = 18, S3 = 19, T8 = 24, T9 = 25, RA = 31;
    private const int RoutineWords = 8;

    /// <summary>The program and its tables, put together to run at <paramref name="at"/>, and its labels. Pass(a0 = the
    /// level's object count as written) runs once a frame after the level's update.</summary>
    internal static (uint[] Words, IReadOnlyDictionary<string, uint> Labels) Program(IReadOnlyList<PowerNeeds> sets, IReadOnlyList<Spyro2ObjectivePlaced> objectives, uint at, bool superfly = true)
    {
        var asm = new NativeCaveAssembler();
        var c = asm.Code("Pass");
        c.Addiu("sp", "sp", -48).Sw("ra", 40, "sp").Sw("s0", 36, "sp").Sw("s1", 32, "sp").Sw("s2", 28, "sp").Sw("s3", 24, "sp");
        // Only while the game is played (state 0).
        c.LuiHi("t0", GameState).LoLoad(0x23, "t0", "t0", GameState).Nop().Bnez("t0", "PassOut").Nop();
        // ---- The powers given for good.
        c.LuiHi("t0", PowerBits).LoLoad(0x24, "t1", "t0", PowerBits).Li("t3", 1);
        c.Andi("t2", "t1", 1 << Bit(PowerKind.Superflame)).Beqz("t2", "KeepInvincible").Nop();
        c.LuiHi("t0", SuperflameFlag).LoLoad(0x28, "t3", "t0", SuperflameFlag);
        c.Label("KeepInvincible");
        c.Andi("t2", "t1", 1 << Bit(PowerKind.Invincibility)).Beqz("t2", "KeepSuperfly").Nop();
        c.LuiHi("t0", InvincibleFlag).LoLoad(0x28, "t3", "t0", InvincibleFlag);
        c.Label("KeepSuperfly");
        // (A level whose code can't fly Spyro: superfly stays off there, or the game stops when he glides; Spyro2Superfly.)
        if (!superfly) c.B("Shrines").Nop();
        c.Andi("t2", "t1", 1 << Bit(PowerKind.Superfly)).Beqz("t2", "Shrines").Nop();
        c.LuiHi("t0", SuperflyOn).LoLoad(0x2B, "t3", "t0", SuperflyOn);
        c.LuiHi("t0", SuperflyTime).LoLoad(0x23, "t4", "t0", SuperflyTime).Nop().Slti("t5", "t4", 90).Beqz("t5", "KeepCeiling").Li("t4", 90);
        c.LoLoad(0x2B, "t4", "t0", SuperflyTime);
        c.Label("KeepCeiling");
        c.LuiHi("t0", Level).LoLoad(0x23, "t4", "t0", Level).Nop().Sll("t4", "t4", 2);
        c.LuiHi("t0", CeilingTable).Addu("t0", "t0", "t4").LoLoad(0x23, "t4", "t0", CeilingTable).Nop();
        c.LuiHi("t0", SuperflyCeiling).LoLoad(0x2B, "t4", "t0", SuperflyCeiling);
        // ---- Shrines: the level's own object list only (its count as written, a0).
        c.Label("Shrines");
        c.LuiHi("t0", Objects).LoLoad(0x23, "s0", "t0", Objects).Nop().Beqz("s0", "PassOut").Nop().Lw("s2", -4, "s0").Move("s1", "zero");
        c.Bne("s2", "a0", "PassOut").Nop();
        c.Label("Loop");
        c.Word(R(S1, S2, T0, 0, 0x2A)).Beqz("t0", "PassOut").Nop();                                              // slt t0, s1, s2
        c.Lhu("t3", 0x36, "s0").Li("t5", GateClass).Bne("t3", "t5", "Next").Nop();
        c.Lbu("t1", 0x48, "s0").Nop().Andi("t1", "t1", 0x80).Bnez("t1", "Next").Nop();
        c.Lw("t6", 0, "s0").Nop().Beqz("t6", "Next").Nop();
        c.Lw("t7", 0x60, "t6").Nop().Addiu("s3", "t7", -ShrineType).Sltiu("t9", "s3", 8).Beqz("t9", "Next").Nop();
        // Given already: it stays lit and does nothing more.
        c.LuiHi("t0", PowerBits).LoLoad(0x24, "t1", "t0", PowerBits).Nop().Srlv("t2", "t1", "s3").Andi("t2", "t2", 1).Bnez("t2", "Next").Nop();
        c.Lw("a0", 0x58, "t6").Jal("Met").Nop();
        c.Bnez("v0", "Open").Nop();
        // Not yet: dark (the game's code lights it each frame, there being no enemies to wait for; it never shows).
        c.B("Next").Sb("zero", 0x48, "s0");
        c.Label("Open");
        c.La("t0", Spyro);
        for (int axis = 0; axis < 3; axis++)
        {
            int low = axis < 2 ? TouchHalf : TouchBelow, span = axis < 2 ? 2 * TouchHalf : TouchBelow + TouchAbove;
            c.Lw("t6", 4 * axis, "t0").Lw("t7", 0x0C + 4 * axis, "s0").Nop();
            c.Subu("t6", "t6", "t7").Addiu("t6", "t6", low).Sltiu("t6", "t6", span).Beqz("t6", "Next").Nop();
        }
        // Given: the power's bit, sparkles, the gem's sound.
        c.LuiHi("t0", PowerBits).LoLoad(0x24, "t1", "t0", PowerBits).Li("t2", 1).Word(R(S3, T2, T2, 0, 4));   // sllv t2, t2, s3
        c.Word(R(T1, T2, T1, 0, 0x25)).LoLoad(0x28, "t1", "t0", PowerBits);                                      // or t1, t1, t2
        c.LuiHi("t0", ParticleGlobal).LoLoad(0x23, "t9", "t0", ParticleGlobal).Li("a0", 4).Li("a1", 24).Move("a2", "s0").Li("a3", 1);
        c.Beqz("t9", "Sound").Nop().Word(R(T9, 0, RA, 0, 9)).Nop();                                            // jalr ra, t9
        c.Label("Sound");
        c.LuiHi("t0", ModelTable + 4).LoLoad(0x23, "t0", "t0", ModelTable + 4).Nop();
        c.Beqz("t0", "Next").Nop().Lbu("a0", 4, "t0").Li("t1", 0xFF).Beq("a0", "t1", "Next").Move("a1", "s0");
        c.Jal(PlaySound).Move("a2", "zero");
        c.Label("Next");
        c.Addiu("s0", "s0", 0x58).B("Loop").Addiu("s1", "s1", 1);
        c.Label("PassOut");
        c.Lw("ra", 40, "sp").Lw("s0", 36, "sp").Lw("s1", 32, "sp").Lw("s2", 28, "sp").Lw("s3", 24, "sp").Jr("ra").Addiu("sp", "sp", 48);

        // ---- Met(a0 set) -> v0 1 when the game's counts reach every number of the set. Leaf: t0-t9, v1.
        c.Label("Met");
        c.Sltiu("t0", "a0", Math.Max(1, sets.Count)).Beqz("t0", "MetNo").Sll("t0", "a0", 5).La("t1", "Sets").Addu("t8", "t1", "t0");
        // orbs, talismans
        c.LuiHi("t0", OrbCount).LoLoad(0x23, "t1", "t0", OrbCount).Lw("t2", 0, "t8").Nop().Word(R(T1, T2, T3, 0, 0x2A)).Bnez("t3", "MetNo").Nop();
        c.LuiHi("t0", TalismanCount).LoLoad(0x23, "t1", "t0", TalismanCount).Lw("t2", 4, "t8").Nop().Word(R(T1, T2, T3, 0, 0x2A)).Bnez("t3", "MetNo").Nop();
        // gems found: every level's count
        c.La("t0", LevelGems).Move("t1", "zero").Li("t2", Levels);
        c.Label("MetGems");
        c.Lw("t3", 0, "t0").Addiu("t2", "t2", -1).Addu("t1", "t1", "t3").Bnez("t2", "MetGems").Addiu("t0", "t0", 4);
        c.Lw("t2", 8, "t8").Nop().Word(R(T1, T2, T3, 0, 0x2A)).Bnez("t3", "MetNo").Nop();
        // dragons (kind 0) and eggs (kind 1): their collected bits
        c.La("t0", "Table").Move("t9", "zero").Move("v1", "zero");
        c.Label("MetObj");
        c.Lbu("t1", 0, "t0").Lbu("t2", 1, "t0").Li("t3", 0xFF).Beq("t1", "t3", "MetObjDone").Andi("t4", "t1", 0x3F);
        c.Sll("t4", "t4", 5).La("t5", Bits).Addu("t4", "t4", "t5").Word(R(0, T2, T5, 5, 2)).Sll("t5", "t5", 2).Addu("t4", "t4", "t5");  // srl t5, t2, 5
        c.Lw("t4", 0, "t4").Andi("t5", "t2", 31).Srlv("t4", "t4", "t5").Andi("t4", "t4", 1).Beqz("t4", "MetObjNext").Andi("t1", "t1", 0x40);
        c.Bnez("t1", "MetEgg").Nop().B("MetObjNext").Addiu("t9", "t9", 1);
        c.Label("MetEgg");
        c.Addiu("v1", "v1", 1);
        c.Label("MetObjNext");
        c.B("MetObj").Addiu("t0", "t0", 2);
        c.Label("MetObjDone");
        c.Lw("t2", 12, "t8").Nop().Word(R(T9, T2, T3, 0, 0x2A)).Bnez("t3", "MetNo").Nop();
        c.Lw("t2", 16, "t8").Nop().Word(R(V1, T2, T3, 0, 0x2A)).Bnez("t3", "MetNo").Nop();
        c.Jr("ra").Li("v0", 1);
        c.Label("MetNo");
        c.Jr("ra").Move("v0", "zero");

        // ---- Tables.
        c.Label("Sets");
        foreach (var set in sets.Count == 0 ? [new PowerNeeds()] : sets)
            for (int k = 0; k < SetWords; k++) c.Word(k < SetOrder.Length ? (uint)set.Of(SetOrder[k]) : 0);
        c.Label("Table");
        List<byte> table = [];
        // (Dragons and eggs only: a talisman placed as a collectible is counted with the game's own talismans.)
        foreach (var p in objectives.Where(p => p.Kind != Spyro2ObjectiveKind.Talisman))
        {
            table.Add((byte)((p.Level & 0x3F) | (p.Kind == Spyro2ObjectiveKind.YotdEgg ? 0x40 : 0)));
            table.Add((byte)p.Bit);
        }
        table.Add(0xFF); table.Add(0xFF);
        c.Bytes(table.ToArray());
        c.Address = at;
        Dictionary<string, uint> labels = new() { ["Pass"] = at };
        foreach (var (name, index) in c.Labels) labels[name] = at + 4 * (uint)index;
        return (c.Encode(labels), labels);
    }

    /// <summary>A level's overlay (as the other edits left it) with the program appended and its update's return
    /// (<paramref name="updateReturn"/>: the release overlay's jr ra, which other edits — brought code, the dragons and
    /// eggs' program — may have made a jump) sent through the editor's routine: run the pass, then do what that
    /// instruction did. Grown by whole 2,048-byte sectors (the level's data loads straight after it).</summary>
    public static byte[] AddToOverlay(byte[] overlay, uint updateReturn, IReadOnlyList<PowerNeeds> sets, IReadOnlyList<Spyro2ObjectivePlaced> objectives, int levelObjects, bool superfly = true)
    {
        if (levelObjects is < 1 or > 0x7FFF) throw new InvalidDataException($"A level with {levelObjects} placed objects is not laid out as the game's.");
        uint ret = BinaryPrimitives.ReadUInt32LittleEndian(overlay.AsSpan((int)(updateReturn - Spyro2Overlay.Base)));
        bool jump = ret >> 26 == 2;
        if (ret != 0x03E00008 && !jump) throw new InvalidDataException("A level's program does not end its update as the editor expects.");
        int at = (overlay.Length + 3) & ~3;
        uint routine = Spyro2Overlay.Base + (uint)at, blob = routine + 4 * RoutineWords;
        var (words, labels) = Program(sets, objectives, blob, superfly);
        var asm = new NativeCaveAssembler();
        var c = asm.Code("Routine");
        c.Addiu("sp", "sp", -24).Sw("ra", 16, "sp").Jal(labels["Pass"]).Li("a0", levelObjects);
        c.Lw("ra", 16, "sp").Addiu("sp", "sp", 24);
        if (jump) c.Word(ret); else c.Jr("ra");
        c.Nop();
        c.Address = routine;
        var code = c.Encode(new Dictionary<string, uint>());
        if (code.Length != RoutineWords) throw new InvalidOperationException($"The routine is {code.Length} words.");
        byte[] result = new byte[(at + 4 * (code.Length + words.Length) + 2047) / 2048 * 2048];
        overlay.CopyTo(result, 0);
        for (int i = 0; i < code.Length; i++) BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(at + 4 * i), code[i]);
        for (int i = 0; i < words.Length; i++) BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(at + 4 * (code.Length + i)), words[i]);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan((int)(updateReturn - Spyro2Overlay.Base)), 0x08000000u | ((routine >> 2) & 0x03FFFFFF));
        return result;
    }

    /// <summary>The bytes the program adds to a level's overlay (before rounding to sectors).</summary>
    public static int OverlayBytes(IReadOnlyList<PowerNeeds> sets, IReadOnlyList<Spyro2ObjectivePlaced> objectives) =>
        4 * (RoutineWords + Program(sets, objectives, 0x80078000, superfly: false).Words.Length);

    /// <summary>Every level's overlay with the program (when the game holds any shrine), by WAD entry; refuses a level left
    /// without the memory for it. <paramref name="replaced"/>: the entries other edits rewrote (their overlays already carry
    /// brought code and the dragons and eggs' program).</summary>
    public static Dictionary<int, byte[]> Overlays(Spyro2Disc disc, IReadOnlyDictionary<int, byte[]> replaced, IReadOnlyList<PowerNeeds> sets, IReadOnlyList<Spyro2ObjectivePlaced> objectives,
        Action<Spyro2Level, string>? refused = null, Spyro2Level? only = null)
    {
        Dictionary<int, byte[]> result = [];
        if (sets.Count == 0) return result;
        byte[] exe = disc.Executable(), shared = disc.WadEntry(0);
        // (Only one level: also an extra homeworld's place, its entries in replaced under its template's.)
        foreach (var level in only is not null ? [only] : Spyro2Levels.Read(disc))
        {
            byte[] release = Spyro2Levels.ReadOverlay(disc, level);
            byte[] overlay = replaced.TryGetValue(level.OverlayEntry, out var o) ? o : release;
            byte[] entry = replaced.TryGetValue(level.DataEntry, out var e) ? e : Spyro2Levels.ReadEntry(disc, level);
            var subs = Spyro2LevelData.Subfile(entry, level.Name);
            int objectCount = Spyro2LogicFile.Parse(entry.AsSpan(subs[3].Offset, subs[3].Size).ToArray(), level.Name).ObjectCount;
            byte[] added = AddToOverlay(overlay, Spyro2Overlay.Parse(level, release).UpdateReturn, sets, objectives, objectCount, Spyro2Superfly.CanFly(level, overlay));
            int room = Spyro2Memory.Room(exe, shared, added.Length, level, entry);
            if (room < Spyro2LevelWriter.MemoryMargin)
            {
                string why = $"{level.Name} has no memory left for the power shrines' code ({added.Length - overlay.Length:N0} bytes, which every level carries once the game holds a shrine): take something out of {level.Name}.";
                if (refused is null) throw new InvalidDataException(why);
                refused(level, why);
                continue;
            }
            result[level.OverlayEntry] = added;
        }
        return result;
    }

    /// <summary>The whole game's collectibles a Spyro 2 shrine can count, for its requirement window and checks: the
    /// game's own orbs (64), talismans (14) and gems (10,000 plus any gems the edits added beyond), and the dragons and
    /// eggs placed as objectives.</summary>
    public static Dictionary<string, int> Totals(Spyro2Edits edits)
    {
        int dragons = 0, eggs = 0;
        foreach (var l in edits.Levels)
        {
            var (d, e) = Spyro2Objectives.In(l);
            dragons += d; eggs += e;
        }
        return new() { ["orb"] = 64, ["talisman"] = 14, ["gem"] = 10000, ["dragon"] = dragons, ["yotd-egg"] = eggs };
    }
}
