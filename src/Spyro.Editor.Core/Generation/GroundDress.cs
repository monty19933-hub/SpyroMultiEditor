using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Generation;

/// <summary>More than one ground on a level's floors, as the games lay theirs (since 2026-12-21, with <see cref="LevelPaint"/>):
/// measured on their own levels the main ground covers 30 to 60 % of the floors, a second 10 to 35 and a third 5 to 15. A
/// look's own second and third natural grounds are used where it has them; a look with one alone takes a like one of its own
/// game, painted in its own ground's colours.</summary>
internal static class GroundDress
{
    /// <summary>The look's natural grounds besides its floors', by the job that names each (most two).</summary>
    public static IReadOnlyList<SurfaceRole> Patches(LevelTheme theme)
    {
        var floor = theme.Textures[SurfaceRole.Ground];
        var known = new HashSet<string> { TextureNature.KeyOf(floor) };
        var found = new List<SurfaceRole>();
        foreach (var role in new[] { SurfaceRole.GroundAlt, SurfaceRole.Dirt, SurfaceRole.Sand, SurfaceRole.Path })
            if (found.Count < 2 && theme.Textures.TryGetValue(role, out var t) && t.Tint == null && !TextureNature.IsBuilt(t)
                && (role != SurfaceRole.Path || TextureRoles.RoleOf(t) == TextureRole.Ground) && !Uneven.Contains(TextureNature.KeyOf(t))
                && (known.Add(TextureNature.KeyOf(t)) || role == SurfaceRole.GroundAlt && t.MeasuredShades is { } own && !ReferenceEquals(own, floor.MeasuredShades))) found.Add(role);
        return found;
    }

    /// <summary>Grounds whose picture is half one thing, half another (snow's edge over rock): their levels turn and mirror them
    /// along a border; side by side they make a chequered floor.</summary>
    private static readonly HashSet<string> Uneven = new(StringComparer.OrdinalIgnoreCase) { "icecavern:32", "spyro2:idolsprings:72", "spyro2:fracturehills:13" };

    /// <summary>The look with a second ground, where it has none of its own (its <see cref="SurfaceRole.GroundAlt"/>).</summary>
    public static LevelTheme Put(LevelTheme theme, RandomLevelLooks? looks)
    {
        var floor = theme.Textures[SurfaceRole.Ground];
        theme = Ways(theme);
        if (Patches(theme) is { Count: > 0 } grounds) return Apart(theme, floor, grounds[0]);
        if ((floor.MeasuredAverage ?? floor.Average) is not { } own || floor.Shades is not { Count: > 0 } shades) return theme;
        // The nearest in colour of the like grounds, but far enough to be told from it.
        static ColorRgba? Of(ThemeTexture t) => t.MeasuredAverage ?? t.Average;
        var second = LevelThemes.All.Concat(looks?.AllThree ?? []).Where(l => l.Game == theme.Game)
            .SelectMany(l => new[] { SurfaceRole.Ground, SurfaceRole.GroundAlt, SurfaceRole.Dirt, SurfaceRole.Sand }.Select(r => l.Textures[r]))
            .Where(t => t.Tint == null && TextureRoles.RoleOf(t) == TextureRole.Ground && !Uneven.Contains(TextureNature.KeyOf(t)) && Of(t) != null && TextureNature.KeyOf(t) != TextureNature.KeyOf(floor))
            .DistinctBy(TextureNature.KeyOf).Select(t => (Texture: t, Apart: TextureCoherence.DeltaE(Of(t)!.Value, own))).Where(t => t.Apart is > 4 and < 26)
            .OrderBy(t => Math.Abs(t.Apart - 12)).ThenBy(t => TextureNature.KeyOf(t.Texture), StringComparer.Ordinal).Select(t => t.Texture).FirstOrDefault();
        // (None like it, as for snow: the floor's own picture in a colour of its own.)
        second ??= floor;
        var textures = new Dictionary<SurfaceRole, ThemeTexture>(theme.Textures) { [SurfaceRole.GroundAlt] = Repaint(second, Of(second)!.Value, shades, own) };
        var colours = new Dictionary<SurfaceRole, ThemeColors>(theme.Colors) { [SurfaceRole.GroundAlt] = LevelThemes.PaintColours(textures)[SurfaceRole.GroundAlt] };
        return theme with { Textures = textures, Colors = colours };
    }

    /// <summary>A look's water when its sky is of another colour (<see cref="LevelPaint.UnderSky"/>): the cyan pictures hold no red
    /// at all, however they are lit, so under a red evening the look takes the games' grey water, lit as its own is drawn
    /// (Artisans' and Peace Keepers' is that picture, lit blue).</summary>
    public static LevelTheme Water(LevelTheme theme)
    {
        var t = theme.Textures[SurfaceRole.Water];
        if ((t.MeasuredAverage ?? t.Average) is not { } a || a.R >= 60 || t.Shades is not { Count: > 0 } shades || t.Picture != null || LevelDna.Average("artisans", 27) is not { } grey) return theme;
        if (ReferenceEquals(LevelPaint.UnderSky(shades, a, theme.SkyBackground ?? theme.SkyHorizon, theme.MurkySky), shades)) return theme;
        static byte To(byte shade, byte from, byte to) => (byte)Math.Min(255, shade * from / Math.Max(16, (int)to));
        var lit = Painted(new("artisans", 27), [.. shades.Select(s => new ColorRgba(To(s.R, a.R, grey.R), To(s.G, a.G, grey.G), To(s.B, a.B, grey.B)))]);
        return theme with { Textures = new Dictionary<SurfaceRole, ThemeTexture>(theme.Textures) { [SurfaceRole.Water] = lit } };
    }

    /// <summary>A look whose cliffs' stone is also what its own level is walked on has its ways of it: in open land Twilight
    /// Harbor's slabs are a path, its chequered plate (a dock's deck there) a board game.</summary>
    private static LevelTheme Ways(LevelTheme theme)
    {
        var stone = theme.Textures[SurfaceRole.Cliff];
        if (!TextureRoles.IsWalkedStone(stone) || !string.Equals(theme.Textures[SurfaceRole.Path].Level, stone.Level, StringComparison.OrdinalIgnoreCase)) return theme;
        var textures = new Dictionary<SurfaceRole, ThemeTexture>(theme.Textures) { [SurfaceRole.Path] = stone, [SurfaceRole.Paving] = stone };
        var colours = new Dictionary<SurfaceRole, ThemeColors>(theme.Colors);
        var painted = LevelThemes.PaintColours(textures);
        foreach (var role in new[] { SurfaceRole.Path, SurfaceRole.Paving }) colours[role] = painted[role];
        return theme with { Textures = textures, Colors = colours };
    }

    /// <summary>The hills round a level and the land behind its cliffs take the look's ground where they are gentle, as its own
    /// level lays it (<see cref="GroundDressTable"/>): Artisans' and Stone Hill's hills are green, Twilight Harbor's banks mossy,
    /// and only what is steeper is bare rock. Magic Crafters' or Dry Canyon's slopes stay rock.</summary>
    public static int Slopes(List<TerrainPiece> pieces, LevelTheme theme, TerrainNoise noise)
    {
        if (!GroundDressTable.GroundTo.TryGetValue(theme.Textures[SurfaceRole.Ground].Level, out double least)) return 0;
        least = Math.Max(least, 0.62); // (what is steeper than some 52 degrees is always rock: hills all of one green have no shape)
        var at = Enumerable.Range(0, pieces.Count).Where(k => Bank(pieces[k])).ToList();
        // (Grass above the line, rock under it: one rock for the whole bank, as the look's walls and their tops may be two.)
        bool Stone(SurfaceRole r) => theme.Textures.TryGetValue(r, out var t) && TextureRoles.RoleOf(t) == TextureRole.Rock;
        SurfaceRole? rock = Stone(SurfaceRole.Cliff) ? SurfaceRole.Cliff : Stone(SurfaceRole.CliffTop) ? SurfaceRole.CliffTop : null;
        int before = pieces.Count, count = Divide(pieces, at, p => p.Role is SurfaceRole.Cliff or SurfaceRole.CliffTop, (corner, up) => up + 0.05 * noise.At(corner.X / 310 + 17.1, corner.Y / 310 + 3.9), least, SurfaceRole.Ground, rock);
        if (Patches(theme).Contains(SurfaceRole.GroundAlt))
        {
            var banks = at.Concat(Enumerable.Range(before, pieces.Count - before)).ToList();
            Divide(pieces, banks, p => p.Role == SurfaceRole.Ground, (corner, _) => noise.At(corner.X / 1100 + 5.3, corner.Y / 1100 + 61.7), 0.1, SurfaceRole.GroundAlt, SurfaceRole.Ground);
        }
        return count;
        static bool Bank(TerrainPiece p) => !p.Wall && p.Natural && p.Kind == null && p.Group == null && p.Scenery == null && p.Texture == null && p.Role is SurfaceRole.Cliff or SurfaceRole.CliffTop && Rise(p) > 0;
    }

    /// <summary>A scrap of one ground alone in another (a triangle of snow left in a path where the path's edge crossed the
    /// sheet) takes the ground it shares most of its edge with. Only what it is drawn with changes.</summary>
    internal static int Scraps(List<TerrainPiece> pieces)
    {
        static bool Floor(TerrainPiece p) => !p.Wall && p.Kind == null && p.Group == null && p.Scenery == null && p.Texture == null
            && p.Role is SurfaceRole.Ground or SurfaceRole.GroundAlt or SurfaceRole.NaturalGround or SurfaceRole.Path or SurfaceRole.Paving && Rise(p) > 0.5;
        static (int, int, int) Key(Vector3f v) => ((int)MathF.Round(v.X), (int)MathF.Round(v.Y), (int)MathF.Round(v.Z));
        var beside = new Dictionary<((int, int, int), (int, int, int)), List<int>>();
        var floors = Enumerable.Range(0, pieces.Count).Where(k => Floor(pieces[k])).ToList();
        IEnumerable<(((int, int, int), (int, int, int)) Edge, double Length)> Edges(TerrainPiece p)
        {
            for (int i = 0; i < p.Corners.Length; i++)
            {
                var a = p.Corners[i]; var b = p.Corners[(i + 1) % p.Corners.Length]; var x = Key(a); var y = Key(b);
                yield return (x.CompareTo(y) < 0 ? (x, y) : (y, x), Math.Sqrt(((double)a.X - b.X) * ((double)a.X - b.X) + ((double)a.Y - b.Y) * ((double)a.Y - b.Y)));
            }
        }
        foreach (int k in floors) foreach (var (edge, _) in Edges(pieces[k])) (beside.TryGetValue(edge, out var l) ? l : beside[edge] = []).Add(k);
        int count = 0; var seen = new HashSet<int>();
        foreach (int start in floors)
        {
            if (!seen.Add(start)) continue;
            var role = pieces[start].Role; var patch = new List<int> { start }; var round = new Dictionary<SurfaceRole, double>(); double whole = 0, along = 0;
            for (int i = 0; i < patch.Count; i++)
            {
                var n = LevelPaint.Normal(pieces[patch[i]].Corners); whole += 0.5 * Math.Abs(n.Z);
                foreach (var (edge, length) in Edges(pieces[patch[i]]))
                {
                    var others = beside[edge].Where(k => k != patch[i]).ToList();
                    if (others.Count == 0) { along += length; continue; }
                    foreach (int k in others)
                        if (pieces[k].Role != role) { round[pieces[k].Role] = round.GetValueOrDefault(pieces[k].Role) + length; along += length; }
                        else if (seen.Add(k)) patch.Add(k);
                }
            }
            if (patch.Count > 2 || whole > 30_000 || round.Count == 0) continue;
            var most = round.OrderByDescending(r => r.Value).ThenBy(r => r.Key).First();
            if (most.Value < 0.6 * along) continue;
            foreach (int k in patch) pieces[k] = pieces[k] with { Role = most.Key, Natural = pieces[k].Natural && TextureNature.IsNaturalJob(most.Key) };
            count += patch.Count;
        }
        return count;
    }

    /// <summary>How level a face lies: 1 flat, 0 upright.</summary>
    private static double Rise(TerrainPiece p)
    {
        var n = LevelPaint.Normal(p.Corners); double l = Math.Sqrt((double)n.X * n.X + (double)n.Y * n.Y + (double)n.Z * n.Z);
        return l < 1 ? 0 : n.Z / l;
    }

    /// <summary>Two grounds side by side on a slope meet in one unbroken line, as in the games: each corner has a value (how level
    /// the land lies round it, or a slow drift over the level), and the faces the line crosses are cut along it. Decided face by
    /// face the border was a row of saw teeth. A patch too small to be meant joins what is round it. A corner on the edge of
    /// what is divided is not cut into: the next face would keep a corner in the middle of its edge, and a gap.</summary>
    internal static int Divide(List<TerrainPiece> pieces, List<int> faces, Func<TerrainPiece, bool> mine, Func<Vector3f, double, double> value, double line, SurfaceRole above, SurfaceRole? below)
    {
        static (int, int, int) Key(Vector3f v) => ((int)MathF.Round(v.X), (int)MathF.Round(v.Y), (int)MathF.Round(v.Z));
        static ((int, int, int), (int, int, int)) Edge(Vector3f a, Vector3f b) { var x = Key(a); var y = Key(b); return x.CompareTo(y) < 0 ? (x, y) : (y, x); }
        static double Area(TerrainPiece p) { var n = LevelPaint.Normal(p.Corners); return 0.5 * Math.Sqrt((double)n.X * n.X + (double)n.Y * n.Y + (double)n.Z * n.Z); }
        faces = [.. faces.Where(k => mine(pieces[k]) && pieces[k].Corners.Length is 3 or 4)];
        if (faces.Count == 0) return 0;
        // How level the land lies at a corner: its faces' own, by their size, then evened out over the ones beside it.
        var level = new Dictionary<(int, int, int), (double Sum, double Weight, Vector3f At)>(); var shared = new Dictionary<((int, int, int), (int, int, int)), int>();
        foreach (int k in faces)
        {
            var p = pieces[k]; double up = Rise(p), w = Math.Max(1, Area(p));
            for (int c = 0; c < p.Corners.Length; c++)
            {
                var key = Key(p.Corners[c]); var was = level.GetValueOrDefault(key); level[key] = (was.Sum + up * w, was.Weight + w, p.Corners[c]);
                var edge = Edge(p.Corners[c], p.Corners[(c + 1) % p.Corners.Length]); shared[edge] = shared.GetValueOrDefault(edge) + 1;
            }
        }
        var lies = level.ToDictionary(c => c.Key, c => c.Value.Sum / c.Value.Weight);
        for (int pass = 0; pass < 2; pass++)
        {
            var next = new Dictionary<(int, int, int), (double Sum, int Count)>();
            foreach (int k in faces)
            {
                double mean = pieces[k].Corners.Average(c => lies[Key(c)]);
                foreach (var c in pieces[k].Corners) { var key = Key(c); var was = next.GetValueOrDefault(key); next[key] = (was.Sum + mean, was.Count + 1); }
            }
            lies = lies.ToDictionary(c => c.Key, c => 0.5 * c.Value + 0.5 * next[c.Key].Sum / next[c.Key].Count);
        }
        var at = lies.ToDictionary(c => c.Key, c => value(level[c.Key].At, c.Value) - line);
        // Small patches: corners of one side joined by edges, and the land round them.
        foreach (bool high in new[] { true, false })
        {
            var size = new Dictionary<(int, int, int), double>(); var next = new Dictionary<(int, int, int), List<(int, int, int)>>();
            foreach (int k in faces)
            {
                var c = pieces[k].Corners; double share = Area(pieces[k]) / c.Length;
                for (int i = 0; i < c.Length; i++)
                {
                    var a = Key(c[i]); var b = Key(c[(i + 1) % c.Length]); if (at[a] >= 0 != high) continue;
                    size[a] = size.GetValueOrDefault(a) + share;
                    if (at[b] >= 0 != high) continue;
                    (next.TryGetValue(a, out var la) ? la : next[a] = []).Add(b); (next.TryGetValue(b, out var lb) ? lb : next[b] = []).Add(a);
                }
            }
            var seen = new HashSet<(int, int, int)>();
            foreach (var start in size.Keys.OrderBy(k => k).ToList())
            {
                if (!seen.Add(start)) continue;
                var patch = new List<(int, int, int)> { start }; double whole = 0;
                for (int i = 0; i < patch.Count; i++) { whole += size[patch[i]]; if (next.TryGetValue(patch[i], out var beside)) foreach (var b in beside) if (seen.Add(b)) patch.Add(b); }
                if (whole < SmallPatch) foreach (var c in patch) at[c] = high ? -1e-3 : 1e-3;
            }
        }
        // A point of the line on an edge: the same from both its faces.
        (Vector3f At, double Share) Cross(Vector3f a, Vector3f b)
        {
            bool turned = Key(a).CompareTo(Key(b)) > 0; var (from, to) = turned ? (b, a) : (a, b);
            double f = at[Key(from)], g = at[Key(to)], t = Math.Clamp(-f / (g - f), 0.14, 0.86);
            if (shared[Edge(a, b)] != 2) t = t < 0.5 ? 0 : 1;
            var on = t == 0 ? from : t == 1 ? to : new Vector3f((float)Math.Round(from.X + (to.X - from.X) * t), (float)Math.Round(from.Y + (to.Y - from.Y) * t), (float)Math.Round(from.Z + (to.Z - from.Z) * t));
            return (on, turned ? 1 - t : t);
        }
        int count = 0;
        foreach (int k in faces)
        {
            var p = pieces[k]; int n = p.Corners.Length; var side = p.Corners.Select(c => at[Key(c)] >= 0).ToArray(); int crossings = Enumerable.Range(0, n).Count(i => side[i] != side[(i + 1) % n]);
            SurfaceRole under = below ?? p.Role;
            if (crossings != 2)
            {
                bool high = crossings == 0 ? side[0] : p.Corners.Sum(c => at[Key(c)]) >= 0;
                if (high) count++;
                pieces[k] = p with { Role = high ? above : under };
                continue;
            }
            bool first = true;
            foreach (bool high in new[] { true, false })
            {
                var corners = new List<Vector3f>(); var light = new List<double>();
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n;
                    if (side[i] == high) { corners.Add(p.Corners[i]); light.Add(p.Light[i]); }
                    if (side[i] == side[j]) continue;
                    var (on, t) = Cross(p.Corners[i], p.Corners[j]); corners.Add(on); light.Add(p.Light[i] + (p.Light[j] - p.Light[i]) * t);
                }
                for (int i = corners.Count - 1; i >= 0 && corners.Count > 0; i--) if (Key(corners[i]) == Key(corners[(i + 1) % corners.Count]) && corners.Count > 1) { corners.RemoveAt(i); light.RemoveAt(i); }
                void Lay(int[] of)
                {
                    if (TerrainMesher.Clean([.. of.Select(i => corners[i])], high ? above : under, [.. of.Select(i => light[i])], null, p.Layer, false) is not { } face) return;
                    face = p with { Corners = face.Corners, Light = face.Light, Role = face.Role };
                    if (first) { pieces[k] = face; first = false; } else pieces.Add(face);
                    if (high) count++;
                }
                if (corners.Count is 3 or 4) Lay([.. Enumerable.Range(0, corners.Count)]);
                else if (corners.Count == 5)
                {
                    // (The two new corners lie side by side: a triangle on the corner across from them would be a splinter.)
                    int cut = Enumerable.Range(0, 5).First(i => !p.Corners.Any(c => Key(c) == Key(corners[i])));
                    Lay([cut, (cut + 1) % 5, (cut + 2) % 5]); Lay([cut, (cut + 2) % 5, (cut + 3) % 5, (cut + 4) % 5]);
                }
            }
        }
        return count;
    }

    /// <summary>A patch smaller than this (a square about 250 units across) joins the ground round it.</summary>
    private const double SmallPatch = 62_000;

    /// <summary>A second ground drawn just like the first (Ice Cavern's two snows) takes a third of the way to the look's rock
    /// in colour, so its spreads can be seen.</summary>
    private static LevelTheme Apart(LevelTheme theme, ThemeTexture floor, SurfaceRole second)
    {
        var t = theme.Textures[second]; var rock = theme.Textures[SurfaceRole.Cliff];
        if (Drawn(floor) is not { } a || Drawn(t) is not { } b || Drawn(rock) is not { } c || t.Shades is not { } shades || TextureCoherence.DeltaE(a, b) >= 9) return theme;
        double R(int own, int to) => Math.Clamp((own * 0.68 + to * 0.32) / Math.Max(8, own), 0.62, 1.12);
        double r = R(b.R, c.R), g = R(b.G, c.G), u = R(b.B, c.B);
        var textures = new Dictionary<SurfaceRole, ThemeTexture>(theme.Textures)
            { [second] = Painted(t, [.. shades.Select(s => new ColorRgba((byte)Math.Min(255, s.R * r), (byte)Math.Min(255, s.G * g), (byte)Math.Min(255, s.B * u)))]) };
        return theme with { Textures = textures };
    }

    /// <summary>The colour a texture is drawn in on the whole.</summary>
    private static ColorRgba? Drawn(ThemeTexture t) => (t.MeasuredAverage ?? t.Average) is { } a && t.Shades is { Count: > 0 } s ? TextureCoherence.Drawn(a, TextureCoherence.Mean(s)) : null;

    private static ThemeTexture Painted(ThemeTexture t, ColorRgba[] shades) =>
        t with { Measured = [.. Enumerable.Range(0, LevelPaint.LightSteps).Select(l => shades[l * LevelPaint.HueSteps + LevelPaint.HueSteps / 2])], MeasuredShades = shades };

    /// <summary>A texture painted so it is drawn in another's colours, a little darker and browner (worn ground).</summary>
    private static ThemeTexture Repaint(ThemeTexture t, ColorRgba average, IReadOnlyList<ColorRgba> shades, ColorRgba of)
    {
        static byte To(double shade, int from, int to, double by) => (byte)Math.Clamp(Math.Round(shade * from / Math.Max(16, to) * by), 0, 255);
        return Painted(t, [.. shades.Select(s => new ColorRgba(To(s.R, of.R, average.R, 0.98), To(s.G, of.G, average.G, 0.84), To(s.B, of.B, average.B, 0.86)))]);
    }
}
