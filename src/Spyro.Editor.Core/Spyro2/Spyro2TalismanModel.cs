using System.Buffers.Binary;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>The look of a talisman placed as a collectible (<see cref="Spyro2ObjectiveKind.Talisman"/>): the level's own
/// talisman picture from the game's Guidebook, stood up as a turning card the size of Spyro, so it reads as "a talisman,
/// go get it" and as nothing else (an orb is a gold ring round a sphere, a gem a small faceted jewel).
/// <list type="bullet">
/// <item>The pictures: WAD entry 4 holds the Guidebook's 32 page images, each a 256 x 96 block of texture memory the
/// Guidebook loads to (512, 128) (0x8004DE1C: entry 4 + page x 0xC000); page = level index + 1 (0x80018C48). The level
/// page draws the talisman as element 14 of its table (0x80063EC0): 64 x 48 8-bit texels at (640, 128), palette (512,
/// 222), i.e. the block's halfwords x 128-159, rows 0-47, palette row 94 (colour 0 see-through). Glimmer's is the Magic
/// Pick, Idol Springs' the idol, Sunny Beach's the turtle, and so on for the 14 talisman levels.</item>
/// <item>The model: the picture cut into 8 x 8 texel cells, every cell that holds a part of the picture one two-sided
/// square (so far away the game's far faces, coloured with each cell's average, still show the talisman's shape), in the
/// model's y-z plane, <see cref="Width"/> across and <see cref="Height"/> tall standing on the object's origin; the
/// object turns (the objectives' pass). The picture is brought down to 15 colours and copied into the level's empty
/// texture memory as 4-bit texels (16 x 48 halfwords) with its palette stack (16 x 8): a few hundred bytes.</item>
/// </list></summary>
public static class Spyro2TalismanModel
{
    /// <summary>WAD entry with the Guidebook's page images.</summary>
    public const int GuidebookEntry = 4;
    public const int PageBytes = 0xC000, PageWidth = 256, PageRows = 96;
    /// <summary>The talisman picture in a page block: halfword x, row, size in texels, palette row.</summary>
    public const int PictureX = 128, PictureY = 0, PictureWidth = 64, PictureHeight = 48, PaletteRow = 94;
    /// <summary>The page's other picture of it, shown until the player has it: the talisman's hollow pressed into the parchment
    /// (element 13), as large, 4-bit, and its own 16 colours.</summary>
    public const int HollowX = 108, HollowY = 0, HollowPaletteX = 176, HollowPaletteRow = 57;
    /// <summary>The card's size (world units: 16 to an editor unit): 80 x 60 editor units, so the talisman in it stands
    /// a little taller than a Gemcutter (54) and twice an orb, and Spyro sees it from afar.</summary>
    public const int Width = 1280, Height = 960;
    public const int CellTexels = 8;
    private const int CellHalfwords = CellTexels / 4;
    /// <summary>The one a person holds out: 52 x 39 editor units, in cells of 16 texels.</summary>
    public const int GivenWidth = 832, GivenHeight = 624, GivenCellTexels = 16;
    /// <summary>The corner colour the picture is drawn with (128 = as stored; a little over to shine).</summary>
    public const byte Shine = 150;
    /// <summary>The 14 levels with a talisman (Glimmer to Hurricos', Aquaria Towers, Sunny Beach; Skelos Badlands to
    /// Breeze Harbor, Zephyr; Scorch to Fracture Hills): the other pages repeat a neighbour's picture or show something else.</summary>
    public static readonly IReadOnlySet<int> TalismanLevels = new HashSet<int> { 1, 2, 3, 4, 5, 6, 10, 11, 12, 13, 15, 16, 17, 18 };

    /// <summary>The level's talisman picture from the game's Guidebook (64 x 48, colours as stored, 0 = see-through), or
    /// null when the page holds none (a level without a talisman, or a disc laid out otherwise).</summary>
    public static ushort[]? Picture(Spyro2Disc disc, Spyro2Level level)
    {
        if (!TalismanLevels.Contains(level.TemplateIndex)) return null;
        byte[] pages;
        try { pages = disc.WadEntry(GuidebookEntry); }
        catch (Exception e) when (e is InvalidDataException or IOException or ArgumentOutOfRangeException) { return null; }
        return Picture(pages, level.TemplateIndex);
    }

    /// <summary>The talisman picture of page <paramref name="levelIndex"/> + 1 of the Guidebook's pages (null: none there).</summary>
    public static ushort[]? Picture(byte[] pages, int levelIndex)
    {
        int page = levelIndex + 1;
        if (pages.Length < (page + 1) * PageBytes) return null;
        int at = page * PageBytes;
        ushort Half(int x, int y) => BinaryPrimitives.ReadUInt16LittleEndian(pages.AsSpan(at + (y * PageWidth + x) * 2, 2));
        var picture = new ushort[PictureWidth * PictureHeight];
        int opaque = 0;
        for (int y = 0; y < PictureHeight; y++)
            for (int x = 0; x < PictureWidth; x++)
            {
                int index = Half(PictureX + x / 2, PictureY + y) >> (8 * (x & 1)) & 0xFF;
                ushort c = Half(index, PaletteRow);
                picture[y * PictureWidth + x] = c;
                if ((c & 0x7FFF) != 0) opaque++;
            }
        // A talisman fills a good part of its frame and leaves its corners see-through (a world picture fills all of it).
        bool corners = (picture[0] & 0x7FFF) == 0 && (picture[PictureWidth - 1] & 0x7FFF) == 0 && (picture[^1] & 0x7FFF) == 0 && (picture[^PictureWidth] & 0x7FFF) == 0;
        return corners && opaque >= PictureWidth * PictureHeight / 6 ? picture : null;
    }

    /// <summary>The picture brought down to at most 15 colours (index 0 see-through): the 4-bit texels (two a byte, low
    /// first, a row 32 bytes) and the 16-colour palette, colours as stored (a black kept black with its top bit, so it does
    /// not turn see-through).</summary>
    public static (byte[] Texels, ushort[] Palette) FourBit(ushort[] picture)
    {
        // Median cut over the opaque colours (5-bit channels), then each texel to its nearest.
        var colours = picture.Where(c => (c & 0x7FFF) != 0).Select(c => (R: c & 31, G: c >> 5 & 31, B: c >> 10 & 31)).ToList();
        var boxes = new List<List<(int R, int G, int B)>> { colours };
        while (boxes.Count < 15)
        {
            var widest = boxes.Where(b => b.Count > 1).OrderByDescending(Spread).FirstOrDefault();
            if (widest is null || Spread(widest) == 0) break;
            boxes.Remove(widest);
            int ch = Channel(widest);
            var sorted = widest.OrderBy(c => ch == 0 ? c.R : ch == 1 ? c.G : c.B).ToList();
            boxes.Add(sorted[..(sorted.Count / 2)]); boxes.Add(sorted[(sorted.Count / 2)..]);
        }
        // The boxes' means, then each colour to its nearest mean and the means again: a small bright spot keeps a colour of its own.
        var centres = boxes.Where(b => b.Count > 0).Select(b => (R: b.Average(c => c.R), G: b.Average(c => c.G), B: b.Average(c => c.B))).ToArray();
        for (int round = 0; round < 12; round++)
        {
            var groups = colours.GroupBy(c => { int best = 0; double near = double.MaxValue; for (int k = 0; k < centres.Length; k++) { double r = centres[k].R - c.R, g = centres[k].G - c.G, b = centres[k].B - c.B, d = r * r + g * g + b * b; if (d < near) { near = d; best = k; } } return best; });
            foreach (var g in groups.ToList()) centres[g.Key] = (g.Average(c => c.R), g.Average(c => c.G), g.Average(c => c.B));
        }
        var palette = new ushort[16];
        var means = centres.Select(c => (R: (int)Math.Round(c.R), G: (int)Math.Round(c.G), B: (int)Math.Round(c.B))).Distinct().Take(15).ToList();
        for (int i = 0; i < means.Count; i++)
        {
            var (r, g, b) = means[i];
            palette[i + 1] = (ushort)(r | g << 5 | b << 10 | (r + g + b == 0 ? 0x8000 : 0));
        }
        var texels = new byte[picture.Length / 2];
        for (int i = 0; i < picture.Length; i++)
        {
            ushort c = picture[i];
            int best = 0;
            if ((c & 0x7FFF) != 0)
            {
                int r = c & 31, g = c >> 5 & 31, b = c >> 10 & 31, bestD = int.MaxValue;
                for (int k = 0; k < means.Count; k++)
                {
                    int d = (means[k].R - r) * (means[k].R - r) + (means[k].G - g) * (means[k].G - g) + (means[k].B - b) * (means[k].B - b);
                    if (d < bestD) { bestD = d; best = k + 1; }
                }
            }
            texels[i / 2] |= (byte)(best << (4 * (i & 1)));
        }
        return (texels, palette);

        static int Spread(List<(int R, int G, int B)> b) => b.Count == 0 ? 0 : Math.Max(b.Max(c => c.R) - b.Min(c => c.R), Math.Max(b.Max(c => c.G) - b.Min(c => c.G), b.Max(c => c.B) - b.Min(c => c.B)));
        static int Channel(List<(int R, int G, int B)> b)
        {
            int r = b.Max(c => c.R) - b.Min(c => c.R), g = b.Max(c => c.G) - b.Min(c => c.G), bl = b.Max(c => c.B) - b.Min(c => c.B);
            return r >= g && r >= bl ? 0 : g >= bl ? 1 : 2;
        }
    }

    /// <summary>The talisman model (Spyro 2's animated model layout, <see cref="Spyro2ModelWriter"/>) with its picture and
    /// palette written into the level's texture memory <paramref name="vram"/> (its half, as <paramref name="space"/>
    /// keeps it) and faded as the level's models fade (<paramref name="fade"/>): the picture in one block where there is
    /// room for it, else cell by cell into the gaps a crowded level leaves (2 x 8 halfwords each). Null when the level has
    /// no room for its colours or its cells (the caller then gives it the reward's shine). <paramref name="given"/>: the
    /// smaller one a person holds out (<see cref="Spyro2GivenTalisman"/>), in larger cells; without room for those in the
    /// small ones, which it shares with a talisman placed in the level.</summary>
    public static byte[]? Build(ushort[] picture, Spyro2TextureSpace space, byte[] vram, Spyro2PaletteStacks fade, uint[] steps, bool given = false, bool small = false)
    {
        int CellTexels = given && !small ? GivenCellTexels : Spyro2TalismanModel.CellTexels;
        var (texels, palette) = FourBit(picture);
        // (A placed talisman's colours are found by their first row: its fade was worked out before it was among the level's models.)
        var clutAt = (small ? Row() : null) ?? Spyro2PaletteStacks.Place(space, vram, fade.Stack(palette), out _);
        if (clutAt is null) return null;
        ushort clut = (ushort)(((clutAt.Value.X + 512) / 16 & 0x3F) | (clutAt.Value.Y << 6));
        int columns = PictureWidth / CellTexels, rows = PictureHeight / CellTexels;
        void Put(int sx, int sy, int w, int h, int dx, int dy)
        {
            // w, h: halfwords, rows of the picture from (sx, sy) halfwords, rows.
            for (int y = 0; y < h; y++)
                texels.AsSpan((sy + y) * PictureWidth / 2 + sx * 2, w * 2).CopyTo(vram.AsSpan(((dy + y) * Spyro2TextureSpace.Side + dx) * 2));
            space.Wrote(dx, dy, w, h);
        }
        (int X, int Y)? Row()
        {
            for (int y = 0; y + Spyro2PaletteStacks.Rows <= Spyro2TextureSpace.Side; y++)
                for (int x = 0; x + 16 <= Spyro2TextureSpace.Side; x += 16)
                    if (Enumerable.Range(0, 16).All(i => space.Texel(x + i, y) == palette[i])) return (x, y);
            return null;
        }
        // Where a small cell of the picture already lies (a placed talisman's), with its corners inside one page.
        (int X, int Y)? Have(int sx, int sy)
        {
            const int w = CellHalfwords, h = Spyro2TalismanModel.CellTexels;
            ushort Mine(int x, int y) => BinaryPrimitives.ReadUInt16LittleEndian(texels.AsSpan((sy + y) * PictureWidth / 2 + (sx + x) * 2));
            for (int y = 0; y + h < Spyro2TextureSpace.Side; y++)
                for (int x = 0; x + w <= Spyro2TextureSpace.Side; x++)
                {
                    if (x % 64 + w > 63 || y % 256 + h > 255) continue;
                    bool same = true;
                    for (int j = 0; j < h && same; j++) for (int i = 0; i < w && same; i++) same = BinaryPrimitives.ReadUInt16LittleEndian(vram.AsSpan(((y + j) * Spyro2TextureSpace.Side + x + i) * 2)) == Mine(i, j);
                    if (same) return (x, y);
                }
            return null;
        }
        static (byte Page, int U, int V) At(int x, int y)
        {
            int pageX = x / 64 * 64, pageY = y / 256 * 256;
            return ((byte)((pageX + 512) / 64 & 15 | pageY / 256 << 4), (x - pageX) * 4, y - pageY);
        }
        // (One row and a few texels of margin, so the far corner's u and v stay within a byte.)
        if (!small && space.Find(PictureWidth / 4, PictureHeight + 1, 63, 1) is { } spot)
        {
            Put(0, 0, PictureWidth / 4, PictureHeight, spot.X, spot.Y);
            var (page, u0, v0) = At(spot.X, spot.Y);
            return Spyro2ModelWriter.Write(Spec(picture, (cx, cy) => (page, u0 + cx * CellTexels, v0 + cy * CellTexels), clut, given, small), steps);
        }
        var cells = new Dictionary<(int, int), (byte Page, int U, int V)>();
        for (int cy = 0; cy < rows; cy++)
            for (int cx = 0; cx < columns; cx++)
            {
                if (!Holds(picture, cx, cy, CellTexels)) continue;
                if (small && Have(cx * CellTexels / 4, cy * CellTexels) is { } have) { cells[(cx, cy)] = At(have.X, have.Y); continue; }
                if (space.Find(CellTexels / 4, CellTexels + 1, 63, 1) is not { } c) return null;
                Put(cx * CellTexels / 4, cy * CellTexels, CellTexels / 4, CellTexels, c.X, c.Y);
                cells[(cx, cy)] = At(c.X, c.Y);
            }
        return Spyro2ModelWriter.Write(Spec(picture, (cx, cy) => cells[(cx, cy)], clut, given, small), steps);
    }

    private static bool Holds(ushort[] picture, int cx, int cy, int CellTexels)
    {
        for (int y = cy * CellTexels; y < (cy + 1) * CellTexels; y++)
            for (int x = cx * CellTexels; x < (cx + 1) * CellTexels; x++)
                if ((picture[y * PictureWidth + x] & 0x7FFF) != 0) return true;
        return false;
    }

    /// <summary>The card's spec: each cell of the picture that holds a part of it, its texels at <paramref name="cell"/>
    /// (page byte, u and v of its top-left texel) with palette <paramref name="clut"/>. <paramref name="given"/>: the one a
    /// person holds out: smaller, round its middle (as the game's models of them lie), its far copy the near one.</summary>
    public static Spyro2ModelSpec Spec(ushort[] picture, Func<int, int, (byte Page, int U, int V)> cell, ushort clut, bool given = false, bool small = false)
    {
        int CellTexels = given && !small ? GivenCellTexels : Spyro2TalismanModel.CellTexels, Width = given ? GivenWidth : Spyro2TalismanModel.Width, Height = given ? GivenHeight : Spyro2TalismanModel.Height;
        int columns = PictureWidth / CellTexels, rows = PictureHeight / CellTexels;
        float cellW = Width / (float)columns, cellH = Height / (float)rows;
        var vertexOf = new Dictionary<(int, int), int>();
        var vertices = new List<(int X, int Y, int Z)>();
        int Vertex(int gx, int gy)
        {
            if (vertexOf.TryGetValue((gx, gy), out int i)) return i;
            // Model axes: x forward, y right, z down; the picture's top row highest, its bottom on the origin.
            vertices.Add((0, (int)MathF.Round((gx - columns / 2f) * cellW), -(int)MathF.Round((rows - gy) * cellH) + (given ? Height / 2 : 0)));
            return vertexOf[(gx, gy)] = vertices.Count - 1;
        }
        var faces = new List<Spyro2ModelFace>();
        var far = new List<(byte, byte, byte)>();
        var shine = (Shine, Shine, Shine);
        for (int cy = 0; cy < rows; cy++)
            for (int cx = 0; cx < columns; cx++)
            {
                long r = 0, g = 0, b = 0, n = 0;
                for (int y = cy * CellTexels; y < (cy + 1) * CellTexels; y++)
                    for (int x = cx * CellTexels; x < (cx + 1) * CellTexels; x++)
                    {
                        ushort c = picture[y * PictureWidth + x];
                        if ((c & 0x7FFF) == 0) continue;
                        r += c & 31; g += c >> 5 & 31; b += c >> 10 & 31; n++;
                    }
                if (n == 0) continue;
                int a = Vertex(cx, cy), bR = Vertex(cx + 1, cy), c2 = Vertex(cx + 1, cy + 1), d = Vertex(cx, cy + 1);
                var (page, cu, cv) = cell(cx, cy);
                byte uL = (byte)cu, uR = (byte)(cu + CellTexels), vT = (byte)cv, vB = (byte)(cv + CellTexels);
                faces.Add(new([a, d, c2], [shine, shine, shine], true, new Spyro2FaceTexture(page, 0, clut, [(uL, vT), (uL, vB), (uR, vB)])));
                faces.Add(new([a, c2, bR], [shine, shine, shine], true, new Spyro2FaceTexture(page, 0, clut, [(uL, vT), (uR, vB), (uR, vT)])));
                // Far away: the cell's own colour (its average), as bright as it is drawn near.
                byte R8(long s) => (byte)Math.Min(255, s * 8 / n * Shine / 128);
                var avg = (R8(r), R8(g), R8(b));
                for (int k = 0; k < 6; k++) far.Add(avg);
            }
        if (faces.Count == 0) throw new InvalidDataException("The talisman picture is empty.");
        var frame = vertices.ToArray();
        // (Two frames, both the same: the game sets a handed talisman's next frame to 1.)
        if (given) return new Spyro2ModelSpec([new Spyro2ModelAnimation([frame, frame], [1, 1], [-1, -1])], faces, [.. Enumerable.Repeat((byte)0xFF, 16)], null) { ShareNearFaces = true, PackQuads = true };
        return new Spyro2ModelSpec([new Spyro2ModelAnimation([frame], [1], [-1])], faces, [.. Enumerable.Repeat((byte)0xFF, 16)], null) { FarColours = far };
    }
}
