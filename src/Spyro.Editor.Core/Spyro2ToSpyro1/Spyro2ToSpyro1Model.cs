using System.Buffers.Binary;
using Spyro.Editor.Core.Crash;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.Core.Spyro2ToSpyro1;

/// <summary>A face of a Spyro 2 model on its way into Spyro the Dragon: corners (perimeter order, counter-clockwise seen
/// from the side it shows), corner colours, both sides drawn or not, its texture, and whether the game lights it from its
/// normal (no colours of its own: <see cref="Spyro2StaticFace.Lit"/>).</summary>
public sealed record Spyro2ShapeFace(int[] Vertices, (byte R, byte G, byte B)[] Colours, bool TwoSided, YotdTexture? Texture, bool Lit)
{
    /// <summary>How much nearer than it is it counts when the faces are put in order (<see cref="YotdFace.Nearer"/>): eyes lie flat on the skin.</summary>
    public int Nearer { get; init; }
}

/// <summary>A Spyro 2 model as frames and faces: per animation its frames (every vertex, the game's model axes x forward,
/// y right, z down, world units), and the faces every frame draws.</summary>
public sealed record Spyro2Shape(string Name, IReadOnlyList<IReadOnlyList<(int X, int Y, int Z)[]>> Animations, IReadOnlyList<Spyro2ShapeFace> Faces)
{
    /// <summary>One part of a static model: one animation of one frame.</summary>
    public static Spyro2Shape Static(string name, Spyro2StaticPart part) =>
        new(name, [[part.Vertices.ToArray()]], [.. part.Faces.Select(f => new Spyro2ShapeFace(f.Vertices, f.Colours, f.Mode == 1, f.Texture, f.Lit))]);

    /// <summary>Animations of an animated model (Year of the Dragon's layout); all of them must draw the same faces.</summary>
    public static Spyro2Shape Animated(string name, IReadOnlyList<YotdAnimation> source, IReadOnlyList<int> pick)
    {
        if (pick.Count == 0 || pick.Any(i => i < 0 || i >= source.Count)) throw new ArgumentException("Choose animations of the model.");
        var faces = source[pick[0]].Faces;
        if (pick.Any(i => source[i].Faces.Count != faces.Count))
            throw new InvalidDataException($"{name}'s animations draw different faces; a Spyro the Dragon object draws one set.");
        return new(name, [.. pick.Select(i => (IReadOnlyList<(int, int, int)[]>)source[i].Frames.ToArray())],
            [.. faces.Select(f => new Spyro2ShapeFace(f.Vertices, f.Colours, f.TwoSided, f.Texture, false) { Nearer = f.Nearer })]);
    }

    public int VertexCount => Animations[0][0].Length;
}

/// <summary>Converts Spyro 2 models into Spyro the Dragon object packages (<see cref="CrashSpyroModel.Package"/>, the format
/// of the game's own animated objects, as the Year of the Dragon creatures are): same axes and world units, quads split
/// into triangles, one-sided triangles turned round (Spyro the Dragon's object renderer keeps the other turn as the front),
/// pictures moved into a donor level's texture image (<see cref="Spyro2PictureSheet"/>), stored coordinates kept within
/// <see cref="StoredLimit"/> (the object renderer's depth table has no bound check).</summary>
public static class Spyro2ToSpyro1Model
{
    public const int StoredLimit = YearOfTheDragonSpyroModel.StoredLimit, LargeStoredLimit = 1000;

    /// <summary>What the package must match in its donor (the Spyro the Dragon object whose behaviour it takes): the
    /// number of frames of each of the donor's animations (its code switches among them and may wait for a last frame),
    /// each animation's speed byte (header +0xC) and the donor's 16 sound slots (its code plays them by number).</summary>
    public sealed record Donor(IReadOnlyList<int> FrameCounts, IReadOnlyList<byte> Speeds, byte[] SoundSlots)
    {
        /// <summary>The donor's collision block (package +0x14 onward to its end), or null when it has none.</summary>
        public byte[]? Collision { get; init; }
        /// <summary>Reads them from a Spyro the Dragon animated package.</summary>
        public static Donor Of(byte[] package)
        {
            int n = BinaryPrimitives.ReadInt32LittleEndian(package);
            if (n is < 1 or > 64) throw new InvalidDataException("The donor's model is not an animated Spyro the Dragon model.");
            List<int> frames = []; List<byte> speeds = [];
            for (int a = 0; a < n; a++)
            {
                int h = BinaryPrimitives.ReadInt32LittleEndian(package.AsSpan(0x38 + 4 * a));
                if (h <= 0 || h + 0x24 > package.Length) { frames.Add(1); speeds.Add(64); continue; }
                frames.Add(Math.Max(1, (int)BinaryPrimitives.ReadUInt16LittleEndian(package.AsSpan(h))));
                speeds.Add(package[h + 0xC]);
            }
            uint trailer = BinaryPrimitives.ReadUInt32LittleEndian(package.AsSpan(0x14));
            int at = (int)(trailer & 0x7FFFFFFF);
            byte[]? collision = trailer != 0 && at > 0 && at < package.Length ? package.AsSpan(at).ToArray() : null;
            return new(frames, speeds, package.AsSpan(4, 16).ToArray()) { Collision = collision };
        }
    }

    /// <param name="pick">For each of the donor's animations, the shape's animation it plays (frames resampled to the
    /// donor's count, so the donor's code sees the frame numbers it expects).</param>
    /// <param name="size">Scale on the shape's coordinates into Spyro the Dragon's world units (an animated Spyro 2 model's
    /// are world units already: 1; a static one's are half world units: <see cref="Spyro2IntoSpyro1.Spyro2DrawScale"/>).</param>
    /// <param name="litColour">The colour of faces the game lights from their normal (a gem's value colour).</param>
    /// <param name="maxFrames">The most frames of a Spyro 2 animation kept (evenly spaced, each shown for its share of the
    /// donor's frames): the game's level memory is small.</param>
    /// <param name="keepOrigin">Keep the model's own origin (a broken piece spins about its middle) rather than standing it
    /// on the ground.</param>
    /// <param name="donorCollision">Keep the donor's own collision block (a creature's hit and contact shapes) instead of
    /// one capsule round the model (a container: Spyro stands on its top and breaks it where it is drawn).</param>
    /// <param name="frameSounds">For each of the donor's animations, the sound slot each of its frames plays (-1 none).</param>
    /// <param name="timed">For each of the donor's animations, the poses and speed it takes instead (<see cref="BroughtMoves"/>:
    /// a creature whose behaviour code reads its own poses' numbers); a pose that reaches under the ground stands on it.</param>
    /// <param name="hidesParts">Donor animations whose shape animation hides a part on purpose (<see cref="CrashSpyroModel.Animation.HidesParts"/>).</param>
    public static CrashSpyroModel.Result Build(Spyro2Shape shape, Donor donor, IReadOnlyList<int> pick, Spyro2PictureSheet sheet,
        double size = 1, (byte R, byte G, byte B)? litColour = null, bool collision = true, bool donorCollision = false, int maxFrames = 255,
        bool keepOrigin = false, IReadOnlyList<int>? hidesParts = null, bool packStaticQuads = false, IReadOnlyList<int[]>? frameSounds = null)
        => Build(shape, donor, pick, sheet, null, size, litColour, collision, donorCollision, maxFrames, keepOrigin, hidesParts, packStaticQuads, frameSounds);

    internal static CrashSpyroModel.Result Build(Spyro2Shape shape, Donor donor, IReadOnlyList<int> pick, Spyro2PictureSheet sheet, IReadOnlyList<BroughtTimed>? timed,
        double size = 1, (byte R, byte G, byte B)? litColour = null, bool collision = true, bool donorCollision = false, int maxFrames = 255,
        bool keepOrigin = false, IReadOnlyList<int>? hidesParts = null, bool packStaticQuads = false, IReadOnlyList<int[]>? frameSounds = null)
    {
        if (timed is not null) donor = donor with { FrameCounts = [.. timed.Select(t => t.Frames.Count)], Speeds = [.. timed.Select(t => t.Rate)] };
        if (pick.Count != donor.FrameCounts.Count || pick.Any(i => i < 0 || i >= shape.Animations.Count))
            throw new ArgumentException("One shape animation per donor animation.");
        var first = timed?[0].Frames[0] ?? shape.Animations[pick[0]][0];
        // Feet on the ground: the lowest point of the first frame (z down) is the origin's height or above.
        double ground = keepOrigin ? 0 : Math.Max(0, first.Max(p => p.Z));
        var world = pick.Select((s, a) =>
        {
            if (timed is not null)
                return timed[a].Frames.Select(fr => (Frame: fr, Low: Math.Max(ground, fr.Max(p => p.Z))))
                    .Select(f => f.Frame.Select(p => (X: p.X * size, Y: p.Y * size, Z: (p.Z - f.Low) * size)).ToArray()).ToArray();
            var all = shape.Animations[s];
            int want = donor.FrameCounts[a];
            // At most maxFrames of the source's frames, evenly spaced (memory: each kept frame is stored once).
            int keep = Math.Max(1, Math.Min(Math.Min(all.Count, want), maxFrames));
            var source = Enumerable.Range(0, keep).Select(k => all[keep == 1 ? 0 : (int)Math.Round(k * (all.Count - 1) / (double)(keep - 1))]).ToArray();
            return Enumerable.Range(0, want).Select(f => source[source.Length == 1 ? 0 : Math.Min(source.Length - 1, f * source.Length / want)])
                .Select(fr => fr.Select(p => (X: p.X * size, Y: p.Y * size, Z: (p.Z - ground) * size)).ToArray()).ToArray();
        }).ToArray();
        sheet.Plan(shape.Faces.Where(f => f.Texture is { SeeThrough: false }).Select(f => f.Texture!));
        var lit = litColour ?? ((byte)150, (byte)150, (byte)150);
        // A fixed light from above, a little in front and to the right (model axes, z down).
        double lx = 0.35, ly = 0.3, lz = -0.89;
        List<CrashSpyroModel.Triangle> triangles = [];
        foreach (var face in shape.Faces)
        {
            if (face.Texture is { SeeThrough: true }) continue;   // Spyro the Dragon's objects draw opaque
            if (face.Vertices.Any(v => v < 0 || v >= first.Length)) continue;
            int[][] parts = face.Vertices.Length == 3 ? [[0, 1, 2]] : [[0, 1, 2], [0, 2, 3]];
            (byte, byte, byte)[] colours = face.Colours;
            if (face.Lit)
            {
                var (a, b, c) = (first[face.Vertices[0]], first[face.Vertices[1]], first[face.Vertices[2]]);
                double ux = b.X - a.X, uy = b.Y - a.Y, uz = b.Z - a.Z, wx = c.X - a.X, wy = c.Y - a.Y, wz = c.Z - a.Z;
                double nx = uy * wz - uz * wy, ny = uz * wx - ux * wz, nz = ux * wy - uy * wx, len = Math.Sqrt(nx * nx + ny * ny + nz * nz);
                double shade = len == 0 ? 0.7 : 0.45 + 0.6 * Math.Max(0, (nx * lx + ny * ly + nz * lz) / len);
                var tone = (Clamp(lit.R * shade), Clamp(lit.G * shade), Clamp(lit.B * shade));
                colours = [.. face.Vertices.Select(_ => tone)];
            }
            foreach (var part in parts)
            {
                int[] k = face.TwoSided ? part : [part[0], part[2], part[1]];
                byte[]? field = null; (byte, byte, byte) average = (128, 128, 128);
                if (face.Texture is { } t) (field, average) = sheet.Field(t, k);
                triangles.Add(new([.. k.Select(i => face.Vertices[i])], [.. k.Select(i => colours[i])], face.TwoSided, field, average) { Nearer = face.Nearer });
            }
        }
        var meta = pick.Select((s, a) => new CrashSpyroModel.Animation($"{shape.Name} {s}", donor.Speeds[a] <= 32,
            frameSounds == null ? null : [.. frameSounds[a].Select((slot, f) => (Frame: f, Slot: slot)).Where(x => x.Slot >= 0)], HidesParts: hidesParts?.Contains(a) == true)).ToArray();
        bool own = donorCollision && donor.Collision != null;
        CrashSpyroModel.Result result;
        // Within +-512 stored units like the Year of the Dragon creatures; a taller model (a lamp post) within the +-1000
        // the game's own models and the Crash enemies keep (its animation's depth range is widened to hold it).
        try { result = CrashSpyroModel.Package(shape.Name, meta, world, triangles, collision && !own, [.. donor.SoundSlots], sheet.Vram, StoredLimit, shareFrames: true, packStaticQuads: packStaticQuads); }
        catch (InvalidDataException) { result = CrashSpyroModel.Package(shape.Name, meta, world, triangles, collision && !own, [.. donor.SoundSlots], sheet.Vram, LargeStoredLimit, shareFrames: true, packStaticQuads: packStaticQuads); }
        byte[] p = result.Package;
        if (own)
        {
            int at = (p.Length + 3) & ~3;
            byte[] withCollision = new byte[at + donor.Collision!.Length];
            p.CopyTo(withCollision, 0); donor.Collision.CopyTo(withCollision, at);
            BinaryPrimitives.WriteUInt32LittleEndian(withCollision.AsSpan(0x14), 0x80000000u | (uint)at);
            result = result with { Package = withCollision };
            p = withCollision;
        }
        // The donor's speeds exactly (its code times things by them).
        for (int a = 0; a < pick.Count; a++) p[BinaryPrimitives.ReadInt32LittleEndian(p.AsSpan(0x38 + 4 * a)) + 0xC] = donor.Speeds[a];
        return result;
    }

    private static byte Clamp(double v) => (byte)Math.Clamp(Math.Round(v), 0, 255);

    /// <summary>Spyro the Dragon's own gem as the game draws it (height, width; world units), used when the donor's gem
    /// model can't be read: its five shared gem models (0x53-0x57) are the one shape, 128 high and 182 across.</summary>
    public static readonly (int H, int W) Spyro1GemSize = (128, 182);

    /// <summary>The size a gem of another game is drawn at in Spyro the Dragon: the host's own gem's (the owner, 2026-11-24:
    /// "resized to match", so every gem of a level looks alike). <paramref name="part"/>: the other game's gem cut (stored
    /// half world units, as Spyro 2 and Year of the Dragon keep and draw them at twice); <paramref name="donorPackage"/>: the
    /// Spyro the Dragon gem whose row it takes (its shared still model). Returns the <see cref="ShineGem"/> size (world
    /// units per stored unit) at which the cut is as big as that gem: the same mean of height and width.</summary>
    public static double HostGemSize(Spyro2StaticPart part, byte[]? donorPackage)
    {
        (int H, int W) host = Spyro1GemSize;
        if (donorPackage is not null)
        {
            try { host = Extent(Spyro2.Spyro1Models.Read(donorPackage).Animations[0].Frames[0]); }
            catch (InvalidDataException) { }
        }
        // As the shine model keeps it: the part's lower half is flattened to its middle (ShineGem), at twice its stored size.
        var own = Extent([.. part.Vertices.Select(p => (p.X * 2, p.Y * 2, Math.Min(p.Z, 0) * 2))]);
        return Spyro2IntoSpyro1.Spyro2DrawScale * Math.Sqrt((double)host.H * host.W) / Math.Sqrt(Math.Max(1.0, (double)own.H * own.W));
    }

    /// <summary>A model frame's height (z) and width (the larger of x and y), world units.</summary>
    public static (int H, int W) Extent(IReadOnlyCollection<(int X, int Y, int Z)> frame) =>
        frame.Count == 0 ? (0, 0) : (frame.Max(v => v.Z) - frame.Min(v => v.Z), Math.Max(frame.Max(v => v.X) - frame.Min(v => v.X), frame.Max(v => v.Y) - frame.Min(v => v.Y)));

    /// <summary>A Spyro 2 gem cut as a Spyro the Dragon gem model: the game's simple model with shine faces, the form of
    /// its own five gems (USA shared models 0x53-0x57: a negative header word, byte 0 the vertex count, byte 1 the face
    /// count, byte 2 the reach around the middle of the gem; +4 the vertices, three signed bytes each, x, y, z down, at half
    /// world units; +8 a colour table the shine faces do not read; +0xC the faces: a word of four 7-bit corners at bits
    /// 23, 16, 9 and 2 (a triangle repeats its third) with mode 3 in bits 0-1, and the face's outward normal as signed
    /// bytes at bits 24, 16 and 8). The renderer lights each face from its normal in the colour the gem's row names (+0x4F,
    /// the colour of its value) and glints, so a Spyro 2 gem of a value shines as the Spyro the Dragon gem of that value
    /// does. Corners run the other way round from Spyro 2's (the game's own gems' faces turn so).
    /// <paramref name="size"/>: world units per stored unit of the part (Spyro 2 draws its static models at
    /// <see cref="Spyro2IntoSpyro1.Spyro2DrawScale"/>, so a Spyro 2 gem's stored half world units are the simple model's own).</summary>
    public static byte[] ShineGem(Spyro2StaticPart part, double size = Spyro2IntoSpyro1.Spyro2DrawScale)
    {
        double k = size / 2;   // the simple model's vertices are half world units
        var v = part.Vertices.Select(p => (X: (int)Math.Round(p.X * k), Y: (int)Math.Round(p.Y * k), Z: (int)Math.Round(Math.Min(p.Z, 0) * k))).ToArray();
        if (v.Length is < 3 or > 127) throw new InvalidDataException("A gem model has 3 to 127 vertices.");
        if (v.Any(p => Math.Abs(p.X) > 127 || Math.Abs(p.Y) > 127 || Math.Abs(p.Z) > 127)) throw new InvalidDataException("The gem is too large for the game's gem model.");
        List<(int A, int B, int C, int Nx, int Ny, int Nz)> faces = [];
        foreach (var f in part.Faces)
        {
            int[][] parts = f.Vertices.Length == 3 ? [[0, 1, 2]] : [[0, 1, 2], [0, 2, 3]];
            foreach (var t in parts)
            {
                var (a, b, c) = (part.Vertices[f.Vertices[t[0]]], part.Vertices[f.Vertices[t[1]]], part.Vertices[f.Vertices[t[2]]]);
                double ux = b.X - a.X, uy = b.Y - a.Y, uz = b.Z - a.Z, wx = c.X - a.X, wy = c.Y - a.Y, wz = c.Z - a.Z;
                double nx = uy * wz - uz * wy, ny = uz * wx - ux * wz, nz = ux * wy - uy * wx, len = Math.Sqrt(nx * nx + ny * ny + nz * nz);
                if (len == 0) continue;
                faces.Add((f.Vertices[t[0]], f.Vertices[t[2]], f.Vertices[t[1]], (int)Math.Round(nx / len * 127), (int)Math.Round(ny / len * 127), (int)Math.Round(nz / len * 127)));
            }
        }
        if (faces.Count is 0 or > 255) throw new InvalidDataException("A gem model has 1 to 255 faces.");
        double mid = (v.Min(p => p.Z) + v.Max(p => p.Z)) / 2.0;
        int reach = (int)Math.Ceiling(v.Max(p => Math.Sqrt(p.X * p.X + p.Y * p.Y + (p.Z - mid) * (p.Z - mid)))) + 2;
        int vertexStart = 16, rgbStart = (vertexStart + 3 * v.Length + 3) & ~3, faceStart = rgbStart + 4 * (v.Length + 1);
        byte[] p = new byte[faceStart + 8 * faces.Count + 8];
        p[0] = (byte)v.Length; p[1] = (byte)faces.Count; p[2] = (byte)Math.Min(127, reach); p[3] = 0xFF;
        BinaryPrimitives.WriteInt32LittleEndian(p.AsSpan(4), vertexStart);
        BinaryPrimitives.WriteInt32LittleEndian(p.AsSpan(8), rgbStart);
        BinaryPrimitives.WriteInt32LittleEndian(p.AsSpan(12), faceStart);
        for (int i = 0; i < v.Length; i++) { p[16 + 3 * i] = (byte)(sbyte)v[i].X; p[17 + 3 * i] = (byte)(sbyte)v[i].Y; p[18 + 3 * i] = (byte)(sbyte)v[i].Z; }
        for (int i = 0; i <= v.Length; i++) BinaryPrimitives.WriteUInt32LittleEndian(p.AsSpan(rgbStart + 4 * i), 0x007F7F7F);
        for (int f = 0; f < faces.Count; f++)
        {
            var (a, b, c, nx, ny, nz) = faces[f];
            BinaryPrimitives.WriteUInt32LittleEndian(p.AsSpan(faceStart + 8 * f), (uint)(a << 23 | b << 16 | c << 9 | c << 2 | 3));
            BinaryPrimitives.WriteUInt32LittleEndian(p.AsSpan(faceStart + 8 * f + 4), (uint)((byte)(sbyte)nx << 24 | (byte)(sbyte)ny << 16 | (byte)(sbyte)nz << 8));
        }
        return p;
    }
}
