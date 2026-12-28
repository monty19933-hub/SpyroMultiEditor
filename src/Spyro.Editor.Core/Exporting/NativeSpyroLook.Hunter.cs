using System.Buffers.Binary;
using Spyro.Editor.Core.Hunter;
using Spyro.Editor.Core.Spyro2ToSpyro1;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.Exporting;

/// <summary>Playing as Hunter the cheetah in Spyro the Dragon: he takes Spyro's place as Spyro 2's Spyro does
/// (<see cref="LevelCode"/>), and the level's added code gives him his own moves:
/// <list type="bullet">
/// <item>Circle draws his bow instead of breathing fire (the game never sees Circle in play). The arrow flies at the nearest
/// thing ahead that can be hit, or straight on, and hits it as a flame does (object +0x18, 0x10000), so everything fire
/// opens, breaks or beats, an arrow does too. A wall stops it. Not while he charges or swims under water.</item>
/// <item>Square is Spyro's charge as a cheetah's gallop on all fours, faster than Spyro's (<see cref="CheetahThrust"/>).</item>
/// <item>A glide brings out his wings.</item>
/// </list></summary>
public static partial class NativeSpyroLook
{
    /// <summary>What the level's code needs to know of his package (indexes of its animations) and his bow's place from Spyro's position.</summary>
    internal sealed record HunterParts(int Standing, int Running, int ShootRunning, int ShootRunningAway, int Shoot, int ShootAir, int Talking, int Arrow, byte[] Own,
        (int Ahead, int Right, int Up) Bow)
    {
        /// <summary>Walking, jogging and stopping (a slimmer Hunter only runs: his running's index), and the gallop.</summary>
        public int Walking { get; init; }
        public int Jogging { get; init; }
        public int Stopping { get; init; }
        public int Gallop { get; init; }
        /// <summary>For each movement on the ground: 1/256 of a frame's 64 parts for each unit he gets on, and the least it goes a tick; 0: its own time.</summary>
        public byte[] Paces { get; init; } = [];
        public byte[] Least { get; init; } = [];
        /// <summary>His shot: units a tick, ticks it flies, and how many fly at once.</summary>
        public int ShotSpeed { get; init; } = ArrowSpeed;
        public int ShotTicks { get; init; } = HunterBow.Updates;
        public int Shots => Glow != null ? HunterBow.MightyShots : Arrows;
        /// <summary>An arrow sinks at the end of its way; lightning crackles, and comes apart into small sparks.</summary>
        public bool Sinks { get; init; }
        public bool Crackles => Glow != null;
        /// <summary>His blow (-1: this level has no room for it), its last frame, and his first movement in which there is none (gliding).</summary>
        public int Blow { get; init; } = -1;
        public int BlowLast { get; init; }
        public int InTheAir { get; init; }
        /// <summary>The level's classes that are no plain targets (<see cref="FirstGameTargets.Of"/>), and whether his shot's sound and its clink lie in the level's sounds.</summary>
        public (int[] Classes, int Idle, int Counting) Kinds { get; init; } = ([], 0, 0);
        public bool Clinks { get; init; }
        /// <summary>His eyes with a fairy's power on him (with it he shoots three at once), and where their colours lie in the level's picture memory.</summary>
        internal GlowingEyes? Glow { get; init; }
        public (int X, int Y) EyePlace { get; init; }
    }

    // ---- The bow ----
    /// <summary>The shot, tick by tick (30 a second): the frame of the drawing movement and its blend; the arrow leaves at
    /// <see cref="ReleaseTick"/>, and from <see cref="NextShotTick"/> on Circle draws the next one.</summary>
    internal static readonly (byte Frame, byte Blend)[] ShotTicks = [(0, 0), (0, 32), (1, 0), (1, 32), (2, 0), (3, 0), (3, 16), (3, 32), (3, 48), (4, 0), (4, 0)];
    public const int ReleaseTick = 5, NextShotTick = 8;
    /// <summary>An arrow: units a tick (and Spyro's own speed / 32 on top), how near it must pass, and its room to walls.</summary>
    public const int ArrowSpeed = 700, ArrowReach = 260, ArrowRadius = 0x40, Arrows = 2;
    /// <summary>What he aims at: at most this far ahead, and to the side by at most a share (eighths) of the way there.</summary>
    public const int AimFar = HunterBow.AimFar, AimNear = 100, AimSideEighths = 4;
    private const uint FlameHit = 0x10000;
    private const uint Cosines = 0x8006CC78, Sines = 0x8006CBF8, ActiveObjects = 0x800700F4, ParticleSpawn = 0x800758E4, Pressed = 0x80077378,
        VecMagnitude = 0x800171FC, VecScaleTo = 0x800175B8, SphereHit = 0x8004BE4C, Atan2 = 0x80016AB4;
    private const int ButtonCircle = 0x20;
    private const int RescueState = 8;
    /// <summary>A rescue's part in which the dragon talks and a second Spyro (the scene's own actor, class 0x1FF, standing where
    /// the player stands) answers: Hunter takes that actor's place too. The phase, and the scene's call that turns its actors
    /// into what is drawn.</summary>
    private const uint RescuePhase = 0x80077058, TalkPass = 0x8001D28C;
    private const int TalkPhase = 4, TalkHostAt = 26;

    // ---- The gallop's speed ----
    /// <summary>The push of Spyro's charge (USA 0x80044FE0, 0x240 a tick against a drag of 7.3%), and the cheetah's: about a quarter faster.</summary>
    public const uint ChargeThrust = 0x80044FE0;
    public const int SpyroThrust = 0x240, CheetahThrust = 0x2D0;
    /// <summary>The dragon rescue's three places that draw Spyro, and the fade when he loses a life: they draw Hunter instead.</summary>
    internal static readonly uint[] SceneCalls = [0x8001D178, 0x8001D4B0, 0x8001D5CC, 0x8001CD6C];

    /// <summary>The executable's part of Hunter, or of Ripto, who charges as fast as Spyro (after <see cref="PatchExe"/>; again: no change).</summary>
    public static void PatchHunter(byte[] exe)
    {
        uint own = UniversalMips.EncodeI(9, Zero, V0, SpyroThrust), cheetah = UniversalMips.EncodeI(9, Zero, V0, CheetahThrust), fast = AsRipto ? own : cheetah;
        if (Word(exe, ChargeThrust) != own && Word(exe, ChargeThrust) != cheetah) throw new InvalidDataException("The executable's charge differs from the USA game's, which Hunter's gallop changes.");
        uint draw = UniversalMips.EncodeJ(3, SpyroDraw), host = UniversalMips.EncodeJ(3, Host);
        if (SceneCalls.Any(c => Word(exe, c) != draw && Word(exe, c) != host)) throw new InvalidDataException("The executable's rescue scene differs from the USA game's, which Hunter stands in.");
        uint pass = UniversalMips.EncodeJ(3, ObjectPass), talk = UniversalMips.EncodeJ(3, Host + 4 * TalkHostAt);
        if (Word(exe, TalkPass) != pass && Word(exe, TalkPass) != talk) throw new InvalidDataException("The executable's rescue scene differs from the USA game's, which Hunter stands in.");
        Put(exe, TalkPass, talk);
        Put(exe, ChargeThrust, fast);
        foreach (uint call in SceneCalls) Put(exe, call, host);
    }

    /// <summary>The scene's call: the level's draw while someone stands in for Spyro, the game's own object pass otherwise.</summary>
    private static uint[] TalkHost() =>
    [
        UniversalMips.EncodeI(15, 0, At, UniversalMips.Hi(HideFlag)), UniversalMips.EncodeI(35, At, At, UniversalMips.Lo(HideFlag)),
        UniversalMips.EncodeI(15, 0, T0, UniversalMips.Hi(HostPointer)), UniversalMips.EncodeI(35, T0, T0, UniversalMips.Lo(HostPointer)),
        UniversalMips.EncodeI(5, At, 0, 3), 0, UniversalMips.EncodeJ(2, ObjectPass), 0, (uint)T0 << 21 | 8, 0,
    ];

    /// <summary>On to <paramref name="label"/> unless a rescue's dragon talks.</summary>
    private static void UnlessTalk(Asm a, string label)
    {
        a.LwAbs(T0, GameState); a.Li(T1, RescueState); a.Bne(T0, T1, label);
        a.LwAbs(T0, RescuePhase); a.Li(T1, TalkPhase); a.Bne(T0, T1, label);
    }

    /// <summary>The talk's start: the scene's dragon alone is drawn, without the second Spyro.</summary>
    private static void EmitTalkBegin(Asm a)
    {
        UnlessTalk(a, "talk_no");
        a.SwAbs(Zero, ObjectList + 4);
        a.Call(ObjectPass);
        a.La(A0, ObjectList); a.Move(A1, Zero); a.Li(A2, ObjectListBytes); a.Call(ListClear); a.Call(ObjectDraw);
        a.L("talk_no");
    }

    /// <summary>The talk's end: nothing is left for the scene's own drawing (an object pass over an empty list).</summary>
    private static void EmitTalkEnd(Asm a)
    {
        UnlessTalk(a, "talk_over");
        a.SwAbs(Zero, ObjectList); a.Call(ObjectPass);
        a.L("talk_over");
    }

    // Hunter's data (label "hunter"): the shot's tick, then the arrows: a row each, its step a tick, the ticks it has left, what it does.
    // Then how he gets on: where he was at the last picture (x, y) and which way he faced, the units since then, and those evened out (sixteenths).
    private const int HShot = 0, HArrows = 8, ArrowBytes = 0x74, AStep = 0x58, ALife = 0x64, HPlace = HArrows + Arrows * ArrowBytes, HFacing = HPlace + 8, HStep = HPlace + 12, HPace = HPlace + 16,
        HunterBytes = HPlace + 36;
    // Somebody whose eyes glow (Ripto) has more shots, in rows of their own (label "shots"); here stands how far aside a shot goes.
    private const int HAside = HArrows;
    /// <summary>Counts down while a fairy's (or a gate's) power is on him; below 0 it stays for good.</summary>
    private const uint PowerTimer = 0x80078768;
    /// <summary>What a superflame does to a thing (0x80049310): a flame's hit and one that breaks metal too.</summary>
    private const int StrongHit = 0x90000;

    private static void EmitHunterData(Asm a, HunterParts hunter)
    {
        a.L("hunter");
        byte[] data = new byte[HunterBytes];
        for (int k = 0; k < Arrows; k++) Row(data, HArrows + k * ArrowBytes, hunter.Arrow);
        if (hunter.Glow != null) data.AsSpan(HArrows, Arrows * ArrowBytes).Clear();
        Words(data);
        if (hunter.Glow == null) return;
        a.L("eyes"); Words([0, 0, 0, 0, .. hunter.Glow.Bytes(hunter.EyePlace.X, hunter.EyePlace.Y)]);          // (first: for how many ticks they have glown)
        a.L("shots");
        byte[] shots = new byte[hunter.Shots * ArrowBytes];
        for (int k = 0; k < hunter.Shots; k++) Row(shots, k * ArrowBytes, hunter.Arrow);
        Words(shots);
        static void Row(byte[] into, int at, int animation)
        {
            var row = into.AsSpan(at, 0x58);
            PuppetRow.CopyTo(row);
            row[0x3C] = row[0x3D] = (byte)animation; row[0x3E] = row[0x3F] = row[0x40] = row[0x41] = 0;
        }
        void Words(byte[] all) { for (int i = 0; i < all.Length; i += 4) a.Part.Emit(BinaryPrimitives.ReadUInt32LittleEndian(all.AsSpan(i))); }
    }

    /// <summary>The first shot's row (<paramref name="s0"/> the data, or 0: from its label).</summary>
    private static void FirstShot(Asm a, HunterParts hunter, int to, int s0)
    {
        if (hunter.Glow != null) a.LaLabel(to, "shots"); else a.I(9, s0, to, HArrows);
    }

    /// <summary>The game's routine that copies a rectangle into picture memory (LoadImage).</summary>
    private const uint Picture = 0x8005FA28;
    /// <summary>His eyes glow while a power is on him: from step to step and back; at its end they get their own colours again.</summary>
    private static void EmitEyes(Asm a)
    {
        a.LaLabel(A0, "eyes"); a.LwAbs(T0, PowerTimer); a.Lw(T1, A0, 0); a.Beq(T0, Zero, "eyes_rest");
        a.I(9, T1, T2, 1); a.Sw(T2, A0, 0); a.I(12, T1, T2, GlowingEyes.Hold - 1); a.Bne(T2, Zero, "eyes_out");
        a.R(0, T1, T1, GlowingEyes.HoldBits, 2); a.I(12, T1, T1, 2 * GlowingEyes.StepCount - 1); a.I(11, T1, T2, GlowingEyes.StepCount); a.Bne(T2, Zero, "eyes_step");
        a.I(14, T1, T1, 2 * GlowingEyes.StepCount - 1);
        a.L("eyes_step"); a.R(0, T1, T1, 5, 0); a.I(9, A0, A1, 4 + GlowingEyes.StepsAt); a.Addu(A1, A1, T1); a.J("eyes_put");
        a.L("eyes_rest"); a.Beq(T1, Zero, "eyes_out"); a.Sw(Zero, A0, 0); a.I(9, A0, A1, 4 + GlowingEyes.OwnAt);
        a.L("eyes_put"); a.I(9, A0, A0, 4); a.Call(Picture);
        a.L("eyes_out");
    }

    /// <summary>The bow (each tick of play, after the level's own update and before the game moves Spyro): Circle taken from the game, the shot's ticks, the arrows' flight.</summary>
    private static void EmitBow(Asm a, HunterParts hunter, uint swimMode)
    {
        const int Frame = 0x48;
        void Sra(int rd, int rt, int sh) => a.R(0, rt, rd, sh, 3);
        void Mult(int rs, int rt, int rd) { a.R(rs, rt, 0, 0, 0x18); a.R(0, 0, rd, 0, 0x12); a.Nop(); a.Nop(); }
        void Abs(int r, string l) { a.Bgez(r, l); a.Subu(r, Zero, r); a.L(l); }
        a.L("bow");
        a.I(9, Sp, Sp, -Frame); a.Sw(Ra, Sp, 0x40); a.Sw(S1, Sp, 0x3C); a.Sw(S2, Sp, 0x38); a.Sw(S3, Sp, 0x34); a.Sw(S0, Sp, 0x30);
        a.LaLabel(S0, "hunter");
        // Circle is his: the game sees neither the press nor the hold.
        a.La(T0, Pressed);
        a.Lw(T1, T0, 0); a.Lw(T2, T0, (int)(Held - Pressed)); a.Li(T3, ~ButtonCircle);
        a.R(T1, T3, T4, 0, 0x24); a.Sw(T4, T0, 0); a.R(T2, T3, T4, 0, 0x24); a.Sw(T4, T0, (int)(Held - Pressed));
        a.I(12, T1, S1, ButtonCircle);                                           // s1: Circle pressed now
        if (hunter.Blow >= 0) a.Jal("blow");
        // Not while he charges, is hurt or loses a life, nor under water.
        a.LwAbs(T0, MovementState);
        foreach (int state in new[] { 11, 44, 14, 29, 30, 31 }) { a.Li(T1, state); a.Beq(T0, T1, "bow_no"); }
        if (swimMode != 0) { a.LwAbs(T0, swimMode); a.Li(T1, 2); a.Beq(T0, T1, "bow_no"); }
        a.Lw(T0, S0, HShot);
        a.Bne(T0, Zero, "bow_drawing");
        a.Beq(S1, Zero, "bow_arrows");
        a.Li(T0, 1); a.Sw(T0, S0, HShot);
        // (Its sound begins with the press, as the sequels start it: the game's own hangs on Spyro's flame movement, which he doesn't make.)
        if (hunter.Clinks) a.Jal("twang");
        a.J("bow_arrows");
        a.L("bow_drawing");
        a.I(9, T0, T0, 1); a.Sw(T0, S0, HShot);
        a.Li(T1, ReleaseTick + 1); a.Bne(T0, T1, "bow_notrelease");
        a.Jal("arrow_away");
        // With a fairy's power on him two more, one to each side.
        if (hunter.Glow != null)
        {
            a.LwAbs(T0, PowerTimer); a.Beq(T0, Zero, "bow_arrows");
            foreach (int aside in new[] { HunterBow.MightyAside, -HunterBow.MightyAside }) { a.Li(T0, aside); a.Sw(T0, S0, HAside); a.Jal("arrow_away"); }
            a.Sw(Zero, S0, HAside);
        }
        a.J("bow_arrows");
        a.L("bow_notrelease");
        a.I(10, T0, T1, NextShotTick + 1); a.Bne(T1, Zero, "bow_arrows");
        a.Beq(S1, Zero, "bow_notagain"); a.Li(T0, 2); a.Sw(T0, S0, HShot);
        if (hunter.Clinks) a.Jal("twang");
        a.J("bow_arrows");
        a.L("bow_notagain");
        a.I(10, T0, T1, ShotTicks.Length + 1); a.Bne(T1, Zero, "bow_arrows");
        a.L("bow_no");
        a.Sw(Zero, S0, HShot);
        // The arrows: two half steps a tick, each looking for a hit.
        a.L("bow_arrows");
        a.Li(S3, hunter.Shots); FirstShot(a, hunter, S2, S0);
        a.L("bow_arrow");
        a.Lw(T0, S2, ALife); a.Beq(T0, Zero, "bow_next");
        a.I(9, T0, T0, -1); a.Sw(T0, S2, ALife);
        a.Lw(T1, S2, AState); a.Bne(T1, Zero, "bow_notflying");
        // An arrow sinks at the end of its way.
        if (hunter.Sinks)
        {
            a.I(10, T0, T1, HunterBow.SinkFrom); a.Beq(T1, Zero, "bow_level");
            a.Lw(T1, S2, AStep + 8); a.I(9, T1, T1, -4 * HunterBow.Sink); a.Sw(T1, S2, AStep + 8); a.Lbu(T1, S2, 0x45); a.I(9, T1, T1, -HunterBow.SinkTurn); a.Sb(T1, S2, 0x45);
            a.L("bow_level");
        }
        a.Jal("arrow_step"); a.Lw(T0, S2, ALife); a.Beq(T0, Zero, "bow_next"); a.Lw(T0, S2, AState); a.Bne(T0, Zero, "bow_next");
        a.Jal("arrow_step"); a.J("bow_next");
        EmitLoose(a, hunter);
        a.L("bow_next");
        a.I(9, S3, S3, -1); a.I(9, S2, S2, ArrowBytes); a.Bne(S3, Zero, "bow_arrow");
        if (hunter.Glow != null) EmitEyes(a);
        a.Lw(Ra, Sp, 0x40); a.Lw(S1, Sp, 0x3C); a.Lw(S2, Sp, 0x38); a.Lw(S3, Sp, 0x34); a.Lw(S0, Sp, 0x30);
        a.Part.Emit(UniversalMips.JrRa); a.I(9, Sp, Sp, Frame);

        if (hunter.Blow >= 0) EmitBlow(a, hunter);
        EmitBounce(a, hunter);
        EmitAmong(a);

        // arrow_step: the arrow at s2 half a tick on; into a wall it is gone, and at something that can be hit it waits whether that one minds.
        a.L("arrow_step");
        a.I(9, Sp, Sp, -0x20); a.Sw(Ra, Sp, 0x18);
        if (hunter.Glow != null) { a.Lbu(T0, S2, 0x44); a.I(9, T0, T0, 77); a.Sb(T0, S2, 0x44); }                // (lightning never looks the same twice)
        for (int i = 0; i < 3; i++) { a.Lw(T0, S2, 0xC + 4 * i); a.Lw(T1, S2, AStep + 4 * i); Sra(T1, T1, 1); a.Addu(T0, T0, T1); a.Sw(T0, S2, 0xC + 4 * i); }
        a.La(T9, ActiveObjects);
        a.L("hit_look");
        a.Lw(T8, T9, 0); a.R(0, T8, T0, 24, 2); a.Li(T1, 0x80); a.Bne(T0, T1, "hit_none");              // the list's end
        a.I(9, T9, T9, 4);
        a.Lw(T7, T8, 8); a.R(0, T7, T0, 24, 2); a.Li(T1, 0x80); a.Bne(T0, T1, "hit_look");             // something that can be hit
        a.Lbu(T0, T8, 0x48); a.I(11, T0, T0, 0x80); a.Beq(T0, Zero, "hit_look");
        a.I(37, T7, T6, 6); a.Nop(); a.I(9, T6, T6, ArrowReach);                                       // its radius and a little more
        for (int i = 0; i < 2; i++)
        {
            a.Lw(T0, S2, 0xC + 4 * i); a.Lw(T1, T8, 0xC + 4 * i); a.Subu(T0, T0, T1); Abs(T0, "hit_abs" + i);
            a.Slt(T1, T0, T6); a.Beq(T1, Zero, "hit_look");
        }
        a.Lw(T0, S2, 0x14); a.Lw(T1, T8, 0x14); a.Subu(T0, T0, T1);                                     // above its foot, below its top
        a.I(10, T0, T1, -ArrowReach); a.Bne(T1, Zero, "hit_look");
        a.I(37, T7, T1, 0); a.Nop(); a.I(9, T1, T1, ArrowReach); a.Slt(T1, T1, T0); a.Bne(T1, Zero, "hit_look");
        a.Lw(T0, T8, 0x18); a.I(15, 0, T1, (int)(FlameHit >> 16));
        if (hunter.Glow != null) { a.LwAbs(T2, PowerTimer); a.Beq(T2, Zero, "hit_plain"); a.I(15, 0, T1, StrongHit >> 16); a.L("hit_plain"); }  // with the power on him, as hard as a superflame
        a.R(T0, T1, T0, 0, 0x25); a.Sw(T0, T8, 0x18);
        Lhu(a, T9, T8, 0x36); a.Move(A0, T9); Among(a, hunter.Kinds.Idle, hunter.Kinds.Classes.Length);
        a.Li(A0, 10); a.Li(A1, 70); a.Li(A3, 0x20); a.Bne(V0, Zero, "arrow_gone");
        a.Li(T0, Waiting); a.Sw(T0, S2, AState); a.Li(T0, BounceWait); a.Sw(T0, S2, ALife);
        a.Sw(T8, S2, AMet); a.Lbu(T0, T8, 0x48); a.R(0, T0, T0, 16, 0); a.R(T0, T9, T0, 0, 0x25); a.Sw(T0, S2, AWas);
        for (int i = 0; i < 3; i++) { a.Lw(T0, S2, 0xC + 4 * i); a.Lw(T1, S2, AStep + 4 * i); Sra(T1, T1, 1); a.Subu(T0, T0, T1); a.Sw(T0, S2, 0xC + 4 * i); }      // (a step back: outside of it)
        a.J("arrow_puff");
        a.L("hit_none");
        a.I(9, S2, A0, 0xC); a.Li(A1, ArrowRadius); a.Li(A2, ArrowRadius); a.Call(SphereHit);
        a.Beq(V0, Zero, "arrow_flies");
        a.Li(A0, 4); a.Li(A1, 2); a.Li(A3, 0);
        a.L("arrow_gone");
        a.Sw(Zero, S2, ALife);
        a.L("arrow_puff");
        a.LwAbs(V0, ParticleSpawn); a.I(9, S2, A2, 0xC); a.R(V0, 0, Ra, 0, 9); a.Nop();
        a.L("arrow_flies");
        a.Lw(Ra, Sp, 0x18); a.Part.Emit(UniversalMips.JrRa); a.I(9, Sp, Sp, 0x20);

        // arrow_away: an arrow from the bow at what he aims at (s0 the data).
        a.L("arrow_away");
        a.I(9, Sp, Sp, -0x40); a.Sw(Ra, Sp, 0x3C); a.Sw(S1, Sp, 0x38); a.Sw(S2, Sp, 0x34); a.Sw(S3, Sp, 0x30);
        FirstShot(a, hunter, S2, S0);
        for (int k = 1; k < hunter.Shots; k++)
        {
            a.Lw(T0, S2, ALife); a.Beq(T0, Zero, "away_free");
            a.I(9, S2, S2, ArrowBytes);                                         // this one still flies: the next (the last over again when all do)
        }
        a.L("away_free");
        a.LbuAbs(T0, SpyroFacing);
        if (hunter.Glow != null) { a.Lw(T1, S0, HAside); a.Addu(T0, T0, T1); a.I(12, T0, T0, 0xFF); }
        a.R(0, T0, T0, 1, 0);
        a.La(T1, Cosines); a.Addu(T1, T1, T0); a.I(33, T1, S1, 0);              // s1: the cosine of the way he faces
        a.La(T1, Sines); a.Addu(T1, T1, T0); a.I(33, T1, S3, 0); a.Nop();       // s3: its sine
        // The bow: ahead, to his right (the sine, minus the cosine) and up.
        a.La(T9, SpyroPosition);
        var (ahead, right, up) = hunter.Bow;
        a.Li(T0, ahead); Mult(S1, T0, T1); a.Li(T0, right); Mult(S3, T0, T2); a.Addu(T1, T1, T2); Sra(T1, T1, 12); a.Lw(T0, T9, 0); a.Addu(T0, T0, T1); a.Sw(T0, S2, 0xC);
        a.Li(T0, ahead); Mult(S3, T0, T1); a.Li(T0, right); Mult(S1, T0, T2); a.Subu(T1, T1, T2); Sra(T1, T1, 12); a.Lw(T0, T9, 4); a.Addu(T0, T0, T1); a.Sw(T0, S2, 0x10);
        a.Lw(T0, T9, 8); a.I(9, T0, T0, up); a.Sw(T0, S2, 0x14);
        // Straight ahead unless there is something to aim at.
        a.Sw(S1, Sp, 0x10); a.Sw(S3, Sp, 0x14); a.Sw(Zero, Sp, 0x18);
        if (hunter.Glow != null) { a.Lw(T0, S0, HAside); a.Bne(T0, Zero, "aim_done"); }
        a.Li(T5, 0x7FFF);                                                       // t5: the best so far (its way ahead and twice its way aside)
        a.La(T9, ActiveObjects);
        a.L("aim_look");
        a.Lw(T8, T9, 0); a.R(0, T8, T0, 24, 2); a.Li(T1, 0x80); a.Bne(T0, T1, "aim_done");
        a.I(9, T9, T9, 4);
        a.Lw(T7, T8, 8); a.R(0, T7, T0, 24, 2); a.Li(T1, 0x80); a.Bne(T0, T1, "aim_look");
        a.Lbu(T0, T8, 0x48); a.I(11, T0, T0, 0x80); a.Beq(T0, Zero, "aim_look");
        if (hunter.Kinds.Counting > 0) { Lhu(a, A0, T8, 0x36); Among(a, 0, hunter.Kinds.Counting); a.Bne(V0, Zero, "aim_look"); }      // (nothing a shot is good for)
        a.Lw(T1, T8, 0xC); a.Lw(T0, S2, 0xC); a.Subu(T1, T1, T0);               // t1, t2: how far it is
        a.Lw(T2, T8, 0x10); a.Lw(T0, S2, 0x10); a.Subu(T2, T2, T0);
        a.Move(T0, T1); Abs(T0, "aim_abs1"); a.I(10, T0, T0, AimFar); a.Beq(T0, Zero, "aim_look");
        a.Move(T0, T2); Abs(T0, "aim_abs2"); a.I(10, T0, T0, AimFar); a.Beq(T0, Zero, "aim_look");
        Mult(T1, S1, T3); Mult(T2, S3, T4); a.Addu(T3, T3, T4); Sra(T3, T3, 12);  // t3: ahead
        a.I(10, T3, T0, AimNear); a.Bne(T0, Zero, "aim_look"); a.I(10, T3, T0, AimFar); a.Beq(T0, Zero, "aim_look");
        Mult(T1, S3, T4); Mult(T2, S1, T0); a.Subu(T4, T4, T0); Sra(T4, T4, 12); Abs(T4, "aim_abs3");   // t4: aside
        a.I(9, Zero, T0, AimSideEighths); Mult(T3, T0, T0); Sra(T0, T0, 3); a.I(9, T0, T0, 150); a.Slt(T0, T0, T4); a.Bne(T0, Zero, "aim_look");
        a.I(37, T7, T6, 0); a.Nop(); a.R(0, T6, T6, 1, 2);                       // half its height
        a.Lw(T0, T8, 0x14); a.Addu(T6, T6, T0); a.Lw(T0, S2, 0x14); a.Subu(T6, T6, T0);                  // t6: how far up
        a.Move(T0, T6); Abs(T0, "aim_abs4"); a.I(9, T3, T7, 400); a.Slt(T0, T7, T0); a.Bne(T0, Zero, "aim_look");
        a.R(0, T4, T4, 1, 0); a.Addu(T4, T4, T3); a.Slt(T0, T4, T5); a.Beq(T0, Zero, "aim_look");
        a.Move(T5, T4); a.Sw(T1, Sp, 0x10); a.Sw(T2, Sp, 0x14); a.Sw(T6, Sp, 0x18);
        a.J("aim_look");
        a.L("aim_done");
        a.I(9, Sp, A0, 0x10); a.Li(A1, 1); a.Call(VecMagnitude);
        a.I(9, Sp, A0, 0x10); a.Move(A1, V0); a.LwAbs(A2, GroundSpeed); Sra(A2, A2, 5); a.I(9, A2, A2, hunter.ShotSpeed); a.Call(VecScaleTo);
        for (int i = 0; i < 3; i++) { a.Lw(T0, Sp, 0x10 + 4 * i); a.Sw(T0, S2, AStep + 4 * i); }
        // It points the way it flies.
        a.Lw(A0, Sp, 0x10); a.Lw(A1, Sp, 0x14); a.Move(A2, Zero); a.Call(Atan2); a.Sb(V0, S2, 0x46);
        a.I(9, Sp, A0, 0x10); a.Move(A1, Zero); a.Call(VecMagnitude);
        a.Move(A0, V0); a.Lw(A1, Sp, 0x18); a.Move(A2, Zero); a.Call(Atan2); a.Sb(V0, S2, 0x45); a.Sb(Zero, S2, 0x44);
        a.Li(T0, hunter.ShotTicks); a.Sw(T0, S2, ALife); a.Sw(Zero, S2, AState);
        if (hunter.Crackles) { a.Li(T0, hunter.Arrow); a.Sb(T0, S2, 0x3C); a.Sb(T0, S2, 0x3D); }
        a.Lw(Ra, Sp, 0x3C); a.Lw(S1, Sp, 0x38); a.Lw(S2, Sp, 0x34); a.Lw(S3, Sp, 0x30);
        a.Part.Emit(UniversalMips.JrRa); a.I(9, Sp, Sp, 0x40);
    }

    private const int DrivenTiming = 3;

    /// <summary>Up to this many units a tick he walks, and up to <see cref="JogTop"/> he jogs; <see cref="PaceKeep"/> further he keeps to what he does.</summary>
    public const int WalkTop = 48, JogTop = 104, PaceKeep = 6;
    /// <summary>A jump of more than this between two pictures is no step.</summary>
    private const int FarthestStep = 1200;
    /// <summary>Turning on the spot he steps round: units for each 1/256 turn.</summary>
    private const int TurnSteps = 5;

    /// <summary>How far he got since the last picture (t9 the data; t registers only): he walks, jogs or runs by that, not by which animation Spyro plays.</summary>
    private static void EmitHunterPace(Asm a)
    {
        void Abs(int r, string l) { a.Bgez(r, l); a.Subu(r, Zero, r); a.L(l); }
        a.LwAbs(T0, GameState); a.Beq(T0, Zero, "pace_on"); a.Li(T1, RescueState); a.Bne(T0, T1, "pace_none");
        a.L("pace_on");
        a.LaLabel(T9, "hunter");
        a.LwAbs(T1, SpyroPosition); a.Lw(T2, T9, HPlace); a.Sw(T1, T9, HPlace); a.Subu(T1, T1, T2); Abs(T1, "pace_x");
        a.LwAbs(T3, SpyroPosition + 4); a.Lw(T4, T9, HPlace + 4); a.Sw(T3, T9, HPlace + 4); a.Subu(T3, T3, T4); Abs(T3, "pace_y");
        a.Slt(T2, T1, T3); a.Beq(T2, Zero, "pace_long"); a.Move(T4, T1); a.Move(T1, T3); a.Move(T3, T4);     // t1 the longer, t3 the shorter
        a.L("pace_long");
        a.R(0, T3, T4, 1, 0); a.Addu(T3, T3, T4); a.R(0, T3, T3, 3, 2); a.Addu(T1, T1, T3);                      // longer + 3/8 of the shorter
        a.LbuAbs(T3, SpyroFacing); a.Lw(T4, T9, HFacing); a.Sw(T3, T9, HFacing); a.Subu(T3, T3, T4);
        a.R(0, T3, T3, 24, 0); a.R(0, T3, T3, 24, 3); Abs(T3, "pace_turn");
        a.R(0, T3, T4, 2, 0); a.Addu(T3, T3, T4);                                                                 // (TurnSteps)
        a.Slt(T4, T1, T3); a.Beq(T4, Zero, "pace_steps"); a.Move(T1, T3); a.L("pace_steps");
        a.I(10, T1, T2, FarthestStep); a.Bne(T2, Zero, "pace_near"); a.Move(T1, Zero); a.L("pace_near");
        a.Sw(T1, T9, HStep);
        a.R(0, T1, T1, 4, 0); a.Lw(T2, T9, HPace); a.Subu(T1, T1, T2); a.R(0, T1, T1, 2, 3); a.Addu(T2, T2, T1); a.Sw(T2, T9, HPace);
        a.L("pace_none");
    }

    /// <summary>v0 = walking, jogging or running, by his pace (s2 the row: what he does now).</summary>
    private static void EmitHunterGait(Asm a, HunterParts hunter)
    {
        a.LaLabel(T9, "hunter"); a.Lw(T2, T9, HPace); a.R(0, T2, T2, 4, 2);
        a.Lbu(T3, S2, 0x3D);
        a.Li(T1, hunter.Walking); a.Bne(T3, T1, "gait_notwalk"); a.I(9, T2, T2, -PaceKeep); a.L("gait_notwalk");
        a.Li(T1, hunter.Running); a.Bne(T3, T1, "gait_notrun"); a.I(9, T2, T2, PaceKeep); a.L("gait_notrun");
        a.Li(V0, hunter.Walking); a.I(10, T2, T1, WalkTop); a.Bne(T1, Zero, "gait_done");
        a.Li(V0, hunter.Jogging); a.I(10, T2, T1, JogTop); a.Bne(T1, Zero, "gait_done");
        a.Li(V0, hunter.Running);
        a.L("gait_done");
    }

    /// <summary>Which of his movements shows (in front of the look's own picking): in a rescue what the scene does with him, the
    /// bow while he shoots, and on the ground walking, jogging or running.</summary>
    private static void EmitHunterPick(Asm a, HunterParts hunter, uint swimMode)
    {
        EmitHunterPace(a);
        a.LwAbs(T0, GameState); a.Li(T1, RescueState); a.Bne(T0, T1, "hpick_play");
        a.Li(V1, OwnTiming);
        a.LwAbs(T0, RescuePhase); a.Li(T1, TalkPhase); a.Bne(T0, T1, "hpick_scene"); a.Li(V0, hunter.Talking); a.J("pick_done");
        // The scene leads him round the dragon and turns him to it: he goes there on his feet.
        a.L("hpick_scene");
        a.LaLabel(T9, "hunter"); a.Lw(T0, T9, HPace); a.I(10, T0, T1, 5 << 4); a.Li(V0, hunter.Standing); a.Bne(T1, Zero, "pick_done");
        a.J("hpick_gait");
        a.L("hpick_play");
        a.LaLabel(T9, "hunter");
        if (hunter.Blow >= 0)
        {
            // (In play and paused; losing a life shows itself.)
            a.Lw(T8, T9, HBlow); a.Beq(T8, Zero, "hpick_noblow"); a.LwAbs(T0, GameState); a.I(11, T0, T0, 4); a.Beq(T0, Zero, "hpick_noblow");
            a.Li(V1, DrivenTiming); a.Li(V0, hunter.Blow); a.J("pick_done");
            a.L("hpick_noblow");
        }
        a.Lw(T8, T9, HShot); a.Beq(T8, Zero, "hpick_none");
        a.LwAbs(T0, MovementState);
        foreach (int winged in new[] { 15, 16, 23, 32, 33, 34 }) { a.Li(T1, winged); a.Beq(T0, T1, "hpick_none"); }
        a.Li(V1, DrivenTiming); a.Li(V0, hunter.ShootAir);
        foreach (int air in new[] { 5, 6 }) { a.Li(T1, air); a.Beq(T0, T1, "pick_done"); }
        a.LbuAbs(T0, SpyroAnimation + 1);
        foreach (int run in new[] { 1, 2, 22 }) { a.Li(T1, run); a.Beq(T0, T1, "hpick_run"); }
        a.Li(V0, hunter.Shoot); a.J("pick_done");
        a.L("hpick_run");
        a.Li(V1, OwnTiming); a.I(10, T8, T1, ReleaseTick + 1); a.Li(V0, hunter.ShootRunning); a.Bne(T1, Zero, "pick_done");
        a.Li(V0, hunter.ShootRunningAway); a.J("pick_done");
        a.L("hpick_none");
        // On the ground (not in the water, where the swims are picked).
        if (swimMode != 0) { a.LwAbs(T0, swimMode); a.Bne(T0, Zero, "hpick_own"); }
        a.LbuAbs(T0, SpyroAnimation + 1);
        foreach (int run in new[] { 1, 2, 22 }) { a.Li(T1, run); a.Beq(T0, T1, "hpick_gait"); }
        // Coming to a stop: from a run he skids, from a walk he just stands.
        a.Li(T1, 3); a.Beq(T0, T1, "hpick_stop"); a.Li(T1, 4); a.Bne(T0, T1, "hpick_own");
        a.L("hpick_stop");
        a.Lbu(T3, S2, 0x3D); a.Li(V1, OwnTiming); a.Li(V0, hunter.Standing);
        foreach (int calm in new[] { hunter.Walking, hunter.Standing }.Distinct()) if (calm != hunter.Running) { a.Li(T1, calm); a.Beq(T3, T1, "pick_done"); }
        a.J("hpick_own");
        a.L("hpick_gait");
        a.Li(V1, OwnTiming);
        EmitHunterGait(a, hunter);
        a.J("pick_done");
        a.L("hpick_own");
    }

    /// <summary>A movement on the ground goes on as far as he did (s1 the pick, s2 the row): his feet stay where they stand.</summary>
    private static void EmitHunterSpeed(Asm a)
    {
        a.LaLabel(T1, "paces"); a.Addu(T1, T1, S1); a.Lbu(T2, T1, 0); a.Beq(T2, Zero, "speed_own");
        a.LaLabel(T3, "least"); a.Addu(T3, T3, S1); a.Lbu(T3, T3, 0);
        a.LaLabel(T9, "hunter"); a.Lw(T4, T9, HStep); a.R(T2, T4, 0, 0, 0x19); a.R(0, 0, T4, 0, 0x12); a.Nop(); a.Nop(); a.R(0, T4, T4, 8, 2);
        a.Slt(T5, T4, T3); a.Beq(T5, Zero, "speed_enough"); a.Move(T4, T3); a.L("speed_enough");
        a.I(10, T4, T5, 65); a.Bne(T5, Zero, "speed_least"); a.Li(T4, 64); a.L("speed_least");
        a.Sb(T4, S2, 0x41);
        a.L("speed_own");
    }

    /// <summary>The movements with a time of their own: from one to the next he blends over a key frame, and between walking,
    /// jogging, running and running with the bow his legs go on as they were (s1 the pick, s2 the row).</summary>
    private static void EmitHunterChange(Asm a, HunterParts hunter)
    {
        int[] running = [.. new[] { hunter.Walking, hunter.Jogging, hunter.Running, hunter.ShootRunning, hunter.ShootRunningAway }.Distinct()];
        a.Lbu(T0, S2, 0x3D);
        foreach (int r in running) { a.Li(T1, r); a.Beq(S1, T1, "change_torun"); }
        a.J("change_blend");
        a.L("change_torun");
        foreach (int r in running) { a.Li(T1, r); a.Beq(T0, T1, "change_legs"); }
        a.L("change_blend");
        a.Sb(T0, S2, 0x3C); a.Lbu(T1, S2, 0x3F); a.Sb(T1, S2, 0x3E); a.Sb(S1, S2, 0x3D); a.Sb(Zero, S2, 0x3F); a.Sb(Zero, S2, 0x40);
        a.J("change_speed");
        a.L("change_legs");
        a.Sb(S1, S2, 0x3D);                                                     // the frame after this one is already the other movement's
        a.L("change_speed");
        a.LaLabel(T1, "speeds"); a.Addu(T1, T1, S1); a.Lbu(T1, T1, 0); a.Sb(T1, S2, 0x41);
    }

    /// <summary>The bow drawn, and his blow, tick by tick (s1 the pick, s2 the row).</summary>
    private static void EmitHunterDriven(Asm a, HunterParts hunter)
    {
        a.Li(T4, ShotTicks[^1].Frame);
        if (hunter.Blow >= 0)
        {
            a.Li(T0, hunter.Blow); a.Bne(S1, T0, "driven_shot"); a.Li(T4, hunter.BlowLast);
            a.LaLabel(T0, "hunter"); a.Lw(T0, T0, HBlow); a.I(9, T0, T0, -1); a.R(0, T0, T0, 1, 0);
            a.LaLabel(T1, "blows"); a.Addu(T1, T1, T0); a.Lbu(T2, T1, 0); a.Lbu(T3, T1, 1);
            a.Lbu(T5, S2, 0x3D); a.Beq(T5, S1, "driven_show");
            // Out of what he did: half way into it.
            a.Sb(T5, S2, 0x3C); a.Lbu(T6, S2, 0x3F); a.Sb(T6, S2, 0x3E); a.Sb(S1, S2, 0x3D); a.Sb(T2, S2, 0x3F); a.Li(T3, 32); a.Sb(T3, S2, 0x40); a.Sb(Zero, S2, 0x41); a.J("driven_out");
            a.L("driven_shot");
        }
        a.LaLabel(T0, "hunter"); a.Lw(T0, T0, HShot); a.I(9, T0, T0, -1); a.R(0, T0, T0, 1, 0);
        a.LaLabel(T1, "shot"); a.Addu(T1, T1, T0); a.Lbu(T2, T1, 0); a.Lbu(T3, T1, 1);
        a.L("driven_show");
        a.Sb(S1, S2, 0x3C); a.Sb(S1, S2, 0x3D); a.Sb(T2, S2, 0x3E); a.Sb(T3, S2, 0x40);
        a.Beq(T2, T4, "driven_next"); a.I(9, T2, T2, 1); a.L("driven_next");
        a.Sb(T2, S2, 0x3F); a.Sb(Zero, S2, 0x41);
        a.L("driven_out");
    }

    /// <summary>The shots in the air onto the list at a1 after his own row (a1 moves past them).</summary>
    private static void EmitHunterRows(Asm a, HunterParts hunter)
    {
        a.LaLabel(T1, hunter.Glow != null ? "shots" : "hunter"); int first = hunter.Glow != null ? 0 : HArrows;
        for (int k = 0; k < hunter.Shots; k++)
        {
            a.Lw(T2, T1, first + k * ArrowBytes + ALife); a.Beq(T2, Zero, "rows_no" + k);
            a.I(9, T1, T2, first + k * ArrowBytes); a.I(9, A1, A1, 4); a.Sw(T2, A1, 0);
            a.L("rows_no" + k);
        }
    }

    // ---- A level ----
    /// <summary>One level's Hunter: every movement at every other frame of the longer ones, or fewer where memory is short.</summary>
    /// <summary>The bow's sound in place of the flame's, in the level's own sounds.</summary>
    private static bool BowSound(PlayerFigure who, byte[] data)
    {
        var layout = new NativeLevelSoundLayout(data);
        return HunterSound.Put(who, data.AsSpan(layout.SoundOffset, layout.Sound.ComponentByteLength), data.AsSpan(layout.BankOffset, layout.Sound.BankByteLength), sequel: false);
    }

    /// <summary>A level he was put into, with his weapon's sounds in it. The level's bytes are the install's own (a copy of what it was given):
    /// up to 2.1 the sounds went into the bytes from before, and Spyro the Dragon kept the flame's hiss for his bow.</summary>
    internal static NativeSpyroLookInstall WithSounds(PlayerFigure who, NativeSpyroLookInstall installed)
    {
        BowSound(who, installed.LevelData);
        return installed;
    }

    private static NativeSpyroLookInstall? InstallHunter(Scope scope, byte[] exe, int levelId, string name, byte[] overlay, byte[] data,
        IReadOnlyList<(long Offset, int Length)> protectedVram)
    {
        var hunter = scope.Figure;
        var swim = NativeSwimming.InstalledController(exe, levelId, overlay);
        string? reason = null;
        var detail = HunterPackage.Detail.Full;
        var kinds = FirstGameTargets.Of(new UniversalLevelData(data).Registrations().Select(r => r.ClassId), c => scope.BroughtIn.GetValueOrDefault((name, c), c));
        bool clinks = BowSound(hunter, data.ToArray());
        for (int step = 1; step <= HunterPackage.Leanest; step++)
        {
            var moves = HunterPackage.Moves.Where(m => swim != null || !SwimAnimations.Contains(m.Id)).Where(m => NativeHover.Enabled || m.Id != Spyro2SpyroModel.Hover)
                .Where(m => HunterPackage.Has(step, m.Id)).ToList();
            var ids = moves.Select(m => m.Id).ToList();
            var key = ("hunter " + step + (swim != null ? " swims" : "") + (NativeHover.Enabled ? " hovers" : "") + " " + detail, true);
            if (!scope.Packages.TryGetValue(key, out var built)) scope.Packages[key] = built = HunterPackage.Build(hunter, moves, step, detail);
            // (What the leanest does without: the gallop for its leap, the shot from the ground in the air.)
            int Shown(int move) => ids.Contains(move) ? move : move switch { HunterPackage.GallopLeap => HunterPackage.Gallop, HunterPackage.ShootAir => HunterPackage.Shoot, _ => move };
            byte[] map = Enumerable.Range(0, MapBytes).Select(i => (byte)ids.IndexOf(Shown(HunterPackage.ForSpyro.GetValueOrDefault(i, HunterPackage.Standing)))).ToArray();
            var parts = new HunterParts(ids.IndexOf(HunterPackage.Standing), ids.IndexOf(HunterPackage.Running), ids.IndexOf(HunterPackage.ShootRunning),
                ids.IndexOf(ids.Contains(HunterPackage.ShootRunningAway) ? HunterPackage.ShootRunningAway : HunterPackage.ShootRunning), ids.IndexOf(HunterPackage.Shoot), ids.IndexOf(Shown(HunterPackage.ShootAir)),
                Math.Max(ids.IndexOf(HunterPackage.Talking), ids.IndexOf(HunterPackage.Standing)), ids.Count,
                [.. moves.Select(m => (byte)(m.Timing == HunterPackage.Timing.Own ? OwnTiming : 0))], HunterPackage.Bow(hunter))
            {
                Walking = ids.IndexOf(HunterPackage.Walking), Stopping = ids.IndexOf(HunterPackage.Stopping), Gallop = ids.IndexOf(HunterPackage.Gallop),
                Jogging = ids.IndexOf(ids.Contains(HunterPackage.Jogging) ? HunterPackage.Jogging : HunterPackage.Running),
                Paces = [.. moves.Select((m, i) => HunterPackage.Pace(hunter, m, built.FrameCounts[i]))], Least = [.. moves.Select(m => (byte)HunterPackage.Least(m))],
                ShotSpeed = 2 * hunter.ShotFlight.Step, ShotTicks = hunter.ShotFlight.Updates, Glow = hunter.Glow, Sinks = hunter.ShotSinks,
                Blow = ids.IndexOf(HunterPackage.Blow), BlowLast = ids.Contains(HunterPackage.Blow) ? built.FrameCounts[ids.IndexOf(HunterPackage.Blow)] - 1 : 0, InTheAir = ids.IndexOf(HunterPackage.Glide),
                Kinds = kinds, Clinks = clinks,
            };
            byte[] tryExe = exe.ToArray();
            try
            {
                var installed = WithSounds(hunter, Install(tryExe, levelId, overlay, data, name, new(built.Package, built.Vram, ids, swim?.Mode ?? 0, swim?.Floor ?? 0, map) { Hunter = parts }, protectedVram));
                tryExe.CopyTo(exe, 0);
                scope.Costs.Add((name, installed.CodeBytes + installed.PackageBytes));
                scope.Installed.Add((name, installed));
                scope.Plans.Add((name, step == 1 ? LookPlan.Smooth : step == 2 ? LookPlan.Lighter : LookPlan.Lightest));
                if (detail != HunterPackage.Detail.Full) scope.Small.Add(name + (detail == HunterPackage.Detail.Half ? " (all)" : ""));
                return installed;
            }
            catch (NoPictureRoomException e)
            {
                reason = e.Message;
                if (detail == HunterPackage.Detail.Half) break;
                detail++; step--;                                                // the same movements with smaller pictures
            }
            catch (InvalidDataException e) { reason = e.Message; }
        }
        scope.LevelsWithout.Add(name); scope.Reasons.Add(reason!);
        return null;
    }
}
