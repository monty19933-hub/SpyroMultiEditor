using System.Buffers.Binary;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>A corner of a Spyro the Dragon model face: the vertex, its colour and (textured faces) its place on the
/// texture page.</summary>
public readonly record struct Spyro1Corner(int Vertex, byte R, byte G, byte B, byte U, byte V);

/// <summary>A face of a Spyro the Dragon model as its game stores it: 3 corners (a triangle) or 4 (a quad, in the
/// order the GPU draws it as a strip: 0 1 2, then 1 2 3), whether both sides are drawn, and for a textured face its
/// texture page word (GPU tpage: x/64 in bits 0-3, y/256 in bit 4, depth in bits 7-8) and palette word (GPU clut).</summary>
public sealed record Spyro1Face(Spyro1Corner[] Corners, bool TwoSided, bool Textured, int Page, int Clut)
{
    public bool SemiTransparent { get; init; }
    /// <summary>How much nearer than it is it counts when the faces are put in order, in the later games' steps (<see cref="YearOfTheDragon.YotdFace.Nearer"/>):
    /// Spyro the Dragon keeps it in bits 28-31 of the colours' word, as how much farther, in steps half as large.</summary>
    public int Nearer { get; init; }
    /// <summary>A textured face drawn in its picture's colour (no room for the picture).</summary>
    public bool Flattened { get; init; }
}

/// <summary>One animation of a Spyro the Dragon model: its frames (every vertex in model units: world units, x forward,
/// y, z down), the frame a sound plays on (the model's sound slot, -1 none), its speed (64 = a frame each tick, 32 =
/// every other tick, blended) and the faces it draws.</summary>
public sealed record Spyro1Animation(IReadOnlyList<(int X, int Y, int Z)[]> Frames, IReadOnlyList<int> FrameSounds, int Speed,
    IReadOnlyList<Spyro1Face> Faces)
{
    /// <summary>Why the animation could not be read (it then has no frames and is not converted), or null.</summary>
    public string? Problem { get; init; }

    public int VertexCount => Frames.Count == 0 ? 0 : Frames[0].Length;
}

/// <summary>A Spyro the Dragon object model read for conversion: its animations (a still model reads as one animation of
/// one frame), its 16 sound slots, and its collision capsule (radius, low and high centre heights above the origin,
/// world units), when it has one.</summary>
public sealed record Spyro1Model(IReadOnlyList<Spyro1Animation> Animations, byte[] SoundSlots, (int Radius, int Low, int High)? Capsule,
    bool Still)
{
    /// <summary>Every vertex of every frame, for bounds.</summary>
    public IEnumerable<(int X, int Y, int Z)> AllPoints => Animations.SelectMany(a => a.Frames).SelectMany(f => f);
}

/// <summary>Reads Spyro the Dragon (USA) object model packages (a level's registered model or one of the game's shared
/// models) into frames and faces.
/// <list type="bullet">
/// <item>Animated package (first word = animation count): +4 sixteen sound slots, +0x14 the collision block (high bit:
/// from the package's start), +0x34 the model data, +0x38 one header per animation. Header: frame count (16 bits), colour
/// count (16 bits), +5 scale shift (vertices x 2^n), +6 delta shift - 1, +8 vertex count, +0xC speed, +0x14/+0x18 the
/// near faces and their palette, +0x1C/+0x20 the far ones (all from the model data), then 8 bytes per frame: vertex
/// data offset (low 21 bits, from the model data) with a sound slot in the top byte (0xFF none), and the count of
/// absolute vertex words in the top byte of the second word (its low 16 bits: face changes per frame, which this reader
/// refuses). Vertices: 32-bit absolute words (x bits 21-31, y 11-21, z/2 0-11, bit 0 = the next is a delta) then
/// 16-bit deltas (x bits 11-15, y 6-10, z 1-5, in steps of the delta shift; bit 0 = the next is a delta too).
/// Faces: a word with three vertices (bits 22, 13, 4; bit 31 a quad, bit 1 textured, bit 0 both sides), a word with
/// their colours (bits 19, 10, 1), for a quad a word with the fourth vertex (bits 2-10) and colour (bits 11-19), then
/// a 12-byte GPU texture field when textured (u v of corners 0, 1, 2, 3 at bytes 0, 4, 8, 10; palette at 2; page at 6).</item>
/// <item>Still package (first word negative): signed vertex count (byte 0), face count (byte 1), then offsets of the
/// vertices (signed bytes x 2), colours and faces (8 bytes: four 7-bit vertex numbers at bits 23, 16, 9, 2, a third
/// equal to the fourth for a triangle, and a colour word).</item>
/// </list>
/// Refusals (<see cref="InvalidDataException"/>) name what the reader does not handle.</summary>
public static class Spyro1Models
{
    /// <summary>The classes Spyro the Dragon's own code sets on top of a class, which its look needs: the three-flame
    /// chest's fan (class 0x188, made by the chest's code at its own place; without it the lid has a hole).</summary>
    public static IReadOnlyList<int> PartsOf(int cls) => cls == 0x186 ? [0x188] : [];

    /// <summary>A still model with another one of the same level at the same place, as one.</summary>
    public static Spyro1Model Join(Spyro1Model body, Spyro1Model part)
    {
        var (a, b) = (body.Animations[0], part.Animations[0]);
        int from = a.VertexCount;
        return body with
        {
            Animations = [a with
            {
                Frames = [[.. a.Frames[0], .. b.Frames[0]]], FrameSounds = [-1],
                Faces = [.. a.Faces, .. b.Faces.Select(f => f with { Corners = [.. f.Corners.Select(c => c with { Vertex = c.Vertex + from })] })],
            }],
        };
    }

    /// <summary>A class's model with the parts its code sets on it (<see cref="PartsOf"/>; <paramref name="package"/>: a class's
    /// package from the same level). A part the disc does not have is left out.</summary>
    public static Spyro1Model Read(byte[] package, int cls, Func<int, byte[]> parts)
    {
        var model = Read(package);
        foreach (int part in PartsOf(cls))
            try { model = Join(model, Read(parts(part))); }
            catch (InvalidDataException) { }
        return model;
    }

    private static uint U32(ReadOnlySpan<byte> b, int at) => at >= 0 && at + 4 <= b.Length ? BinaryPrimitives.ReadUInt32LittleEndian(b[at..]) : throw new InvalidDataException("The Spyro the Dragon model is shorter than its own pointers say.");
    private static int U16(ReadOnlySpan<byte> b, int at) => at >= 0 && at + 2 <= b.Length ? BinaryPrimitives.ReadUInt16LittleEndian(b[at..]) : throw new InvalidDataException("The Spyro the Dragon model is shorter than its own pointers say.");

    public static Spyro1Model Read(ReadOnlySpan<byte> package) => Read(package, keepBaseFaces: false);

    internal static Spyro1Model Read(ReadOnlySpan<byte> package, bool keepBaseFaces)
    {
        if (package.Length < 0x18) throw new InvalidDataException("The Spyro the Dragon model is too short.");
        int first = unchecked((int)U32(package, 0));
        byte[] bytes = package.ToArray();
        return first > 0 ? Animated(bytes, keepBaseFaces) : Still(bytes);
    }

    private static Spyro1Model Animated(byte[] p, bool keepBaseFaces)
    {
        int count = (int)U32(p, 0);
        if (count is < 1 or > 64) throw new InvalidDataException("The Spyro the Dragon model has an unknown animation count.");
        byte[] sounds = p.AsSpan(4, 16).ToArray();
        int md = (int)U32(p, 0x34);
        List<Spyro1Animation> animations = [];
        for (int a = 0; a < count; a++)
        {
            // An animation the reader can't take (a part of its own with other vertices, faces that change per frame)
            // is left out; the first one must read.
            try { animations.Add(Animation(p, md, (int)U32(p, 0x38 + 4 * a), keepBaseFaces)); }
            catch (InvalidDataException e) when (a > 0) { animations.Add(new([], [], 0, []) { Problem = e.Message }); }
        }
        (int, int, int)? capsule = null;
        uint col = U32(p, 0x14);
        if (col != 0 && (col & 0x80000000) != 0)
        {
            int at = (int)(col & 0x7FFFFFFF);
            if (at + 20 <= p.Length && p[at + 4] >= 1 && p[at + 5] is 2 or 3)
            {
                int r = U16(p, at + 6), lo = (short)U16(p, at + 8), hi = (short)U16(p, at + 10);
                capsule = (r, Math.Min(lo, hi), Math.Max(lo, hi));
            }
        }
        return new(animations, sounds, capsule, false);
    }

    private static Spyro1Animation Animation(byte[] p, int md, int h, bool keepBaseFaces)
    {
        {
            int frames = U16(p, h), colours = U16(p, h + 2), scale = p[h + 5], deltaShift = p[h + 6] + 1, vertices = p[h + 8];
            if (frames == 0 || vertices == 0) throw new InvalidDataException("A Spyro the Dragon animation has no frames or no vertices.");
            if (p[h + 4] != 0 || deltaShift > 10 || scale > 4) throw new InvalidDataException("A Spyro the Dragon animation uses a vertex coding the editor does not read.");
            var faces = Faces(p, md + (int)U32(p, h + 0x14), md + (int)U32(p, h + 0x18), colours, vertices);
            List<(int, int, int)[]> list = [];
            List<int> frameSounds = [];
            for (int f = 0; f < frames; f++)
            {
                uint w0 = U32(p, h + 0x24 + 8 * f), w1 = U32(p, h + 0x28 + 8 * f);
                if (!keepBaseFaces && (w1 & 0xFFFF) != 0) throw new InvalidDataException("its model changes its faces from frame to frame (a shield, a hat), which the editor does not convert yet.");
                list.Add(Frame(p, md + (int)(w0 & 0x1FFFFF), vertices, (int)(w1 >> 24), deltaShift, scale));
                int slot = (int)(w0 >> 24);
                frameSounds.Add(slot == 0xFF ? -1 : slot);
            }
            return new(list, frameSounds, p[h + 0xC], faces);
        }
    }

    private static (int X, int Y, int Z)[] Frame(byte[] p, int start, int count, int absolutes, int shift, int scale)
    {
        if (absolutes <= 0 || absolutes > count) throw new InvalidDataException("A Spyro the Dragon frame has no absolute vertices.");
        var result = new (int, int, int)[count];
        int abs = start, delta = start + absolutes * 4, x = 0, y = 0, z = 0, flag = 0, used = 0;
        for (int i = 0; i < count; i++)
        {
            int word;
            if (flag == 0)
            {
                if (used >= absolutes) throw new InvalidDataException("A Spyro the Dragon frame has more absolute vertices than it says.");
                word = unchecked((int)U32(p, abs)); abs += 4; used++;
                x = word >> 21; y = unchecked(word << 10) >> 21; z = unchecked(word << 20) >> 19;
            }
            else
            {
                word = unchecked((short)U16(p, delta)); delta += 2;
                x += (word >> 11) << shift; y -= (unchecked(word << 21) >> 27) << shift; z -= (unchecked(word << 26) >> 27) << shift;
            }
            flag = word & 1;
            result[i] = (x << scale, y << scale, z << scale);
        }
        if (used != absolutes) throw new InvalidDataException("A Spyro the Dragon frame has fewer absolute vertices than it says.");
        return result;
    }

    private static List<Spyro1Face> Faces(byte[] p, int table, int palette, int colours, int vertices)
    {
        int length = (int)U32(p, table), q = table + 4, end = q + length;
        if (length <= 0 || end > p.Length) throw new InvalidDataException("A Spyro the Dragon model's faces lie outside it.");
        (byte, byte, byte) Colour(int i)
        {
            if (i >= colours) throw new InvalidDataException("A Spyro the Dragon face names a colour the model does not have.");
            uint c = U32(p, palette + 4 * i);
            return ((byte)c, (byte)(c >> 8), (byte)(c >> 16));
        }
        List<Spyro1Face> faces = [];
        while (q < end)
        {
            uint w = U32(p, q), c = U32(p, q + 4);
            bool quad = (w & 0x80000000) != 0, textured = (w & 2) != 0, two = (w & 1) != 0;
            if (quad && (w & 4) != 0) throw new InvalidDataException("A Spyro the Dragon model uses a face command the editor does not convert.");
            List<int> v = [(int)(w >> 22 & 511), (int)(w >> 13 & 511), (int)(w >> 4 & 511)];
            List<int> ci = [(int)(c >> 19 & 511), (int)(c >> 10 & 511), (int)(c >> 1 & 511)];
            int at = q + 8;
            if (quad) { uint fourth = U32(p, at); v.Add((int)(fourth >> 2 & 511)); ci.Add((int)(fourth >> 11 & 511)); at += 4; }
            if (v.Any(i => i >= vertices)) throw new InvalidDataException("A Spyro the Dragon face names a vertex the model does not have.");
            byte[] tex = textured ? p.AsSpan(at, 12).ToArray() : new byte[12];
            if (textured) at += 12;
            int[] uvAt = [0, 4, 8, 10];
            var corners = v.Select((vi, k) =>
            {
                var (r, g, b) = Colour(ci[k]);
                return new Spyro1Corner(vi, r, g, b, tex[uvAt[k]], tex[uvAt[k] + 1]);
            }).ToArray();
            faces.Add(new(corners, two, textured, textured ? BinaryPrimitives.ReadUInt16LittleEndian(tex.AsSpan(6)) : 0, textured ? BinaryPrimitives.ReadUInt16LittleEndian(tex.AsSpan(2)) : 0) { Nearer = Math.Clamp((int)Math.Round((int)c >> 28 is var farther ? -farther / 2.0 : 0, MidpointRounding.AwayFromZero), -4, 3) });
            q = at;
        }
        if (q != end) throw new InvalidDataException("A Spyro the Dragon model's faces are not laid out as the game's.");
        return faces;
    }

    /// <summary>A still model (gems, the life statue, many props): one frame. Faces that carry lighting normals instead of
    /// colours (the gems' facets) get a grey the game would light; the converter colours them.</summary>
    private static Spyro1Model Still(byte[] p)
    {
        int vertices = unchecked((sbyte)p[0]), faceCount = p[1];
        if (vertices <= 0 || faceCount <= 0) throw new InvalidDataException("The Spyro the Dragon still model has no vertices or faces.");
        int vat = (int)U32(p, 4), cat = (int)U32(p, 8), fat = (int)U32(p, 12);
        if (vat <= 0 || cat <= vat || fat <= cat || fat + 8 * faceCount > p.Length || vat + 3 * vertices > cat)
            throw new InvalidDataException("The Spyro the Dragon still model is not laid out as the editor knows (it may carry normals before its vertices).");
        var frame = new (int, int, int)[vertices];
        for (int i = 0; i < vertices; i++)
            frame[i] = (unchecked((sbyte)p[vat + 3 * i]) * 2, unchecked((sbyte)p[vat + 3 * i + 1]) * 2, unchecked((sbyte)p[vat + 3 * i + 2]) * 2);
        int colours = (fat - cat) / 4;
        List<Spyro1Face> faces = [];
        for (int k = 0; k < faceCount; k++)
        {
            uint w = U32(p, fat + 8 * k), c = U32(p, fat + 8 * k + 4);
            int[] v = [(int)(w >> 23 & 127), (int)(w >> 16 & 127), (int)(w >> 9 & 127), (int)(w >> 2 & 127)];
            int[] ci = [(int)(c >> 23 & 127), (int)(c >> 16 & 127), (int)(c >> 9 & 127), (int)(c >> 2 & 127)];
            bool lit = (w & 3) != 0;
            if (v.Any(i => i >= vertices)) throw new InvalidDataException("A Spyro the Dragon still face names a vertex the model does not have.");
            bool triangle = v[2] == v[3];
            int n = triangle ? 3 : 4;
            var corners = Enumerable.Range(0, n).Select(j =>
            {
                (byte, byte, byte) col = (128, 128, 128);
                if (!lit && ci[j] < colours) { uint cw = U32(p, cat + 4 * ci[j]); col = ((byte)cw, (byte)(cw >> 8), (byte)(cw >> 16)); }
                return new Spyro1Corner(v[j], col.Item1, col.Item2, col.Item3, 0, 0);
            }).ToArray();
            faces.Add(new(corners, false, false, 0, 0));
        }
        byte[] sounds = new byte[16];
        sounds.AsSpan().Fill(0xFF);
        return new([new Spyro1Animation([frame], [-1], 0, faces)], sounds, null, true);
    }
}
