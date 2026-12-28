using System.Buffers.Binary;
using Spyro.Editor.Core.Exporting;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>What a chest of Spyro the Dragon asks of Spyro before it opens.</summary>
public enum ChestOpening
{
    /// <summary>Anything opens it (the plain chest).</summary>
    Any,
    /// <summary>Only a charge: a flame makes it shake (class 0x0C3).</summary>
    Charge,
    /// <summary>Three flames in quick succession; a charge does nothing (class 0x186).</summary>
    Flames,
    /// <summary>A flame lights its fuse and it bursts two seconds later; a charge bursts it at once (class 0x138).</summary>
    Fuse,
    /// <summary>Any hit once Spyro has a key; until then a hit makes it shake (class 0x0AE).</summary>
    Locked,
    /// <summary>The key itself (class 0x0AD): it turns, Spyro takes it by touching it, and it opens one locked chest.</summary>
    Key,
    /// <summary>A flame or a charge springs its gem up for a second and a half; Spyro takes the gem in the air and the chest breaks,
    /// else it shuts again (class 0x149).</summary>
    Spring,
}

/// <summary>Spyro the Dragon's chests in Spyro 2 and Year of the Dragon open as they do in their own game. In those games
/// a brought chest runs the code of the game's own basket or vase, which breaks on the first hit; this program runs before that code
/// each frame and decides from the object's hit word (+0x18, set by Spyro's flame or charge) whether the hit counts. A
/// hit that opens the chest is handed on as a charge's (which every host's code breaks on: the pieces, the sound and the
/// gems are the game's own), any other is cleared.
/// <para>The numbers are Spyro the Dragon's own (its classes' code, read 2026-12-22): a flame gives the three-flame chest
/// 100, which it loses by one each update, a flame counts again 32 updates later, and 225 with its rest of 24 opens it;
/// the firework chest burns 120 ticks (60 updates) and shakes in the second half.</para>
/// <para>A key is taken within 512 raw units of Spyro on each axis (its own code's distance), with the sound of picking up a gem.
/// A key whose level has no locked chest left is not shown.</para>
/// <para>State: one entry of <see cref="EntryBytes"/> per chest, claimed by the first update that sees the object (the level's code
/// is loaded anew with each visit, so the entries start empty).</para></summary>
public static class ChestGuard
{
    /// <summary>One game's side of it: the hit bits, the word that holds the particle routine, the routine that plays an object's own
    /// sound (object, slot), Spyro's position, the word that points to the object list (its count is the word before it) and the table of models by class.</summary>
    public sealed record Host(uint Flame, uint Always, uint ParticleHook, uint PlaySlot, uint Spyro, uint Objects, uint Models);

    /// <summary>Spyro 2 (USA): a flame's bits; superflame 0x100000 and a supercharge 0x40000, which its own vases always break on.</summary>
    public static readonly Host Spyro2 = new(0x10100, 0x140000, 0x800670FC, 0x80050648, 0x80069FF0, 0x80066F14, 0x80068C94);
    /// <summary>Year of the Dragon (USA Rev 1).</summary>
    public static readonly Host YearOfTheDragon = new(0x10000, 0, 0x800743C4, 0x8003BAE0, 0x80070408, 0x8006C630, 0x8006EF0C);
    /// <summary>Both games' gem class: its first sound is the one of a gem picked up.</summary>
    private const int GemClass = 1;
    /// <summary>A charge's bit, in all three games.</summary>
    public const uint Charge = 0x20000;

    public const int EntryBytes = 16, FlameGain = 100, FlamePause = 32, OpensAt = 225 - 24, FuseUpdates = 60, ShakesFrom = 30, ShakeUpdates = 16,
        KeyReach = 0x200, KeyTurn = 4, KeyDrop = 0x100000, LevelPart = 0x52;
    /// <summary>The spring chest, and its gem: an object of its own, <see cref="KeyDrop"/> under the chest until it springs up, for
    /// <see cref="SpringUpdates"/> updates (90 ticks); Spyro takes it within these raw units across and up.</summary>
    public const int SpringChest = 0x149, SpringUpdates = 45, SpringReach = 480, SpringTall = 0x2BF, SpringTurn = 8;
    /// <summary>The slot of a brought spring chest's spring sound (0 is its breaking).</summary>
    public const int SpringSoundSlot = 1;

    /// <summary>Which of a brought gem model's five colours a value is.</summary>
    internal static int GemColour(int value) => value switch { 2 => 1, 5 => 2, 10 => 3, 25 => 4, _ => 0 };

    /// <summary>The gem colours a level's spring chests hold. The gem on a spring chest's lid has the colour of the gem in it
    /// (Spyro the Dragon tints it as the level runs; the other two games have no such tint, so the brought model has two poses
    /// a colour: shut, then open. 2026-12-24, the owner: "spring chests dont have a color, its just a grey gem").</summary>
    internal static IReadOnlyList<int> SpringColours(IEnumerable<int> values) => [.. values.Select(GemColour).Distinct().Order()];
    /// <summary>The shut pose of a spring chest that holds <paramref name="value"/> (the next one is its open pose).</summary>
    internal static int SpringPose(IReadOnlyList<int> colours, int value) => 2 * Math.Max(0, colours.ToList().IndexOf(GemColour(value)));

    /// <summary>How high over the chest's foot its gem is at an update (raw units; its own code's arc).</summary>
    internal static int Rise(int update) => 420 + (int)Math.Round(Math.Sin(Math.PI * 2 * update / 90) * 4096 / 3);
    /// <summary>"CHG1": the program's first word.</summary>
    public const uint Magic = 0x31474843;

    /// <summary>What a class of Spyro the Dragon asks for (<see cref="ChestOpening.Any"/>: nothing special).</summary>
    public static ChestOpening Of(int spyro1Class) => spyro1Class switch
    {
        0x0C3 => ChestOpening.Charge, 0x186 => ChestOpening.Flames, 0x138 => ChestOpening.Fuse, 0x0AE => ChestOpening.Locked, 0x0AD => ChestOpening.Key, SpringChest => ChestOpening.Spring, _ => ChestOpening.Any,
    };

    /// <summary>Whether no fire opens it (a locked chest: not without its key; the key itself is taken by touch), so that Hunter and Ripto do not aim at it by
    /// themselves: such kinds get class numbers of their own in the other two games (<see cref="Spyro2Spyro1Import.ShutClasses"/>, <see cref="YearOfTheDragon.YearOfTheDragonForeign.ShutClasses"/>).</summary>
    public static bool Shut(int spyro1Class) => spyro1Class == MetalChest || Of(spyro1Class) is ChestOpening.Charge or ChestOpening.Locked or ChestOpening.Key;
    private const int MetalChest = 0x191;

    /// <summary>The program for the classes <paramref name="chests"/> of a level at <paramref name="at"/>: a table entry
    /// point per class (<see cref="Program.Entries"/>, Year of the Dragon's way: the class table's entry, which goes on to the class's own code
    /// <c>Next</c>, 0 for a key, which has none), or with <paramref name="pass"/> one pass over the level's object list (Spyro 2's way: chained
    /// before the brought classes' code), which ends with that word. <paramref name="keys"/>: the keys in Spyro's hands from the start (as
    /// many as the level has too few for its locked chests, so that no gem is ever locked away). <paramref name="springGem"/>: the class of the spring
    /// chests' gems, each at its chest's place across; a chest without one opens by any hit.</summary>
    public static Program Build(uint at, Host host, IReadOnlyList<(int Class, ChestOpening Opening, uint Next)> chests, int count, uint? pass = null, int keys = 0, int springGem = 0)
    {
        if (count < 1 || chests.Count == 0 || chests.Any(c => c.Opening == ChestOpening.Any)) throw new ArgumentException("No chest to guard.");
        var asm = new NativeCaveAssembler();
        var c = asm.Code("Chests");
        c.Word(Magic);
        if (pass is null)
            foreach (var (cls, opening, next) in chests)
            {
                c.Label("Class" + cls).Addiu("sp", "sp", -24).Sw("ra", 20, "sp").Jal("Guard").Li("a1", (int)opening);
                c.Lw("ra", 20, "sp").Nop();
                if (next == 0) c.Jr("ra").Addiu("sp", "sp", 24); else c.La("t9", next).Jr("t9").Addiu("sp", "sp", 24);
            }
        else
        {
            c.Label("Pass").Addiu("sp", "sp", -32).Sw("ra", 28, "sp").Sw("s2", 24, "sp").Sw("s3", 20, "sp");
            c.LuiHi("s2", host.Objects).LoLoad(0x23, "s2", "s2", host.Objects).Nop().Beqz("s2", "PassOut").Nop().Lw("s3", -4, "s2").Nop();
            c.Label("PassNext").Blez("s3", "PassOut").Nop();
            c.Lbu("t2", 0x48, "s2").Lhu("t1", 0x36, "s2").Andi("t2", "t2", 0x80).Bnez("t2", "PassStep").Nop();
            foreach (var (cls, opening, _) in chests) c.Li("t3", cls).Beq("t1", "t3", "PassHit").Li("a1", (int)opening);
            c.B("PassStep").Nop();
            c.Label("PassHit").Jal("Guard").Move("a0", "s2");
            c.Label("PassStep").Addiu("s2", "s2", 0x58).B("PassNext").Addiu("s3", "s3", -1);
            c.Label("PassOut").Lw("ra", 28, "sp").Lw("s2", 24, "sp").Lw("s3", 20, "sp").Addiu("sp", "sp", 32).Word(pass.Value).Nop();
        }

        // Guard(a0: the chest, a1: how it opens): a0 kept. t0 its entry, t5 the hit word.
        c.Label("Guard").La("t0", "Entries").Li("t1", count);
        c.Label("Find").Lw("t2", 0, "t0").Nop().Beq("t2", "a0", "Found").Nop().Beqz("t2", "Claim").Addiu("t1", "t1", -1);
        c.Bnez("t1", "Find").Addiu("t0", "t0", EntryBytes);
        c.Jr("ra").Nop();   // (more chests than were built in: never by the editor)
        c.Label("Claim").Sw("a0", 0, "t0").Sw("zero", 4, "t0").Sw("zero", 8, "t0").Lbu("t2", 0x44, "a0").Lbu("t3", 0x45, "a0").Nop();
        c.Sb("t2", 12, "t0").Sb("t3", 13, "t0");
        c.Label("Found").Lw("t5", 0x18, "a0");
        // (Only what the level's chests need is in the program.)
        bool springs = chests.Any(x => x.Opening == ChestOpening.Spring), locks = chests.Any(x => x.Opening is ChestOpening.Locked or ChestOpening.Key);
        if (locks) c.Li("t1", (int)ChestOpening.Locked).Beq("a1", "t1", "Locked").Li("t1", (int)ChestOpening.Key).Beq("a1", "t1", "Key").Nop();
        if (springs) c.Li("t1", (int)ChestOpening.Spring).Beq("a1", "t1", "Spring").Nop();
        if (host.Always != 0) c.LuiFull("t6", host.Always).And("t6", "t5", "t6").Bnez("t6", "Open").Nop(); else c.Nop();
        c.LuiFull("t6", host.Flame).And("t6", "t5", "t6");                                 // t6: a flame
        c.LuiFull("t7", Charge).And("t7", "t5", "t7");                                     // t7: a charge
        c.Li("t1", (int)ChestOpening.Flames).Beq("a1", "t1", "Flames").Li("t1", (int)ChestOpening.Fuse).Beq("a1", "t1", "Fuse").Lw("t1", 4, "t0");

        // Charge: +4 the shake a flame gave it.
        c.Nop().Bnez("t7", "Open").Nop().Beqz("t6", "Shaken").Nop().Li("t1", ShakeUpdates);
        c.Label("Shaken").Blez("t1", "Rest").Nop().Addiu("t1", "t1", -1).Sw("t1", 4, "t0").Beqz("t1", "Rest").Move("t2", "t1").B("Shake").Li("t3", 4);

        // Three flames: +4 what the flames gave it, +8 the updates until the next one counts.
        c.Label("Flames").Lw("t1", 4, "t0").Lw("t2", 8, "t0").Nop().Blez("t1", "Cool").Nop().Addiu("t1", "t1", -1);
        c.Label("Cool").Blez("t2", "Lit").Nop().Addiu("t2", "t2", -1).Bnez("t2", "Turned").Nop();
        c.Label("Lit").Beqz("t6", "Turned").Nop().Addiu("t1", "t1", FlameGain).Li("t2", FlamePause);
        c.Label("Turned").Sw("t2", 8, "t0").Slti("t4", "t1", OpensAt).Beqz("t4", "Open").Sw("t1", 4, "t0");
        c.Beqz("t1", "Rest").Move("t2", "t1").Srl("t3", "t1", 5).B("Shake").Addiu("t3", "t3", 1);

        // The fuse: +4 the updates it has burned.
        c.Label("Fuse").Nop().Bnez("t1", "Burn").Nop().Bnez("t7", "Open").Nop().Beqz("t6", "Rest").Nop();
        c.Label("Burn").Addiu("t1", "t1", 1).Slti("t4", "t1", FuseUpdates).Beqz("t4", "Open").Sw("t1", 4, "t0");
        c.Andi("t4", "t1", 3).Bnez("t4", "Burned").Nop();
        // A puff of the basket's own smoke at the chest's top every fourth update (particle(1, 2, place, 0)).
        c.Addiu("sp", "sp", -56).Sw("ra", 52, "sp").Sw("a0", 48, "sp").Sw("t0", 44, "sp").Sw("t1", 40, "sp");
        c.Lw("t2", 0xC, "a0").Lw("t3", 0x10, "a0").Lw("t4", 0x14, "a0").Nop().Addiu("t4", "t4", PuffHeight);
        c.Sw("t2", 24, "sp").Sw("t3", 28, "sp").Sw("t4", 32, "sp");
        c.LuiHi("t9", host.ParticleHook).LoLoad(0x23, "t9", "t9", host.ParticleHook).Li("a0", 1).Li("a1", 2).Addiu("a2", "sp", 24).Beqz("t9", "Puffed").Move("a3", "zero");
        c.Jalr("t9").Nop();
        c.Label("Puffed").Lw("ra", 52, "sp").Lw("a0", 48, "sp").Lw("t0", 44, "sp").Lw("t1", 40, "sp").Addiu("sp", "sp", 56);
        c.Label("Burned").Slti("t4", "t1", ShakesFrom).Bnez("t4", "Rest").Move("t2", "t1").B("Shake").Li("t3", 5);

        if (locks)
        {
            // Locked: +4 the shake a hit gave it.
            c.Label("Locked").Lw("t1", 4, "t0").Nop().Beqz("t5", "Shaken").Nop().LuiHi("t2", "Keys").LoLoad(0x23, "t3", "t2", "Keys").Nop();
            c.Blez("t3", "Shaken").Li("t1", ShakeUpdates).Addiu("t3", "t3", -1).B("Open").LoLoad(0x2B, "t3", "t2", "Keys");

            // The key: +4 it is gone, +8 the level's locked chests were looked for.
            c.Label("Key").Lw("t1", 4, "t0").Lw("t2", 8, "t0").Nop().Bnez("t1", "KeyOut").Nop().Bnez("t2", "KeyWaits").Li("t2", 1).Sw("t2", 8, "t0");
            c.LuiHi("t3", host.Objects).LoLoad(0x23, "t3", "t3", host.Objects).Nop().Lw("t4", -4, "t3").Nop();
            c.Label("KeyLooks").Blez("t4", "KeyGone").Addiu("t4", "t4", -1).Lhu("t6", 0x36, "t3").Lbu("t7", 0x48, "t3").Nop();
            c.Andi("t7", "t7", 0x80).Bnez("t7", "KeyNext").Nop();
            foreach (var (cls, _, _) in chests.Where(x => x.Opening == ChestOpening.Locked)) c.Li("t7", cls).Beq("t6", "t7", "KeyWaits").Nop();
            c.Label("KeyNext").B("KeyLooks").Addiu("t3", "t3", 0x58);
            c.Label("KeyWaits").Lbu("t2", 0x46, "a0").La("t3", host.Spyro).Addiu("t2", "t2", KeyTurn).Sb("t2", 0x46, "a0");
            for (int k = 0; k < 3; k++)
                c.Lw("t4", 4 * k, "t3").Lw("t5", 0xC + 4 * k, "a0").Nop().Subu("t4", "t4", "t5").Addiu("t4", "t4", KeyReach).Sltiu("t4", "t4", 2 * KeyReach + 1).Beqz("t4", "KeyOut").Nop();
            c.LuiHi("t2", "Keys").LoLoad(0x23, "t3", "t2", "Keys").Nop().Addiu("t3", "t3", 1).LoLoad(0x2B, "t3", "t2", "Keys");
            // (It asks for its sound as a gem: the gem's own model names it.)
            c.Addiu("sp", "sp", -32).Sw("ra", 28, "sp").Sw("a0", 24, "sp").Sw("t0", 20, "sp").Lhu("t2", 0x36, "a0").Li("t3", GemClass).Sw("t2", 16, "sp").Sh("t3", 0x36, "a0");
            c.Move("a1", "zero").Jal(host.PlaySlot).Move("a2", "zero");
            c.Lw("a0", 24, "sp").Lw("t2", 16, "sp").Lw("t0", 20, "sp").Lw("ra", 28, "sp").Sh("t2", 0x36, "a0").Addiu("sp", "sp", 32);
            c.Label("KeyGone").Li("t1", 1).Sw("t1", 4, "t0").Lw("t2", 0x14, "a0").Lui("t3", KeyDrop >> 16).Subu("t2", "t2", "t3").Sw("t2", 0x14, "a0");
            c.Label("KeyOut").Jr("ra").Nop();
        }

        if (springs)
        {
            // The spring chest: +4 the updates its gem has been up, +8 that gem's object.
            c.Label("Spring").Lw("t1", 4, "t0").Lw("t2", 8, "t0").Nop().Bnez("t2", "SpringHas").Nop();
            c.LuiHi("t3", host.Objects).LoLoad(0x23, "t3", "t3", host.Objects).Nop().Lw("t4", -4, "t3").Li("t9", springGem);
            c.Label("SpringLooks").Blez("t4", "SpringBare").Addiu("t4", "t4", -1).Lhu("t6", 0x36, "t3").Nop().Bne("t6", "t9", "SpringNext").Lw("t6", 0xC, "t3").Lw("t7", 0xC, "a0");
            c.Nop().Bne("t6", "t7", "SpringNext").Lw("t6", 0x10, "t3").Lw("t7", 0x10, "a0").Nop().Bne("t6", "t7", "SpringNext").Nop();
            c.Move("t2", "t3").B("SpringHas").Sw("t2", 8, "t0");
            c.Label("SpringNext").B("SpringLooks").Addiu("t3", "t3", 0x58);
            c.Label("SpringBare").Beqz("t5", "Rest").Nop().B("Open").Nop();
            c.Label("SpringHas");
            if (host.Always != 0) c.LuiFull("t6", host.Always).And("t6", "t5", "t6").Bnez("t6", "SpringTaken").Nop();
            c.Bnez("t1", "SpringUp").Nop().Beqz("t5", "Rest").Nop();
            c.Addiu("sp", "sp", -32).Sw("ra", 28, "sp").Sw("a0", 24, "sp").Sw("t0", 20, "sp").Li("a1", SpringSoundSlot).Jal(host.PlaySlot).Move("a2", "zero");
            c.Lw("a0", 24, "sp").Lw("t0", 20, "sp").Lw("ra", 28, "sp").Addiu("sp", "sp", 32).Lw("t2", 8, "t0").Move("t1", "zero");
            // The part of the level an object stands in is worked out as the level loads, and it is drawn with that part: the gem was
            // far under the ground then, so it takes its chest's.
            c.Lbu("t7", LevelPart, "a0").Nop().Sb("t7", LevelPart, "t2");
            // (The open lid is the pose after the shut one: SpringColours.)
            c.Lbu("t7", 0x3C, "a0").Nop().Ori("t7", "t7", 1).Sb("t7", 0x3C, "a0").Sb("t7", 0x3D, "a0");
            c.Label("SpringUp").Addiu("t1", "t1", 1).Slti("t4", "t1", SpringUpdates + 1).Beqz("t4", "SpringShuts").Sw("t1", 4, "t0");
            c.La("t3", "Rises").Sll("t4", "t1", 1).Addu("t3", "t3", "t4").Lhu("t3", 0, "t3").Lw("t6", 0x14, "a0").Lbu("t7", 0x46, "t2").Addu("t3", "t3", "t6").Sw("t3", 0x14, "t2");
            c.Addiu("t7", "t7", SpringTurn).Sb("t7", 0x46, "t2").La("t3", host.Spyro);
            for (int k = 0; k < 3; k++)
            {
                int reach = k == 2 ? SpringTall : SpringReach;
                c.Lw("t4", 4 * k, "t3").Lw("t6", 0xC + 4 * k, "t2").Nop().Subu("t4", "t4", "t6").Addiu("t4", "t4", reach).Sltiu("t4", "t4", 2 * reach + 1).Beqz("t4", "Rest").Nop();
        }
        c.Label("SpringTaken").Lw("t3", 0x14, "a0").Lui("t4", KeyDrop >> 16).Subu("t3", "t3", "t4").B("Open").Sw("t3", 0x14, "t2");
        c.Label("SpringShuts").Sw("zero", 4, "t0").Lbu("t7", 0x3C, "a0").Nop().Andi("t7", "t7", 0xFE).Sb("t7", 0x3C, "a0").Sb("t7", 0x3D, "a0").Lw("t3", 0x14, "a0").Lui("t4", KeyDrop >> 16).Subu("t3", "t3", "t4").B("Rest").Sw("t3", 0x14, "t2");
        }

        // Shake (t2: the count, t3: how far): the two tilts swing about their own, a quarter turn apart; the hit is used up.
        c.Label("Shake").Andi("t4", "t2", 1).Andi("t6", "t2", 2).Beqz("t6", "Side").Nop().Subu("t3", "zero", "t3");
        c.Label("Side").Lbu("t6", 12, "t0").Lbu("t7", 13, "t0").Bnez("t4", "Lean").Nop().Addu("t6", "t6", "t3").B("Tilted").Nop();
        c.Label("Lean").Addu("t7", "t7", "t3");
        c.Label("Tilted").Sb("t6", 0x44, "a0").Sb("t7", 0x45, "a0").Jr("ra").Sw("zero", 0x18, "a0");
        c.Label("Rest").Sw("zero", 0x18, "a0");
        c.Label("Still").Lbu("t6", 12, "t0").Lbu("t7", 13, "t0").Nop().Sb("t6", 0x44, "a0").Jr("ra").Sb("t7", 0x45, "a0");
        c.Label("Open").LuiFull("t6", Charge).B("Still").Sw("t6", 0x18, "a0");
        c.Label("Keys").Word((uint)keys);
        if (springs)
        {
            c.Label("Rises");
            for (int i = 0; i <= SpringUpdates; i += 2) c.Word((uint)(Rise(i) | (i < SpringUpdates ? Rise(i + 1) : 0) << 16));
        }
        c.Label("Entries");
        for (int i = 0; i < count * EntryBytes / 4; i++) c.Word(0);

        c.Address = at;
        Dictionary<string, uint> labels = [];
        foreach (var (name, index) in c.Labels) labels[name] = at + 4 * (uint)index;
        var words = c.Encode(labels);
        return new(words, pass != null ? labels["Pass"] : 0, pass != null ? new Dictionary<int, uint>() : chests.ToDictionary(x => x.Class, x => labels["Class" + x.Class]), labels["Entries"]);
    }

    /// <summary>How far above a chest's foot the fuse smokes (raw units, sixteen to the editor's one).</summary>
    public const int PuffHeight = 0x180;

    /// <summary>What Spyro needs at a Spyro the Dragon chest to open it, for whoever decides where one stands.</summary>
    [Flags]
    public enum Need
    {
        /// <summary>Nothing: a flame or a charge opens it.</summary>
        None = 0,
        /// <summary>Dry ground: he can neither flame nor charge under water.</summary>
        Dry = 1,
        /// <summary>A chest key (class 0x0AD) he can reach.</summary>
        Key = 2,
        /// <summary>A super flame or a supercharge: only beside one of those.</summary>
        Powered = 4,
        /// <summary>Nothing over it for <see cref="SpringRoom"/>: its gem springs up and he jumps for it.</summary>
        RoomAbove = 8,
    }

    /// <summary>The locked chest, its key, and how far apart (editor units) a random level puts them at least.</summary>
    public const int LockedChest = 0x0AE, ChestKey = 0x0AD, KeyAway = 600;

    /// <summary>A locked chest and its key out of a level's own treasure: of <paramref name="holders"/> and <paramref name="gems"/>
    /// (their places and values) the two furthest from each other whose values together are one gem's, so that the key
    /// can stand where the loose gem stood and the chest hold both. Null: no two such, or none <see cref="KeyAway"/> apart.</summary>
    public static (T Holder, T Gem, int Value)? LockedPair<T>(IEnumerable<T> holders, IEnumerable<T> gems, Func<T, Primitives.Vector3f> at, Func<T, int> value)
    {
        var loose = gems.ToList(); (T, T, int)? best = null; double far = (double)KeyAway * KeyAway;
        foreach (var h in holders)
            foreach (var g in loose)
            {
                int both = value(h) + value(g);
                if (both is not (2 or 5 or 10 or 25)) continue;
                double dx = at(h).X - at(g).X, dy = at(h).Y - at(g).Y, d = dx * dx + dy * dy;
                if (d >= far) (best, far) = ((h, g, both), d);
            }
        return best;
    }

    /// <summary>The free height a spring chest needs over its foot (editor units): its gem's highest, and Spyro's own height.</summary>
    public const int SpringRoom = 180;

    /// <summary>What <paramref name="spyro1Class"/> needs (<see cref="Need.None"/> for anything that is no chest).</summary>
    public static Need Needs(int spyro1Class) => spyro1Class switch
    {
        0x0C3 or 0x186 or 0x138 => Need.Dry,
        0x0AE => Need.Dry | Need.Key,
        SpringChest => Need.Dry | Need.RoomAbove,
        0x191 => Need.Powered,
        _ => Need.None,
    };

    /// <summary>The program's words, where its pass starts (Spyro 2), each class's entry (Year of the Dragon) and its state.</summary>
    public sealed record Program(uint[] Words, uint Pass, IReadOnlyDictionary<int, uint> Entries, uint State)
    {
        /// <summary>The level's code with the program in whole sectors added at its end.</summary>
        public byte[] AddTo(byte[] overlay)
        {
            const int sector = 2048;
            if (overlay.Length % sector != 0) throw new InvalidDataException("The level's code is not a whole number of sectors.");
            byte[] result = new byte[overlay.Length + (4 * Words.Length + sector - 1) / sector * sector];
            overlay.CopyTo(result, 0);
            for (int i = 0; i < Words.Length; i++) BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(overlay.Length + 4 * i), Words[i]);
            return result;
        }
    }

    private static NativeCaveAssembler.Block LuiFull(this NativeCaveAssembler.Block c, string rt, uint value)
    {
        c.Lui(rt, (int)(value >> 16));
        return (value & 0xFFFF) != 0 ? c.Ori(rt, rt, (int)(value & 0xFFFF)) : c;
    }
}
