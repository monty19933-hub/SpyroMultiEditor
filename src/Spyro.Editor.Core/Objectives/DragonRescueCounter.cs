using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.CompilerServices;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.Objectives;

internal static class DragonRescueCounter
{
    internal const int FirstTick = DragonRescueVoiceRuntime.DepartureAt;
    internal const int IncrementTick = FirstTick + 24;
    internal const int RolloverEnd = FirstTick + DragonRescueVoiceRuntime.CollapseTicks;
    private const int SlideAt = DragonRescueDeparture.FlashAt, SlideTicks = 16;
    internal const int EndTick = SlideAt + SlideTicks;
    private const int TrianglesPerPacket = 63, PackedTriangleBytes = 8, DigitBytes = 40;
    private const int MaxDigits = 3, DigitX = 256, DigitY = 61, DigitStep = 34, FaceWidth = 64;
    internal const int DigitPacketBytes = MaxDigits * DigitBytes;
    private const int DragonClass = 506, IconWidth = 55, IconHeight = 48;
    private const int IconX = 177, IconY = 25;

    private sealed record SourceArt(byte[]? Icon, byte[]? SinglePacket);
    private static readonly ConditionalWeakTable<UniversalSourceLibrary, SourceArt> Sources = new();

    /// <summary><c>End</c>: a word near <c>Cursor</c> that differs between the two halves of the drawing memory (where the half ends, or with
    /// <c>SeparateBuffers</c> also which one it is).</summary>
    internal readonly record struct Host(uint DrawDigit, int Colour, uint AddPrimitive, uint Cursor, uint End, bool SeparateBuffers);

    internal static byte[]? ForSource(UniversalSourceLibrary? library, bool singlePacket = false)
    {
        if (library == null) return null;
        var art = Sources.GetValue(library, Read);
        return singlePacket ? art.SinglePacket : art.Icon;
    }

    private static SourceArt Read(UniversalSourceLibrary source)
    {
        try { return Project(source.SharedModelPackage(DragonClass)); }
        catch (InvalidDataException) { return new(null, null); }
    }

    /// <summary>The same dragon as a small picture for a page (null without the disc): the counter's own colours, from the dark
    /// gold of its shaded sides to its pale gleam, with the light from its front.</summary>
    internal static HudPicture? Picture(UniversalSourceLibrary? library, int width, int height)
    {
        if (library == null || Posed(library.SharedModelPackage(DragonClass)) is not { } triangles) return null;
        const int fine = 8;
        int[] pixels = [.. Enumerable.Repeat(-1, fine * IconWidth * fine * IconHeight)];
        var light = Vector3.Normalize(new(.75f, -.65f, .1f));
        foreach (var triangle in triangles)
        {
            float shine = MathF.Pow(Math.Clamp(Vector3.Dot(triangle.Facing, light), 0, 1), 1.5f);
            int Channel(int dark, int bright) => (int)(dark + (bright - dark) * shine) >> 3;
            int colour = Channel(104, 248) | Channel(88, 224) << 5 | Channel(0, 112) << 10;
            Vector3 Corner(Vector3 v) => new(fine * (v.X + .5f), fine * (v.Y + .5f), 0);
            Fill(Corner(triangle.A), Corner(triangle.B), Corner(triangle.C), (x, y) => pixels[y * fine * IconWidth + x] = colour);
        }
        return new HudPicture(fine * IconWidth, fine * IconHeight, pixels).Shrunk(width, height);
    }

    internal static bool ValidArt(ReadOnlySpan<byte> bytes) =>
        bytes.Length is >= PackedTriangleBytes and <= 2 * TrianglesPerPacket * PackedTriangleBytes &&
        bytes.Length % PackedTriangleBytes == 0;

    // The source is the player's original HUD model. Project its fixed rescue pose once at export.
    private static SourceArt Project(ReadOnlySpan<byte> model)
    {
        if (Posed(model) is not { } triangles) return new(null, null);
        // Remove fully covered and subpixel faces before reserving GPU packets.
        int[] visible = new int[IconWidth * IconHeight];
        Array.Fill(visible, -1);
        for (int i = 0; i < triangles.Count; i++)
        {
            int face = i;
            Fill(triangles[i].A, triangles[i].B, triangles[i].C, (x, y) => visible[y * IconWidth + x] = face);
        }
        var byCoverage = visible.Where(i => i >= 0).GroupBy(i => i).OrderByDescending(pixels => pixels.Count())
            .Select(pixels => pixels.Key).ToArray();
        byte[] PackFaces(IEnumerable<int> facesToPack) => facesToPack.Order().SelectMany(i => triangles[i].Pack()).ToArray();
        byte[] icon = PackFaces(byCoverage);
        byte[] singlePacket = PackFaces(byCoverage.Take(48));
        return new(ValidArt(icon) ? icon : null, ValidArt(singlePacket) ? singlePacket : null);
    }

    // The pixels whose middles a face covers.
    private static void Fill(Vector3 a, Vector3 b, Vector3 c, Action<int, int> pixel)
    {
        for (int y = (int)MathF.Min(a.Y, MathF.Min(b.Y, c.Y)); y < MathF.Max(a.Y, MathF.Max(b.Y, c.Y)); y++)
            for (int x = (int)MathF.Min(a.X, MathF.Min(b.X, c.X)); x < MathF.Max(a.X, MathF.Max(b.X, c.X)); x++)
            {
                Vector3 p = new(x + .5f, y + .5f, 0);
                if (Edge(a, b, p) >= 0 && Edge(b, c, p) >= 0 && Edge(c, a, p) >= 0) pixel(x, y);
            }
    }

    // The model's faces towards the viewer in that pose, the farthest first (null: not that model).
    private static List<Triangle>? Posed(ReadOnlySpan<byte> model)
    {
        if (model.Length < 16 || model[3] != 0xFF) return null;
        int vertices = model[0], faces = model[1];
        uint vertexAt = BinaryPrimitives.ReadUInt32LittleEndian(model[4..]);
        uint faceAt = BinaryPrimitives.ReadUInt32LittleEndian(model[12..]);
        if (vertices == 0 || faces == 0 || vertexAt < 16 || vertexAt + 3L * vertices > model.Length
            || faceAt < 16 || faceAt + 8L * faces > model.Length) return null;
        Vector3[] pose = new Vector3[vertices];
        float yaw = MathF.Tau * 8 / 256;
        for (int i = 0; i < vertices; i++)
        {
            int off = (int)vertexAt + 3 * i;
            float x = unchecked((sbyte)model[off]), y = unchecked((sbyte)model[off + 1]);
            float z = unchecked((sbyte)model[off + 2]);
            float depth = x * MathF.Cos(yaw) - y * MathF.Sin(yaw);
            float perspective = 1f + depth / 384;
            pose[i] = new((x * MathF.Sin(yaw) + y * MathF.Cos(yaw)) / perspective, z / perspective, depth);
        }
        float left = pose.Min(p => p.X), right = pose.Max(p => p.X);
        float top = pose.Min(p => p.Y), bottom = pose.Max(p => p.Y);
        if (left >= right || top >= bottom) return null;
        for (int i = 0; i < vertices; i++)
        {
            var p = pose[i];
            pose[i] = new(MathF.Round((p.X - left) * (IconWidth - 1) / (right - left)),
                MathF.Round((p.Y - top) * (IconHeight - 1) / (bottom - top)), p.Z);
        }
        List<Triangle> triangles = [];
        for (int i = 0; i < faces; i++)
        {
            uint word = BinaryPrimitives.ReadUInt32LittleEndian(model[((int)faceAt + 8 * i)..]);
            int a = (int)(word >> 23) & 127, b = (int)(word >> 16) & 127;
            int c = (int)(word >> 9) & 127, d = (int)(word >> 2) & 127;
            if (Math.Max(Math.Max(a, b), Math.Max(c, d)) >= vertices) return null;
            Add(pose[a], pose[b], pose[c]);
            if (c != d) Add(pose[b], pose[d], pose[c]);
        }
        triangles.Sort((a, b) => a.Depth.CompareTo(b.Depth));
        return triangles;

        void Add(Vector3 a, Vector3 b, Vector3 c)
        {
            var normal = Vector3.Cross(b - a, c - a);
            if (normal.Z <= 0) return;
            normal = Vector3.Normalize(normal);
            float light = Math.Clamp(Vector3.Dot(normal, new(.6f, -1.1f, -.2f)), 0, 1);
            triangles.Add(new(a, b, c, (byte)(88 + (int)(102 * light)), normal));
        }
    }

    private static float Edge(Vector3 a, Vector3 b, Vector3 p) =>
        (b.X - a.X) * (p.Y - a.Y) - (b.Y - a.Y) * (p.X - a.X);

    private readonly record struct Triangle(Vector3 A, Vector3 B, Vector3 C, byte Gold, Vector3 Facing)
    {
        internal float Depth => A.Z + B.Z + C.Z;
        internal byte[] Pack() =>
            [(byte)A.X, (byte)A.Y, (byte)B.X, (byte)B.Y, (byte)C.X, (byte)C.Y, Gold, (byte)((Gold - 88) * 2 / 5 + 8)];
    }

    internal static void Emit(NativeCaveAssembler.Block c, NativeCaveAssembler.Block d, Host host, byte[] art, uint count = 0,
        bool sharedPackets = false)
    {
        int triangles = art.Length / PackedTriangleBytes;
        int packetBytes = 16 * triangles + 4 * ((triangles + TrianglesPerPacket - 1) / TrianglesPerPacket);
        int bytes = packetBytes + DigitPacketBytes;
        const int frame = 72;
        c.Label("RescueCounterDraw");
        if (sharedPackets)
            c.Move("t1", "a0").Move("t2", "a2"); // the caller has validated the scene and owns the packet buffer
        else
        {
            c.La("t0", "RescueVoiceData").Lw("t1", 0, "t0");
            c.Lw("t2", DragonRescueVoiceRuntime.Exit, "t0").Beqz("t1", "RescueCounterOut").Addiu("t3", "t2", -FirstTick);
            c.Sltiu("t3", "t3", EndTick - FirstTick).Beqz("t3", "RescueCounterOut").Nop();
        }
        c.Addiu("sp", "sp", -frame).Sw("ra", 68, "sp");
        if (sharedPackets) c.Sw("a1", 32, "sp");
        string[] saved = ["s0", "s1", "s2", "s3", "s4", "s5", "s6", "s7"];
        for (int i = 0; i < saved.Length; i++) c.Sw(saved[i], 36 + 4 * i, "sp");
        c.Move("s0", "t2").Move("s1", "t1").Move("s2", "zero");
        c.Sltiu("t3", "s0", SlideAt + 1).Bnez("t3", "RescueCounterArena").Addiu("t0", "s0", -SlideAt);
        c.Sll("t3", "t0", 2).Subu("s2", "t0", "t3"); // rise three pixels per display tick
        c.Label("RescueCounterArena").La("t0", host.Cursor);
        if (sharedPackets)
            c.Lw("s4", 0, "t0").La("t2", "RescueCounterState");
        else
        {
            c.Lw("s3", 0, "t0").Lw("t1", (int)(host.End - host.Cursor), "t0").Nop();
            c.Beqz("s3", "RescueCounterReturn").Nop().Beqz("t1", "RescueCounterReturn").La("t2", "RescueCounterState");
            c.Lw("t4", 12, "t2").Nop().Beq("t1", "t4", "RescueCounterReturn").Nop().Sw("t1", 12, "t2");
            if (host.SeparateBuffers)
            {
                c.Lw("t3", 8, "t2").La("s4", "RescueCounterPackets0").Beqz("t3", "RescueCounterFirstBuffer").Nop();
                c.Beq("t1", "t3", "RescueCounterCount").Nop().La("s4", "RescueCounterPackets1").B("RescueCounterCount").Nop();
                c.Label("RescueCounterFirstBuffer").Sw("t1", 8, "t2");
            }
            else
            {
                c.Subu("t1", "t1", "s3").Slti("t1", "t1", bytes);
                c.Bnez("t1", "RescueCounterReturn").Move("s4", "s3");
            }
        }
        c.Label("RescueCounterCount").Lw("t3", 0, "t2").Lw("s5", 4, "t2").Nop();
        c.Beq("s1", "t3", "RescueCounterReady").Li("a0", -1);
        if (sharedPackets) c.Lw("t0", 32, "sp").Move("a1", "zero").Jalr("t0").Nop();
        else if (count == 0) c.Jal("Count").Move("a1", "zero");
        else c.Jal(count).Move("a1", "zero");
        c.La("t2", "RescueCounterState").Sw("s1", 0, "t2").Sw("v0", 4, "t2").Move("s5", "v0");
        c.Label("RescueCounterReady").Beqz("s5", "RescueCounterReturn").Nop();
        if (sharedPackets)
        {
            c.Jal("RescueCounterIcon").Li("a1", triangles);
            c.Addiu("s2", "s2", DigitY);
        }
        else
        {
            c.La("s6", "RescueCounterArt").Addiu("s2", "s2", IconY);
            for (int remaining = triangles; remaining > 0; remaining -= TrianglesPerPacket)
                c.Jal("RescueCounterIcon").Li("a0", Math.Min(remaining, TrianglesPerPacket));
            c.La("t0", host.Cursor).Sw("s4", 0, "t0").Addiu("s2", "s2", DigitY - IconY);
        }
        c.Label("RescueCounterDigits").Addiu("a0", "s5", -1).Jal("RescueCounterDecimal").Nop();
        c.Move("s6", "v0").Jal("RescueCounterDecimal").Move("a0", "s5");
        c.Move("s5", "v0").Li("s7", DigitX);
        c.Label("RescueCounterNextDigit").Andi("t0", "s6", 15).Andi("t1", "s5", 15);
        c.Move("a1", "t1").Li("a2", FaceWidth).Beq("t0", "t1", "RescueCounterDigitReady").Nop();
        c.Sltiu("t3", "s0", IncrementTick).Beqz("t3", "RescueCounterNewDigit").Nop().Move("a1", "t0");
        c.Label("RescueCounterNewDigit").Addiu("t3", "s0", -FirstTick).Sltiu("t4", "t3", RolloverEnd - FirstTick);
        c.Beqz("t4", "RescueCounterDigitReady").La("t4", "RescueCounterTurn");
        c.Addu("t4", "t4", "t3").Lbu("a2", 0, "t4");
        c.Label("RescueCounterDigitReady").Beqz("a1", "RescueCounterAdvance").Move("a0", "s7");
        c.Jal("RescueCounterDigit").Move("a3", "s2");
        c.Label("RescueCounterAdvance").Sra("s5", "s5", 4).Sra("s6", "s6", 4).Or("t0", "s5", "s6");
        c.Bnez("t0", "RescueCounterNextDigit").Addiu("s7", "s7", DigitStep);
        if (host.SeparateBuffers) c.La("t0", host.Cursor).Sw("s3", 0, "t0");
        c.Label("RescueCounterReturn").Lw("ra", 68, "sp");
        for (int i = 0; i < saved.Length; i++) c.Lw(saved[i], 36 + 4 * i, "sp");
        c.Jr("ra").Addiu("sp", "sp", frame);
        if (!sharedPackets) c.Label("RescueCounterOut").Jr("ra").Nop();

        if (sharedPackets) EmitSharedIcon(c, d, host, art);
        else EmitIcon(c, host);
        EmitDigits(c, host);
        d.Label("RescueCounterState").Bytes(new byte[sharedPackets ? 8 : 16]);
        d.Label("RescueCounterTurn").Bytes(Enumerable.Range(0, RolloverEnd - FirstTick)
            .Select(tick => (byte)Math.Max(2, Math.Round(FaceWidth * Math.Abs(Math.Cos(Math.Tau * tick / 32))))).ToArray());
        if (host.SeparateBuffers)
        {
            d.Label("RescueCounterPackets0").Bytes(new byte[bytes]);
            d.Label("RescueCounterPackets1").Bytes(new byte[bytes]);
        }
        if (!sharedPackets) d.Label("RescueCounterArt").Bytes(art);
    }

    // The shared scene waits for the GPU before touching this ready-to-draw packet.
    // Only its Y coordinates change during the counter's exit slide.
    private static void EmitSharedIcon(NativeCaveAssembler.Block c, NativeCaveAssembler.Block d, Host host, byte[] art)
    {
        int triangles = art.Length / PackedTriangleBytes;
        if (triangles > TrianglesPerPacket) throw new InvalidDataException("A compact rescue icon must fit in one GPU packet.");
        c.Label("RescueCounterIcon").La("a0", "RescueCounterArt").La("t0", "RescueCounterIconY");
        c.Lw("t1", 0, "t0").Sll("t3", "a1", 26).Sw("s2", 0, "t0").Subu("t1", "s2", "t1").Sw("t3", 0, "a0");
        c.Beqz("t1", "RescueCounterIconLink").Addiu("t0", "a0", 4);
        c.Label("RescueCounterIconSlide").Lh("t3", 6, "t0").Lh("t4", 10, "t0").Lh("t5", 14, "t0");
        c.Addu("t3", "t3", "t1").Addu("t4", "t4", "t1").Addu("t5", "t5", "t1");
        c.Sh("t3", 6, "t0").Sh("t4", 10, "t0").Sh("t5", 14, "t0");
        c.Addiu("a1", "a1", -1).Bnez("a1", "RescueCounterIconSlide").Addiu("t0", "t0", 16);
        c.Label("RescueCounterIconLink").J(host.AddPrimitive).Nop();
        d.Label("RescueCounterIconY").Word(0).Label("RescueCounterArt").Word((uint)triangles << 26);
        for (int face = 0; face < art.Length; face += PackedTriangleBytes)
        {
            uint colour = art[face + 6];
            d.Word(0x20000000u | (uint)art[face + 7] << 16 | colour << 8 | colour);
            for (int v = 0; v < 6; v += 2)
                d.Word((uint)(IconY + art[face + v + 1]) << 16 | (uint)(IconX + art[face + v]));
        }
    }

    private static void EmitIcon(NativeCaveAssembler.Block c, Host host)
    {
        c.Label("RescueCounterIcon").Sll("t0", "a0", 26).Move("t7", "s4").Sw("t0", 0, "s4").Addiu("s4", "s4", 4);
        c.Label("RescueCounterFace").Lbu("t0", 6, "s6").Lbu("t1", 7, "s6").Sll("t2", "t0", 8);
        c.Sll("t1", "t1", 16).Or("t0", "t0", "t2").Lui("t2", 0x2000).Or("t0", "t0", "t1");
        c.Or("t0", "t0", "t2").Sw("t0", 0, "s4");
        for (int v = 0; v < 3; v++)
        {
            c.Lbu("t0", 2 * v, "s6").Lbu("t1", 2 * v + 1, "s6").Addiu("t0", "t0", IconX);
            c.Addu("t1", "t1", "s2").Sh("t0", 4 + 4 * v, "s4").Sh("t1", 6 + 4 * v, "s4");
        }
        c.Addiu("s6", "s6", PackedTriangleBytes).Addiu("a0", "a0", -1).Bnez("a0", "RescueCounterFace").Addiu("s4", "s4", 16);
        c.J(host.AddPrimitive).Move("a0", "t7");
    }

    private static void EmitDigits(NativeCaveAssembler.Block c, Host host)
    {
        // Pack the visible decimal digits from left to right. Zero in a slot represents a blank.
        c.Label("RescueCounterDecimal").Move("v0", "zero").Li("t0", 10);
        c.Label("RescueCounterDecimalLoop").Word(Divide("a0", "t0")).Sll("v0", "v0", 4);
        c.Mfhi("t1").Mflo("a0").Addiu("t1", "t1", 1).Bnez("a0", "RescueCounterDecimalLoop").Or("v0", "v0", "t1");
        c.Jr("ra").Nop();

        c.Label("RescueCounterDigit").Addiu("sp", "sp", -40).Sw("ra", 36, "sp");
        c.Sw("a0", 32, "sp").Sw("a2", 28, "sp").Sw("a3", 24, "sp");
        c.La("t0", host.Cursor).Lw("t1", 0, "t0").Addiu("a1", "a1", '0' - 1);
        c.Sw("t1", 20, "sp").Sw("a1", 12, "sp");
        c.Addiu("a0", "sp", 12).Move("a1", "zero").Move("a2", "zero").Li("a3", host.Colour);
        // The native routine reads its fifth argument before emitting the glyph.
        c.Jal(host.DrawDigit).Sw("zero", 16, "sp");
        c.La("t0", host.Cursor).Lw("t0", 0, "t0").Lw("t1", 20, "sp").Nop();
        c.Beq("t0", "t1", "RescueCounterDigitOut").Lw("t2", 32, "sp");
        c.Lw("t3", 28, "sp").Lw("t4", 24, "sp").Lh("t5", 16, "t1").Nop();
        c.Addiu("t7", "t1", 24).Addiu("t4", "t4", -16);
        c.Label("RescueCounterDigitVertex").Lh("t0", 8, "t1").Lh("t6", 10, "t1").Sll("t0", "t0", 1).Subu("t0", "t0", "t5");
        c.Mult("t0", "t3").Sll("t6", "t6", 1).Addu("t6", "t6", "t4");
        c.Mflo("t0").Sra("t0", "t0", 6).Addu("t0", "t0", "t2");
        c.Sh("t0", 8, "t1").Sh("t6", 10, "t1");
        c.Bne("t1", "t7", "RescueCounterDigitVertex").Addiu("t1", "t1", 8);
        c.Label("RescueCounterDigitOut").Lw("ra", 36, "sp").Nop().Jr("ra").Addiu("sp", "sp", 40);
    }

    private static uint Divide(string numerator, string denominator) =>
        (uint)(NativeCaveAssembler.Reg[numerator] << 21 | NativeCaveAssembler.Reg[denominator] << 16 | 0x1B);
}
