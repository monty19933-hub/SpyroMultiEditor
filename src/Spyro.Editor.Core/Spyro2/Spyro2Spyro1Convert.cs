using System.Buffers.Binary;
using Spyro.Editor.Core.YearOfTheDragon;
using Spyro.Editor.Core.Universal;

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
        Spyro2Spyro1Kind kind, byte[]? hostModel, uint[] steps, string what, string dest, out List<int> map, out int texels, out int palettes,
        int shrink = 1, bool directColour = false, IReadOnlyList<int>? springColours = null)
    {
        var anim0 = m.Animations[0];
        int vertices = anim0.VertexCount;
        if (vertices > Spyro2ModelWriter.MaxVertices) throw new InvalidDataException($"{what} has {vertices} vertices; Spyro 2 objects allow {Spyro2ModelWriter.MaxVertices}.");
        var usable = Enumerable.Range(0, m.Animations.Count).Where(a => m.Animations[a].VertexCount == vertices).ToList();

        // Pictures, then the faces.
        var textures = PlacePictures(anim0.Faces, sourceVram, space, destVram, fade, what, dest, out texels, out palettes, shrink, directColour);
        List<Spyro2ModelFace> faces = [];
        List<(byte, byte, byte)> farColours = [];
        bool lit = m.Still && anim0.Faces.All(f => !f.Textured && f.Corners.All(c => c.R == 128 && c.G == 128 && c.B == 128));
        var rest = anim0.Frames[0];
        // The gem on a spring chest's lid: the faces without a picture of their own (ChestGuard.SpringColours).
        bool spring = kind.Class == ChestGuard.SpringChest;
        bool OnLid(Spyro1Face f) => spring && !f.Textured && !f.Flattened;
        var lid = anim0.Faces.Where(OnLid).SelectMany(f => f.Corners).Select(c => rest[c.Vertex]).Distinct().ToArray();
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
                if (kind.Role == Spyro2Spyro1Role.Gem && !CrossoverBonus.IsEgg(kind.Class) && !f.Textured)
                    colours = GemFacet(rest, [.. corners.Select(c => c.Vertex)], rest);
                else if (OnLid(f)) colours = GemFacet(rest, [.. corners.Select(c => c.Vertex)], lid);
                else if (lit) colours = Shade(rest, [.. corners.Select(c => c.Vertex)]);
                Spyro2FaceTexture? tex = null;
                (byte, byte, byte) average = (128, 128, 128);
                if (f.Textured && textures.TryGetValue(k, out var t))
                {
                    tex = new(t.Page, t.Flags, t.Clut, [.. order.Select(i => t.Uv[i])]);
                    average = t.Average;
                }
                faces.Add(new([.. corners.Select(c => c.Vertex)], colours, f.TwoSided, tex) { SkipFar = f.SemiTransparent, Nearer = f.Nearer });
                foreach (var c in colours) farColours.Add(f.Textured ? Modulate(average, c) : c);
            }
            // (Only a gem facet has no blue: Tint.)
            if (spring && !OnLid(f))
            {
                static (byte R, byte G, byte B) Kept((byte R, byte G, byte B) c) => (c.R, c.G, Math.Max((byte)1, c.B));
                for (int i = faces.Count - parts.Length; i < faces.Count; i++) faces[i] = faces[i] with { Colours = [.. faces[i].Colours.Select(Kept)] };
                for (int i = farColours.Count - 3 * parts.Length; i < farColours.Count; i++) farColours[i] = Kept(farColours[i]);
            }
        }
        // A Spyro 2 model holds 128 colours.
        var all = faces.SelectMany(f => f.Colours).Concat(farColours).Distinct().ToList();
        if (all.Count > Spyro2ModelWriter.MaxColours)
        {
            // A zero additive colour is transparent. Keep its complete gradient out of the body palette reduction.
            var emissive = faces.Where(f => f.SkipFar).SelectMany(f => f.Colours).ToHashSet();
            var reduce = Reducer(all, emissive);
            faces = [.. faces.Select(f => f with { Colours = [.. f.Colours.Select(reduce)] })];
            farColours = [.. farColours.Select(reduce)];
        }

        // Animations.
        map = [];
        List<Spyro2ModelAnimation> anims = [];
        var still = new Spyro2ModelAnimation([rest], [1], [-1]);
        if (CrossoverBonus.IsEgg(kind.Class))
        {
            // The Japanese pickup turns about its centre, while the sequels anchor props
            // at floor height. Lift its lowest vertex clear of the floor and keep the
            // donor's palette. A touch trigger does not need a blocking capsule.
            int lift = Math.Max(0, rest.Max(v => v.Z)) + 112;
            anims.Add(new Spyro2ModelAnimation([[.. rest.Select(v => (v.X, v.Y, v.Z - lift))]], [1], [-1]));
            map.Add(-1);
        }
        else if (kind.Role == Spyro2Spyro1Role.Gem)
        {
            // Each colour at the host's own gem of that value (the owner, 2026-11-24: "resized to match", so every gem of a
            // level looks alike): the same mean of height and width as the host's gem draws.
            var sizes = HostGemSizes(hostModel);
            for (int c = 0; c < GemColours.Length; c++)
            {
                var gem = GemColours[c];
                var frame = GemFrame(rest, sizes[c]);
                anims.Add(CrossoverBonus.IsEgg(kind.Class) ? new Spyro2ModelAnimation([frame], [1], [-1]) :
                    new Spyro2ModelAnimation([frame], [1], [-1]) { Recolour = s => GemTint(gem, s.R, s.G) });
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
        else if (kind.Role == Spyro2Spyro1Role.Objective)
        {
            // A dragon or an egg stands as it is (the editor's code turns an egg): one pose, its rest (a crowded level has the
            // memory for a still model, not for every frame of its own game's).
            anims.Add(still); map.Add(-1);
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
        if (spring)
        {
            // Shut and open (ChestGuard shows it while the gem is up) in each colour of gem the level's spring chests hold; a pose
            // the host kind has beyond them shows it shut.
            int lifted = usable.Count > 1 ? usable[1] : -1;
            IReadOnlyList<(int, int, int)[]> open = lifted < 0 ? [rest] : [m.Animations[lifted].Frames[0]];
            List<Spyro2ModelAnimation> poses = []; List<int> shows = [];
            foreach (int colour in springColours is { Count: > 0 } held ? held : [0])
            {
                var gem = GemColours[colour];
                Func<(byte R, byte G, byte B), (byte R, byte G, byte B)> tint = s => s.B == 0 && s.R > 0 ? GemTint(gem, s.R, s.G) : s;
                poses.Add(anims[0] with { Recolour = tint }); shows.Add(map[0]);
                poses.Add(new(open, [1], [-1]) { Recolour = tint }); shows.Add(lifted);
            }
            for (int a = poses.Count; a < anims.Count; a++) { poses.Add(anims[a] with { Recolour = poses[0].Recolour }); shows.Add(map[a]); }
            (anims, map) = (poses, shows);
        }
        // Solid like its own model in Spyro the Dragon (props without a capsule stay walk-through); creatures and
        // containers always get one (Spyro's flame, charge and touch test it). A gem never: the games' own have none, and one
        // that has it pushes Spyro aside while it flies to him.
        (int, int, int)? capsule = kind.Role is Spyro2Spyro1Role.Objective or Spyro2Spyro1Role.Gem || CrossoverBonus.IsEgg(kind.Class) ? null : m.Capsule ?? (kind.Role == Spyro2Spyro1Role.Prop ? null : Capsule(rest));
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

    /// <summary>Spyro 2's (and Year of the Dragon's: the same model, byte for byte) gems by value, red 1 to pink 25, as the
    /// game draws them (height, width; world units: its still gem parts at twice their stored size, measured from Glimmer's).</summary>
    public static readonly (int H, int W)[] Spyro2GemSizes = [(248, 312), (208, 336), (240, 448), (184, 234), (224, 408)];

    /// <summary>The host's gems by value as it draws them: from its own gem model when it is the still gem of five parts (at
    /// twice their stored size), else <see cref="Spyro2GemSizes"/>.</summary>
    internal static (int H, int W)[] HostGemSizes(byte[]? hostModel)
    {
        if (hostModel is { Length: >= 0x20 } && BinaryPrimitives.ReadInt32LittleEndian(hostModel) <= -GemColours.Length)
        {
            try
            {
                var parts = Spyro2ToSpyro1.Spyro2StaticModels.Read(hostModel);
                if (parts.Count >= GemColours.Length)
                    return [.. parts.Take(GemColours.Length).Select(p => Spyro2ToSpyro1.Spyro2ToSpyro1Model.Extent([.. p.Vertices.Select(v => (v.X * 2, v.Y * 2, v.Z * 2))]))];
            }
            catch (Exception e) when (e is InvalidDataException or ArgumentOutOfRangeException or IndexOutOfRangeException) { }
        }
        return [.. Spyro2GemSizes];
    }

    /// <summary>A gem's pose scaled to the mean of height and width of <paramref name="size"/> (world units).</summary>
    internal static (int X, int Y, int Z)[] GemFrame((int X, int Y, int Z)[] rest, (int H, int W) size)
    {
        var own = Spyro2ToSpyro1.Spyro2ToSpyro1Model.Extent(rest);
        double k = Math.Sqrt((double)size.H * size.W) / Math.Sqrt(Math.Max(1.0, (double)own.H * own.W));
        return [.. rest.Select(v => ((int)Math.Round(v.X * k), (int)Math.Round(v.Y * k), (int)Math.Round(v.Z * k)))];
    }

    /// <summary>Spyro the Dragon's gem as a still model of five parts (one a value), drawn by the host's own gem code: every face
    /// lit by the game from its slope (mode 3) in the colour of the gem's value, clear with its far side showing through when
    /// near, as the host's gems are; no collision (a gem with one is solid: Spyro is thrown off it while it flies to him). The
    /// host's own part headers and sounds are kept; the parts share one face list (the same shape at five sizes). Null when
    /// <paramref name="host"/> is not the still gem of five parts Spyro 2 and Year of the Dragon share.</summary>
    internal static byte[]? StillGem(Spyro1Model m, byte[]? host)
    {
        int count = GemColours.Length;
        if (host is not { Length: >= 0x28 } || BinaryPrimitives.ReadInt32LittleEndian(host) != -count) return null;
        int[] parts = [.. Enumerable.Range(0, count).Select(k => BinaryPrimitives.ReadInt32LittleEndian(host.AsSpan(0x14 + 4 * k)))];
        if (parts.Any(p => p < 0x28 || p + 16 > host.Length)) return null;
        var sizes = HostGemSizes(host);
        var rest = m.Animations[0].Frames[0];
        if (rest.Length > 127) return null;

        List<byte> faces = [];
        void Word(List<byte> to, uint w) { to.Add((byte)w); to.Add((byte)(w >> 8)); to.Add((byte)(w >> 16)); to.Add((byte)(w >> 24)); }
        var middle = (X: rest.Average(v => v.X), Y: rest.Average(v => v.Y), Z: rest.Average(v => v.Z));
        foreach (var f in m.Animations[0].Faces)
        {
            // Around its edge, turned so that it shows outward (a gem is convex).
            int[] v = [.. (f.Corners.Length == 3 ? new[] { 0, 1, 2 } : [0, 1, 3, 2]).Select(i => f.Corners[i].Vertex)];
            var (a, b, c) = (rest[v[0]], rest[v[1]], rest[v[2]]);
            double ux = b.X - a.X, uy = b.Y - a.Y, uz = b.Z - a.Z, wx = c.X - a.X, wy = c.Y - a.Y, wz = c.Z - a.Z;
            double nx = uy * wz - uz * wy, ny = uz * wx - ux * wz, nz = ux * wy - uy * wx, length = Math.Sqrt(nx * nx + ny * ny + nz * nz);
            if (length < 1e-6) continue;
            if (nx * (v.Average(i => rest[i].X) - middle.X) + ny * (v.Average(i => rest[i].Y) - middle.Y) + nz * (v.Average(i => rest[i].Z) - middle.Z) < 0)
            {
                Array.Reverse(v);
                length = -length;
            }
            var shine = GemShine(nx / length, ny / length, nz / length);
            static uint Part(double n) => (uint)((int)Math.Clamp(Math.Round(n), -128, 127) & 0xFF);
            // Triangles only, as the host's gem has them (the first corner twice); a four-sided face's halves share its slope.
            for (int k = 2; k < v.Length; k++)
            {
                Word(faces, (uint)(v[0] | v[0] << 7 | v[k - 1] << 14 | v[k] << 21));
                Word(faces, Part(shine.X) << 23 | Part(shine.Y) << 15 | Part(shine.Z) << 7 | 3);
            }
        }
        if (faces.Count == 0) return null;
        List<byte> area = [];
        Word(area, (uint)faces.Count); area.AddRange(faces);
        int far = area.Count; Word(area, 0);
        int colours = area.Count; Word(area, 0x7F7F7F);

        List<byte> model = [];
        int partBytes = 16 + 4 * rest.Length, areaAt = 0x14 + 4 * count + count * partBytes;
        Word(model, unchecked((uint)-count));
        model.AddRange(host.AsSpan(4, 4).ToArray());
        Word(model, 0); Word(model, 0); Word(model, (uint)areaAt);
        for (int k = 0; k < count; k++) Word(model, (uint)(0x14 + 4 * count + k * partBytes));
        for (int k = 0; k < count; k++)
        {
            byte[] header = host.AsSpan(parts[k], 8).ToArray();
            header[1] = (byte)rest.Length;
            model.AddRange(header);
            foreach (int at in new[] { 0, colours, far, colours }) { model.Add((byte)at); model.Add((byte)(at >> 8)); }
            foreach (var (x, y, z) in GemFrame(rest, sizes[k]))
            {
                // Drawn at twice the stored size. The last bit of x is y's sign and the last of y is z's (Spyro2StaticModels).
                static int With(double value, bool odd) => 2 * (int)Math.Round((value - (odd ? 1 : 0)) / 2) + (odd ? 1 : 0);
                int sz = (int)Math.Round(z / 2.0), sy = With(y / 2.0, sz < 0), sx = With(x / 2.0, sy < 0);
                Word(model, (uint)(sx >> 1 & 0x3FF) << 22 | (sy < 0 ? 1u << 21 : 0) | (uint)(sy >> 1 & 0x1FF) << 12 | (sz < 0 ? 1u << 11 : 0) | (uint)(sz & 0x7FF));
            }
        }
        model.AddRange(area);
        return [.. model];
    }

    /// <summary>The direction and strength the host's light meets a facet of Spyro the Dragon's gem with, 128 the full strength,
    /// from the facet's outward slope (z down). The host lights a facet by the slope kept with it, not by its corners: within
    /// about fifteen degrees of the light it is white, and turned away from it black. Its own gems are cut for that (a level
    /// table, bevels at 25 and 72 degrees). Spyro the Dragon's has six wide facets on top, all within 21 degrees of level: with
    /// their own slopes they turned white together, half the gem at once, and were one dull colour the rest of the time. And
    /// it narrows below, so facets that face down are seen from the side: near the camera the host draws the front of a gem as
    /// light added to what is behind it, and a facet without light was not there at all. So the top's facets are turned further
    /// apart (one glints at a time, as in Spyro the Dragon), and the ones below further up and weaker (never without light).</summary>
    internal static (double X, double Y, double Z) GemShine(double nx, double ny, double nz)
    {
        double tilt = Math.Acos(Math.Clamp(-nz, -1, 1)) * 180 / Math.PI, side = Math.Sqrt(nx * nx + ny * ny);
        (double Slope, double Light, double Strength)[] cut = [(0, 0, 128), (20, 45, 128), (110, 75, 104), (135, 100, 64), (180, 120, 64)];
        int k = 1;
        while (k < cut.Length - 1 && tilt > cut[k].Slope) k++;
        double t = (tilt - cut[k - 1].Slope) / (cut[k].Slope - cut[k - 1].Slope);
        double light = (cut[k - 1].Light + t * (cut[k].Light - cut[k - 1].Light)) * Math.PI / 180;
        double strength = cut[k - 1].Strength + t * (cut[k].Strength - cut[k - 1].Strength);
        double across = side < 1e-6 ? 0 : strength * Math.Sin(light) / side;
        return (nx * across, ny * across, -strength * Math.Cos(light));
    }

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

    // A colour multiplier of 128 already gives the full base colour. The old 105–230
    // range clipped most of the crown. Store body light and a narrow white reflection
    // separately until the five host animation palettes are built.
    internal static (byte R, byte G, byte B) GemTint((byte R, byte G, byte B) gem, byte body, byte glint)
    {
        byte Channel(byte c) => (byte)Math.Clamp((int)Math.Round(c * (body / 128.0) * (1 - glint / 255.0) + glint), 0, 255);
        return (Channel(gem.R), Channel(gem.G), Channel(gem.B));
    }

    private static (byte, byte, byte)[] GemFacet((int X, int Y, int Z)[] frame, int[] v, (int X, int Y, int Z)[] gem)
    {
        var (a, b, c) = (frame[v[0]], frame[v[1]], frame[v[2]]);
        double ux = b.X - a.X, uy = b.Y - a.Y, uz = b.Z - a.Z, vx = c.X - a.X, vy = c.Y - a.Y, vz = c.Z - a.Z;
        double x = uy * vz - uz * vy, y = uz * vx - ux * vz, z = ux * vy - uy * vx;
        double length = Math.Max(1, Math.Sqrt(x * x + y * y + z * z));
        if (x * (a.X - gem.Average(p => p.X)) + y * (a.Y - gem.Average(p => p.Y)) + z * (a.Z - gem.Average(p => p.Z)) < 0)
            length = -length;
        x /= length; y /= length; z /= length;
        double key = Math.Max(0, 0.45 * x - 0.35 * y - 0.82 * z);
        double reflection = Math.Clamp(0.46 * x - 0.61 * y - 0.645 * z, 0, 1);
        byte light = (byte)Math.Round(44 + 82 * key + 12 * Math.Abs(x));
        byte glint = (byte)Math.Round(188 * Math.Pow(reflection, 12));
        return [.. v.Select(i => (light, (byte)(frame[i].Z <= a.Z + (b.Z + c.Z - 2 * a.Z) / 3.0 ? glint : glint / 3), (byte)0))];
    }

    private static (byte, byte, byte) Modulate((byte R, byte G, byte B) t, (byte R, byte G, byte B) c) =>
        ((byte)Math.Min(255, t.R * c.R / 128), (byte)Math.Min(255, t.G * c.G / 128), (byte)Math.Min(255, t.B * c.B / 128));

    /// <summary>Fewer shades: each channel kept to fewer bits until 128 colours are left (the centre of each step).</summary>
    private static Func<(byte, byte, byte), (byte, byte, byte)> Reducer(List<(byte R, byte G, byte B)> colours,
        HashSet<(byte R, byte G, byte B)> fixedColours)
    {
        for (int bits = 7; bits >= 1; bits--)
        {
            int step = 1 << (8 - bits);
            (byte, byte, byte) Q((byte R, byte G, byte B) c) => fixedColours.Contains(c) ? c
                : ((byte)Math.Min(255, c.R / step * step + step / 2), (byte)Math.Min(255, c.G / step * step + step / 2), (byte)Math.Min(255, c.B / step * step + step / 2));
            if (colours.Select(Q).Distinct().Count() <= Spyro2ModelWriter.MaxColours) return c => Q(c);
        }
        return c => fixedColours.Contains(c) ? c : ((byte)128, (byte)128, (byte)128);
    }

    /// <summary>A placed picture of a face: page and flags bytes, palette word, each corner's place and the picture's
    /// average colour.</summary>
    public sealed record Placed(byte Page, byte Flags, ushort Clut, (byte U, byte V)[] Uv, (byte, byte, byte) Average);

    /// <summary>Copies the textured faces' pictures and palettes into the level's empty texture memory (groups of
    /// overlapping texels on a page copied as one block, equal palettes shared), by face index.</summary>
    /// <para><paramref name="shrink"/> 2: each picture at half its size (every other texel across and down; for a level whose
    /// texture memory has no room left for them at their own size).</para>
    private static Dictionary<int, Placed> PlacePictures(IReadOnlyList<Spyro1Face> faces, byte[] source, Spyro2TextureSpace space, byte[] destVram, Spyro2PaletteStacks fade,
        string what, string dest, out int texels, out int palettes, int shrink, bool directColour)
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
            int flags = (f.Page >> 8 & 1) | (f.SemiTransparent ? 0x80 : 0);
            fields.Add(new(k, f.Page & 0xFF, flags, f.Clut, u, v));
        }
        var moved = fields.ToDictionary(f => f.Offset, f => (f.Page, f.Flags, U: (byte[])f.U.Clone(), V: (byte[])f.V.Clone(), f.Clut));
        // Each group of a page's overlapping texels is copied as one block; when no room that size is left, each face's own
        // texels are copied on their own (equal ones once), which fits the gaps a crowded level leaves.
        Dictionary<(int, int, int, int, int, int, int), (int X, int Y)> pieces = [];
        var clusters = directColour
            ? fields.GroupBy(f => f.Clut).SelectMany(group => Spyro2ObjectImport.Clusters(group.ToList()))
            : Spyro2ObjectImport.Clusters(fields);
        foreach (var cluster in clusters)
        {
            var first = cluster[0];
            if (first.PageX < 0) throw new InvalidDataException($"{what} can't come into {dest}: its pictures lie in the half of texture memory Spyro the Dragon shares between its levels, which the editor does not copy.");
            bool expand = directColour && first.Depth != 16;
            if (expand && first.ClutX < 0)
                throw new InvalidDataException($"{what} can't come into {dest}: its colours lie in the half of texture memory Spyro the Dragon shares between its levels.");
            Block(cluster, out int w0, out int h0);
            int depth = first.Depth, div = first.TexelsPerHalfword;
            int outputDiv = expand ? 1 : div;
            int pageSpan = Span(expand ? 16 : depth);
            List<List<Spyro2TextureField>> groups = space.Find(Shrunk(w0 * div, shrink, outputDiv), (h0 + shrink - 1) / shrink, pageSpan, 1) is null
                ? [.. cluster.Select(f => new List<Spyro2TextureField> { f })] : [cluster];
            foreach (var group in groups)
            {
                var picture = group[0];
                var (px, py) = (first.PageX, first.PageY);
                var (sx, sy) = Block(group, out int w, out int h);
                int umin = (sx - px) * div, vmin = sy - py;
                var key = (picture.Page, picture.Flags, sx, sy, w, h, expand ? picture.Clut : 0);
                int sw = Shrunk(w * div, shrink, outputDiv), sh = (h + shrink - 1) / shrink;
                if (!pieces.TryGetValue(key, out var spot))
                {
                    spot = space.Find(sw, sh, pageSpan, 1)
                        ?? throw new InvalidDataException($"{what} can't come into {dest}: {dest}'s texture memory has no room left for its pictures ({sw} x {sh} needed). Bring fewer kinds of objects, or ones that look simpler.");
                    if (shrink == 1 && !expand) space.Copy(source, sx, sy, spot.X, spot.Y, w, h);
                    else space.Copy(Shrink(source, px, py, umin, vmin, w * div, h, depth, shrink, spot,
                        expand ? (first.ClutX, first.ClutY) : null), spot.X, spot.Y, spot.X, spot.Y, sw, sh);
                    texels += sw * sh;
                    pieces[key] = spot;
                }
                int newPageX = spot.X / 64 * 64, newPageY = spot.Y / 256 * 256;
                int du = (spot.X - newPageX) * outputDiv, dv = spot.Y - newPageY;
                foreach (var f in group)
                {
                    var e = moved[f.Offset];
                    e.Page = (f.Page & (expand ? 0x60 : 0xE0)) | ((newPageX + 512) / 64 & 15) | (newPageY / 256 << 4);
                    if (expand)
                    {
                        e.Flags |= 1;
                        e.Clut = 0;
                    }
                    for (int k = 0; k < 4; k++)
                    {
                        int nu = du + (f.U[k] - umin) / shrink, nv = dv + (f.V[k] - vmin) / shrink;
                        if (nu is < 0 or > 255 || nv is < 0 or > 255) throw new InvalidDataException($"{what} can't come into {dest}: its pictures could not be placed in {dest}'s texture memory.");
                        e.U[k] = (byte)nu; e.V[k] = (byte)nv;
                    }
                    moved[f.Offset] = e;
                }
            }
        }
        foreach (var group in fields.Where(f => !directColour && f.Depth != 16).GroupBy(f => f.Clut))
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
            result[f.Offset] = new((byte)e.Page, (byte)e.Flags, (ushort)e.Clut, [.. Enumerable.Range(0, 4).Select(k => (e.U[k], e.V[k]))], Average(source, f));
        }
        return result;
    }

    private static int Span(int depth) => depth switch { 4 => 64, 8 => 128, _ => 256 };

    /// <summary>Reduces a model's triangles by merging nearby vertices. Animated models only merge vertices that stay close
    /// throughout the clip, so an overlapping limb in a closed pose can unfold without stretching the mesh.
    /// Surviving faces keep their material and texture coordinates. A focus region can use smaller clusters.</summary>
    internal static Spyro1Model Simpler(Spyro1Model m, int maxTriangles, bool keepMotion = false,
        Func<(int X, int Y, int Z), bool>? focus = null, int maxVertices = int.MaxValue,
        (int X, int Y, int Z)[]? referencePose = null)
    {
        var anim = m.Animations[0];
        var rest = referencePose ?? (keepMotion ? anim.Frames[^1] : anim.Frames[0]);
        var detailed = focus is null ? null : rest.Select(focus).ToArray();
        List<(Spyro1Corner A, Spyro1Corner B, Spyro1Corner C, Spyro1Face Face)> triangles = [];
        foreach (var f in anim.Faces)
        {
            var c = f.Corners;
            if (c.Length == 3)
            {
                triangles.Add((c[0], c[1], c[2], f));
                continue;
            }
            // Quads are stored as a strip. Keep both halves and use the source triangle winding.
            triangles.Add((c[0], c[2], c[1], f));
            triangles.Add((c[1], c[2], c[3], f));
        }
        int minX = rest.Min(v => v.X), maxX = rest.Max(v => v.X), minY = rest.Min(v => v.Y), maxY = rest.Max(v => v.Y), minZ = rest.Min(v => v.Z), maxZ = rest.Max(v => v.Z);
        double size = Math.Max(1, Math.Max(maxX - minX, Math.Max(maxY - minY, maxZ - minZ)));
        for (int cells = 64; cells >= 2; cells--)
        {
            double step = size / cells;
            Dictionary<(bool, int, int, int), List<int>> slots = [];
            bool CloseThroughout(int a, int b, double maxDistanceSquared)
            {
                foreach (var frame in anim.Frames)
                {
                    var x = frame[a];
                    var y = frame[b];
                    int dx = x.X - y.X, dy = x.Y - y.Y, dz = x.Z - y.Z;
                    if ((double)dx * dx + (double)dy * dy + (double)dz * dz > maxDistanceSquared) return false;
                }
                return true;
            }
            List<List<int>> members = [];
            int[] map = new int[rest.Length];
            for (int i = 0; i < rest.Length; i++)
            {
                bool detail = detailed?[i] == true;
                double cell = detail ? 0.43 * step : step;
                double maxDistanceSquared = 3 * cell * cell;
                var key = (detail, (int)Math.Floor((rest[i].X - minX) / cell), (int)Math.Floor((rest[i].Y - minY) / cell), (int)Math.Floor((rest[i].Z - minZ) / cell));
                if (!slots.TryGetValue(key, out var candidates)) slots[key] = candidates = [];
                int group = candidates.FirstOrDefault(s => !keepMotion || members[s].All(j => CloseThroughout(i, j, maxDistanceSquared)), -1);
                if (group < 0)
                {
                    group = members.Count;
                    candidates.Add(group);
                    members.Add([]);
                }
                members[group].Add(i);
                map[i] = group;
            }
            if (members.Count > maxVertices) continue;
            HashSet<(int, int, int)> seen = [];
            List<Spyro1Face> faces = [];
            foreach (var (a, b, c, face) in triangles)
            {
                int va = map[a.Vertex], vb = map[b.Vertex], vc = map[c.Vertex];
                if (va == vb || vb == vc || va == vc) continue;
                int[] sorted = [va, vb, vc];
                Array.Sort(sorted);
                if (!seen.Add((sorted[0], sorted[1], sorted[2]))) continue;
                Spyro1Corner Corner(Spyro1Corner corner, int vertex)
                {
                    if (face.Textured) return corner with { Vertex = vertex };
                    // Keep the gradients that distinguish features of an animated face.
                    static byte Shade(int v) => (byte)Math.Min(255, (v + 8) / 16 * 16);
                    if (keepMotion) return corner with { Vertex = vertex, R = Shade(corner.R), G = Shade(corner.G), B = Shade(corner.B) };
                    static byte Flat(int v) => (byte)Math.Min(255, v / 32 * 32 + 16);
                    return corner with { Vertex = vertex, R = Flat((a.R + b.R + c.R) / 3), G = Flat((a.G + b.G + c.G) / 3), B = Flat((a.B + b.B + c.B) / 3) };
                }
                faces.Add(face with { Corners = [Corner(a, va), Corner(b, vb), Corner(c, vc)] });
            }
            if (faces.Count > maxTriangles && cells > 2) continue;
            (int X, int Y, int Z)[] Reduce((int X, int Y, int Z)[] frame) => members.Select(g =>
                ((int)Math.Round(g.Average(i => frame[i].X)), (int)Math.Round(g.Average(i => frame[i].Y)), (int)Math.Round(g.Average(i => frame[i].Z)))).ToArray();
            var frames = keepMotion ? anim.Frames.Select(Reduce).ToArray() : [Reduce(rest)];
            return m with { Animations = [anim with { Frames = frames, FrameSounds = Enumerable.Repeat(-1, frames.Length).ToArray(), Faces = faces }] };
        }
        return m;
    }

    /// <summary>Halfwords across a block of <paramref name="texels"/> texels shrunk by <paramref name="shrink"/>.</summary>
    internal static int Shrunk(int texels, int shrink, int div) => ((texels + shrink - 1) / shrink + div - 1) / div;

    /// <summary>Resamples a texture at <paramref name="at"/>. With a source palette, store its 16-bit colours.
    /// Otherwise keep the source texel format.</summary>
    internal static byte[] Shrink(byte[] source, int px, int py, int umin, int vmin, int texelsWide, int rows, int depth,
        int shrink, (int X, int Y) at, (int X, int Y)? clut = null)
    {
        int div = depth switch { 4 => 4, 8 => 2, _ => 1 }, bits = 16 / div, mask = (1 << bits) - 1;
        ushort Half(int x, int y) => BinaryPrimitives.ReadUInt16LittleEndian(source.AsSpan((y * Spyro2TextureSpace.Side + x) * 2));
        int Texel(int u, int v) => Half(px + u / div, py + v) >> (u % div * bits) & mask;
        int outputDiv = clut.HasValue ? 1 : div;
        byte[] result = new byte[Spyro2TextureSpace.Side * Spyro2TextureSpace.Side * 2];
        int sw = (texelsWide + shrink - 1) / shrink, sh = (rows + shrink - 1) / shrink;
        for (int j = 0; j < sh; j++)
            for (int i = 0; i < sw; i++)
            {
                int t = Texel(umin + i * shrink, vmin + j * shrink);
                if (clut is { } palette) t = Half(palette.X + t, palette.Y);
                int x = at.X + i / outputDiv, y = at.Y + j, o = (y * Spyro2TextureSpace.Side + x) * 2;
                ushort h = BinaryPrimitives.ReadUInt16LittleEndian(result.AsSpan(o));
                BinaryPrimitives.WriteUInt16LittleEndian(result.AsSpan(o), (ushort)(h | t << (i % outputDiv * bits)));
            }
        return result;
    }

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
