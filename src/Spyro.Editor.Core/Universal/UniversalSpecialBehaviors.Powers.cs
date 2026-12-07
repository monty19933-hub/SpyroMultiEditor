using Spyro.Editor.Core.Powers;

namespace Spyro.Editor.Core.Universal;

public static partial class UniversalSpecialBehaviors
{
    // Power-ups and power shrines (Powers.Spyro1Powers): the editor's own objects, run once a frame by the level's update.
    /// <summary>Touch box of a power-up or shrine (world units across each way, and up and down from its origin).</summary>
    public const int PowerTouch = 0x400, PowerTouchHeight = 0x700;
    /// <summary>Sparkles: a lit one throws a few every so many updates while Spyro is near; giving its power, a burst.</summary>
    public const int PowerIdleSparkles = 3, PowerIdleFrames = 24, PowerBurst = 0x14, PowerSparkleLift = 0x180;
    /// <summary>A power-up gives again only once its timer has run down this far from what it gives (no burst every frame
    /// while Spyro stands in it).</summary>
    public const int PowerRegive = 60;

    /// <summary>Per-frame update of a level's power-ups and shrines (classes <paramref name="classes"/>; each object's own
    /// words: <see cref="Spyro1Powers.Props"/>):
    /// <list type="bullet">
    /// <item>a power-up is lit once at least its number of the level's objects of its creature classes stand defeated (state
    /// 253: defeated now, or taken out at load because defeated before); a shrine once the game's dragons, eggs, gems and
    /// orbs found reach its numbers, or when superflame is held for good already;</item>
    /// <item>a lit one sparkles now and then; Spyro in its box gets the power: a power-up sets the superflame timer to its
    /// time (never over superflame for good, a timer below 0), a shrine sets it to -1 (for good); both with a burst.</item>
    /// </list>
    /// Only while the game is played; sparkles never while paused or with the object list full.</summary>
    internal static UniversalAsmPart PowerUpdate(IReadOnlyCollection<int> classes, string tag)
    {
        if (classes.Count == 0 || classes.Any(c => !Spyro1Powers.IsClass(c))) throw new InvalidDataException("Power behaviour needs the power-up's or the shrine's class.");
        const int S2 = 18, S3 = 19, T7 = 15, T9 = 25;
        var a = new Asm(); a.L(tag);
        void JalL(string label) => a.Part.Emit(UniversalMips.EncodeJ(3, 0), new(UniversalFixKind.JalLabel, Label: label));
        a.I(9, Sp, Sp, -0x40); a.I(43, Sp, Ra, 0x20); a.I(43, Sp, S0, 0x10);
        a.I(43, Sp, S1, 0x14); a.I(43, Sp, S2, 0x18); a.I(43, Sp, S3, 0x1C);
        a.I(15, Zero, T0, 0x8007); a.I(35, T0, V0, 0x57D8); a.Nop();
        a.Br(5, V0, Zero, tag + "_done"); a.Nop();                           // only while played
        a.I(35, T0, S0, 0x5828); a.I(35, T0, S2, 0x5890); a.Nop();
        a.L(tag + "_loop");
        a.R(S0, S2, V0, 0, 0x2B); a.Br(4, V0, Zero, tag + "_done"); a.R(S0, Zero, S1, 0, 0x21);
        a.I(9, S0, S0, 0x58);
        a.I(37, S1, T0, 0x36); a.Nop();
        a.I(9, Zero, T1, Spyro1Powers.GateClass); a.Br(4, T0, T1, tag + "_obj"); a.Nop();
        a.I(9, Zero, T1, Spyro1Powers.ShrineClass); a.Br(5, T0, T1, tag + "_loop"); a.Nop();
        a.L(tag + "_obj");
        a.I(36, S1, V0, 0x48); a.Nop(); a.I(12, V0, V0, 0x80); a.Br(5, V0, Zero, tag + "_loop"); a.Nop();
        a.I(35, S1, S3, 0); a.Nop(); a.Br(4, S3, Zero, tag + "_loop"); a.Nop();
        a.I(35, S3, T0, 0); a.Nop();
        a.R(Zero, T0, T1, 16, 2); a.I(9, Zero, T2, (int)Spyro1Powers.Magic); a.Br(5, T1, T2, tag + "_loop"); a.Nop();
        a.I(12, T0, T1, 0xFF00); a.Br(5, T1, Zero, tag + "_shrine"); a.Nop();

        // ---- A power-up: its enemies (the level's objects of its creature classes standing at 253).
        a.I(35, S3, T9, 8); a.Nop();
        a.Br(6, T9, Zero, tag + "_gate_lit"); a.R(Zero, Zero, V1, 0, 0x21);
        a.I(15, Zero, T0, 0x8007); a.I(35, T0, T2, 0x5828); a.I(35, T0, T3, 0x5890); a.Nop();
        a.L(tag + "_cnt");
        a.R(T2, T3, V0, 0, 0x2B); a.Br(4, V0, Zero, tag + "_cnt_done"); a.Nop();
        a.I(36, T2, V0, 0x48); a.I(9, Zero, T4, 253); a.Br(5, V0, T4, tag + "_cnt_next"); a.Nop();
        a.I(37, T2, T5, 0x36); a.I(9, S3, T6, 0x18);
        a.L(tag + "_cls");
        a.I(37, T6, T7, 0); a.Nop(); a.Br(4, T7, Zero, tag + "_cnt_next"); a.Nop();
        a.Br(5, T7, T5, tag + "_cls"); a.I(9, T6, T6, 2);
        a.I(9, V1, V1, 1);
        a.L(tag + "_cnt_next");
        a.J(tag + "_cnt"); a.I(9, T2, T2, 0x58);
        a.L(tag + "_cnt_done");
        a.R(V1, T9, V0, 0, 0x2A); a.Br(5, V0, Zero, tag + "_loop"); a.Nop();  // fewer defeated: dark
        a.L(tag + "_gate_lit");
        JalL(tag + "_idle"); a.Nop();
        JalL(tag + "_touch"); a.Nop();
        a.Br(4, V0, Zero, tag + "_loop"); a.Nop();
        // Given: its time, never over superflame for good, and not again while nearly full.
        a.I(15, Zero, T0, 0x8008); a.I(35, T0, T1, -0x7898); a.I(35, S3, T2, 4); a.Nop();
        a.Br(1, T1, 0, tag + "_loop"); a.I(9, T2, T3, -PowerRegive);         // bltz: for good already
        a.R(T1, T3, V0, 0, 0x2A); a.Br(4, V0, Zero, tag + "_loop"); a.Nop();
        a.I(43, T0, T2, -0x7898);
        a.I(9, Zero, A0, PowerBurst); JalL(tag + "_spark"); a.Nop();
        a.J(tag + "_loop"); a.Nop();

        // ---- A shrine: lit when superflame is held for good already, or the game's counts reach its numbers.
        a.L(tag + "_shrine");
        a.I(15, Zero, T0, 0x8008); a.I(35, T0, T1, -0x7898); a.Nop();
        a.Br(1, T1, 0, tag + "_held"); a.Nop();
        a.I(15, Zero, T0, 0x8007);
        foreach (var (address, word) in new[] { (Spyro1Powers.DragonsFound, 4), (Spyro1Powers.EggsFound, 8), (Spyro1Powers.GemsFound, 12) })
        {
            a.I(35, T0, T1, (short)(address & 0xFFFF)); a.I(35, S3, T2, word); a.Nop();
            a.R(T1, T2, V0, 0, 0x2A); a.Br(5, V0, Zero, tag + "_loop"); a.Nop();
        }
        a.I(35, S3, T2, 16); a.Nop(); a.Br(6, T2, Zero, tag + "_met"); a.Nop();
        a.Jal(UniversalEggProgress.CountAddress); a.I(9, Zero, A0, -1);         // the inventory column's orbs found
        a.I(35, S3, T2, 16); a.Nop();
        a.R(V0, T2, V0, 0, 0x2A); a.Br(5, V0, Zero, tag + "_loop"); a.Nop();
        a.L(tag + "_met");
        JalL(tag + "_idle"); a.Nop();
        JalL(tag + "_touch"); a.Nop();
        a.Br(4, V0, Zero, tag + "_loop"); a.Nop();
        a.I(9, Zero, T1, -1); a.I(15, Zero, T0, 0x8008); a.I(43, T0, T1, -0x7898);
        a.I(9, Zero, A0, PowerBurst); JalL(tag + "_spark"); a.Nop();
        a.J(tag + "_loop"); a.Nop();
        a.L(tag + "_held");
        JalL(tag + "_idle"); a.Nop();
        a.J(tag + "_loop"); a.Nop();

        a.L(tag + "_done");
        a.I(35, Sp, Ra, 0x20); a.I(35, Sp, S0, 0x10); a.I(35, Sp, S1, 0x14);
        a.I(35, Sp, S2, 0x18); a.I(35, Sp, S3, 0x1C); a.Nop();
        a.Part.Emit(UniversalMips.JrRa); a.I(9, Sp, Sp, 0x40);

        // ---- _touch: v0 = 1 when Spyro is in the object's (s1) box. Leaf.
        a.L(tag + "_touch");
        a.La(T0, SpyroPosition);
        a.I(35, T0, T1, 0); a.I(35, T0, T2, 4); a.I(35, T0, T3, 8);
        a.I(35, S1, T4, 0xC); a.I(35, S1, T5, 0x10); a.I(35, S1, T6, 0x14); a.Nop();
        foreach (var (d, s, suffix) in new[] { (T4, T1, "_tx"), (T5, T2, "_ty"), (T6, T3, "_tz") })
        {
            a.R(d, s, d, 0, 0x23); a.Br(1, d, 1, tag + suffix); a.Nop(); a.R(Zero, d, d, 0, 0x23);
            a.L(tag + suffix);
        }
        a.R(Zero, Zero, V0, 0, 0x21);
        foreach (var (d, r) in new[] { (T4, PowerTouch), (T5, PowerTouch), (T6, PowerTouchHeight) })
        { a.I(11, d, T7, r); a.Br(4, T7, Zero, tag + "_tout"); a.Nop(); }
        a.I(9, Zero, V0, 1);
        a.L(tag + "_tout");
        a.Part.Emit(UniversalMips.JrRa); a.Nop();

        // ---- _idle: a few sparkles now and then (the object's countdown, its word +0x14), never while paused, changing
        // level or with the object list full.
        a.L(tag + "_idle");
        a.I(15, Zero, T0, 0x8007); a.I(35, T0, V0, 0x5690); a.Nop(); a.Br(5, V0, Zero, tag + "_iout"); a.Nop();
        a.I(35, T0, T1, 0x5824); a.I(35, T0, T2, 0x5738); a.I(9, T1, T1, 0x2000);
        a.Br(4, T1, T2, tag + "_iout"); a.Nop();
        a.I(35, S3, V0, 0x14); a.Nop(); a.I(9, V0, V0, -1);
        a.Br(7, V0, Zero, tag + "_iout"); a.I(43, S3, V0, 0x14);
        a.I(9, Zero, V0, PowerIdleFrames); a.I(43, S3, V0, 0x14);
        a.I(9, Zero, A0, PowerIdleSparkles);
        a.J(tag + "_spark"); a.Nop();                                           // tail call: returns to the caller
        a.L(tag + "_iout");
        a.Part.Emit(UniversalMips.JrRa); a.Nop();

        // ---- _spark(a0 count): the egg thieves' egg's sparkles at the object's (s1) middle; keeps ra on the stack.
        a.L(tag + "_spark");
        a.I(43, Sp, Ra, 0x24);
        a.I(35, S1, T1, 0xC); a.I(35, S1, T2, 0x10); a.I(35, S1, T3, 0x14);
        a.I(43, Sp, T1, 0x30); a.I(43, Sp, T2, 0x34); a.I(9, T3, T3, PowerSparkleLift); a.I(43, Sp, T3, 0x38);
        a.La(V0, ParticleSpawnGlobal); a.I(35, V0, V0, 0); a.Nop();
        a.Br(4, V0, Zero, tag + "_sout"); a.Nop();
        a.I(9, Zero, A1, SparkleParticle); a.I(9, Sp, A2, 0x30);
        a.R(V0, Zero, Ra, 0, 0x09); a.R(Zero, Zero, A3, 0, 0x21);
        a.L(tag + "_sout");
        a.I(35, Sp, Ra, 0x24); a.Nop();
        a.Part.Emit(UniversalMips.JrRa); a.Nop();
        return a.Part;
    }

    /// <summary>Assembled power update (tests).</summary>
    public static byte[] PowerUpdateCode(IReadOnlyCollection<int> classes, uint baseAddress) =>
        UniversalBehaviorBundleBuilder.Assemble([PowerUpdate(classes, "power_upd")], baseAddress).Code;
}
