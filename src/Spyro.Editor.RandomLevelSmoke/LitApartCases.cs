using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>A look's colours are the level's daylight (2026-12-10), without a disc: a made-up level measured as Spyro 2's
/// and Year of the Dragon's looks are, its ground lit by day, its path only in a dark blue grotto (as Sunrise Spring Home's
/// paths and cliffs: the Random Game's new Sunny Villa came out dark blue all over), a wall lit apart only in a corner, and
/// lava that glows. The grotto's texture is painted with the level's daylight; the ground, the wall and the lava keep their
/// own colours as before; the jobs and areas are as before; both libraries are measured again (version 3).</summary>
internal static class LitApartCases
{
    private static readonly ColorRgba Day = new(132, 124, 104), Grotto = new(8, 56, 96), Glow = new(250, 120, 0);

    public static void Run(Action<bool, string> check)
    {
        // Textures: 0 ground, 1 path (grotto only), 2 rock wall (a corner lit apart), 3 lava.
        var quad = new YotdTextureQuad(0, 0, 0, 31, 31, 0, 0);
        var textures = Enumerable.Range(0, 4).Select(_ => new YotdTerrainTexture([quad, quad, quad, quad, quad, quad])).ToList();
        var faces = new List<YotdNearFace>();
        var collision = new List<YotdCollisionTriangle>();
        const int Step = 64;
        ColorRgba Shade(ColorRgba c, int k) => new((byte)Math.Clamp(c.R - 6 + 3 * (k % 5), 0, 255), (byte)Math.Clamp(c.G - 6 + 3 * (k % 5), 0, 255), (byte)Math.Clamp(c.B - 6 + 3 * (k % 5), 0, 255));
        void Floor(int x, int y, int texture, ColorRgba light, int kind = 0x3F)
        {
            Vector3f[] p = [new(x, y, 1000), new(x + Step, y, 1000), new(x + Step, y + Step, 1000), new(x, y + Step, 1000)];
            int k = faces.Count;
            faces.Add(new YotdNearFace(0, p, [.. Enumerable.Range(0, 4).Select(i => Shade(light, k + i))], [light, light, light, light], texture, 0, false));
            collision.Add(new YotdCollisionTriangle(p[0], p[1], p[2], kind, 0, false));
            collision.Add(new YotdCollisionTriangle(p[0], p[2], p[3], kind, 0, false));
        }
        void Wall(int x, int texture, ColorRgba light)
        {
            Vector3f[] p = [new(x, 0, 1000), new(x + Step, 0, 1000), new(x + Step, 0, 1000 + Step), new(x, 0, 1000 + Step)];
            int k = faces.Count;
            faces.Add(new YotdNearFace(0, p, [.. Enumerable.Range(0, 4).Select(i => Shade(light, k + i))], [light, light, light, light], texture, 0, false));
        }
        for (int i = 0; i < 48; i++) Floor(i % 8 * Step, i / 8 * Step, 0, Day);
        for (int i = 0; i < 12; i++) Floor(1000 + i % 4 * Step, i / 4 * Step, 1, Grotto);
        for (int i = 0; i < 10; i++) Wall(i * Step, 2, i < 3 ? Grotto : Day);
        for (int i = 0; i < 6; i++) Floor(2000 + i * Step, 0, 3, Glow, kind: 0);
        IReadOnlyList<YotdSector> sectors = [new YotdSector(0, faces, null)];
        IReadOnlyList<YotdGroundKind> kinds = [new YotdGroundKind(1, [0])];
        ColorRgba[] pictures = [new(70, 150, 50), new(60, 110, 130), new(140, 120, 90), new(220, 90, 20)];
        var look = Spyro2Looks.Measure(7, "Made-up Grotto", 99, textures, sectors, collision, kinds, null,
            (t, _) => [.. Enumerable.Repeat(new Rgba32(pictures[t].R, pictures[t].G, pictures[t].B, 255), 64 * 64)], null, out _);
        check(look != null && look.Textures.Count == 4, "lit apart: the made-up level gives a look with its four textures");
        if (look == null || look.Textures.Count != 4) return;

        // The level's light and each face's turn from it, as the measure has them.
        var lit = faces.Where(f => f.Texture != 3).ToList();
        double lr = lit.Average(f => f.Near.Average(c => (double)c.R)), lg = lit.Average(f => f.Near.Average(c => (double)c.G)), lb = lit.Average(f => f.Near.Average(c => (double)c.B));
        double Degrees(ColorRgba c)
        {
            double l = Math.Sqrt(c.R * c.R + c.G * c.G + c.B * c.B), ll = Math.Sqrt(lr * lr + lg * lg + lb * lb);
            return Math.Acos(Math.Clamp((c.R * lr + c.G * lg + c.B * lb) / (l * ll), -1, 1)) * 180 / Math.PI;
        }
        // The ramp as the measure has always made it: six steps of the colours by brightness.
        static ColorRgba[] Ramp(IEnumerable<ColorRgba> colours)
        {
            var sorted = colours.OrderBy(c => 0.3 * c.R + 0.59 * c.G + 0.11 * c.B).ToList();
            return [.. Enumerable.Range(0, 6).Select(k => sorted[Math.Min(sorted.Count - 1, (2 * k + 1) * sorted.Count / 12)])];
        }
        var daylight = lit.Where(f => Degrees(new((byte)f.Near.Average(c => c.R), (byte)f.Near.Average(c => c.G), (byte)f.Near.Average(c => c.B))) <= Spyro2Looks.LitApartDegrees).SelectMany(f => f.Near).ToList();
        ColorRgba[] Own(int t) => Ramp(faces.Where(f => f.Texture == t).SelectMany(f => f.Near));
        var path = look.Texture(1)!;
        check(Degrees(Grotto) > Spyro2Looks.LitApartDegrees && path.Ramp.All(c => Degrees(c) <= Spyro2Looks.LitApartDegrees) && path.Ramp.SequenceEqual(Ramp(daylight)),
            $"lit apart: the path lit only in the grotto ({Degrees(Grotto):0}° from the level's light) is painted with the level's daylight (middle {path.Ramp[3]}), not the grotto's blue (the old code: {Own(1)[3]})");
        check(look.Texture(0)!.Ramp.SequenceEqual(Own(0)), "lit apart: the ground lit by day keeps its own colours, as before");
        check(look.Texture(2)!.Ramp.SequenceEqual(Own(2)), "lit apart: a wall lit apart only in a corner (3 of 10) keeps its own colours, as before");
        check(look.Texture(3)!.Ramp.SequenceEqual(Own(3)) && look.Texture(3)!.Ramp[3].R > 200, "lit apart: lava keeps its own glow");
        check(look.Texture(1) is { Floor: > 0, Wall: 0, Water: 0, Hot: 0 } && look.Texture(3) is { Hot: > 0 } && look.Roles[SurfaceRole.Ground] == 0 && look.Roles[SurfaceRole.Path] == 1
            && look.Roles[SurfaceRole.Lava] == 3 && TextureNature.MeasuredLiquid(look.Texture(1)!) == null,
            $"lit apart: the jobs and areas are measured as before (ground 0, path 1, lava 3; {string.Join(", ", look.Roles.Select(r => $"{r.Key} {r.Value}"))})");
        check(Spyro2Looks.CurrentVersion == 3 && YearOfTheDragonLooks.CurrentVersion == 3,
            "lit apart: Spyro 2's and Year of the Dragon's look libraries are of version 3, so libraries measured before are measured again");
    }
}
