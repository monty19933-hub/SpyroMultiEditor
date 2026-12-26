using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.Core.Objectives;

/// <summary>How Spyro 2: Ripto's Rage! shows its orb, for the games that carry it as a collectible (Spyro the Dragon:
/// <see cref="ObjectiveCollectibles"/>; Year of the Dragon: <see cref="YearOfTheDragon.YearOfTheDragonObjectives"/>). Measured in
/// the USA game (2026-11-29, Summer Forest's free orb, class 113, watched update by update):
/// <list type="bullet">
/// <item>Colour: a gold cage (textured faces) round a ball of 60 faces the game lights itself (static mode 3, as the gems'
/// facets) in a deep green: on screen from about (0, 48, 8) in its shadow to (48, 136, 56), highlights toward (96, 136, 112).
/// The faces carry no colour of their own, so a converted copy that keeps their stored grey shows a silver ball
/// (<see cref="Ball"/> is the green it is lit in).</item>
/// <item>Size: the still model is drawn at twice its stored size, 314 units across (Spyro is about 580 tall).</item>
/// <item>Motion: it turns, its yaw byte +8 an update (a turn every 32 updates), and it bounces on the ground: its middle
/// leaves 144 over the floor at 40 an update and falls back at 3 an update per update (about 287 high, landing every 28 to 29
/// updates, 30 updates a second), a burst of sparkles where it lands; glints come and go on it.</item>
/// <item>Collected: it flashes into a bright glow and is gone in sparkles, and the orb counter shows.</item>
/// </list>
/// The ports use the donor's throw and independent turn. A descending orb rests on the floor
/// underneath it before starting its next throw.</summary>
public static class Spyro2OrbLook
{
    internal const int HudIncrementAt = 36, HudSlideOutAt = 87, HudDuration = 98;
    internal const int HudOpeningYaw = 32, HudYawPerUpdate = 4, HudTilt = 12;
    /// <summary>The row of the orb's middle that the slide's steps count up from.</summary>
    internal const int HudHiddenY = 238;
    internal static ReadOnlySpan<byte> HudSlideIn => [5, 10, 15, 20, 25, 30, 35, 40, 38, 37, 40, 39, 40];
    internal static ReadOnlySpan<byte> HudSlideOut => [43, 44, 43, 41, 38, 34, 29, 23, 16, 8, 0];

    /// <summary>Spyro 2's orb sound: the sample and descriptor its free-standing orb (Glimmer's class 113) plays when
    /// collected (its model's first sound slot: the class 113 code calls 0x80050648(orb, 0, 128) the update it is taken),
    /// read from the Spyro 2 disc; null when the disc's level has no such model or sound.</summary>
    public static (byte[] Descriptor, byte[] Sample)? Sound(Spyro2.Spyro2Disc disc)
    {
        var level = Spyro2.Spyro2Levels.Find("Glimmer");
        byte[] entry = Spyro2.Spyro2Levels.ReadEntry(disc, level);
        var models = Spyro2.Spyro2Models.Registered(entry);
        int end = models.Where(r => r.Slot > 0 && r.Class == 0).Select(r => r.EntryOffset).DefaultIfEmpty(-1).First();
        var orb = models.FirstOrDefault(r => r.Slot > 0 && r.Class == 113);
        if (orb.Class == 0 || end < 0) return null;
        int next = models.Where(r => r.EntryOffset > orb.EntryOffset).Select(r => r.EntryOffset).DefaultIfEmpty(end).Min();
        byte[] model = entry.AsSpan(orb.EntryOffset, next - orb.EntryOffset).ToArray();
        var (at, _) = Spyro2.Spyro2ModelFaces.SoundSlots(model);
        int id = model[at];
        var table = SoundTable(entry, level.Name);
        if (id == 0xFF || id >= table.Count) return null;
        return (table.Descriptor(id), table.Sample(id));
    }

    /// <summary>The ground-contact cue the free orb calls on each landing in Summer Forest, before the next throw.</summary>
    public static (byte[] Descriptor, byte[] Sample)? LandingSound(Spyro2Disc disc)
    {
        var level = Spyro2Levels.Find("Summer Forest");
        var table = SoundTable(Spyro2Levels.ReadEntry(disc, level), level.Name);
        return table.Count == 0 ? null : (table.Descriptor(0), table.Sample(0));
    }

    private static Spyro2SoundTable SoundTable(byte[] entry, string name)
    {
        var parts = Spyro2LevelData.Subfile(entry, name);
        return Spyro2SoundTable.Read(entry.AsSpan(parts[1].Offset, parts[1].Size).ToArray(),
            entry.AsSpan(parts[0].Offset, parts[0].Size).ToArray(), name);
    }

    internal const int LandingSoundSlot = 1, LandingSoundByte = 4 + LandingSoundSlot;

    /// <summary>The colour the ball is lit in (the shading of each face by its slope is added by the converters).</summary>
    public static readonly (byte R, byte G, byte B) Ball = (32, 140, 48);
    /// <summary>Spyro 2 draws a still model at twice its stored size.</summary>
    public const int DrawScale = 2;
    /// <summary>The ball's middle over where it is put, at the bottom of a bounce (Spyro 2: 144 over the floor).</summary>
    public const int Centre = 144;
    /// <summary>The turn, upward velocity and gravity per 30 Hz simulation update.</summary>
    public const int Turn = 8, Velocity = 40, Gravity = 3;
    internal const int Landing = 27, Phases = 29, StateOffset = 0x48;
    /// <summary>The updates the orb's pickup lasts, and the sparks an update where a level has only the game's own.</summary>
    public const int PickupFlashTicks = 12, PickupFlashSparks = 4;
    /// <summary>The burst when an orb is picked up, measured in Summer Forest's memory in the middle of one: four comets an
    /// update until there are 32. Each rests where the orb was, moves sixteen times and is gone; its tail joins its last six
    /// places to the end.</summary>
    internal const int CometCount = 32, CometLife = 16, CometSamples = 6, CometUpdates = CometLife + CometCount / 4;
    /// <summary>The star's light and the tail's at its head (blue, green, red; the tail's is one step up so that five equal
    /// steps end in black), and a sixth of the tail's half height at the head over the distance, in 256ths of a pixel.</summary>
    internal const int CometStar = 0x0B5683, CometGold = 0x40E0E0, CometTail = CometGold + 0x010101, CometGlow = 0x70000;
    private const int PickupSpeed = 50;
    internal const int ContactRadius = 512;

    internal static byte[] PickupVelocities()
    {
        byte[] result = new byte[4 * CometCount];
        double goldenAngle = Math.PI * (3 - Math.Sqrt(5));
        for (int i = 0; i < CometCount; i++)
        {
            // Interleave the latitudes so the first four comets already fan out across the pickup.
            int latitude = (i % 4) * 8 + i / 4;
            double z = 1 - (2.0 * latitude + 1) / CometCount;
            double ring = Math.Sqrt(1 - z * z);
            double angle = latitude * goldenAngle;
            result[4 * i] = Component(ring * Math.Cos(angle));
            result[4 * i + 1] = Component(ring * Math.Sin(angle));
            result[4 * i + 2] = Component(z);
        }
        return result;

        static byte Component(double fraction) => unchecked((byte)(sbyte)Math.Round(PickupSpeed * fraction));
    }

    /// <summary>Spyro 2 checks contact before the next bounce update. A0 is the port's orb origin, A1 is
    /// Spyro's position. V0 is true within 512 units vertically from the ball's centre and within 512
    /// horizontally using the game's max(abs X, abs Y) + 3/8 min(abs X, abs Y) distance.</summary>
    internal static uint[] ContactCode(bool distanceOnly = false)
    {
        var c = new NativeCaveAssembler().Code("OrbContact");
        if (!distanceOnly)
        {
            // The port's model is raised above its origin. The original game's origin is at the ball's centre.
            c.Lw("t0", 8, "a0").Lw("t1", 8, "a1").Nop();
            c.Subu("t0", "t1", "t0").Addiu("t0", "t0", ContactRadius - 1 - Centre);
            c.Sltiu("v0", "t0", 2 * ContactRadius - 1).Beqz("v0", "Return").Nop();
        }

        c.Lw("t0", 0, "a0").Lw("t1", 0, "a1").Lw("t2", 4, "a0").Lw("t3", 4, "a1");
        c.Subu("t0", "t0", "t1").Subu("t2", "t2", "t3");
        foreach (var (value, sign) in new[] { ("t0", "t1"), ("t2", "t3") })
            c.Sra(sign, value, 31).Xor(value, value, sign).Subu(value, value, sign);
        c.Slt("t1", "t0", "t2").Beqz("t1", "Ordered").Move("t3", "t2");
        c.Move("t3", "t0").Move("t0", "t2");
        c.Label("Ordered").Sll("t2", "t3", 1).Addu("t2", "t2", "t3").Srl("t2", "t2", 3);
        c.Addu("v0", "t0", "t2");
        if (!distanceOnly) c.Sltiu("v0", "v0", ContactRadius);
        c.Label("Return").Jr("ra").Nop();
        return c.Encode(c.Labels.ToDictionary(p => p.Key, p => 4 * (uint)p.Value));
    }
    internal const int FlashState = 0x60, Resting = FlashState - 1;
    private const int MaximumFallPhase = Resting - 1, GroundSearchDepth = 0x4000;

    /// <summary>The height over the authored centre through one throw, landing and pause.</summary>
    public static int Lift(int phase)
    {
        int p = phase % Phases;
        return p > Landing ? 0 : p * Velocity - Gravity * p * (p - 1) / 2;
    }

    public static int Height => Lift(14);

    /// <summary>Advance the orb's spin and bounce. A missing floor preserves an authored suspended placement.</summary>
    public static (int Phase, int Yaw, int Z) Step(int phase, int yaw, int z, int? floor = null)
    {
        yaw = (yaw + Turn) & 255;
        if (phase == Resting) return (0, yaw, z);
        int next = z + Velocity - Gravity * phase;
        if (phase >= Landing)
        {
            int ground = floor ?? (z - Lift(Landing));
            if (next <= ground) return (Resting, yaw, ground);
        }
        return (Math.Min(phase + 1, MaximumFallPhase), yaw, next);
    }

    /// <summary>Advance a live orb. t8 holds the new phase, including the resting phase on contact.</summary>
    internal static void EmitBounce(NativeCaveAssembler.Block code, string label, string orb, uint findFloor,
        Action<NativeCaveAssembler.Block>? saveFloor = null, Action<NativeCaveAssembler.Block>? restoreFloor = null)
    {
        string step = label + "Step", hit = label + "Hit", rearm = label + "Rearm", store = label + "Store";
        code.Lbu("t8", StateOffset, orb).Lw("t7", 0x14, orb).Li("t5", Resting);
        code.Beq("t8", "t5", rearm).Lui("v0", 0x8000);
        code.Sltiu("t0", "t8", Landing).Bnez("t0", step).Addiu("a0", orb, 0xC);

        // The descent starts above its support. Check the same vertical line
        // until the next step reaches the floor, even after a longer fall.
        saveFloor?.Invoke(code);
        code.Jal(findFloor).Li("a1", GroundSearchDepth);
        restoreFloor?.Invoke(code);
        code.Lw("t7", 0x14, orb).Bnez("v0", step).Lbu("t8", StateOffset, orb);
        code.B(hit).Addiu("v0", "t7", -Lift(Landing));

        code.Label(step).Li("t0", Velocity).Sll("t9", "t8", 1).Addu("t9", "t9", "t8");
        code.Subu("t9", "t0", "t9").Addu("t7", "t7", "t9");
        code.Slt("t0", "v0", "t7").Beqz("t0", hit).Sltiu("t0", "t8", MaximumFallPhase);
        code.B(store).Addu("t8", "t8", "t0");
        code.Label(rearm).B(store).Move("t8", "zero");
        code.Label(hit).Move("t7", "v0").Li("t8", Resting);
        code.Label(store).Lbu("t6", 0x46, orb).Sw("t7", 0x14, orb);
        code.Addiu("t6", "t6", Turn).Sb("t6", 0x46, orb).Sb("t8", StateOffset, orb);
    }

    /// <summary>Bake the ball's light into imported models. Lighting from above
    /// keeps the highlight in place while the orb spins around its vertical axis.</summary>
    public static (byte R, byte G, byte B) Shade(double nx, double ny, double nz)
    {
        double len = Math.Sqrt(nx * nx + ny * ny + nz * nz);
        double s = len == 0 ? 0.7 : 0.45 + 0.6 * Math.Max(0, -nz / len);
        static byte C(double v) => (byte)Math.Clamp(Math.Round(v), 0, 255);
        return (C(Ball.R * s), C(Ball.G * s), C(Ball.B * s));
    }
}
