using System.Buffers.Binary;
using System.Text.RegularExpressions;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>A talisman in the look of the new land it lies on (owner, 2026-12-22: "randomly generate a talisman look for whatever
/// the theme is of the level too, so this snowy area could have a snowy looking talisman"): the level's own talisman from
/// the Guidebook (<see cref="Spyro2TalismanModel"/>), brought down in size and recoloured, on a plate whose shape and
/// colours are the land's: a snowflake, a sun, the moon in a night sky, a star, a leaf's drop, a winged disc, a shield, a
/// ship's wheel, a flower, a worn stone. It is drawn as the game's pictures are: soft, a pale rim round it. The plate carries
/// the pattern of the picture the level's walls are drawn with most. The theme is
/// told by the land's name ("a random level (SNOWY PASS, seed 5)"), so a project saved before has it too; a level with its
/// own ground keeps the game's talisman. The picture is the size of the game's (64 x 48) and takes its place on the
/// Guidebook's page as well (<see cref="WithTalismans"/>), and a small one on the pause screen's panel (<see cref="OnPauseScreen"/>); so has the
/// one a person of the level hands over (<see cref="Dress"/>).</summary>
public static partial class Spyro2ThemedTalisman
{
    [ThreadStatic] internal static bool Off;

    public enum Theme { Meadow, Stone, Dusk, Desert, Ice, Magic, Swamp, Sky, Castle, Harbour }

    private const int W = Spyro2TalismanModel.PictureWidth, H = Spyro2TalismanModel.PictureHeight;
    /// <summary>The plate's middle across and its radius; how wide the game's pale rim is round its pictures; the samples a texel's
    /// side is drawn with.</summary>
    private const double Cx = 32, R = 17.8, Rim = 2.4;
    private const int Fine = 4;

    // Each theme's plate and its own piece on it, dark to light.
    private sealed record Colours((int R, int G, int B)[] Plate, (int R, int G, int B)[] Piece);
    private static readonly IReadOnlyDictionary<Theme, Colours> Paint = new Dictionary<Theme, Colours>
    {
        [Theme.Meadow] = new([(28, 72, 24), (72, 152, 48), (184, 224, 96)], [(120, 72, 8), (232, 176, 40), (255, 248, 176)]),
        [Theme.Stone] = new([(56, 56, 52), (124, 122, 110), (204, 200, 180)], [(40, 80, 32), (104, 160, 64), (208, 232, 144)]),
        [Theme.Dusk] = new([(12, 12, 40), (34, 34, 92), (84, 80, 160)], [(88, 88, 116), (184, 188, 216), (255, 255, 240)]),
        [Theme.Desert] = new([(128, 56, 16), (224, 136, 48), (255, 224, 128)], [(16, 88, 96), (48, 176, 176), (192, 248, 224)]),
        [Theme.Ice] = new([(32, 72, 152), (112, 176, 240), (240, 252, 255)], [(72, 96, 176), (196, 216, 248), (255, 255, 255)]),
        [Theme.Magic] = new([(88, 16, 120), (184, 72, 216), (255, 184, 248)], [(16, 96, 128), (56, 208, 216), (224, 255, 248)]),
        [Theme.Swamp] = new([(32, 44, 20), (92, 112, 44), (176, 184, 88)], [(88, 40, 96), (168, 88, 168), (240, 184, 224)]),
        [Theme.Sky] = new([(64, 112, 184), (168, 208, 248), (255, 255, 255)], [(136, 88, 16), (240, 184, 56), (255, 252, 192)]),
        [Theme.Castle] = new([(96, 16, 24), (192, 40, 48), (248, 136, 112)], [(128, 80, 8), (240, 184, 40), (255, 248, 176)]),
        [Theme.Harbour] = new([(72, 40, 28), (152, 92, 60), (224, 168, 120)], [(64, 68, 76), (152, 160, 172), (248, 252, 255)]),
    };
    // The moon in dusk's night; the sea behind the harbour's wheel; the ice in the snowflake's middle.
    private static readonly (int R, int G, int B)[] Moon = [(104, 80, 176), (176, 152, 236), (244, 236, 255)], Sea = [(8, 28, 52), (24, 76, 116), (72, 144, 184)], Deep = [(12, 28, 92), (32, 72, 164), (96, 148, 224)];

    /// <summary>The theme of a new ground by what it is called (null: no random level's name, or one of the player's own).</summary>
    public static Theme? Of(string? ground)
    {
        if (ground is null || RandomLevel().Match(ground) is not { Success: true } m) return null;
        return Generation.LevelThemes.NameKind(m.Groups[1].Value) switch
        {
            0 => Theme.Meadow, 1 => Theme.Stone, 2 => Theme.Dusk, 3 => Theme.Desert, 4 => Theme.Ice, 5 => Theme.Magic, 6 => Theme.Swamp, 7 => Theme.Sky, 8 => Theme.Castle, 9 => Theme.Harbour, _ => null,
        };
    }

    [GeneratedRegex(@"^a random level \((.+), seed -?\d+\)$", RegexOptions.CultureInvariant)]
    private static partial Regex RandomLevel();

    /// <summary>The level's talisman as it is to look: the game's own, or on a random level's ground the one of its theme.
    /// <paramref name="entry"/>: the level's data as built (its wall's picture is on the plate); <paramref name="card"/>: as
    /// <see cref="Make"/>.</summary>
    public static ushort[]? Picture(Spyro2Disc disc, Spyro2Level level, Spyro2NewGround? ground, byte[] entry, bool card = false) =>
        Spyro2TalismanModel.Picture(disc, level) is not { } own ? null : Off || Of(ground?.Name) is not { } theme ? own : Make(own, theme, Pattern(level, entry), card);

    /// <summary>The light and dark of the picture most of the level's walls are drawn with (32 x 32, 0-1, half its middle), or
    /// null.</summary>
    internal static float[]? Pattern(Spyro2Level level, byte[] entry)
    {
        try
        {
            var data = Spyro2LevelData.Parse(level, entry);
            var area = new Dictionary<int, double>();
            foreach (var f in data.Sectors.SelectMany(s => s.NearFaces))
            {
                if (f.Texture < 0 || f.Corners.Length < 3) continue;
                var a = f.Corners[^1]; var b = f.Corners[^2]; var c = f.Corners[^3];
                double nx = (b.Y - a.Y) * (double)(c.Z - a.Z) - (b.Z - a.Z) * (double)(c.Y - a.Y), ny = (b.Z - a.Z) * (double)(c.X - a.X) - (b.X - a.X) * (double)(c.Z - a.Z), nz = (b.X - a.X) * (double)(c.Y - a.Y) - (b.Y - a.Y) * (double)(c.X - a.X);
                double size = Math.Sqrt(nx * nx + ny * ny + nz * nz);
                if (size > 0 && Math.Abs(nz) / size < 0.6) area[f.Texture] = area.GetValueOrDefault(f.Texture) + size;
            }
            foreach (int id in area.OrderByDescending(a => a.Value).ThenBy(a => a.Key).Select(a => a.Key).Take(4))
            {
                if (id >= data.Textures.Count || Spyro2TexturePicture.FromLevel(data.Vram, data.Textures[id], "") is not { SeeThrough: false } p) continue;
                var light = new float[32 * 32];
                for (int y = 0; y < 32; y++)
                    for (int x = 0; x < 32; x++)
                    {
                        // (The top left quarter: 32 x 32 texels at 8 bits.)
                        ushort c = p.QuarterPalettes[0][p.Quarters[0][y * Spyro2TexturePicture.QuarterRowHalfwords + x / 2] >> 8 * (x & 1) & 0xFF];
                        light[y * 32 + x] = Light(c);
                    }
                float lo = light.Order().ElementAt(light.Length / 20), hi = light.Order().ElementAt(light.Length * 19 / 20);
                // (A picture of one colour has no pattern: the next.)
                if (hi - lo < 0.06f) continue;
                return [.. light.Select(l => Math.Clamp((l - lo) / (hi - lo), 0, 1))];
            }
        }
        catch (Exception e) when (e is InvalidDataException or ArgumentException or IndexOutOfRangeException) { }
        return null;
    }

    private static float Light(ushort c) => (0.3f * (c & 31) + 0.59f * (c >> 5 & 31) + 0.11f * (c >> 10 & 31)) / 31;

    /// <summary>The talisman of a theme: <paramref name="own"/> (the game's picture of the level's talisman) small and recoloured on the
    /// theme's plate, with <paramref name="pattern"/> in it. <paramref name="card"/>: as it stands in the level (otherwise as the
    /// Guidebook shows it): a pale plate has a dark line round it there instead of the pale rim, which is lost against snow.</summary>
    public static ushort[] Make(ushort[] own, Theme theme, float[]? pattern, bool card = false)
    {
        if (Draw(own, theme, pattern) is not { } drawn) return own;
        bool line = card && theme is Theme.Ice or Theme.Sky;
        double around = line ? 1.5 : Rim;
        var away = Away([.. drawn.Select(c => c != null)], W * Fine, H * Fine, (int)Math.Ceiling(around * Fine));
        var made = new ushort[W * H];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                double r = 0, g = 0, b = 0; int n = 0;
                for (int j = y * Fine; j < (y + 1) * Fine; j++)
                    for (int i = x * Fine; i < (x + 1) * Fine; i++)
                    {
                        int k = j * W * Fine + i;
                        if (drawn[k] is not { } c)
                        {
                            if (away[k] / Fine > around) continue;
                            double t = Step(0, 1.6, away[k] / Fine);
                            c = line ? Shade(Paint[theme].Plate, 0, 0.62) : (168 + 26 * t, 160 + 26 * t, 154 + 22 * t);
                        }
                        r += c.R; g += c.G; b += c.B; n++;
                    }
                if (n * 2 < Fine * Fine || x == 0 && y is 0 or H - 1 || x == W - 1 && y is 0 or H - 1) continue;
                made[y * W + x] = Stored(r / n, g / n, b / n);
            }
        // (The Guidebook's palette holds 255: the rarest colours take the nearest of the others.)
        var kept = made.Where(c => c != 0).GroupBy(c => c).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).Select(g => g.Key).Take(255).ToHashSet();
        static int Apart(ushort a, ushort b) { int r = (a & 31) - (b & 31), g = (a >> 5 & 31) - (b >> 5 & 31), l = (a >> 10 & 31) - (b >> 10 & 31); return r * r + g * g + l * l; }
        for (int i = 0; i < made.Length; i++) if (made[i] != 0 && !kept.Contains(made[i])) made[i] = kept.OrderBy(c => c).MinBy(c => Apart(c, made[i]));
        return made;
    }

    private static ushort Stored(double r, double g, double b)
    {
        static int C(double v) => Math.Clamp((int)Math.Round(v * 31 / 255), 0, 31);
        int c = C(r) | C(g) << 5 | C(b) << 10;
        return (ushort)(c == 0 ? 0x0421 : c);
    }

    /// <summary>The talisman itself, without a rim, <see cref="Fine"/> samples to a texel (null: outside it); null when the game's
    /// picture shows nothing.</summary>
    private static (double R, double G, double B)?[]? Draw(ushort[] own, Theme theme, float[]? pattern)
    {
        var (plate, piece) = Paint[theme];
        // The game's picture without its pale rim (three texels of it), its extent and its darks and lights.
        bool Solid(int x, int y) => x >= 0 && y >= 0 && x < W && y < H && (own[y * W + x] & 0x7FFF) != 0;
        var core = new bool[W * H]; int x0 = W, x1 = 0, y0 = H, y1 = 0; List<float> lights = [];
        foreach (int rim in new[] { 3, 1, 0 })
        {
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    bool inside = Solid(x, y);
                    for (int j = -rim; j <= rim && inside; j++) for (int i = -rim; i <= rim && inside; i++) if (i * i + j * j <= rim * rim && !Solid(x + i, y + j)) inside = false;
                    core[y * W + x] = inside;
                    if (!inside) continue;
                    x0 = Math.Min(x0, x); x1 = Math.Max(x1, x + 1); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y + 1); lights.Add(Light(own[y * W + x]));
                }
            if (lights.Count >= 60) break;
            lights.Clear(); x0 = W; x1 = 0; y0 = H; y1 = 0;
        }
        if (lights.Count == 0) return null;
        lights.Sort();
        double lo = lights[lights.Count / 20], hi = lights[Math.Max(0, lights.Count * 19 / 20 - 1)], fit = Math.Min(27.0 / (x1 - x0), 23.0 / (y1 - y0)), ox = (x0 + x1) / 2.0, oy = (y0 + y1) / 2.0;
        double small = theme == Theme.Harbour ? 0.80 : 0.92, middle = theme switch { Theme.Meadow or Theme.Stone => 26.2, Theme.Swamp => 24.8, _ => 24 };
        fit *= small;
        // Everything is drawn four times as fine and brought down, so that its edges and steps are soft.
        const int w = W * Fine, h = H * Fine;
        double X(int i) => (i + 0.5) / Fine - Cx;
        double Y(int j) => (j + 0.5) / Fine - middle;
        bool[] there = new bool[w * h], plateThere = new bool[w * h]; var light = new double[w * h];
        double Own(double u, double v)
        {
            // (Between the picture's texels, those of the talisman itself only.)
            double sum = 0, n = 0; int u0 = (int)Math.Floor(u - 0.5), v0 = (int)Math.Floor(v - 0.5);
            for (int j = v0; j <= v0 + 1; j++)
                for (int i = u0; i <= u0 + 1; i++)
                    if (i >= 0 && j >= 0 && i < W && j < H && core[j * W + i]) { double k = (1 - Math.Abs(u - 0.5 - i)) * (1 - Math.Abs(v - 0.5 - j)); sum += k * Light(own[j * W + i]); n += k; }
            return n < 0.5 ? double.NaN : Math.Clamp((sum / n - lo) / Math.Max(0.05, hi - lo), 0, 1);
        }
        double pieceY = theme switch { Theme.Swamp => 3, Theme.Castle => -1, _ => 0.5 };
        for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
            {
                double l = Own(ox + X(i) / fit, oy + (Y(j) - pieceY) / fit);
                there[j * w + i] = !double.IsNaN(l); light[j * w + i] = l;
                plateThere[j * w + i] = Outside(theme, X(i), Y(j)) <= 0 || !double.IsNaN(l);
            }
        var fromPiece = Away(there, w, h, 3 * Fine); var inPiece = Away([.. there.Select(t => !t)], w, h, Fine);
        var drawn = new (double R, double G, double B)?[w * h];
        for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
            {
                int k = j * w + i;
                if (there[k]) drawn[k] = Shade(piece, 0.10 + 0.90 * light[k], 0.62 + 0.38 * Step(0, 0.9, inPiece[k] / Fine));
                else if (plateThere[k])
                {
                    var c = Plate(theme, plate, pattern, X(i), Y(j), (i + 0.5) / Fine, (j + 0.5) / Fine);
                    // The piece's shadow on it, a little to the lower right.
                    double dark = 0.45 + 0.55 * Step(0.2, 2.4, Math.Min(fromPiece[k], fromPiece[Math.Max(0, j - 3) * w + Math.Max(0, i - 2)]) / Fine);
                    drawn[k] = (c.R * dark, c.G * dark, c.B * dark);
                }
            }
        return drawn;
    }

    /// <summary>A plate's colour at a point (from its middle), lit from the upper left; <paramref name="px"/>, <paramref name="py"/>: the
    /// same point in the picture, for the pattern.</summary>
    private static (double R, double G, double B) Plate(Theme theme, (int R, int G, int B)[] plate, float[]? pattern, double x, double y, double px, double py)
    {
        double grain = Grain(pattern, px, py) - 0.5;
        (double, double, double) Part(Func<double, double, double> outside, (int R, int G, int B)[] ramp, double strength)
        {
            double q = outside(x, y), gx = outside(x + 0.7, y) - outside(x - 0.7, y), gy = outside(x, y + 0.7) - outside(x, y - 0.7), g = Math.Max(1e-6, Math.Sqrt(gx * gx + gy * gy));
            double lit = -(gx * 0.5 + gy * 0.86) / g, edge = 1 - Step(1.4, 4.4, -q), flat = 0.44 + strength * grain - 0.10 * lit - 0.006 * y;
            return Shade(ramp, flat + (0.60 + 0.38 * lit - flat) * edge, 0.66 + 0.34 * Step(0, 1.2, -q));
        }
        if (theme == Theme.Dusk)
        {
            foreach (var (sx, sy, size) in new[] { (12.2, -6.8, 3.4), (5.2, -13.2, 2.8), (13.6, 5.4, 2.5) })
            {
                double star = Math.Pow(Math.Abs(x - sx), 0.62) + Math.Pow(Math.Abs(y - sy), 0.62) - Math.Pow(size, 0.62);
                if (star <= 0) return (255, 246, 196);
            }
            double Crescent(double a, double b) => Math.Max(Math.Sqrt((a + 1.6) * (a + 1.6) + b * b) - R * 0.86, R * 0.74 - Math.Sqrt((a - 5.2) * (a - 5.2) + (b + 2.6) * (b + 2.6)));
            if (Crescent(x, y) <= 0) return Part(Crescent, Moon, 0.35);
        }
        if (theme == Theme.Ice)
        {
            double Disc(double a, double b) => Math.Sqrt(a * a + b * b) - R * 0.70;
            if (Disc(x, y) <= 0) return Part(Disc, Deep, 0.5);
        }
        if (theme == Theme.Harbour)
        {
            double r = Math.Sqrt(x * x + y * y);
            double Felloe(double a, double b) => Math.Abs(Math.Sqrt(a * a + b * b) - R * 0.79) - R * 0.115;
            double Spoke(double a, double b) { var (along, across) = Arm(a, b, 8, 0); return across - 1.5; }
            if (r < R * 0.68) return r > R * 0.46 && Spoke(x, y) <= 0 ? Part(Spoke, plate, 0.3) : Shade(Sea, 0.42 + 0.5 * grain - 0.012 * y, 0.55 + 0.45 * Step(0, 2.4, R * 0.68 - r));
            if (r < R * 0.905) return Part(Felloe, plate, 0.4);
        }
        return Part((a, b) => Outside(theme, a, b), plate, 0.55);
    }

    private static double Grain(float[]? pattern, double x, double y)
    {
        if (pattern == null) return 0.5;
        x -= 0.5; y -= 0.5; int x0 = (int)Math.Floor(x), y0 = (int)Math.Floor(y); double u = x - x0, v = y - y0;
        double At(int i, int j) => pattern[(j & 31) * 32 + (i & 31)];
        return (At(x0, y0) * (1 - u) + At(x0 + 1, y0) * u) * (1 - v) + (At(x0, y0 + 1) * (1 - u) + At(x0 + 1, y0 + 1) * u) * v;
    }

    private static double Step(double from, double to, double at) { double t = Math.Clamp((at - from) / (to - from), 0, 1); return t * t * (3 - 2 * t); }

    /// <summary>How far each sample lies from the nearest of <paramref name="mask"/> (0 on it; at most <paramref name="reach"/> + 1).</summary>
    private static double[] Away(bool[] mask, int w, int h, int reach)
    {
        var near = (from j in Enumerable.Range(-reach, 2 * reach + 1) from i in Enumerable.Range(-reach, 2 * reach + 1) let d = Math.Sqrt(i * i + j * j) where d > 0 && d <= reach orderby d select (i, j, d)).ToArray();
        var away = new double[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (mask[y * w + x]) continue;
                away[y * w + x] = reach + 1;
                foreach (var (i, j, d) in near)
                    if (x + i >= 0 && x + i < w && y + j >= 0 && y + j < h && mask[(y + j) * w + x + i]) { away[y * w + x] = d; break; }
            }
        return away;
    }

    private static (double R, double G, double B) Shade((int R, int G, int B)[] ramp, double at, double bright)
    {
        at = Math.Clamp(at, 0, 1) * (ramp.Length - 1);
        int k = Math.Min((int)at, ramp.Length - 2); double t = at - k; var (a, b) = (ramp[k], ramp[k + 1]);
        return ((a.R + (b.R - a.R) * t) * bright, (a.G + (b.G - a.G) * t) * bright, (a.B + (b.B - a.B) * t) * bright);
    }

    // ---- The plates: how far a point (from the plate's middle, y down) lies outside, negative inside ----

    private static double Wave(double t) { t -= Math.Floor(t); return 1 - Math.Abs(2 * t - 1); }
    private static double Loop(double x, double y, double top) => Math.Abs(Math.Sqrt(x * x + (y - top) * (y - top)) - 3.2) - 1.5;
    private static double Box(double x, double y, double hx, double hy, double r)
    {
        double qx = Math.Abs(x) - hx + r, qy = Math.Abs(y) - hy + r, px = Math.Max(qx, 0), py = Math.Max(qy, 0);
        return Math.Sqrt(px * px + py * py) + Math.Min(Math.Max(qx, qy), 0) - r;
    }
    /// <summary>A point as seen from the nearest of a wheel's <paramref name="arms"/>: how far along it and how far beside it.</summary>
    private static (double Along, double Beside) Arm(double x, double y, int arms, double first)
    {
        double r = Math.Sqrt(x * x + y * y), s = (Math.Atan2(y, x) / (2 * Math.PI) + 0.25 + first) * arms + 0.5, a = Math.Abs(s - Math.Floor(s) - 0.5) * 2 * Math.PI / arms;
        return (r * Math.Cos(a), r * Math.Sin(a));
    }
    private static readonly double[] Worn = [1, .93, 1.02, .95, 1, .92, 1.03, .96, .99, .94];

    private static double Outside(Theme theme, double x, double y)
    {
        double r = Math.Sqrt(x * x + y * y), turn = Math.Atan2(y, x) / (2 * Math.PI);
        switch (theme)
        {
            case Theme.Meadow: return Math.Min(r - R * (0.90 - 0.10 * Math.Cos(16 * Math.PI * turn)), Loop(x, y, -R - 1));
            case Theme.Stone:
            {
                double wide = x / 1.18, t = Math.Atan2(y, wide) / (2 * Math.PI); t = (t - Math.Floor(t)) * 10;
                int i = Math.Min(9, (int)t);
                return Math.Min(Math.Sqrt(wide * wide + y * y) - R * 0.96 * (Worn[i] + (Worn[(i + 1) % 10] - Worn[i]) * (t - i)), Loop(x, y, -R - 0.5));
            }
            case Theme.Dusk: return r - R;
            case Theme.Desert: return r - R * (0.80 + 0.30 * Wave(turn * 12));
            case Theme.Ice:
            {
                // Six arms, each with a pair of spurs, round a disc.
                var (px, py) = Arm(x, y, 6, 0);
                double ux = px - R * 0.72, c = Math.Cos(1.0), n = Math.Sin(1.0);
                return Math.Min(r - R * 0.70, Math.Min(Box(px, py, R * 1.10, 2.4, 1), Box(ux * c + py * n - 3.5, -ux * n + py * c, 4.5, 1.9, 0.8)));
            }
            case Theme.Magic: return r - R * (0.70 + 0.42 * Math.Pow(Wave(turn * 5 - 0.25), 1.2));
            case Theme.Swamp:
                if (y >= -4) return Math.Sqrt(x * x + (y - 2) * (y - 2) * 1.1025) - R * 0.93;
                double up = (y + R + 3) / (R - 1);
                return up <= 0 ? 9 : (Math.Abs(x) - Math.Pow(up, 1.3) * R * 0.93) * 0.8;
            case Theme.Sky:
            {
                double d = r - R * 0.86;
                foreach (var (length, tilt) in new[] { (29.0, -0.42), (26.5, -0.08), (22.0, 0.28) })
                {
                    double c = Math.Cos(tilt), s = Math.Sin(tilt), u = (Math.Abs(x) * c + y * s - length / 2) / (length / 2), v = (-Math.Abs(x) * s + y * c) / 4.6;
                    d = Math.Min(d, (Math.Sqrt(u * u + v * v) - 1) * 4.6);
                }
                return d;
            }
            case Theme.Castle:
            {
                const double top = -R + 1;
                double low = (y - 2) / (R - 1.5), d = y < 2 ? Math.Max(Math.Abs(x) - R * 0.92, top - y) : y < R ? (Math.Abs(x) - R * 0.92 * Math.Sqrt(Math.Max(0, 1 - low * low))) * 0.8 : 9;
                return y < top + 4 && Math.Abs(x) is > 3.4 and < 8.6 ? Math.Max(d, top + 4 - y) : d;
            }
            default:
            {
                // A ship's wheel: its rim, and eight handles that thicken towards their ends.
                var (along, beside) = Arm(x, y, 8, 0);
                double u = (along - R * 1.10) / (R * 0.16), v = beside / 2.1;
                return Math.Min(r - R * 0.905, Math.Min(Box(along - R * 0.98, beside, R * 0.12, 1.2, 0.5), (Math.Sqrt(u * u + v * v) - 1) * 2.1));
            }
        }
    }

    // ---- The Guidebook ----

    /// <summary>The Guidebook's pages (<see cref="Spyro2TalismanModel.GuidebookEntry"/>) with these talismans where the game's were, by
    /// level: the same place, size and palette row, which nothing else on a level's page is drawn with; and their hollows where
    /// the game's were, in the page's own greys.</summary>
    public static byte[] WithTalismans(byte[] pages, IReadOnlyDictionary<int, ushort[]> pictures)
    {
        byte[] result = (byte[])pages.Clone();
        foreach (var (level, picture) in pictures)
        {
            int at = (level + 1) * Spyro2TalismanModel.PageBytes;
            if (picture.Length != W * H || at < 0 || at + Spyro2TalismanModel.PageBytes > pages.Length) throw new InvalidDataException("This is not the Spyro 2: Ripto's Rage! (USA) Guidebook.");
            var colours = picture.Where(c => (c & 0x7FFF) != 0).Distinct().Take(256).ToList();
            if (colours.Count > 255) throw new InvalidDataException("The talisman's picture has too many colours.");
            void Half(int x, int y, ushort v) => BinaryPrimitives.WriteUInt16LittleEndian(result.AsSpan(at + (y * Spyro2TalismanModel.PageWidth + x) * 2), v);
            for (int i = 0; i < 256; i++) Half(i, Spyro2TalismanModel.PaletteRow, i > 0 && i <= colours.Count ? colours[i - 1] : (ushort)0);
            var index = colours.Select((c, i) => (c, i)).ToDictionary(p => p.c, p => p.i + 1);
            int At(int x, int y) => index.GetValueOrDefault(picture[y * W + x]);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x += 2) Half(Spyro2TalismanModel.PictureX + x / 2, Spyro2TalismanModel.PictureY + y, (ushort)(At(x, y) | At(x + 1, y) << 8));
            var greys = Enumerable.Range(1, 15).Select(i => (Index: i, Light: Light(BinaryPrimitives.ReadUInt16LittleEndian(pages.AsSpan(at + (Spyro2TalismanModel.HollowPaletteRow * Spyro2TalismanModel.PageWidth + Spyro2TalismanModel.HollowPaletteX + i) * 2))))).ToArray();
            var hollow = Hollow([.. picture.Select(c => c != 0)], W, H); float dark = greys.Min(g => g.Light), pale = greys.Max(g => g.Light);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x += 4)
                {
                    int four = 0;
                    for (int k = 0; k < 4; k++)
                        if (hollow[y * W + x + k] is var l && !double.IsNaN(l)) four |= greys.MinBy(g => Math.Abs(g.Light - dark - l * (pale - dark))).Index << 4 * k;
                    Half(Spyro2TalismanModel.HollowX + x / 4, Spyro2TalismanModel.HollowY + y, (ushort)four);
                }
        }
        return result;
    }

    /// <summary>The hollow a talisman leaves in the parchment (0 the darkest to 1 the lightest; NaN outside it): its upper right in
    /// shadow, the light on its lower left edge, its floor a little under the paper.</summary>
    internal static double[] Hollow(bool[] outline, int w, int h, double size = 1, bool rim = true)
    {
        bool In(int x, int y) => x >= 0 && y >= 0 && x < w && y < h && outline[y * w + x];
        double Outside(double x, double y, double soft)
        {
            // How much of the ground round a point lies outside the talisman (weighed by nearness).
            double sum = 0, all = 0; int reach = (int)Math.Ceiling(soft * 2);
            for (int j = -reach; j <= reach; j++)
                for (int i = -reach; i <= reach; i++) { double k = Math.Exp(-(i * i + j * j) / (2 * soft * soft)); all += k; if (!In((int)Math.Round(x) + i, (int)Math.Round(y) + j)) sum += k; }
            return sum / all;
        }
        var hollow = new double[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (!In(x, y)) { hollow[y * w + x] = double.NaN; continue; }
                bool edge = rim && (!In(x - 1, y) || !In(x + 1, y) || !In(x, y - 1) || !In(x, y + 1));
                double shadow = Outside(x + 2 * size, y - 3 * size, 2.6 * size), light = Outside(x - 1, y + 1, 1.0 * size);
                hollow[y * w + x] = edge ? 0.76 : Math.Clamp(0.76 - 1.0 * Math.Max(0, shadow - 0.08) + 0.55 * Math.Max(0, light - 0.25), 0, 1);
            }
        return hollow;
    }

    // ---- The pause screen ----

    /// <summary>The picture beside the pause menu comes with each level's data, after its texture memory: 192 halfwords wide, 96 rows. In the 14
    /// talisman levels it holds the talisman twice, 40 x 32 texels at 4 bits, on the panel's own colour: its hollow, and the
    /// talisman in it (first texel across, palette row; the palettes start at halfword 160).</summary>
    private const int PanelAt = 0x80800, PanelWidth = 192, PanelRows = 96, SmallX = 128, SmallWidth = 40, SmallHeight = 32, SmallPaletteX = 160;
    private static readonly (int Texel, int PaletteRow) SmallHollow = (216, 60), SmallTalisman = (176, 61);

    /// <summary>A written level on new land with its talisman of one look wherever the game shows it: the one its person holds out
    /// (<see cref="Spyro2GivenTalisman"/>), the pause screen's, and, for the Guidebook, <see cref="Spyro2LevelWriteResult.Talisman"/>.
    /// Where the person's has no room and none is placed in the level, the game's own stays in all of them.</summary>
    internal static Spyro2LevelWriteResult Dress(Spyro2Disc disc, Spyro2Level level, Spyro2NewGround? ground, Spyro2LevelWriteResult result)
    {
        if (Off || level.TemplateIndex != level.Index || Of(ground?.Name) is not { } theme || Spyro2TalismanModel.Picture(disc, level) is not { } own) return result;
        var pattern = Pattern(level, result.Entry); byte[] exe = disc.Executable();
        var given = Spyro2GivenTalisman.Wear(level, result.Entry, Spyro2GivenTalisman.ClassOf(exe, level), Make(own, theme, pattern, card: true), Spyro2Models.ShiftTable(exe));
        if (given is null && !result.Objectives.Any(o => o.Kind == Spyro2ObjectiveKind.Talisman)) return result;
        return result with { Entry = OnPauseScreen(given ?? result.Entry, own, theme, pattern), Talisman = Make(own, theme, pattern) };
    }

    internal static byte[] OnPauseScreen(byte[] entry, ushort[] own, Theme theme, float[]? pattern)
    {
        if (entry.Length < PanelAt + PanelWidth * PanelRows * 2 || Draw(own, theme, pattern) is not { } drawn) return entry;
        byte[] result = (byte[])entry.Clone();
        Span<byte> At(int x, int y) => result.AsSpan(PanelAt + (y * PanelWidth + x) * 2, 2);
        ushort Half(int x, int y) => BinaryPrimitives.ReadUInt16LittleEndian(At(x, y));
        // The panel under them: its colour runs evenly over so small a piece, told by the game's hollow picture's outer texels.
        const int w = SmallWidth, h = SmallHeight;
        ushort Was(int x, int y) => Half(SmallPaletteX + (Half(SmallX + (SmallHollow.Texel + x) / 4, y) >> 4 * (SmallHollow.Texel + x & 3) & 15), SmallHollow.PaletteRow);
        var ring = (from y in Enumerable.Range(0, h) from x in Enumerable.Range(0, w) where x < 2 || y < 2 || x >= w - 2 || y >= h - 2 select (x, y)).ToArray();
        var panel = new Func<int, int, double>[3];
        for (int c = 0; c < 3; c++) { int shift = 5 * c; panel[c] = Even([.. ring.Select(p => (p.x / (double)w, p.y / (double)h, (Was(p.x, p.y) >> shift & 31) * 255 / 31.0))], w, h); }
        // The talisman brought down to its size there: how much of each texel it covers, and its colour.
        const double step = 6.2;
        var cover = new double[w * h]; var colour = new (double R, double G, double B)[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                double r = 0, g = 0, b = 0; int n = 0, all = 0;
                for (int j = (int)Math.Round(H * Fine / 2 + (y - h / 2) * step); j < (int)Math.Round(H * Fine / 2 + (y + 1 - h / 2) * step); j++)
                    for (int i = (int)Math.Round(W * Fine / 2 + (x - w / 2) * step); i < (int)Math.Round(W * Fine / 2 + (x + 1 - w / 2) * step); i++)
                    {
                        all++;
                        if (i >= 0 && j >= 0 && i < W * Fine && j < H * Fine && drawn[j * W * Fine + i] is { } c) { r += c.R; g += c.G; b += c.B; n++; }
                    }
                cover[y * w + x] = n / (double)all;
                if (n > 0) colour[y * w + x] = (r / n, g / n, b / n);
            }
        // (With the talisman in it the hollow is a texel wider, so that its edges show round it.)
        bool Near(int x, int y) => (from j in new[] { -1, 0, 1 } from i in new[] { -1, 0, 1 } select x + i >= 0 && y + j >= 0 && x + i < w && y + j < h && cover[(y + j) * w + x + i] >= 0.5).Any(t => t);
        double[] bare = Hollow([.. cover.Select(c => c >= 0.5)], w, h, 0.66, rim: false), wide = Hollow([.. from y in Enumerable.Range(0, h) from x in Enumerable.Range(0, w) select Near(x, y)], w, h, 0.66, rim: false);
        static double Lit(double hollow) => double.IsNaN(hollow) ? 1 : Math.Clamp(1 + (hollow - 0.76) * (hollow < 0.76 ? 0.85 : 0.9), 0.62, 1.2);
        ushort[] empty = new ushort[w * h], full = new ushort[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int k = y * w + x; double lit = Lit(wide[k]), dim = Lit(bare[k]), t = cover[k];
                var (r, g, b) = (panel[0](x, y) * lit, panel[1](x, y) * lit, panel[2](x, y) * lit);
                empty[k] = Stored(panel[0](x, y) * dim, panel[1](x, y) * dim, panel[2](x, y) * dim);
                full[k] = Stored(r + (colour[k].R - r) * t, g + (colour[k].G - g) * t, b + (colour[k].B - b) * t);
            }
        foreach (var (picture, place) in new[] { (empty, SmallHollow), (full, SmallTalisman) })
        {
            var (texels, palette) = Spyro2TalismanModel.FourBit(picture);
            for (int i = 0; i < 16; i++) BinaryPrimitives.WriteUInt16LittleEndian(At(SmallPaletteX + i, place.PaletteRow), palette[i]);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x += 4)
                {
                    int i = (y * w + x) / 2;
                    BinaryPrimitives.WriteUInt16LittleEndian(At(SmallX + (place.Texel + x) / 4, y), (ushort)(texels[i] | texels[i + 1] << 8));
                }
        }
        return result;
    }

    /// <summary>An even run of brightness through samples at (x, y, value), those far from it (a talisman that reaches the edge) left out.</summary>
    private static Func<int, int, double> Even((double X, double Y, double Value)[] samples, int w, int h)
    {
        double[] fit = [samples.Average(s => s.Value), 0, 0, 0];
        double[] Terms(double x, double y) => [1, x, y, x * x];
        double At(double x, double y) => Terms(x, y).Zip(fit, (t, f) => t * f).Sum();
        for (int round = 0; round < 4; round++)
        {
            double wide = round == 0 ? double.MaxValue : 1.5 * Math.Sqrt(samples.Average(s => Math.Pow(s.Value - At(s.X, s.Y), 2))) + 1;
            var near = samples.Where(s => Math.Abs(s.Value - At(s.X, s.Y)) <= wide).ToArray();
            var m = new double[4, 5];
            foreach (var s in near) { var t = Terms(s.X, s.Y); for (int i = 0; i < 4; i++) { for (int j = 0; j < 4; j++) m[i, j] += t[i] * t[j]; m[i, 4] += t[i] * s.Value; } }
            for (int i = 0; i < 4; i++) m[i, i] += 1e-6;
            for (int i = 0; i < 4; i++)
                for (int j = 0; j < 4; j++)
                    if (j != i) { double k = m[j, i] / m[i, i]; for (int c = i; c < 5; c++) m[j, c] -= k * m[i, c]; }
            fit = [.. Enumerable.Range(0, 4).Select(i => m[i, 4] / m[i, i])];
        }
        return (x, y) => At(x / (double)w, y / (double)h);
    }
}
