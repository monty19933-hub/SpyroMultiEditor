using System.Buffers.Binary;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.Core.Objectives;

/// <summary>The rising light and horizontal cut through the hatchling during the Sunny Villa departure.</summary>
internal static class EggHatchDeparture
{
    // Sunny Villa enables the plane just after the reaction starts. It rises from the actor's feet by 64 units
    // per update. The exported hatchling is scaled to 80%, so the plane rises by about 51 units here.
    internal static int StartsAt => EggHatchAppearance.DepartureAt - 1;
    internal static int ClipAt => StartsAt + 2;
    internal const int Rise = 51, FrameShift = 1, FrameTicks = 1 << FrameShift;
    internal static int FrameCount => (DetailedFrameCount + FrameTicks - 1) / FrameTicks + 1;
    internal static int DetailedFrameCount => EggHatchAppearance.VisibleTicks - StartsAt;
    internal static int Spyro2FrameShift => EggHatchAppearance.EveryReactionUpdate ? 0 : FrameShift;
    internal static int Spyro2FrameTicks => 1 << Spyro2FrameShift;
    internal static int Spyro2FrameCount => EggHatchAppearance.EveryReactionUpdate ? DetailedFrameCount + 1 : FrameCount;
    internal const byte DetailedSpeed = 64;

    private readonly record struct CutCorner((int X, int Y, int Z) Position, byte U, byte V);
    internal readonly record struct FaceTexture(int Face, byte U0, byte V0, byte U1, byte V1, byte U2, byte V2);
    internal sealed record Section(Spyro1Animation Animation, IReadOnlyList<FaceTexture>[] TextureKeys);

    private const int Sides = 8, Edges = 3;
    internal const int FallbackLightVertices = Sides * Edges, LightVertices = FallbackLightVertices + 1;
    private const int LightRadius = 460;

    // The Sunny Villa light opens sharply at the feet, holds width across the body, then contracts
    // to a glint. Each pair is the radius and opening inside the bright rim, in thousandths.
    private static readonly (int Radius, int Opening)[] Flash =
    [
        (0, 0), (125, 0), (1000, 530), (1000, 860), (1000, 940),
        (1000, 950), (480, 920), (310, 850), (240, 740),
    ];
    // Sunny Villa's textured light measured at each update, normalized to its full width.
    private static readonly int[] NativeWidth =
    [
        0, 0, 125, 1000, 1000, 1000, 1000, 1000,
        1000, 1000, 1000, 645, 480, 385, 315, 280,
    ];

    private static readonly (byte R, byte G, byte B)[] Rim =
    [
        (250, 240, 108), (252, 218, 105), (255, 194, 92), (252, 217, 117),
        (253, 193, 231), (185, 244, 172), (156, 228, 248), (252, 247, 150),
    ];
    private static readonly (byte R, byte G, byte B)[] NativeRim =
    [
        (255, 208, 0), (255, 132, 0), (255, 98, 0), (255, 132, 0),
        (255, 98, 108), (223, 145, 255), (129, 255, 141), (93, 184, 254),
    ];

    internal readonly record struct Material(ushort Sample, int Page, byte U, byte V);

    // Sunny Villa's light uses the half-bright entry of a one-colour indexed texture. One
    // direct-colour texel with the same STP bit gives the same GPU modulation and additive blend.
    internal static ushort ReadSample(byte[] vram)
    {
        const int paletteX = 736 - 512, paletteY = 320, index = 1;
        return BinaryPrimitives.ReadUInt16LittleEndian(vram.AsSpan(paletteY * 1024 + (paletteX + index) * 2));
    }

    internal static Material Place(YearOfTheDragonSpyroModel.Art art, ushort sample)
    {
        const int additive = 0x20, directColour = 0x100;
        var (x, y) = art.PlaceDirectTexel(sample);
        return new(sample, x / 64 | y / 256 << 4 | additive | directColour, (byte)(x % 64), (byte)(y % 256));
    }

    internal static int Height(int age) => Math.Max(0, age - ClipAt) * Rise;

    /// <summary>Spyro the Dragon uses an animated mesh with the hidden part cut away in each key.</summary>
    internal static Spyro1Model Clipped(Spyro1Model model, Material? glow = null, bool leanLight = false)
    {
        var clip = Sweep(model.Animations[0], glow, leanLight);
        foreach (int triangles in new[] { 144, 120, 96, 76 })
        {
            if (clip.VertexCount <= Spyro2ModelWriter.MaxVertices) break;
            clip = Sweep(Spyro2Spyro1Convert.Simpler(model, triangles, keepMotion: true).Animations[0], glow, leanLight);
        }
        if (clip.VertexCount > Spyro2ModelWriter.MaxVertices)
            throw new InvalidDataException("The hatchling's departure uses too many vertices.");
        return model with { Animations = [clip] };
    }

    internal static Spyro1Animation? TryClipped(Spyro1Animation animation, Material? glow)
    {
        var clip = Sweep(animation, glow, leanLight: false);
        return clip.VertexCount <= Spyro2ModelWriter.MaxVertices ? clip : null;
    }

    /// <summary>Split the cut so vertices which only differ later can share a track in each section.
    /// The two-update version shares one boundary pose so the renderer can blend within a vertex list.</summary>
    internal static IReadOnlyList<Section>? ClipSections(Spyro1Animation animation, Material? glow, bool everyUpdate)
    {
        List<Section> sections = [];
        int sharedKeys = everyUpdate ? 0 : 1;
        int end = (everyUpdate ? DetailedFrameCount : FrameCount) - 1;
        int begin = 0;
        while (begin + sharedKeys <= end)
        {
            int last = end;
            for (; last >= begin + sharedKeys; last--)
            {
                var textureKeys = Enumerable.Range(begin, last - begin + 1).Select(_ => new List<FaceTexture>()).ToArray();
                var section = Sweep(animation, glow, leanLight: false, firstKey: begin, textureKeys, everyUpdate);
                if (section.VertexCount > Spyro2ModelWriter.MaxVertices) continue;
                sections.Add(new(section, textureKeys));
                break;
            }
            if (last < begin + sharedKeys) return null;
            begin = last + 1 - sharedKeys;
        }
        return sections;
    }

    /// <summary>Spyro 2 clips the original body with its renderer. Only the light needs new geometry.</summary>
    internal static Spyro1Model WithLight(Spyro1Model model, int bodyTicks, Material? glow = null)
    {
        var animation = model.Animations[0];
        bool everyUpdate = EggHatchAppearance.EveryReactionUpdate;
        var light = glow is { } material ? AdditiveLight(animation.VertexCount, material, out var faces, everyUpdate)
            : Light(animation.VertexCount, out faces, everyUpdate: everyUpdate);
        var restingLight = new (int, int, int)[light[0].Length];
        var standing = EggHatchAppearance.BodyKeys(animation, bodyTicks).Frames
            .Select(f => f.Concat(restingLight).ToArray());
        var departing = Poses(animation, everyUpdate).Select((f, i) => f.Concat(light[i]).ToArray()).ToList();
        // The renderer reads the next key even on a zero-weight blend.
        if (everyUpdate) departing.Add(departing[^1]);
        var clip = animation with
        {
            Frames = [.. standing, .. departing],
            FrameSounds = Enumerable.Repeat(-1, EggHatchAppearance.BodyKeyCount(bodyTicks) + Spyro2FrameCount).ToArray(),
            Faces = [.. animation.Faces, .. faces],
        };
        return model with { Animations = [clip] };
    }

    private static (int X, int Y, int Z)[][] Poses(Spyro1Animation animation, bool everyUpdate = false) =>
        Enumerable.Range(0, everyUpdate ? DetailedFrameCount : FrameCount)
            .Select(frame => animation.Frames[StartsAt + Math.Min(DetailedFrameCount, everyUpdate ? frame : FrameTicks * frame) +
                EggHatchAppearance.Lead]).ToArray();

    private static Spyro1Animation Sweep(Spyro1Animation animation, Material? glow, bool leanLight,
        int firstKey = 0, List<FaceTexture>[]? textureKeys = null, bool everyUpdate = false)
    {
        var poses = Poses(animation, everyUpdate);
        int keys = textureKeys?.Length ?? poses.Length;

        List<(int X, int Y, int Z)[]> tracks = [];
        List<Spyro1Face> faces = [];
        int AddTrack((int X, int Y, int Z)[] track)
        {
            int index = tracks.FindIndex(old => old.AsSpan().SequenceEqual(track));
            if (index >= 0) return index;
            tracks.Add(track);
            return tracks.Count - 1;
        }
        foreach (var face in animation.Faces)
        {
            var corners = face.Corners;
            ClipFace(face, [corners[0], corners[1], corners[2]]);
            if (corners.Length == 4)
                ClipFace(face, [corners[1], corners[3], corners[2]]);
        }

        void ClipFace(Spyro1Face face, Spyro1Corner[] corners)
        {
            // Two triangles can describe every cut of a triangle. The spare corner coincides with a neighbour
            // whenever the visible polygon is triangular. The same corners are interpolated on both engines.
            CutCorner[] Source(int f) => corners.Select(c => new CutCorner(poses[f][c.Vertex], c.U, c.V)).ToArray();
            var first = Source(0);
            var polygon = new CutCorner[poses.Length][];
            polygon[0] = [.. first, first[2]];
            for (int f = 1; f < poses.Length; f++)
            {
                var triangle = Source(f);
                int plane = -Height(StartsAt + (everyUpdate ? f : FrameTicks * f));
                polygon[f] = face.Textured && triangle.All(v => v.Position.Z <= plane)
                    ? [.. triangle, triangle[2]] : Cut(triangle, plane, polygon[f - 1]);
            }
            var section = polygon.AsSpan(firstKey, keys).ToArray();
            Spyro1Corner Corner(int p) => corners[Math.Min(p, 2)] with { Vertex = AddTrack([.. section.Select(frame => frame[p].Position)]) };
            if (textureKeys is not null)
            {
                AddTriangle(0, 1, 2);
                AddTriangle(0, 2, 3);
                return;
            }
            var a = Corner(0); var b = Corner(1); var c = Corner(2); var d = Corner(3);
            faces.Add(face with { Corners = [a, b, c] });
            if (c.Vertex != d.Vertex && a.Vertex != d.Vertex)
                faces.Add(face with { Corners = [a, c, d] });

            void AddTriangle(int a, int b, int c)
            {
                // A repeated corner for the entire section stays collapsed between its keys.
                if (Pair(a, b) || Pair(a, c) || Pair(b, c)) return;
                var vertices = new[] { Corner(a), Corner(b), Corner(c) };
                int index = faces.Count;
                if (face.Textured)
                {
                    // Keep the source rectangle in the base descriptor so all clipped UVs move with it.
                    for (int k = 0; k < vertices.Length; k++)
                        vertices[k] = vertices[k] with { U = corners[k].U, V = corners[k].V };
                    for (int f = 0; f < section.Length; f++)
                    {
                        var pose = section[f];
                        if (Coincide(pose, a, b) || Coincide(pose, a, c) || Coincide(pose, b, c)) continue;
                        textureKeys![f].Add(new(index, pose[a].U, pose[a].V, pose[b].U, pose[b].V, pose[c].U, pose[c].V));
                    }
                }
                faces.Add(face with { Corners = vertices });
            }

            static bool Coincide(CutCorner[] key, int a, int b) => key[a].Position == key[b].Position;
            bool Pair(int a, int b) => section.All(key => Coincide(key, a, b));
        }

        var light = glow is { } material ? AdditiveLight(tracks.Count, material, out var ringFaces, everyUpdate)
            : Light(tracks.Count, out ringFaces, leanLight, everyUpdate);
        faces.AddRange(ringFaces);
        var frames = Enumerable.Range(0, keys).Select(i => tracks.Select(track => track[i]).Concat(light[firstKey + i]).ToArray()).ToArray();
        return new(frames, Enumerable.Repeat(-1, keys).ToArray(), everyUpdate ? DetailedSpeed : 32, faces);
    }

    private static (int X, int Y, int Z)[][] AdditiveLight(int firstVertex, Material material, out List<Spyro1Face> faces,
        bool everyUpdate = false)
    {
        var frames = Enumerable.Range(0, everyUpdate ? DetailedFrameCount : FrameCount)
            .Select(_ => new (int X, int Y, int Z)[LightVertices]).ToArray();
        for (int f = 0; f < frames.Length; f++)
        {
            int extent = everyUpdate ? NativeWidth[f] : Flash[f].Radius;
            int z = -Height(StartsAt + (everyUpdate ? f : f * FrameTicks)) - 12;
            double radius = extent * LightRadius / 1000.0;
            for (int side = 0; side < Sides; side++)
            {
                double angle = side * Math.Tau / Sides;
                double x = Math.Cos(angle), y = Math.Sin(angle);
                int at = side * Edges;
                frames[f][at] = Point(radius, z);
                frames[f][at + 1] = Point(radius * 1.43, z);
                frames[f][at + 2] = Point(radius, z - (extent == 0 ? 0 : 46));

                (int X, int Y, int Z) Point(double width, int height) =>
                    ((int)Math.Round(x * width), (int)Math.Round(y * width * 0.65), height);
            }
            frames[f][^1] = (0, 0, z);
        }

        faces = [];
        var centre = new Spyro1Corner(firstVertex + LightVertices - 1, 0, 0, 0, material.U, material.V);
        for (int side = 0; side < Sides; side++)
        {
            var a = Corner(side, 0);
            var b = Corner(side + 1, 0);
            var outer = Corner(side, 1);
            var nextOuter = Corner(side + 1, 1);
            var upper = Corner(side, 2);
            var nextUpper = Corner(side + 1, 2);
            faces.Add(Face(centre, a, b));
            faces.Add(Face(a, outer, b));
            faces.Add(Face(b, outer, nextOuter));
            faces.Add(Face(outer, upper, nextOuter));
            faces.Add(Face(nextOuter, upper, nextUpper));
        }
        return frames;

        Spyro1Face Face(Spyro1Corner a, Spyro1Corner b, Spyro1Corner c) =>
            new([a, b, c], true, true, material.Page, 0) { SemiTransparent = true };

        Spyro1Corner Corner(int side, int edge)
        {
            side %= Sides;
            int vertex = firstVertex + side * Edges + edge;
            var (r, g, b) = NativeRim[side];
            if (edge == 1) return new(vertex, 0, 0, 0, material.U, material.V);
            if (edge == 2) return new(vertex, (byte)(r * 2 / 3), (byte)(g * 2 / 3), (byte)(b * 2 / 3), material.U, material.V);
            return new(vertex, r, g, b, material.U, material.V);
        }
    }

    private static (int X, int Y, int Z)[][] Light(int firstVertex, out List<Spyro1Face> faces, bool lean = false,
        bool everyUpdate = false)
    {
        // The smallest Spyro 1 package keeps the flash and cut with one rim.
        int edges = lean ? Edges - 1 : Edges;
        var frames = Enumerable.Range(0, everyUpdate ? DetailedFrameCount : FrameCount)
            .Select(_ => new (int X, int Y, int Z)[Sides * edges]).ToArray();
        for (int f = 0; f < frames.Length; f++)
        {
            int radius = everyUpdate ? NativeWidth[f] : Flash[f].Radius;
            int opening = Flash[everyUpdate ? f / FrameTicks : f].Opening;
            int z = -Height(StartsAt + (everyUpdate ? f : f * FrameTicks)) - 12;
            double span = LightRadius * radius / 1000.0;
            for (int side = 0; side < Sides; side++)
            {
                double angle = side * Math.Tau / Sides;
                double x = Math.Cos(angle), y = Math.Sin(angle);
                int at = side * edges;
                frames[f][at] = Point(span * opening / 1000, z);
                frames[f][at + 1] = Point(span, z);
                // The colour along the upper edge is narrower and separates from the cut as the light rises.
                if (!lean)
                    frames[f][at + 2] = Point(span * 0.92, z - (radius == 0 ? 0 : 12 + opening / 30));

                (int X, int Y, int Z) Point(double width, int height) =>
                    ((int)Math.Round(x * width), (int)Math.Round(y * width * 0.55), height);
            }
        }

        faces = [];
        for (int side = 0; side < Sides; side++)
        {
            var a = Corner(side, 0);
            var b = Corner(side + 1, 0);
            var c = Corner(side, 1);
            var d = Corner(side + 1, 1);
            faces.Add(new([a, b, c], true, false, 0, 0));
            faces.Add(new([b, d, c], true, false, 0, 0));
            if (!lean) faces.Add(new([c, d, Corner(side, 2)], true, false, 0, 0));
        }
        Spyro1Corner Corner(int side, int edge)
        {
            side %= Sides;
            int vertex = firstVertex + side * edges + edge;
            var (r, g, b) = Rim[side];
            if (edge == 0) return new(vertex, 251, 255, 214, 0, 0);
            if (edge == 2) return new(vertex, (byte)((r + 206) / 2), (byte)((g + 252) / 2), (byte)((b + 252) / 2), 0, 0);
            return new(vertex, r, g, b, 0, 0);
        }

        return frames;
    }

    private static CutCorner[] Cut(CutCorner[] triangle, int plane, CutCorner[] previous)
    {
        List<CutCorner> visible = [];
        var a = triangle[^1];
        foreach (var b in triangle)
        {
            var (ax, ay, az) = a.Position;
            var (bx, by, bz) = b.Position;
            if ((az <= plane) != (bz <= plane))
            {
                int x = ax + (int)((long)(bx - ax) * (plane - az) / (bz - az));
                int y = ay + (int)((long)(by - ay) * (plane - az) / (bz - az));
                byte Uv(byte start, byte end) => (byte)Math.Round(start + (end - start) * (plane - az) / (double)(bz - az));
                visible.Add(new((x, y, plane), Uv(a.U, b.U), Uv(a.V, b.V)));
            }
            if (bz <= plane) visible.Add(b);
            a = b;
        }
        if (visible.Count == 0)
            return Enumerable.Repeat(previous[0] with { Position = (previous[0].Position.X, previous[0].Position.Y, plane) }, 4).ToArray();

        // Choose the corresponding cyclic order and repeated corner by proximity to the prior frame.
        long best = long.MaxValue;
        var result = new CutCorner[4];
        for (int first = 0; first < visible.Count; first++)
            for (int repeat = 0; repeat < (visible.Count == 3 ? 3 : 1); repeat++)
            {
                var candidate = new CutCorner[4];
                long distance = 0;
                for (int k = 0; k < candidate.Length; k++)
                {
                    var v = visible[(first + k - (visible.Count == 3 && k > repeat ? 1 : 0)) % visible.Count];
                    candidate[k] = v;
                    var (x, y, z) = v.Position;
                    var (px, py, pz) = previous[k].Position;
                    var (dx, dy, dz) = (x - px, y - py, z - pz);
                    distance += (long)dx * dx + (long)dy * dy + (long)dz * dz;
                }
                if (distance >= best) continue;
                best = distance;
                result = candidate;
            }
        return result;
    }
}
