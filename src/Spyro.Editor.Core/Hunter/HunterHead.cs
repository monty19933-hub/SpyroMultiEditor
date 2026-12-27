using System.Buffers.Binary;
using System.Numerics;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.Core.Hunter;

/// <summary>Hunter's head as the small still model that Spyro the Dragon's life counter turns beside its number (class 58 of the
/// models every level shares, Spyro's own head cast in gold): made from his model on the user's Year of the Dragon disc, in the
/// same bytes.
/// <para>The format has no pictures, only a colour a corner: his eyes, whites and irises, and the larger spots of his fur are cut
/// into the faces where his pictures show them. A model with one normal a corner is drawn as metal, one without (its corners right
/// behind the sixteen bytes of its header) in its colours: 0x800230F8.</para></summary>
public static class HunterHead
{
    /// <summary>The shared models' entry of the game's WAD, their class in it, and what their directory looks like: from its fourth
    /// word on, a model's place in the entry and its class.</summary>
    public const int SharedEntry = 8, Class = 58;
    private const int DirectoryAt = 0x0C, DirectoryEnd = 0x800;

    /// <summary>A unit of his model in the counter's, and the middle of his head there: as large as Spyro's.</summary>
    private const float Scale = 0.147f;
    private static readonly Vector3 Middle = new(-4, 0, -27);
    /// <summary>A spot is a few points wide on the screen: a little darker than in his picture, to be seen.</summary>
    private const float SpotDark = 0.8f;
    private const int MostCorners = 127, MostFaces = 255, Side = 32;

    /// <summary>The four corners of his model where the head meets the neck, going round.</summary>
    private static readonly int[] Neck = [91, 94, 93, 92];

    private readonly record struct Corner(Vector3 At, Vector3 Colour);

    /// <summary>The shared models with his head in place of Spyro's (the same length).</summary>
    public static byte[] Put(byte[] shared, HunterModel hunter)
    {
        var (at, size) = Find(shared);
        byte[] result = (byte[])shared.Clone();
        Build(hunter, shared.AsSpan(at, size)).CopyTo(result, at);
        return result;
    }

    /// <summary>Where the counter's head lies in the shared models, and its room.</summary>
    internal static (int At, int Size) Find(ReadOnlySpan<byte> shared)
    {
        List<int> places = [];
        int found = 0;
        for (int at = DirectoryAt; at + 8 <= DirectoryEnd; at += 8)
        {
            int place = BinaryPrimitives.ReadInt32LittleEndian(shared[at..]), kind = BinaryPrimitives.ReadInt32LittleEndian(shared[(at + 4)..]);
            if (place < DirectoryEnd || place >= shared.Length) break;
            places.Add(place);
            if (kind == Class) found = place;
        }
        if (found == 0 || places.Where(p => p > found).DefaultIfEmpty(0).Min() is not (> 0 and var end))
            throw new InvalidDataException("The shared models of Spyro the Dragon are not laid out as the USA game's: the life counter's head was not found.");
        return (found, end - found);
    }

    /// <summary>The model, as long as the one it replaces.</summary>
    internal static byte[] Build(HunterModel hunter, ReadOnlySpan<byte> own)
    {
        var faces = Cut(hunter);
        // Corners on the model's own grid; a face that shrinks to a line on it is none.
        List<(int X, int Y, int Z)> corners = [];
        List<int[]> shapes = [], paints = [];
        List<int> colours = [];
        int step = 4;
        for (; ; step += 2)
        {
            colours = [.. faces.SelectMany(f => f).Select(c => Paint(c.Colour, step)).Distinct()];
            if (Length(MostCorners, colours.Count, faces.Count) <= own.Length) break;
            if (step > 40) throw new InvalidDataException("Hunter's head does not fit the life counter's room.");
        }
        foreach (var face in faces)
        {
            List<int> shape = [], paint = [];
            foreach (var corner in face)
            {
                var p = ((int)Math.Round(corner.At.X), (int)Math.Round(corner.At.Y), (int)Math.Round(corner.At.Z));
                int k = corners.IndexOf(p);
                if (k < 0) { k = corners.Count; corners.Add(p); }
                if (shape.Contains(k)) continue;
                shape.Add(k);
                paint.Add(colours.IndexOf(Paint(corner.Colour, step)));
            }
            if (shape.Count < 3) continue;
            shapes.Add([.. shape]); paints.Add([.. paint]);
        }
        if (corners.Count > MostCorners || shapes.Count > MostFaces || colours.Count > MostCorners || Length(corners.Count, colours.Count, shapes.Count) > own.Length)
            throw new InvalidDataException("Hunter's head does not fit the life counter's room.");

        // A face is seen when its corners go round one way: his go all the same way, the counter's may want the other.
        Vector3 V(int k) => new(corners[k].X, corners[k].Y, corners[k].Z);
        Vector3 middle = new((float)corners.Average(c => c.X), (float)corners.Average(c => c.Y), (float)corners.Average(c => c.Z));
        bool turn = shapes.Sum(s => Math.Sign(Vector3.Dot(Vector3.Cross(V(s[1]) - V(s[0]), V(s[2]) - V(s[0])), (V(s[0]) + V(s[1]) + V(s[2])) / 3 - middle))) > 0;

        byte[] model = new byte[own.Length];
        int paintAt = 0x10 + (3 * corners.Count + 3 & ~3), faceAt = paintAt + 4 * colours.Count;
        model[0] = (byte)corners.Count; model[1] = (byte)shapes.Count; model[2] = own[2]; model[3] = own[3];
        BinaryPrimitives.WriteInt32LittleEndian(model.AsSpan(4), 0x10);
        BinaryPrimitives.WriteInt32LittleEndian(model.AsSpan(8), paintAt);
        BinaryPrimitives.WriteInt32LittleEndian(model.AsSpan(12), faceAt);
        for (int k = 0; k < corners.Count; k++) (model[0x10 + 3 * k], model[0x11 + 3 * k], model[0x12 + 3 * k]) = ((byte)(sbyte)corners[k].X, (byte)(sbyte)corners[k].Y, (byte)(sbyte)corners[k].Z);
        for (int k = 0; k < colours.Count; k++) BinaryPrimitives.WriteInt32LittleEndian(model.AsSpan(paintAt + 4 * k), colours[k]);
        for (int f = 0; f < shapes.Count; f++)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(model.AsSpan(faceAt + 8 * f), Pack(shapes[f]));
            BinaryPrimitives.WriteUInt32LittleEndian(model.AsSpan(faceAt + 8 * f + 4), Pack(paints[f]));
        }
        return model;

        // Four corners are drawn as the first three and the last three; a triangle says its third again.
        uint Pack(int[] around)
        {
            int[] o = around.Length == 4 ? [around[0], around[1], around[3], around[2]] : [around[0], around[1], around[2], around[2]];
            if (turn) o = around.Length == 4 ? [o[0], o[2], o[1], o[3]] : [o[0], o[2], o[1], o[1]];
            return (uint)(o[0] << 23 | o[1] << 16 | o[2] << 9 | o[3] << 2);
        }
    }

    private static int Length(int corners, int colours, int faces) => 0x10 + (3 * corners + 3 & ~3) + 4 * colours + 8 * faces;

    private static int Paint(Vector3 colour, int step)
    {
        int C(float c) => Math.Clamp((int)Math.Round(c / step) * step, 0, 255);
        return C(colour.X) | C(colour.Y) << 8 | C(colour.Z) << 16;
    }

    /// <summary>His head's faces with a colour at every corner (0 to 255), the corners in the counter's units, going round.</summary>
    private static List<Corner[]> Cut(HunterModel hunter)
    {
        var points = hunter.Frames(HunterModel.Clip.Standing)[0];
        var faces = HunterFace.Faces(hunter);
        var used = faces.SelectMany(f => f.Vertices).Distinct().Select(v => points[v]).ToArray();
        Vector3 low = new(used.Min(p => p.X), used.Min(p => p.Y), used.Min(p => p.Z)), high = new(used.Max(p => p.X), used.Max(p => p.Y), used.Max(p => p.Z));
        Vector3 At(int v) => (points[v] - (low + high) / 2) * Scale + Middle;

        // The fur's picture: the one most of his faces have.
        var fur = faces.Where(f => f.Texture != null).GroupBy(f => Picture(f.Texture!)).MaxBy(g => g.Count())!.Key;
        List<Corner[]> plain = [], spotted = [], eyes = [];
        // An eye lies just in front of a face of its size, its socket: the eye takes that face's place, so nothing can show through.
        var sockets = new Dictionary<YotdFace, YotdFace>();
        foreach (var eye in faces.Where(f => f.Texture != null && f.Vertices.All(HunterFace.OfEyes)))
            sockets[eye] = faces.Where(f => f.Texture == null && f.Vertices.Length == eye.Vertices.Length)
                .MinBy(f => eye.Vertices.Sum(v => f.Vertices.Min(w => Vector3.DistanceSquared(points[v], points[w]))))!;
        foreach (var face in faces)
        {
            if (sockets.ContainsValue(face)) continue;
            var texture = face.Texture;
            if (texture == null) { plain.Add([.. face.Vertices.Select((v, k) => new Corner(At(v), Rgb(face.Colours[k])))]); continue; }
            var picture = Picture(texture);
            int left = texture.Uv.Min(t => t.U), top = texture.Uv.Min(t => t.V);
            Vector2[] on = [.. texture.Uv.Select(t => new Vector2(t.U - left, t.V - top))];
            if (sockets.TryGetValue(face, out var socket))
            {
                // The socket's corners in the order of the eye's.
                int[] corners = [.. face.Vertices.Select(v => socket.Vertices.MinBy(w => Vector3.DistanceSquared(points[v], points[w])))];
                Vector3 skin = Rgb(socket.Colours[0]);
                eyes.AddRange(Eye([.. corners.Select(At)], on, skin, (u, v) => Texel(texture, left + u, top + v)));
                continue;
            }
            var whole = new Corner[on.Length];
            for (int k = 0; k < on.Length; k++) whole[k] = new(At(face.Vertices[k]), Rgb(face.Colours[k]) * Around(texture, left, top, on[k], picture == fur) / 128);
            if (picture == fur && Spot(whole, on, texture, left, top) is { } cut) spotted.AddRange(cut); else plain.Add(whole);
        }
        // Where his neck went on: the counter turns him all the way round, so the hole is closed.
        Vector3 under = faces.Where(f => f.Texture == null).SelectMany(f => f.Vertices.Zip(f.Colours)).Where(c => Neck.Contains(c.First)).Select(c => Rgb(c.Second)).Aggregate((Sum: Vector3.Zero, Count: 0), (a, c) => (a.Sum + c, a.Count + 1)) is { Count: > 0 } mean ? mean.Sum / mean.Count : new(190, 108, 52);
        plain.Add([.. Neck.Select(v => new Corner(At(v), under))]);
        return [.. plain, .. spotted, .. eyes];

        Vector3 Texel(YotdTexture t, int u, int v)
        {
            int c = Spyro2ModelPictures.Texel(hunter.Vram, t, u, v);
            return c == 0 ? new(-1) : new Vector3(c & 31, c >> 5 & 31, c >> 10 & 31) * 255 / 31;
        }

        // The picture's colour near a corner; of the fur its light part, the spots are cut in.
        Vector3 Around(YotdTexture t, int left, int top, Vector2 corner, bool light)
        {
            Vector3 sum = default; int count = 0;
            int reach = light ? Side : 4;
            for (int v = Math.Max(0, (int)corner.Y - reach); v < Side && v <= corner.Y + reach; v++)
                for (int u = Math.Max(0, (int)corner.X - reach); u < Side && u <= corner.X + reach; u++)
                    if (Texel(t, left + u, top + v) is { X: >= 0 } c && (!light || !Dark(c))) { sum += c; count++; }
            return count == 0 ? new(128) : sum / count;
        }

        // A face of his fur with its picture's largest spot on it as a face of its own, and the fur round it.
        List<Corner[]>? Spot(Corner[] whole, Vector2[] on, YotdTexture t, int left, int top)
        {
            // Not on the back of his head, which the counter hardly shows.
            if (whole.All(c => c.At.X < Middle.X - 30)) return null;
            Vector2 centre = on.Aggregate(Vector2.Zero, (a, b) => a + b) / on.Length;
            foreach (var (middle, reach, size) in Spots(t, left, top))
            {
                if (size < 20) break;
                Vector2[] inner = on.Length == 4 ? [.. on.Select(p => middle + new Vector2(Math.Sign(p.X - centre.X) * reach.X, Math.Sign(p.Y - centre.Y) * reach.Y) * 1.05f)]
                    : [.. on.Select(p => middle + (p - centre) * 0.42f)];
                if (inner.Any(p => p.X < 1 || p.Y < 1 || p.X > Side - 2 || p.Y > Side - 2 || On(whole, on, p) == null)) continue;
                Corner[] light = [.. inner.Select(p => On(whole, on, p)!.Value)];
                Vector3 dark = Texel(t, left + (int)middle.X, top + (int)middle.Y), bright = Around(t, left, top, centre, true);
                List<Corner[]> cut = [[.. light.Select(c => new Corner(c.At, c.Colour * dark / bright * SpotDark))]];
                for (int k = 0; k < on.Length; k++) { int n = (k + 1) % on.Length; cut.Add([whole[k], whole[n], light[n], light[k]]); }
                return cut;
            }
            return null;
        }

        // The dark islands of the fur's picture: middle, half their width and height, texels; the largest first.
        List<(Vector2 Middle, Vector2 Reach, int Size)> Spots(YotdTexture t, int left, int top)
        {
            bool[] seen = new bool[Side * Side];
            List<(Vector2, Vector2, int Size)> found = [];
            for (int start = 0; start < seen.Length; start++)
            {
                if (seen[start] || !Dark(Texel(t, left + start % Side, top + start / Side))) continue;
                Stack<int> open = new([start]); seen[start] = true;
                int x0 = Side, x1 = 0, y0 = Side, y1 = 0, size = 0;
                while (open.TryPop(out int p))
                {
                    int x = p % Side, y = p / Side;
                    (x0, x1, y0, y1, size) = (Math.Min(x0, x), Math.Max(x1, x), Math.Min(y0, y), Math.Max(y1, y), size + 1);
                    foreach (var (nx, ny) in new[] { (x - 1, y), (x + 1, y), (x, y - 1), (x, y + 1) })
                        if (nx >= 0 && ny >= 0 && nx < Side && ny < Side && !seen[ny * Side + nx] && Dark(Texel(t, left + nx, top + ny))) { seen[ny * Side + nx] = true; open.Push(ny * Side + nx); }
                }
                found.Add((new((x0 + x1) / 2f, (y0 + y1) / 2f), new((x1 - x0 + 1) / 2f, (y1 - y0 + 1) / 2f), size));
            }
            return [.. found.OrderByDescending(s => s.Size)];
        }
    }

    /// <summary>One of the fur's spots, against its light grey (the faces' own colours make it orange).</summary>
    private static bool Dark(Vector3 texel) => texel.X >= 0 && texel.X + texel.Y + texel.Z < 3 * 112;

    /// <summary>An eye's outline on its picture and the two points where its iris ends towards the white, in its thirty-two texels.</summary>
    private static readonly Vector2[] Outline = [new(0, 7), new(9, 0), new(22, 0), new(31, 9), new(31, 21), new(22, 31), new(9, 31), new(0, 26), new(18, 11), new(18, 23)];

    /// <summary>An eye: the iris, the white in three pieces, and the skin in the four corners.</summary>
    private static List<Corner[]> Eye(Vector3[] corners, Vector2[] on, Vector3 skin, Func<int, int, Vector3> texel)
    {
        Corner[] whole = [.. corners.Select(c => new Corner(c, skin))];
        Vector3 white = texel(26, 15), iris = texel(3, 11);
        Vector3 At(Vector2 p) => (On(whole, on, new(Math.Clamp(p.X, 0, Side - 1), Math.Clamp(p.Y, 0, Side - 1))) ?? whole.MinBy(c => Vector2.Distance(on[Array.IndexOf(whole, c)], p))).At;
        // The picture lies mirrored on one of the two: its pieces go round the other way there.
        bool mirrored = Enumerable.Range(0, on.Length).Sum(k => on[k].X * on[(k + 1) % on.Length].Y - on[(k + 1) % on.Length].X * on[k].Y) < 0;
        Corner[] Piece(Vector3 colour, params int[] around) => [.. around.Select(k => new Corner(At(Outline[k]), colour))];
        Corner Rim(float x, float y) => new(At(new(x, y)), skin);
        const int End = Side - 1;
        List<Corner[]> pieces =
        [
            [Rim(0, 0), .. Piece(skin, 1, 0)], [Rim(End, 0), .. Piece(skin, 3, 2)], [Rim(End, End), .. Piece(skin, 5, 4)], [Rim(0, End), .. Piece(skin, 7, 6)],
            Piece(white, 0, 1, 2, 8), Piece(white, 8, 2, 3, 4), Piece(white, 8, 4, 5, 9), Piece(white, 9, 5, 6, 7), Piece(iris, 0, 8, 9, 7),
        ];
        return mirrored ? [.. pieces.Select(p => p.Reverse().ToArray())] : pieces;
    }

    /// <summary>What lies at a place of a face's picture: between the corners of the half it is in; none outside the face.</summary>
    private static Corner? On(Corner[] face, Vector2[] on, Vector2 p)
    {
        for (int k = 2; k < face.Length; k++)
        {
            Vector2 a = on[0], b = on[k - 1], c = on[k];
            float area = (b.X - a.X) * (c.Y - a.Y) - (c.X - a.X) * (b.Y - a.Y);
            if (area == 0) continue;
            float v = ((p.X - a.X) * (c.Y - a.Y) - (c.X - a.X) * (p.Y - a.Y)) / area, w = ((b.X - a.X) * (p.Y - a.Y) - (p.X - a.X) * (b.Y - a.Y)) / area, u = 1 - v - w;
            if (u < -0.001f || v < -0.001f || w < -0.001f) continue;
            return new(face[0].At * u + face[k - 1].At * v + face[k].At * w, face[0].Colour * u + face[k - 1].Colour * v + face[k].Colour * w);
        }
        return null;
    }

    private static (int, int, int, int, int) Picture(YotdTexture t) => (t.Page, t.ClutX, t.ClutY, t.Uv.Min(q => q.U) / Side, t.Uv.Min(q => q.V) / Side);
    private static Vector3 Rgb((byte R, byte G, byte B) c) => new(c.R, c.G, c.B);
}
