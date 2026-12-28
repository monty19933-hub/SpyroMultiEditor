using System.Buffers.Binary;
using System.Numerics;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.YearOfTheDragon;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.Core.Hunter;

/// <summary>Hunter's bow in Spyro 2: Ripto's Rage! and Spyro: Year of the Dragon, one program for both (their executables share
/// the routines it calls; <see cref="Host"/> tells where each keeps them). It lies with the arrow's model in the part of the
/// player's file that Hunter leaves free: that file is read once, to the top of memory, and stays there in every level.
/// <list type="bullet">
/// <item>Circle starts the game's own flame as ever: his upper body draws the bow (animation 7). This program runs with every
/// update of the player (<see cref="Host.Update"/>), before the game makes the fire: no fire is made, and at
/// <see cref="Release"/> an arrow leaves the bow.</item>
/// <item>The arrow is an object of its own class (<see cref="Host.Class"/>, which no level has code for), taken from the
/// level's free object rows. It flies at the nearest creature, basket or vase ahead that he can see, or straight on, and
/// gives what it meets the flame's own hit, so everything fire opens, breaks or beats, an arrow does too. What fire does
/// nothing to it bounces off. A wall stops it, and ground that fire sets off (a wall of cracks) is set off.</item>
/// </list></summary>
public static partial class HunterBow
{
    /// <summary>One game's addresses.</summary>
    /// <param name="Package">Where the player's file lies in memory.</param>
    /// <param name="Hook">The executable's test whether fire is being made (lbu v0,0(s1); nop; beqz v0,…).</param>
    /// <param name="FireOn">The byte that says so; two bytes before it: a flame is going on.</param>
    /// <param name="FireTime">Ticks (60 a second) since the head's movement began.</param>
    /// <param name="Spyro">His place (x, y, z); at +0xD and +0xE how he leans and faces.</param>
    /// <param name="Objects">The word that points to the object list (its count is the word before the list).</param>
    /// <param name="Models">The table of models by class.</param>
    /// <param name="Mouth">Where the flame starts: (out).</param>
    /// <param name="Hit">Everything in a ball is hit: (centre, radius, 0, 0, the hit's bits, not this one); the object or 0.</param>
    /// <param name="Line">Whether a wall is between two points: (from, to, 0, the hit's bits, 0).</param>
    /// <param name="WallPart">The part of the ground that the line met.</param>
    /// <param name="GroundKinds">The word that points to the level's kinds of ground.</param>
    /// <param name="Take">A free object row (0: none). <paramref name="Free"/>: gives a row back. <paramref name="Start"/>: a row's first values from its model.</param>
    /// <param name="Particle">The word that holds the particle routine.</param>
    /// <param name="TopSpeed">How fast he may go just now; the charge sets <see cref="SpyroGallop"/>.</param>
    /// <param name="Smoke">The executable's puffs of smoke after a flame (beqz v0,…: none this time); 0: the wrapped particle routine leaves them out.</param>
    /// <param name="Class">The arrow's class.</param>
    /// <param name="Talk">The word that is 1 while somebody talks to him.</param>
    /// <param name="Update">Spyro 2: the call of the flame's work (<paramref name="Flame"/>) in the player's update, every frame and in talks too; the program runs before it.</param>
    public sealed record Host(string Name, uint Package, uint Hook, uint FireOn, uint FireTime, uint Spyro, uint Objects, uint Models, uint Mouth, uint Hit, uint Line,
        uint WallPart, uint GroundKinds, uint Take, uint Free, uint Start, uint Atan2, uint Length, uint Angles, uint Turn, uint Particle, uint TopSpeed, uint Smoke, int Class, uint Talk, uint Update = 0, uint Flame = 0)
    {
        /// <summary>The words that count down while a fairy's or a gate's power is on him (not flying: a speedway is all flying).</summary>
        public uint[] Powers { get; init; } = [];
        /// <summary>The game's routine that copies a rectangle into picture memory (LoadImage).</summary>
        public uint Picture { get; init; }
        /// <summary>Which animations and frames of him are shown (eight bytes, then the two parts' ticks).</summary>
        public uint Shown { get; init; }
        /// <summary>The routine that starts a sound: (its number, the object it comes from or 0, 0), and the word that points to the level's sounds (20 bytes each; the numbers by cue lie before them).</summary>
        public uint Sound { get; init; }
        public uint Sounds { get; init; }
    }

    public static readonly Host Spyro2 = new("Spyro 2: Ripto's Rage!", 0x801DD04C, 0x8002F1EC, 0x8006AAB6, 0x8006A164, 0x80069FF0, 0x80066F14, 0x80068C94, 0x80032A90, 0x8004055C, 0x8003CE38,
        0x8006AB94, 0x800673E8, 0x80041290, 0x8004132C, 0x80041438, 0x8001B4B8, 0x8001BA20, 0x8001B6C8, 0x8001B9A4, 0x800670FC, 0x8006A0A4, 0x80030240, 767, 0x800681C8, 0x8002A0D0, 0x8002F08C) { Powers = [0x8006A1C4, 0x8006A1C8, 0x8006A1CC], Picture = 0x800559F8, Shown = 0x8006A004, Sound = 0x80050720, Sounds = 0x80067068 };

    /// <summary>Year of the Dragon (USA Rev 1). It guards its own code with a checksum, so nothing there changes: the program runs
    /// from two words of every level's own code header that the game calls through (its work after Spyro's update, and its
    /// particles; <see cref="YearOfTheDragon.YearOfTheDragonHunter"/>). The fire has burnt for one update by then; its
    /// particles are left out.</summary>
    public static readonly Host YearOfTheDragon = new("Spyro: Year of the Dragon", 0x801DD110, 0, 0x80071916, 0x80070580, 0x80070408, 0x8006C630, 0x8006EF0C, 0x800494A8, 0x8001BA44, 0x80018320,
        0x80071A04, 0x8006D13C, 0x80055B0C, 0x80055BA8, 0x80055CB4, 0x8004E8A4, 0x8004EE0C, 0x8004EAB4, 0x8004ED90, 0x800743C4, 0x800704B4, 0, Core.YearOfTheDragon.YearOfTheDragonForeign.ArrowClass, 0x8006E424) { Powers = [0x800705D4, 0x800705D8], Picture = 0x8005A510, Shown = 0x8007041C, Sound = 0x8003BB74, Sounds = 0x8006C780 };
    /// <summary>Year of the Dragon: the number of the level being played, its code's end word, and the parts of the executable that
    /// make the flame's fire and the smoke after it.</summary>
    private const uint YotdLevel = 0x8006C66C, YotdEnd = 0x800743B4, YotdFire = 0x800451E8, YotdFireEnd = 0x80045D94, YotdSmoke = 0x800464B4, YotdSmokeEnd = 0x80046598, YotdGlow = 0x8007042B;

    /// <summary>When the arrow leaves (ticks of 1/60 s after Circle), and an arrow's flight: units a step (two steps an update),
    /// updates it flies, how near it must pass (enough that a shot straight on does not fly over a low chest it is not aimed at: up to 44 units over the middle of one 24 round).</summary>
    public const int Release = 12, Step = 350, Updates = 13, Reach = 400, Arrows = 2;
    /// <summary>Somebody whose eyes glow with a power (<see cref="PlayerFigure.Glow"/>): how many of his shots fly at once, and how far aside
    /// the two more go that it gives him (1/256 turns).</summary>
    public const int MightyShots = 6, MightyAside = 11;
    /// <summary>What he aims at: at most this far ahead, and to the side by at most half the way there and a little.</summary>
    public const int AimFar = 6400, AimNear = 60, AimAside = 150, AimUp = 400;
    /// <summary>How fast Spyro charges in both games, and Hunter runs on all fours: a quarter faster, as in Spyro the Dragon.</summary>
    public const int SpyroGallop = 0x1E80, Gallop = 0x2620;
    /// <summary>"BOW1".</summary>
    public const uint Magic = 0x31574F42;
    /// <summary>How big what is left of a shot is.</summary>
    internal const float SmallShot = 0.5f;
    private const int FlameHit = 0x10000, Classes = 768;
    /// <summary>What the player's fire is at (two words before how long it has been) while he throws the superflame's fireball, in both games.</summary>
    private const int Throwing = 6;

    /// <summary>The program and the arrow, <paramref name="offset"/> bytes into the player's file.</summary>
    /// <param name="aim">The classes he aims at. <paramref name="pass"/>: the classes an arrow flies through (gems, people). <paramref name="strikes"/>: what he hits with Square.</param>
    /// <param name="eyes">Where the colours of his eyes lie in the game's picture memory (<see cref="HunterPlayer.EyePlace"/>).</param>
    /// <param name="stand">Where animation 0's header lies in memory, and <paramref name="sit"/> what stands in for it while he listens (<see cref="HunterPlayer.SitDown"/>).</param>
    /// <param name="blow">What shows his blow (<see cref="HunterPlayer.Strikes"/>).</param>
    /// <param name="levels">Year of the Dragon: by level number, its code's end word and what its two header words called.</param>
    public static byte[] Build(Host host, PlayerFigure who, int offset, uint[] steps, IEnumerable<int> aim, IEnumerable<int> pass, IEnumerable<int> strikes, uint stand, IReadOnlyList<uint> sit, HunterPlayer.Blow blow, int radiusUnit = 16, IReadOnlyList<(uint End, uint Frame, uint Particles)>? levels = null, (int X, int Y) eyes = default)
    {
        uint at = host.Package + (uint)offset;
        bool mighty = who.Glow != null; int arrows = mighty ? MightyShots : Arrows; var (Step, Updates) = who.ShotFlight;
        if (mighty) pass = pass.Append(host.Class);
        byte[] arrow = Relocated(Arrow(who, steps, radiusUnit), at + 4);
        var asm = new NativeCaveAssembler();
        var c = asm.Code("Bow");
        c.Word(Magic).Label("Arrow").Bytes(arrow);
        c.Label("Aim").Bytes(Bits(aim)).Label("Pass").Bytes(Bits(pass));
        c.Label("Pending").Word(0).Label("Rows"); for (int i = 0; i < arrows; i++) c.Word(0);
        c.Label("Flights"); for (int i = 0; i < FlightBytes / 4 * arrows; i++) c.Word(0);     // step x, y, z, updates left; what it does, what it met, how that one was
        c.Label("Ahead").Word(4096).Word(0).Word(0).Label("Far").Word((uint)Step).Word(0).Word(0).Label("Off").Word(BounceSpeed).Word(0).Word(0);
        c.Label("Chance").Word(0x2B7F).Label("Clang").Word(0).Word(0).Word(0); if (mighty) c.Label("Before").Word(BlowSparkAhead).Word(0).Word(0);
        EmitBlowData(c, blow, strikes);

        c.Label("Seat").Word(0).Label("Seats").Word(stand); foreach (uint s in sit) c.Word(s);
        // How far aside a shot goes (1/256 turns), and his eyes: for how many updates they have glown, where their colours lie, his own and the glowing ones.
        if (mighty) c.Label("Aside").Word(0).Label("Throwing").Word(0).Label("Glowing").Word(0).Label("Eyes").Bytes(who.Glow!.Bytes(eyes.X, eyes.Y));

        if (levels != null)
        {
            c.Label("Levels"); foreach (var l in levels) c.Word(l.End).Word(l.Frame).Word(l.Particles).Word(0);
            // The level's row to v1 (by its number; by its code's end word while the number is another level's); uses at, v0, t8, t9.
            void Row(string name)
            {
                c.LuiHi("t9", YotdEnd).LoLoad(0x23, "t9", "t9", YotdEnd).LuiHi("v0", YotdLevel).LoLoad(0x23, "v0", "v0", YotdLevel).La("v1", "Levels").Sltiu("t8", "v0", levels.Count).Beqz("t8", name + "Find").Sll("v0", "v0", 4);
                c.Addu("v0", "v1", "v0").Lw("t8", 0, "v0").Nop().Beq("t8", "t9", name + "Row").Li("t8", levels.Count);
                c.B(name + "Find2").Nop().Label(name + "Find").Li("t8", levels.Count).Label(name + "Find2").Move("v0", "v1");
                c.Label(name + "Try").Lw("v1", 0, "v0").Addiu("t8", "t8", -1).Beq("v1", "t9", name + "Row").Nop().Bnez("t8", name + "Try").Addiu("v0", "v0", 16);
                c.Move("v0", "zero").Label(name + "Row").Move("v1", "v0");
            }
            // The level's own work after Spyro's update: the bow first.
            c.Label("Frame").Addiu("sp", "sp", -0x20).Sw("ra", 0x1C, "sp").Sw("a0", 0x20, "sp");
            // (A power's colour, lighter than the update has just made it: his plain colours would drown in it.)
            c.LuiHi("t9", YotdGlow).LoLoad(0x24, "t8", "t9", YotdGlow).Nop().Sltiu("v0", "t8", (int)Tint(who) + 1).Bnez("v0", "FrameGlow").Li("t8", (int)Tint(who)).LuiHi("t9", YotdGlow).LoLoad(0x28, "t8", "t9", YotdGlow).Label("FrameGlow");
            c.Jal("Entry").Nop();
            Row("Frame");
            c.Beqz("v1", "FrameOut").Nop().Lw("t9", 4, "v1").Lw("a0", 0x20, "sp").Beqz("t9", "FrameOut").Nop().Jalr("t9").Nop();
            c.Label("FrameOut").Lw("ra", 0x1C, "sp").Nop().Jr("ra").Addiu("sp", "sp", 0x20);
            // The level's particles, without the flame's and its smoke's.
            c.Label("Particles");
            foreach (var (from, to) in new[] { (YotdFire, YotdFireEnd), (YotdSmoke, YotdSmokeEnd) })
                c.LuiHi("t8", from).LoLoad(9, "t8", "t8", from).Subu("t8", "ra", "t8").Sltiu("t8", "t8", (int)(to - from)).Bnez("t8", "NoParticle").Nop();
            Row("Particles");
            c.Beqz("v1", "NoParticle").Nop().Lw("t9", 8, "v1").Nop().Beqz("t9", "NoParticle").Nop().Jr("t9").Nop();
            c.Label("NoParticle").Jr("ra").Move("v0", "zero");
        }

        // ---- Each update of Spyro ----
        if (levels == null)
            // Spyro 2: from the player's update, and on to the flame's work.
            c.Label("Update").Addiu("sp", "sp", -0x18).Sw("ra", 0x14, "sp").Jal("Entry").Nop().Lw("ra", 0x14, "sp")
                .LuiHi("t9", host.Flame).LoLoad(9, "t9", "t9", host.Flame).Jr("t9").Addiu("sp", "sp", 0x18);
        const int Frame = 0x90;
        // How a new row begins (s0: the row the game gave, s1: its data), at a place on the stack or the player's.
        void Fresh(string name, Action<int> place)
        {
            c.Lw("s1", 0, "s0").Li("t1", 0x58).Move("t0", "s0");
            c.Label(name).Sw("zero", 0, "t0").Addiu("t1", "t1", -4).Bnez("t1", name).Addiu("t0", "t0", 4);
            for (int i = 0; i < 6; i++) c.Sw("zero", 4 * i, "s1");
            c.Sw("s1", 0, "s0").Li("t0", host.Class).Sh("t0", 0x36, "s0").La("t1", "Arrow").LuiHi("t2", host.Models + 4 * (uint)host.Class).LoLoad(0x2B, "t1", "t2", host.Models + 4 * (uint)host.Class);
            foreach (var (field, value) in new[] { (0x3A, 0xFF), (0x3F, 0), (0x40, 0x30), (0x41, 1), (0x43, 0xFF), (0x47, 4), (0x4A, 0xFF), (0x4C, 0x40), (0x4E, 0x40), (0x52, 0xFF) }) c.Li("t0", value).Sb("t0", field, "s0");
            for (int i = 0; i < 3; i++) { place(i); c.Sw("t0", 0xC + 4 * i, "s0"); }
            c.Jal(host.Start).Move("a0", "s0");
        }
        // Whether a power is on him (not 0 when one is).
        void Power(string to)
        {
            c.Move(to, "zero");
            foreach (uint word in host.Powers) c.LuiHi("t0", word).LoLoad(0x23, "t1", "t0", word).Nop().Slt("t1", "zero", "t1").Or(to, to, "t1");
        }
        c.Label("Entry").Addiu("sp", "sp", -Frame).Sw("ra", Frame - 4, "sp");
        for (int i = 0; i < 6; i++) c.Sw("s" + i, Frame - 8 - 4 * i, "sp");
        c.La("s5", "Pending");
        // On all fours: a quarter faster than Spyro's charge.
        if (who.FasterCharge) c.LuiHi("t0", host.TopSpeed).LoLoad(0x23, "t1", "t0", host.TopSpeed).Li("t2", SpyroGallop).Bne("t1", "t2", "Paced").Li("t1", Gallop).LoLoad(0x2B, "t1", "t0", host.TopSpeed);
        c.Label("Paced");
        // Somebody talks to him: he sits down to listen, two updates a step, and gets up afterwards.
        c.LuiHi("t0", host.Talk).LoLoad(0x23, "t1", "t0", host.Talk).La("t2", "Seat").Lw("t3", 0, "t2").Addiu("t1", "t1", -1).Bnez("t1", "Up").Nop();
        c.Slti("t1", "t3", 2 * sit.Count).B("Seated").Addu("t3", "t3", "t1");
        c.Label("Up").Beqz("t3", "Seated").Nop().Addiu("t3", "t3", -1);
        c.Label("Seated").Sw("t3", 0, "t2").Srl("t3", "t3", 1).Sll("t3", "t3", 2).Addu("t2", "t2", "t3").Lw("t1", 4, "t2");
        c.LuiHi("t0", host.Package + HunterPlayer.Headers).LoLoad(0x2B, "t1", "t0", host.Package + HunterPlayer.Headers);
        c.LuiHi("t0", host.FireOn).LoLoad(0x24, "t1", "t0", host.FireOn).Nop().Beqz("t1", "Drawing").Nop();
        c.LoLoad(0x28, "zero", "t0", host.FireOn).Li("t1", 1).Sw("t1", 0, "s5");           // a flame begins: none is made, an arrow will be
        c.Label("Drawing").Lw("t1", 0, "s5").Nop().Beqz("t1", "Fly").Nop();
        c.LuiHi("t0", host.FireOn - 2).LoLoad(0x24, "t1", "t0", host.FireOn - 2).Nop().Beqz("t1", "NoShot").Nop();
        c.LuiHi("t0", host.FireTime).LoLoad(0x23, "t1", "t0", host.FireTime).Nop().Slti("t1", "t1", Release).Bnez("t1", "Fly").Nop();
        c.Jal("Shoot").Nop();
        // With a power on him two more, one to each side.
        if (mighty)
        {
            Power("t3"); c.Beqz("t3", "NoShot").Nop();
            foreach (int aside in new[] { MightyAside, -MightyAside }) c.La("t0", "Aside").Li("t1", aside).Sw("t1", 0, "t0").Jal("Shoot").Nop();
            c.La("t0", "Aside").Sw("zero", 0, "t0");
        }
        c.Label("NoShot").Sw("zero", 0, "s5");

        // ---- The arrows' flight ----
        c.Label("Fly");
        // Superflame: the game itself throws a fireball instead of a flame (it breaks what a flame cannot). As it leaves, so do his three.
        if (mighty)
        {
            c.LuiHi("t0", host.FireTime - 8).LoLoad(0x23, "t1", "t0", host.FireTime - 8).La("t2", "Throwing").Lw("t3", 0, "t2").Nop().Sw("t1", 0, "t2");
            c.Bnez("t1", "Thrown").Addiu("t3", "t3", -Throwing).Bnez("t3", "Thrown").Nop();
            foreach (int aside in new[] { 0, MightyAside, -MightyAside }) c.La("t0", "Aside").Li("t1", aside).Sw("t1", 0, "t0").Jal("Shoot").Nop();
            c.La("t0", "Aside").Sw("zero", 0, "t0");
            c.Label("Thrown");
        }
        c.La("s0", "Rows").La("s1", "Flights").Li("s4", arrows);
        c.Label("Next").Lw("s2", 0, "s0").Nop().Beqz("s2", "Skip").Nop();
        c.Lhu("t0", 0x36, "s2").Li("t1", host.Class).Bne("t0", "t1", "Forget").Lbu("t0", 0x48, "s2").Nop().Andi("t0", "t0", 0x80).Bnez("t0", "Forget").Nop();  // (another level: its rows are others)
        c.Lw("t0", 12, "s1").Lw("t1", 16, "s1").Addiu("t0", "t0", -1).Sw("t0", 12, "s1").Li("t2", Waiting).Beq("t1", "t2", "Waits").Nop().Blez("t0", "Gone").Nop();
        if (mighty) c.Lbu("t0", 0x44, "s2").Nop().Addiu("t0", "t0", 77).Sb("t0", 0x44, "s2");    // (lightning never looks the same twice)
        // How much it falls with every step: tumbling away, or an arrow at the end of its way.
        c.Lw("t1", 16, "s1").Li("s3", 2).Beqz("t1", "Flies").Move("t2", "zero").Lbu("t0", 0x45, "s2").Li("t2", BounceFall).Addiu("t0", "t0", Tumble).B("Falls").Sb("t0", 0x45, "s2");
        c.Label("Flies");
        if (who.ShotSinks) c.Lw("t0", 12, "s1").Nop().Slti("t0", "t0", SinkFrom).Beqz("t0", "Falls").Lbu("t0", 0x45, "s2").Li("t2", Sink).Addiu("t0", "t0", -SinkTurn).Sb("t0", 0x45, "s2");
        c.Label("Falls").Sw("t2", 0x30, "sp");
        c.Label("Half");
        for (int i = 0; i < 3; i++) c.Lw("t0", 0xC + 4 * i, "s2").Lw("t1", 4 * i, "s1").Sw("t0", 0x20 + 4 * i, "sp").Addu("t0", "t0", "t1").Sw("t0", 0xC + 4 * i, "s2");
        c.Lw("t1", 8, "s1").Lw("t2", 0x30, "sp").Lw("t3", 16, "s1").Subu("t1", "t1", "t2").Sw("t1", 8, "s1").Addiu("a0", "sp", 0x20).Bnez("t3", "Tumbles").Addiu("a1", "s2", 0xC);
        c.Jal("Meets").Move("a2", "s2").Beqz("v0", "Halved").Li("t0", 1).Beq("v0", "t0", "Gone").Nop().Jal("Strikes").Nop().B("Skip").Nop();
        c.Label("Tumbles").Move("a2", "zero").Move("a3", "zero").Jal(host.Line).Sw("zero", 0x10, "sp").Bnez("v0", "Gone").Nop();
        c.Label("Halved").Addiu("s3", "s3", -1).Bnez("s3", "Half").Nop().B("Skip").Nop();
        // It has met something: when that one minds, the shot is gone; when nothing comes of it, off it bounces, away from there.
        c.Label("Waits").Lw("t2", 20, "s1").Lw("t3", 24, "s1").Lbu("t4", 0x48, "t2").Lhu("t5", 0x36, "t2").Sll("t4", "t4", 16).Or("t4", "t4", "t5").Bne("t3", "t4", "Gone").Srl("t4", "t4", 23).Bnez("t4", "Gone").Nop().Slti("t0", "t0", 1).Beqz("t0", "Skip").Nop();
        c.Li("a0", 1).Li("a1", 2).Addiu("a2", "s2", 0xC).Jal("Spray").Nop().Jal("Clink").Nop().Jal("Luck").Nop().Lbu("a0", 0x46, "s2").Andi("t0", "v0", 63).Srl("v0", "v0", 8).Andi("v0", "v0", 31).Addu("a0", "a0", "t0").Addu("a0", "a0", "v0");
        c.Jal("Loosen").Addiu("a0", "a0", 128 - BounceAside).B("Skip").Nop();
        c.Label("Gone").Jal(host.Free).Move("a0", "s2");
        c.Label("Forget").Sw("zero", 0, "s0");
        c.Label("Skip").Addiu("s0", "s0", 4).Addiu("s4", "s4", -1).Bnez("s4", "Next").Addiu("s1", "s1", FlightBytes);
        c.Jal("Blow").Nop().Jal("Clanged").Nop();
        if (mighty)
        {
            // His eyes glow while a power is on him: from step to step and back, and at its end they get their own colours again.
            Power("t3");
            c.La("s4", "Glowing").Lw("t1", 0, "s4").Beqz("t3", "EyesRest").Nop();
            c.Addiu("t2", "t1", 1).Sw("t2", 0, "s4").Andi("t2", "t1", GlowingEyes.Hold - 1).Bnez("t2", "EyesOut").Nop();
            c.Srl("t1", "t1", GlowingEyes.HoldBits).Andi("t1", "t1", 2 * GlowingEyes.StepCount - 1).Sltiu("t2", "t1", GlowingEyes.StepCount).Bnez("t2", "EyesStep").Nop().Xori("t1", "t1", 2 * GlowingEyes.StepCount - 1);
            c.Label("EyesStep").La("a0", "Eyes").Sll("t1", "t1", 5).Addiu("a1", "a0", GlowingEyes.StepsAt).B("EyesPut").Addu("a1", "a1", "t1");
            c.Label("EyesRest").Beqz("t1", "EyesOut").Nop().Sw("zero", 0, "s4").La("a0", "Eyes").Addiu("a1", "a0", GlowingEyes.OwnAt);
            c.Label("EyesPut").Jal(host.Picture).Nop();
            c.Label("EyesOut");
        }
        for (int i = 0; i < 6; i++) c.Lw("s" + i, Frame - 8 - 4 * i, "sp");
        c.Lw("ra", Frame - 4, "sp").Nop().Jr("ra").Addiu("sp", "sp", Frame);

        EmitBlow(c, host, blow, mighty);
        EmitBounce(c, host, mighty, Fresh, arrows);

        // Meets(a0: from, a1: to, a2: the arrow's row or 0): whether something on the way stops it (1: a wall), which gets the flame's hit.
        c.Label("Meets").Addiu("sp", "sp", -0x38).Sw("ra", 0x34, "sp").Sw("s0", 0x30, "sp").Sw("s1", 0x2C, "sp").Sw("s2", 0x28, "sp");
        c.Move("s0", "a0").Move("s1", "a1");
        c.Move("a0", "s1").Li("a1", Reach).Move("a3", "zero").Lui("t0", FlameHit >> 16).Sw("t0", 0x10, "sp").Sw("a2", 0x14, "sp").Jal(host.Hit).Move("a2", "zero");
        c.Beqz("v0", "Wall").Move("s2", "v0");
        c.Lhu("a0", 0x36, "v0").La("a1", "Pass").Jal("In").Nop().Beqz("v0", "Met").Move("v0", "s2");
        c.Label("Wall").Move("a0", "s0").Move("a1", "s1").Move("a2", "zero").Lui("a3", FlameHit >> 16).Jal(host.Line).Sw("zero", 0x10, "sp");
        c.Beqz("v0", "Met").Move("v0", "zero");
        // Ground that fire sets off.
        c.LuiHi("t0", host.WallPart).LoLoad(0x23, "t0", "t0", host.WallPart).Li("t2", 63).Andi("t1", "t0", 63).Beq("t1", "t2", "Puff").Sll("t1", "t1", 2);
        c.LuiHi("t0", host.GroundKinds).LoLoad(0x23, "t0", "t0", host.GroundKinds).Nop().Addu("t0", "t0", "t1").Lw("t0", 0, "t0").Li("t2", 3).Lbu("t1", 0, "t0").Nop().Bne("t1", "t2", "Puff").Nop();
        c.Lw("t1", 4, "t0").Lui("t2", FlameHit >> 16).Or("t1", "t1", "t2").Sw("t1", 4, "t0");
        c.Label("Puff").Li("a0", 1).Li("a1", 2).Jal("Spray").Move("a2", "s0").Li("v0", 1);
        c.Label("Met").Lw("ra", 0x34, "sp").Lw("s0", 0x30, "sp").Lw("s1", 0x2C, "sp").Lw("s2", 0x28, "sp").Jr("ra").Addiu("sp", "sp", 0x38);

        // Spray(a0: kind, a1: how many, a2: where): particles.
        c.Label("Spray").LuiHi("t9", host.Particle).LoLoad(0x23, "t9", "t9", host.Particle).Nop().Beqz("t9", "InOut").Move("a3", "zero").Jr("t9").Nop();

        // In(a0: a class, a1: a set): v0 not 0 when it is in it.
        c.Label("In").Sltiu("v0", "a0", Classes).Beqz("v0", "InOut").Srl("v1", "a0", 5).Sll("v0", "v1", 2).Addu("v0", "v0", "a1").Lw("v0", 0, "v0").Andi("a0", "a0", 31).Srlv("v0", "v0", "a0").Andi("v0", "v0", 1);
        c.Label("InOut").Jr("ra").Nop();

        // ---- An arrow leaves the bow ----
        const int F = 0xA8, Bow = 0x18, Way = 0x28, Face = 0x38, Matrix = 0x48, Angle = 0x68, Try = 0x70, Best = 0x7C, Centre = 0x80;
        void Abs(string r, string to) => c.Sra("v1", r, 31).Xor(to, r, "v1").Subu(to, to, "v1");
        c.Label("Shoot").Addiu("sp", "sp", -F).Sw("ra", F - 4, "sp");
        for (int i = 0; i < 6; i++) c.Sw("s" + i, F - 8 - 4 * i, "sp");
        // A free arrow: its row number s4 (0, 4), or none.
        c.La("t0", "Rows").Move("s4", "zero");
        c.Label("Slot").Addu("t1", "t0", "s4").Lw("t1", 0, "t1").Nop().Beqz("t1", "SlotFree").Li("t2", 4 * (arrows - 1)).Bne("s4", "t2", "Slot").Addiu("s4", "s4", 4).B("ShootOut").Nop();
        c.Label("SlotFree");
        c.Jal(host.Mouth).Addiu("a0", "sp", Bow);
        // The way he faces, level; and straight on: the way he leans too when he leans at all.
        c.LuiHi("t0", host.Spyro + 0xE).LoLoad(0x24, "t0", "t0", host.Spyro + 0xE);
        if (mighty) c.La("t1", "Aside").Lw("t1", 0, "t1").Nop().Addu("t0", "t0", "t1");
        c.Sb("zero", Angle, "sp").Sb("zero", Angle + 1, "sp").Sb("t0", Angle + 2, "sp");
        c.Addiu("a0", "sp", Angle).Addiu("a1", "sp", Matrix).Jal(host.Angles).Move("a2", "zero");
        c.Addiu("a0", "sp", Matrix).La("a1", "Ahead").Jal(host.Turn).Addiu("a2", "sp", Face);
        c.LuiHi("t0", host.Spyro + 0xD).LoLoad(0x24, "t0", "t0", host.Spyro + 0xD).Nop().Addiu("t1", "t0", 6).Andi("t1", "t1", 0xFF).Sltiu("t1", "t1", 13).Beqz("t1", "Leans").Nop().Move("t0", "zero");
        c.Label("Leans").Sb("t0", Angle + 1, "sp").Addiu("a0", "sp", Angle).Addiu("a1", "sp", Matrix).Jal(host.Angles).Move("a2", "zero");
        c.Addiu("a0", "sp", Matrix).La("a1", "Far").Jal(host.Turn).Addiu("a2", "sp", Way);
        // The nearest thing to aim at (its way ahead and twice its way aside).
        c.Li("t0", 0x7FFF).Sw("t0", Best, "sp");
        if (mighty) c.La("t1", "Aside").Lw("t1", 0, "t1").Nop().Bnez("t1", "Aimed").Nop();
        c.LuiHi("s0", host.Objects).LoLoad(0x23, "s0", "s0", host.Objects).Nop().Beqz("s0", "Aimed").Nop().Lw("s1", -4, "s0").Nop();
        c.Label("Look").Blez("s1", "Aimed").Nop();
        c.Lbu("t0", 0x48, "s0").Lw("s2", 8, "s0").Andi("t0", "t0", 0x80).Bnez("t0", "LookNext").Nop().Beqz("s2", "LookNext").Nop();
        for (int i = 0; i < 2; i++)
        {
            c.Lw("t0", 0xC + 4 * i, "s0").Lw("t1", Bow + 4 * i, "sp").Nop().Subu("t" + (6 + i), "t0", "t1");
            Abs("t" + (6 + i), "t2"); c.Slti("t2", "t2", AimFar).Beqz("t2", "LookNext").Nop();
        }
        c.Lw("t4", Face, "sp").Lw("t5", Face + 4, "sp").Nop();
        c.Mult("t6", "t4").Mflo("t0").Nop().Nop().Mult("t7", "t5").Mflo("t1").Nop().Nop().Addu("s3", "t0", "t1").Sra("s3", "s3", 12);                      // s3: ahead
        c.Slti("t2", "s3", AimNear).Bnez("t2", "LookNext").Slti("t2", "s3", AimFar).Beqz("t2", "LookNext").Nop();
        c.Mult("t6", "t5").Mflo("t0").Nop().Nop().Mult("t7", "t4").Mflo("t1").Subu("t0", "t0", "t1").Sra("t0", "t0", 12);
        Abs("t0", "t3"); c.Sra("t2", "s3", 1).Addiu("t2", "t2", AimAside).Slt("t2", "t2", "t3").Bnez("t2", "LookNext").Nop();                            // t3: aside
        c.Lbu("t0", 0, "s2").Lw("t1", 0x14, "s0").Sll("t0", "t0", 4).Addu("t1", "t1", "t0").Sw("t1", Centre + 8, "sp").Lw("t2", Bow + 8, "sp").Nop().Subu("t2", "t1", "t2");      // half its height up
        c.Sw("t6", Try, "sp").Sw("t7", Try + 4, "sp").Sw("t2", Try + 8, "sp");
        Abs("t2", "t0"); c.Addiu("t1", "s3", AimUp).Slt("t1", "t1", "t0").Bnez("t1", "LookNext").Nop();
        c.Sll("t3", "t3", 1).Addu("s3", "s3", "t3").Lw("t0", Best, "sp").Nop().Slt("t0", "s3", "t0").Beqz("t0", "LookNext").Nop();
        c.Lhu("a0", 0x36, "s0").La("a1", "Aim").Jal("In").Nop().Beqz("v0", "LookNext").Nop();
        // He must see it.
        c.Lw("t0", 0xC, "s0").Lw("t1", 0x10, "s0").Sw("t0", Centre, "sp").Sw("t1", Centre + 4, "sp");
        for (int i = 0; i < 3; i++) c.Lw("t0", Bow + 4 * i, "sp").Nop().Sw("t0", Matrix + 4 * i, "sp");
        c.Addiu("a0", "sp", Centre).Addiu("a1", "sp", Matrix).Move("a2", "zero").Move("a3", "zero").Jal(host.Line).Sw("zero", 0x10, "sp");
        c.Bnez("v0", "LookNext").Nop().Sw("s3", Best, "sp");
        c.Addiu("a0", "sp", Try).Jal(host.Length).Li("a1", 1).Nop().Blez("v0", "LookNext").Move("t9", "v0");
        for (int i = 0; i < 3; i++) { c.Lw("t0", Try + 4 * i, "sp").Li("t1", Step).Mult("t0", "t1").Mflo("t0").Nop().Nop(); c.YDiv("t0", "t9").Mflo("t0").Sw("t0", Way + 4 * i, "sp"); }
        c.Label("LookNext").Addiu("s0", "s0", 0x58).B("Look").Addiu("s1", "s1", -1);
        c.Label("Aimed");
        // Something between him and the bow, or right at it, is met at once.
        c.LuiHi("a0", host.Spyro).LoLoad(9, "a0", "a0", host.Spyro).Addiu("a1", "sp", Bow).Jal("Meets").Move("a2", "zero").Li("t0", 1).Beq("v0", "t0", "ShootOut").Move("s3", "v0");
        c.Jal(host.Take).Nop().Beqz("v0", "ShootOut").Move("s0", "v0");
        Fresh("Clear", i => c.Lw("t0", Bow + 4 * i, "sp").Nop());
        // It points the way it flies.
        c.Lw("a0", Way, "sp").Lw("a1", Way + 4, "sp").Jal(host.Atan2).Move("a2", "zero").Sb("v0", 0x46, "s0");
        c.Addiu("a0", "sp", Way).Jal(host.Length).Move("a1", "zero").Move("a0", "v0").Lw("a1", Way + 8, "sp").Jal(host.Atan2).Move("a2", "zero").Sb("v0", 0x45, "s0");
        c.La("t0", "Rows").Addu("t0", "t0", "s4").Sw("s0", 0, "t0").La("t1", "Flights").Sll("t0", "s4", 3).Addu("t1", "t1", "t0");
        for (int i = 0; i < 3; i++) c.Lw("t0", Way + 4 * i, "sp").Nop().Sw("t0", 4 * i, "t1");
        c.Li("t0", Updates).Sw("t0", 12, "t1").Beqz("s3", "ShootOut").Sw("zero", 16, "t1").Move("s1", "t1").Move("s2", "s0").Jal("Strikes").Move("v0", "s3");
        c.Label("ShootOut");
        for (int i = 0; i < 6; i++) c.Lw("s" + i, F - 8 - 4 * i, "sp");
        c.Lw("ra", F - 4, "sp").Nop().Jr("ra").Addiu("sp", "sp", F);

        var words = c.Encode(asm.Place([new(at, at + 0x8000, "Hunter's bow")]));
        Check(words, c.Labels[levels != null ? "Frame" : "Update"]);
        if (c.Labels["Arrow"] != 1) throw new InvalidOperationException("The arrow is not where its addresses say.");
        byte[] bytes = new byte[4 * words.Length];
        for (int i = 0; i < words.Length; i++) BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4 * i), words[i]);
        return bytes;
    }

    /// <summary>Spyro 2: where the program starts in what <see cref="Build"/> made.</summary>
    public static int Entry(byte[] program)
    {
        for (int i = 0; i + 8 <= program.Length; i += 4)
            if (BinaryPrimitives.ReadUInt32LittleEndian(program.AsSpan(i)) == 0x27BDFFE8 && BinaryPrimitives.ReadUInt32LittleEndian(program.AsSpan(i + 4)) == 0xAFBF0014) return i;
        throw new InvalidDataException("The bow's program has no start.");
    }

    /// <summary>Year of the Dragon: the two entries in what <see cref="Build"/> made (the level's work, its particles).</summary>
    public static (int Frame, int Particles) Entries(byte[] program)
    {
        int frame = -1, particles = -1;
        for (int i = 0; i + 8 <= program.Length; i += 4)
        {
            uint w = BinaryPrimitives.ReadUInt32LittleEndian(program.AsSpan(i)), n = BinaryPrimitives.ReadUInt32LittleEndian(program.AsSpan(i + 4));
            if (frame < 0 && w == 0x27BDFFE0 && n == 0xAFBF001C) frame = i;
            if (particles < 0 && w == (0x3C180000 | YotdFire + 0x8000 >> 16) && n == (0x27180000 | YotdFire & 0xFFFF)) particles = i;
        }
        return frame < 0 || particles < 0 ? throw new InvalidDataException("The bow's program has no start.") : (frame, particles);
    }

    /// <summary>The executable's part in Spyro 2: the program's call in the player's update, no fire, and no smoke after it (again: no change).</summary>
    public static void PatchExe(byte[] exe, Host host, uint entry, uint tint = Glow)
    {
        uint load = BinaryPrimitives.ReadUInt32LittleEndian(exe.AsSpan(0x18));
        Span<byte> At(uint a) => exe.AsSpan(checked((int)(a - load)) + 0x800, 4);
        uint Word(uint a) => BinaryPrimitives.ReadUInt32LittleEndian(At(a));
        void Put(uint a, uint w) => BinaryPrimitives.WriteUInt32LittleEndian(At(a), w);
        static uint Call(uint routine) => 0x0C000000 | routine >> 2 & 0x03FFFFFF;
        uint call = Word(host.Update), skip = Word(host.Hook + 8), smoke = Word(host.Smoke);
        if (call != Call(host.Flame) && call != Call(entry) || Word(host.Hook) != 0x92220000 || Word(host.Hook + 4) != 0
            || skip >> 16 != 0x1040 && skip >> 16 != 0x1000 || smoke >> 16 != 0x1040 && smoke >> 16 != 0x1000)
            throw new InvalidDataException($"{host.Name}'s flame differs from the USA game's, which Hunter's bow takes the place of.");
        Put(host.Update, Call(entry)); Put(host.Hook + 8, 0x10000000 | skip & 0xFFFF); Put(host.Smoke, 0x10000000 | smoke & 0xFFFF);
        foreach (uint at in Glows)
        {
            uint amount = Word(at);
            if (amount >> 16 is not (0x2402 or 0x2403) || (amount & 0xFFFF) is not (0xD8 or 0xA0 or 0x80 or Glow or GlowWithEyes))
                throw new InvalidDataException($"{host.Name}'s glow of a fairy's power differs from the USA game's.");
            Put(at, amount & 0xFFFF0000 | tint);
        }
    }

    /// <summary>How much of a power's colour goes over the player in Spyro 2 and Year of the Dragon, of 255. The games take 128 to 216 for Spyro, whose
    /// scales still show through it; Hunter and Ripto are drawn in plain colours and turned into one flat shape (seen 2026-12-27).
    /// <see cref="Glows"/>: where Spyro 2 loads it (Year of the Dragon's code stays as it is: the program lowers the amount itself) (invincible, superflame, ice breath and two more, in the order of the code).</summary>
    public const uint Glow = 0x30, GlowWithEyes = 0x10;
    /// <summary>Whose eyes glow with a power needs little colour over him: it would dim them, and make his cape grey.</summary>
    public static uint Tint(PlayerFigure who) => who.Glow != null ? GlowWithEyes : Glow;
    public static readonly IReadOnlyList<uint> Glows = [0x800322DC, 0x8003234C, 0x800323AC, 0x80032408, 0x800324A4];

    private static byte[] Bits(IEnumerable<int> classes)
    {
        byte[] bits = new byte[Classes / 8];
        foreach (int c in classes) if (c is >= 0 and < Classes) bits[c >> 3] |= (byte)(1 << (c & 7));
        return bits;
    }

    /// <summary>The arrow as an object's model: one animation of one frame, in plain colours, nothing to run into; and a second for a shot
    /// that comes apart into small ones (<see cref="PlayerFigure.Glow"/>).</summary>
    internal static byte[] Arrow(PlayerFigure who, uint[] steps, int radiusUnit)
    {
        var (points, sides) = who.Shot;
        static (int, int, int)[] Sized(Vector3[] points) => points.Select(p => ((int)Math.Round(p.X * HunterPackage.Size), (int)Math.Round(p.Y * HunterPackage.Size), (int)Math.Round(p.Z * HunterPackage.Size))).ToArray();
        List<Spyro2ModelFace> faces = [];
        foreach (var f in sides)
            foreach (int[] k in f.Vertices.Length == 3 ? new int[][] { [0, 1, 2] } : [[0, 1, 2], [0, 2, 3]])
                faces.Add(new([.. k.Select(i => f.Vertices[i])], [.. k.Select(i => f.Colours[i])], true, null));
        byte[] silent = new byte[16]; Array.Fill(silent, (byte)0xFF);
        List<Spyro2ModelAnimation> shown = [new([Sized(points)], [4], [-1])]; if (who.Glow != null) shown.Add(new([Sized([.. points.Select(p => p * SmallShot)])], [4], [-1]));
        return Spyro2ModelWriter.Write(new(shown, faces, silent, null), steps, radiusUnit);
    }

    /// <summary>A model as the games keep it once a level is loaded: its offsets are addresses.</summary>
    internal static byte[] Relocated(byte[] model, uint at)
    {
        byte[] result = new byte[(model.Length + 3) & ~3]; model.CopyTo(result, 0);
        uint Get(int o) => BinaryPrimitives.ReadUInt32LittleEndian(result.AsSpan(o));
        void Put(int o, uint v) => BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(o), v);
        uint count = Get(0), data = Get(0x38);
        for (int o = 0x14; o < 0x3C; o += 4) if (Get(o) != 0) Put(o, Get(o) + at);
        for (int a = 0; a < count; a++)
        {
            // (An animation's own offsets count from the data block.)
            int header = (int)Get(0x3C + 4 * a);
            for (int o = header + 0xC; o < header + 0x24; o += 4) Put(o, Get(o) + data + at);
            Put(0x3C + 4 * a, (uint)header + at);
        }
        return result;
    }

    /// <summary>The processor's own rules, which a wrong program breaks silently: a loaded value is not there for the next
    /// instruction, a product must be taken two instructions before the next one starts, and a jump's follower is no jump.</summary>
    internal static void Check(uint[] words, int from)
    {
        static bool Jumps(uint w) => w >> 26 is 1 or 2 or 3 or 4 or 5 or 6 or 7 || w >> 26 == 0 && (w & 0x3F) is 8 or 9 && w != 0;
        static bool Reads(uint w, uint r)
        {
            uint op = w >> 26, rs = w >> 21 & 31, rt = w >> 16 & 31;
            if (op is 2 or 3 or 15) return false;
            if (op == 0) return w != 0 && ((w & 0x3F) is not (0 or 2 or 3 or 16 or 18) && rs == r || (w & 0x3F) is not (8 or 9 or 16 or 18) && rt == r);
            return rs == r || op is 4 or 5 or >= 40 && rt == r;
        }
        for (int i = from; i + 2 < words.Length; i++)
        {
            uint w = words[i], n = words[i + 1];
            if (w >> 26 is >= 32 and < 40 && (w >> 16 & 31) is var r and not 0 && Reads(n, r)) throw new InvalidOperationException($"Word {i} is loaded and used at once.");
            if (w >> 26 == 0 && (w & 0x3F) is 16 or 18 && w >> 26 == 0 && w != 0 && new[] { n, words[i + 2] }.Any(x => x >> 26 == 0 && (x & 0x3F) is >= 24 and <= 27)) throw new InvalidOperationException($"Word {i} is a product taken too late.");
            if (Jumps(w) && Jumps(n)) throw new InvalidOperationException($"Word {i} jumps into a jump.");
        }
    }
}
