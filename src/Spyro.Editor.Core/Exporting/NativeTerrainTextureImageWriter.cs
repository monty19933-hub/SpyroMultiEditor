using System.Buffers.Binary;
using Spyro.Editor.Core.Editing;

namespace Spyro.Editor.Core.Exporting;

/// <summary>Writes new images into a level's terrain textures in place, in the packed native layout
/// (Analysis.NativeStaticTerrainTextureLayout):
/// <list type="bullet">
/// <item>normal distance: 64x64 at 8 bpp as four 32x32 quarters (descriptors 3-6: top-left, top-right,
/// bottom-left, bottom-right, <see cref="QuarterCell"/>), each with a 256-colour palette;</item>
/// <item>close up (descriptors 7-22): sixteen tiles of a 4x4 grid, either 16x16 windows onto the normal pixels or
/// separate 32x32 pieces of a 128x128 image, row by row (<see cref="CloseCell"/>);</item>
/// <item>far away (descriptors 0-2, one shared rectangle): 32x32 at 4 bpp with sixteen distance palettes, the
/// fade toward the level's fog colour. New palettes keep each row's fade (a per-channel linear map from the
/// first row fitted on the old colours).</item>
/// </list>
/// Textures whose pixels or palettes overlap are written together with one palette; every one of them needs an
/// image, otherwise writing one would change the other.</summary>
public static class NativeTerrainTextureImageWriter
{
    public const int NormalSide = 64, CloseSide = 128;
    public sealed record Image(Rgba32[] Normal, Rgba32[] Close)
    {
        /// <summary>A see-through texture's picture (<see cref="AuthoredMaterial.SeeThrough"/>): each texel's alpha says how the
        /// game draws it, as the PlayStation's texel bits do: 0 never (colour 0x0000), 1-254 blended with what lies behind
        /// (bit 15, semi-transparency, set), 255 solid. Its palettes keep the three apart, and its distance palettes fade to
        /// black, as Spyro the Dragon's own water textures do. Without it alpha is ignored (every texel solid), as before.</summary>
        public bool SeeThrough { get; init; }
    }

    // Both tiers go row by row. Measured against each texture's own far tile in all 41 levels of the USA disc: 1,702 of 1,702
    // textures whose quarters differ enough to tell, and 1,636 of 1,637 for the sixteen tiles. (Until 1.0.4 pictures were
    // written in another order: right from afar, their pieces changed places as Spyro came near.)
    /// <summary>Where normal quarter <paramref name="q"/> (descriptor 3 + q) lies in the picture, in quarters.</summary>
    public static (int X, int Y) QuarterCell(int q) => (q & 1, q >> 1);
    /// <summary>Where close tile <paramref name="k"/> (descriptor 7 + k) lies in the picture, in sixteenths.</summary>
    public static (int X, int Y) CloseCell(int k) => (k & 3, k >> 2);

    /// <summary>One texture's 23 descriptors: far (0-2), normal (3-6), close (7-22).</summary>
    public sealed record Texture(IReadOnlyList<Tile> Descriptors);
    /// <summary>A descriptor's pixel rectangle (byte offset, row bytes, side) and palette (offset, rows of 1024).
    /// Mirrored tiles (orientation bits in the eighth byte) show the same pixels flipped.</summary>
    public sealed record Tile(int PixelByteOffset, int PixelRowByteLength, int TileSide, int PaletteByteOffset, int PaletteRowCount, bool Mirrored);

    /// <summary>The level's texture records from the start of its model subfile (count, then LQ and HQ blocks). A
    /// record that is not 4 bpp far / 8 bpp normal and close in the static page layout is null: it cannot take an
    /// image, but <see cref="Footprint"/> still knows the bytes it uses.</summary>
    public static IReadOnlyList<Texture?> Records(ReadOnlySpan<byte> textureList) => RawRecords(textureList).Select(Decode).ToArray();

    private static Texture? Decode(byte[] record)
    {
        if (!record.AsSpan(0, 8).SequenceEqual(record.AsSpan(8, 8)) || !record.AsSpan(0, 8).SequenceEqual(record.AsSpan(16, 8))) return null;
        var tiles = new Tile[23];
        for (int i = 0; i < 23; i++)
        {
            var d = record.AsSpan(i * 8, 8);
            bool low = i < 3;
            int side = low ? 32 : d[4] - d[0] + 1;
            if (d[5] != d[1] || d[4] < d[0] || d[1] + side > 256) return null;
            if (low ? d[0] % 2 != 0 || side != 32 || (d[6] & 0x88) != 0x08 : (d[6] & 0x88) != 0x88 || (i < 7 ? side != 32 : side is not (16 or 32)))
                return null;
            int x = low ? (d[6] & 7) * 128 + d[0] / 2 : (d[6] & 15) * 128 + d[0] - 1024;
            int y = ((d[6] & 16) != 0 ? 256 : 0) + d[1];
            int width = low ? 16 : side, paletteX, paletteY, rows;
            if (low) { paletteX = d[2] * 32 - 1024; paletteY = d[3] * 4; rows = 16; }
            else
            {
                ushort clut = BinaryPrimitives.ReadUInt16LittleEndian(d[2..]);
                if ((clut & 0x8000) != 0) return null;
                paletteX = ((clut & 63) * 16 - 512) * 2; paletteY = clut >> 6; rows = 1;
            }
            int paletteWidth = low ? 32 : 512;
            if (x < 0 || x + width > 1024 || y + side > 512 || paletteX < 0 || paletteX + paletteWidth > 1024 || paletteY + rows > 512) return null;
            tiles[i] = new(y * 1024 + x, width, side, paletteY * 1024 + paletteX, rows, (d[7] & 0x7F) != 0);
        }
        return new(tiles);
    }

    /// <summary>Sets texture <paramref name="texture"/>'s blend for see-through drawing (<see cref="AuthoredMaterial.SeeThrough"/>):
    /// bits 5-6 (the GPU's ABR) of the page byte (byte 6) of all 23 descriptors (2 in its LQ row, 21 in its HQ row), which
    /// the game copies into every packet's page word; Spyro the Dragon's own water textures carry 1 (added), Crystal
    /// Flight's ice 0. Nothing else of the record changes.</summary>
    public static void SetBlend(Span<byte> textureList, int texture, int blend)
    {
        int count = BinaryPrimitives.ReadInt32LittleEndian(textureList[4..]);
        if (count is <= 0 or > 512 || 8 + count * 184L > textureList.Length) throw new InvalidDataException("The level's texture list is malformed.");
        if (texture < 0 || texture >= count || blend is < 0 or > 3) throw new ArgumentOutOfRangeException(nameof(texture), "No such texture or blend.");
        for (int i = 0; i < 23; i++)
        {
            int at = (i < 2 ? 8 + texture * 16 + i * 8 : 8 + count * 16 + texture * 168 + (i - 2) * 8) + 6;
            textureList[at] = (byte)(textureList[at] & ~0x60 | blend << 5);
        }
    }

    /// <summary>Every texel texture <paramref name="texture"/> draws blends (<see cref="AuthoredMaterial.BlendAll"/>): bit 15 (the
    /// PlayStation's semi-transparency bit) is set in every colour of its palettes in <paramref name="vram"/> (normal, close
    /// and far tiles, every distance row) but 0x0000, which stays never drawn. The texels keep their colours; a face drawn
    /// solid ignores the bit, so a palette another texture shares draws as before there. False (nothing changed) for a
    /// texture that is animated or laid out unusually (<see cref="Records"/>).</summary>
    public static bool BlendAll(Span<byte> vram, ReadOnlySpan<byte> textureList, int texture)
    {
        if (vram.Length != 0x80000) throw new InvalidDataException("Terrain textures are in the level's 0x80000-byte VRAM upload.");
        var records = Records(textureList);
        if (texture < 0 || texture >= records.Count) throw new ArgumentOutOfRangeException(nameof(texture), "No such texture.");
        if (records[texture] is not { } record) return false;
        HashSet<int> done = [];
        for (int k = 0; k < record.Descriptors.Count; k++)
        {
            var tile = record.Descriptors[k];
            int colours = k < 3 ? 16 : 256;                                        // far: 4 bpp; normal and close: 8 bpp
            for (int row = 0; row < tile.PaletteRowCount; row++)
            {
                int at = tile.PaletteByteOffset + row * 1024;
                if (!done.Add(at)) continue;
                for (int i = 0; i < colours; i++)
                {
                    var c = vram.Slice(at + i * 2, 2);
                    ushort v = BinaryPrimitives.ReadUInt16LittleEndian(c);
                    if (v != 0) BinaryPrimitives.WriteUInt16LittleEndian(c, (ushort)(v | 0x8000));
                }
            }
        }
        return true;
    }

    private static byte[][] RawRecords(ReadOnlySpan<byte> textureList)
    {
        int count = BinaryPrimitives.ReadInt32LittleEndian(textureList[4..]);
        if (count is <= 0 or > 512 || 8 + count * 184L > textureList.Length) throw new InvalidDataException("The level's texture list is malformed.");
        var result = new byte[count][];
        for (int i = 0; i < count; i++)
        {
            result[i] = new byte[184];
            textureList.Slice(8 + i * 16, 16).CopyTo(result[i]);
            textureList.Slice(8 + count * 16 + i * 168, 168).CopyTo(result[i].AsSpan(16));
        }
        return result;
    }

    /// <summary>Pixel and palette rectangles (byte offset, row bytes, rows) of every record, decoded leniently so
    /// non-canonical textures are included (rectangles clipped to the upload).</summary>
    public static IReadOnlyList<IReadOnlyList<(int Offset, int Width, int Rows)>> Footprint(ReadOnlySpan<byte> textureList)
    {
        var result = new List<IReadOnlyList<(int, int, int)>>();
        foreach (byte[] r in RawRecords(textureList))
        {
            List<(int, int, int)> rects = [];
            for (int i = 0; i < 23; i++)
            {
                var d = r.AsSpan(i * 8, 8);
                bool low = i < 3;
                int side = low ? 32 : Math.Max(1, d[4] - d[0] + 1);
                int x = low ? (d[6] & 7) * 128 + d[0] / 2 : (d[6] & 15) * 128 + d[0] - 1024;
                int y = ((d[6] & 16) != 0 ? 256 : 0) + d[1];
                int width = low ? 16 : (d[6] >> 7 & 3) switch { 0 => (side + 1) / 2, 1 => side, _ => side * 2 };
                rects.Add(Clip(x, y, width, side));
                if (low) rects.Add(Clip(d[2] * 32 - 1024, d[3] * 4, 32, 16));
                else
                {
                    ushort clut = BinaryPrimitives.ReadUInt16LittleEndian(d[2..]);
                    int depth = d[6] >> 7 & 3;
                    rects.Add(Clip(((clut & 63) * 16 - 512) * 2, clut >> 6 & 0x1FF, depth == 0 ? 32 : depth == 1 ? 512 : 0, 1));
                }
            }
            result.Add(rects.Where(c => c.Item2 > 0 && c.Item3 > 0).ToArray());
        }
        return result;
        static (int, int, int) Clip(int x, int y, int w, int h)
        {
            int x0 = Math.Clamp(x, 0, 1024), y0 = Math.Clamp(y, 0, 512), x1 = Math.Clamp(x + w, 0, 1024), y1 = Math.Clamp(y + h, 0, 512);
            return (y0 * 1024 + x0, x1 - x0, y1 - y0);
        }
    }

    /// <summary>Textures merged into groups that share pixel or palette bytes.</summary>
    public static IReadOnlyList<IReadOnlyList<int>> SharingGroups(IReadOnlyList<IReadOnlyList<(int Offset, int Width, int Rows)>> footprint)
    {
        int[] parent = Enumerable.Range(0, footprint.Count).ToArray();
        int Find(int x) { while (parent[x] != x) x = parent[x] = parent[parent[x]]; return x; }
        int[] owner = new int[0x80000];
        Array.Fill(owner, -1);
        for (int t = 0; t < footprint.Count; t++)
            foreach (var (offset, width, rows) in footprint[t])
                for (int r = 0; r < rows; r++)
                    for (int b = offset + r * 1024, end = b + width; b < end; b++)
                    {
                        if (owner[b] < 0) owner[b] = t;
                        else { int a = Find(owner[b]), c = Find(t); if (a != c) parent[Math.Max(a, c)] = Math.Min(a, c); }
                    }
        return Enumerable.Range(0, footprint.Count).GroupBy(Find).Select(g => (IReadOnlyList<int>)g.Order().ToArray()).ToArray();
    }

    /// <summary>The level's VRAM upload with <paramref name="images"/> written into their textures.
    /// <paramref name="textureList"/> is the start of the level's model subfile.</summary>
    public static byte[] Write(ReadOnlySpan<byte> vram, ReadOnlySpan<byte> textureList, IReadOnlyDictionary<int, Image> images)
    {
        if (vram.Length != 0x80000) throw new InvalidDataException("Terrain textures are written into the level's 0x80000-byte VRAM upload.");
        var records = Records(textureList);
        foreach (var (id, image) in images)
        {
            if (id < 0 || id >= records.Count || image.Normal.Length != NormalSide * NormalSide || image.Close.Length != CloseSide * CloseSide)
                throw new InvalidDataException($"Texture {id} is not in this level, or its image has the wrong size.");
            if (records[id] == null)
                throw new InvalidDataException($"Texture {id} is animated or uses an unusual layout, so it can't take an image.");
        }
        byte[] output = vram.ToArray();
        foreach (var group in SharingGroups(Footprint(textureList)).Where(g => g.Any(images.ContainsKey)))
        {
            var missing = group.Where(t => !images.ContainsKey(t)).ToArray();
            if (missing.Length > 0)
                throw new InvalidDataException($"Terrain textures {string.Join(", ", group)} share their pixels or palettes in this level; " +
                    $"give {string.Join(", ", missing)} a new image as well (or none of them).");
            WriteGroup(vram, output, records!, group, images);
        }
        return output;
    }

    private static void WriteGroup(ReadOnlySpan<byte> original, byte[] output, IReadOnlyList<Texture?> records,
        IReadOnlyList<int> group, IReadOnlyDictionary<int, Image> images)
    {
        if (group.Any(t => images[t].SeeThrough)) { WriteSeeThroughGroup(original, output, records, group, images); return; }
        // One 256-colour palette for the whole group (normal and close tiers).
        var colours = group.SelectMany(t => images[t].Normal.Concat(images[t].Close)).Select(To15).ToArray();
        ushort[] palette = Palette(colours, 256);
        var lookup = new Dictionary<ushort, byte>();
        byte Index(Rgba32 c)
        {
            ushort k = To15(c);
            if (!lookup.TryGetValue(k, out byte i)) lookup[k] = i = (byte)Nearest(palette, k);
            return i;
        }
        byte[] paletteBytes = new byte[512];
        for (int i = 0; i < palette.Length; i++) BinaryPrimitives.WriteUInt16LittleEndian(paletteBytes.AsSpan(i * 2), palette[i]);

        HashSet<int> written = [];
        List<(int Offset, int Width, int Rows)> normalRects = [];
        foreach (int t in group)
            foreach (var d in records[t]!.Descriptors.Skip(3).Take(4)) normalRects.Add((d.PixelByteOffset, d.PixelRowByteLength, d.TileSide));
        bool InsideNormal(Tile d) => normalRects.Any(n =>
            Overlaps(d.PixelByteOffset, d.PixelRowByteLength, d.TileSide, n.Offset, n.Width, n.Rows));

        foreach (int t in group)
        {
            var image = images[t];
            var d = records[t]!.Descriptors;
            for (int q = 0; q < 4; q++)
            {
                var quarter = d[3 + q];
                int qx = QuarterCell(q).X * 32, qy = QuarterCell(q).Y * 32;
                if (written.Add(quarter.PixelByteOffset))
                    for (int y = 0; y < 32; y++)
                        for (int x = 0; x < 32; x++)
                            output[quarter.PixelByteOffset + y * 1024 + x] = Index(image.Normal[(qy + y) * NormalSide + qx + x]);
                paletteBytes.CopyTo(output, quarter.PaletteByteOffset);
            }
            for (int k = 0; k < 16; k++)
            {
                var tile = d[7 + k];
                paletteBytes.CopyTo(output, tile.PaletteByteOffset);
                if (InsideNormal(tile) || !written.Add(tile.PixelByteOffset)) continue;   // a window onto the normal pixels
                var (cx, cy) = CloseCell(k);
                int side = tile.TileSide, step = 32 / side;
                for (int y = 0; y < side; y++)
                    for (int x = 0; x < side; x++)
                        output[tile.PixelByteOffset + y * 1024 + x] = Index(image.Close[(cy * 32 + y * step) * CloseSide + cx * 32 + x * step]);
            }
            WriteFar(original, output, d[0], image.Normal, written);
        }
    }

    private static void WriteFar(ReadOnlySpan<byte> original, byte[] output, Tile far, Rgba32[] normal, HashSet<int> written)
    {
        if (!written.Add(far.PixelByteOffset)) return;
        var small = new (int R, int G, int B)[32 * 32];
        for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
            {
                int r = 0, g = 0, b = 0;
                for (int j = 0; j < 2; j++)
                    for (int i = 0; i < 2; i++) { var c = normal[(y * 2 + j) * NormalSide + x * 2 + i]; r += c.R; g += c.G; b += c.B; }
                small[y * 32 + x] = (r / 4, g / 4, b / 4);
            }
        ushort[] palette = Palette(small.Select(c => To15(new Rgba32((byte)c.R, (byte)c.G, (byte)c.B, 255))).ToArray(), 16);
        for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x += 2)
            {
                int a = Nearest(palette, To15(small[y * 32 + x])), b = Nearest(palette, To15(small[y * 32 + x + 1]));
                output[far.PixelByteOffset + y * 1024 + x / 2] = (byte)(a | b << 4);
            }
        // Distance rows: row 0 is the palette itself; row r applies the old row 0 -> row r fade, per channel.
        (double R, double G, double B) Rgb(ushort c) => ((c & 31) << 3, (c >> 5 & 31) << 3, (c >> 10 & 31) << 3);
        var fade = new ushort[far.PaletteRowCount, 16];
        for (int row = 0; row < far.PaletteRowCount; row++)
            for (int i = 0; i < 16; i++) fade[row, i] = BinaryPrimitives.ReadUInt16LittleEndian(original[(far.PaletteByteOffset + row * 1024 + i * 2)..]);
        ushort Old(int row, int i) => fade[row, i];
        for (int row = 0; row < far.PaletteRowCount; row++)
        {
            var fits = new (double A, double B)[3];
            for (int ch = 0; ch < 3; ch++)
            {
                double[] xs = Enumerable.Range(0, 16).Select(i => Channel(Rgb(Old(0, i)), ch)).ToArray();
                double[] ys = Enumerable.Range(0, 16).Select(i => Channel(Rgb(Old(row, i)), ch)).ToArray();
                double mx = xs.Average(), my = ys.Average(), vx = xs.Sum(v => (v - mx) * (v - mx));
                double slope = vx > 0 ? xs.Zip(ys).Sum(p => (p.First - mx) * (p.Second - my)) / vx : mx > 0 ? my / mx : 1;
                fits[ch] = (slope, my - slope * mx);
            }
            for (int i = 0; i < 16; i++)
            {
                var c = Rgb(palette[i]);
                byte F(int ch) => (byte)Math.Clamp(Math.Round(fits[ch].A * Channel(c, ch) + fits[ch].B), 0, 255);
                ushort faded = To15(new Rgba32(F(0), F(1), F(2), 255));
                BinaryPrimitives.WriteUInt16LittleEndian(output.AsSpan(far.PaletteByteOffset + row * 1024 + i * 2), faded);
            }
        }
    }

    /// <summary><see cref="WriteGroup"/> for a group with a see-through picture (<see cref="Image.SeeThrough"/>): the same tiles,
    /// with palettes that keep never-drawn (0x0000), blended (bit 15) and solid texels apart.</summary>
    private static void WriteSeeThroughGroup(ReadOnlySpan<byte> original, byte[] output, IReadOnlyList<Texture?> records,
        IReadOnlyList<int> group, IReadOnlyDictionary<int, Image> images)
    {
        ushort Key(int t, Rgba32 c) => images[t].SeeThrough ? SeeThroughKey(c) : To15(c);
        ushort[] palette = SeeThroughPalette([.. group.SelectMany(t => images[t].Normal.Concat(images[t].Close).Select(c => Key(t, c)))], 256);
        var lookup = new Dictionary<ushort, byte>();
        byte Index(int t, Rgba32 c)
        {
            ushort k = Key(t, c);
            if (!lookup.TryGetValue(k, out byte i)) lookup[k] = i = (byte)NearestKey(palette, k);
            return i;
        }
        byte[] paletteBytes = new byte[512];
        for (int i = 0; i < palette.Length; i++) BinaryPrimitives.WriteUInt16LittleEndian(paletteBytes.AsSpan(i * 2), palette[i]);

        HashSet<int> written = [];
        List<(int Offset, int Width, int Rows)> normalRects = [];
        foreach (int t in group)
            foreach (var d in records[t]!.Descriptors.Skip(3).Take(4)) normalRects.Add((d.PixelByteOffset, d.PixelRowByteLength, d.TileSide));
        bool InsideNormal(Tile d) => normalRects.Any(n =>
            Overlaps(d.PixelByteOffset, d.PixelRowByteLength, d.TileSide, n.Offset, n.Width, n.Rows));

        foreach (int t in group)
        {
            var image = images[t];
            var d = records[t]!.Descriptors;
            for (int q = 0; q < 4; q++)
            {
                var quarter = d[3 + q];
                int qx = QuarterCell(q).X * 32, qy = QuarterCell(q).Y * 32;
                if (written.Add(quarter.PixelByteOffset))
                    for (int y = 0; y < 32; y++)
                        for (int x = 0; x < 32; x++)
                            output[quarter.PixelByteOffset + y * 1024 + x] = Index(t, image.Normal[(qy + y) * NormalSide + qx + x]);
                paletteBytes.CopyTo(output, quarter.PaletteByteOffset);
            }
            for (int k = 0; k < 16; k++)
            {
                var tile = d[7 + k];
                paletteBytes.CopyTo(output, tile.PaletteByteOffset);
                if (InsideNormal(tile) || !written.Add(tile.PixelByteOffset)) continue;   // a window onto the normal pixels
                var (cx, cy) = CloseCell(k);
                int side = tile.TileSide, step = 32 / side;
                for (int y = 0; y < side; y++)
                    for (int x = 0; x < side; x++)
                        output[tile.PixelByteOffset + y * 1024 + x] = Index(t, image.Close[(cy * 32 + y * step) * CloseSide + cx * 32 + x * step]);
            }
            if (image.SeeThrough) WriteSeeThroughFar(output, d[0], image.Normal, written);
            else WriteFar(original, output, d[0], image.Normal, written);
        }
    }

    /// <summary>The far tile of a see-through picture: each 2x2 block of the normal picture is never drawn when three or four
    /// of its texels are, else blended when at least as many blend as are solid (its colour the average of the drawn
    /// ones); sixteen colours; its distance rows fade to black (row r keeps (16 - r)/16 of each colour, bit 15 kept), as
    /// Spyro the Dragon's own water textures fade (Twilight Harbor, Icy Flight), so it thins out with distance.</summary>
    private static void WriteSeeThroughFar(byte[] output, Tile far, Rgba32[] normal, HashSet<int> written)
    {
        if (!written.Add(far.PixelByteOffset)) return;
        var keys = new ushort[32 * 32];
        for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
            {
                int r = 0, g = 0, b = 0, drawn = 0, blended = 0;
                for (int j = 0; j < 2; j++)
                    for (int i = 0; i < 2; i++)
                    {
                        var c = normal[(y * 2 + j) * NormalSide + x * 2 + i];
                        if (c.A == 0) continue;
                        r += c.R; g += c.G; b += c.B; drawn++;
                        if (c.A < 255) blended++;
                    }
                keys[y * 32 + x] = drawn <= 1 ? (ushort)0
                    : (ushort)(To15((r / drawn, g / drawn, b / drawn)) | (blended * 2 >= drawn ? 0x8000 : 0));
            }
        ushort[] palette = SeeThroughPalette(keys, 16);
        for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x += 2)
                output[far.PixelByteOffset + y * 1024 + x / 2] = (byte)(NearestKey(palette, keys[y * 32 + x]) | NearestKey(palette, keys[y * 32 + x + 1]) << 4);
        for (int row = 0; row < far.PaletteRowCount; row++)
            for (int i = 0; i < 16; i++)
                BinaryPrimitives.WriteUInt16LittleEndian(output.AsSpan(far.PaletteByteOffset + row * 1024 + i * 2), FadeToBlack(palette[i], row));
    }

    /// <summary>A see-through palette colour in distance row <paramref name="row"/> of 16: (16 - row)/16 of it, bit 15 kept;
    /// 0x0000 (never drawn) stays.</summary>
    internal static ushort FadeToBlack(ushort colour, int row)
    {
        if (colour == 0) return 0;
        int F(int v) => (v * (16 - row) + 8) / 16;
        int rgb = F(colour & 31) | F(colour >> 5 & 31) << 5 | F(colour >> 10 & 31) << 10;
        return (colour & 0x8000) != 0 ? (ushort)(rgb | 0x8000) : (ushort)(rgb == 0 ? 0x0421 : rgb);
    }

    /// <summary>A texel of a see-through picture as the game stores it: alpha 0 → 0x0000 (never drawn), 1-254 → its colour
    /// with bit 15 (blended), 255 → its colour (solid).</summary>
    internal static ushort SeeThroughKey(Rgba32 c) => c.A == 0 ? (ushort)0 : (ushort)(To15(c) | (c.A < 255 ? 0x8000 : 0));

    /// <summary>Up to <paramref name="size"/> colours for see-through texels (<see cref="SeeThroughKey"/>): 0x0000 when some are
    /// never drawn, then the blended and the solid colours, each kind with its own share of the rest (by how many different
    /// colours it has; median cut within a kind when they do not all fit). Unused entries repeat the last colour.</summary>
    internal static ushort[] SeeThroughPalette(ushort[] keys, int size)
    {
        bool clear = keys.Contains((ushort)0);
        ushort[] blended = [.. keys.Where(k => (k & 0x8000) != 0).Select(k => (ushort)(k & 0x7FFF))];
        ushort[] solid = [.. keys.Where(k => k != 0 && (k & 0x8000) == 0)];
        int room = size - (clear ? 1 : 0), db = blended.Distinct().Count(), ds = solid.Distinct().Count();
        int forBlended = db + ds <= room ? db : ds == 0 ? room : db == 0 ? 0 : Math.Clamp((int)Math.Round(room * (double)db / (db + ds)), 1, room - 1);
        int forSolid = db + ds <= room ? ds : room - forBlended;
        List<ushort> result = [];
        if (clear) result.Add(0);
        if (forBlended > 0) result.AddRange(Palette(blended, forBlended).Select(c => (ushort)(c | 0x8000)));
        if (forSolid > 0) result.AddRange(Palette(solid, forSolid));
        if (result.Count == 0) result.Add(0);
        while (result.Count < size) result.Add(result[^1]);
        return [.. result];
    }

    /// <summary>The palette entry for a see-through texel: 0x0000 for one never drawn, else the nearest colour of the same kind
    /// (blended or solid).</summary>
    internal static int NearestKey(ushort[] palette, ushort key)
    {
        if (key == 0 && Array.IndexOf(palette, (ushort)0) is int clear and >= 0) return clear;
        bool blended = (key & 0x8000) != 0;
        int best = -1, bestDistance = int.MaxValue;
        for (int pass = 0; pass < 2 && best < 0; pass++)
            for (int i = 0; i < palette.Length; i++)
            {
                ushort p = palette[i];
                if (p == 0 || pass == 0 && ((p & 0x8000) != 0) != blended) continue;
                int dr = (p & 31) - (key & 31), dg = (p >> 5 & 31) - (key >> 5 & 31), db = (p >> 10 & 31) - (key >> 10 & 31);
                int distance = dr * dr + dg * dg + db * db;
                if (distance < bestDistance) { bestDistance = distance; best = i; if (distance == 0) break; }
            }
        return Math.Max(best, 0);
    }

    private static double Channel((double R, double G, double B) c, int ch) => ch == 0 ? c.R : ch == 1 ? c.G : c.B;

    private static bool Overlaps(int a, int aw, int ar, int b, int bw, int br)
    {
        int ay = a / 1024, ax = a % 1024, by = b / 1024, bx = b % 1024;
        return ax < bx + bw && bx < ax + aw && ay < by + br && by < ay + ar;
    }

    /// <summary>15-bit colour; black becomes the darkest non-transparent colour.</summary>
    public static ushort To15(Rgba32 c) => To15((c.R, c.G, c.B));
    private static ushort To15((int R, int G, int B) c)
    {
        static int Five(int v) => Math.Clamp((v + 4) >> 3, 0, 31);
        int value = Five(c.R) | Five(c.G) << 5 | Five(c.B) << 10;
        return (ushort)(value == 0 ? 0x0421 : value);
    }

    private static int Nearest(ushort[] palette, ushort colour)
    {
        int best = 0, bestDistance = int.MaxValue;
        for (int i = 0; i < palette.Length; i++)
        {
            int dr = (palette[i] & 31) - (colour & 31), dg = (palette[i] >> 5 & 31) - (colour >> 5 & 31), db = (palette[i] >> 10 & 31) - (colour >> 10 & 31);
            int distance = dr * dr + dg * dg + db * db;
            if (distance < bestDistance) { bestDistance = distance; best = i; if (distance == 0) break; }
        }
        return best;
    }

    /// <summary>Up to <paramref name="size"/> colours: the distinct colours when they fit, else median cut. Unused
    /// entries repeat the last colour.</summary>
    private static ushort[] Palette(ushort[] colours, int size)
    {
        var distinct = colours.Distinct().ToList();
        List<ushort> result;
        if (distinct.Count <= size) result = distinct;
        else
        {
            List<List<ushort>> boxes = [colours.ToList()];
            int Channel5(ushort c, int ch) => c >> (5 * ch) & 31;
            while (boxes.Count < size)
            {
                var box = boxes.OrderByDescending(b => b.Count).First();
                if (box.Count < 2) break;
                int ch = Enumerable.Range(0, 3).MaxBy(k => box.Max(c => Channel5(c, k)) - box.Min(c => Channel5(c, k)));
                box.Sort((p, q) => Channel5(p, ch).CompareTo(Channel5(q, ch)));
                boxes.Remove(box);
                boxes.Add(box.GetRange(0, box.Count / 2)); boxes.Add(box.GetRange(box.Count / 2, box.Count - box.Count / 2));
            }
            result = boxes.Where(b => b.Count > 0).Select(b => To15(((int)b.Average(c => (c & 31) << 3), (int)b.Average(c => (c >> 5 & 31) << 3), (int)b.Average(c => (c >> 10 & 31) << 3)))).ToList();
        }
        while (result.Count < size) result.Add(result[^1]);
        return [.. result];
    }
}
