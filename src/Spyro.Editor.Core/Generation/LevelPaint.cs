using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Generation;

/// <summary>How a random level's ground is painted and lit (2026-12-21), as measured on 73 of the three games' own levels:
/// a texture's corner colours vary as much in hue as in brightness; they follow a sun (walls turned to it are lighter and
/// warmer), soft patches a few hundred units across that fade out over about a thousand, darker hollows and feet of walls,
/// and hardly the height on a wall. Each texture keeps its own level's colours (<see cref="Shades"/>); this model says
/// which of them a corner takes: a step of light and a step of hue (<see cref="At"/>), the same for every texture in a
/// place, so grass, rock and path turn warm or cool together.</summary>
internal sealed class LevelPaint
{
    /// <summary>The levels as they were painted before 2026-12-21 (for the tests' pinned levels). Also off with
    /// <see cref="LevelFeel.Off"/>, <see cref="TrueSpyro.Off"/> and <see cref="TextureNature.RuleOff"/>.</summary>
    [ThreadStatic] internal static bool Off;
    internal static bool On => !Off && LevelFeel.On && !EnvOff;
    /// <summary>The environment's SPYRO_LEVEL_PAINT=0 paints as before (before pictures in the lab).</summary>
    private static readonly bool EnvOff = Environment.GetEnvironmentVariable("SPYRO_LEVEL_PAINT") == "0";

    /// <summary>Steps of light (darkest to lightest) and of hue in each (coolest to warmest) of a texture's shades.</summary>
    public const int LightSteps = 6, HueSteps = 3;

    /// <summary>A texture's <see cref="LightSteps"/> x <see cref="HueSteps"/> shades from the corner colours its level paints
    /// it with: as many corners in each step of brightness, and in each of those as many in each step of warmth (red over
    /// blue); a step's shade is its corners' mean. Null without colours.</summary>
    public static ColorRgba[]? Shades(IReadOnlyList<ColorRgba> colours)
    {
        if (colours.Count == 0) return null;
        static double Luma(ColorRgba c) => 0.299 * c.R + 0.587 * c.G + 0.114 * c.B;
        static double Warmth(ColorRgba c) => (c.R - c.B) / (double)Math.Max(1, c.R + c.G + c.B);
        var sorted = colours.OrderBy(Luma).ThenBy(c => c.R << 16 | c.G << 8 | c.B).ToList();
        // A step's corners (at least one: a texture of few corners gives neighbouring steps the same).
        static List<ColorRgba> Part(List<ColorRgba> all, int k, int n)
        {
            int a = k * all.Count / n, b = (k + 1) * all.Count / n;
            return b > a ? all.GetRange(a, b - a) : [all[Math.Min(all.Count - 1, (2 * k + 1) * all.Count / (2 * n))]];
        }
        var shades = new ColorRgba[LightSteps * HueSteps];
        for (int l = 0; l < LightSteps; l++)
        {
            var step = Part(sorted, l, LightSteps).OrderBy(Warmth).ThenBy(c => c.R << 16 | c.G << 8 | c.B).ToList();
            for (int h = 0; h < HueSteps; h++)
            {
                var of = Part(step, h, HueSteps);
                shades[l * HueSteps + h] = new((byte)Math.Round(of.Average(c => c.R)), (byte)Math.Round(of.Average(c => c.G)), (byte)Math.Round(of.Average(c => c.B)));
            }
        }
        return shades;
    }

    /// <summary>The shades of a texture only its brightness ramp is known of: each step a little cooler and a little
    /// warmer.</summary>
    public static ColorRgba[] FromRamp(IReadOnlyList<ColorRgba> ramp)
    {
        var shades = new ColorRgba[LightSteps * HueSteps];
        for (int l = 0; l < LightSteps; l++)
        {
            var c = Between(ramp, l / (double)(LightSteps - 1));
            for (int h = 0; h < HueSteps; h++)
            {
                double w = (h - 1) * 0.07;
                shades[l * HueSteps + h] = Rgb(c.R * (1 + w), c.G, c.B * (1 - w));
            }
        }
        return shades;
    }

    /// <summary>The shade at a step of light and of hue (both 0-1).</summary>
    public static ColorRgba Shade(IReadOnlyList<ColorRgba> shades, double light, double hue)
    {
        // (The middles of the first and the last step are the ends: a mean of a step is never exceeded.)
        double l = Math.Clamp(light * LightSteps - 0.5, 0, LightSteps - 1), h = Math.Clamp(hue * HueSteps - 0.5, 0, HueSteps - 1);
        int l0 = Math.Min((int)l, LightSteps - 2), h0 = Math.Min((int)h, HueSteps - 2);
        double fl = l - l0, fh = h - h0;
        ColorRgba S(int a, int b) => shades[a * HueSteps + b];
        double Mix(Func<ColorRgba, byte> of) => (of(S(l0, h0)) * (1 - fh) + of(S(l0, h0 + 1)) * fh) * (1 - fl) + (of(S(l0 + 1, h0)) * (1 - fh) + of(S(l0 + 1, h0 + 1)) * fh) * fl;
        return Rgb(Mix(c => c.R), Mix(c => c.G), Mix(c => c.B));
    }

    /// <summary>For the tests: a picture's colour on the whole left to where its faces happen to lie (as before 2026-12-22).</summary>
    internal static bool Unbalanced;
    /// <summary>What a picture's corners are multiplied by so that it is, on the whole, as its own level paints it (a light touch: a
    /// level that lies in the dark stays darker).</summary>
    internal static double Balance(double own, double here) => here < 1 ? 1 : Math.Clamp(own / here, 0.9, 1.22);
    internal static ColorRgba[] Balanced(ColorRgba[] lit, (double R, double G, double B) by) => [.. lit.Select(c => Rgb(Math.Min(255, c.R * by.R), Math.Min(255, c.G * by.G), Math.Min(255, c.B * by.B)))];

    private static ColorRgba Between(IReadOnlyList<ColorRgba> ramp, double u)
    {
        double at = Math.Clamp(u, 0, 1) * (ramp.Count - 1);
        int k = Math.Min((int)at, Math.Max(0, ramp.Count - 2));
        var (a, b) = (ramp[k], ramp[Math.Min(k + 1, ramp.Count - 1)]);
        double f = at - k;
        return Rgb(a.R + (b.R - a.R) * f, a.G + (b.G - a.G) * f, a.B + (b.B - a.B) * f);
    }

    /// <summary>A colour in steps of four (neighbouring faces share colours: a sector holds few).</summary>
    private static ColorRgba Rgb(double r, double g, double b)
    {
        static byte C(double v) => (byte)Math.Clamp((int)Math.Round(v / 4) * 4, 8, 252);
        return new(C(r), C(g), C(b));
    }

    private readonly TerrainNoise _noise;
    private readonly double _sunX, _sunY;

    /// <param name="noise">The level's own noise.</param>
    /// <param name="sun">Where the sun stands (radians).</param>
    public LevelPaint(TerrainNoise noise, double sun) { _noise = noise; _sunX = Math.Cos(sun); _sunY = Math.Sin(sun); }

    /// <summary>How much darker it is under a roof. Less the more of the level lies under one: a look's shades are its own
    /// level's, and Ice Cavern's were painted in a cave already (its walls came out half as light as theirs).</summary>
    public double RoofShade { get; private set; } = 0.9;

    /// <summary><paramref name="share"/>: the part of the level's land that lies under roofs (0-1).</summary>
    public void Under(double share) => RoofShade = 0.9 - 0.75 * Math.Clamp(share, 0, 1);

    /// <summary>What lies about a corner: how much of a hollow it is (1) or of a ridge (-1), whether a wall rises from it or
    /// land drops from it, whether a roof covers it, and what a step too low to be a wall adds (its rim, above 0) or takes (its foot).</summary>
    public readonly record struct Around(double Hollow = 0, bool Foot = false, bool Edge = false, bool Roofed = false, double Step = 0);

    /// <summary>The light and the hue (both 0-1) at a point of the level on a surface facing <paramref name="normal"/>.</summary>
    public (double Light, double Hue) At(Vector3f p, Vector3f normal, Around around = default)
    {
        // Patches that change up a wall as they do along it.
        double x = p.X + 0.45 * p.Z, y = p.Y - 0.6 * p.Z;
        // (Gradient noise stays mostly within ±0.5: stretched to a spread of about one.)
        double N(double size, double ox, double oy) => 3.4 * _noise.At(x / size + ox, y / size + oy);
        double length = Math.Sqrt(normal.X * normal.X + normal.Y * normal.Y + normal.Z * normal.Z), sun = length < 1e-6 ? 0 : (normal.X * _sunX + normal.Y * _sunY) / length;
        double light = 0.62 * sun + 0.5 * N(1150, 31.7, 8.3) + 0.5 * N(420, 3.1, 57.9) + 0.32 * N(190, 71.3, 22.6)
            - 0.45 * around.Hollow - (around.Foot ? 0.42 : 0) + (around.Edge ? 0.14 : 0) + around.Step - (around.Roofed ? RoofShade : 0);
        double hue = 0.3 * sun + 0.66 * N(1300, 12.9, 44.1) + 0.5 * N(480, 63.2, 5.7) + 0.2 * N(210, 9.4, 81.5) + (around.Foot ? -0.15 : 0) - (around.Roofed ? 0.3 : 0);
        // A normal spread to an even one, so a texture shows each of its shades as often as its own level does.
        static double Even(double z) => 1 / (1 + Math.Exp(-1.7 * z));
        return (Even(light), Even(hue));
    }

    // ---- what lies about each corner of a level's faces ----

    private readonly Dictionary<(int, int, int), (double X, double Y, double Z)> _wallNormal = [], _floorNormal = [];
    private readonly Dictionary<(int, int, int), (double Up, double Down)> _walls = [];
    private readonly Dictionary<(int, int, int), (double Sum, int N)> _bend = [];

    private static (int, int, int) Key(Vector3f v) => ((int)MathF.Round(v.X), (int)MathF.Round(v.Y), (int)MathF.Round(v.Z));

    /// <summary>Where two textures meet. Ground: each corner moves towards the middle of what is drawn round it, so grass wears
    /// into dirt without a cut line (the games have pictures of their own for that edge). Rock of one level: the corner has one
    /// paint for every picture on it, as in all three games (2026-12-22: at 310,000 corners where two of a level's wall
    /// pictures meet the middle difference in paint is 0; only pictures very unlike each other in the first game differ). A foot of cliffs is half grass, half
    /// rock: made to draw as bright and as red as the rock above on average, it came out pink on warm rock and teal on grey.
    /// Faces of one texture keep their own light.</summary>
    public sealed class Meeting
    {
        /// <summary>Rock too meets in what is drawn, as before 2026-12-22 (a check's failing case).</summary>
        internal static bool InDrawn { get; set; }
        private readonly Dictionary<((int, int, int) At, char Kind), Dictionary<object, (double R, double G, double B, int N)>> _drawn = [], _paint = [];
        private readonly Dictionary<object, string> _level = [];

        public void Add(Vector3f[] corners, ColorRgba[] near, ColorRgba average, object texture, char kind, string level = "")
        {
            _level[texture] = level;
            for (int k = 0; k < corners.Length; k++)
            {
                if (!_drawn.TryGetValue((Key(corners[k]), kind), out var here)) _drawn[(Key(corners[k]), kind)] = here = [];
                var s = here.GetValueOrDefault(texture);
                here[texture] = (s.R + near[k].R * average.R / 128.0, s.G + near[k].G * average.G / 128.0, s.B + near[k].B * average.B / 128.0, s.N + 1);
                if (kind != 'c') continue;
                if (!_paint.TryGetValue((Key(corners[k]), kind), out var paint)) _paint[(Key(corners[k]), kind)] = paint = [];
                s = paint.GetValueOrDefault(texture); paint[texture] = (s.R + near[k].R, s.G + near[k].G, s.B + near[k].B, s.N + 1);
            }
        }

        public ColorRgba[] Blend(Vector3f[] corners, ColorRgba[] near, ColorRgba average, object texture, char kind, double? most = null)
        {
            var blended = near.ToArray(); double kept = kind == 'g' ? 0.92 : 0.65;
            for (int k = 0; k < corners.Length; k++)
            {
                if (!_drawn.TryGetValue((Key(corners[k]), kind), out var here) || here.Count < 2 || !here.TryGetValue(texture, out var own)) continue;
                if (!InDrawn && kind == 'c' && here.Keys.All(t => _level[t].Length > 0 && string.Equals(_level[t], _level[texture], StringComparison.OrdinalIgnoreCase)))
                {
                    var paint = _paint[(Key(corners[k]), kind)].Values;
                    static byte Of(IEnumerable<double> of) => (byte)Math.Clamp(Math.Round(of.Average()), 0, 255);
                    blended[k] = new(Of(paint.Select(s => s.R / s.N)), Of(paint.Select(s => s.G / s.N)), Of(paint.Select(s => s.B / s.N)), near[k].A);
                    continue;
                }
                // (A path keeps its border: at a third of the way the ground beside it is still the ground's colour.)
                double share = here.Keys.Any(t => t is SurfaceRole.Path or SurfaceRole.Paving) ? Math.Min(most ?? kept, 0.34) : most ?? kept;
                double r = here.Values.Average(s => s.R / s.N), g = here.Values.Average(s => s.G / s.N), b = here.Values.Average(s => s.B / s.N);
                static byte To(double from, double own, double middle, int average, double share) =>
                    (byte)Math.Clamp(from + (middle - own) * share * 128 / Math.Max(12, average), 0, 255);
                blended[k] = new(To(near[k].R, own.R / own.N, r, average.R, share), To(near[k].G, own.G / own.N, g, average.G, share), To(near[k].B, own.B / own.N, b, average.B, share), near[k].A);
            }
            return blended;
        }
    }

    /// <summary>The darkest a wall or a floor is drawn on average (luminance): some looks' rock is a cave's, near black in the
    /// open; the games' own levels keep such rock for small rooms lit by lamps.</summary>
    public const double LeastLight = 58;

    /// <summary>The darkest natural rock and wood is drawn on a level's own ground: six tenths of the ground's light, so a
    /// stump or a boulder on bright grass is not a black shape.</summary>
    public static double LeastOn(ThemeTexture ground)
    {
        if ((ground.MeasuredAverage ?? ground.Average) is not { } a || ground.Shades is not { Count: > 0 } s) return LeastLight;
        return Math.Clamp(0.6 * s.Average(c => 0.299 * a.R * c.R / 128.0 + 0.587 * a.G * c.G / 128.0 + 0.114 * a.B * c.B / 128.0), LeastLight, 84);
    }

    /// <summary>A texture's shades lifted so it is drawn at least <see cref="LeastLight"/> (or <paramref name="least"/>) bright on average (at most
    /// <paramref name="most"/> times as bright), its hues kept.</summary>
    public static IReadOnlyList<ColorRgba> Lift(IReadOnlyList<ColorRgba> shades, ColorRgba? average, double most = 1.8, double least = LeastLight)
    {
        if (average is not { } a || shades.Count == 0) return shades;
        static double L(double r, double g, double b) => 0.299 * r + 0.587 * g + 0.114 * b;
        double drawn = shades.Average(s => L(a.R * s.R / 128.0, a.G * s.G / 128.0, a.B * s.B / 128.0));
        if (drawn >= least || drawn < 1) return shades;
        double by = Math.Min(most, least / drawn);
        // (A little of the lift is plain light, so rock of one deep hue does not turn garish.)
        ColorRgba Up(ColorRgba s)
        {
            double grey = L(s.R, s.G, s.B) * (by - 1) * 0.35, m = 1 + (by - 1) * 0.65;
            return new((byte)Math.Clamp(s.R * m + grey, 0, 255), (byte)Math.Clamp(s.G * m + grey, 0, 255), (byte)Math.Clamp(s.B * m + grey, 0, 255));
        }
        return [.. shades.Select(Up)];
    }

    /// <summary>The darkest a corner of natural ground and of a wall is drawn (luminance): the games go darker, but in small
    /// rooms and off the way; a random level's patches of shade lie anywhere, and a floor or a wall near black in front of the
    /// camera hides the way.</summary>
    public const double DarkestFloor = 46, DarkestWall = 42;

    /// <summary>A texture's shades with the ones drawn darker than <paramref name="least"/> brought near it (a quarter of what
    /// they were below it is left, so shade still has steps), their hue kept.</summary>
    public static IReadOnlyList<ColorRgba> Open(IReadOnlyList<ColorRgba> shades, ColorRgba? average, double least)
    {
        if (average is not { } a) return shades;
        static double L(double r, double g, double b) => 0.299 * r + 0.587 * g + 0.114 * b;
        ColorRgba Up(ColorRgba s)
        {
            double drawn = L(a.R * s.R / 128.0, a.G * s.G / 128.0, a.B * s.B / 128.0);
            if (drawn >= least || drawn < 1) return s;
            double by = Math.Min(3.5, (least - 0.25 * (least - drawn)) / drawn), grey = L(s.R, s.G, s.B) * (by - 1) * 0.25, m = 1 + (by - 1) * 0.75;
            return Rgb(s.R * m + grey, s.G * m + grey, s.B * m + grey);
        }
        return [.. shades.Select(Up)];
    }

    /// <summary>A path's shades set apart from the ground it crosses: a player reads the way from it. A path drawn nearly the
    /// ground's colour (<paramref name="path"/>, <paramref name="ground"/>: their average drawn colours) is made lighter, or
    /// darker on bright ground, by at most a third.</summary>
    public static IReadOnlyList<ColorRgba> Apart(IReadOnlyList<ColorRgba> shades, ColorRgba path, ColorRgba ground)
    {
        static double L(ColorRgba c) => 0.299 * c.R + 0.587 * c.G + 0.114 * c.B;
        double near = TextureCoherence.DeltaE(path, ground);
        if (near >= WayApart) return shades;
        double lp = L(path), lg = L(ground), step = (WayApart - near) / WayApart;
        bool lighter = lp >= lg || lg < 110;
        // (From where the path is to clear of the ground: a third lighter than it, or a quarter darker.)
        double to = lighter ? Math.Max(lp, lg * (1 + 0.42 * step)) : Math.Min(lp, lg * (1 - 0.3 * step)), by = Math.Clamp(to / Math.Max(1, lp), 0.7, 1.45);
        return [.. shades.Select(s => Rgb(s.R * by, s.G * by, s.B * by))];
    }

    /// <summary>How far apart (ΔE) a path and the ground round it are drawn at the least.</summary>
    public const double WayApart = 22;

    /// <summary>A path's shades without its level's coloured lamps: Twilight Harbor lights its paving blue and violet in its
    /// halls, which under an open sky looks like water. No shade is further from the texture's own hue than
    /// <paramref name="most"/> of its brightness.</summary>
    public static IReadOnlyList<ColorRgba> Calm(IReadOnlyList<ColorRgba> shades, double most = 0.13)
    {
        if (shades.Count == 0) return shades;
        return Calm([.. shades], new((byte)Math.Round(shades.Average(s => s.R)), (byte)Math.Round(shades.Average(s => s.G)), (byte)Math.Round(shades.Average(s => s.B))), most);
    }

    /// <summary>The same for a thing's corner colours, against its usual one.</summary>
    public static ColorRgba[] Calm(ColorRgba[] colours, ColorRgba usual, double most = 0.13)
    {
        static double L(double r, double g, double b) => 0.299 * r + 0.587 * g + 0.114 * b;
        double mr = usual.R, mg = usual.G, mb = usual.B, m = L(mr, mg, mb);
        if (m < 1) return colours;
        return [.. colours.Select(s =>
        {
            // (Against the texture's own mean hue at the shade's brightness.)
            double k = L(s.R, s.G, s.B) / m, r = s.R - mr * k, g = s.G - mg * k, b = s.B - mb * k, far = Math.Sqrt((r * r + g * g + b * b) / 3) / Math.Max(1, m * k), by = far <= most ? 1 : most / far;
            return new ColorRgba((byte)Math.Clamp(mr * k + r * by, 0, 255), (byte)Math.Clamp(mg * k + g * by, 0, 255), (byte)Math.Clamp(mb * k + b * by, 0, 255));
        })];
    }

    /// <summary>Grass stays green: a green picture lit orange by its level's lamps (Twilight Harbor's banks beside its furnaces) is
    /// brown, and over a whole level of it nothing green is left. No shade draws it redder than green; its light is kept.</summary>
    public static IReadOnlyList<ColorRgba> Green(IReadOnlyList<ColorRgba> shades, ColorRgba? average)
    {
        if (average is not { } a || a.G < a.R || a.G <= a.B) return shades;
        return [.. shades.Select(s =>
        {
            double r = a.R * s.R / 128.0, g = a.G * s.G / 128.0;
            if (r <= RedInGreen * g) return s;
            // (The same light in red and green together: 0.299 r + 0.587 g.)
            double to = (0.299 * r + 0.587 * g) / (0.299 * RedInGreen + 0.587);
            return Rgb(RedInGreen * to * 128 / a.R, to * 128 / a.G, s.B);
        })];
    }

    /// <summary>The most red grass is drawn with, for its green.</summary>
    public const double RedInGreen = 0.9;

    /// <summary>Water's shades with the sky in them, as the games paint theirs: water of a red evening or a purple night takes
    /// the sky's hue and is a little darker than it; under a blue sky it stays as it is.</summary>
    /// <param name="murky">The sky has no blue in it (<see cref="LevelTheme.MurkySky"/>: a bog's): its water is a dull green-grey, never cyan.</param>
    public static IReadOnlyList<ColorRgba> UnderSky(IReadOnlyList<ColorRgba> shades, ColorRgba? average, ColorRgba sky, bool murky = false)
    {
        if (average is not { } a || shades.Count == 0) return shades;
        static double L(double r, double g, double b) => 0.299 * r + 0.587 * g + 0.114 * b;
        double r = shades.Average(s => a.R * s.R / 128.0), g = shades.Average(s => a.G * s.G / 128.0), b = shades.Average(s => a.B * s.B / 128.0), l = L(r, g, b), ls = L(sky.R, sky.G, sky.B);
        if (l < 8 || ls < 8) return shades;
        // How far the sky's hue is from the water's (both at the same brightness): 0 alike, 1 opposite.
        double k = l / ls, apart = Math.Sqrt((sky.R * k - r) * (sky.R * k - r) + (sky.G * k - g) * (sky.G * k - g) + (sky.B * k - b) * (sky.B * k - b)) / (2.2 * l);
        double mix = murky ? 0.7 * Math.Clamp(apart / 0.25, 0, 1) : 0.62 * Math.Clamp((apart - 0.25) / 0.6, 0, 1);
        if (mix <= 0) return shades;
        double dark = 1 - 0.38 * mix / 0.62;
        double Want(double own, double of) => (own * (1 - mix) + of * k * mix) * dark;
        // (Blue and orange make grey: the games' evening seas are indigo and mauve.)
        double dusk = murky ? 0 : mix / 0.62;
        double fr = Want(r, sky.R) * (1 + 0.06 * dusk) * 128 / Math.Max(4, (double)a.R), fg = Want(g, sky.G) * (1 - 0.18 * dusk) * 128 / Math.Max(4, (double)a.G), fb = Want(b, sky.B) * (1 + 0.14 * dusk) * 128 / Math.Max(4, (double)a.B);
        double mr = shades.Average(s => (double)s.R), mg = shades.Average(s => (double)s.G), mb = shades.Average(s => (double)s.B), m = L(mr, mg, mb);
        return [.. shades.Select(s =>
        {
            double u = m < 1 ? 1 : L(s.R, s.G, s.B) / m;
            return new ColorRgba((byte)Math.Clamp(fr * u, 0, 255), (byte)Math.Clamp(fg * u, 0, 255), (byte)Math.Clamp(fb * u, 0, 255));
        })];
    }

    /// <summary>The most the second-brightest channel of a liquid is drawn with, and the least light a water's brightest is.</summary>
    public const double FlatLiquid = 170, DarkestWater = 116;

    /// <summary>A liquid's shades with its waves in them (2026-12-25): where two of three channels are painted past the most the
    /// games draw, the whole picture is one flat colour (Dusty Bluffs' sea was a plain sheet of cyan), so it is painted darker, in
    /// its hue; water drawn nearly black (a hole in the ground to look at) a little lighter.</summary>
    public static IReadOnlyList<ColorRgba> Waves(IReadOnlyList<ColorRgba> shades, ColorRgba? average, bool water)
    {
        if (average is not { } a || shades.Count == 0) return shades;
        double r = shades.Average(s => a.R * s.R / 128.0), g = shades.Average(s => a.G * s.G / 128.0), b = shades.Average(s => a.B * s.B / 128.0);
        double most = Math.Max(r, Math.Max(g, b)), least = Math.Min(r, Math.Min(g, b)), second = r + g + b - most - least;
        double by = second > FlatLiquid ? FlatLiquid / second : water && most > 1 && most < DarkestWater ? Math.Min(DarkestWater / most, 2.4) : 1;
        return by == 1 ? shades : [.. shades.Select(s => Rgb(s.R * by, s.G * by, s.B * by))];
    }

    /// <summary>A face's normal (its length twice the face's area), turned up for a floor.</summary>
    internal static Vector3f Normal(Vector3f[] c)
    {
        double x = 0, y = 0, z = 0;
        for (int k = 0; k < c.Length; k++)
        {
            var (a, b) = (c[k], c[(k + 1) % c.Length]);
            x += a.Y * (double)b.Z - a.Z * (double)b.Y; y += a.Z * (double)b.X - a.X * (double)b.Z; z += a.X * (double)b.Y - a.Y * (double)b.X;
        }
        return new((float)x, (float)y, (float)z);
    }

    /// <summary>Reads the level's faces: corners shared by wall faces take one normal (a wall shades round its bends),
    /// hollows and ridges are where they bend, feet and edges where a wall rises or drops from a floor.</summary>
    public void Read(IReadOnlyList<TerrainPiece> pieces)
    {
        foreach (var p in pieces)
        {
            if (p.Group != null) continue;
            var n = Normal(p.Corners);
            double l = Math.Sqrt(n.X * (double)n.X + n.Y * (double)n.Y + n.Z * (double)n.Z);
            if (l < 1) continue;
            bool wall = Math.Abs(n.Z) < 0.6 * l;
            var normals = wall ? _wallNormal : _floorNormal;
            double low = p.Corners.Min(c => c.Z), high = p.Corners.Max(c => c.Z);
            foreach (var c in p.Corners)
            {
                var key = Key(c);
                var (x, y, z) = normals.GetValueOrDefault(key);
                normals[key] = (x + n.X, y + n.Y, z + n.Z);
                if (!wall) continue;
                var (up, down) = _walls.GetValueOrDefault(key);
                _walls[key] = (Math.Max(up, high - c.Z), Math.Max(down, c.Z - low));
            }
        }
        foreach (var p in pieces)
        {
            if (p.Group != null) continue;
            var n = Normal(p.Corners);
            double l = Math.Sqrt(n.X * (double)n.X + n.Y * (double)n.Y + n.Z * (double)n.Z);
            if (l < 1 || Math.Abs(n.Z) >= 0.6 * l) continue;
            double cx = p.Corners.Average(c => c.X), cy = p.Corners.Average(c => c.Y);
            foreach (var c in p.Corners)
            {
                var key = Key(c); var m = _wallNormal[key];
                double ml = Math.Sqrt(m.X * m.X + m.Y * m.Y), dx = cx - c.X, dy = cy - c.Y, d = Math.Sqrt(dx * dx + dy * dy);
                if (ml < 1 || d < 1) continue;
                var (sum, count) = _bend.GetValueOrDefault(key);
                _bend[key] = (sum + (dx * m.X + dy * m.Y) / (d * ml), count + 1);
            }
        }
    }

    /// <summary>The light and the hue at a corner of one of the faces read.</summary>
    public (double Light, double Hue) At(TerrainPiece piece, int corner, bool roofed)
    {
        var c = piece.Corners[corner]; var key = Key(c);
        var own = Normal(piece.Corners);
        double l = Math.Sqrt(own.X * (double)own.X + own.Y * (double)own.Y + own.Z * (double)own.Z);
        bool wall = Math.Abs(own.Z) < 0.6 * l;
        if (piece.Group != null) return At(c, own, new(Roofed: roofed));
        var n = (wall ? _wallNormal : _floorNormal).GetValueOrDefault(key, (own.X, own.Y, own.Z));
        var normal = new Vector3f((float)n.Item1, (float)n.Item2, (float)n.Item3);
        if (wall)
        {
            var (sum, count) = _bend.GetValueOrDefault(key);
            return At(c, normal, new(count == 0 ? 0 : Math.Clamp(2.2 * sum / count, -1, 1), Roofed: roofed));
        }
        var (up, down) = _walls.GetValueOrDefault(key);
        // (A step too low to be a wall: seen from above only its rim shows, and without a light of its own the ground on it and the
        // ground behind meet in a line that says nothing of the drop. The rim catches the sun, the ground at its foot lies in shade.)
        double step = up <= 60 && down < 20 && up > 24 ? -0.4 : up < 20 && down > 24 ? (down <= 130 ? 0.55 : 0.2) : 0;
        return At(c, normal, new(Foot: up > 60 && down < 30, Edge: down > 60 && up < 30, Roofed: roofed, Step: step));
    }
}
