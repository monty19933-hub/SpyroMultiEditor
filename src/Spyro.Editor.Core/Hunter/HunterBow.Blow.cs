using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.Core.Hunter;

/// <summary>His blow, in both sequels. Square runs him at things as ever, and the game's own charge does all it did; but just before he
/// reaches something that a charge opens or beats, he hits it: Hunter comes up out of his gallop and swings his bow like a bat,
/// Ripto brings his scepter down in a burst of sparks. The games draw the upper body from an animation of its own and copy the
/// legs' into it with every update; this program runs after that and shows the blow there, so nothing has to be put back.</summary>
public static partial class HunterBow
{
    /// <summary>How near something ahead must be (1/16 units, from him to its edge) for him to raise his weapon. The game's charge hits it
    /// when he has come up to its edge (measured): he strikes when his next step will bring him within <see cref="BlowReach"/>, so that both land
    /// together at any speed. How far aside and above it may be, and how many updates he holds the blow back at most.</summary>
    internal const int BlowStart = 1700, BlowReach = 130, BlowAside = 500, BlowUp = 2400, MostHeld = 9;
    /// <summary>One thing right behind another: when the next is this near as he comes out of a blow, he raises his weapon again at once.</summary>
    internal const int BlowAgain = 1000;
    /// <summary>The blow update by update: the frame it comes from and the one it goes to (<see cref="HunterModel.Clip.Strike"/>; 0xFF: what
    /// his legs do), how far between them (the games' own byte: of how many ticks, how many), and what his legs do (0: run on; 1, 2:
    /// <see cref="HunterModel.Clip.StrikeLegs"/>).</summary>
    internal static readonly (int From, int To, int Share, int Legs)[] BlowSteps =
    [
        (0xFF, 0xFF, 0x11, 0),
        (0xFF, HunterModel.StrikeHeld, 0x21, 1), (HunterModel.StrikeHeld, HunterModel.StrikeHeld, 0x11, 2),
        (2, 2, 0x11, 2), (HunterModel.StrikeHit, HunterModel.StrikeHit, 0x11, 2),
        (HunterModel.StrikeHit, 4, 0x21, 2), (4, 4, 0x11, 2), (4, 5, 0x21, 2), (5, 5, 0x11, 2), (5, 0xFF, 0x21, 1),
    ];
    internal const int BlowHeldStep = 2, BlowHitStep = 4;

    private static void EmitBlowData(NativeCaveAssembler.Block c, HunterPlayer.Blow blow, IEnumerable<int> strikes)
    {
        c.Label("BlowAt").Word(0).Word(0).Word(0).Label("BlowFace").Word(4096).Word(0).Word(0);
        c.Label("BlowSteps").Bytes([.. BlowSteps.SelectMany(s => new[] { (byte)s.From, (byte)s.To, (byte)s.Share, (byte)(4 * Math.Min(s.Legs, blow.Legs.Count)) })]);
        c.Label("BlowLegs").Word(blow.ChargeHeader); foreach (uint l in blow.Legs) c.Word(l);
        c.Label("BlowHeads").Word(blow.ShotHeader).Word(blow.Strike);
        static uint Half(IEnumerable<int> ids, int k) => ids.Where(i => i >> 5 == k).Aggregate(0u, (m, i) => m | 1u << (i & 31));
        c.Label("BlowIds").Word(Half(blow.Charging, 0)).Word(Half(blow.Charging, 1)).Word(Half(blow.GoesOn, 0)).Word(Half(blow.GoesOn, 1));
        c.Label("BlowAim").Bytes(Bits(strikes));
    }

    private static void EmitBlow(NativeCaveAssembler.Block c, Host host, HunterPlayer.Blow blow, bool sparks)
    {
        uint slots = host.Package + HunterPlayer.Headers, charge = slots + 4 * (uint)blow.Charge, shot = slots + 4 * (uint)blow.Shot;
        // ---- Blow: with every update. s0: its step, how long he has held it back and how far it was before, s1: the step now, s2: what is shown of him
        // (the bytes: the legs' last animation, this one, the last frame, this one; the same for the rest of him; the two parts' ticks).
        c.Label("Blow").Addiu("sp", "sp", -0x28).Sw("ra", 0x24, "sp").Sw("s0", 0x20, "sp").Sw("s1", 0x1C, "sp").Sw("s2", 0x18, "sp");
        c.La("s0", "BlowAt").Lw("s1", 0, "s0").LuiHi("s2", host.Shown).LoLoad(9, "s2", "s2", host.Shown);
        // (A shot of his own comes first.)
        c.LuiHi("t0", host.FireOn - 2).LoLoad(0x24, "t0", "t0", host.FireOn - 2).Lbu("t1", 1, "s2").Bnez("t0", "BlowNone").Nop();
        c.Srl("t2", "t1", 5).Andi("t2", "t2", 1).Sll("t2", "t2", 2).Andi("t1", "t1", 31).La("t3", "BlowIds").Addu("t3", "t3", "t2").Lw("t4", 0, "t3").Lw("t5", 8, "t3").Nop();
        c.Srlv("t4", "t4", "t1").Andi("t4", "t4", 1).Srlv("t5", "t5", "t1").Andi("t5", "t5", 1);        // t4: he charges, t5: a blow may go on
        c.Bnez("s1", "BlowGoing").Nop().Beqz("t4", "BlowNone").Nop();
        c.Jal("BlowAhead").Nop().Slti("t0", "v0", BlowStart).Beqz("t0", "BlowNone").Sw("v0", 8, "s0").Li("s1", 1).B("BlowShow").Sw("zero", 4, "s0");
        // Held back until what he runs at is near (or is not there any more).
        c.Label("BlowGoing").Beqz("t5", "BlowNone").Li("t0", BlowHeldStep).Beqz("t4", "BlowNext").Nop().Beq("s1", "t0", "BlowHolds").Slti("t0", "s1", BlowHitStep + 1).Bnez("t0", "BlowNext").Nop();
        c.Jal("BlowAhead").Nop().Slti("t0", "v0", BlowAgain).Beqz("t0", "BlowNext").Slti("t0", "v0", BlowReach + 1).Bnez("t0", "BlowNext").Nop().Li("s1", BlowHeldStep).Sw("v0", 8, "s0").B("BlowShow").Sw("zero", 4, "s0");
        c.Label("BlowHolds");
        c.Lw("t0", 4, "s0").Nop().Addiu("t0", "t0", 1).Sw("t0", 4, "s0").Slti("t0", "t0", MostHeld).Beqz("t0", "BlowNext").Nop();
        c.Jal("BlowAhead").Nop().Lw("t1", 8, "s0").Sw("v0", 8, "s0").Subu("t1", "t1", "v0").Subu("t1", "v0", "t1").Slti("t0", "t1", BlowReach).Bnez("t0", "BlowNext").Slti("t0", "v0", BlowStart + 600).Bnez("t0", "BlowShow").Nop();
        c.Label("BlowNext").Addiu("s1", "s1", 1).Slti("t0", "s1", BlowSteps.Length).Bnez("t0", "BlowShow").Nop();
        c.Label("BlowNone").Move("s1", "zero");
        // What is seen of it.
        c.Label("BlowShow").Sw("s1", 0, "s0").La("t0", "BlowSteps").Sll("t1", "s1", 2).Addu("t0", "t0", "t1");
        c.Lbu("t4", 0, "t0").Lbu("t5", 1, "t0").Lbu("t6", 2, "t0").Lbu("t7", 3, "t0").La("t1", "BlowLegs").Addu("t7", "t7", "t1").Lw("t7", 0, "t7");
        c.LuiHi("t8", charge).LoLoad(0x2B, "t7", "t8", charge).La("t2", "BlowHeads").Lw("t1", 0, "t2").Beqz("s1", "BlowHead").Nop().Lw("t1", 4, "t2").Nop();
        c.Label("BlowHead").LuiHi("t8", shot).LoLoad(0x2B, "t1", "t8", shot).Beqz("s1", "BlowOut").Li("t3", 0xFF);
        c.Bne("t4", "t3", "BlowFrom").Li("t1", blow.Shot).Lbu("t1", 1, "s2").Lbu("t4", 3, "s2").Nop().Label("BlowFrom").Sb("t1", 4, "s2").Sb("t4", 6, "s2");
        c.Bne("t5", "t3", "BlowTo").Li("t1", blow.Shot).Lbu("t1", 1, "s2").Lbu("t5", 3, "s2").Nop().Label("BlowTo").Sb("t1", 5, "s2").Sb("t5", 7, "s2").Sb("t6", 9, "s2");
        // Sparks fly where the scepter lands.
        if (sparks) c.Li("t0", BlowHitStep).Bne("s1", "t0", "BlowOut").Nop().Jal("Sparks").Nop();
        c.Label("BlowOut").Lw("ra", 0x24, "sp").Lw("s0", 0x20, "sp").Lw("s1", 0x1C, "sp").Lw("s2", 0x18, "sp").Jr("ra").Addiu("sp", "sp", 0x28);

        // ---- BlowAhead: how far ahead of him the nearest thing is that he would hit (v0, to its edge; 0x7FFF: nothing).
        const int F = 0x78, Matrix = 0x20, Angle = 0x40, Centre = 0x20, Here = 0x30;
        c.Label("BlowAhead").Addiu("sp", "sp", -F).Sw("ra", F - 4, "sp"); for (int i = 0; i < 5; i++) c.Sw("s" + i, F - 8 - 4 * i, "sp");
        c.LuiHi("s3", host.Spyro).LoLoad(9, "s3", "s3", host.Spyro).Lbu("t0", 0xE, "s3").Sb("zero", Angle, "sp").Sb("zero", Angle + 1, "sp").Sb("t0", Angle + 2, "sp");
        c.Addiu("a0", "sp", Angle).Addiu("a1", "sp", Matrix).Jal(host.Angles).Move("a2", "zero").Addiu("a0", "sp", Matrix).La("a1", "Ahead").La("a2", "BlowFace").Jal(host.Turn).Nop();
        c.Li("s2", 0x7FFF).LuiHi("s0", host.Objects).LoLoad(0x23, "s0", "s0", host.Objects).Nop().Beqz("s0", "BlowSeen").Nop().Lw("s1", -4, "s0").Nop();
        c.Label("BlowLook").Blez("s1", "BlowSeen").Nop().Lbu("t0", 0x48, "s0").Lw("t9", 8, "s0").Andi("t0", "t0", 0x80).Bnez("t0", "BlowPast").Nop().Beqz("t9", "BlowPast").Nop();
        for (int i = 0; i < 3; i++)
        {
            string way = "t" + (6 + (i == 2 ? 2 : i));
            c.Lw("t0", 0xC + 4 * i, "s0").Lw("t1", 4 * i, "s3").Nop().Subu(way, "t0", "t1").Sra("t0", way, 31).Xor("t1", way, "t0").Subu("t1", "t1", "t0").Slti("t1", "t1", i == 2 ? BlowUp : 8000).Beqz("t1", "BlowPast").Nop();
        }
        c.La("t4", "BlowFace").Lw("t5", 4, "t4").Lw("t4", 0, "t4").Lbu("t3", 0, "t9").Nop().Sll("t3", "t3", 5);                                                        // t3: its size
        c.Mult("t6", "t4").Mflo("t0").Nop().Nop().Mult("t7", "t5").Mflo("t1").Nop().Nop().Addu("t2", "t0", "t1").Sra("t2", "t2", 12).Blez("t2", "BlowPast").Nop();       // t2: ahead
        c.Mult("t6", "t5").Mflo("t0").Nop().Nop().Mult("t7", "t4").Mflo("t1").Subu("t0", "t0", "t1").Sra("t0", "t0", 12).Sra("t1", "t0", 31).Xor("t0", "t0", "t1").Subu("t0", "t0", "t1");
        c.Addiu("t1", "t3", BlowAside).Slt("t0", "t0", "t1").Beqz("t0", "BlowPast").Subu("s4", "t2", "t3").Slt("t0", "s4", "s2").Beqz("t0", "BlowPast").Slti("t0", "s4", BlowStart + 600).Beqz("t0", "BlowPast").Slti("t0", "s4", -400).Bnez("t0", "BlowPast").Nop();
        c.Lhu("a0", 0x36, "s0").La("a1", "BlowAim").Jal("In").Nop().Beqz("v0", "BlowPast").Nop();
        // No wall may stand between them.
        c.Lw("t9", 8, "s0").Lw("t1", 0x14, "s0").Lbu("t0", 0, "t9").Lw("t2", 0xC, "s0").Sll("t0", "t0", 4).Addu("t1", "t1", "t0").Sw("t1", Centre + 8, "sp").Lw("t1", 0x10, "s0").Sw("t2", Centre, "sp").Sw("t1", Centre + 4, "sp");
        for (int i = 0; i < 3; i++) c.Lw("t0", 4 * i, "s3").Nop().Sw("t0", Here + 4 * i, "sp");
        c.Addiu("a0", "sp", Centre).Addiu("a1", "sp", Here).Move("a2", "zero").Move("a3", "zero").Jal(host.Line).Sw("zero", 0x10, "sp").Bnez("v0", "BlowPast").Nop().Move("s2", "s4");
        c.Label("BlowPast").Addiu("s0", "s0", 0x58).B("BlowLook").Addiu("s1", "s1", -1);
        c.Label("BlowSeen").Move("v0", "s2"); for (int i = 0; i < 5; i++) c.Lw("s" + i, F - 8 - 4 * i, "sp");
        c.Lw("ra", F - 4, "sp").Nop().Jr("ra").Addiu("sp", "sp", F);
    }

    // ---- Shots that bounce ----
    /// <summary>What a shot is doing (<c>Flights</c>: its step x, y, z; the updates it has left; this; what it met, and that one's state
    /// and class as it met it): flying at something, waiting whether what it met minds, or tumbling away.</summary>
    private const int Flying = 0, Waiting = 1, Loose = 2, FlightBytes = 32;
    /// <summary>How long it waits (what it met has had its own update by then) and tumbles; how fast it bounces off ahead and up, and
    /// falls, a step (two an update); how far aside of straight back it goes at most (1/256 turns); how it turns over.</summary>
    internal const int BounceWait = 3, BounceUpdates = 13, BounceSpeed = 125, BounceUp = 135, BounceFall = 15, BounceAside = 47, Tumble = 37;
    /// <summary>An arrow sinks in its last updates: when, and by how much more with every step.</summary>
    internal const int SinkFrom = 5, Sink = 40, SinkTurn = 5;
    /// <summary>The sparks of a scepter's blow: how many, how far ahead of him, how far apart (1/256 turns).</summary>
    internal const int BlowSparks = 4, BlowSparkAhead = 1100, BlowSparkApart = 28;

    private static void EmitBounce(NativeCaveAssembler.Block c, Host host, bool small, Action<string, Action<int>> fresh, int arrows)
    {
        // Strikes(v0: what was met, s2: the shot's row, s1: its flight): it waits there whether that one minds, a step back: outside of it. Uses t0, t1.
        c.Label("Strikes"); for (int i = 0; i < 3; i++) c.Lw("t0", 0xC + 4 * i, "s2").Lw("t1", 4 * i, "s1").Nop().Subu("t0", "t0", "t1").Sw("t0", 0xC + 4 * i, "s2");
        c.Li("t0", Waiting).Sw("t0", 16, "s1").Li("t0", BounceWait).Sw("t0", 12, "s1").Sw("v0", 20, "s1").Lbu("t0", 0x48, "v0").Lhu("t1", 0x36, "v0").Sll("t0", "t0", 16).Or("t0", "t0", "t1").Jr("ra").Sw("t0", 24, "s1");

        // Luck: any number (v0, 15 bits), by what came before and where he stands. Uses t0, t1.
        c.Label("Luck").La("t0", "Chance").Lw("v0", 0, "t0").LuiHi("t1", host.Spyro).LoLoad(0x23, "t1", "t1", host.Spyro).Nop().Addu("v0", "v0", "t1").Li("t1", 0x6255).Mult("v0", "t1").Mflo("v0").Addiu("v0", "v0", 0x3619).Sw("v0", 0, "t0").Srl("v0", "v0", 16).Jr("ra").Andi("v0", "v0", 0x7FFF);

        // Loosen(s2: the shot's row, s1: its flight, a0: the way it goes): off it tumbles.
        const int F = 0x60, Matrix = 0x18, Angle = 0x38, Out = 0x40;
        c.Label("Loosen").Addiu("sp", "sp", -F).Sw("ra", F - 4, "sp").Sb("zero", Angle, "sp").Sb("zero", Angle + 1, "sp").Sb("a0", Angle + 2, "sp").Sb("a0", 0x46, "s2");
        c.Addiu("a0", "sp", Angle).Addiu("a1", "sp", Matrix).Jal(host.Angles).Move("a2", "zero").Addiu("a0", "sp", Matrix).La("a1", "Off").Jal(host.Turn).Addiu("a2", "sp", Out);
        c.Lw("t0", Out, "sp").Lw("t1", Out + 4, "sp").Sw("t0", 0, "s1").Sw("t1", 4, "s1").Jal("Luck").Nop().Andi("v0", "v0", 63).Addiu("v0", "v0", BounceUp - 32).Sw("v0", 8, "s1");
        c.Li("t0", Loose).Sw("t0", 16, "s1").Li("t0", BounceUpdates).Sw("t0", 12, "s1");
        if (small) c.Li("t0", 1).Sb("t0", 0x3C, "s2").Sb("t0", 0x3D, "s2");
        c.Lw("ra", F - 4, "sp").Nop().Jr("ra").Addiu("sp", "sp", F);

        // Clink: the sound of it. It lies behind the shot's own (HunterSound), and a sound begins a moment after it was asked for: for three updates the
        // shot's record says where the clink is (Clang: the record, what it says now, the updates left; 0: as ever). Uses t0-t4 and what the game's routine does.
        c.Label("Clink").Addiu("sp", "sp", -0x20).Sw("ra", 0x18, "sp").LuiHi("t0", host.Sounds).LoLoad(0x23, "t0", "t0", host.Sounds).La("t2", "Clang").Lbu("a0", 4 + HunterSound.FlameCue - 0x108, "t0").Lw("t3", 0, "t2");
        c.Sll("t1", "a0", 2).Addu("t1", "t1", "a0").Sll("t1", "t1", 2).Bnez("t3", "ClinkOn").Addu("t1", "t1", "t0").Lw("t4", 0, "t1").Nop().Addiu("t4", "t4", HunterSound.ClinkAt).Sw("t4", 0, "t1").Sw("t1", 0, "t2").Sw("t4", 4, "t2");
        c.Label("ClinkOn").Li("t3", 3).Sw("t3", 8, "t2").Move("a1", "zero").Jal(host.Sound).Move("a2", "zero").Lw("ra", 0x18, "sp").Nop().Jr("ra").Addiu("sp", "sp", 0x20);
        // (Another level: its sounds are others, and are left alone.)
        c.Label("Clanged").La("t2", "Clang").Lw("t0", 0, "t2").Lw("t1", 8, "t2").Beqz("t0", "InOut").Addiu("t1", "t1", -1).Bnez("t1", "InOut").Sw("t1", 8, "t2").Lw("t3", 0, "t0").Lw("t4", 4, "t2").Sw("zero", 0, "t2").Bne("t3", "t4", "InOut").Addiu("t3", "t3", -HunterSound.ClinkAt).Jr("ra").Sw("t3", 0, "t0");

        if (!small) return;
        // Sparks: they fly off all round where his blow lands. s0: how many more, s1, s2 as above, s3: the row's place, s4: him.
        const int G = 0x80, Turned = 0x18, Way = 0x38, Before = 0x40, At = 0x50;
        c.Label("Sparks").Addiu("sp", "sp", -G).Sw("ra", G - 4, "sp"); for (int i = 0; i < 5; i++) c.Sw("s" + i, G - 8 - 4 * i, "sp");
        c.LuiHi("s4", host.Spyro).LoLoad(9, "s4", "s4", host.Spyro).Lbu("t0", 0xE, "s4").Sb("zero", Way, "sp").Sb("zero", Way + 1, "sp").Sb("t0", Way + 2, "sp");
        c.Addiu("a0", "sp", Way).Addiu("a1", "sp", Turned).Jal(host.Angles).Move("a2", "zero").Addiu("a0", "sp", Turned).La("a1", "Before").Jal(host.Turn).Addiu("a2", "sp", Before);
        for (int i = 0; i < 3; i++) c.Lw("t0", Before + 4 * i, "sp").Lw("t1", 4 * i, "s4").Nop().Addu("t0", "t0", "t1").Sw("t0", At + 4 * i, "sp");
        c.Li("s0", BlowSparks).La("s3", "Rows").La("s1", "Flights").Li("t9", arrows).Sw("t9", 0x64, "sp");
        c.Label("SparkSlot").Lw("t0", 0, "s3").Nop().Bnez("t0", "SparkNext").Nop().Jal(host.Take).Nop().Beqz("v0", "SparkOut").Nop().Sw("v0", 0, "s3").Move("s2", "v0");
        // (Fresh wants the row in s0 and leaves its data in s1.)
        c.Sw("s0", 0x5C, "sp").Sw("s1", 0x60, "sp").Move("s0", "v0");
        fresh("SparkClear", i => c.Lw("t0", At + 4 * i, "sp").Nop());
        c.Lw("s0", 0x5C, "sp").Lw("s1", 0x60, "sp").Jal("Luck").Nop().Andi("v0", "v0", 15).Lbu("a0", 0xE, "s4").Li("t0", BlowSparkApart).Mult("s0", "t0").Mflo("t0").Addu("a0", "a0", "v0").Addu("a0", "a0", "t0");
        c.Jal("Loosen").Addiu("a0", "a0", -(BlowSparkApart * (BlowSparks + 1) / 2 + 8)).Addiu("s0", "s0", -1).Beqz("s0", "SparkOut").Nop();
        c.Label("SparkNext").Lw("t9", 0x64, "sp").Addiu("s3", "s3", 4).Addiu("s1", "s1", FlightBytes).Addiu("t9", "t9", -1).Bnez("t9", "SparkSlot").Sw("t9", 0x64, "sp");
        c.Label("SparkOut"); for (int i = 0; i < 5; i++) c.Lw("s" + i, G - 8 - 4 * i, "sp");
        c.Lw("ra", G - 4, "sp").Nop().Jr("ra").Addiu("sp", "sp", G);
    }
}
