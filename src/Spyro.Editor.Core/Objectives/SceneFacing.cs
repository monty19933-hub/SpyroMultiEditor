using Spyro.Editor.Core.Exporting;

namespace Spyro.Editor.Core.Objectives;

/// <summary>Spyro turns to the dragon he frees or the egg that hatches, as each game does in its own scene: Spyro the
/// Dragon walks him to his mark and turns him to face the dragon (measured: 8 heading steps of 256 a frame), Year of the
/// Dragon steps him back from the egg and turns him to the hatchling. The crossover scenes leave Spyro in the player's
/// hands, so the turn waits until he stands still (no stick, only residual slide) and stops as soon as the player moves him; it
/// eases (half of the remaining shortest arc each frame).
/// <para>The code runs in every variant of a scene (it is called from the object's own update, not from a camera shot that
/// a crowded level may not have room for), from the first frame of the scene to its last.</para></summary>
internal static class SceneFacing
{
    /// <summary>Where a game keeps Spyro: his position (<see cref="Spyro"/>: x, y, z words; the heading byte the renderer
    /// draws at +0x0E), the 12-bit heading the game turns him by and its copy, the native angle routine (a0, a1: the
    /// direction; a2 1: 4,096ths of a turn), and how the game says he stands still: the stick's target speed and his
    /// forward speed both effectively zero (<see cref="TargetSpeed"/>, <see cref="Speed"/>), or his movement state one of
    /// <see cref="StillStates"/> (<see cref="State"/>). For <see cref="EmitStandOff"/>: the native length across of a vector
    /// (<see cref="Length"/>: a0 the vector, a1 0), the floor search (<see cref="FindFloor"/>: a0 a point, a1 how far down; the
    /// floor's height or 0) and the word it leaves the found floor's kind in (<see cref="FloorKind"/>: <see cref="PlainFloor"/> in its low six bits is plain ground; the two above
    /// them are flags, so the same grass reads 0xFF and a town square 0x3F).</summary>
    internal sealed record Host(uint Spyro, int Heading, int HeadingCopy, uint Angle,
        int TargetSpeed = 0, int Speed = 0, int State = 0, IReadOnlyList<int>? StillStates = null,
        uint Length = 0, uint FindFloor = 0, uint FloorKind = 0);

    /// <summary>Spyro 2 (USA): heading 0x8006A05C (copy 0x8006A09C), stick target speed 0x8006A0A4, forward speed
    /// 0x8006A0A8 (measured: 4,608 while the stick is held, 0 once released; the speed falls to 0 as he stops).</summary>
    internal static readonly Host Spyro2 = new(0x80069FF0, 0x6C, 0xAC, 0x8001B4B8, TargetSpeed: 0xB4, Speed: 0xB8,
        Length: 0x8001BA20, FindFloor: 0x8003EE84, FloorKind: 0x8006AB94);
    /// <summary>Year of the Dragon (USA Rev 1), Spyro 2's twin eight bytes lower: heading 0x8007046C (copy 0x800704AC),
    /// target speed 0x800704B4, forward speed 0x800704B8.</summary>
    internal static readonly Host YearOfTheDragon = new(0x80070408, 0x64, 0xA4, 0x8004E8A4, TargetSpeed: 0xAC, Speed: 0xB0,
        Length: 0x8004EE0C, FindFloor: 0x8001A36C, FloorKind: 0x80071A04);
    /// <summary>Spyro the Dragon (USA): headings 0x80078B24 and 0x80078B74 (the game redraws the byte from them, so a
    /// turn of the byte alone springs back), movement state 0x80078AD0 (standing, idle looks).</summary>
    internal static readonly Host SpyroTheDragon = new(0x80078A58, 0xCC, 0x11C, 0x80016AB4, State: 0x78,
        StillStates: NativeSwimming.StillStates);

    /// <summary>Spyro turns only toward an actor this close on both ground axes (world units). The games' own marks are
    /// 2,289 (Spyro the Dragon's Artisans statue) and 1,810 (Year of the Dragon's Sunny Villa egg) away.</summary>
    internal const int Range = 2600;
    /// <summary>How far from an egg or a dragon Spyro stands while its scene plays (world units). Both are touched at 420, with his
    /// head already in the egg or the crystal (1.0.4); the games' own marks (<see cref="Range"/>) lie farther still.</summary>
    internal const int EggMark = 1000, DragonMark = 1200;
    /// <summary>The most he is moved a frame (a run is about 90), and how far over or under the object the floor there may lie.</summary>
    private const int StandOffStep = 128, StandOffRise = 384;
    private const int PlainFloor = 0x3F;
    /// <summary>The objects' scene states: an egg hatching (0x10 and on), a dragon freed (0x20 and on, the speech 0x71).</summary>
    internal const int FirstSceneState = 0x10, SceneStates = 0x80 - FirstSceneState;

    /// <summary>TurnSpyro(a0: the dragon or egg in its scene): one frame of Spyro's turn toward it. Keeps s0-s7; uses t0-t5,
    /// t9, a0-a2, v0 and its own stack slots. <paramref name="collectorYaw"/>: the program's routine that already gives the
    /// direction from an object (a0) to Spyro in 4,096ths (the hatchling's facing), used instead of the angle routine;
    /// <paramref name="dragonClass"/>: that class from scene state <paramref name="dragonFrom"/> on also turns to face Spyro
    /// where he stopped (its heading byte +0x46), once he stands still. <paramref name="standOff"/>: he is moved back to his
    /// mark first (<see cref="EmitStandOff"/>).</summary>
    internal static void EmitTurn(NativeCaveAssembler.Block c, Host host, string label, string? collectorYaw = null,
        int dragonClass = 0, int dragonFrom = 0, bool standOff = false)
    {
        string mark = label + "Mark", away = label + "StandOff";
        if (standOff) EmitStandOff(c, host, away);
        string settled = label + "Settled", done = label + "Done", turn = label + "Spyro";
        c.Label(label).Lbu("t0", 0x48, "a0").Nop().Addiu("t0", "t0", -FirstSceneState).Sltiu("t0", "t0", SceneStates);
        c.Beqz("t0", done).Nop();
        if (standOff)
        {
            c.Lhu("t0", 0x36, "a0").Li("t1", dragonClass).Addiu("sp", "sp", -24).Sw("ra", 16, "sp").Sw("a0", 20, "sp");
            c.Bne("t0", "t1", mark).Li("a1", EggMark).Li("a1", DragonMark);
            c.Label(mark).Jal(away).Nop().Lw("ra", 16, "sp").Lw("a0", 20, "sp").Addiu("sp", "sp", 24);
        }
        c.La("t9", host.Spyro);
        if (host.StillStates is { } still)
        {
            c.Lw("t1", host.State, "t9").Nop();
            foreach (int state in still) c.Li("t2", state).Beq("t1", "t2", settled).Nop();
            c.B(done).Nop();
        }
        else
            c.Lw("t1", host.TargetSpeed, "t9").Lw("t2", host.Speed, "t9").Nop().Srl("t2", "t2", 8).Or("t1", "t1", "t2").Bnez("t1", done).Nop();
        if (collectorYaw != null)
        {
            c.Label(settled).Addiu("sp", "sp", -24).Sw("ra", 16, "sp").Jal(collectorYaw).Sw("a0", 20, "sp");
            c.Lw("ra", 16, "sp").Lw("t3", 20, "sp").Addiu("sp", "sp", 24);
            if (dragonClass != 0)
            {
                c.Lhu("t4", 0x36, "t3").Li("t5", dragonClass).Bne("t4", "t5", turn).Lbu("t4", 0x48, "t3").Nop();
                c.Sltiu("t4", "t4", dragonFrom).Bnez("t4", turn).Srl("t5", "v0", 4).Sb("t5", 0x46, "t3");
            }
            c.Label(turn).La("t9", host.Spyro).Lw("t1", host.Heading, "t9").Addiu("v0", "v0", 2048);
            EmitStep(c, "v0", "t1", "t2");
            c.Sw("t1", host.Heading, "t9").Sw("t1", host.HeadingCopy, "t9").Srl("t2", "t1", 4).Sb("t2", 0x0E, "t9");
            c.Label(done).Jr("ra").Nop();
            return;
        }
        c.Label(settled).Lw("t1", 0, "t9").Lw("t2", 4, "t9").Lw("t0", 0x0C, "a0").Lw("t3", 0x10, "a0").Nop();
        c.Subu("a0", "t0", "t1").Subu("a1", "t3", "t2");
        // Unsigned (d + range) < 2 x range + 1 bounds both signs at once.
        c.Addiu("t1", "a0", Range).Sltiu("t1", "t1", 2 * Range + 1).Beqz("t1", done).Addiu("t2", "a1", Range);
        c.Sltiu("t2", "t2", 2 * Range + 1).Beqz("t2", done).Or("t1", "a0", "a1");
        c.Beqz("t1", done).Nop();
        c.Addiu("sp", "sp", -24).Sw("ra", 16, "sp").Jal(host.Angle).Li("a2", 1);
        c.Lw("ra", 16, "sp").La("t9", host.Spyro).Lw("t1", host.Heading, "t9").Addiu("sp", "sp", 24);
        EmitStep(c, "v0", "t1", "t2");
        c.Sw("t1", host.Heading, "t9").Sw("t1", host.HeadingCopy, "t9").Srl("t2", "t1", 4).Sb("t2", 0x0E, "t9");
        c.Label(done).Jr("ra").Nop();
    }

    /// <summary>StandOff(a0: the dragon or egg in its scene, a1: how far off he stands): one frame of Spyro's way back from it, as the
    /// games do in their own scenes (Year of the Dragon steps him back from the egg, Spyro the Dragon walks him to his mark). He
    /// goes straight away from the object, never over an edge, a hazard or a step: where the floor a little farther on is not
    /// plain ground about as high as the object's, he stays (and can walk). He can't walk into it either while the scene plays. Keeps s0-s7.</summary>
    internal static void EmitStandOff(NativeCaveAssembler.Block c, Host host, string label)
    {
        const int vector = 16, height = 28, way = 32, mark = 40, stack = 56;
        string eased = label + "Eased", done = label + "Out";
        c.Label(label).Addiu("sp", "sp", -stack).Sw("ra", stack - 8, "sp").Sw("a1", mark, "sp").La("t9", host.Spyro);
        c.Lw("t1", 0, "t9").Lw("t2", 4, "t9").Lw("t3", 0x0C, "a0").Lw("t4", 0x10, "a0").Lw("t5", 0x14, "a0");
        // Exactly over it: any way will do.
        c.Subu("t1", "t1", "t3").Subu("t2", "t2", "t4").Or("t3", "t1", "t2").Sltiu("t3", "t3", 1).Addu("t1", "t1", "t3");
        c.Addiu("t5", "t5", StandOffRise).Sw("t5", height, "sp");
        c.Sw("t1", vector, "sp").Sw("t2", vector + 4, "sp").Sw("zero", vector + 8, "sp");
        c.Addiu("a0", "sp", vector).Jal(host.Length).Move("a1", "zero");
        // The step eases out over the last of the way: a quarter of what is left, as 4,096ths of the distance.
        c.Lw("t0", mark, "sp").Ori("v0", "v0", 1).Subu("t3", "t0", "v0").Slti("t4", "t3", 32).Bnez("t4", done).Sra("t3", "t3", 2);
        c.Sltiu("t4", "t3", StandOffStep).Bnez("t4", eased).Nop().Li("t3", StandOffStep);
        c.Label(eased).Sll("t3", "t3", 12).Divu("t3", "v0").Mflo("t3").Lw("t1", vector, "sp").Lw("t2", vector + 4, "sp").La("t9", host.Spyro);
        c.Mult("t1", "t3").Mflo("t4").Sra("t4", "t4", 12).Sw("t4", way, "sp");
        c.Mult("t2", "t3").Mflo("t5").Sra("t5", "t5", 12).Sw("t5", way + 4, "sp");
        // The floor is looked for a quarter of the distance past the step, so he stops short of an edge.
        c.Lw("t6", 0, "t9").Lw("t7", 4, "t9").Sra("t1", "t1", 2).Sra("t2", "t2", 2);
        c.Addu("t1", "t1", "t4").Addu("t2", "t2", "t5").Addu("t1", "t1", "t6").Addu("t2", "t2", "t7");
        c.Lw("t5", height, "sp").Sw("t1", vector, "sp").Sw("t2", vector + 4, "sp").Sw("t5", vector + 8, "sp");
        c.Addiu("a0", "sp", vector).Jal(host.FindFloor).Li("a1", 2 * StandOffRise);
        c.LuiHi("t0", host.FloorKind).Beqz("v0", done).LoLoad(0x23, "t0", "t0", host.FloorKind).Li("t1", PlainFloor);
        c.Andi("t0", "t0", PlainFloor).Bne("t0", "t1", done).La("t9", host.Spyro);
        c.Lw("t1", 0, "t9").Lw("t2", 4, "t9").Lw("t3", way, "sp").Lw("t4", way + 4, "sp").Nop();
        c.Addu("t1", "t1", "t3").Addu("t2", "t2", "t4").Sw("t1", 0, "t9").Sw("t2", 4, "t9");
        // His run no longer carries him in.
        c.Sw("zero", host.TargetSpeed, "t9").Sw("zero", host.Speed, "t9");
        c.Label(done).Lw("ra", stack - 8, "sp").Nop().Jr("ra").Addiu("sp", "sp", stack);
    }

    /// <summary>The same routine as position-independent words (relative branches; absolute addresses only for the game's
    /// own globals and its angle routine), for code placed by fix-up lists rather than labels.</summary>
    internal static uint[] TurnWords(Host host)
    {
        var c = new NativeCaveAssembler.Block("Spyro faces the scene", false) { Address = 0x80010000 };
        EmitTurn(c, host, "Turn");
        return c.Encode(c.Labels.ToDictionary(p => p.Key, p => c.Address + 4u * (uint)p.Value));
    }

    /// <summary>heading += wrap(target - heading) / 2, wrapped to 12 bits, in <paramref name="heading"/>;
    /// <paramref name="step"/> is clobbered.</summary>
    internal static void EmitStep(NativeCaveAssembler.Block c, string target, string heading, string step)
    {
        c.Subu(step, target, heading).Sll(step, step, 20).Sra(step, step, 21);
        c.Addu(heading, heading, step).Andi(heading, heading, 0xFFF);
    }

    /// <summary>The actor (<paramref name="actor"/>) faces Spyro: its heading byte (+0x46) from the native angle routine at
    /// byte precision. Uses a0-a2, t4, v0 and ra (the caller keeps its own return address).</summary>
    internal static void EmitActorFacesSpyro(NativeCaveAssembler.Block c, uint spyro, uint angle, string actor = "s0")
    {
        if ((spyro + 0x8000) >> 16 != (spyro + 4 + 0x8000) >> 16) throw new ArgumentException("Spyro's position straddles a load base.", nameof(spyro));
        c.LuiHi("t4", spyro).LoLoad(0x23, "a0", "t4", spyro).LoLoad(0x23, "a1", "t4", spyro + 4);
        c.Lw("t4", 0x0C, actor).Lw("a2", 0x10, actor).Subu("a0", "a0", "t4").Subu("a1", "a1", "a2");
        c.Jal(angle).Move("a2", "zero").Sb("v0", 0x46, actor);
    }
}
