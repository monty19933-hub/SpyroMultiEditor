using System.Buffers.Binary;
using Spyro.Editor.Core.Universal;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.Core.Spyro2ToSpyro1;

/// <summary>Spyro 2 model pictures laid into a Spyro the Dragon level's half of texture memory (x 512-1023, 512 rows, here
/// 0-511): the image the editor's ordinary texture import copies an object's pictures from. Both games address texture
/// memory alike (a face's page word: x/64 in bits 0-3, y/256 in bit 4, colour depth in bits 7-8; its palette word: y in
/// bits 6-14, x/16 in bits 0-5), so a Spyro 2 picture keeps its texels and palette and only moves: each group of
/// overlapping pictures on one page goes, whole, where the image is free (inside one 64-halfword page column and one
/// 256-row page, so every texture position stays a byte), each palette to a free place with the 7 rows below it (the
/// game draws far objects with those distance-shade rows; here the palette repeated, as the Year of the Dragon creatures
/// have). "Free" leaves alone every place the donor level's own models and particles read: those are imported from this
/// image too.</summary>
public sealed class Spyro2PictureSheet
{
    public const int Side = 512, ShadeRows = UniversalAssetImport.ShadeRows;
    private readonly bool[] _used = new bool[Side * Side];
    private byte[] _source;
    private readonly List<(int Page, int X0, int Y0, int X1, int Y1, int Tx, int Ty)> _blocks = [];
    private readonly Dictionary<(int X, int Y, int Count), (int X, int Y)> _palettes = [];

    /// <summary>The image being filled (a copy of the donor level's texture memory).</summary>
    public byte[] Vram { get; }
    /// <summary>The Spyro 2 level's half of texture memory the next model's pictures come from (several models from
    /// different levels can share one sheet).</summary>
    public byte[] Source
    {
        get => _source;
        set
        {
            if (value.Length < Side * Side * 2) throw new ArgumentException("A level's half of texture memory is 0x80000 bytes.");
            if (!ReferenceEquals(value, _source)) { _source = value; _blocks.Clear(); _palettes.Clear(); }
        }
    }

    /// <summary>Halfwords of pictures and palettes laid in.</summary>
    public int Halfwords { get; private set; }

    /// <param name="vram">The donor level's half of texture memory (copied; 0x80000 bytes).</param>
    /// <param name="spyro2Vram">The Spyro 2 level's half of texture memory the pictures come from (0x80000 bytes).</param>
    /// <param name="keep">Rectangles (halfwords, inclusive) the donor's own imported things read.</param>
    public Spyro2PictureSheet(byte[] vram, byte[] spyro2Vram, IEnumerable<(int X0, int Y0, int X1, int Y1)> keep)
    {
        if (vram.Length < Side * Side * 2 || spyro2Vram.Length < Side * Side * 2) throw new ArgumentException("A level's half of texture memory is 0x80000 bytes.");
        Vram = vram.AsSpan(0, Side * Side * 2).ToArray();
        _source = spyro2Vram;
        foreach (var r in keep) Mark(r.X0, r.Y0, r.X1, r.Y1);
    }

    private void Mark(int x0, int y0, int x1, int y1)
    {
        for (int y = Math.Max(0, y0); y <= Math.Min(Side - 1, y1); y++)
            for (int x = Math.Max(0, x0); x <= Math.Min(Side - 1, x1); x++) _used[y * Side + x] = true;
    }

    private bool Free(int x0, int y0, int w, int h)
    {
        for (int y = y0; y < y0 + h; y++)
            for (int x = x0; x < x0 + w; x++) if (_used[y * Side + x]) return false;
        return true;
    }

    private static int PerHalfword(int depth) => depth == 0 ? 4 : depth == 1 ? 2 : 1;

    /// <summary>The source rectangle (halfwords of the level's half) a texture reads.</summary>
    public static (int Page, int X0, int Y0, int X1, int Y1) Area(YotdTexture t)
    {
        int depth = t.Depth;
        if (depth > 2) throw new InvalidDataException("A Spyro 2 picture uses a reserved colour depth.");
        int pageX = (t.Page & 15) * 64 - Side, pageY = (t.Page >> 4 & 1) * 256;
        if (pageX < 0) throw new InvalidDataException("A Spyro 2 picture lies outside the level's half of texture memory.");
        int k = PerHalfword(depth);
        return (t.Page & 0x1F, pageX + t.Uv.Min(p => p.U) / k, pageY + t.Uv.Min(p => p.V), pageX + t.Uv.Max(p => p.U) / k, pageY + t.Uv.Max(p => p.V));
    }

    /// <summary>Lays in every picture of a model (call once per model, before <see cref="Field"/>): pictures on one page
    /// that overlap or touch travel as one block, so texels they share stay shared.</summary>
    public void Plan(IEnumerable<YotdTexture> textures)
    {
        List<(int Page, int X0, int Y0, int X1, int Y1)> boxes = [];
        foreach (var t in textures)
        {
            var a = Area(t);
            if (_blocks.Any(b => b.Page == a.Page && b.X0 <= a.X0 && a.X1 <= b.X1 && b.Y0 <= a.Y0 && a.Y1 <= b.Y1)) continue;
            boxes.Add(a);
        }
        bool merged = true;
        while (merged)
        {
            merged = false;
            for (int i = 0; i < boxes.Count && !merged; i++)
                for (int j = i + 1; j < boxes.Count; j++)
                {
                    var a = boxes[i]; var b = boxes[j];
                    if (a.Page == b.Page && a.X0 <= b.X1 + 1 && b.X0 <= a.X1 + 1 && a.Y0 <= b.Y1 + 1 && b.Y0 <= a.Y1 + 1)
                    {
                        boxes[i] = (a.Page, Math.Min(a.X0, b.X0), Math.Min(a.Y0, b.Y0), Math.Max(a.X1, b.X1), Math.Max(a.Y1, b.Y1));
                        boxes.RemoveAt(j); merged = true; break;
                    }
                }
        }
        foreach (var b in boxes.OrderByDescending(b => (b.X1 - b.X0 + 1) * (b.Y1 - b.Y0 + 1)))
        {
            int w = b.X1 - b.X0 + 1, h = b.Y1 - b.Y0 + 1;
            (int X, int Y)? at = null;
            for (int y = Side - h; y >= 0 && at == null; y--)
            {
                if (y / 256 != (y + h - 1) / 256) continue;
                for (int x = 0; x + w <= Side; x++)
                {
                    if (x / 64 != (x + w - 1) / 64) continue;
                    if (Free(x, y, w, h)) { at = (x, y); break; }
                }
            }
            if (at is not { } p) throw new InvalidDataException($"The Spyro 2 pictures do not fit beside the donor level's own ({w}x{h} halfwords).");
            for (int row = 0; row < h; row++)
                _source.AsSpan(((b.Y0 + row) * Side + b.X0) * 2, w * 2).CopyTo(Vram.AsSpan(((p.Y + row) * Side + p.X) * 2));
            Mark(p.X, p.Y, p.X + w - 1, p.Y + h - 1);
            Halfwords += w * h;
            _blocks.Add((b.Page, b.X0, b.Y0, b.X1, b.Y1, p.X, p.Y));
        }
    }

    private (int X, int Y) Palette(int clutX, int clutY, int count)
    {
        if (_palettes.TryGetValue((clutX, clutY, count), out var hit)) return hit;
        int sx = clutX - Side;
        if (sx < 0 || clutY is < 0 or >= Side) throw new InvalidDataException("A Spyro 2 palette lies outside the level's half of texture memory.");
        for (int y = Side - ShadeRows; y >= 0; y--)
            for (int x = 0; x + count <= Side; x += 16)
            {
                if (!Free(x, y, count, ShadeRows)) continue;
                for (int k = 0; k < ShadeRows; k++)
                    _source.AsSpan((clutY * Side + sx) * 2, count * 2).CopyTo(Vram.AsSpan(((y + k) * Side + x) * 2));
                Mark(x, y, x + count - 1, y + ShadeRows - 1);
                Halfwords += count * ShadeRows;
                return _palettes[(clutX, clutY, count)] = (x, y);
            }
        throw new InvalidDataException("The Spyro 2 palettes do not fit beside the donor level's own.");
    }

    /// <summary>A Spyro the Dragon face's 12-byte texture field for the triangle of <paramref name="corners"/> (indices into
    /// the texture's corners; the fourth position repeats the third), pointing into this image, and the picture's average
    /// colour (for the far, untextured copy).</summary>
    public (byte[] Field, (byte R, byte G, byte B) Average) Field(YotdTexture t, int[] corners)
    {
        var a = Area(t);
        int index = _blocks.FindIndex(b => b.Page == a.Page && b.X0 <= a.X0 && a.X1 <= b.X1 && b.Y0 <= a.Y0 && a.Y1 <= b.Y1);
        if (index < 0) throw new InvalidOperationException("Plan the model's pictures first.");
        var block = _blocks[index];
        int depth = t.Depth, k = PerHalfword(depth);
        int du = (block.Tx % 64 - block.X0 % 64) * k, dv = block.Ty % 256 - block.Y0 % 256;
        int page = (8 + block.Tx / 64) | (block.Ty >= 256 ? 16 : 0);
        int clut = 0;
        if (depth < 2)
        {
            var at = Palette(t.ClutX, t.ClutY, depth == 0 ? 16 : 256);
            clut = at.Y << 6 | (Side + at.X) / 16;
        }
        byte[] f = new byte[12];
        int[] uvAt = [0, 4, 8];
        for (int i = 0; i < 3; i++)
        {
            f[uvAt[i]] = checked((byte)(t.Uv[corners[i]].U + du));
            f[uvAt[i] + 1] = checked((byte)(t.Uv[corners[i]].V + dv));
        }
        f[10] = f[8]; f[11] = f[9];
        BinaryPrimitives.WriteUInt16LittleEndian(f.AsSpan(2), (ushort)clut);
        BinaryPrimitives.WriteUInt16LittleEndian(f.AsSpan(6), (ushort)(page | depth << 7));
        return (f, Average(t));
    }

    private ushort Half(int x, int y) => x is >= 0 and < Side && y is >= 0 and < Side ? BinaryPrimitives.ReadUInt16LittleEndian(_source.AsSpan((y * Side + x) * 2)) : (ushort)0;

    private ushort Texel(YotdTexture t, int u, int v)
    {
        int pageX = (t.Page & 15) * 64 - Side, y = (t.Page >> 4 & 1) * 256 + v;
        return t.Depth switch
        {
            0 => Half(t.ClutX - Side + (Half(pageX + u / 4, y) >> (u % 4 * 4) & 15), t.ClutY),
            1 => Half(t.ClutX - Side + (Half(pageX + u / 2, y) >> (u % 2 * 8) & 255), t.ClutY),
            _ => Half(pageX + u, y),
        };
    }

    private (byte, byte, byte) Average(YotdTexture t)
    {
        long r = 0, g = 0, b = 0, n = 0;
        for (int v = t.Uv.Min(p => p.V); v <= t.Uv.Max(p => p.V); v++)
            for (int u = t.Uv.Min(p => p.U); u <= t.Uv.Max(p => p.U); u++)
            {
                ushort c = Texel(t, u, v);
                if ((c & 0x7FFF) == 0) continue;
                r += (c & 31) << 3; g += (c >> 5 & 31) << 3; b += (c >> 10 & 31) << 3; n++;
            }
        return n == 0 ? ((byte)128, (byte)128, (byte)128) : ((byte)(r / n), (byte)(g / n), (byte)(b / n));
    }

    /// <summary>The rectangles (halfwords, inclusive) a Spyro the Dragon level's own imported things read in its texture
    /// memory: every texture field of every model it registers (and the 8 palette rows) and every particle picture.</summary>
    public static List<(int X0, int Y0, int X1, int Y1)> DonorAreas(UniversalLevelData donor)
    {
        List<(int, int, int, int)> keep = [];
        void Fields(byte[] pkg)
        {
            foreach (int f in UniversalAssetImport.TextureDescriptorOffsets(pkg))
            {
                int pal = BinaryPrimitives.ReadUInt16LittleEndian(pkg.AsSpan(f + 2)), page = BinaryPrimitives.ReadUInt16LittleEndian(pkg.AsSpan(f + 6));
                int depth = page >> 7 & 3, k = PerHalfword(Math.Min(depth, 2));
                int u0 = 255, u1 = 0, v0 = 255, v1 = 0;
                foreach (int q in new[] { 0, 4, 8, 10 })
                { u0 = Math.Min(u0, pkg[f + q]); u1 = Math.Max(u1, pkg[f + q]); v0 = Math.Min(v0, pkg[f + q + 1]); v1 = Math.Max(v1, pkg[f + q + 1]); }
                int px = (page & 15) * 64 - Side, py = (page >> 4 & 1) * 256;
                if (px >= 0) keep.Add((px + u0 / k, py + v0, px + u1 / k + 1, py + v1));
                if (depth < 2)
                {
                    int cx = (pal & 63) * 16 - Side, cy = pal >> 6 & 0x1FF;
                    if (cx >= 0) keep.Add((cx, cy, cx + (depth == 0 ? 15 : 255), cy + ShadeRows - 1));
                }
            }
        }
        foreach (var r in donor.Registrations())
        {
            try { Fields(donor.Package(r.ClassId)); } catch (InvalidDataException) { }
        }
        try
        {
            foreach (var tile in UniversalParticleDependencies.Records(donor).Values)
                Fields(UniversalParticleDependencies.TexturePackage(tile));
        }
        catch (InvalidDataException) { }
        return keep;
    }
}
