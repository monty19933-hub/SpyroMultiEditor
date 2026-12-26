using System.Buffers.Binary;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.Core.Objectives;

/// <summary>A small picture: a 15-bit colour a pixel (red in the low bits, as the PlayStation keeps it), or -1 where the
/// background shows.</summary>
public sealed record HudPicture(int Width, int Height, int[] Pixels)
{
    public int this[int x, int y] => Pixels[y * Width + x];

    /// <summary>The picture made smaller: each new pixel takes the mean of what it covers, and the background shows where
    /// that is mostly background.</summary>
    public HudPicture Shrunk(int width, int height)
    {
        int[] pixels = new int[width * height];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                // Areas in whole units: a source pixel is width x height of them, a new one Width x Height.
                long covered = 0, red = 0, green = 0, blue = 0;
                for (int v = y * Height / height; v * height < (y + 1) * Height; v++)
                    for (int u = x * Width / width; u * width < (x + 1) * Width; u++)
                    {
                        long part = (long)(Math.Min((u + 1) * width, (x + 1) * Width) - Math.Max(u * width, x * Width)) *
                            (Math.Min((v + 1) * height, (y + 1) * Height) - Math.Max(v * height, y * Height));
                        int c = this[u, v];
                        if (c < 0) continue;
                        covered += part; red += part * (c & 31); green += part * (c >> 5 & 31); blue += part * (c >> 10 & 31);
                    }
                int Mean(long sum) => (int)((2 * sum + covered) / (2 * covered));
                pixels[y * width + x] = 2 * covered < (long)Width * Height ? -1 : Mean(red) | Mean(green) << 5 | Mean(blue) << 10;
            }
        return new(width, height, pixels);
    }

    /// <summary>A picture one pixel wide, made wider.</summary>
    internal HudPicture Widened(int width) => new(width, Height, [.. Pixels.SelectMany(c => Enumerable.Repeat(c, width))]);
}

/// <summary>Spyro 2: Ripto's Rage!'s own orb counter as pictures, drawn from the player's disc: the turning orb, the big
/// golden digits and the letters of ORBS.
/// <para>The orb is class 113's still model, drawn the way the game's still-model routine draws it for its screen display
/// (USA executable 0x80046FE0-0x800480C0, read and followed step by step): the same turn, lean, depth and projection in
/// the console's own whole-number arithmetic, the same facet lighting of the glass ball (a dark opaque far side seen
/// through a half see-through lit near side) and the same drawing order. The steps were compared with the running game at
/// all 64 turn steps: the drawing commands are the game's own, and the pictures differ from its pixels only by its dither.</para></summary>
public static class Spyro2OrbPictures
{
    /// <summary>The counter's settings (0x80052FE4, 0x8005304C): where the orb's middle is when settled, its depth, its lean.</summary>
    internal const int MiddleX = 240, MiddleY = 198, Depth = 2176, Lean = 12;
    // The projection the display uses and how much the 512-pixel-wide mode squashes a height (2560 / 4096).
    private const int Projection = 341, One = 4096, Upright = 2560;
    /// <summary>The orb's picture: its pixels lie in these columns and rows round the middle for every turn step.</summary>
    public const int OrbLeft = 214, OrbTop = 182, OrbWidth = 50, OrbHeight = 31;
    public const int DigitWidth = 24, DigitHeight = 16, LetterWidth = 12, LetterHeight = 9;
    /// <summary>Where the display puts things, from the orb's middle: the count's last digit, the word, the next letters.</summary>
    internal const int DigitX = 182 - MiddleX, DigitTensX = -DigitWidth, DigitY = -6, WordY = -3;
    internal static ReadOnlySpan<byte> LetterX => [32, 45, 57, 68];
    private const string Level = "Summer Forest";
    // The level's picture sheet: the light of a comet's star (a quarter of it, its middle at the lower right) and of its
    // tail (brightest along its middle), with their colours. The game's own packets in the middle of a burst name them.
    private const int StarX = 896, StarY = 256, StarV = 32, StarClut = 0x443F, StarSize = 32;
    private const int GlowX = 576, GlowY = 256, GlowU = 32, GlowV = 192, GlowClut = 0x41FE, GlowSize = 32;
    private const int OrbClass = 113;
    private const uint ExeBase = 0x8000F800, FacetColours = 0x80064460, DigitTable = 0x8006351C;
    // The display's font sheet: page (512, 256), the letters' colours at (544, 292) and the word's gold (the display's word shade).
    private const int SheetY = 256, LetterClut = 0x4922, DigitShade = 192;
    private static readonly (int U, int V)[] Letters = [(168, 0), (204, 0), (12, 0), (216, 0)];
    private static readonly (int R, int G, int B) WordGold = (248, 224, 16);
    // The lighting matrix's rows are alike: one light, from above, in front and to the left.
    private static readonly int[] Light = [-1916, -3065, -3072];
    private const int Shine = 1472;

    private sealed record Drawn(int Bucket, bool SeeThrough, (int X, int Y)[] Corners, (int R, int G, int B)[] Colours,
        (int U, int V)[]? Texture, int Clut, int Page);

    /// <summary>The orb at a turn step (0-255), 50 x 31 pixels.</summary>
    public static HudPicture Orb(Source source, int yaw)
    {
        var picture = new Canvas(OrbLeft, OrbTop, OrbWidth, OrbHeight);
        foreach (var face in Faces(source, yaw).OrderByDescending(f => f.Bucket)) picture.Draw(face, source.Vram);
        return picture.Picture();
    }

    /// <summary>A digit as the counter shows it, 24 x 16 pixels.</summary>
    public static HudPicture Digit(Source source, int digit)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan((uint)digit, 9u);
        var cell = source.Executable.AsSpan((int)(DigitTable - ExeBase) + 4 * digit, 4);
        // The table: where the cell lies in the font sheet and its colour row (0x800520CC).
        int clut = 0x4020 + (cell[3] << 6) + (cell[2] & 3);
        return Cell(source, cell[0], cell[1], DigitWidth, DigitHeight, clut, (DigitShade, DigitShade, DigitShade));
    }

    /// <summary>A letter of ORBS in the counter's gold, 12 x 9 pixels.</summary>
    public static HudPicture Letter(Source source, int letter) =>
        Cell(source, Letters[letter].U, Letters[letter].V, LetterWidth, LetterHeight, LetterClut, WordGold);

    /// <summary>A quarter of a comet's star, its middle at the lower right (a light: what is black adds nothing).</summary>
    public static HudPicture Star(Source source, int width, int height) => LightOf(source, StarX, StarY, 0, StarV, StarSize, StarSize, StarClut, width, height);

    /// <summary>A comet's tail across: the same all along it.</summary>
    public static HudPicture Glow(Source source, int width, int height) => LightOf(source, GlowX, GlowY, GlowU, GlowV, 1, GlowSize, GlowClut, 1, height).Widened(width);

    private static HudPicture LightOf(Source source, int pageX, int pageY, int u, int v, int width, int height, int clut, int toWidth, int toHeight)
    {
        int[] pixels = [.. Enumerable.Range(0, width * height).Select(i => Texel(source.Vram, pageX, pageY, u + i % width, v + i / width, clut))];
        var small = new HudPicture(width, height, pixels).Shrunk(toWidth, toHeight);
        return small with { Pixels = [.. small.Pixels.Select(c => c == 0 ? -1 : c)] };
    }

    /// <summary>What the pictures are drawn from: the orb's model, the level's video memory (x 512 to 1023) and the executable.</summary>
    public sealed record Source(byte[] Model, byte[] Vram, byte[] Executable);

    public static Source Read(Spyro2Disc disc)
    {
        byte[] executable = disc.Executable();
        var models = Spyro2Models.Parse(Spyro2Levels.Find(Level), Spyro2Levels.ReadEntry(disc, Spyro2Levels.Find(Level)), executable);
        var orb = models.Find(OrbClass);
        if (orb is null || orb.Animated) throw new InvalidDataException($"The Spyro 2 disc's {Level} has no orb model.");
        // A still model: its part count, its height, two words, where its faces and colours start and where its first part
        // does. The part's own face and colour offsets count from the former (the game adds the difference on loading).
        byte[] bytes = models.ModelBytes(orb);
        int faces = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(16)), part = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(20));
        if (part < 24 || faces < part + 16 || faces + 4 > bytes.Length) throw new InvalidDataException("The Spyro 2 orb's model is not the one the game has.");
        byte[] first = bytes[part..];
        for (int at = 8; at < 16; at += 2)
            BinaryPrimitives.WriteUInt16LittleEndian(first.AsSpan(at), (ushort)(BinaryPrimitives.ReadUInt16LittleEndian(first.AsSpan(at)) + faces - part));
        return new(first, models.Vram, executable);
    }

    private static HudPicture Cell(Source source, int u, int v, int width, int height, int clut, (int R, int G, int B) shade)
    {
        int[] pixels = new int[width * height];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                int texel = Texel(source.Vram, 512, SheetY, u + x, v + y, clut);
                pixels[y * width + x] = texel == 0 ? -1 : Pack(Shaded(texel, shade));
            }
        return new(width, height, pixels);
    }

    // ---- The console's arithmetic ----

    private static int Sine(int angle) => (int)Math.Round(One * Math.Sin(2 * Math.PI * (angle & 255) / 256), MidpointRounding.AwayFromZero);
    private static int Saturate(long v) => (int)Math.Clamp(v, short.MinValue, short.MaxValue);
    private static int[] Turned(int[,] m, int[] v)
    {
        int[] r = new int[3];
        for (int i = 0; i < 3; i++) r[i] = Saturate((long)m[i, 0] * v[0] + (long)m[i, 1] * v[1] + (long)m[i, 2] * v[2] >> 12);
        return r;
    }

    private static int[,] Turn(int yaw, int lean)
    {
        int[,] m = { { One, 0, 0 }, { 0, Upright, 0 }, { 0, 0, One } };
        void About(int angle, int first, int second)
        {
            if (angle == 0) return;
            int s = Sine(angle), c = Sine(angle + 64);
            int[] a = new int[3], b = new int[3];
            (a[first], a[second], b[first], b[second]) = (c, s, -s, c);
            int[] x = Turned(m, a), y = Turned(m, b);
            for (int i = 0; i < 3; i++) { m[i, first] = x[i]; m[i, second] = y[i]; }
        }
        About(yaw, 0, 2); About(lean, 1, 2);
        return m;
    }

    /// <summary>The console's quick division of the projection by a depth (its reciprocal table and one refining step).</summary>
    private static long Divide(int projection, int depth)
    {
        if (projection >= 2 * depth) return 0x1FFFF;
        int shift = System.Numerics.BitOperations.LeadingZeroCount((uint)depth) - 16;
        long n = (long)projection << shift, d = (long)depth << shift;
        int index = (int)((d & 0x7FFF) + 0x40 >> 7), guess = Math.Max(0, (0x40000 / (index + 0x100) + 1) / 2 - 0x101) + 0x101;
        d = 0x2000080 - d * guess >> 8;
        d = 0x80 + d * guess >> 8;
        return Math.Min(0x1FFFF, n * d + 0x8000 >> 16);
    }

    private static int Winding((int X, int Y) a, (int X, int Y) b, (int X, int Y) c) =>
        a.X * b.Y + b.X * c.Y + c.X * a.Y - a.X * c.Y - b.X * a.Y - c.X * b.Y;

    private static List<Drawn> Faces(Source source, int yaw)
    {
        byte[] model = source.Model;
        uint Word(int at) => at >= 0 && at + 4 <= model.Length ? BinaryPrimitives.ReadUInt32LittleEndian(model.AsSpan(at))
            : throw new InvalidDataException("The Spyro 2 orb's model ends too soon.");
        uint Facet(int i) => BinaryPrimitives.ReadUInt32LittleEndian(source.Executable.AsSpan((int)(FacetColours - ExeBase) + 4 * i));
        int count = (int)(Word(0) >> 8 & 0xFF), depth = Depth >> 1;
        int[,] m = Turn(yaw, Lean);
        var points = new (int X, int Y)[count];
        int[] far = new int[count];
        for (int i = 0; i < count; i++)
        {
            int packed = (int)Word(16 + 4 * i);
            uint xy = (uint)((packed << 10 >> 21) + (packed << 20 >> 20 << 16));
            int[] v = [(short)xy, (short)(xy >> 16), packed >> 21];
            long Row(int r, int offset) => ((long)offset << 12) + (long)m[r, 0] * v[0] + (long)m[r, 1] * v[1] + (long)m[r, 2] * v[2] >> 12;
            far[i] = (int)Math.Clamp(Row(2, depth), 0, 0xFFFF);
            long scale = Divide(Projection, far[i]);
            points[i] = ((int)(scale * Saturate(Row(0, 0)) + ((long)MiddleX << 16) >> 16), (int)(scale * Saturate(Row(1, 0)) + ((long)MiddleY << 16) >> 16));
        }

        List<Drawn> drawn = [];
        int faces = (int)(Word(8) & 0xFFFF), colours = (int)(Word(8) >> 16), end = faces + 4 + (int)Word(faces);
        for (int at = faces + 4; at < end;)
        {
            uint corners = Word(at), look = Word(at + 4);
            bool textured = (int)look < 0, lit = (look & 2) != 0;
            uint[] texture = textured ? [Word(at + 8), Word(at + 12), Word(at + 16)] : [];
            at += textured ? 20 : 8;
            int[] v = [(int)(corners >> 21 & 127), (int)(corners >> 14 & 127), (int)(corners >> 7 & 127), (int)(corners & 127)];
            var p = v.Select(i => points[i]).ToArray();
            int first = Winding(p[0], p[1], p[2]);
            bool four = v[2] != v[3], away = false;
            int[] show = [0, 1, 2];
            if (four)
            {
                int second = Winding(p[3], p[1], p[2]);
                if (first < 0) show = second > 0 ? [0, 1, 2, 3] : [0, 1, 2];
                else if (second > 0) show = [3, 1, 2];
                else if (lit && second < 0) (show, away) = ([0, 1, 2, 3], true);
                else continue;
            }
            else if (first == 0) continue;
            else if (first < 0) { if (!lit) continue; away = true; }
            var at2 = show.Select(i => p[i]).ToArray();
            // Three corners count one of them twice: a flat face its third, a coloured one its second.
            int distance = show.Sum(i => far[v[i]]) + (show.Length == 4 ? 0 : far[v[lit ? show[2] : 1]]);
            if (lit)
            {
                int[] normal = Turned(m, [(sbyte)(look >> 15), (sbyte)(look >> 7), (sbyte)(look >> 23)]);
                long towards = (long)Light[0] * normal[0] + (long)Light[1] * normal[1] + (long)Light[2] * normal[2];
                int light = (int)(towards >> 8);
                bool glass = (look & 1) != 0;
                uint own = Facet(glass ? 0 : 2), lift = Facet(glass ? 1 : 3);
                if (away) { light >>= 2; own >>= 1; }
                int Channel(int shift)
                {
                    int value = (int)(own >> shift & 0xFF) * 16 + (int)((lift >> shift & 0xFF) * 16 * (long)Saturate(light) >> 12);
                    if (light > Shine) value += 8 * (light - Shine);
                    return Math.Clamp(value, 0, One - 1) >> 4;
                }
                var colour = (Channel(0), Channel(8), Channel(16));
                drawn.Add(new((distance >> 5) + (away ? 16 : 0), !away, at2, [.. at2.Select(_ => colour)], null, 0, 0));
                continue;
            }
            distance += ((int)corners >> 28) * 32;
            (int, int, int) Colour(int corner)
            {
                uint c = Word(colours + (int)(look >> 22 - 7 * corner & 0x1FC));
                return ((int)(c & 0xFF), (int)(c >> 8 & 0xFF), (int)(c >> 16 & 0xFF));
            }
            uint[] uv = textured ? [texture[0] & 0xFFFF, texture[1] & 0xFFFF, texture[2] & 0xFFFF, texture[2] >> 16] : [];
            drawn.Add(new(distance >> 5, false, at2, [.. show.Select(Colour)],
                textured ? [.. show.Select(i => ((int)(uv[i] & 0xFF), (int)(uv[i] >> 8)))] : null,
                textured ? (int)(texture[0] >> 16) : 0, textured ? (int)(texture[1] >> 16 & 0x7FFF) : 0));
        }
        return drawn;
    }

    // ---- Drawing ----

    /// <summary>A 4-bit texel's colour (0: nothing is drawn there).</summary>
    private static int Texel(byte[] vram, int pageX, int pageY, int u, int v, int clut)
    {
        int index = vram[1024 * (pageY + (v & 255)) + 2 * (pageX - 512) + ((u & 255) >> 1)] >> 4 * (u & 1) & 15;
        int at = 1024 * (clut >> 6) + 2 * (((clut & 63) << 4) - 512 + index);
        return BinaryPrimitives.ReadUInt16LittleEndian(vram.AsSpan(at)) & 0x7FFF;
    }

    /// <summary>A texel under a shade (128 shows it as painted), in eighths of the screen's 32 steps.</summary>
    private static (int R, int G, int B) Shaded(int texel, (double R, double G, double B) shade)
    {
        int One(int shift, double by) => (int)Math.Min(255, (texel >> shift & 31) * 8 * by / 128);
        return (One(0, shade.R), One(5, shade.G), One(10, shade.B));
    }

    private static (int R, int G, int B) Shaded(int texel, (int R, int G, int B) shade) => Shaded(texel, ((double)shade.R, shade.G, shade.B));
    private static int Pack((int R, int G, int B) c) => c.R >> 3 | c.G >> 3 << 5 | c.B >> 3 << 10;

    private sealed class Canvas(int left, int top, int width, int height)
    {
        private readonly (int R, int G, int B)[] _pixels = new (int, int, int)[width * height];
        private readonly bool[] _drawn = new bool[width * height];

        public void Draw(Drawn face, byte[] vram)
        {
            Triangle(face, 0, 1, 2, vram);
            if (face.Corners.Length == 4) Triangle(face, 1, 2, 3, vram);
        }

        private void Triangle(Drawn face, int a, int b, int c, byte[] vram)
        {
            if (Winding(face.Corners[a], face.Corners[b], face.Corners[c]) < 0) (b, c) = (c, b);
            var (p, q, r) = (face.Corners[a], face.Corners[b], face.Corners[c]);
            double area = Winding(p, q, r);
            if (area == 0) return;
            // A pixel on an edge belongs to the triangle right of it or below it.
            static bool Inside(double e, (int X, int Y) from, (int X, int Y) to) =>
                e > 0 || e == 0 && (to.Y < from.Y || to.Y == from.Y && to.X > from.X);
            for (int y = Math.Max(top, Math.Min(p.Y, Math.Min(q.Y, r.Y))); y < Math.Min(top + height, 1 + Math.Max(p.Y, Math.Max(q.Y, r.Y))); y++)
                for (int x = Math.Max(left, Math.Min(p.X, Math.Min(q.X, r.X))); x < Math.Min(left + width, 1 + Math.Max(p.X, Math.Max(q.X, r.X))); x++)
                {
                    double wa = Winding(q, r, (x, y)), wb = Winding(r, p, (x, y)), wc = Winding(p, q, (x, y));
                    if (!Inside(wa, q, r) || !Inside(wb, r, p) || !Inside(wc, p, q)) continue;
                    (wa, wb, wc) = (wa / area, wb / area, wc / area);
                    var (ca, cb, cc) = (face.Colours[a], face.Colours[b], face.Colours[c]);
                    var shade = (R: wa * ca.R + wb * cb.R + wc * cc.R, G: wa * ca.G + wb * cb.G + wc * cc.G, B: wa * ca.B + wb * cb.B + wc * cc.B);
                    var colour = ((int)shade.R, (int)shade.G, (int)shade.B);
                    if (face.Texture is { } uv)
                    {
                        int u = (int)(wa * uv[a].U + wb * uv[b].U + wc * uv[c].U + 1e-6), v = (int)(wa * uv[a].V + wb * uv[b].V + wc * uv[c].V + 1e-6);
                        int texel = Texel(vram, (face.Page & 15) * 64, (face.Page & 16) * 16, u, v, face.Clut);
                        if (texel == 0) continue;
                        colour = Shaded(texel, shade);
                    }
                    int at = (y - top) * width + x - left;
                    var under = _pixels[at];
                    if (face.SeeThrough) colour = ((colour.Item1 + under.R) / 2, (colour.Item2 + under.G) / 2, (colour.Item3 + under.B) / 2);
                    (_pixels[at], _drawn[at]) = (colour, true);
                }
        }

        public HudPicture Picture() => new(width, height, [.. _pixels.Select((c, i) => _drawn[i] ? Pack(c) : -1)]);
    }
}
