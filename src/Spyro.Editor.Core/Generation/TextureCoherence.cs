using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Generation;

/// <summary>A texture as a level shows it: the level it comes from ("s1:stonehill", "s2:Glimmer", "s3:Sunny Villa"), its
/// game, what it is used for (ground, rock, scenery, building…), how much of the level it covers and its colour as drawn
/// (the picture's average under the paint the level gives it). Liquids are left out of the measure (water is meant to be
/// another colour).</summary>
public sealed record TextureSwatch(string Source, SceneryGame Game, string Part, double Area, ColorRgba Drawn, bool Liquid = false);

/// <summary>How well a level's textures go together, measured the same way for a random level and for the games' own levels
/// (<see cref="TextureCoherence.Measure"/>): how many levels and games its pictures come from (each covering 2% of it or
/// more), how far its colours spread (area-weighted, in a perceptual colour space), the share of it painted in a colour far
/// from every colour of its main palette (the textures covering its first 60%), and how many families of colour (hues 40°
/// wide, and greys) cover 4% of it or more. <see cref="Score"/>: 100 less points for every way the level goes past what the
/// games' own levels do (<see cref="TextureCoherence.Real"/>); the games' own levels score 90 to 100.</summary>
public sealed record TextureCoherenceScore(int Sources, int Games, double Spread, double OddShare, int Families, int Score)
{
    /// <summary>The sources by share of the level, biggest first ("s1:stonehill 64%").</summary>
    public IReadOnlyList<(string Source, double Share)> BySource { get; init; } = [];
    public override string ToString() =>
        $"score {Score}: {Sources} levels of {Games} games, spread {Spread:0.0}, odd {OddShare:P0}, {Families} colour families";
}

/// <summary>The texture coherence measure (<see cref="TextureCoherenceScore"/>) and the colour maths the texture rules
/// share (CIELAB from the game's colours, ΔE).</summary>
public static class TextureCoherence
{
    /// <summary>What the games' own levels measure (the 90th of every hundred of Spyro the Dragon's 35, Spyro 2's 22 and Year
    /// of the Dragon's 28 levels measured with <see cref="Measure"/>; RandomLevelSmoke --coherence-real): a random level
    /// loses points only past these.</summary>
    public static class Real
    {
        public const int Sources = 1, Games = 1;
        public const double Spread = 40, OddShare = 0.07;
        public const int Families = 6;
    }

    /// <summary>The share of a level a source must cover to count as one of its sources.</summary>
    public const double SourceShare = 0.02, FamilyShare = 0.04, MainPalette = 0.6, OddDistance = 30, Neutral = 12;

    public static TextureCoherenceScore Measure(IEnumerable<TextureSwatch> swatches)
    {
        var list = swatches.Where(s => !s.Liquid && s.Area > 0).ToList();
        double total = list.Sum(s => s.Area);
        if (total <= 0) return new(0, 0, 0, 0, 0, 100);
        // One swatch per source and colour (the faces of one texture painted alike).
        var bySource = list.GroupBy(s => s.Source).Select(g => (Source: g.Key, Game: g.First().Game, Share: g.Sum(s => s.Area) / total))
            .OrderByDescending(s => s.Share).ThenBy(s => s.Source, StringComparer.Ordinal).ToList();
        var counted = bySource.Where(s => s.Share >= SourceShare).ToList();
        int sources = Math.Max(1, counted.Count), games = Math.Max(1, counted.Select(s => s.Game).Distinct().Count());
        var lab = list.Select(s => (Lab: Lab(s.Drawn), s.Area)).ToList();
        double mL = lab.Sum(x => x.Lab.L * x.Area) / total, mA = lab.Sum(x => x.Lab.A * x.Area) / total, mB = lab.Sum(x => x.Lab.B * x.Area) / total;
        double spread = Math.Sqrt(lab.Sum(x => x.Area * (Sq(x.Lab.L - mL) + Sq(x.Lab.A - mA) + Sq(x.Lab.B - mB))) / total);
        // The main palette: the biggest swatches, until they cover 60% of the level.
        var ordered = lab.OrderByDescending(x => x.Area).ToList();
        List<(double L, double A, double B)> main = [];
        double covered = 0;
        foreach (var x in ordered)
        {
            if (covered >= MainPalette * total) break;
            main.Add(x.Lab); covered += x.Area;
        }
        double odd = ordered.Where(x => main.All(m => Distance(m, x.Lab) > OddDistance)).Sum(x => x.Area) / total;
        // Colour families: greys, and hues 40° wide.
        var families = new Dictionary<int, double>();
        foreach (var x in lab)
        {
            double chroma = Math.Sqrt(x.Lab.A * x.Lab.A + x.Lab.B * x.Lab.B);
            int family = chroma < Neutral ? -1 : (int)Math.Floor(((Math.Atan2(x.Lab.B, x.Lab.A) * 180 / Math.PI) + 360) % 360 / 40);
            families[family] = families.GetValueOrDefault(family) + x.Area;
        }
        int familyCount = families.Count(f => f.Value >= FamilyShare * total);
        double points = 7 * Math.Max(0, sources - 2) + 5 * Math.Max(0, games - Real.Games) + 1.2 * Math.Max(0, spread - Real.Spread)
            + 60 * Math.Max(0, odd - Real.OddShare) + 6 * Math.Max(0, familyCount - Real.Families);
        return new(sources, games, Math.Round(spread, 1), Math.Round(odd, 3), familyCount, (int)Math.Clamp(Math.Round(100 - points), 0, 100))
        {
            BySource = [.. bySource.Select(s => (s.Source, Math.Round(s.Share, 3)))],
        };
    }

    /// <summary>A texture's colour under a face's paint (the game halves a paint of 128 back to the picture as it is).</summary>
    public static ColorRgba Drawn(ColorRgba texture, ColorRgba paint) =>
        new((byte)Math.Clamp(texture.R * paint.R / 128, 0, 255), (byte)Math.Clamp(texture.G * paint.G / 128, 0, 255), (byte)Math.Clamp(texture.B * paint.B / 128, 0, 255));

    public static ColorRgba Mean(IEnumerable<ColorRgba> colours)
    {
        int n = 0, r = 0, g = 0, b = 0;
        foreach (var c in colours) { n++; r += c.R; g += c.G; b += c.B; }
        return n == 0 ? new(128, 128, 128) : new((byte)(r / n), (byte)(g / n), (byte)(b / n));
    }

    /// <summary>CIELAB of a colour (sRGB, D65).</summary>
    public static (double L, double A, double B) Lab(ColorRgba c)
    {
        static double Lin(byte v) { double x = v / 255.0; return x <= 0.04045 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4); }
        double r = Lin(c.R), g = Lin(c.G), b = Lin(c.B);
        double X = (0.4124 * r + 0.3576 * g + 0.1805 * b) / 0.95047, Y = 0.2126 * r + 0.7152 * g + 0.0722 * b, Z = (0.0193 * r + 0.1192 * g + 0.9505 * b) / 1.08883;
        static double F(double t) => t > 0.008856 ? Math.Cbrt(t) : 7.787 * t + 16.0 / 116;
        double fx = F(X), fy = F(Y), fz = F(Z);
        return (116 * fy - 16, 500 * (fx - fy), 200 * (fy - fz));
    }

    /// <summary>How far apart two colours look (ΔE*ab).</summary>
    public static double DeltaE(ColorRgba a, ColorRgba b) => Distance(Lab(a), Lab(b));
    public static double Distance((double L, double A, double B) a, (double L, double A, double B) b) => Math.Sqrt(Sq(a.L - b.L) + Sq(a.A - b.A) + Sq(a.B - b.B));
    private static double Sq(double x) => x * x;

    /// <summary>A colour's hue (degrees) and chroma in CIELAB.</summary>
    public static (double Hue, double Chroma, double Lightness) Hcl(ColorRgba c)
    {
        var (l, a, b) = Lab(c);
        return ((Math.Atan2(b, a) * 180 / Math.PI + 360) % 360, Math.Sqrt(a * a + b * b), l);
    }
}
