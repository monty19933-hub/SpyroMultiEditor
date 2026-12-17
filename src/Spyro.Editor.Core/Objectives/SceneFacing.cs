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
    /// <see cref="StillStates"/> (<see cref="State"/>).</summary>
    internal sealed record Host(uint Spyro, int Heading, int HeadingCopy, uint Angle,
        int TargetSpeed = 0, int Speed = 0, int State = 0, IReadOnlyList<int>? StillStates = null);

    /// <summary>Spyro 2 (USA): heading 0x8006A05C (copy 0x8006A09C), stick target speed 0x8006A0A4, forward speed
    /// 0x8006A0A8 (measured: 4,608 while the stick is held, 0 once released; the speed falls to 0 as he stops).</summary>
    internal static readonly Host Spyro2 = new(0x80069FF0, 0x6C, 0xAC, 0x8001B4B8, TargetSpeed: 0xB4, Speed: 0xB8);
    /// <summary>Year of the Dragon (USA Rev 1), Spyro 2's twin eight bytes lower: heading 0x8007046C (copy 0x800704AC),
    /// target speed 0x800704B4, forward speed 0x800704B8.</summary>
    internal static readonly Host YearOfTheDragon = new(0x80070408, 0x64, 0xA4, 0x8004E8A4, TargetSpeed: 0xAC, Speed: 0xB0);
    /// <summary>Spyro the Dragon (USA): headings 0x80078B24 and 0x80078B74 (the game redraws the byte from them, so a
    /// turn of the byte alone springs back), movement state 0x80078AD0 (standing, idle looks).</summary>
    internal static readonly Host SpyroTheDragon = new(0x80078A58, 0xCC, 0x11C, 0x80016AB4, State: 0x78,
        StillStates: NativeSwimming.StillStates);

    /// <summary>Spyro turns only toward an actor this close on both ground axes (world units). The games' own marks are
    /// 2,289 (Spyro the Dragon's Artisans statue) and 1,810 (Year of the Dragon's Sunny Villa egg) away.</summary>
    internal const int Range = 2600;
    /// <summary>The objects' scene states: an egg hatching (0x10 and on), a dragon freed (0x20 and on, the speech 0x71).</summary>
    internal const int FirstSceneState = 0x10, SceneStates = 0x80 - FirstSceneState;

    /// <summary>TurnSpyro(a0: the dragon or egg in its scene): one frame of Spyro's turn toward it. Keeps s0-s7; uses t0-t5,
    /// t9, a0-a2, v0 and its own stack slots. <paramref name="collectorYaw"/>: the program's routine that already gives the
    /// direction from an object (a0) to Spyro in 4,096ths (the hatchling's facing), used instead of the angle routine;
    /// <paramref name="dragonClass"/>: that class from scene state <paramref name="dragonFrom"/> on also turns to face Spyro
    /// where he stopped (its heading byte +0x46), once he stands still.</summary>
    internal static void EmitTurn(NativeCaveAssembler.Block c, Host host, string label, string? collectorYaw = null,
        int dragonClass = 0, int dragonFrom = 0)
    {
        string settled = label + "Settled", done = label + "Done", turn = label + "Spyro";
        c.Label(label).Lbu("t0", 0x48, "a0").Nop().Addiu("t0", "t0", -FirstSceneState).Sltiu("t0", "t0", SceneStates);
        c.Beqz("t0", done).Nop().La("t9", host.Spyro);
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
