using System.Buffers.Binary;

namespace Spyro.Editor.Core.Objectives;

/// <summary>The spinning orb and egg for the pickup display and the inventory's extra column. The native
/// renderer takes packed per-corner colours for the orb and uses normals for the gold egg.</summary>
public static class ObjectiveOrbHud
{
    /// <summary>A face: corners in perimeter order, a normal per corner, and the side it shows.</summary>
    public sealed record Face(int[] Corners, (double X, double Y, double Z)[] Normals, (double X, double Y, double Z) Outward);
    public sealed record Shape(List<(double X, double Y, double Z)> Vertices, List<Face> Faces);

    /// <summary>The orb with its pointers made absolute for <paramref name="address"/> (signed bytes, -z up: 0 to -64).</summary>
    public static byte[] Model(uint address) => Write(address, OrbShape(), OrbColour);

    /// <summary>The egg, the same way.</summary>
    public static byte[] EggModel(uint address) => Write(address, EggShape());

    public static byte[] Write(uint address, Shape shape) => Write(address, shape, null);

    private static byte[] Write(uint address, Shape shape, Func<Face, int, uint>? colourOf)
    {
        var (verts, faces) = (shape.Vertices, shape.Faces);
        var normals = new List<(int, int, int)>();
        var colours = new List<uint>();
        int CornerIndex(Face face, int corner)
        {
            if (colourOf != null) return Index(colours, colourOf(face, corner));
            var n = face.Normals[corner];
            double l = Math.Sqrt(n.X * n.X + n.Y * n.Y + n.Z * n.Z);
            var q = l == 0 ? (0, 0, -127) : ((int)Math.Round(n.X / l * 127), (int)Math.Round(n.Y / l * 127), (int)Math.Round(n.Z / l * 127));
            return Index(normals, q);
        }
        static int Index<T>(List<T> palette, T value)
        {
            int at = palette.IndexOf(value);
            if (at >= 0) return at;
            palette.Add(value);
            return palette.Count - 1;
        }
        var hud = new List<(int[] Vertices, int[] Shading)>();
        foreach (var face in faces)
        {
            // The inventory's models are drawn when cross(b - a, c - a) points into the model: wind each face so.
            var (a, b, c) = (verts[face.Corners[0]], verts[face.Corners[1]], verts[face.Corners[2]]);
            var cross = Cross(Sub(b, a), Sub(c, a));
            bool flip = Dot(cross, face.Outward) > 0;
            int[] order = flip ? [.. face.Corners.Reverse()] : face.Corners;
            int[] n = [.. Enumerable.Range(0, order.Length).Select(corner => CornerIndex(face, flip ? order.Length - 1 - corner : corner))];
            // A quad is drawn as the strip (0,1,2),(1,2,3): perimeter p0 p1 p2 p3 is stored p0 p1 p3 p2.
            hud.Add(order.Length == 4 ? ([order[0], order[1], order[3], order[2]], [n[0], n[1], n[3], n[2]]) : (order, n));
        }
        int count = Math.Max(verts.Count, normals.Count);
        if (count > 127 || colours.Count > 128 || hud.Count > 255)
            throw new InvalidDataException("The model does not fit the inventory's model format.");
        static int Align(int n) => (n + 3) & ~3;
        const int headerBytes = 0x10;
        // The renderer uses +8 directly as its face colour table when the positions begin at +0x10.
        int positions = colourOf == null ? Align(headerBytes + 3 * count) : headerBytes;
        int colourTable = Align(positions + 3 * count);
        if (colourOf == null) colours.Add(0x007F7F7F);
        int faceTable = colourTable + 4 * colours.Count;
        byte[] r = new byte[faceTable + 8 * hud.Count];
        var stored = verts.Select(v => ((int)Math.Round(v.X), (int)Math.Round(v.Y), (int)Math.Round(v.Z))).ToList();
        r[0] = (byte)count; r[1] = (byte)hud.Count; r[2] = (byte)Math.Min(127, stored.Max(v => Math.Max(Math.Abs(v.Item1), Math.Max(Math.Abs(v.Item2), Math.Abs(v.Item3))))); r[3] = 0xFF;
        BinaryPrimitives.WriteUInt32LittleEndian(r.AsSpan(4), address + (uint)positions);
        BinaryPrimitives.WriteUInt32LittleEndian(r.AsSpan(8), address + (uint)colourTable);
        BinaryPrimitives.WriteUInt32LittleEndian(r.AsSpan(12), address + (uint)faceTable);
        for (int i = 0; i < count; i++)
        {
            if (colourOf == null)
            {
                var n = i < normals.Count ? normals[i] : (0, 0, -127);
                r[headerBytes + 3 * i] = (byte)(sbyte)n.Item1;
                r[headerBytes + 3 * i + 1] = (byte)(sbyte)n.Item2;
                r[headerBytes + 3 * i + 2] = (byte)(sbyte)n.Item3;
            }
            var p = i < stored.Count ? stored[i] : stored[0];
            r[positions + 3 * i] = (byte)(sbyte)p.Item1; r[positions + 3 * i + 1] = (byte)(sbyte)p.Item2; r[positions + 3 * i + 2] = (byte)(sbyte)p.Item3;
        }
        for (int i = 0; i < colours.Count; i++)
            BinaryPrimitives.WriteUInt32LittleEndian(r.AsSpan(colourTable + 4 * i), colours[i]);
        static uint Pack(int[] i) => (uint)(i[0] << 23 | i[1] << 16 | i[2] << 9 | (i.Length == 4 ? i[3] : i[2]) << 2);
        for (int f = 0; f < hud.Count; f++)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(r.AsSpan(faceTable + 8 * f), Pack(hud[f].Vertices));
            BinaryPrimitives.WriteUInt32LittleEndian(r.AsSpan(faceTable + 8 * f + 4), Pack(hud[f].Shading));
        }
        return r;
    }

    private static readonly (double X, double Y, double Z) Middle = (0, 0, -32);
    /// <summary>Spyro 2's HUD orb: its gold cage hugs the ball (cage 49 x 32 pixels round a ball 40 x 27), so the rings
    /// run just outside the ball. Spyro the Dragon's HUD draws a round model about 0.6 as high as wide (measured in the
    /// emulator), so the orb is stretched up <see cref="Upright"/> times to come out as Spyro 2's does.</summary>
    public const double BallRadius = 16, BandOuter = 19, BandInner = 16.0, Upright = 1.12, BandHalfHigh = 2.25;
    public const int BallSides = 8, BandSegments = 6, EggSides = 5;
    private const int BallVertices = 2 * BallSides + 2;

    private static uint OrbColour(Face face, int corner)
    {
        int vertex = face.Corners[corner];
        if (vertex < BallVertices)
        {
            // Spyro 2's ball on screen: deep green in its shadow (0, 48, 8) to (48, 136, 56), its highlight a grey-green
            // (96, 136, 112). The light comes from above (-z), so the shading stays put while the orb turns.
            ReadOnlySpan<uint> greens =
                [0x0A3002, 0x104606, 0x1A5C0E, 0x247018, 0x328226, 0x429438, 0x62A45A, 0x8AB478];
            var normal = face.Normals[corner];
            double light = Math.Clamp(0.53 - 0.50 * normal.Z / Math.Sqrt(Dot(normal, normal)), 0, 1);
            return greens[Math.Min(greens.Length - 1, (int)Math.Round(light * (greens.Length - 1)))];
        }
        // Spyro 2's gold (about 236, 184, 40), darker on the cage's inner edge and on the sides turned away.
        ReadOnlySpan<uint> golds = [0x106096, 0x1C91CD, 0x28B8EC, 0x5ADAFF];
        int edge = ((vertex - BallVertices) & 1) == 0 ? 1 : 0;
        int facing = face.Outward.Y < 0 || face.Outward.Z < 0 ? 2 : 0;
        return golds[edge + facing];
    }

    /// <summary>A ball (a pole, two rings of <see cref="BallSides"/>, a pole; smooth) inside two bands of
    /// <see cref="BandSegments"/> drawn from both sides: a flat ring standing (x-z) and a strip round the middle, upright
    /// as Spyro 2's cage band is, so it shows as a gold band across the ball even seen from the side.</summary>
    public static Shape OrbShape()
    {
        List<(double X, double Y, double Z)> v = [];
        List<Face> f = [];
        var c = Middle;
        Ellipsoid(v, f, c, BallRadius, BallRadius * Upright, BallSides, [Math.PI * 0.36, Math.PI * 0.64]);
        foreach (int band in new[] { 0, 1 })
        {
            int first = v.Count;
            // The middle band's two edges: its top (where the standing ring has its outer edge) and its bottom.
            double middle = (BandOuter + BandInner) / 2;
            (double, double, double) Point(double angle, double radius) => band == 0
                ? (c.X + radius * Math.Cos(angle), c.Y, c.Z + Upright * radius * Math.Sin(angle))
                : (c.X + middle * Math.Cos(angle), c.Y + middle * Math.Sin(angle),
                    c.Z + Upright * (radius == BandOuter ? -BandHalfHigh : BandHalfHigh));
            for (int s = 0; s < BandSegments; s++)
            {
                double angle = 2 * Math.PI * s / BandSegments;
                v.Add(Point(angle, BandOuter)); v.Add(Point(angle, BandInner));
            }
            for (int s = 0; s < BandSegments; s++)
            {
                int a = first + 2 * s, b = first + 2 * ((s + 1) % BandSegments);
                int[] corners = [a, b, b + 1, a + 1];
                double across = 2 * Math.PI * (s + 0.5) / BandSegments;
                (double, double, double) axis = band == 0 ? (0, 1, 0) : (Math.Cos(across), Math.Sin(across), 0);
                f.Add(new(corners, [axis, axis, axis, axis], axis));
                var back = Scale(axis, -1);
                f.Add(new(corners, [back, back, back, back], back));
            }
        }
        return new(v, f);
    }

    /// <summary>An egg: 44 across, 62 tall, standing on 0 (rings of <see cref="EggSides"/>, smooth).</summary>
    public static Shape EggShape()
    {
        List<(double X, double Y, double Z)> v = [];
        List<Face> f = [];
        Ellipsoid(v, f, (0, 0, -31), 22, 31, EggSides, [Math.PI * 0.28, Math.PI * 0.55, Math.PI * 0.8]);
        return new(v, f);
    }

    /// <summary>A pole, rings at the polar angles given (from the top), a pole; quads between rings, triangles at the
    /// poles; normals of the ellipsoid (radius <paramref name="r"/> across, <paramref name="h"/> up).</summary>
    private static void Ellipsoid(List<(double X, double Y, double Z)> v, List<Face> f, (double X, double Y, double Z) c, double r, double h, int sides, double[] polar)
    {
        (double, double, double) N((double X, double Y, double Z) p) => ((p.X - c.X) / (r * r), (p.Y - c.Y) / (r * r), (p.Z - c.Z) / (h * h));
        int top = v.Count; v.Add((c.X, c.Y, c.Z - h));
        int[] rings = new int[polar.Length];
        for (int ring = 0; ring < polar.Length; ring++)
        {
            rings[ring] = v.Count;
            for (int k = 0; k < sides; k++)
            {
                double az = 2 * Math.PI * k / sides;
                v.Add((c.X + r * Math.Sin(polar[ring]) * Math.Cos(az), c.Y + r * Math.Sin(polar[ring]) * Math.Sin(az), c.Z - h * Math.Cos(polar[ring])));
            }
        }
        int bottom = v.Count; v.Add((c.X, c.Y, c.Z + h));
        Face Make(params int[] corners)
        {
            var mid = (corners.Average(i => v[i].X), corners.Average(i => v[i].Y), corners.Average(i => v[i].Z));
            return new(corners, [.. corners.Select(i => N(v[i]))], Sub(mid, c));
        }
        for (int k = 0; k < sides; k++)
        {
            int k1 = (k + 1) % sides;
            f.Add(Make(top, rings[0] + k, rings[0] + k1));
            for (int ring = 0; ring + 1 < polar.Length; ring++)
                f.Add(Make(rings[ring] + k, rings[ring + 1] + k, rings[ring + 1] + k1, rings[ring] + k1));
            f.Add(Make(bottom, rings[^1] + k1, rings[^1] + k));
        }
    }

    private static (double X, double Y, double Z) Sub((double X, double Y, double Z) a, (double X, double Y, double Z) b) => (a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    private static (double X, double Y, double Z) Scale((double X, double Y, double Z) a, double k) => (a.X * k, a.Y * k, a.Z * k);
    private static (double X, double Y, double Z) Cross((double X, double Y, double Z) a, (double X, double Y, double Z) b) =>
        (a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
    private static double Dot((double X, double Y, double Z) a, (double X, double Y, double Z) b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
}
