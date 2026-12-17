using System.Buffers.Binary;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Objectives;

namespace Spyro.Editor.Core.YearOfTheDragon;

/// <summary>The bottom-centred orb counter that accompanies a Spyro 2 orb pickup, laid out as Spyro 2's own (its HUD
/// code at 0x8005304C, USA): the orb at x 240 sliding up to y 198, the count's last digit ending at x 206 in the big HUD
/// digits (Year of the Dragon's own, drawn by its gem counter's routine 0x800291DC), "ORB"/"ORBS" from x 271. The orb
/// is drawn as Spyro 2's HUD orb looks: a ball about 40 x 27 pixels in a gold cage about 49 x 32.</summary>
internal static class YearOfTheDragonOrbHud
{
    private const uint Magic = 0x4448554F; // OUHD
    private const uint AddPrimitive = 0x8004E77C, DrawText = 0x8002E76C;
    private const uint DrawDigitQuads = 0x8002E994, TextWidth = 0x8002EBD4;
    /// <summary>Year of the Dragon's big HUD number (count, left x, middle y, 0; the gem counter's), its digit pictures'
    /// table pointer and the table index of the digit 0.</summary>
    internal const uint BigNumber = 0x800291DC, HudPictures = 0x8006C868, DigitZero = 0x80071AAC;
    private const uint Cursor = 0x8006C744;
    internal const uint DrawEnvironment = 0x8006C6E0, FirstEnvironment = 0x8006FCDC, SecondEnvironment = 0x8006FD50;
    private const int Hook = YearOfTheDragonFlyIn.FrameHookOffset;
    private const int PreviousStorageBytes = 3 * YearOfTheDragonObjectiveCode.Sector;
    internal const int StorageBytes = 2 * YearOfTheDragonObjectiveCode.Sector;
    private const int LastEnvironment = 12, SpinTick = 16;
    internal const int IncrementAt = Spyro2OrbLook.HudIncrementAt, SlideOutAt = Spyro2OrbLook.HudSlideOutAt,
        Duration = Spyro2OrbLook.HudDuration;
    private const int IconX = 240, OffscreenY = 238, SteadyY = 198, Origin = 32;
    /// <summary>Spyro 2 ends the count at x 206 (its digits 24 wide, the last one from 182) and centres it 2 under the orb's
    /// y (digits 16 high from y - 6).</summary>
    internal const int DigitRight = 206, DigitMiddle = 2, DigitBytes = 40;
    private const int Segments = 6, RingBytes = (2 * Segments + 1) * 4, FrameBytes = 2 * RingBytes, Keyframes = 16;
    private const int StoredKeys = 5, ReversePoints = 8, MirrorX = 16, MirrorY = 32;
    private const int SphereSides = 12, IconWords = SphereSides * 6 + 4 * Segments * 5;
    private const int DrawBytes = 4 * (1 + IconWords) + 3 * DigitBytes + 4 * 20 + 12;

    internal static bool Supports(byte[] executable) =>
        executable.Matches(AddPrimitive, 0x3C038007) && executable.Matches(AddPrimitive + 4, 0x2463C718)
        && executable.Matches(DrawText, 0x3C188007) && executable.Matches(DrawText + 4, 0x2718C744)
        && executable.Matches(DrawDigitQuads, 0x3C188007) && executable.Matches(DrawDigitQuads + 4, 0x2718C744)
        && executable.Matches(TextWidth, 0x3C058006)
        && executable.Matches(BigNumber, 0x27BDFFB0) && executable.Matches(BigNumber + 4, 0x00804021)
        && executable.Matches(0x800553B4, 0x0040F809)
        && executable.Matches(0x8001E688, 0x8C42C6E0) && executable.Matches(0x8001E690, 0x2463FCDC)
        && executable.Matches(0x8001E69C, 0x24630074);

    private static bool Matches(this byte[] executable, uint address, uint word)
    {
        int offset = 0x800 + (int)(address - 0x80010000);
        return executable.Length >= offset + 4 && U32(executable, offset) == word;
    }

    internal static (byte[] Overlay, uint Flash) AddToOverlay(byte[] overlay, uint previousFlash)
    {
        uint at = YearOfTheDragonObjectiveCode.OverlayBase + (uint)overlay.Length;
        var (words, labels) = Program(at, U32(overlay, Hook), previousFlash);
        byte[] result = new byte[overlay.Length + StorageBytes];
        overlay.CopyTo(result, 0);
        for (int i = 0; i < words.Length; i++)
            BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(overlay.Length + 4 * i), words[i]);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(Hook), labels["Frame"]);
        return (result, labels["Flash"]);
    }

    internal static byte[] Strip(byte[] overlay, out bool carried)
    {
        carried = false;
        if (overlay.Length < YearOfTheDragonObjectiveCode.Sector + StorageBytes) return overlay;
        uint offset = unchecked(U32(overlay, Hook) - YearOfTheDragonObjectiveCode.OverlayBase - 8);
        if (offset < YearOfTheDragonObjectiveCode.Sector || offset > (uint)(overlay.Length - StorageBytes)
            || offset % YearOfTheDragonObjectiveCode.Sector != 0) return overlay;
        int start = (int)offset;
        int bytes = overlay.Length - start;
        carried = (bytes is StorageBytes or PreviousStorageBytes) && U32(overlay, start) == Magic;
        if (!carried) return overlay;
        byte[] original = overlay.AsSpan(0, start).ToArray();
        overlay.AsSpan(start + 4, 4).CopyTo(original.AsSpan(Hook));
        return original;
    }

    internal static (uint[] Words, IReadOnlyDictionary<string, uint> Labels) Program(uint at, uint previousFrame, uint previousFlash)
    {
        var asm = new NativeCaveAssembler();
        var c = asm.Code("OrbCounter");
        var data = asm.Data("OrbCounterData");
        c.Word(Magic).Word(previousFrame);
        EmitFrame(c, previousFrame);
        EmitTrigger(c, previousFlash);
        EmitNumber(c);
        EmitIcon(c);
        EmitRingFrame(c);
        // Age (0 is hidden), target count, area, last draw environment and the orb's independent spin.
        data.Label("State").Word(0).Word(0).Word(0).Word(0).Word(0);
        data.Label("Singular").Bytes("ORB\0"u8).Label("Plural").Bytes("ORBS\0"u8);
        data.Label("SlideIn").Bytes(Spyro2OrbLook.HudSlideIn);
        data.Label("SlideOut").Bytes(Spyro2OrbLook.HudSlideOut);
        // Five side-ring keys reproduce the complete turn by reflection and reversed vertex order.
        const int back = ReversePoints | MirrorX | MirrorY, backReflected = ReversePoints | MirrorY;
        data.Label("RingKeyIndex").Bytes([0, 1, 2, 3, 4, 3 | MirrorX, 2 | MirrorX, 1 | MirrorX,
            back, 1 | back, 2 | back, 3 | back, 4 | back, 3 | backReflected, 2 | backReflected, 1 | backReflected]);
        byte[] keys = RingKeys();
        data.Label("RingKeys").Bytes(keys.AsSpan(0, StoredKeys * RingBytes));
        data.Label("FixedRing").Bytes(keys.AsSpan(StoredKeys * RingBytes));
        data.Label("Body").Bytes(Body());
        data.Label("Packets0").Bytes(new byte[DrawBytes]);
        data.Label("Packets1").Bytes(new byte[DrawBytes]);
        c.Address = at;
        data.Address = at + (uint)c.Length;
        var labels = asm.Blocks.SelectMany(block => block.Labels.Select(pair =>
            (pair.Key, Address: block.Address + 4 * (uint)pair.Value))).ToDictionary(pair => pair.Key, pair => pair.Address);
        if (c.Length + data.Length > StorageBytes) throw new InvalidOperationException("The orb counter exceeds its reserved overlay space by " + (c.Length + data.Length - StorageBytes) + " bytes.");
        return ([.. c.Encode(labels), .. data.Encode(labels)], labels);
    }

    private static void EmitFrame(NativeCaveAssembler.Block c, uint previousFrame)
    {
        c.Label("Frame").Addiu("sp", "sp", -48).Sw("ra", 44, "sp").Sw("s0", 40, "sp").Sw("s1", 36, "sp").Sw("s2", 32, "sp");
        if (previousFrame != 0) c.Jal(previousFrame).Nop();
        c.La("s0", "State").Lw("s1", 0, "s0").La("t0", YearOfTheDragonFlyIn.LoadPhase);
        c.Beqz("s1", "FrameOut").Lw("t1", 0, "t0").Li("t2", -1).Bne("t1", "t2", "Hide").Nop();
        c.La("t0", YearOfTheDragonFlyIn.SubAreaWord).Lw("t1", 0, "t0").Lw("t2", 8, "s0").Nop();
        c.Bne("t1", "t2", "Hide").La("t0", YearOfTheDragonFlyIn.Paused);
        c.Lw("t1", 0, "t0").La("t0", YearOfTheDragonRescueCamera.FixedFlag).Lbu("t2", 0, "t0").Nop();
        c.Or("t1", "t1", "t2").Bnez("t1", "FrameOut").Nop();
        c.Sltiu("t0", "s1", Duration).Beqz("t0", "Hide").Addiu("t1", "s1", 1);
        c.Sw("t1", 0, "s0");

        // The update runs before the renderer swaps arenas. Keep all three parts of the HUD in
        // an overlay buffer the next world draw cannot overwrite while the GPU is reading it.
        c.La("t0", Cursor).Lw("t1", 0, "t0").LuiHi("t2", DrawEnvironment).LoLoad(0x23, "t2", "t2", DrawEnvironment);
        c.Lw("t3", LastEnvironment, "s0").Beqz("t1", "FrameOut").Sw("t1", 24, "sp");
        c.Beq("t2", "t3", "FrameOut").Nop().La("t4", FirstEnvironment).La("t5", "Packets0");
        c.Beq("t2", "t4", "UsePackets").Addiu("t4", "t4", (int)(SecondEnvironment - FirstEnvironment));
        c.Bne("t2", "t4", "FrameOut").Nop().La("t5", "Packets1");
        c.Label("UsePackets").Sw("t2", LastEnvironment, "s0").Sw("t5", 0, "t0");

        c.Sltiu("t0", "s1", Spyro2OrbLook.HudSlideIn.Length).Beqz("t0", "MaybeSlideOut").Li("s2", SteadyY);
        c.La("t0", "SlideIn").Addu("t0", "t0", "s1").B("Slide").Lbu("t1", 0, "t0");
        c.Label("MaybeSlideOut").Sltiu("t0", "s1", SlideOutAt).Bnez("t0", "Draw").Addiu("t1", "s1", -SlideOutAt);
        c.La("t0", "SlideOut").Addu("t0", "t0", "t1").Lbu("t1", 0, "t0").Nop();
        c.Label("Slide").Li("s2", OffscreenY).Subu("s2", "s2", "t1");
        c.Label("Draw").Lw("a0", SpinTick, "s0").Move("a1", "s2").Addiu("a0", "a0", 1);
        c.Jal("Icon").Sw("a0", SpinTick, "s0");
        c.Lw("t0", 4, "s0").Sltiu("t1", "s1", IncrementAt).Subu("s1", "t0", "t1");
        c.Move("a0", "s1").Jal("Number").Move("a1", "s2");
        c.Li("t0", 1).Bne("s1", "t0", "PluralText").Nop();
        c.La("a0", "Singular").B("LabelText").Nop();
        c.Label("PluralText").La("a0", "Plural");
        c.Label("LabelText").Li("a1", 271).Addiu("a2", "s2", -3).Li("a3", 6).Jal(DrawText).Sw("zero", 16, "sp");
        c.Lw("t1", 24, "sp").La("t0", Cursor).B("FrameOut").Sw("t1", 0, "t0");
        c.Label("Hide").Sw("zero", 0, "s0");
        c.Label("FrameOut").Lw("ra", 44, "sp").Lw("s0", 40, "sp").Lw("s1", 36, "sp").Lw("s2", 32, "sp");
        c.Jr("ra").Addiu("sp", "sp", 48);
    }

    private static void EmitNumber(NativeCaveAssembler.Block c)
    {
        // a0: the count, a1: the orb's y. The host's own big HUD digits (as its gem counter's), right-aligned where
        // Spyro 2 ends its count: the width of a digit is the digit 0's picture's (its table's u1 - u0).
        c.Label("Number").Addiu("sp", "sp", -32).Sw("ra", 28, "sp").Addiu("a2", "a1", DigitMiddle);
        c.La("t0", HudPictures).Lw("t0", 0, "t0").La("t1", DigitZero).Lh("t1", 0, "t1").Nop();
        c.Sll("t1", "t1", 3).Addu("t0", "t0", "t1").Lbu("t2", 4, "t0").Lbu("t3", 0, "t0").Nop();
        c.Subu("t2", "t2", "t3").Sltiu("t4", "a0", 10).Bnez("t4", "NumberPlaced").Move("t5", "t2");
        c.Sltiu("t4", "a0", 100).Bnez("t4", "NumberPlaced").Addu("t5", "t5", "t2");
        c.Addu("t5", "t5", "t2");
        c.Label("NumberPlaced").Li("t6", DigitRight).Subu("a1", "t6", "t5");
        c.Jal(BigNumber).Move("a3", "zero");
        c.Lw("ra", 28, "sp").Nop().Jr("ra").Addiu("sp", "sp", 32);
    }

    private static void EmitTrigger(NativeCaveAssembler.Block c, uint previousFlash)
    {
        // t0 names the kind and t1 names the objective block's Count routine. Forward the original particle arguments.
        c.Label("Flash").Beqz("t0", "Pass").Nop();
        c.Lbu("t2", Spyro2OrbLook.StateOffset, "a2").Li("t3", Spyro2OrbLook.FlashState + YearOfTheDragonObjectiveCode.GlowFrames);
        c.Bne("t2", "t3", "Pass").Nop();
        c.Addiu("sp", "sp", -40).Sw("ra", 36, "sp").Sw("a0", 16, "sp").Sw("a1", 20, "sp").Sw("a2", 24, "sp").Sw("a3", 28, "sp");
        c.Li("a0", -1).YJalr("t1").Li("a1", 1);
        c.La("t2", "State").La("t3", YearOfTheDragonFlyIn.SubAreaWord).Lw("t3", 0, "t3");
        // Start at the donor's opening angle only when a new HUD orb appears.
        c.Lw("t0", 0, "t2").Lw("t1", 8, "t2");
        c.Beqz("t0", "StartSpin").Li("t4", Spyro2OrbLook.HudOpeningYaw / Spyro2OrbLook.HudYawPerUpdate);
        c.Beq("t3", "t1", "RestartCounter").Nop();
        c.Label("StartSpin").Sw("t4", SpinTick, "t2");
        c.Label("RestartCounter").Li("t4", 1);
        c.Sw("t4", 0, "t2").Sw("v0", 4, "t2").Sw("t3", 8, "t2");
        c.Lw("a0", 16, "sp").Lw("a1", 20, "sp").Lw("a2", 24, "sp").Lw("a3", 28, "sp");
        c.Lw("ra", 36, "sp").Li("t0", 1).Addiu("sp", "sp", 40);
        c.Label("Pass");
        if (previousFlash != 0) c.J(previousFlash).Nop();
        else
        {
            c.La("t0", YearOfTheDragonObjectiveCode.ParticleHook).Lw("t9", 0, "t0").Nop().Beqz("t9", "NoParticles").Nop();
            c.Jr("t9").Nop();
            c.Label("NoParticles").Jr("ra").Nop();
        }
    }

    private static void EmitIcon(NativeCaveAssembler.Block c)
    {
        const int savedBytes = 48, stackBytes = savedBytes + 2 * FrameBytes;
        // The game's own ordering queue links this packet exactly like its other HUD primitives.
        c.Label("Icon").Addiu("sp", "sp", -stackBytes).Sw("ra", 44, "sp");
        string[] saved = ["s0", "s1", "s2", "s3", "s4", "s5", "s6"];
        for (int i = 0; i < saved.Length; i++) c.Sw(saved[i], 16 + 4 * i, "sp");
        c.La("t0", Cursor).Lw("s0", 0, "t0").Lui("t1", IconWords << 8).Andi("s6", "a0", 3);
        c.Sw("t1", 0, "s0").Addiu("s1", "s0", 4);
        c.Addiu("t0", "a1", -Origin).Sll("t0", "t0", 16).Ori("s3", "t0", IconX - Origin);
        // Reconstruct the neighboring frames before interpolation so that signed rounding stays the same.
        c.Srl("s2", "a0", 2).Andi("s2", "s2", Keyframes - 1).Addiu("s4", "sp", savedBytes);
        c.Move("a0", "s2").Jal("ExpandRingFrame").Move("a1", "s4");
        c.Addiu("a0", "s2", 1).Andi("a0", "a0", Keyframes - 1).Jal("ExpandRingFrame").Addiu("a1", "s4", FrameBytes);
        Ring(0, CageBack);
        Ring(RingBytes, CageBack);
        c.La("t0", "Body").Addiu("t1", "t0", 24 * SphereSides);
        c.Label("Sphere").Lw("t2", 0, "t0").Lw("t3", 4, "t0").Sw("t2", 0, "s1").Addu("t3", "t3", "s3").Sw("t3", 4, "s1");
        c.Addiu("t0", "t0", 8).Bne("t0", "t1", "Sphere").Addiu("s1", "s1", 8);
        Ring(4 * Segments, CageFront);
        Ring(RingBytes + 4 * Segments, CageFrontLit);
        c.Jal(AddPrimitive).Move("a0", "s0");
        c.La("t0", Cursor).Sw("s1", 0, "t0").Lw("ra", 44, "sp");
        for (int i = 0; i < saved.Length; i++) c.Lw(saved[i], 16 + 4 * i, "sp");
        c.Jr("ra").Addiu("sp", "sp", stackBytes);

        c.Label("Band").Addiu("sp", "sp", -24).Sw("ra", 16, "sp");
        c.Move("s2", "a0").Addiu("s5", "a0", 4 * Segments);
        c.Label("Quad").Sw("a3", 0, "s1");
        for (int corner = 0; corner < 4; corner++)
            c.Jal("Point").Addiu("a0", "s2", 2 * corner).Sw("v0", 4 * (corner + 1), "s1");
        c.Addiu("s2", "s2", 4).Bne("s2", "s5", "Quad").Addiu("s1", "s1", 20);
        c.Lw("ra", 16, "sp").Nop().Jr("ra").Addiu("sp", "sp", 24);

        c.Label("Point").Lbu("t0", 0, "a0").Lbu("t1", FrameBytes, "a0").Lbu("t2", 1, "a0").Lbu("t3", FrameBytes + 1, "a0");
        c.Subu("t1", "t1", "t0").Subu("t3", "t3", "t2");
        c.Mult("t1", "s6").Mflo("t1").Sra("t1", "t1", 2).Addu("t0", "t0", "t1");
        c.Mult("t3", "s6").Mflo("t3").Sra("t3", "t3", 2).Addu("t2", "t2", "t3").Sll("t2", "t2", 16);
        c.Addu("v0", "t0", "t2").Jr("ra").Addu("v0", "v0", "s3");

        void Ring(int offset, int color) => c.Lui("a3", color >> 16).Ori("a3", "a3", color & 0xFFFF)
            .Jal("Band").Addiu("a0", "s4", offset);
    }

    private static void EmitRingFrame(NativeCaveAssembler.Block c)
    {
        c.Label("ExpandRingFrame").La("t0", "RingKeyIndex").Addu("t0", "t0", "a0").Lbu("t0", 0, "t0");
        c.La("t2", "RingKeys").Andi("t1", "t0", ReversePoints - 1);
        // Each key occupies 13 packed [outerX, outerY, innerX, innerY] points.
        c.Sll("t3", "t1", 1).Addu("t3", "t3", "t1").Sll("t3", "t3", 2).Addu("t3", "t3", "t1");
        c.Sll("t3", "t3", 2).Addu("t2", "t2", "t3");
        c.Andi("t3", "t0", ReversePoints).Beqz("t3", "RingDirection").Li("t4", 4);
        c.Addiu("t2", "t2", RingBytes - 4).Li("t4", -4);
        c.Label("RingDirection").Andi("t6", "t0", MirrorX).Addiu("t5", "a1", RingBytes);
        // Reflect selected byte lanes of each vertex pair around the icon centre.
        c.Lui("t7", 0x00FF).Ori("t7", "t7", 0x00FF);
        c.Bnez("t6", "RingHorizontal").Andi("t3", "t0", MirrorY).Move("t7", "zero");
        c.Label("RingHorizontal").Beqz("t3", "RingAxesReady").Nop();
        c.Lui("t3", 0xFF00).Ori("t3", "t3", 0xFF00).Or("t7", "t7", "t3");
        const int reflectedCentre = (2 * Origin << 8) | 2 * Origin;
        c.Label("RingAxesReady").Lui("t8", reflectedCentre).Ori("t8", "t8", reflectedCentre).YAnd("t8", "t8", "t7");
        c.Label("RingPoint").Lw("t0", 0, "t2").Beqz("t7", "RingStore").Addu("t2", "t2", "t4");
        c.YAnd("t1", "t0", "t7").Subu("t3", "t8", "t1").Xor("t0", "t0", "t1").Or("t0", "t0", "t3");
        c.Label("RingStore").Sw("t0", 0, "a1").Addiu("a1", "a1", 4).Bne("a1", "t5", "RingPoint").Nop();
        // The second ring presents the same silhouette throughout the turn.
        c.La("t2", "FixedRing").Addiu("t5", "a1", RingBytes);
        c.Label("FixedRingPoint").Lw("t0", 0, "t2").Addiu("t2", "t2", 4).Sw("t0", 0, "a1");
        c.Addiu("a1", "a1", 4).Bne("a1", "t5", "FixedRingPoint").Nop().Jr("ra").Nop();
    }

    /// <summary>The cage's flat quads (GPU command 0x28, then blue, green, red): the far half in the shade and the near
    /// halves in Spyro 2's gold, the turning ring a little brighter.</summary>
    internal const int CageBack = 0x28106496, CageFront = 0x2820B8EE, CageFrontLit = 0x2840D2FF;
    /// <summary>The rings' outer and inner radius (pixels, before the 1.17 / 0.75 aspect of the icon).</summary>
    internal const int CageOuter = 21, CageInner = 17, BallAcross = 20, BallHigh = 14;
    /// <summary>The middle band: its radius, its height on screen (Spyro 2's is about 5 pixels high) and how much of it is
    /// above the ring it follows.</summary>
    internal const double CageMiddle = 19.5;
    internal const int BandHigh = 5, BandAbove = 2;

    private static byte[] RingKeys()
    {
        List<byte> data = [];
        const double tilt = Spyro2OrbLook.HudTilt * Math.Tau / 256;
        for (int frame = 0; frame < StoredKeys; frame++)
        {
            double yaw = Math.Tau * frame / Keyframes;
            double cy = Math.Cos(yaw), sy = Math.Sin(yaw);
            Band((cy, -sy * Math.Sin(tilt), -sy * Math.Cos(tilt)), (0, Math.Cos(tilt), -Math.Sin(tilt)), strip: false);
        }
        // The band round the middle stands upright, as Spyro 2's cage band does: a flat ring seen from the side would be
        // a line a pixel high.
        Band((1, 0, 0), (0, Math.Sin(tilt), Math.Cos(tilt)), strip: true);
        return [.. data];

        void Band((double X, double Y, double Z) u, (double X, double Y, double Z) v, bool strip)
        {
            double start = Math.Atan2(v.Z, u.Z) + Math.PI / 2;
            for (int edge = 0; edge <= 2 * Segments; edge++)
            {
                double angle = start + Math.PI * edge / Segments;
                double x = u.X * Math.Cos(angle) + v.X * Math.Sin(angle);
                double y = u.Y * Math.Cos(angle) + v.Y * Math.Sin(angle);
                if (strip)
                {
                    int across = (int)Math.Round(Origin + 1.17 * CageMiddle * x), middle = (int)Math.Round(Origin + 0.75 * CageMiddle * y);
                    data.AddRange([(byte)across, (byte)(middle - BandAbove), (byte)across, (byte)(middle + BandHigh - BandAbove)]);
                }
                else
                    foreach (int radius in new[] { CageOuter, CageInner })
                    {
                        data.Add((byte)Math.Round(Origin + 1.17 * radius * x));
                        data.Add((byte)Math.Round(Origin + 0.75 * radius * y));
                    }
            }
        }
    }

    private static byte[] Body()
    {
        byte[] data = new byte[24 * SphereSides];
        (uint Color, uint Position) Rim(int i)
        {
            double angle = 2 * Math.PI * i / SphereSides, x = Math.Cos(angle), y = Math.Sin(angle);
            // Spyro 2's ball on screen: deep green in its shadow (0, 48, 8) to (48, 136, 56) toward the light.
            double light = Math.Clamp(0.40 - 0.22 * x - 0.35 * y, 0, 1);
            uint color = (uint)((4 + (int)(44 * light)) | ((44 + (int)(92 * light)) << 8) | ((8 + (int)(48 * light)) << 16));
            return (color, (uint)((Origin + (int)Math.Round(BallAcross * x)) | ((Origin + (int)Math.Round(BallHigh * y)) << 16)));
        }
        for (int i = 0; i < SphereSides; i++)
        {
            var a = Rim(i);
            var b = Rim(i + 1);
            // Its highlight: Spyro 2's grey-green facet toward the upper left (96, 136, 112).
            uint[] words = [0x30648C58, (Origin - 5) | ((Origin - 5) << 16), a.Color, a.Position, b.Color, b.Position];
            for (int j = 0; j < words.Length; j++)
                BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(24 * i + 4 * j), words[j]);
        }
        return data;
    }

    private static uint U32(byte[] bytes, int offset) => BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset));
}
