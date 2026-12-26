using System.Buffers.Binary;
using Spyro.Editor.Core.Analysis;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>A terrain picture in Spyro 2's own layout (the same as Spyro the Dragon's first seven pictures): a distant
/// picture of 32 x 32 texels at 4 bits (8 halfwords a row, 4 texels each, the first in the low bits) with its 16 colours,
/// and four close-up quarters of 32 x 32 texels at 8 bits (16 halfwords a row) with their 256 colours each (top-left,
/// top-right, bottom-left, bottom-right). Colours are the PlayStation's 15-bit words.</summary>
public sealed record Spyro2TexturePicture(ushort[] Far, ushort[] FarPalette, ushort[][] Quarters, ushort[][] QuarterPalettes, string Source)
{
    public const int Side = 32, FarRowHalfwords = 8, QuarterRowHalfwords = 16;

    /// <summary>The flags byte of each of the record's six pictures as the picture's own level draws them (bits 4-6 turn and
    /// mirror it, bit 7 draws it see-through); null: plain (0).</summary>
    public byte[]? Flags { get; init; }
    /// <summary>The blend a see-through picture is drawn with (the page byte's bits 5-6, the GPU's ABR: 1 added, as every
    /// see-through texture of Spyro 2 and Year of the Dragon).</summary>
    public int Blend { get; init; }
    /// <summary>Whether the picture is drawn see-through (<see cref="Flags"/>).</summary>
    public bool SeeThrough => Flags?.Any(f => (f & 0x80) != 0) == true;

    /// <summary>A Spyro 2 or Year of the Dragon level's own terrain texture, copied as the level stores it (the two games lay
    /// a texture out alike: pictures 0 and 1 the distant one, 32 x 32 texels at 4 bits with its 16 colours; 2-5 the close-up
    /// quarters, 32 x 32 at 8 bits with their 256 colours each), with the way the level draws each picture (turned, mirrored,
    /// see-through, its blend), from the level's half of texture memory (x 512-1023 as 0-511, 512 rows). Null when a picture
    /// lies outside that half or is not laid out so.</summary>
    public static Spyro2TexturePicture? FromLevel(byte[] vram, YotdTerrainTexture texture, string source)
    {
        if (texture.Quads.Count != 6 || vram.Length < 512 * 512 * 2) return null;
        ushort Half(int x, int y) => BinaryPrimitives.ReadUInt16LittleEndian(vram.AsSpan((y * 512 + x) * 2));
        ushort[]? Rect(YotdTextureQuad q, int depth, int rowHalfwords)
        {
            if (q.Depth != depth || q.Right - q.Left != Side - 1 || q.Bottom - q.Top != Side - 1) return null;
            int px = (q.Page & 15) * 64 - 512, py = (q.Page >> 4 & 1) * 256, x0 = px + q.Left / (depth == 8 ? 2 : 4), y0 = py + q.Top;
            if (px < 0 || x0 + rowHalfwords > 512 || y0 + Side > 512) return null;
            var r = new ushort[rowHalfwords * Side];
            for (int y = 0; y < Side; y++) for (int x = 0; x < rowHalfwords; x++) r[y * rowHalfwords + x] = Half(x0 + x, y0 + y);
            return r;
        }
        ushort[]? Palette(YotdTextureQuad q, int n)
        {
            int cx = (q.Clut & 0x3F) * 16 - 512, cy = q.Clut >> 6 & 0x1FF;
            if (cx < 0 || cx + n > 512 || cy >= 512) return null;
            return [.. Enumerable.Range(0, n).Select(i => Half(cx + i, cy))];
        }
        var far = Rect(texture.Quads[0], 4, FarRowHalfwords);
        var farPalette = Palette(texture.Quads[0], 16);
        if (far is null || farPalette is null) return null;
        var quarters = new ushort[4][]; var palettes = new ushort[4][];
        for (int q = 0; q < 4; q++)
        {
            if (Rect(texture.Quads[2 + q], 8, QuarterRowHalfwords) is not { } quarter || Palette(texture.Quads[2 + q], 256) is not { } palette) return null;
            quarters[q] = quarter; palettes[q] = palette;
        }
        return new(far, farPalette, quarters, palettes, source) { Flags = [.. texture.Quads.Select(q => q.Flags)], Blend = texture.Blend };
    }

    /// <summary>The picture's average colour (8 bits a channel), from its close-up quarters.</summary>
    public (float R, float G, float B) Average()
    {
        double r = 0, g = 0, b = 0; int n = 0;
        for (int q = 0; q < 4; q++)
            foreach (ushort w in Quarters[q])
                foreach (int index in new[] { w & 0xFF, w >> 8 })
                {
                    ushort c = QuarterPalettes[q][index];
                    r += (c & 31) * 8.226; g += (c >> 5 & 31) * 8.226; b += (c >> 10 & 31) * 8.226; n++;
                }
        return n == 0 ? (128, 128, 128) : ((float)(r / n), (float)(g / n), (float)(b / n));
    }

    /// <summary>A picture made from 64 x 64 colours (top row first): the close-up quarters in 256 colours shared by all
    /// four, the distant picture (the colours averaged 2 x 2) in 16. Opaque: a colour that would be the PlayStation's
    /// see-through black is drawn as the darkest grey instead.</summary>
    public static Spyro2TexturePicture FromRgba(Rgba32[] pixels, string source)
    {
        if (pixels.Length != 64 * 64) throw new ArgumentException("A picture is 64 x 64.", nameof(pixels));
        var colours = pixels.Select(Ps1).ToArray();
        var (palette, index) = Quantize(colours, 256);
        var quarters = new ushort[4][];
        for (int q = 0; q < 4; q++)
        {
            int ox = q % 2 * 32, oy = q / 2 * 32;
            var data = new ushort[QuarterRowHalfwords * Side];
            for (int y = 0; y < Side; y++)
                for (int x = 0; x < Side; x += 2)
                    data[y * QuarterRowHalfwords + x / 2] = (ushort)(index[(oy + y) * 64 + ox + x] | index[(oy + y) * 64 + ox + x + 1] << 8);
            quarters[q] = data;
        }
        var small = new ushort[Side * Side];
        for (int y = 0; y < Side; y++)
            for (int x = 0; x < Side; x++)
            {
                int r = 0, g = 0, b = 0;
                foreach (var (dx, dy) in new[] { (0, 0), (1, 0), (0, 1), (1, 1) })
                {
                    ushort c = colours[(2 * y + dy) * 64 + 2 * x + dx];
                    r += c & 31; g += c >> 5 & 31; b += c >> 10 & 31;
                }
                small[y * Side + x] = Opaque((ushort)((r + 2) / 4 | (g + 2) / 4 << 5 | (b + 2) / 4 << 10));
            }
        var (farPalette, farIndex) = Quantize(small, 16);
        var far = new ushort[FarRowHalfwords * Side];
        for (int y = 0; y < Side; y++)
            for (int x = 0; x < Side; x += 4)
                far[y * FarRowHalfwords + x / 4] = (ushort)(farIndex[y * Side + x] | farIndex[y * Side + x + 1] << 4 | farIndex[y * Side + x + 2] << 8 | farIndex[y * Side + x + 3] << 12);
        var shared = Pad(palette, 256);
        return new(far, Pad(farPalette, 16), quarters, [shared, shared, shared, shared], source);
    }

    /// <summary>A picture file (PNG or JPEG, any size; resized to 64 x 64), or null when it cannot be read.</summary>
    public static Spyro2TexturePicture? FromImage(string path)
    {
        try { return FromRgba(PngRgbaImage.ReadResizedRgba(path, 64, 64), Path.GetFileName(path)); }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { return null; }
    }

    /// <summary>Spyro the Dragon's own texture <paramref name="textureId"/> of the level in WAD entry
    /// <paramref name="wadEntry"/> (<see cref="Spyro1Textures"/>), copied as the game stores it: its distant picture
    /// (whose colours' fade rows are rebuilt for the level it goes to) and its four close-up quarters with their palettes.
    /// Null when the texture is not one the editor reads that way. A close-up quarter the game draws turned or mirrored
    /// (bits 4-6 of its last byte; 72 of the release's 2,070 level textures have one) is copied turned the same way, so
    /// the new record needs none: the codes the release uses plainly are fixed (<see cref="Spyro1Turns"/>) and the rest
    /// are matched against the texture's own distant picture.</summary>
    public static Spyro2TexturePicture? FromSpyro1(Spyro1Textures disc, int wadEntry, int textureId)
    {
        if (disc.Record(wadEntry, textureId) is not { } found) return null;
        var (vram, record) = found;
        var codes = new int[4];
        record = [.. record];
        for (int i = 3; i < 23; i++) { if (i < 7) codes[i - 3] = record[i * 8 + 7] >> 4 & 7; record[i * 8 + 7] &= 0x80; }
        NativeStaticTerrainTextureLayout layout;
        try { layout = NativeStaticTerrainTextureLayout.Decode(record); }
        catch (InvalidDataException) { return null; }
        var d = layout.Descriptors;
        static ushort[] Words(byte[] b) { var w = new ushort[b.Length / 2]; for (int i = 0; i < w.Length; i++) w[i] = BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(2 * i)); return w; }
        var lq = d[0];
        if (lq.BitsPerPixel != 4 || lq.TileSide != Side || lq.PixelRowByteLength != 2 * FarRowHalfwords) return null;
        ushort[] far = Words(lq.CopyPixels(vram)), farPalette = Words(lq.CopyPalette(vram)).Take(16).ToArray();
        var quarters = new ushort[4][]; var palettes = new ushort[4][];
        for (int q = 0; q < 4; q++)
        {
            var hq = d[3 + q];
            if (hq.BitsPerPixel != 8 || hq.TileSide != Side || hq.PixelRowByteLength != 2 * QuarterRowHalfwords) return null;
            quarters[q] = Words(hq.CopyPixels(vram));
            palettes[q] = Words(hq.CopyPalette(vram)).Take(256).ToArray();
            if (codes[q] != 0)
            {
                int turn = Spyro1Turns[codes[q]] ?? Enumerable.Range(0, 8).MinBy(k => FarError(Turn(quarters[q], k), palettes[q], far, farPalette, q));
                quarters[q] = Turn(quarters[q], turn);
            }
        }
        return new(far, farPalette, quarters, palettes, $"Spyro the Dragon's texture {textureId} of WAD entry {wadEntry}");
    }

    /// <summary>How Spyro the Dragon draws a close-up quarter for each turn code (bits 4-6 of its last byte), as a
    /// <see cref="Turn"/>: measured over every level texture of the release against its distant picture. 5 (71 quarters)
    /// mirrors it left to right, 2 (13) turns it half round, 3 (8) a quarter turn, 7 (6) mirrors it top to bottom; 1, 4 and 6
    /// (a handful each) disagree between textures and are matched one by one.</summary>
    public static readonly int?[] Spyro1Turns = [0, null, 3, 5, null, 1, null, 2];

    /// <summary>A 32 x 32 8-bit quarter (16 halfwords a row) turned: bit 2 swaps rows and columns first, then bit 0
    /// mirrors left to right and bit 1 top to bottom.</summary>
    public static ushort[] Turn(ushort[] quarter, int turn)
    {
        static int At(ushort[] w, int x, int y) => w[y * QuarterRowHalfwords + x / 2] >> 8 * (x & 1) & 0xFF;
        var turned = new ushort[quarter.Length];
        for (int y = 0; y < Side; y++)
            for (int x = 0; x < Side; x++)
            {
                int sx = (turn & 1) != 0 ? Side - 1 - x : x, sy = (turn & 2) != 0 ? Side - 1 - y : y;
                if ((turn & 4) != 0) (sx, sy) = (sy, sx);
                turned[y * QuarterRowHalfwords + x / 2] |= (ushort)(At(quarter, sx, sy) << 8 * (x & 1));
            }
        return turned;
    }

    private static double FarError(ushort[] quarter, ushort[] palette, ushort[] far, ushort[] farPalette, int q)
    {
        double error = 0;
        for (int y = 0; y < Side / 2; y++)
            for (int x = 0; x < Side / 2; x++)
                for (int c = 0; c < 3; c++)
                {
                    double near = 0;
                    for (int dy = 0; dy < 2; dy++)
                        for (int dx = 0; dx < 2; dx++)
                        {
                            int tx = 2 * x + dx, ty = 2 * y + dy;
                            near += palette[quarter[ty * QuarterRowHalfwords + tx / 2] >> 8 * (tx & 1) & 0xFF] >> 5 * c & 31;
                        }
                    int fx = (q & 1) * 16 + x, fy = (q >> 1) * 16 + y;
                    double distant = farPalette[far[fy * FarRowHalfwords + fx / 4] >> 4 * (fx & 3) & 15] >> 5 * c & 31;
                    error += Math.Pow(near / 4 - distant, 2);
                }
        return error;
    }

    private static ushort Ps1(Rgba32 c) => Opaque((ushort)((c.R * 31 + 127) / 255 | (c.G * 31 + 127) / 255 << 5 | (c.B * 31 + 127) / 255 << 10));
    private static ushort Opaque(ushort c) => c == 0 ? (ushort)0x0421 : c;
    private static ushort[] Pad(ushort[] palette, int n) { var p = new ushort[n]; palette.AsSpan(0, Math.Min(n, palette.Length)).CopyTo(p); for (int i = palette.Length; i < n; i++) p[i] = palette.Length > 0 ? palette[0] : (ushort)0x0421; return p; }

    /// <summary>At most <paramref name="n"/> colours for the given ones (median cut over the 5-bit channels; exact when
    /// there are no more than n) and each colour's palette index.</summary>
    public static (ushort[] Palette, int[] Index) Quantize(ushort[] colours, int n)
    {
        var distinct = colours.Distinct().ToList();
        if (distinct.Count <= n)
        {
            var at = distinct.Select((c, i) => (c, i)).ToDictionary(x => x.c, x => x.i);
            return ([.. distinct], [.. colours.Select(c => at[c])]);
        }
        var counts = colours.GroupBy(c => c).ToDictionary(g => g.Key, g => g.Count());
        var boxes = new List<List<ushort>> { distinct };
        static int Ch(ushort c, int k) => c >> (5 * k) & 31;
        while (boxes.Count < n)
        {
            // Split the box with the widest channel range (weighted by how many texels it holds).
            int best = -1, bestChannel = 0; long bestScore = 0;
            for (int i = 0; i < boxes.Count; i++)
            {
                if (boxes[i].Count < 2) continue;
                for (int k = 0; k < 3; k++)
                {
                    int range = boxes[i].Max(c => Ch(c, k)) - boxes[i].Min(c => Ch(c, k));
                    long score = (long)range * boxes[i].Sum(c => counts[c]);
                    if (score > bestScore) { bestScore = score; best = i; bestChannel = k; }
                }
            }
            if (best < 0) break;
            var box = boxes[best].OrderBy(c => Ch(c, bestChannel)).ToList();
            int total = box.Sum(c => counts[c]), half = 0, cut = 0;
            for (; cut < box.Count - 1; cut++) { half += counts[box[cut]]; if (half * 2 >= total) break; }
            boxes[best] = box.Take(cut + 1).ToList();
            boxes.Add(box.Skip(cut + 1).ToList());
        }
        var palette = boxes.Select(b =>
        {
            double w = b.Sum(c => counts[c]);
            int r = (int)Math.Round(b.Sum(c => Ch(c, 0) * counts[c]) / w), g = (int)Math.Round(b.Sum(c => Ch(c, 1) * counts[c]) / w), bl = (int)Math.Round(b.Sum(c => Ch(c, 2) * counts[c]) / w);
            return Opaque((ushort)(r | g << 5 | bl << 10));
        }).ToArray();
        var map = new Dictionary<ushort, int>();
        for (int i = 0; i < boxes.Count; i++) foreach (var c in boxes[i]) map[c] = i;
        return (palette, [.. colours.Select(c => map[c])]);
    }
}

/// <summary>Spyro the Dragon's terrain textures read from the original USA disc image (checked once, by its SHA-256, as
/// the editor's other readers check it): each level's WAD entry (WAD.WAD at sector 37) read once, its half of texture
/// memory (sub-file 0) and its texture records (sub-file 1: count, 16-byte distant records, then 168-byte close-up
/// records; <see cref="NativeStaticTerrainTextureLayout"/>).</summary>
public sealed class Spyro1Textures
{
    private readonly string _path;
    private readonly Dictionary<int, (byte[] Vram, byte[] Metadata)?> _levels = [];
    private bool? _original;

    public Spyro1Textures(string originalImagePath) { _path = originalImagePath; }

    /// <summary>The texture's level half of texture memory and its 184-byte record, or null.</summary>
    public (byte[] Vram, byte[] Record)? Record(int wadEntry, int textureId)
    {
        if (wadEntry is < 10 or > 78 || wadEntry % 2 != 0 || textureId is < 0 or > 127) return null;
        if (!_levels.TryGetValue(wadEntry, out var level)) _levels[wadEntry] = level = Read(wadEntry);
        if (level is not { } l) return null;
        int count = BinaryPrimitives.ReadInt32LittleEndian(l.Metadata.AsSpan(4));
        if (textureId >= count) return null;
        byte[] record = [.. l.Metadata.AsSpan(8 + textureId * 16, 16), .. l.Metadata.AsSpan(8 + count * 16 + textureId * 168, 168)];
        return (l.Vram, record);
    }

    private (byte[] Vram, byte[] Metadata)? Read(int wadEntry)
    {
        try
        {
            using var image = new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.Read);
            _original ??= image.Length == NativeMobySourceInventory.OriginalImageByteLength && WholeDiscHash.Of(image) == NativeMobySourceInventory.OriginalImageSha256;
            if (_original != true) return null;
            var layout = DiscImage.DetectLayout(image);
            byte[] header = DiscImage.ReadFileBytes(image, layout, 37, 0, 0x800);
            long offset = BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(wadEntry * 8));
            int length = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(wadEntry * 8 + 4));
            if (offset < 0x800 || length is < 32 or > 0x800000) return null;
            byte[] data = DiscImage.ReadFileBytes(image, layout, 37, offset, length);
            int vramAt = BinaryPrimitives.ReadInt32LittleEndian(data), metaAt = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(8));
            if (vramAt < 0x800 || vramAt + 0x80000 > data.Length || metaAt < 0x800 || metaAt + 8 > data.Length) return null;
            int metaLength = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(metaAt));
            if (metaLength < 8 || metaAt + metaLength > data.Length) return null;
            return (data.AsSpan(vramAt, 0x80000).ToArray(), data.AsSpan(metaAt, metaLength).ToArray());
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or InvalidOperationException or ArgumentException) { return null; }
    }
}

/// <summary>A rectangle of the level's half of texture memory a new ground writes (x 0-511 of that half, rows 0-511;
/// <see cref="Data"/>: the halfwords row by row, little-endian).</summary>
public sealed class Spyro2VramPatch
{
    public int X { get; set; }
    public int Y { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public byte[] Data { get; set; } = [];
}

/// <summary>Puts a new ground's own pictures into a Spyro 2 level: each picture becomes a new 48-byte texture record
/// (appended after the level's own, at most 128 in all: a face names its texture in 7 bits) whose six pictures read
/// texels and palettes the editor places in the level's half of texture memory, as the release lays out its own:
/// <list type="bullet">
/// <item>pictures 0 and 1 (the distant one, the same twice): 32 x 32 texels at 4 bits, within a 64-halfword page column;
/// its 16 colours with fifteen rows under them, each faded a step further towards grey: the game adds whole rows to the
/// palette word as the face gets further away (up to fifteen; 0x80024F24), so a palette needs its whole stack (16 rows,
/// as every release terrain palette; the fade is fitted to the level's own stacks: about 1/17 of the way to mid-grey a
/// row);</item>
/// <item>pictures 2-5 (close up: the four quarters, top-left, top-right, bottom-left, bottom-right): 32 x 32 texels at 8
/// bits each, within a 128-halfword page; their 256 colours one row each, as the release's.</item>
/// </list>
/// Room: texture memory nothing reads — free of the level's models' pictures and palettes, of the level's own terrain
/// textures that the new ground still uses, and of anything else the level holds there (non-zero texels); the old
/// ground's textures that no face uses any more are reused. What does not fit is matched by colour instead (the
/// compiler's report says which).</summary>
internal sealed class Spyro2TerrainPictures
{
    public const int MaxTextures = 128, StackRows = 16;
    private readonly byte[] _vram;
    private readonly Spyro2TextureSpace _space;
    private readonly List<Spyro2VramPatch> _patches = [];
    private readonly List<byte[]> _records = [];
    private readonly int _oldCount;
    private readonly (double R, double G, double B) _fog;
    private readonly IReadOnlyList<YotdTerrainTexture> _old;
    private readonly HashSet<int> _clobbered = [];

    public IReadOnlyList<Spyro2VramPatch> Patches => _patches;
    public int OldCount => _oldCount;
    public int Count => _oldCount + _records.Count;
    /// <summary>The level's own textures whose pictures or palettes new pictures overwrote (no face may use them).</summary>
    public IReadOnlySet<int> Clobbered => _clobbered;
    public int Halfwords { get; private set; }
    public int UnreadableModels { get; private set; }
    /// <summary>The halfwords of texture memory still free.</summary>
    internal int FreeHalfwords => _space.FreeHalfwords;

    /// <summary>Texture memory of <paramref name="data"/>'s level with the old textures not in <paramref name="keep"/>
    /// free for reuse, the models' pictures and palettes kept (<paramref name="models"/>: each registered model's bytes), and
    /// those <paramref name="objects"/>, the level's object file, and <paramref name="terrain"/>, its terrain file, name for the
    /// game's own code.</summary>
    public Spyro2TerrainPictures(Spyro2LevelData data, IEnumerable<byte[]> models, ReadOnlySpan<byte> objects, ReadOnlySpan<byte> terrain)
    {
        _vram = data.Vram.ToArray();
        _old = data.Textures;
        _oldCount = data.Textures.Count;
        _fog = FitFog(_vram, data.Textures);
        // The old ground's textures are reusable: their texels count as free (nothing else reads them).
        foreach (var t in data.Textures)
            foreach (var q in t.Quads) ForEachRect(q, (x, y, w, h) => { for (int r = y; r < y + h; r++) _vram.AsSpan((r * Spyro2TextureSpace.Side + x) * 2, w * 2).Clear(); });
        _space = new Spyro2TextureSpace(_vram);
        foreach (var m in models)
        {
            // Every release model's faces read (1,272 models); one the editor cannot read keeps the whole level's old
            // ground pictures in place (nothing old is reused), so its pictures are never overwritten.
            try { _space.MarkModel(m); }
            catch (InvalidDataException) { UnreadableModels++; }
        }
        if (UnreadableModels > 0)
            foreach (var t in data.Textures) foreach (var q in t.Quads) ForEachRect(q, (x, y, w, h) => _space.Mark(x, y, x + w - 1, y + h - 1));
        // Spyro's own texture page and palettes (texture memory x 960-1023 from row 256) stay his.
        _space.Mark(448, 256, 511, 511);
        _space.MarkHeaderPictures(objects);
        _space.MarkScreenPictures(data.Level.Index, terrain);
        // (A spark's picture the old ground drew too counts as blank by now, but stays.)
        foreach (var (x, y, w, h) in Spyro2TextureSpace.ParticlePictures(terrain)) _space.Mark(x, y, x + w - 1, y + h - 1);
        _space.KeepUnknown();
    }

    /// <summary>Texture memory of a Year of the Dragon level (2026-11-30, a liquid brought into a level without one): nothing
    /// old is reused (its sub-areas draw with the level's textures too); what the level's textures (every area's,
    /// <paramref name="kept"/>), its models (every area's, their pictures and palette stacks) and the areas' own pictures
    /// (<paramref name="reserved"/>, copied in when an area loads) read is kept, as <see cref="YearOfTheDragonForeignWriter"/>
    /// keeps it for objects of other games.</summary>
    public Spyro2TerrainPictures(byte[] vram, IReadOnlyList<YotdTerrainTexture> textures, IEnumerable<YotdTerrainTexture> kept, IEnumerable<byte[]> models,
        IEnumerable<(int X, int Y, int W, int H)> reserved, IReadOnlySet<int>? reuse = null)
    {
        _vram = vram.ToArray();
        _old = textures;
        _oldCount = textures.Count;
        _fog = FitFog(_vram, textures);
        _space = new Spyro2TextureSpace(_vram) { ScreenPicturesLast = true };
        // (2026-12-21) The textures only the replaced ground drew (reuse): their place is free for the new ground's pictures.
        // What was free before stays so: Create BIN puts other games' objects there.
        if (reuse is { Count: > 0 })
        {
            var free = new List<int>();
            for (int i = 0; i < 512 * 512; i++) if (BinaryPrimitives.ReadUInt16LittleEndian(_vram.AsSpan(2 * i)) == 0) free.Add(i);
            var given = new HashSet<int>();
            foreach (int t in reuse)
                foreach (var q in textures[t].Quads)
                    ForEachRect(q, (x, y, w, h) => { for (int r = y; r < y + h; r++) for (int c = x; c < x + w; c++) if (c < 512 && r < 512) given.Add(r * 512 + c); });
            foreach (int i in given) _vram.AsSpan(2 * i, 2).Clear();
            foreach (int i in free) if (!given.Contains(i)) _space.Mark(i % 512, i / 512, i % 512, i / 512);
        }
        foreach (var t in textures.Where((_, i) => reuse?.Contains(i) != true).Concat(kept)) _space.MarkTerrain(t);
        foreach (var m in models)
        {
            try { _space.MarkModel(m); Spyro2PaletteStacks.MarkModel(_space, m); }
            catch (Exception e) when (e is InvalidDataException or ArgumentOutOfRangeException or IndexOutOfRangeException) { UnreadableModels++; }
        }
        foreach (var (x, y, w, h) in reserved) _space.Mark(x, y, x + w - 1, y + h - 1);
        _space.KeepUnknown();
    }

    /// <summary>Keeps one of the level's own textures (the new ground uses it): its pictures and palettes are not
    /// reused.</summary>
    public void Keep(int texture)
    {
        foreach (var q in _old[texture].Quads) ForEachRect(q, (x, y, w, h) => _space.Mark(x, y, x + w - 1, y + h - 1));
    }

    /// <summary>The rectangles a release picture reads (texels; its palette with its stack for 4 bits).</summary>
    private static void ForEachRect(YotdTextureQuad q, Action<int, int, int, int> act)
    {
        int depth = q.Depth, div = depth == 8 ? 2 : 4;
        int px = (q.Page & 15) * 64 - 512, py = (q.Page >> 4 & 1) * 256;
        if (px >= 0)
        {
            int x0 = px + q.Left / div, x1 = px + q.Right / div;
            act(x0, py + q.Top, x1 - x0 + 1, q.Bottom - q.Top + 1);
        }
        int cx = (q.Clut & 0x3F) * 16 - 512, cy = q.Clut >> 6 & 0x1FF;
        if (cx >= 0) act(cx, cy, depth == 8 ? 256 : 16, depth == 8 ? 1 : Math.Min(StackRows, 512 - cy));
    }

    /// <summary>Places a picture; its texture number, or null when the level has no room left (texture memory or
    /// numbers).</summary>
    /// <summary>Whether <see cref="Place"/> would find room for the whole picture (nothing is taken).</summary>
    public bool Fits(Spyro2TexturePicture p)
    {
        if (Count >= MaxTextures) return false;
        var space = _space.Copy();
        bool Take(int w, int h, int span, int align)
        {
            if (space.Find(w, h, span, align) is not { } s) return false;
            space.Mark(s.X, s.Y, s.X + w - 1, s.Y + h - 1);
            return true;
        }
        if (!Take(Spyro2TexturePicture.FarRowHalfwords, Spyro2TexturePicture.Side, 64, 8) || !Take(16, StackRows, 512, 16)) return false;
        var palettes = new List<ushort[]>();
        for (int q = 0; q < 4; q++)
        {
            if (!Take(Spyro2TexturePicture.QuarterRowHalfwords, Spyro2TexturePicture.Side, 128, 16)) return false;
            if (palettes.Any(k => k.AsSpan().SequenceEqual(p.QuarterPalettes[q]))) continue;
            palettes.Add(p.QuarterPalettes[q]);
            if (!Take(256, 1, 512, 16)) return false;
        }
        return true;
    }

    /// <summary>Places only a picture's distant picture (its 16 colours and their fade rows, 1 KB of texture memory: a level
    /// whose texture memory has no room for the whole), whose quarters the close-up pictures draw, 16 x 16 texels each;
    /// its texture number, or null when even that has no room.</summary>
    public int? PlaceSmall(Spyro2TexturePicture p)
    {
        if (Count >= MaxTextures) return null;
        var far = _space.Find(Spyro2TexturePicture.FarRowHalfwords, Spyro2TexturePicture.Side, 64, 8);
        if (far is not { } f) return null;
        _space.Mark(f.X, f.Y, f.X + Spyro2TexturePicture.FarRowHalfwords - 1, f.Y + Spyro2TexturePicture.Side - 1);
        var pal = _space.Find(16, StackRows, 512, 16);
        if (pal is not { } c) return null;
        _space.Mark(c.X, c.Y, c.X + 15, c.Y + StackRows - 1);
        foreach (var (x, y, w, h, data) in new[] { (f.X, f.Y, Spyro2TexturePicture.FarRowHalfwords, Spyro2TexturePicture.Side, p.Far), (c.X, c.Y, 16, StackRows, FadeStack(p.FarPalette)) })
            Patch(x, y, w, h, data);
        byte[] record = new byte[48];
        int absX = f.X + 512, pageX = absX / 64 * 64, pageY = f.Y / 256 * 256;
        int u0 = (absX - pageX) * 4, v0 = f.Y - pageY, clut = (c.X + 512) / 16 | c.Y << 6;
        for (int k = 0; k < 6; k++)
        {
            int u = u0 + (k >= 2 ? (k - 2) % 2 * 16 : 0), v = v0 + (k >= 2 ? (k - 2) / 2 * 16 : 0), size = k >= 2 ? 16 : 32;
            byte flags = p.Flags is { Length: 6 } fl ? fl[k] : (byte)0;
            record[8 * k] = (byte)u; record[8 * k + 1] = (byte)v;
            BinaryPrimitives.WriteUInt16LittleEndian(record.AsSpan(8 * k + 2), (ushort)clut);
            record[8 * k + 4] = (byte)(u + size - 1); record[8 * k + 5] = (byte)(v + size - 1);
            record[8 * k + 6] = (byte)(pageX / 64 | (pageY / 256) << 4 | ((flags & 0x80) != 0 ? (p.Blend & 3) << 5 : 0));
            record[8 * k + 7] = (byte)(flags & 0x80);
        }
        _records.Add(record);
        return Count - 1;
    }

    /// <summary>Places the splash's spray sprite (<see cref="SinkProgram"/>: 32 x 32 texels at 4 bits, 8 halfwords a row,
    /// and its 16 colours) in free texture memory; its two sprite-entry words (<see cref="SinkProgram.SprayWords"/>), or null
    /// when there is no room.</summary>
    public (uint UvPalette, uint UvPage)? PlaceSprite(ushort[] pixels, ushort[] clut)
    {
        if (pixels.Length != 8 * 32 || clut.Length != 16) return null;
        if (_space.Find(8, 32, 64, 8) is not { } at) return null;
        _space.Mark(at.X, at.Y, at.X + 7, at.Y + 31);
        if (_space.Find(16, 1, 512, 16) is not { } c) return null;
        _space.Mark(c.X, c.Y, c.X + 15, c.Y);
        Patch(at.X, at.Y, 8, 32, pixels);
        Patch(c.X, c.Y, 16, 1, clut);
        return SinkProgram.SprayWords(at, c);
    }

    /// <summary>Colours of a picture that shares its palette row, and pictures to a row (<see cref="PlaceShared"/>).</summary>
    public const int SharedColours = 64;
    private (int X, int Y)? _row;
    private int _rowUsed;

    /// <summary>A picture's 64 x 64 close-up colours, row by row.</summary>
    private static ushort[] Colours(Spyro2TexturePicture p)
    {
        var c = new ushort[64 * 64];
        for (int q = 0; q < 4; q++)
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                    c[(q / 2 * 32 + y) * 64 + q % 2 * 32 + x] = p.QuarterPalettes[q][p.Quarters[q][y * Spyro2TexturePicture.QuarterRowHalfwords + x / 2] >> 8 * (x & 1) & 0xFF];
        return c;
    }

    /// <summary>Places a picture whose close-up quarters draw with <see cref="SharedColours"/> colours in a palette row four
    /// pictures share (2026-12-21): a level gives up far fewer palette rows (256 colours wide) than pictures. Its texture number,
    /// or null when there is no room (nothing is taken then).</summary>
    public int? PlaceShared(Spyro2TexturePicture p)
    {
        if (Count >= MaxTextures) return null;
        var space = _space.Copy();
        (int X, int Y)? Take(int w, int h, int span, int align)
        {
            if (space.Find(w, h, span, align) is not { } s) return null;
            space.Mark(s.X, s.Y, s.X + w - 1, s.Y + h - 1);
            return s;
        }
        bool newRow = _row is null || (_rowUsed + 1) * SharedColours > 256;
        if ((newRow ? Take(256, 1, 512, 16) : _row) is not { } row) return null;
        if (Take(Spyro2TexturePicture.FarRowHalfwords, Spyro2TexturePicture.Side, 64, 8) is not { } far || Take(16, StackRows, 512, 16) is not { } farPalette) return null;
        var at = new (int X, int Y)[4];
        for (int q = 0; q < 4; q++)
        {
            if (Take(Spyro2TexturePicture.QuarterRowHalfwords, Spyro2TexturePicture.Side, 128, 16) is not { } s) return null;
            at[q] = s;
        }
        int slot = newRow ? 0 : _rowUsed;
        var (palette, index) = Spyro2TexturePicture.Quantize(Colours(p), SharedColours);
        if (newRow) { _space.Mark(row.X, row.Y, row.X + 255, row.Y); _row = row; }
        _rowUsed = slot + 1;
        // (The part of the row the picture's colours take; the texels name them by their place in the row.)
        var own = new ushort[SharedColours];
        for (int i = 0; i < own.Length; i++) own[i] = palette[Math.Min(i, palette.Length - 1)];
        Write(row.X + slot * SharedColours, row.Y, SharedColours, 1, own);
        Write(far.X, far.Y, Spyro2TexturePicture.FarRowHalfwords, Spyro2TexturePicture.Side, p.Far);
        Write(farPalette.X, farPalette.Y, 16, StackRows, FadeStack(p.FarPalette));
        for (int q = 0; q < 4; q++)
        {
            var data = new ushort[Spyro2TexturePicture.QuarterRowHalfwords * 32];
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                    data[y * Spyro2TexturePicture.QuarterRowHalfwords + x / 2] |= (ushort)(index[(q / 2 * 32 + y) * 64 + q % 2 * 32 + x] + slot * SharedColours << 8 * (x & 1));
            Write(at[q].X, at[q].Y, Spyro2TexturePicture.QuarterRowHalfwords, 32, data);
        }
        _records.Add(Record(p, far, farPalette, [.. at], 8, row));
        return Count - 1;
    }

    /// <summary>Places a picture in 16 colours, close up too, with the distant picture's palette (3 KB in all): where a level gives
    /// up pictures and no palette row. Its texture number, or null when there is no room (nothing is taken then).</summary>
    public int? PlaceLight(Spyro2TexturePicture p)
    {
        if (Count >= MaxTextures) return null;
        var space = _space.Copy();
        (int X, int Y)? Take(int w, int h, int span, int align)
        {
            if (space.Find(w, h, span, align) is not { } s) return null;
            space.Mark(s.X, s.Y, s.X + w - 1, s.Y + h - 1);
            return s;
        }
        if (Take(16, StackRows, 512, 16) is not { } stack) return null;
        var at = new (int X, int Y)[5];
        for (int q = 0; q < 5; q++)
        {
            if (Take(Spyro2TexturePicture.FarRowHalfwords, Spyro2TexturePicture.Side, 64, 8) is not { } s) return null;
            at[q] = s;
        }
        var colours = Colours(p);
        var (palette, index) = Spyro2TexturePicture.Quantize(colours, 16);
        int Nearest(int r, int g, int b)
        {
            int best = 0, least = int.MaxValue;
            for (int i = 0; i < palette.Length; i++)
            {
                int dr = (palette[i] & 31) - r, dg = (palette[i] >> 5 & 31) - g, db = (palette[i] >> 10 & 31) - b, d = 3 * dr * dr + 6 * dg * dg + db * db;
                if (d < least) { least = d; best = i; }
            }
            return best;
        }
        var fade = new ushort[16];
        for (int i = 0; i < 16; i++) fade[i] = palette[Math.Min(i, palette.Length - 1)];
        Write(stack.X, stack.Y, 16, StackRows, FadeStack(fade));
        for (int k = 0; k < 5; k++)
        {
            var data = new ushort[Spyro2TexturePicture.FarRowHalfwords * 32];
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                {
                    int i;
                    if (k == 0)
                    {
                        int r = 0, g = 0, b = 0;
                        for (int d = 0; d < 4; d++) { ushort c = colours[(2 * y + d / 2) * 64 + 2 * x + d % 2]; r += c & 31; g += c >> 5 & 31; b += c >> 10 & 31; }
                        i = Nearest((r + 2) / 4, (g + 2) / 4, (b + 2) / 4);
                    }
                    else i = index[((k - 1) / 2 * 32 + y) * 64 + (k - 1) % 2 * 32 + x];
                    data[y * Spyro2TexturePicture.FarRowHalfwords + x / 4] |= (ushort)(i << 4 * (x & 3));
                }
            Write(at[k].X, at[k].Y, Spyro2TexturePicture.FarRowHalfwords, 32, data);
        }
        _records.Add(Record(p, at[0], stack, at[1..], 4, stack));
        return Count - 1;
    }

    private void Write(int x, int y, int w, int h, ushort[] data)
    {
        _space.Mark(x, y, x + w - 1, y + h - 1);
        Patch(x, y, w, h, data);
    }

    /// <summary>A texture record: the distant picture twice, then the four quarters (<paramref name="depth"/> bits a texel).</summary>
    private static byte[] Record(Spyro2TexturePicture p, (int X, int Y) far, (int X, int Y) farPalette, (int X, int Y)[] quarters, int depth, (int X, int Y) palette)
    {
        byte[] record = new byte[48];
        for (int k = 0; k < 6; k++)
        {
            var (at, pal, bits) = k < 2 ? (far, farPalette, 4) : (quarters[k - 2], palette, depth);
            int absX = at.X + 512, pageX = absX / 64 * 64, pageY = at.Y / 256 * 256, u = (absX - pageX) * (bits == 4 ? 4 : 2), v = at.Y - pageY;
            byte flags = p.Flags is { Length: 6 } f ? f[k] : (byte)0;
            record[8 * k] = (byte)u; record[8 * k + 1] = (byte)v;
            BinaryPrimitives.WriteUInt16LittleEndian(record.AsSpan(8 * k + 2), (ushort)((pal.X + 512) / 16 | pal.Y << 6));
            record[8 * k + 4] = (byte)(u + 31); record[8 * k + 5] = (byte)(v + 31);
            record[8 * k + 6] = (byte)(pageX / 64 | (pageY / 256) << 4 | (bits == 8 ? 0x80 : 0) | ((flags & 0x80) != 0 ? (p.Blend & 3) << 5 : 0));
            record[8 * k + 7] = flags;
        }
        return record;
    }

    private void Patch(int x, int y, int w, int h, ushort[] data)
    {
        var patch = new Spyro2VramPatch { X = x, Y = y, Width = w, Height = h, Data = new byte[w * h * 2] };
        for (int i = 0; i < w * h; i++) BinaryPrimitives.WriteUInt16LittleEndian(patch.Data.AsSpan(2 * i), data[i]);
        for (int r = 0; r < h; r++) patch.Data.AsSpan(r * w * 2, w * 2).CopyTo(_vram.AsSpan(((y + r) * Spyro2TextureSpace.Side + x) * 2));
        _patches.Add(patch);
        Halfwords += w * h;
        for (int t = 0; t < _oldCount; t++)
            if (!_clobbered.Contains(t))
                foreach (var q in _old[t].Quads)
                    ForEachRect(q, (ox, oy, ow, oh) => { if (ox < x + w && x < ox + ow && oy < y + h && y < oy + oh) _clobbered.Add(t); });
    }

    public int? Place(Spyro2TexturePicture p)
    {
        if (Count >= MaxTextures) return null;
        var placed = new List<(int X, int Y, int W, int H, ushort[] Data)>();
        (int X, int Y)? Take(int w, int h, int span, int align, ushort[] data)
        {
            var spot = _space.Find(w, h, span, align);
            if (spot is not { } s) return null;
            _space.Mark(s.X, s.Y, s.X + w - 1, s.Y + h - 1);
            placed.Add((s.X, s.Y, w, h, data));
            return s;
        }
        var stack = FadeStack(p.FarPalette);
        var farAt = Take(Spyro2TexturePicture.FarRowHalfwords, Spyro2TexturePicture.Side, 64, 8, p.Far);
        var farPal = farAt is null ? null : Take(16, StackRows, 512, 16, stack);
        var quarterAt = new (int X, int Y)?[4];
        var palAt = new Dictionary<ushort[], (int X, int Y)?>(ReferenceEqualityComparer.Instance);
        for (int q = 0; q < 4 && farPal is not null; q++)
        {
            quarterAt[q] = Take(Spyro2TexturePicture.QuarterRowHalfwords, Spyro2TexturePicture.Side, 128, 16, p.Quarters[q]);
            if (quarterAt[q] is null) break;
            var pal = p.QuarterPalettes[q];
            var same = palAt.Keys.FirstOrDefault(k => k.AsSpan().SequenceEqual(pal));
            if (same is not null) palAt[pal] = palAt[same];
            else palAt[pal] = Take(256, 1, 512, 16, pal);
            if (palAt[pal] is null) break;
        }
        // Not all of it fits: what was taken stays taken (the room was too small for this picture; the space is not
        // given back, so later ones look elsewhere).
        if (farAt is null || farPal is null || quarterAt.Any(q => q is null) || p.QuarterPalettes.Any(pl => palAt.GetValueOrDefault(pl) is null)) return null;
        foreach (var (x, y, w, h, data) in placed)
        {
            var patch = new Spyro2VramPatch { X = x, Y = y, Width = w, Height = h, Data = new byte[w * h * 2] };
            for (int i = 0; i < w * h; i++) BinaryPrimitives.WriteUInt16LittleEndian(patch.Data.AsSpan(2 * i), data[i]);
            for (int r = 0; r < h; r++) patch.Data.AsSpan(r * w * 2, w * 2).CopyTo(_vram.AsSpan(((y + r) * Spyro2TextureSpace.Side + x) * 2));
            _patches.Add(patch);
            Halfwords += w * h;
            for (int t = 0; t < _oldCount; t++)
                if (!_clobbered.Contains(t))
                    foreach (var q in _old[t].Quads)
                        ForEachRect(q, (ox, oy, ow, oh) => { if (ox < x + w && x < ox + ow && oy < y + h && y < oy + oh) _clobbered.Add(t); });
        }
        byte[] record = new byte[48];
        void Quad(int k, (int X, int Y) at, int depth, (int X, int Y) pal)
        {
            int absX = at.X + 512, pageX = absX / 64 * 64, pageY = at.Y / 256 * 256;
            int u = (absX - pageX) * (depth == 4 ? 4 : 2), v = at.Y - pageY;
            int clut = (pal.X + 512) / 16 | pal.Y << 6;
            // (A picture copied from a level keeps the way that level draws it: turned, mirrored, see-through with its blend.)
            byte flags = p.Flags is { Length: 6 } f ? f[k] : (byte)0;
            int page = pageX / 64 | (pageY / 256) << 4 | (depth == 8 ? 0x80 : 0) | ((flags & 0x80) != 0 ? (p.Blend & 3) << 5 : 0);
            record[8 * k] = (byte)u; record[8 * k + 1] = (byte)v;
            BinaryPrimitives.WriteUInt16LittleEndian(record.AsSpan(8 * k + 2), (ushort)clut);
            record[8 * k + 4] = (byte)(u + 31); record[8 * k + 5] = (byte)(v + 31);
            record[8 * k + 6] = (byte)page; record[8 * k + 7] = flags;
        }
        Quad(0, farAt.Value, 4, farPal.Value);
        Quad(1, farAt.Value, 4, farPal.Value);
        for (int q = 0; q < 4; q++) Quad(2 + q, quarterAt[q]!.Value, 8, palAt[p.QuarterPalettes[q]]!.Value);
        _records.Add(record);
        return Count - 1;
    }

    /// <summary>The level's texture block with the new records appended.</summary>
    public byte[] TextureBlock(byte[] old)
    {
        if (_records.Count == 0) return old;
        byte[] r = [.. old, .. _records.SelectMany(x => x)];
        BinaryPrimitives.WriteInt32LittleEndian(r, r.Length);
        BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(4), Count);
        return r;
    }

    /// <summary>A 16-colour palette and its fifteen fade rows (row k: each channel moved k/17 of the way towards the
    /// level's fade colour, rounded to the nearest 5-bit step).</summary>
    internal ushort[] FadeStack(ushort[] palette)
    {
        var stack = new ushort[16 * StackRows];
        for (int k = 0; k < StackRows; k++)
            for (int i = 0; i < 16; i++)
            {
                ushort c = palette[i];
                if (k == 0) { stack[i] = c; continue; }
                double t = k / 17.0;
                int r = (int)Math.Round((c & 31) + (_fog.R - (c & 31)) * t), g = (int)Math.Round((c >> 5 & 31) + (_fog.G - (c >> 5 & 31)) * t), b = (int)Math.Round((c >> 10 & 31) + (_fog.B - (c >> 10 & 31)) * t);
                stack[k * 16 + i] = (ushort)(Math.Clamp(r, 0, 31) | Math.Clamp(g, 0, 31) << 5 | Math.Clamp(b, 0, 31) << 10 | (c & 0x8000));
                if (stack[k * 16 + i] == 0) stack[k * 16 + i] = 0x0421;
            }
        return stack;
    }

    /// <summary>The colour the level's own distant palettes fade towards (5-bit channels), by least squares over their
    /// stacks (row k = c + (fog - c) k / 17); mid-grey (16) when the level has none.</summary>
    internal static (double R, double G, double B) FitFog(byte[] vram, IReadOnlyList<YotdTerrainTexture> textures)
    {
        double[] num = new double[3], den = new double[3];
        foreach (var t in textures)
        {
            var q = t.Quads[0];
            if (q.Depth != 4) continue;
            int cx = (q.Clut & 0x3F) * 16 - 512, cy = q.Clut >> 6 & 0x1FF;
            if (cx < 0 || cy + StackRows > 512) continue;
            for (int i = 0; i < 16; i++)
            {
                ushort c0 = BinaryPrimitives.ReadUInt16LittleEndian(vram.AsSpan((cy * 512 + cx + i) * 2));
                for (int k = 1; k < StackRows; k++)
                {
                    ushort ck = BinaryPrimitives.ReadUInt16LittleEndian(vram.AsSpan(((cy + k) * 512 + cx + i) * 2));
                    double a = k / 17.0;
                    for (int ch = 0; ch < 3; ch++)
                    {
                        int v0 = c0 >> (5 * ch) & 31, vk = ck >> (5 * ch) & 31;
                        num[ch] += (vk - v0 + v0 * a) * a; den[ch] += a * a;
                    }
                }
            }
        }
        double F(int ch) => den[ch] > 0 ? Math.Clamp(num[ch] / den[ch], 0, 31) : 16;
        return (F(0), F(1), F(2));
    }
}
