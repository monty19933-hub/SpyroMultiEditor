using System.Buffers.Binary;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>Packs compatible triangles into the retail renderer's four-corner commands.</summary>
internal static class Spyro2QuadPacking
{
    private const int PlainBytes = 8, TexturedBytes = 20;
    private static readonly int[] TriangleUvOffsets = [16, 12, 8];
    private static readonly int[] QuadUvOffsets = [8, 12, 16, 18];

    internal static byte[] Pack(byte[] commands, IReadOnlyList<Spyro2ModelAnimation> animations)
    {
        List<(int Start, int Size)> faces = [];
        for (int start = 0; start < commands.Length;)
        {
            int size = Word(commands, start + 4) >> 31 == 0 ? PlainBytes : TexturedBytes;
            faces.Add((start, size));
            start += size;
        }

        var used = new bool[faces.Count];
        using var result = new MemoryStream(commands.Length);
        Span<byte> quad = stackalloc byte[TexturedBytes];
        for (int i = 0; i < faces.Count; i++)
        {
            if (used[i]) continue;
            var (start, size) = faces[i];
            for (int j = i + 1; j < faces.Count; j++)
            {
                if (used[j] || faces[j].Size != size
                    || !TryJoin(commands, start, faces[j].Start, size, animations, quad)) continue;
                result.Write(quad[..size]);
                used[i] = used[j] = true;
                break;
            }
            if (!used[i]) result.Write(commands.AsSpan(start, size));
        }
        return result.ToArray();
    }

    private static bool TryJoin(byte[] commands, int first, int second, int size,
        IReadOnlyList<Spyro2ModelAnimation> animations, Span<byte> quad)
    {
        uint firstColours = Word(commands, first + 4), secondColours = Word(commands, second + 4);
        // Triangles with special rendering flags keep their own commands.
        if (((firstColours | secondColours) & 0x3FF) != 0
            || commands[first] != commands[first + 1] || commands[second] != commands[second + 1]) return false;
        bool textured = size == TexturedBytes;
        if (textured && ((commands[first + 15] & 0x80) != 0
            || Half(commands, first + 10) != Half(commands, second + 10)
            || Half(commands, first + 14) != Half(commands, second + 14))) return false;

        var a = commands.AsSpan(first + 1, 3);
        var b = commands.AsSpan(second + 1, 3);
        int tip = 0;
        while (tip < 3 && b.Contains(a[tip])) tip++;
        if (tip == 3) return false;
        int left = (tip + 1) % 3, right = (tip + 2) % 3;
        int sharedRight = b.IndexOf(a[right]);
        if (sharedRight < 0) return false;
        int sharedLeft = (sharedRight + 1) % 3, farTip = (sharedRight + 2) % 3;
        if (b[sharedLeft] != a[left] || a.Contains(b[farTip])
            || Colour(firstColours, left) != Colour(secondColours, sharedLeft)
            || Colour(firstColours, right) != Colour(secondColours, sharedRight)) return false;
        if (textured && (Half(commands, first + TriangleUvOffsets[left]) != Half(commands, second + TriangleUvOffsets[sharedLeft])
            || Half(commands, first + TriangleUvOffsets[right]) != Half(commands, second + TriangleUvOffsets[sharedRight]))) return false;

        int v0 = a[tip], v1 = a[left], v2 = a[right], v3 = b[farTip];
        // The renderer's quad draws the same two triangles along the same diagonal. The two
        // faces must still point in the same direction at every animated pose.
        foreach (var animation in animations)
            foreach (var pose in animation.Frames)
            {
                var u = Normal(pose[v0], pose[v1], pose[v2]);
                var v = Normal(pose[v3], pose[v2], pose[v1]);
                if ((u != default || v != default) && u.X * v.X + u.Y * v.Y + u.Z * v.Z <= 0) return false;
            }

        quad[0] = (byte)v3;
        quad[1] = (byte)v2;
        quad[2] = (byte)v1;
        quad[3] = (byte)v0;
        uint colours = Colour(firstColours, tip) << 24 | Colour(firstColours, left) << 17
            | Colour(firstColours, right) << 10 | Colour(secondColours, farTip) << 3;
        BinaryPrimitives.WriteUInt32LittleEndian(quad[4..], colours | (firstColours & 0x80000000));
        if (textured)
        {
            commands.AsSpan(first + 8, 12).CopyTo(quad[8..]);
            BinaryPrimitives.WriteUInt16LittleEndian(quad[QuadUvOffsets[0]..], Half(commands, first + TriangleUvOffsets[tip]));
            BinaryPrimitives.WriteUInt16LittleEndian(quad[QuadUvOffsets[1]..], Half(commands, first + TriangleUvOffsets[left]));
            BinaryPrimitives.WriteUInt16LittleEndian(quad[QuadUvOffsets[2]..], Half(commands, first + TriangleUvOffsets[right]));
            BinaryPrimitives.WriteUInt16LittleEndian(quad[QuadUvOffsets[3]..], Half(commands, second + TriangleUvOffsets[farTip]));
        }
        return true;
    }

    private static uint Colour(uint word, int corner) => word >> (10 + 7 * corner) & 127;
    private static uint Word(byte[] bytes, int offset) => BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset));
    private static ushort Half(byte[] bytes, int offset) => BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(offset));

    private static (long X, long Y, long Z) Normal((int X, int Y, int Z) a, (int X, int Y, int Z) b, (int X, int Y, int Z) c)
    {
        long x = b.X - a.X, y = b.Y - a.Y, z = b.Z - a.Z;
        long u = c.X - a.X, v = c.Y - a.Y, w = c.Z - a.Z;
        return (y * w - z * v, z * u - x * w, x * v - y * u);
    }
}
