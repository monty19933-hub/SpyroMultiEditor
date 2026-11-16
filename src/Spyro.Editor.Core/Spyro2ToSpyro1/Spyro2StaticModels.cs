using System.Buffers.Binary;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.Core.Spyro2ToSpyro1;

/// <summary>A face of a Spyro 2 static model part: its corners (3 or 4, in perimeter order, counter-clockwise seen from the
/// side it shows, the convention of <see cref="YotdFace"/>), each corner's colour, its texture when it has one, and its
/// mode (the second word's low three bits): 0 and 1 take their corner colours from the part's colour list; 2 and 3 are lit
/// by the game from a normal kept in place of the colours (3 is the gems' glint), so they carry no colours of their own.</summary>
public sealed record Spyro2StaticFace(int[] Vertices, (byte R, byte G, byte B)[] Colours, YotdTexture? Texture, int Mode)
{
    /// <summary>The game lights the face from its normal (modes 2 and 3) rather than from corner colours.</summary>
    public bool Lit => Mode >= 2;
}

/// <summary>One part of a Spyro 2 static model: its vertices in the game's model axes (x forward, y right, z down) and
/// world units, and its faces.</summary>
public sealed record Spyro2StaticPart(IReadOnlyList<(int X, int Y, int Z)> Vertices, IReadOnlyList<Spyro2StaticFace> Faces);

/// <summary>Spyro 2: Ripto's Rage! static (unanimated) object models, as the game stores and draws them (USA).
/// <para>A static model's first word is minus its number of parts; +4 four sound-slot bytes; +8 the offset of a trailing
/// block (collision; 0 none); +0x10 where the face area starts; +0x14 one offset per part (every offset from the model's
/// start). The object's animation byte (+0x3C) picks the part the game draws (the gem draws part 0-4 by its value).</para>
/// <para>A part is a 16-byte header (byte 1 = its vertex count; +8 four halfwords into the face area: the near face list,
/// its colours, the far face list, its colours) and its vertices, one 32-bit word each, read by the game's static
/// renderer (0x80047518 on) as x = word &gt;&gt; 21, y = (word &lt;&lt; 10) &gt;&gt; 21, z = (word &lt;&lt; 20) &gt;&gt; 20 (all signed;
/// the last bit of x is y's sign and the last bit of y is z's, the packing Spyro the Dragon's animated vertices use), with
/// no scale: model units are world units.</para>
/// <para>A face list is a length word (bytes of faces in its low 16 bits), then per face a word of four 7-bit corner
/// indices (i0 bits 0-6, i1 7-13, i2 14-20, i3 21-27; i0 = i1 makes a triangle) and a word with the mode (bits 0-2), the
/// colour indices (c3 bits 3-9, c0 10-16, c1 17-23, c2 24-30) and bit 31 "textured", followed when textured by 12 texture
/// bytes (u0 v0 clut u1 v1 page flags u2 v2 u3 v3). Corners, colours and texture positions pair up as the animated
/// models' do (<see cref="YearOfTheDragonModels"/>): the game draws i3, i2, i1, i0 as a strip. Checked on the 29 levels'
/// 1,060 static face lists (every list ends exactly, every corner names a vertex of its part).</para></summary>
public static class Spyro2StaticModels
{
    private static int I32(ReadOnlySpan<byte> b, int at) => BinaryPrimitives.ReadInt32LittleEndian(b[at..]);
    private static uint U32(ReadOnlySpan<byte> b, int at) => BinaryPrimitives.ReadUInt32LittleEndian(b[at..]);
    private static int U16(ReadOnlySpan<byte> b, int at) => BinaryPrimitives.ReadUInt16LittleEndian(b[at..]);

    /// <summary>True for a static model (first word negative).</summary>
    public static bool IsStatic(ReadOnlySpan<byte> model) => model.Length >= 0x18 && I32(model, 0) < 0;

    /// <summary>The model's parts.</summary>
    public static IReadOnlyList<Spyro2StaticPart> Read(byte[] model)
    {
        if (!IsStatic(model)) throw new InvalidDataException("Not a Spyro 2 static model.");
        int parts = -I32(model, 0), area = I32(model, 0x10);
        if (parts is < 1 or > 64 || area <= 0 || area >= model.Length || 0x14 + 4 * parts > model.Length)
            throw new InvalidDataException("A Spyro 2 static model's header is not laid out as the game's.");
        List<Spyro2StaticPart> result = [];
        for (int k = 0; k < parts; k++)
        {
            int p = I32(model, 0x14 + 4 * k);
            if (p <= 0 || p + 16 > model.Length) throw new InvalidDataException("A static model's part lies outside it.");
            int count = model[p + 1];
            if (p + 16 + 4 * count > model.Length) throw new InvalidDataException("A static model's vertices run past its end.");
            var vertices = new (int, int, int)[count];
            for (int i = 0; i < count; i++)
            {
                int w = I32(model, p + 16 + 4 * i);
                vertices[i] = (w >> 21, (w << 10) >> 21, (w << 20) >> 20);
            }
            int list = area + U16(model, p + 8), colours = area + U16(model, p + 10);
            if (list + 4 > model.Length) throw new InvalidDataException("A static model's faces lie outside it.");
            int q = list + 4, end = q + (I32(model, list) & 0xFFFF);
            if (end > model.Length) throw new InvalidDataException("A static model's faces run past its end.");
            (byte, byte, byte) Colour(int i)
            {
                int at = colours + 4 * i;
                return at >= 0 && at + 3 <= model.Length ? (model[at], model[at + 1], model[at + 2]) : ((byte)128, (byte)128, (byte)128);
            }
            List<Spyro2StaticFace> faces = [];
            while (q < end)
            {
                if (q + 8 > end) throw new InvalidDataException("A static model's face list is cut short.");
                uint w0 = U32(model, q), w1 = U32(model, q + 4);
                bool textured = (w1 >> 31) != 0;
                if (textured && q + 20 > end) throw new InvalidDataException("A static model's face list is cut short.");
                int i0 = (int)(w0 & 127), i1 = (int)(w0 >> 7 & 127), i2 = (int)(w0 >> 14 & 127), i3 = (int)(w0 >> 21 & 127);
                int mode = (int)(w1 & 7);
                int c0 = (int)(w1 >> 10 & 127), c1 = (int)(w1 >> 17 & 127), c2 = (int)(w1 >> 24 & 127), c3 = (int)(w1 >> 3 & 127);
                YotdTexture? texture = null;
                (int U, int V)[] uv = [];
                if (textured)
                {
                    var b = model.AsSpan(q + 8, 12);
                    uv = [(b[0], b[1]), (b[4], b[5]), (b[8], b[9]), (b[10], b[11])];
                    int clut = b[2] | b[3] << 8;
                    texture = new(b[6], b[7], (clut & 0x3F) * 16, clut >> 6 & 0x1FF, uv);
                }
                q += textured ? 20 : 8;
                bool triangle = i0 == i1;
                if (new[] { i0, i1, i2, i3 }.Any(i => i >= count)) throw new InvalidDataException("A static model's face names a vertex its part does not have.");
                (int V, int C, int T)[] corners = [(i3, c2, 0), (i2, c1, 1), (i1, c0, 2), (i0, c3, 3)];
                var order = triangle ? new[] { corners[2], corners[1], corners[0] } : [corners[0], corners[1], corners[3], corners[2]];
                bool lit = mode >= 2;
                faces.Add(new([.. order.Select(c => c.V)],
                    lit ? [.. order.Select(_ => ((byte)128, (byte)128, (byte)128))] : [.. order.Select(c => Colour(c.C))],
                    texture == null ? null : texture with { Uv = [.. order.Select(c => uv[c.T])] }, mode));
            }
            result.Add(new(vertices, faces));
        }
        return result;
    }

    /// <summary>The model's four sound-slot bytes (the level's sound descriptor numbers, 0xFF none).</summary>
    public static byte[] SoundSlots(byte[] model) => model.AsSpan(4, 4).ToArray();
}
