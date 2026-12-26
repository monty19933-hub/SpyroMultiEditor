using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Generation;

internal sealed partial class SceneryPalette
{
    /// <summary>Rocks of the library that are plain cones (many of one read as traffic cones) or an hourglass: a level takes one
    /// only when nothing else stands for a rock (<see cref="LevelPaint"/>).</summary>
    private static readonly HashSet<string> Cones = new(StringComparer.Ordinal) { "s1:artisans:6", "s1:artisans:13", "s1:artisans:14", "s3:13:1" };
    /// <summary>Rocks that are what they are only where they come from (Stone Hill's stumps of old towers, Skelos Badlands'
    /// embers, Seashell Shore's coral): never stood in another look, though their colours may match.</summary>
    private static readonly HashSet<string> StayHome = new(StringComparer.Ordinal)
        { "s1:stonehill:0", "s1:stonehill:1", "s1:stonehill:6", "s1:stonehill:11", "s2:10:0", "s3:04:5", "s3:04:17" };
    /// <summary>The library's lumpy, many-sided stones: boulders in any look once they are of the look's own rock.</summary>
    private static readonly string[] Lumps = ["s2:01:0", "s2:01:5", "s2:01:7"];
    /// <summary>Painted posts of Misty Bog's huts: a tree's place in its own look only.</summary>
    private static readonly string[] HomeTrees = ["s1:mistybog:9", "s1:mistybog:11", "s1:mistybog:28", "s1:mistybog:32"];
    /// <summary>Spooky Swamp's tree roots, cut from trunks that go up into its sky: a scaly mound with a pole on it anywhere
    /// else.</summary>
    private static readonly string[] Poles = ["s3:12:0", "s3:12:11", "s3:12:13", "s3:12:16"];

    /// <summary>A bog's trees with leaves, Mystic Marsh's: Misty Bog's own are cut from trunks that go up into its sky, so its
    /// islands stood only posts.</summary>
    private static readonly string[] MarshTrees = ["s2:22:19", "s2:22:6", "s2:22:22"];

    private bool Bog => _theme is "mistybog" or "treetops";

    /// <summary>The trees a level may stand (<see cref="LevelPaint"/>): no poles where another fits; posts at home only; on
    /// islands those with a trunk that finds room there (a stump is all trunk).</summary>
    private List<SceneryPiece> TreesOf(List<SceneryPiece> all, bool islands, IReadOnlyList<SceneryPiece> allowed)
    {
        if (!LevelPaint.On) return [.. all.Where(p => !HomeTrees.Contains(p.Id))];
        var fit = all.Where(p => !Poles.Contains(p.Id) && (!HomeTrees.Contains(p.Id) || Bog)).ToList();
        if (_theme == "mistybog" && allowed.Where(p => MarshTrees.Contains(p.Id)).ToList() is { Count: > 0 } marsh)
        {
            // (Two kinds of post among them, so most of what stands is trees.)
            foreach (var p in fit.Where(p => HomeTrees.Contains(p.Id)).Skip(2).ToList()) fit.Remove(p);
            // (On islands young ones: a grown one's crown is as wide as most of them.)
            fit = [.. fit.Except(marsh), .. marsh.Select(p => InBog(p, islands ? 0.68f : 1))];
        }
        if (islands && fit.Where(p => p.Trunk <= 100).ToList() is { Count: > 1 } slim) fit = slim;
        return fit.Count > 0 ? fit : all;
    }

    /// <summary>A marsh tree in Misty Bog's dim light: Mystic Marsh's own has a sun of its own, so its crown was the brightest
    /// yellow of the level.</summary>
    private SceneryPiece InBog(SceneryPiece p, float k)
    {
        string id = p.Id + (k < 1 ? "~bog-young" : "~bog");
        if (_made.TryGetValue(id, out var known)) return known;
        var faces = p.Faces.Select(f => f with
        {
            Corners = [.. f.Corners.Select(c => new Vector3f(c.X * k, c.Y * k, c.Z * k))],
            Paint = [.. f.Paint.Select(c => new ColorRgba((byte)Math.Round(c.R * 0.56), (byte)Math.Round(c.G * 0.68), (byte)Math.Round(c.B * 0.62)))],
        }).ToList();
        return _made[id] = new SceneryPiece(id, p.Game, p.Level, p.LevelName, p.Kind, p.Look, faces, p.Radius * k, p.Height * k, p.Trunk * k, p.Copies, p.At)
        { Front = p.Front, HalfWidth = p.HalfWidth * k, HalfDepth = p.HalfDepth * k, Reviewed = p.Reviewed };
    }

    public const string BoulderMark = "~boulder", HueMark = "~hue";

    /// <summary>The rocks a level may stand: those drawn in its look's colours; the look's other rocks with their own pictures,
    /// light and shade but the look's hue (<see cref="InHue"/>); no plain cones.</summary>
    private List<SceneryPiece> RocksOf(List<SceneryPiece> all)
    {
        if (!LevelPaint.On) return Matching(all, 2);
        var round = all.Where(p => !Cones.Contains(p.Id) && (!StayHome.Contains(p.Id) || Home(p) > 1) && (p.Kind != SceneryKind.Crystal || !Bog)).ToList();
        var fit = Matching(round, 0);
        if (_family != null) fit.AddRange(round.Where(p => p.Kind == SceneryKind.Rock && !fit.Contains(p)).Select(InHue).OfType<SceneryPiece>());
        return fit.Count > 0 || Lumps.Any(id => Lump(id) != null) ? fit : Matching(all, 2);
    }

    /// <summary>The library's plainest rock picture (Artisans' own rocks'), for a look whose stone is all masonry.</summary>
    private static readonly (string Level, int Texture) PlainRock = ("artisans", 61);

    /// <summary>Boulders in two sizes (as big as in their own game, and little more than half that), of the games' plain rock in the hue of the look's stone (most looks' own rock pictures are
    /// cliffs with bands, masonry or flat earth); of the look's own rock where that finds no room; none where that is
    /// masonry.</summary>
    private void AddBoulders(LevelTheme? look, int budget)
    {
        if (!LevelPaint.On) return;
        Dictionary<SurfaceRole, ThemeTexture> none = [];
        var textures = look?.Textures ?? (IReadOnlyDictionary<SurfaceRole, ThemeTexture>)none;
        if (textures.TryGetValue(SurfaceRole.Rock, out var rock))
        {
            bool natural = TextureRoles.RoleOf(rock) is TextureRole.Rock or TextureRole.Unknown;
            int at = Library.Pictures.ToList().FindIndex(p => p.Game == SceneryGame.SpyroTheDragon && p.Level == PlainRock.Level && p.Texture == PlainRock.Texture);
            bool mine = Library.Pieces.Any(p => p.Pictures.Contains(at) && Allowed(p, true));
            if (at < 0 || !mine || !Pictures.Contains(at) && Pictures.Count >= budget)
            {
                if (natural) Add(null);
                return;
            }
            // (The cliff's hue where the look has natural rock at all, else its masonry's; a little darker than the ground, as a
            // rock and not a lump of plaster.)
            var stone = Shown(textures.TryGetValue(SurfaceRole.Cliff, out var cliff) && TextureRoles.RoleOf(cliff) == TextureRole.Rock ? cliff : rock);
            // (The ground may be a town's dark lawns, its floor pale paving.)
            double floor = new[] { SurfaceRole.Ground, SurfaceRole.Paving, SurfaceRole.Path }.Where(textures.ContainsKey).Select(r => LightOf(Shown(textures[r]))).DefaultIfEmpty(LightOf(stone)).Max();
            var own = Library.Pictures[at].Average;
            // (Halfway to the ground it lies on, and little of the hue: stone in the full orange of a bog's bark or the yellow of
            // its moss is a lump of clay.)
            var earth = textures.TryGetValue(SurfaceRole.Ground, out var ground) ? Shown(ground) : stone;
            stone = new((byte)((stone.R + earth.R) / 2), (byte)((stone.G + earth.G) / 2), (byte)((stone.B + earth.B) / 2));
            double grey = LightOf(stone), most = Math.Max(1, new[] { stone.R, stone.G, stone.B }.Max(c => Math.Abs(c - grey))), hue = Math.Min(0.6, 0.3 * grey / most);
            double r = hue * stone.R + (1 - hue) * grey, g = hue * stone.G + (1 - hue) * grey, b = hue * stone.B + (1 - hue) * grey, k = 128 * Math.Clamp(0.85 * floor, 58, 110) / Math.Max(1, LightOf(stone));
            Add((at, new((byte)Math.Clamp(k * r / Math.Max(1.0, own.R), 0, 255), (byte)Math.Clamp(k * g / Math.Max(1.0, own.G), 0, 255), (byte)Math.Clamp(k * b / Math.Max(1.0, own.B), 0, 255))));
            Pictures.Add(at);
        }
        else Add(null);
        void Add((int, ColorRgba)? plain)
        {
            foreach (string id in Lumps)
                if (Lump(id) is { } lump)
                    foreach (double size in new[] { 0.6, 1.0 }) Rocks.Add(Boulder(lump, size, plain));
        }
        static ColorRgba Shown(ThemeTexture t) => TextureCoherence.Drawn(t.MeasuredAverage ?? t.Average ?? new ColorRgba(128, 128, 128),
            t.Shades is { Count: > 0 } shades ? TextureCoherence.Mean(shades) : t.Ramp is { Count: > 0 } ramp ? ramp[ramp.Count / 2] : new ColorRgba(128, 128, 128));
    }

    private SceneryPiece? Lump(string id) => Library.Pieces.FirstOrDefault(p => p.Id == id && Allowed(p, true));

    /// <summary>A lump's shape and its own light and shade, painted with the look's rock or with a picture in a hue. (The lumps are narrower
    /// at the bottom than in the middle, where their own level sets them half into its ground: stood on a floor they hung in the air. So
    /// their lowest corners go out as far as the widest above them.)</summary>
    private SceneryPiece Boulder(SceneryPiece p, double size, (int Picture, ColorRgba Tint)? plain)
    {
        string id = $"{p.Id}{BoulderMark}{(size > 0.8 ? "-big" : "")}{(plain == null ? RepaintMark : "")}";
        if (_made.TryGetValue(id, out var known)) return known;
        var lights = p.Faces.SelectMany(f => f.Paint.Select(LightOf)).Order().ToList();
        double lo = lights.Count == 0 ? 0 : lights[lights.Count / 20], hi = lights.Count == 0 ? 255 : lights[Math.Min(lights.Count - 1, lights.Count * 19 / 20)];
        var shape = p.Faces.SelectMany(f => f.Corners).Distinct().ToList(); float foot = shape.Min(c => c.Z) + 0.12f * (shape.Max(c => c.Z) - shape.Min(c => c.Z));
        Vector3f Out(Vector3f c)
        {
            double r = Math.Sqrt(c.X * c.X + c.Y * c.Y); if (c.Z > foot || r < 1) return c;
            double out_ = shape.Where(o => o.Z > foot).Select(o => (o.X * c.X + o.Y * c.Y) / r).DefaultIfEmpty(0).Max() * 1.06;
            return out_ <= r ? c : new((float)(c.X * out_ / r), (float)(c.Y * out_ / r), c.Z);
        }
        // (And together as far as every corner above them, whichever way that one lies.)
        var feet = shape.Where(c => c.Z <= foot).Select(Out).ToList(); double wide = 1;
        foreach (var o in shape.Where(o => o.Z > foot))
        {
            double r = Math.Sqrt(o.X * o.X + o.Y * o.Y); if (r < 1) continue;
            double there = feet.Max(f => (f.X * o.X + f.Y * o.Y) / r); if (there > 1) wide = Math.Max(wide, 0.95 * r / there);
        }
        wide = Math.Min(wide, 1.9);
        Vector3f Set(Vector3f c)
        {
            if (c.Z > foot) return c;
            var o = Out(c); return new((float)(o.X * wide), (float)(o.Y * wide), o.Z);
        }
        var faces = p.Faces.Select(f => f with
        {
            Corners = [.. f.Corners.Select(Set).Select(c => new Vector3f((float)(c.X * size), (float)(c.Y * size), (float)(c.Z * size)))], Picture = plain?.Picture ?? -1 - (int)SurfaceRole.Rock,
            Paint = [.. f.Paint.Select(c => 0.18 + 0.72 * Math.Clamp((LightOf(c) - lo) / Math.Max(1, hi - lo), 0, 1)).Select(g => plain is { } in_ ? In(in_.Tint, 0.5 + g) : In(new(255, 255, 255), g))],
        }).ToList();
        float k = (float)size;
        static ColorRgba In(ColorRgba tint, double light) => new((byte)Math.Clamp(Math.Round(tint.R * light), 0, 255), (byte)Math.Clamp(Math.Round(tint.G * light), 0, 255), (byte)Math.Clamp(Math.Round(tint.B * light), 0, 255));
        return _made[id] = new SceneryPiece(id, p.Game, p.Level, p.LevelName, SceneryKind.Rock, p.Look, faces, p.Radius * k, p.Height * k, p.Trunk * k, p.Copies, p.At)
        { Front = p.Front, HalfWidth = p.HalfWidth * k, HalfDepth = p.HalfDepth * k, Reviewed = p.Reviewed };
    }

    /// <summary>A rock of another level carried into the look: its own pictures, light and shade, its hue moved to the look's
    /// rock's. Null where its pictures hold too little of a colour the look's rock needs.</summary>
    private SceneryPiece? InHue(SceneryPiece p)
    {
        string id = p.Id + HueMark;
        if (_made.TryGetValue(id, out var known)) return known;
        var roles = _family!.Roles;
        if (!roles.TryGetValue(SurfaceRole.Rock, out var rock) && !roles.TryGetValue(SurfaceRole.Cliff, out rock)) return null;
        double r = 0, g = 0, b = 0, all = 0;
        foreach (var f in p.Faces)
        {
            double area = SceneryCutter.Area(f.Corners); var c = TextureCoherence.Drawn(Library.Pictures[f.Picture].Average, TextureCoherence.Mean(f.Paint));
            r += area * c.R; g += area * c.G; b += area * c.B; all += area;
        }
        if (all <= 0) return null;
        var mean = new ColorRgba((byte)Math.Round(r / all), (byte)Math.Round(g / all), (byte)Math.Round(b / all));
        double same = LightOf(mean) / Math.Max(1, LightOf(rock));
        double By(byte to, byte from) => to * same / Math.Max(1.0, from);
        double kr = By(rock.R, mean.R), kg = By(rock.G, mean.G), kb = By(rock.B, mean.B);
        if (Math.Max(kr, Math.Max(kg, kb)) > 2.6) return null;
        var faces = p.Faces.Select(f => f with { Paint = [.. f.Paint.Select(c => new ColorRgba(Moved(c.R, kr), Moved(c.G, kg), Moved(c.B, kb)))] }).ToList();
        return _made[id] = new SceneryPiece(id, p.Game, p.Level, p.LevelName, p.Kind, p.Look, faces, p.Radius, p.Height, p.Trunk, p.Copies, p.At)
        { Front = p.Front, HalfWidth = p.HalfWidth, HalfDepth = p.HalfDepth, Reviewed = p.Reviewed };
        static byte Moved(byte c, double k) => (byte)Math.Clamp(Math.Round(c * k), 0, 255);
    }

    private static double LightOf(ColorRgba c) => 0.3 * c.R + 0.59 * c.G + 0.11 * c.B;

    /// <summary>The rocks to try at a place: the ones the level has fewest of first, so no shape is most of them.</summary>
    public IEnumerable<SceneryPiece> RocksByNeed(LevelRandom rnd) =>
        Rocks.Select(p => (p, need: Used.GetValueOrDefault(p.Id) + rnd.NextDouble() * 0.9)).OrderBy(t => t.need).Select(t => t.p).ToList();
}
