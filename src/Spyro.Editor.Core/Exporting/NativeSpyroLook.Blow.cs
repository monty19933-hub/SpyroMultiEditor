using Spyro.Editor.Core.Hunter;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.Exporting;

/// <summary>His blow and the shots that bounce in Spyro the Dragon: the same as in the sequels (<see cref="HunterBow"/>), whose measures they
/// take. Square runs him at things as ever and the game's own charge does all it did; just before he reaches something that a charge opens or
/// beats he hits it with his bow (Ripto brings his scepter down). A shot at something it can't open bounces off it.</summary>
public static partial class NativeSpyroLook
{
    /// <summary>The blow tick by tick (<see cref="HunterBow.BlowSteps"/>): which of the clip's frames (raised, on its way, the hit, through, out
    /// of it) is seen. The first comes out of his gallop, and after the last he goes back into it.</summary>
    internal static readonly double[] BlowTicks = [0, 0, 1, 2, 2.5, 3, 3.5, 4];
    /// <summary>The game's charge hits a thing with the step that brings him this near its edge (measured, 1/16 units). He strikes when that is his next
    /// step but one: the hit is the second tick after that, and falls on it at any speed.</summary>
    internal const int BlowReach = 358;

    // Another part of Hunter's data: the blow's tick (0: none), how long he has held it back, how far it was then; and a number for luck.
    private const int HBlow = HPlace + 20, HHeld = HPlace + 24, HFar = HPlace + 28, HLuck = HPlace + 32;
    // What a shot is doing: flying at something, waiting whether what it met minds (which, and its state and class then), or tumbling away.
    private const int AState = 0x68, AMet = 0x6C, AWas = 0x70, Flying = 0, Waiting = 1, Loose = 2;
    /// <summary>How long a shot waits at what it met: that one has its own update before the next tick of this program (measured), and a creature another.</summary>
    internal const int BounceWait = 2;
    /// <summary>The level's sounds: 20 bytes each, which begin with where the sample lies in the sound memory.</summary>
    private const uint SoundRecords = 0x800761D0;

    private static void Sra(Asm a, int rd, int rt, int by) => a.R(0, rt, rd, by, 3);
    private static void Mult(Asm a, int rs, int rt, int rd) { a.R(rs, rt, 0, 0, 0x18); a.R(0, 0, rd, 0, 0x12); a.Nop(); a.Nop(); }
    private static void Abs(Asm a, int r, string label) { a.Bgez(r, label); a.Subu(r, Zero, r); a.L(label); }
    private static void Lhu(Asm a, int rt, int rs, int off) { a.I(37, rs, rt, off); a.Nop(); }

    /// <summary>The classes the shots and the blow ask for (<see cref="FirstGameTargets.Of"/>), and the blow's frames.</summary>
    private static void EmitTargets(Asm a, HunterParts hunter)
    {
        var kinds = hunter.Kinds.Classes;
        a.L("kinds");
        for (int i = 0; i < kinds.Length; i += 2) a.Part.Emit((uint)(kinds[i] | (i + 1 < kinds.Length ? kinds[i + 1] : 0xFFFF) << 16));
        if (hunter.Blow < 0) return;
        a.L("blows");
        byte[] seen = [.. BlowTicks.SelectMany(t => { double at = t * hunter.BlowLast / BlowTicks[^1]; int frame = (int)at; return new[] { (byte)frame, (byte)(64 * (at - frame)) }; })];
        for (int i = 0; i < seen.Length; i += 4) a.Part.Emit((uint)(seen[i] | seen[i + 1] << 8 | seen[i + 2] << 16 | seen[i + 3] << 24));
    }

    /// <summary>v0: whether a thing's class (a0) is one of the kinds from <paramref name="first"/> up to <paramref name="end"/>. Uses t0, a1, a2.</summary>
    private static void Among(Asm a, int first, int end)
    {
        a.LaLabel(A1, "kinds"); a.I(9, A1, A2, 2 * end); if (first > 0) a.I(9, A1, A1, 2 * first); a.Jal("among");
    }

    private static void EmitAmong(Asm a)
    {
        a.L("among"); a.Move(V0, Zero);
        a.L("among_next"); a.Beq(A1, A2, "among_out"); Lhu(a, T0, A1, 0); a.I(9, A1, A1, 2); a.Bne(T0, A0, "among_next"); a.Li(V0, 1);
        a.L("among_out"); a.Ret();
    }

    /// <summary>Which way he faces: <paramref name="cosine"/> and <paramref name="sine"/> (uses t0, t1).</summary>
    private static void Facing(Asm a, int cosine, int sine)
    {
        a.LbuAbs(T0, SpyroFacing); a.R(0, T0, T0, 1, 0);
        a.La(T1, Cosines); a.Addu(T1, T1, T0); a.I(33, T1, cosine, 0); a.La(T1, Sines); a.Addu(T1, T1, T0); a.I(33, T1, sine, 0); a.Nop();
    }

    /// <summary>The blow's program (s0 the data), called with every tick of play.</summary>
    private static void EmitBlow(Asm a, HunterParts hunter)
    {
        // What the body of the game's Spyro does tells what he does (the "map"): on the ground or in a leap the blow may go on, from the gallop on he charges.
        a.L("blow");
        a.I(9, Sp, Sp, -0x20); a.Sw(Ra, Sp, 0x1C); a.Sw(S1, Sp, 0x18); a.Sw(S2, Sp, 0x14);
        a.Lw(S1, S0, HBlow);
        a.LbuAbs(T1, SpyroAnimation + 1); a.I(11, T1, T2, MapBytes); a.Beq(T2, Zero, "blow_none");
        a.LaLabel(T2, "map"); a.Addu(T2, T2, T1); a.Lbu(T3, T2, 0);
        a.I(11, T3, T1, hunter.InTheAir); a.Beq(T1, Zero, "blow_none");
        a.I(11, T3, S2, hunter.Gallop);                                          // s2: 0 while he charges
        a.Bne(S1, Zero, "blow_going"); a.Bne(S2, Zero, "blow_out");
        a.Jal("blow_ahead"); a.I(10, V0, T0, HunterBow.BlowStart); a.Beq(T0, Zero, "blow_out");
        a.Sw(V0, S0, HFar); a.Sw(Zero, S0, HHeld); a.Li(S1, 1); a.J("blow_set");
        // Held back until what he runs at is near (or is not there any more).
        a.L("blow_going");
        a.Bne(S2, Zero, "blow_next"); a.I(10, S1, T0, HunterBow.BlowHeldStep + 1); a.Bne(T0, Zero, "blow_holds");
        // (One thing right behind another: he raises it again at once.)
        a.I(10, S1, T0, HunterBow.BlowHitStep + 1); a.Bne(T0, Zero, "blow_next"); a.Jal("blow_ahead");
        a.I(10, V0, T0, HunterBow.BlowAgain); a.Beq(T0, Zero, "blow_next"); a.I(10, V0, T0, BlowReach + 1); a.Bne(T0, Zero, "blow_next");
        a.Li(S1, HunterBow.BlowHeldStep); a.Sw(V0, S0, HFar); a.Sw(Zero, S0, HHeld); a.J("blow_set");
        a.L("blow_holds");
        a.Lw(T0, S0, HHeld); a.I(9, T0, T0, 1); a.Sw(T0, S0, HHeld); a.I(10, T0, T0, HunterBow.MostHeld); a.Beq(T0, Zero, "blow_next");
        a.Jal("blow_ahead"); a.Lw(T1, S0, HFar); a.Sw(V0, S0, HFar); a.Subu(T1, T1, V0); a.R(0, T1, T1, 1, 0); a.Subu(T1, V0, T1);
        a.Li(S1, HunterBow.BlowHeldStep); a.I(10, T1, T0, BlowReach); a.Bne(T0, Zero, "blow_next"); a.I(10, V0, T0, HunterBow.BlowStart + 600); a.Bne(T0, Zero, "blow_set");
        a.L("blow_next");
        a.I(9, S1, S1, 1); a.I(10, S1, T0, BlowTicks.Length + 1); a.Bne(T0, Zero, "blow_set");
        a.L("blow_none");
        a.Move(S1, Zero);
        a.L("blow_set");
        a.Sw(S1, S0, HBlow);
        if (hunter.Crackles) { a.Li(T0, HunterBow.BlowHitStep); a.Bne(S1, T0, "blow_out"); a.Jal("sparks"); }
        a.L("blow_out");
        a.Lw(Ra, Sp, 0x1C); a.Lw(S1, Sp, 0x18); a.Lw(S2, Sp, 0x14); a.Part.Emit(UniversalMips.JrRa); a.I(9, Sp, Sp, 0x20);

        // blow_ahead: v0 = how far ahead of him the nearest thing is that he would hit (to its edge; 0x7FFF: nothing).
        const int F = 0x48, Middle = 0x10;
        a.L("blow_ahead");
        a.I(9, Sp, Sp, -F); a.Sw(Ra, Sp, F - 4); a.Sw(S0, Sp, F - 8); a.Sw(S1, Sp, F - 12); a.Sw(S2, Sp, F - 16); a.Sw(S3, Sp, F - 20);
        a.La(S0, ActiveObjects); a.Li(S2, 0x7FFF);
        a.L("ahead_look");
        a.Lw(S1, S0, 0); a.R(0, S1, T0, 24, 2); a.Li(T1, 0x80); a.Bne(T0, T1, "ahead_done"); a.I(9, S0, S0, 4);
        a.Lw(T7, S1, 8); a.R(0, T7, T0, 24, 2); a.Bne(T0, T1, "ahead_look");
        a.Lbu(T0, S1, 0x48); a.I(11, T0, T0, 0x80); a.Beq(T0, Zero, "ahead_look");
        a.La(T9, SpyroPosition);
        for (int i = 0; i < 3; i++)
        {
            int way = i == 0 ? T1 : i == 1 ? T2 : T3;
            a.Lw(way, S1, 0xC + 4 * i); a.Lw(T0, T9, 4 * i); a.Subu(way, way, T0);
            a.Move(T0, way); Abs(a, T0, "ahead_abs" + i); a.I(10, T0, T0, i == 2 ? HunterBow.BlowUp : 8000); a.Beq(T0, Zero, "ahead_look");
        }
        a.Move(T8, T1); Facing(a, T4, T5);                                       // t8, t2: the way there
        Mult(a, T8, T4, T0); Mult(a, T2, T5, T1); a.Addu(T3, T0, T1); Sra(a, T3, T3, 12); a.Bltz(T3, "ahead_look");           // t3: ahead
        Mult(a, T8, T5, T0); Mult(a, T2, T4, T1); a.Subu(T6, T0, T1); Sra(a, T6, T6, 12); Abs(a, T6, "ahead_abs3");           // t6: aside
        Lhu(a, T4, T7, 6); a.I(9, T4, T1, HunterBow.BlowAside); a.Slt(T0, T6, T1); a.Beq(T0, Zero, "ahead_look");
        a.Subu(S3, T3, T4); a.Slt(T0, S3, S2); a.Beq(T0, Zero, "ahead_look");                                                    // s3: to its edge
        a.I(10, S3, T0, HunterBow.BlowStart + 600); a.Beq(T0, Zero, "ahead_look"); a.I(10, S3, T0, -400); a.Bne(T0, Zero, "ahead_look");
        Lhu(a, A0, S1, 0x36); Among(a, hunter.Kinds.Idle, hunter.Kinds.Counting); a.Bne(V0, Zero, "ahead_look");
        // No wall may stand between them.
        a.La(T9, SpyroPosition);
        for (int i = 0; i < 3; i++) { a.Lw(T0, T9, 4 * i); a.Lw(T1, S1, 0xC + 4 * i); if (i == 2) a.I(9, T1, T1, HunterPackage.Feet); a.Addu(T0, T0, T1); Sra(a, T0, T0, 1); a.Sw(T0, Sp, Middle + 4 * i); }
        a.I(9, Sp, A0, Middle); a.Li(A1, ArrowRadius); a.Li(A2, ArrowRadius); a.Call(SphereHit); a.Bne(V0, Zero, "ahead_look");
        a.Move(S2, S3); a.J("ahead_look");
        a.L("ahead_done");
        a.Move(V0, S2);
        a.Lw(Ra, Sp, F - 4); a.Lw(S0, Sp, F - 8); a.Lw(S1, Sp, F - 12); a.Lw(S2, Sp, F - 16); a.Lw(S3, Sp, F - 20); a.Part.Emit(UniversalMips.JrRa); a.I(9, Sp, Sp, F);
        if (!hunter.Crackles) return;

        // sparks: they fly off all round where his scepter lands (s0 the data).
        a.L("sparks");
        a.I(9, Sp, Sp, -0x20); a.Sw(Ra, Sp, 0x1C); a.Sw(S1, Sp, 0x18); a.Sw(S2, Sp, 0x14);
        FirstShot(a, hunter, S2, S0);
        a.Li(S1, Math.Min(HunterBow.BlowSparks, hunter.Shots));
        a.L("spark_next");
        a.Lw(T0, S2, ALife); a.Bne(T0, Zero, "spark_flies");
        Facing(a, T4, T5); a.La(T9, SpyroPosition); a.Li(T6, SparkAhead);
        Mult(a, T4, T6, T0); Sra(a, T0, T0, 12); a.Lw(T1, T9, 0); a.Addu(T0, T0, T1); a.Sw(T0, S2, 0xC);
        Mult(a, T5, T6, T0); Sra(a, T0, T0, 12); a.Lw(T1, T9, 4); a.Addu(T0, T0, T1); a.Sw(T0, S2, 0x10);
        a.Lw(T0, T9, 8); a.I(9, T0, T0, 120 - HunterPackage.Feet); a.Sw(T0, S2, 0x14); a.Sb(Zero, S2, 0x44); a.Sb(Zero, S2, 0x45);
        a.LbuAbs(A0, SpyroFacing); a.Li(T0, HunterBow.BlowSparkApart); Mult(a, S1, T0, T1); a.Addu(A0, A0, T1); a.I(9, A0, A0, -HunterBow.BlowSparkApart * (HunterBow.BlowSparks + 1) / 2);
        a.Jal("arrow_off");
        a.L("spark_flies");
        a.I(9, S1, S1, -1); a.I(9, S2, S2, ArrowBytes); a.Bne(S1, Zero, "spark_next");
        a.Lw(Ra, Sp, 0x1C); a.Lw(S1, Sp, 0x18); a.Lw(S2, Sp, 0x14); a.Part.Emit(UniversalMips.JrRa); a.I(9, Sp, Sp, 0x20);
    }
    /// <summary>How far ahead of him the scepter lands.</summary>
    private const int SparkAhead = 700;

    /// <summary>A shot (s2 its row) that waits or tumbles, a tick; it goes on to "bow_next".</summary>
    private static void EmitLoose(Asm a, HunterParts hunter)
    {
        a.L("bow_notflying");
        a.Li(T2, Waiting); a.Bne(T1, T2, "bow_loose");
        // It has met something: when that one minds, the shot is gone; when nothing comes of it, off it bounces, away from there.
        a.Lw(T8, S2, AMet); a.Lbu(T2, T8, 0x48); Lhu(a, A0, T8, 0x36); a.I(11, T2, T3, 0x80); a.Beq(T3, Zero, "bow_gone");
        a.R(0, T2, T2, 16, 0); a.R(T2, A0, T2, 0, 0x25); a.Lw(T3, S2, AWas); a.Beq(T2, T3, "bow_same");
        // (The chest a flame makes shake changes its state too: nothing comes of that.)
        Among(a, 0, hunter.Kinds.Idle); a.Beq(V0, Zero, "bow_gone");
        a.L("bow_same");
        a.Lw(T0, S2, ALife); a.Bne(T0, Zero, "bow_next");
        a.Li(A0, 6); a.Li(A1, 70); a.Li(A3, 0x20); a.LwAbs(V0, ParticleSpawn); a.I(9, S2, A2, 0xC); a.R(V0, 0, Ra, 0, 9); a.Nop();     // (sparks)
        if (hunter.Clinks) a.Jal("clink");
        // (Straight back or a little to either side.)
        a.Jal("luck"); a.I(12, V0, T0, 63); a.R(0, V0, V0, 8, 2); a.I(12, V0, V0, 31); a.Addu(T0, T0, V0);
        a.Lbu(A0, S2, 0x46); a.Addu(A0, A0, T0); a.I(9, A0, A0, 128 - HunterBow.BounceAside); a.Jal("arrow_off"); a.J("bow_next");
        a.L("bow_loose");
        for (int i = 0; i < 3; i++)
        {
            a.Lw(T0, S2, 0xC + 4 * i); a.Lw(T1, S2, AStep + 4 * i); a.Addu(T0, T0, T1); a.Sw(T0, S2, 0xC + 4 * i);
            if (i == 2) { a.I(9, T1, T1, -4 * HunterBow.BounceFall); a.Sw(T1, S2, AStep + 8); }
        }
        a.Lbu(T0, S2, 0x45); a.I(9, T0, T0, HunterBow.Tumble); a.Sb(T0, S2, 0x45);
        if (hunter.Crackles) { a.Lbu(T0, S2, 0x44); a.I(9, T0, T0, 77); a.Sb(T0, S2, 0x44); }
        a.I(9, S2, A0, 0xC); a.Li(A1, ArrowRadius); a.Li(A2, ArrowRadius); a.Call(SphereHit); a.Beq(V0, Zero, "bow_next");
        a.L("bow_gone");
        a.Sw(Zero, S2, ALife); a.J("bow_next");
    }

    private static void EmitBounce(Asm a, HunterParts hunter)
    {
        // luck: v0 = any number (15 bits), by what came before and where he stands (s0 the data). Uses t0, t1.
        a.L("luck");
        a.Lw(V0, S0, HLuck); a.LwAbs(T0, SpyroPosition); a.Addu(V0, V0, T0); a.Li(T1, 0x6255); Mult(a, V0, T1, V0); a.I(9, V0, V0, 0x3619); a.Sw(V0, S0, HLuck);
        a.R(0, V0, V0, 17, 2); a.Ret();

        // arrow_off: the shot at s2 tumbles away (a0: the way it goes).
        a.L("arrow_off");
        a.I(9, Sp, Sp, -0x18); a.Sw(Ra, Sp, 0x10);
        a.I(12, A0, A0, 0xFF); a.Sb(A0, S2, 0x46); a.R(0, A0, T0, 1, 0); a.Li(T3, 2 * HunterBow.BounceSpeed);
        foreach (var (table, axis) in new[] { (Cosines, 0), (Sines, 4) })
        { a.La(T1, table); a.Addu(T1, T1, T0); a.I(33, T1, T2, 0); a.Nop(); Mult(a, T2, T3, T2); Sra(a, T2, T2, 12); a.Sw(T2, S2, AStep + axis); }
        a.Jal("luck"); a.I(12, V0, V0, 127); a.I(9, V0, V0, 2 * HunterBow.BounceUp - 64); a.Sw(V0, S2, AStep + 8);
        a.Li(T0, Loose); a.Sw(T0, S2, AState); a.Li(T0, HunterBow.BounceUpdates); a.Sw(T0, S2, ALife);
        if (hunter.Crackles) { a.Li(T0, hunter.Arrow + 1); a.Sb(T0, S2, 0x3C); a.Sb(T0, S2, 0x3D); }                             // (a small spark of it)
        a.Lw(Ra, Sp, 0x10); a.Part.Emit(UniversalMips.JrRa); a.I(9, Sp, Sp, 0x18);

        if (!hunter.Clinks) return;
        // clink: the sound of it lies behind the shot's own. The game reads where a sound's sample lies as it is asked for it: for that moment the shot's says so.
        a.L("clink");
        a.I(9, Sp, Sp, -0x20); a.Sw(Ra, Sp, 0x1C); a.Sw(S1, Sp, 0x18);
        a.LwAbs(S1, SoundRecords); a.I(9, S1, S1, 20 * HunterSound.FirstGameFlame); a.Lw(T0, S1, 0); a.I(9, T0, T0, HunterSound.FirstGameClinkAt); a.Sw(T0, S1, 0);
        a.Jal("twang");
        a.Lw(T0, S1, 0); a.I(9, T0, T0, -HunterSound.FirstGameClinkAt); a.Sw(T0, S1, 0);
        a.Lw(Ra, Sp, 0x1C); a.Lw(S1, Sp, 0x18); a.Part.Emit(UniversalMips.JrRa); a.I(9, Sp, Sp, 0x20);
        // twang: his shot's sound, once.
        a.L("twang");
        a.Li(A0, HunterSound.FirstGameFlame); a.Move(A1, Zero); a.Li(A2, 16); a.Part.Emit(UniversalMips.EncodeJ(2, NativeSwimming.PlaySound)); a.Move(A3, Zero);
    }
}
