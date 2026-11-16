using System.Buffers.Binary;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>Turns a Spyro the Dragon model (<see cref="Spyro1Models"/>) into a model Spyro 2 draws
/// (<see cref="Spyro2ModelSpec"/>, written by <see cref="Spyro2ModelWriter"/>), placing its pictures in a Spyro 2
/// level's texture memory.
/// <list type="bullet">
/// <item>Both games keep object models in the same axes (x forward, z down) and world units: vertices are kept as they
/// are. Spyro the Dragon's renderer keeps the other turn of a one-sided triangle as its front, so each triangle's corners
/// are reversed (both-sided faces are kept); its quads (drawn as the strip 0 1 2, 1 2 3) already turn Spyro 2's way and
/// become two triangles.</item>
/// <item>Colours: the faces' own; with more than 128 (a Spyro 2 model's limit) they are reduced to fewer shades. A
/// textured face's far copy (drawn at a distance, without its picture) takes the picture's average colour.</item>
/// <item>Pictures: each group of a page's texels the faces read is copied, with its palette, where the Spyro 2 level's
/// texture memory is empty and unread; the faces are re-aimed.</item>
/// <item>Animations: when the object runs a Spyro 2 creature's code, the model gets exactly that creature's animations
/// (count, frames, frame lengths, sounds), each showing Spyro the Dragon's animation matched to it (see
/// <see cref="Match"/>) re-timed to its frames; a gem gets one animation per colour (the gem's code shows the colour
/// of its value); props keep their own animations.</item>
/// </list></summary>
internal static class Spyro2Spyro1Convert
{
    /// <summary>Spyro the Dragon's gem colours, by Spyro 2's colour order (1, 2, 5, 10, 25: red, green, blue, gold, purple).</summary>
    public static readonly (byte R, byte G, byte B)[] GemColours = [(232, 28, 36), (40, 210, 52), (44, 92, 240), (250, 196, 36), (196, 40, 224)];

    public static Spyro2ModelSpec Spec(Spyro1Model m, byte[] sourceVram, Spyro2TextureSpace space, byte[] destVram, Spyro2PaletteStacks fade,
        Spyro2Spyro1Kind kind, byte[]? hostModel, uint[] steps, string what, string dest, out List<int> map, out int texels, out int palettes)
    {
        var anim0 = m.Animations[0];
        int vertices = anim0.VertexCount;
        if (vertices > Spyro2ModelWriter.MaxVertices) throw new InvalidDataException($"{what} has {vertices} vertices; Spyro 2 objects allow {Spyro2ModelWriter.MaxVertices}.");
        var usable = Enumerable.Range(0, m.Animations.Count).Where(a => m.Animations[a].VertexCount == vertices).ToList();

        // Pictures, then the faces.
        var textures = PlacePictures(anim0.Faces, sourceVram, space, destVram, fade, what, dest, out texels, out palettes);
        List<Spyro2ModelFace> faces = [];
        List<(byte, byte, byte)> farColours = [];
        bool lit = m.Still && anim0.Faces.All(f => !f.Textured && f.Corners.All(c => c.R == 128 && c.G == 128 && c.B == 128));
        var rest = anim0.Frames[0];
        for (int k = 0; k < anim0.Faces.Count; k++)
        {
            var f = anim0.Faces[k];
            int[][] parts = f.Corners.Length == 3 ? [[0, 1, 2]] : [[0, 1, 3], [0, 3, 2]];
            foreach (var part in parts)
            {
                // Spyro the Dragon keeps a one-sided triangle's front the other way round from Spyro 2, and its quads
                // (checked on the sheep: reversed quads leave holes) the same way.
                int[] order = f.TwoSided || f.Corners.Length == 4 ? part : [part[0], part[2], part[1]];
                var corners = order.Select(i => f.Corners[i]).ToArray();
                var colours = corners.Select(c => (c.R, c.G, c.B)).ToArray();
                if (lit) colours = Shade(rest, [.. corners.Select(c => c.Vertex)]);
                Spyro2FaceTexture? tex = null;
                (byte, byte, byte) average = (128, 128, 128);
                if (f.Textured && textures.TryGetValue(k, out var t))
                {
                    tex = new(t.Page, t.Flags, t.Clut, [.. order.Select(i => t.Uv[i])]);
                    average = t.Average;
                }
                faces.Add(new([.. corners.Select(c => c.Vertex)], colours, f.TwoSided, tex));
                foreach (var c in colours) farColours.Add(f.Textured ? Modulate(average, c) : c);
            }
        }
        // A Spyro 2 model holds 128 colours.
        var all = faces.SelectMany(f => f.Colours).Concat(farColours).Distinct().ToList();
        if (all.Count > Spyro2ModelWriter.MaxColours)
        {
            var reduce = Reducer(all);
            faces = [.. faces.Select(f => f with { Colours = [.. f.Colours.Select(reduce)] })];
            farColours = [.. farColours.Select(reduce)];
        }

        // Animations.
        map = [];
        List<Spyro2ModelAnimation> anims = [];
        var still = new Spyro2ModelAnimation([rest], [1], [-1]);
        if (kind.Role == Spyro2Spyro1Role.Gem)
        {
            for (int c = 0; c < GemColours.Length; c++)
            {
                var gem = GemColours[c];
                anims.Add(still with { Recolour = s => ((byte)Math.Min(255, gem.R * s.R / 128), (byte)Math.Min(255, gem.G * s.G / 128), (byte)Math.Min(255, gem.B * s.B / 128)) });
                map.Add(-1);
            }
        }
        else if (hostModel is not null && BinaryPrimitives.ReadInt32LittleEndian(hostModel) > 0)
        {
            var host = Host(hostModel, steps);
            bool creature = kind.Role is Spyro2Spyro1Role.Fodder or Spyro2Spyro1Role.Enemy;
            var match = creature ? Match(m, usable, host) : [.. host.Select(_ => -1)];
            for (int a = 0; a < host.Count; a++)
            {
                var h = host[a];
                int s = match[a];
                IReadOnlyList<(int, int, int)[]> frames = s < 0 ? [.. Enumerable.Repeat(rest, h.Frames)] : Resample(m.Animations[s].Frames, h.Frames);
                anims.Add(new(frames, h.Durations, h.Sounds));
                map.Add(s);
            }
        }
        else if (hostModel is not null)
        {
            // A still Spyro 2 kind (the basket): its parts are its looks; the converted model shows the first pose in each.
            int parts = -BinaryPrimitives.ReadInt32LittleEndian(hostModel);
            for (int p = 0; p < Math.Max(1, parts); p++) { anims.Add(still); map.Add(-1); }
        }
        else
        {
            // A prop: its own animations, at its own pace.
            foreach (int a in usable)
            {
                var an = m.Animations[a];
                int duration = an.Speed > 0 ? Math.Clamp((int)Math.Round(64.0 / an.Speed), 1, 15) : 2;
                anims.Add(new(an.Frames, [.. an.Frames.Select(_ => duration)], [.. an.FrameSounds.Select(_ => -1)]));
                map.Add(a);
            }
        }
        // Solid like its own model in Spyro the Dragon (props without a capsule stay walk-through); creatures and
        // containers always get one (Spyro's flame, charge and touch test it).
        (int, int, int)? capsule = m.Capsule ?? (kind.Role == Spyro2Spyro1Role.Prop ? null : Capsule(rest));
        byte[] slots = new byte[16];
        slots.AsSpan().Fill(0xFF);
        if (hostModel is not null && BinaryPrimitives.ReadInt32LittleEndian(hostModel) > 0) hostModel.AsSpan(4, 16).CopyTo(slots);
        return new(anims, faces, slots, capsule) { FarColours = farColours, CollisionFlags = HostCollisionFlags(hostModel) };
    }

    /// <summary>The last word of the host model's collision block (animated: the block at +0x14; still: at +8), 0 when it
    /// has none: what the game reads there tells a vase from a creature.</summary>
    internal static int HostCollisionFlags(byte[]? host)
    {
        if (host is null || host.Length < 0x18) return 0;
        int at = BinaryPrimitives.ReadInt32LittleEndian(host) > 0 ? BinaryPrimitives.ReadInt32LittleEndian(host.AsSpan(0x14)) : BinaryPrimitives.ReadInt32LittleEndian(host.AsSpan(8));
        return at > 0 && at + 24 <= host.Length ? BinaryPrimitives.ReadInt32LittleEndian(host.AsSpan(at + 20)) : 0;
    }

    /// <summary>A Spyro 2 animation as the converted model must copy it.</summary>
    public sealed record HostAnimation(int Frames, int[] Durations, int[] Sounds, Shape Shape);

    /// <summary>A Spyro 2 creature's animations: frames, each frame's length and sound, and how much it moves (mean
    /// vertex step between frames, over the model's size).</summary>
    public static List<HostAnimation> Host(byte[] model, uint[] steps)
    {
        int count = BinaryPrimitives.ReadInt32LittleEndian(model);
        List<HostAnimation> result = [];
        IReadOnlyList<YotdAnimation>? decoded = null;
        try { decoded = YearOfTheDragonModels.FromBlock(model, new byte[Spyro2LevelData.VramBytes], steps).Animated(0); }
        catch (Exception e) when (e is InvalidDataException or ArgumentOutOfRangeException or IndexOutOfRangeException) { }
        for (int a = 0; a < count; a++)
        {
            int h = BinaryPrimitives.ReadInt32LittleEndian(model.AsSpan(0x3C + 4 * a));
            int frames = model[h];
            int[] durations = new int[frames], sounds = new int[frames];
            for (int f = 0; f < frames; f++)
            {
                uint w1 = BinaryPrimitives.ReadUInt32LittleEndian(model.AsSpan(h + 0x28 + 8 * f));
                durations[f] = (int)(w1 >> 9 & 15);
                int s = (int)(w1 >> 16 & 0xFF);
                sounds[f] = s >= 0x80 ? -1 : s;
            }
            result.Add(new(frames, durations, sounds, decoded is { } d && a < d.Count ? Measure(d[a].Frames, Scale(d.SelectMany(x => x.Frames))) : new(frames, 0, 1, 1, 0, 1)));
        }
        return result;
    }

    /// <summary>What an animation does, measured: its frames; how much it moves (mean vertex step between frames, over the
    /// model's size); its last frame's and lowest frame's height over the model's standing height (a fall ends low);
    /// how far its last frame is from its first (a loop comes back); how far it reaches out sideways over the standing
    /// pose's reach (a swing or lunge reaches further).</summary>
    public sealed record Shape(int Frames, double Motion, double EndHeight, double MinHeight, double Loop, double Reach);

    private static double Height((int X, int Y, int Z)[] f) => Math.Max(1, f.Max(v => -v.Z) - f.Min(v => -v.Z));
    private static double Reach((int X, int Y, int Z)[] f) => Math.Max(1, f.Max(v => Math.Sqrt((double)v.X * v.X + (double)v.Y * v.Y)));

    /// <summary>A model's measures for <see cref="Measure"/>: its standing height (the tallest frame of any animation:
    /// a creature that starts hidden or crouched is measured against its full height) and its usual reach (the median).</summary>
    internal static (double Height, double Reach) Scale(IEnumerable<(int X, int Y, int Z)[]> frames)
    {
        var list = frames.ToList();
        var reach = list.Select(Reach).Order().ToList();
        return (list.Max(Height), reach[reach.Count / 2]);
    }

    internal static Shape Measure(IReadOnlyList<(int X, int Y, int Z)[]> frames, (double Height, double Reach) scale)
    {
        double h = scale.Height, r = scale.Reach, size = Math.Max(h, r);
        double loop = 0;
        if (frames.Count > 1)
            loop = frames[0].Zip(frames[^1]).Average(p => Math.Sqrt(Sq(p.First.X - p.Second.X) + Sq(p.First.Y - p.Second.Y) + Sq(p.First.Z - p.Second.Z))) / size;
        return new(frames.Count, Motion(frames), Height(frames[^1]) / h, frames.Min(Height) / h, loop, frames.Max(Reach) / r);
        static double Sq(double v) => v * v;
    }

    /// <summary>How Spyro the Dragon's animations are matched to the Spyro 2 creature's (each Spyro 2 animation shows one of
    /// them, re-timed to its frames): by what they do, measured the same way on both models (<see cref="Shape"/>): an
    /// animation that ends lying down (a defeat, a fall) shows one that ends lying down; a loop that comes back to its
    /// start (standing, walking) one that does too, moving about as much; one that reaches out (a swing, a lunge) one that
    /// reaches out; then the closest length. The choice is reported per animation (<see cref="Spyro2Spyro1Placed.Animations"/>).</summary>
    public static List<int> Match(Spyro1Model m, List<int> usable, List<HostAnimation> host)
    {
        var scale = Scale(usable.SelectMany(a => m.Animations[a].Frames));
        var own = usable.Select(a => (Index: a, Shape: Measure(m.Animations[a].Frames, scale))).ToList();
        return [.. host.Select(h => own.MinBy(o => Cost(h.Shape, o.Shape)).Index)];
    }

    internal static double Cost(Shape t, Shape o) =>
        4 * Math.Abs(Math.Min(t.EndHeight, 1.2) - Math.Min(o.EndHeight, 1.2)) + 2 * Math.Abs(Math.Min(t.MinHeight, 1.2) - Math.Min(o.MinHeight, 1.2))
        + (t.Loop < 0.15 && o.Loop >= 0.2 ? 3 : 0) + 1.5 * Math.Abs(Math.Min(t.Loop, 0.6) - Math.Min(o.Loop, 0.6))
        + 1.5 * Math.Abs(Math.Log((o.Motion + 0.003) / (t.Motion + 0.003)))
        + Math.Abs(Math.Min(t.Reach, 2) - Math.Min(o.Reach, 2)) + 0.4 * Math.Abs(Math.Log((o.Frames + 1.0) / (t.Frames + 1.0)));

    private static double Motion(IReadOnlyList<(int X, int Y, int Z)[]> frames)
    {
        if (frames.Count < 2) return 0;
        var first = frames[0];
        double size = Math.Max(1, first.Max(v => Math.Sqrt((double)v.X * v.X + (double)v.Y * v.Y + (double)v.Z * v.Z)));
        double total = 0; int n = 0;
        for (int f = 1; f < frames.Count; f++)
            for (int i = 0; i < first.Length; i++)
            {
                var (a, b) = (frames[f - 1][i], frames[f][i]);
                total += Math.Sqrt(Sq(a.X - b.X) + Sq(a.Y - b.Y) + Sq(a.Z - b.Z)); n++;
            }
        return total / n / size;
        static double Sq(double v) => v * v;
    }

    private static IReadOnlyList<(int, int, int)[]> Resample(IReadOnlyList<(int X, int Y, int Z)[]> frames, int count) =>
        [.. Enumerable.Range(0, count).Select(j => frames[Math.Min(frames.Count - 1, (int)Math.Floor(j * (double)frames.Count / count))])];

    /// <summary>The capsule the game's creatures carry, around the model's first pose: the radius its body typically
    /// reaches sideways, from its feet to its top (world units, up from the origin).</summary>
    private static (int Radius, int Low, int High) Capsule((int X, int Y, int Z)[] rest)
    {
        int height = Math.Max(1, -rest.Min(v => v.Z));
        var spread = rest.Select(v => Math.Sqrt((double)v.X * v.X + (double)v.Y * v.Y)).Order().ToArray();
        int radius = Math.Clamp((int)Math.Round(spread[spread.Length * 3 / 5]), 48, 600);
        int low = Math.Min(radius, height / 2), high = Math.Max(low, height - radius);
        return (radius, low, high);
    }

    /// <summary>A lit face's corner colours (the gems' facets): a grey by how much the face turns to a light above and in
    /// front (the game lights its gems so; the gem's colour is put on per animation).</summary>
    private static (byte, byte, byte)[] Shade((int X, int Y, int Z)[] frame, int[] v)
    {
        var (a, b, c) = (frame[v[0]], frame[v[1]], frame[v[2]]);
        double ux = b.X - a.X, uy = b.Y - a.Y, uz = b.Z - a.Z, wx = c.X - a.X, wy = c.Y - a.Y, wz = c.Z - a.Z;
        double nx = uy * wz - uz * wy, ny = uz * wx - ux * wz, nz = ux * wy - uy * wx;
        double len = Math.Sqrt(nx * nx + ny * ny + nz * nz);
        if (len < 1e-9) return [(128, 128, 128), (128, 128, 128), (128, 128, 128)];
        // Outward normal: from the model's centre through the face (gems are convex).
        double cx = (a.X + b.X + c.X) / 3.0, cy = (a.Y + b.Y + c.Y) / 3.0, cz = (a.Z + b.Z + c.Z) / 3.0;
        if (nx * cx + ny * cy + nz * cz < 0) { nx = -nx; ny = -ny; nz = -nz; }
        nx /= len; ny /= len; nz /= len;
        double lx = 0.45, ly = -0.35, lz = -0.82;   // light from above (z down), a little in front
        double d = Math.Max(0, nx * lx + ny * ly + nz * lz);
        byte g = (byte)Math.Clamp((int)Math.Round(105 + 125 * d), 0, 255);
        return [(g, g, g), (g, g, g), (g, g, g)];
    }

    private static (byte, byte, byte) Modulate((byte R, byte G, byte B) t, (byte R, byte G, byte B) c) =>
        ((byte)Math.Min(255, t.R * c.R / 128), (byte)Math.Min(255, t.G * c.G / 128), (byte)Math.Min(255, t.B * c.B / 128));

    /// <summary>Fewer shades: each channel kept to fewer bits until 128 colours are left (the centre of each step).</summary>
    private static Func<(byte, byte, byte), (byte, byte, byte)> Reducer(List<(byte R, byte G, byte B)> colours)
    {
        for (int bits = 7; bits >= 1; bits--)
        {
            int step = 1 << (8 - bits);
            (byte, byte, byte) Q((byte R, byte G, byte B) c) => ((byte)Math.Min(255, c.R / step * step + step / 2), (byte)Math.Min(255, c.G / step * step + step / 2), (byte)Math.Min(255, c.B / step * step + step / 2));
            if (colours.Select(Q).Distinct().Count() <= Spyro2ModelWriter.MaxColours) return c => Q(c);
        }
        return _ => (128, 128, 128);
    }

    /// <summary>A placed picture of a face: page and flags bytes, palette word, each corner's place and the picture's
    /// average colour.</summary>
    public sealed record Placed(byte Page, byte Flags, ushort Clut, (byte U, byte V)[] Uv, (byte, byte, byte) Average);

    /// <summary>Copies the textured faces' pictures and palettes into the level's empty texture memory (groups of
    /// overlapping texels on a page copied as one block, equal palettes shared), by face index.</summary>
    private static Dictionary<int, Placed> PlacePictures(IReadOnlyList<Spyro1Face> faces, byte[] source, Spyro2TextureSpace space, byte[] destVram, Spyro2PaletteStacks fade,
        string what, string dest, out int texels, out int palettes)
    {
        texels = 0; palettes = 0;
        Dictionary<int, Placed> result = [];
        List<Spyro2TextureField> fields = [];
        for (int k = 0; k < faces.Count; k++)
        {
            var f = faces[k];
            if (!f.Textured) continue;
            var c = f.Corners;
            byte[] u = [c[0].U, c[1].U, c[2].U, c.Length > 3 ? c[3].U : c[2].U], v = [c[0].V, c[1].V, c[2].V, c.Length > 3 ? c[3].V : c[2].V];
            int depth = f.Page >> 7 & 3;
            if (depth > 2) throw new InvalidDataException($"{what} uses a picture of a kind the editor does not copy.");
            fields.Add(new(k, f.Page & 0xFF, f.Page >> 8 & 1, f.Clut, u, v));
        }
        var moved = fields.ToDictionary(f => f.Offset, f => (Page: f.Page, U: (byte[])f.U.Clone(), V: (byte[])f.V.Clone(), Clut: f.Clut));
        // Each group of a page's overlapping texels is copied as one block; when no room that size is left, each face's own
        // texels are copied on their own (equal ones once), which fits the gaps a crowded level leaves.
        Dictionary<(int, int, int, int, int, int), (int X, int Y)> pieces = [];
        foreach (var cluster in Spyro2ObjectImport.Clusters(fields))
        {
            if (cluster[0].PageX < 0) throw new InvalidDataException($"{what} can't come into {dest}: its pictures lie in the half of texture memory Spyro the Dragon shares between its levels, which the editor does not copy.");
            Block(cluster, out int w0, out int h0);
            List<List<Spyro2TextureField>> groups = space.Find(w0, h0, Span(cluster[0].Depth), 1) is null ? [.. cluster.Select(f => new List<Spyro2TextureField> { f })] : [cluster];
            foreach (var group in groups)
            {
                var (px, py, depth) = (group[0].PageX, group[0].PageY, group[0].Depth);
                int div = group[0].TexelsPerHalfword;
                var (sx, sy) = Block(group, out int w, out int h);
                int umin = (sx - px) * div, vmin = sy - py;
                var key = (group[0].Page, group[0].Flags, sx, sy, w, h);
                if (!pieces.TryGetValue(key, out var spot))
                {
                    spot = space.Find(w, h, Span(depth), 1)
                        ?? throw new InvalidDataException($"{what} can't come into {dest}: {dest}'s texture memory has no room left for its pictures ({w} x {h} needed). Bring fewer kinds of objects, or ones that look simpler.");
                    space.Copy(source, sx, sy, spot.X, spot.Y, w, h);
                    texels += w * h;
                    pieces[key] = spot;
                }
                int newPageX = spot.X / 64 * 64, newPageY = spot.Y / 256 * 256;
                int du = (spot.X - newPageX) * div - umin, dv = spot.Y - newPageY - vmin;
                foreach (var f in group)
                {
                    var e = moved[f.Offset];
                    e.Page = (f.Page & 0xE0) | ((newPageX + 512) / 64 & 15) | (newPageY / 256 << 4);
                    for (int k = 0; k < 4; k++)
                    {
                        int nu = f.U[k] + du, nv = f.V[k] + dv;
                        if (nu is < 0 or > 255 || nv is < 0 or > 255) throw new InvalidDataException($"{what} can't come into {dest}: its pictures could not be placed in {dest}'s texture memory.");
                        e.U[k] = (byte)nu; e.V[k] = (byte)nv;
                    }
                    moved[f.Offset] = e;
                }
            }
        }
        foreach (var group in fields.Where(f => f.Depth != 16).GroupBy(f => f.Clut))
        {
            var f0 = group.First();
            if (f0.ClutX < 0) throw new InvalidDataException($"{what} can't come into {dest}: its colours lie in the half of texture memory Spyro the Dragon shares between its levels.");
            // The palette with the 7 rows under it faded the way this level's own model palettes fade (Spyro the Dragon's
            // own rows under it fade for its own game).
            var row = new ushort[f0.ClutWidth];
            for (int i = 0; i < row.Length; i++) row[i] = BinaryPrimitives.ReadUInt16LittleEndian(source.AsSpan((f0.ClutY * Spyro2TextureSpace.Side + f0.ClutX + i) * 2));
            var spot = Spyro2PaletteStacks.Place(space, destVram, fade.Stack(row), out bool added)
                ?? throw new InvalidDataException($"{what} can't come into {dest}: {dest}'s texture memory has no room left for its colours.");
            if (added) palettes++;
            ushort clut = (ushort)(((spot.X + 512) / 16 & 0x3F) | (spot.Y << 6));
            foreach (var f in group) { var e = moved[f.Offset]; e.Clut = clut; moved[f.Offset] = e; }
        }
        foreach (var f in fields)
        {
            var e = moved[f.Offset];
            result[f.Offset] = new((byte)e.Page, (byte)f.Flags, (ushort)e.Clut, [.. Enumerable.Range(0, 4).Select(k => (e.U[k], e.V[k]))], Average(source, f));
        }
        return result;
    }

    private static int Span(int depth) => depth switch { 4 => 64, 8 => 128, _ => 256 };

    /// <summary>The block of texture memory (the level's half) a group of a page's texture fields reads: its top-left
    /// halfword and size.</summary>
    private static (int X, int Y) Block(List<Spyro2TextureField> group, out int w, out int h)
    {
        int div = group[0].TexelsPerHalfword;
        int umin = group.Min(f => (int)f.U.Min()) / div * div, umax = group.Max(f => (int)f.U.Max());
        int vmin = group.Min(f => (int)f.V.Min()), vmax = group.Max(f => (int)f.V.Max());
        w = umax / div - umin / div + 1; h = vmax - vmin + 1;
        return (group[0].PageX + umin / div, group[0].PageY + vmin);
    }

    /// <summary>The average colour of a face's picture in the source texture memory (see-through texels left out).</summary>
    private static (byte, byte, byte) Average(byte[] vram, Spyro2TextureField f)
    {
        ushort Half(int x, int y) => x is >= 0 and < 512 && y is >= 0 and < 512 ? BinaryPrimitives.ReadUInt16LittleEndian(vram.AsSpan((y * 512 + x) * 2)) : (ushort)0;
        long r = 0, g = 0, b = 0, n = 0;
        for (int v = f.V.Min(); v <= f.V.Max(); v++)
            for (int u = f.U.Min(); u <= f.U.Max(); u++)
            {
                int y = f.PageY + v;
                ushort c = f.Depth switch
                {
                    4 => Half(f.ClutX + (Half(f.PageX + u / 4, y) >> (u % 4 * 4) & 15), f.ClutY),
                    8 => Half(f.ClutX + (Half(f.PageX + u / 2, y) >> (u % 2 * 8) & 255), f.ClutY),
                    _ => Half(f.PageX + u, y),
                };
                if ((c & 0x7FFF) == 0) continue;
                r += (c & 31) << 3; g += (c >> 5 & 31) << 3; b += (c >> 10 & 31) << 3; n++;
            }
        return n == 0 ? ((byte)128, (byte)128, (byte)128) : ((byte)(r / n), (byte)(g / n), (byte)(b / n));
    }
}
