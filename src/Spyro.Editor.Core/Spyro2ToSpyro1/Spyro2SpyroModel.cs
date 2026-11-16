using System.Buffers.Binary;
using System.Security.Cryptography;
using Spyro.Editor.Core.Crash;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.Core.Spyro2ToSpyro1;

/// <summary>Spyro 2's own Spyro (Spyro 2: Ripto's Rage! USA), read from the user's disc, for drawing him in Spyro the Dragon
/// (<see cref="Exporting.NativeSpyroLook"/>).
/// <list type="bullet">
/// <item>WAD entry 0 holds his package at 0x800 (the game's model table entry 0, 0x80068C94): the animation count (62), 16
/// sound-slot bytes, +0x38 the shared data block, +0x3C one animation header offset per animation id (-1: the animation is
/// a level's own piece). The setup at 0x8001C510 adds the data block to each header's +4, +8, +0xC and +0x10.</item>
/// <item>A level carries the animations it needs beyond those (swimming 40-44 in the water levels, flying, ...) at the start
/// of its data entry's sub-file 2: items [id][length][header and data], ended by -1. A piece's +4 and +0x10 count from the
/// end of its frame records, +8 and +0xC from the package's data block (the faces and colours every animation shares).</item>
/// <item>An animation header: frames (byte 0), colours (byte 1, 82), body vertices (byte 2, 115), all vertices (byte 3, 230);
/// +4 the base vertices (a word each, x in bits 21-31, y 10-20, z/2... as the object decoder's), +8 the faces, +0xC the
/// colours, +0x10 the frame data; then 20 bytes a frame: a word (stream offset in bits 0-15; bits 16 and 17: the body's and
/// the head's first vertex is a 16-bit word), a word (the body's lookup bytes at bits 10-19, the head's stream at bits
/// 0-9 and its lookup bytes at 20-31, all from the frame's stream offset), the neck (x bits 21-31, y 10-20, z 0-9 doubled,
/// the head's origin on the body) and eight bytes of shadow. The renderer (0x80041DBC) decodes the body and the head with
/// the object models' vertex coding (lookup bytes into the step table 0x80062674, 16-bit steps and absolute escapes) and
/// may play another animation on the head; here the head plays the body's, at the neck. An absolute vertex keeps its z in
/// bits 1-11 of its first halfword at 1 unit (the object models' coding reads bits 2-11 at 2 units).</item>
/// <item>Faces: a halfword length, then 20 bytes each: four corner bytes (a triangle repeats its first), a word of four colour
/// indices laid out as the object faces' (no flags), and a 12-byte texture field: every face is textured, on page
/// 0x1F (x 960-1023, y 256-511, 4-bit) with palettes in rows 257-262, the same in every level's texture memory.</item>
/// <item>Axes as the object models': x forward, y, z down; drawn at 3/4 size (0xC00 scale): <see cref="Size"/>.</item>
/// </list></summary>
public sealed class Spyro2SpyroModel
{
    public const int PackageEntry = 0, PackageOffset = 0x800, PackageBytes = 0x227B4 - 0x800;
    public const string PackageSha256 = "eda03fafacc56bb629746f1df4e3edc50e541877379e4c6d7bee23a8e690f294";
    public const int BodyVertices = 115, Vertices = 230, Colours = 82, AnimationIds = 62;
    /// <summary>The game draws its Spyro at 3/4 of his model's size.</summary>
    public const double Size = 0.75;
    /// <summary>Spyro 2's animation ids the look uses, by what they show (the game's movement state numbers, which its
    /// animations share).</summary>
    public const int Idle = 0, Hover = 17, Dive = 40, UnderwaterIdle = 41, Dash = 42, SurfaceSwim = 43, SurfaceIdle = 44;
    /// <summary>The water level whose pieces hold the swimming (Idol Springs: 40-44).</summary>
    public const int SwimmingLevel = 2;
    /// <summary>The levels whose pieces hold the moves the look shows (Idol Springs first, for his pictures and the swims):
    /// Summer Forest (18, 19, 38), Glimmer (26, 32, the flying 33-35), Colossus (9, 27, 29), Aquaria Towers (8, 36), Crush's
    /// Dungeon (28) and Crystal Glacier (30).</summary>
    public static readonly int[] MoveLevels = [SwimmingLevel, 0, 1, 3, 5, 8, 11];

    private readonly byte[] _package;
    private readonly int _data;
    private readonly uint[] _shift;
    private readonly Dictionary<int, (byte[] Buffer, int Header, int After)> _pieces = [];

    /// <summary>The faces every animation draws (corners in perimeter order, counter-clockwise seen from the side they
    /// show, as the object models' reader gives them).</summary>
    public IReadOnlyList<YotdFace> Faces { get; }
    /// <summary>The right half of texture memory of the level his pictures came from (x 512-1023, 512 rows).</summary>
    public byte[] Vram { get; }

    private Spyro2SpyroModel(byte[] package, uint[] shift, byte[] vram)
    {
        _package = package; _shift = shift; Vram = vram;
        _data = checked((int)BinaryPrimitives.ReadUInt32LittleEndian(package.AsSpan(0x38)));
        Faces = ReadFaces();
    }

    /// <summary>His package from the user's disc, with the pieces of <paramref name="pieceLevels"/> (level indices in WAD
    /// order; the first also gives his pictures).</summary>
    public static Spyro2SpyroModel Read(Spyro2Disc disc, params int[] pieceLevels)
    {
        byte[] entry = disc.WadEntry(PackageEntry);
        if (entry.Length < PackageOffset + PackageBytes) throw new InvalidDataException("Spyro 2's first file is too short to hold Spyro.");
        byte[] package = entry.AsSpan(PackageOffset, PackageBytes).ToArray();
        if (Convert.ToHexStringLower(SHA256.HashData(package)) != PackageSha256)
            throw new InvalidDataException("Spyro 2's Spyro differs from the USA release.");
        var levels = Spyro2Levels.All;
        int pictures = pieceLevels.Length > 0 ? pieceLevels[0] : SwimmingLevel;
        byte[] Data(int index) => Spyro2Levels.ReadEntry(disc, levels[index]);
        byte[] first = Data(pictures);
        var subs = Spyro2LevelData.Subfile(first, levels[pictures].Name);
        byte[] vram = first.AsSpan(subs[0].Offset, Spyro2LevelData.VramBytes).ToArray();
        var model = new Spyro2SpyroModel(package, Spyro2Models.ShiftTable(disc.Executable()), vram);
        foreach (int level in pieceLevels.Distinct())
            model.AddPieces(level == pictures ? first : Data(level), levels[level].Name);
        return model;
    }

    /// <summary>From parts already read (tests): the package (entry 0 from 0x800), the step table and a level's data entry.</summary>
    public static Spyro2SpyroModel FromParts(byte[] package, uint[] shift, byte[] levelEntry, string levelName)
    {
        var subs = Spyro2LevelData.Subfile(levelEntry, levelName);
        var model = new Spyro2SpyroModel(package, shift, levelEntry.AsSpan(subs[0].Offset, Spyro2LevelData.VramBytes).ToArray());
        model.AddPieces(levelEntry, levelName);
        return model;
    }

    private void AddPieces(byte[] levelEntry, string name)
    {
        var subs = Spyro2LevelData.Subfile(levelEntry, name);
        byte[] block = levelEntry.AsSpan(subs[2].Offset, subs[2].Size).ToArray();
        int at = 0;
        while (true)
        {
            if (at + 8 > block.Length) throw new InvalidDataException($"{name}'s Spyro pieces have no end.");
            int id = BinaryPrimitives.ReadInt32LittleEndian(block.AsSpan(at));
            if (id == -1) break;
            int length = BinaryPrimitives.ReadInt32LittleEndian(block.AsSpan(at + 4));
            if (id is < 0 or >= AnimationIds || length < 0x14 || at + 8 + length > block.Length)
                throw new InvalidDataException($"{name}'s Spyro piece {id} is not laid out as the game's.");
            int h = at + 8;
            if (block[h + 2] == BodyVertices && block[h + 3] == Vertices && block[h + 1] == Colours && block[h] > 0)
                _pieces.TryAdd(id, (block, h, h + 0x14 + 20 * block[h]));
            at = h + length;
        }
    }

    /// <summary>The animation ids this reader can give (his own and the pieces read).</summary>
    public IReadOnlyList<int> Available =>
        [.. Enumerable.Range(0, AnimationIds).Where(i => _pieces.ContainsKey(i) || ResidentHeader(i) >= 0)];

    private int ResidentHeader(int id)
    {
        int count = BinaryPrimitives.ReadInt32LittleEndian(_package);
        if (id < 0 || id >= count) return -1;
        int offset = BinaryPrimitives.ReadInt32LittleEndian(_package.AsSpan(0x3C + 4 * id));
        return offset == -1 ? -1 : offset;
    }

    /// <summary>Every frame of animation <paramref name="id"/>: 230 vertices, the head on the body at its neck, in the model's
    /// own units and axes (x forward, y, z down).</summary>
    public IReadOnlyList<(int X, int Y, int Z)[]> Frames(int id)
    {
        byte[] buf; int h, baseOf, streamOf;
        if (_pieces.TryGetValue(id, out var piece)) { buf = piece.Buffer; h = piece.Header; baseOf = streamOf = piece.After; }
        else if (ResidentHeader(id) is int r and >= 0) { buf = _package; h = r; baseOf = streamOf = _data; }
        else throw new InvalidDataException($"Spyro 2's animation {id} was not read (it belongs to a level's own pieces).");
        if (buf[h + 2] != BodyVertices || buf[h + 3] != Vertices) throw new InvalidDataException($"Spyro 2's animation {id} is not laid out as his others.");
        int frames = buf[h];
        int vertices = baseOf + checked((int)BinaryPrimitives.ReadUInt32LittleEndian(buf.AsSpan(h + 4)));
        int stream = streamOf + checked((int)BinaryPrimitives.ReadUInt32LittleEndian(buf.AsSpan(h + 0x10)));
        List<(int X, int Y, int Z)[]> result = [];
        for (int f = 0; f < frames; f++)
        {
            int r = h + 0x14 + 20 * f;
            uint w0 = BinaryPrimitives.ReadUInt32LittleEndian(buf.AsSpan(r)), w1 = BinaryPrimitives.ReadUInt32LittleEndian(buf.AsSpan(r + 4));
            uint neckWord = BinaryPrimitives.ReadUInt32LittleEndian(buf.AsSpan(r + 8));
            int lo = (int)(w0 & 0xFFFF);
            var body = Decode(buf, vertices, stream + lo, stream + lo + (int)((w1 >> 10) & 0x3FF), ((w0 >> 16) & 1) != 0, BodyVertices);
            var head = Decode(buf, vertices + 4 * BodyVertices, stream + lo + (int)(w1 & 0x3FF), stream + lo + (int)(w1 >> 20), ((w0 >> 17) & 1) != 0,
                Vertices - BodyVertices);
            var neck = Neck(neckWord);
            result.Add([.. body, .. head.Select(p => (p.X + neck.X, p.Y + neck.Y, p.Z + neck.Z))]);
        }
        return result;
    }

    /// <summary>The head's origin on the body: x in bits 21-31, y in 10-20, z in 0-9 (doubled), with the vertex coding's
    /// signs (y and z count the other way).</summary>
    internal static (int X, int Y, int Z) Neck(uint w)
    {
        int x = (int)w >> 21, y = (int)(w << 11) >> 21, z = (int)(w << 22) >> 21;
        return (x, -y, -z);
    }

    /// <summary>The object models' vertex decoding (as <see cref="YearOfTheDragonModels"/>'s, the game's 0x800418C8): per
    /// vertex its base step plus a step from the table picked by a lookup byte, or a 16-bit step, or a 32-bit absolute
    /// position; bit 0 of each says whether the next vertex is a 16-bit word.</summary>
    private (int X, int Y, int Z)[] Decode(byte[] buf, int basePtr, int stream, int look, bool explicitNext, int count)
    {
        int x = 0, y = 0, z = 0;
        var result = new (int, int, int)[count];
        for (int i = 0; i < count; i++)
        {
            uint p = BinaryPrimitives.ReadUInt32LittleEndian(buf.AsSpan(basePtr + 4 * i));
            if (!explicitNext)
            {
                byte l = buf[look++];
                explicitNext = (l & 1) != 0;
                uint t = unchecked(_shift[(l >> 1) & 0x7F] + p);
                x += (int)t >> 21; y -= (int)(t << 11) >> 21; z -= (int)(t << 22) >> 21;
            }
            else
            {
                int d = BinaryPrimitives.ReadInt16LittleEndian(buf.AsSpan(stream)); stream += 2;
                explicitNext = (d & 1) != 0;
                if ((d & 2) != 0)
                {
                    int e = BinaryPrimitives.ReadInt16LittleEndian(buf.AsSpan(stream)); stream += 2;
                    // Spyro's own decoder (0x800418C8; his renderer 0x80041DBC the same) keeps an absolute z in bits 1-11, at
                    // 1 unit: half of what the object models' coding gives (read that way he stretched tall).
                    z = d << 20 >> 21;
                    y = (e << 26 >> 21) | ((d & 0xF000) >> 11);
                    x = e >> 5;
                }
                else
                {
                    x += d >> 9; y -= d << 21 >> 25; z -= (d << 26 >> 27) << 2;
                    x += (int)p >> 21; y -= (int)(p << 11) >> 21; z -= (int)(p << 22) >> 21;
                }
            }
            result[i] = (x, y, z);
        }
        return result;
    }

    private List<YotdFace> ReadFaces()
    {
        int at = _data, length = BinaryPrimitives.ReadUInt16LittleEndian(_package.AsSpan(at));
        int colours = _data + 0x1710;
        if (length % 20 != 0 || at + 4 + length != colours) throw new InvalidDataException("Spyro 2's Spyro faces are not laid out as expected.");
        (byte, byte, byte) Colour(int i)
        {
            if (i >= Colours) i = Colours - 1;
            uint c = BinaryPrimitives.ReadUInt32LittleEndian(_package.AsSpan(colours + 4 * i));
            return ((byte)c, (byte)(c >> 8), (byte)(c >> 16));
        }
        List<YotdFace> result = [];
        for (int p = at + 4; p < at + 4 + length; p += 20)
        {
            uint idx = BinaryPrimitives.ReadUInt32LittleEndian(_package.AsSpan(p)), e = BinaryPrimitives.ReadUInt32LittleEndian(_package.AsSpan(p + 4));
            int i0 = (int)(idx & 0xFF), i1 = (int)(idx >> 8 & 0xFF), i2 = (int)(idx >> 16 & 0xFF), i3 = (int)(idx >> 24);
            int c0 = (int)(e >> 10 & 0x7F), c1 = (int)(e >> 17 & 0x7F), c2 = (int)(e >> 24 & 0x7F), c3 = (int)(e >> 3 & 0x7F);
            bool triangle = i0 == i1;
            var b = _package.AsSpan(p + 8, 12);
            (int U, int V)[] uv = [(b[0], b[1]), (b[4], b[5]), (b[8], b[9]), (b[10], b[11])];
            int clut = b[2] | b[3] << 8, page = b[6], flags = b[7];
            (int V, int C, int T)[] corners = [(i3, c2, 0), (i2, c1, 1), (i1, c0, 2), (i0, c3, 3)];
            // Unlike the object faces, a triangle's fourth colour index is a colour like the others (no sprite or two-sided
            // flags): his renderer draws every face as a polygon, one-sided.
            var order = triangle ? new[] { corners[2], corners[1], corners[0] } : [corners[0], corners[1], corners[3], corners[2]];
            if (order.Any(c => c.V >= Vertices)) throw new InvalidDataException("A Spyro 2 Spyro face names a vertex he does not have.");
            var texture = new YotdTexture(page, flags, (clut & 0x3F) * 16, clut >> 6 & 0x1FF, [.. order.Select(c => uv[c.T])]);
            result.Add(new([.. order.Select(c => c.V)], [.. order.Select(c => Colour(c.C))], false, texture));
        }
        return result;
    }

    /// <summary>A corner's colour without pictures: its picture's texel at the corner (a little inside it), lit by the corner's
    /// own colour as the game lights textures (128 = as painted); a see-through texel leaves the corner's colour.</summary>
    private static (byte R, byte G, byte B) Painted(byte[] vram, YotdTexture t, int corner, (byte R, byte G, byte B) light)
    {
        int cu = (int)Math.Round(t.Uv.Average(p => p.U)), cv = (int)Math.Round(t.Uv.Average(p => p.V));
        int u = (t.Uv[corner].U * 3 + cu) / 4, v = (t.Uv[corner].V * 3 + cv) / 4;
        ushort Half(int x, int y) => x is >= 0 and < 512 && y is >= 0 and < 512 ? BinaryPrimitives.ReadUInt16LittleEndian(vram.AsSpan((y * 512 + x) * 2)) : (ushort)0;
        int pageX = (t.Page & 15) * 64 - 512, y = (t.Page >> 4 & 1) * 256 + v;
        ushort c = t.Depth switch
        {
            0 => Half(t.ClutX - 512 + (Half(pageX + u / 4, y) >> (u % 4 * 4) & 15), t.ClutY),
            1 => Half(t.ClutX - 512 + (Half(pageX + u / 2, y) >> (u % 2 * 8) & 255), t.ClutY),
            _ => Half(pageX + u, y),
        };
        if ((c & 0x7FFF) == 0) return light;
        static byte Lit(int texel, int l) => (byte)Math.Min(255, (texel << 3) * l / 128);
        return (Lit(c & 31, light.R), Lit(c >> 5 & 31, light.G), Lit(c >> 10 & 31, light.B));
    }

    /// <summary>An animation of the Spyro the Dragon package: Spyro 2's animation <paramref name="Id"/>, every
    /// <paramref name="Step"/>-th frame kept (the game blends between them).</summary>
    public sealed record Pick(int Id, int Step = 1, bool Interpolated = true);

    /// <summary>Spyro 2's Spyro as a Spyro the Dragon object package (<see cref="CrashSpyroModel.Package"/>) with the picked
    /// animations in order, at the game's size, his origin kept (Spyro 2 keeps him 360 units above the ground, Spyro the
    /// Dragon 352), and the texture image his faces point into (his pictures and palettes laid in with their 8 distance
    /// rows; a blank image otherwise). <paramref name="pictures"/> is the right half of texture memory to take his pictures
    /// from (default his own; give a recoloured copy for Spyro's colours).</summary>
    /// <param name="textured">False: no pictures, each corner coloured with its picture's texel there (for a level whose
    /// texture memory has no room for his pictures); the texture image is then blank.</param>
    public CrashSpyroModel.Result Package(IReadOnlyList<Pick> picks, byte[]? pictures = null, int storedLimit = YearOfTheDragonSpyroModel.StoredLimit,
        bool textured = true)
    {
        if (picks.Count == 0 || picks.Any(p => p.Step is < 1 or > 4)) throw new ArgumentException("Pick animations with a step of 1 to 4.");
        byte[] source = pictures ?? Vram;
        var sheet = new Spyro2PictureSheet(new byte[Spyro2PictureSheet.Side * Spyro2PictureSheet.Side * 2], source, []);
        if (textured) sheet.Plan(Faces.Select(f => f.Texture!));
        var world = picks.Select(p => Frames(p.Id).Where((_, i) => i % p.Step == 0)
            .Select(f => f.Select(v => (X: v.X * Size, Y: v.Y * Size, Z: v.Z * Size)).ToArray()).ToArray()).ToArray();
        List<CrashSpyroModel.Triangle> triangles = [];
        foreach (var face in Faces)
        {
            int[][] parts = face.Vertices.Length == 3 ? [[0, 1, 2]] : [[0, 1, 2], [0, 2, 3]];
            foreach (var part in parts)
            {
                // Spyro the Dragon's object renderer keeps the other turn as the front: one-sided triangles are reversed.
                int[] k = face.TwoSided ? part : [part[0], part[2], part[1]];
                if (textured)
                {
                    var (field, average) = sheet.Field(face.Texture!, k);
                    triangles.Add(new([.. k.Select(i => face.Vertices[i])], [.. k.Select(i => face.Colours[i])], face.TwoSided, field, average));
                }
                else
                {
                    var colours = k.Select(i => Painted(source, face.Texture!, i, face.Colours[i])).ToArray();
                    triangles.Add(new([.. k.Select(i => face.Vertices[i])], colours, face.TwoSided, null, (128, 128, 128)));
                }
            }
        }
        var meta = picks.Select(p => new CrashSpyroModel.Animation($"Spyro 2 {p.Id}", p.Interpolated, Step: p.Step)).ToArray();
        return CrashSpyroModel.Package("Spyro 2's Spyro", meta, world, triangles, collision: false, sounds: null, sheet.Vram, storedLimit, shareFrames: true);
    }
}
