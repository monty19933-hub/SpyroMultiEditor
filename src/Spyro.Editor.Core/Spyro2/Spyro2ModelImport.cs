using System.Buffers.Binary;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>A texture field of a model face: where its 12 bytes lie in the model (u0 v0 clut u1 v1 page flags u2 v2
/// u3 v3), and the texels and palette it reads in the level's half of texture memory (x 512-1023 as 0-511).</summary>
public readonly record struct Spyro2TextureField(int Offset, int Page, int Flags, int Clut, byte[] U, byte[] V)
{
    /// <summary>4, 8 or 16 bits per texel.</summary>
    public int Depth => (Flags & 1) != 0 ? 16 : (Page & 0x80) != 0 ? 8 : 4;
    public int TexelsPerHalfword => Depth switch { 4 => 4, 8 => 2, _ => 1 };
    /// <summary>The page's left edge in the level's half (negative: the left half, not the level's).</summary>
    public int PageX => (Page & 15) * 64 - 512;
    public int PageY => (Page >> 4 & 1) * 256;
    public int ClutX => (Clut & 0x3F) * 16 - 512;
    public int ClutY => Clut >> 6 & 0x1FF;
    public int ClutWidth => Depth == 4 ? 16 : 256;
}

/// <summary>Spyro 2 model faces and sounds, as the game stores them (USA). Both kinds keep their pointers relative to
/// the model's start (the loader adds the model's address), so a model moves as one block.
/// <list type="bullet">
/// <item>Animated model (first word = animation count): +4 sixteen sound-slot bytes (the level's sound descriptor
/// numbers, 0xFF none); +0x38 the data block; +0x3C one header per animation; a header's +0x10 is its face list (from
/// the data block): a 16-bit byte length, then per face 8 bytes (corner indices, a word whose bit 31 says
/// "textured") and, when textured, 12 texture bytes.</item>
/// <item>Static model (first word = minus the number of parts): +4 four sound-slot bytes; +0x10 the face area;
/// +0x14 one offset per part; a part's header holds at +8 four halfwords, the first its face list's start in the face
/// area. A face list is a length word (bytes of faces), then 8-byte faces or 20-byte textured ones (bit 31 of the second
/// word), the texture bytes laid out as the animated ones' (checked: all 1,060 lists of the 29 levels end exactly).</item>
/// </list></summary>
public static class Spyro2ModelFaces
{
    private static int I32(ReadOnlySpan<byte> b, int at) => BinaryPrimitives.ReadInt32LittleEndian(b[at..]);
    private static int U16(ReadOnlySpan<byte> b, int at) => BinaryPrimitives.ReadUInt16LittleEndian(b[at..]);

    /// <summary>Every texture field of the model (each once).</summary>
    public static List<Spyro2TextureField> TextureFields(ReadOnlySpan<byte> model)
    {
        List<int> fields = [];
        int first = I32(model, 0);
        if (first > 0)
        {
            int data = I32(model, 0x38);
            HashSet<int> lists = [];
            for (int a = 0; a < first; a++)
            {
                int h = I32(model, 0x3C + 4 * a);
                if (h <= 0 || h + 0x18 > model.Length) throw new InvalidDataException("A model's animation lies outside it.");
                int list = data + I32(model, h + 0x10);
                if (!lists.Add(list)) continue;
                if (list < 0 || list + 4 > model.Length) throw new InvalidDataException("A model's faces lie outside it.");
                int p = list + 4, end = p + U16(model, list);
                while (p < end)
                {
                    if (p + 8 > model.Length) throw new InvalidDataException("A model's faces run past its end.");
                    bool textured = (BinaryPrimitives.ReadUInt32LittleEndian(model[(p + 4)..]) >> 31) != 0;
                    if (textured) fields.Add(p + 8);
                    p += textured ? 20 : 8;
                }
                if (p != end) throw new InvalidDataException("A model's faces are not laid out as the game's.");
            }
        }
        else if (first < 0)
        {
            int area = I32(model, 0x10);
            for (int k = 0; k < -first; k++)
            {
                int part = I32(model, 0x14 + 4 * k);
                if (part <= 0 || part + 16 > model.Length) throw new InvalidDataException("A model's part lies outside it.");
                int list = area + U16(model, part + 8);
                if (list < 0 || list + 4 > model.Length) throw new InvalidDataException("A model's faces lie outside it.");
                int p = list + 4, end = p + (I32(model, list) & 0xFFFF);
                while (p < end)
                {
                    if (p + 8 > model.Length) throw new InvalidDataException("A model's faces run past its end.");
                    bool textured = (BinaryPrimitives.ReadUInt32LittleEndian(model[(p + 4)..]) >> 31) != 0;
                    if (textured) fields.Add(p + 8);
                    p += textured ? 20 : 8;
                }
                if (p != end) throw new InvalidDataException("A model's faces are not laid out as the game's.");
            }
        }
        List<Spyro2TextureField> result = [];
        foreach (int f in fields.Distinct()) result.Add(Field(model, f));
        return result;
    }

    public static Spyro2TextureField Field(ReadOnlySpan<byte> m, int f) =>
        new(f, m[f + 6], m[f + 7], U16(m, f + 2), [m[f], m[f + 4], m[f + 8], m[f + 10]], [m[f + 1], m[f + 5], m[f + 9], m[f + 11]]);

    /// <summary>Where the model's sound-slot bytes lie and how many (16 animated, 4 static).</summary>
    public static (int At, int Count) SoundSlots(ReadOnlySpan<byte> model) => I32(model, 0) > 0 ? (4, 16) : (4, 4);
}

/// <summary>Sub-file 1 ends with a sound table: a length word, a 256-byte cue map, a count, and 20-byte descriptors.
/// Each descriptor starts with an offset into the level's ADPCM bank. In Spyro 2, the bank starts at 0x86000 in
/// sub-file 0, and the loader adds its SPU base of 0x1010 at 0x8001D640.</summary>
public sealed class Spyro2SoundTable
{
    public const int SoundMemoryBase = 0x1010;
    /// <summary>The level bank follows the textures and a separate 24 KB upload to SPU address 0x7A000.</summary>
    public const int BankOffset = 0x86000;
    /// <summary>The level loader uploads whole sectors from 0x1010. Leave the shared 24 KB upload at
    /// 0x7A000 intact, including the padding at the end of the level bank's last sector.</summary>
    public const int MaxBankBytes = (0x7A000 - SoundMemoryBase) & ~0x7FF;
    public int TableAt { get; }
    public int Count { get; }
    private readonly byte[] _sub1, _bank;
    private Spyro2SoundTable(byte[] sub1, int at, byte[] bank) { _sub1 = sub1; TableAt = at; Count = BinaryPrimitives.ReadInt32LittleEndian(sub1.AsSpan(at + 0x104)); _bank = bank; }

    public static Spyro2SoundTable Read(byte[] sub1, byte[] sub0, string name) => Read(sub1, sub0, name, BankOffset);

    // Year of the Dragon shares the descriptor format and stores the bank immediately after the level textures.
    internal static Spyro2SoundTable Read(byte[] sub1, byte[] sub0, string name, int bankOffset)
    {
        if (sub0.Length < bankOffset) throw new InvalidDataException($"{name}'s sound bank is missing.");
        int kept = Spyro2Memory.Kept(sub1);
        for (int p = kept - 0x108; p >= 0; p -= 4)
        {
            int length = BinaryPrimitives.ReadInt32LittleEndian(sub1.AsSpan(p));
            if (length < 0x108 || p + length != kept) continue;
            int n = BinaryPrimitives.ReadInt32LittleEndian(sub1.AsSpan(p + 0x104));
            if (0x108 + 20 * n != length) continue;
            return new(sub1, p, sub0.AsSpan(bankOffset).ToArray());
        }
        throw new InvalidDataException($"{name}'s sound table is not where the game keeps it.");
    }

    public byte[] Descriptor(int i) => i >= 0 && i < Count ? _sub1.AsSpan(TableAt + 0x108 + 20 * i, 20).ToArray() : throw new InvalidDataException($"There is no sound {i}.");

    /// <summary>The bank's bytes up to the end of its last sample (16-byte aligned).</summary>
    public int BankUsed
    {
        get
        {
            int used = 0;
            for (int i = 0; i < Count; i++)
            {
                int off = BinaryPrimitives.ReadInt32LittleEndian(Descriptor(i));
                used = Math.Max(used, off + Sample(i).Length);
            }
            return (used + 15) & ~15;
        }
    }

    public byte[] Sample(int i)
    {
        int off = BinaryPrimitives.ReadInt32LittleEndian(Descriptor(i));
        if (off < 0 || off % 8 != 0 || off >= _bank.Length) throw new InvalidDataException($"Sound {i} is not in the level's sample bank.");
        int end = off;
        while (end + 16 <= _bank.Length)
        {
            bool last = (_bank[end + 1] & 1) != 0;
            end += 16;
            if (last) break;
        }
        return _bank.AsSpan(off, end - off).ToArray();
    }
}

/// <summary>Texture memory use of a level's half (x 512-1023, 512 rows, as 0-511): which halfwords its terrain and
/// models read, and which hold nothing at all in the level's file. Space that is both unread and empty in the file is
/// where pictures brought from another level go.</summary>
public sealed class Spyro2TextureSpace
{
    public const int Side = 512;
    /// <summary>A model's palette is a stack of this many rows: the palette, then the same colours faded step by step
    /// towards the level's fog colour, which the game draws with as the object gets further away (it adds whole rows to
    /// the CLUT word, up to seven). A palette copied elsewhere takes its stack along, and one whose stack would run past
    /// the bottom of texture memory overflows the game's addition and stops it.</summary>
    public const int PaletteRows = 8;
    /// <summary>A terrain texture's distant (4-bit) palette is a stack of this many rows (checked on every release level).</summary>
    public const int TerrainPaletteRows = 16;
    private readonly bool[] _used = new bool[Side * Side];
    private readonly byte[] _vram;

    public Spyro2TextureSpace(byte[] vram) { _vram = vram; }

    /// <summary>A copy whose marks can be tried without touching these (the same texture memory).</summary>
    internal Spyro2TextureSpace Copy() { var c = new Spyro2TextureSpace(_vram); _used.CopyTo(c._used, 0); return c; }

    public ushort Texel(int x, int y) => BinaryPrimitives.ReadUInt16LittleEndian(_vram.AsSpan((y * Side + x) * 2));

    public void Mark(int x0, int y0, int x1, int y1)
    {
        for (int y = Math.Max(0, y0); y <= Math.Min(Side - 1, y1); y++)
            for (int x = Math.Max(0, x0); x <= Math.Min(Side - 1, x1); x++) _used[y * Side + x] = true;
    }

    public bool IsMarked(int x, int y) => _used[y * Side + x];

    public bool Free(int x0, int y0, int w, int h)
    {
        if (x0 < 0 || y0 < 0 || x0 + w > Side || y0 + h > Side) return false;
        for (int y = y0; y < y0 + h; y++)
            for (int x = x0; x < x0 + w; x++)
                if (_used[y * Side + x] || Texel(x, y) != 0) return false;
        return true;
    }

    public int FreeHalfwords
    {
        get { int n = 0; for (int i = 0; i < _used.Length; i++) if (!_used[i] && BinaryPrimitives.ReadUInt16LittleEndian(_vram.AsSpan(i * 2)) == 0) n++; return n; }
    }

    /// <summary>Marks what a model's face texture fields read (texels and palettes), a still model's faces' too.</summary>
    public void MarkModel(ReadOnlySpan<byte> model)
    {
        foreach (var f in Spyro2ModelFaces.TextureFields(model)) MarkField(f);
        if (!Spyro2ToSpyro1.Spyro2StaticModels.IsStatic(model)) return;
        IReadOnlyList<Spyro2ToSpyro1.Spyro2StaticPart> parts;
        try { parts = Spyro2ToSpyro1.Spyro2StaticModels.Read(model.ToArray()); }
        catch (InvalidDataException) { return; }
        foreach (var t in parts.SelectMany(p => p.Faces).Select(f => f.Texture).OfType<YearOfTheDragon.YotdTexture>())
        {
            int div = t.Depth switch { 0 => 4, 1 => 2, _ => 1 };
            int px = (t.Page & 15) * 64 - 512, py = (t.Page >> 4 & 1) * 256;
            if (px >= 0) Mark(px + t.Uv.Min(c => c.U) / div, py + t.Uv.Min(c => c.V), px + t.Uv.Max(c => c.U) / div, py + t.Uv.Max(c => c.V));
            if (t.Depth != 2 && t.ClutX >= 512) Mark(t.ClutX - 512, t.ClutY, t.ClutX - 512 + (t.Depth == 0 ? 15 : 255), t.ClutY + PaletteRows - 1);
        }
    }

    public void MarkField(Spyro2TextureField f)
    {
        int div = f.TexelsPerHalfword;
        if (f.PageX >= 0) Mark(f.PageX + f.U.Min() / div, f.PageY + f.V.Min(), f.PageX + f.U.Max() / div, f.PageY + f.V.Max());
        if (f.Depth != 16 && f.ClutX >= 0) Mark(f.ClutX, f.ClutY, f.ClutX + f.ClutWidth - 1, f.ClutY + PaletteRows - 1);
    }

    /// <summary>Marks a terrain texture's six pictures.</summary>
    public void MarkTerrain(YearOfTheDragon.YotdTerrainTexture t)
    {
        foreach (var q in t.Quads)
        {
            int depth = q.Depth, div = depth == 8 ? 2 : 4;
            int px = (q.Page & 15) * 64 - 512, py = (q.Page >> 4 & 1) * 256;
            if (px >= 0) Mark(px + q.Left / div, py + q.Top, px + (q.Right + 1) / div, py + q.Bottom + 1);
            int cx = (q.Clut & 0x3F) * 16 - 512, cy = q.Clut >> 6 & 0x1FF;
            // A distant (4-bit) palette is a stack of 16 rows (the palette, then fifteen fade rows the game steps
            // through with distance); a close-up (8-bit) palette is one row.
            if (cx >= 0) Mark(cx, cy, cx + (depth == 8 ? 255 : 15), depth == 8 ? cy : cy + TerrainPaletteRows - 1);
        }
    }

    /// <summary>A free spot for a w x h block whose left edge must lie in [lo, hi] of some 64-halfword page column
    /// group (the block must not cross <paramref name="span"/> halfwords from its page's left edge, nor a 256-row page),
    /// searched from the bottom of the level's half up (the release leaves its unused space at the end).</summary>
    public (int X, int Y)? Find(int w, int h, int span, int alignX)
    {
        for (int y = Side - h; y >= 0; y--)
        {
            if (y / 256 != (y + h - 1) / 256) continue;
            for (int x = 0; x + w <= Side; x += alignX)
            {
                int pageLeft = x / 64 * 64;
                if (x - pageLeft + w > span) continue;
                if (Free(x, y, w, h)) return (x, y);
            }
        }
        return null;
    }

    public void Copy(byte[] source, int sx, int sy, int dx, int dy, int w, int h)
    {
        for (int y = 0; y < h; y++)
            source.AsSpan(((sy + y) * Side + sx) * 2, w * 2).CopyTo(_vram.AsSpan(((dy + y) * Side + dx) * 2));
        Wrote(dx, dy, w, h);
    }

    /// <summary>What the space holds now (its marks and its texture memory), to put back with <see cref="Restore"/> when an
    /// object's pictures are placed again another way.</summary>
    public (bool[] Used, byte[] Vram) Save() => ((bool[])_used.Clone(), (byte[])_vram.Clone());

    /// <summary>Puts back what <see cref="Save"/> kept (marks and texture memory).</summary>
    public void Restore((bool[] Used, byte[] Vram) saved)
    {
        saved.Used.CopyTo(_used, 0);
        saved.Vram.CopyTo(_vram, 0);
    }

    /// <summary>Marks a block this space's user wrote itself (a copied picture, a placed palette stack).</summary>
    public void Wrote(int x0, int y0, int w, int h)
    {
        Mark(x0, y0, x0 + w - 1, y0 + h - 1);
    }

    /// <summary>A palette of <paramref name="width"/> colours equal to the source's, with its whole stack of faded rows
    /// (<see cref="PaletteRows"/>), already in this texture memory (x a multiple of 16), or null.</summary>
    public (int X, int Y)? FindPalette(byte[] source, int sx, int sy, int width)
    {
        int rows = Math.Min(PaletteRows, Side - sy);
        bool Equal(int x, int y)
        {
            if (y + rows > Side) return false;
            for (int k = 0; k < rows; k++)
                if (!_vram.AsSpan(((y + k) * Side + x) * 2, width * 2).SequenceEqual(source.AsSpan(((sy + k) * Side + sx) * 2, width * 2))) return false;
            return true;
        }
        for (int y = 0; y < Side; y++)
            for (int x = 0; x + width <= Side; x += 16)
                if (Equal(x, y)) return (x, y);
        return null;
    }
}
