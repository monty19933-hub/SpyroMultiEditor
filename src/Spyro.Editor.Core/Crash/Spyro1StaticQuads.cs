using System.Buffers.Binary;

namespace Spyro.Editor.Core.Crash;

/// <summary>Stores compatible, adjacent triangles of a still model as the renderer's four-corner commands. The renderer shows a
/// four-corner face from the other side than a triangle with the same first three corners: in the game's own models triangles
/// run one way round and four-corner faces the other. A joined face is therefore stored the other way round than its triangles.</summary>
internal static class Spyro1StaticQuads
{
    private const int Plain = 8, Textured = 20;

    internal static byte[] Pack(ReadOnlySpan<byte> triangles, (int X, int Y, int Z)[] vertices)
    {
        using var packed = new MemoryStream(triangles.Length);
        Span<byte> quad = stackalloc byte[24];
        while (!triangles.IsEmpty)
        {
            int size = FaceSize(triangles);
            var first = triangles[..size];
            triangles = triangles[size..];
            if (!triangles.IsEmpty && FaceSize(triangles) == size &&
                TryJoin(first, triangles[..size], vertices, quad))
            {
                packed.Write(quad[..(size + 4)]);
                triangles = triangles[size..];
            }
            else packed.Write(first);
        }
        return packed.ToArray();
    }

    private static int FaceSize(ReadOnlySpan<byte> face) => (U32(face) & 2) != 0 ? Textured : Plain;
    private static uint U32(ReadOnlySpan<byte> bytes) => BinaryPrimitives.ReadUInt32LittleEndian(bytes);
    private static ushort U16(ReadOnlySpan<byte> bytes) => BinaryPrimitives.ReadUInt16LittleEndian(bytes);

    private readonly record struct Corner(int Vertex, uint Colour, ushort Uv);

    private static Corner At(ReadOnlySpan<byte> face, uint positions, uint colours, int corner)
    {
        ushort uv = face.Length == Plain ? (ushort)0 : U16(face[(8 + 4 * corner)..]);
        return new((int)(positions >> (22 - 9 * corner) & 511), colours >> (19 - 9 * corner) & 511, uv);
    }

    private static bool TryJoin(ReadOnlySpan<byte> first, ReadOnlySpan<byte> second,
        (int X, int Y, int Z)[] positions, Span<byte> quad)
    {
        uint a = U32(first), b = U32(second), ca = U32(first[4..]), cb = U32(second[4..]);
        if ((a & 15) != (b & 15) || ((ca | cb) & 1) != 0) return false;
        bool textured = first.Length == Textured;
        if (textured && (U16(first[10..]) != U16(second[10..]) || U16(first[14..]) != U16(second[14..])))
            return false;

        for (int tip = 0; tip < 3; tip++)
        {
            var origin = At(first, a, ca, tip);
            var left = At(first, a, ca, (tip + 1) % 3);
            var right = At(first, a, ca, (tip + 2) % 3);
            for (int match = 0; match < 3; match++)
            {
                if (At(second, b, cb, match) != right || At(second, b, cb, (match + 1) % 3) != left)
                    continue;
                var end = At(second, b, cb, (match + 2) % 3);
                if (origin.Vertex == end.Vertex ||
                    !SameFacing(positions[origin.Vertex], positions[left.Vertex], positions[right.Vertex], positions[end.Vertex]))
                    return false;

                // The GPU splits this strip along left–right either way. Turned round (right before left), or the face would
                // show from behind; each corner keeps its shading.
                BinaryPrimitives.WriteUInt32LittleEndian(quad,
                    0x80000000u | (uint)(origin.Vertex << 22 | right.Vertex << 13 | left.Vertex << 4) | (a & 3));
                BinaryPrimitives.WriteUInt32LittleEndian(quad[4..], origin.Colour << 19 | right.Colour << 10 | left.Colour << 1);
                BinaryPrimitives.WriteUInt32LittleEndian(quad[8..], end.Colour << 11 | (uint)(end.Vertex << 2));
                if (textured)
                {
                    first[8..].CopyTo(quad[12..]);
                    BinaryPrimitives.WriteUInt16LittleEndian(quad[12..], origin.Uv);
                    BinaryPrimitives.WriteUInt16LittleEndian(quad[16..], right.Uv);
                    BinaryPrimitives.WriteUInt16LittleEndian(quad[20..], left.Uv);
                    BinaryPrimitives.WriteUInt16LittleEndian(quad[22..], end.Uv);
                }
                return true;
            }
        }
        return false;
    }

    private static bool SameFacing((int X, int Y, int Z) a, (int X, int Y, int Z) b, (int X, int Y, int Z) c,
        (int X, int Y, int Z) d)
    {
        // Stay away from creases, where changing the culling test from two faces to one could hide a side.
        var u = Normal(a, b, c);
        var v = Normal(d, c, b);
        double dot = u.X * v.X + u.Y * v.Y + u.Z * v.Z;
        return dot > 0 && dot >= .98 * Math.Sqrt(NormSquared(u) * NormSquared(v));
    }

    private static double NormSquared((double X, double Y, double Z) n) => n.X * n.X + n.Y * n.Y + n.Z * n.Z;

    private static (double X, double Y, double Z) Normal((int X, int Y, int Z) a,
        (int X, int Y, int Z) b, (int X, int Y, int Z) c)
    {
        int x = b.X - a.X, y = b.Y - a.Y, z = b.Z - a.Z;
        int u = c.X - a.X, v = c.Y - a.Y, w = c.Z - a.Z;
        return (y * w - z * v, z * u - x * w, x * v - y * u);
    }
}
