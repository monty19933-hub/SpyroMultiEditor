using System.Text.Json;
using System.Text.Json.Serialization;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Sky;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.Core.Generation;

/// <summary>One texture of a Spyro 2 level as the level itself uses it, measured from its faces: its picture's average
/// colour, six steps of the vertex colours the level paints it with (darkest to lightest, 128 = as stored), how much of
/// the level's floor, walls and ceilings it covers (area / 16, faces Spyro touches; walls he does not touch count half),
/// how much of its water, burning and sinking ground, and whether the game draws it see-through.</summary>
public sealed record Spyro2LookTexture(int Id, ColorRgba Average, IReadOnlyList<ColorRgba> Ramp, int Floor, int Wall, int Ceiling,
    int Water, int Hot, int Sink, bool SeeThrough)
{
    /// <summary>The same vertex colours by light and hue (<see cref="LevelPaint.Shades"/>).</summary>
    public IReadOnlyList<ColorRgba>? Shades { get; init; }
}

/// <summary>A Spyro 2 level's look for random levels (<see cref="Spyro2Looks"/>): which of its textures does each job of a
/// look (<see cref="Roles"/>: ground, banks, paths, rock walls, rims, ceilings, water, lava, ooze; by texture number), its
/// measured textures, its sky's colours (background, top, horizon, below) and its liquid.</summary>
public sealed record Spyro2LookLevel(int Index, string Name, int Entry, IReadOnlyDictionary<SurfaceRole, int> Roles,
    IReadOnlyList<Spyro2LookTexture> Textures, ColorRgba SkyBackground, ColorRgba SkyTop, ColorRgba SkyHorizon, ColorRgba SkyBelow, SurfaceRole Liquid)
{
    public Spyro2LookTexture? Texture(int id) => Textures.FirstOrDefault(t => t.Id == id);
}

/// <summary>The looks of Spyro 2's levels for the random level generator, measured from the user's Spyro 2 disc the
/// first time (about half a minute) and kept in the project's editor-cache (<see cref="FolderIn"/>): each level's texture
/// "DNA" as <see cref="LevelDnaTable"/> has it for Spyro the Dragon's levels (which textures are its ground, banks, paths,
/// rock, rims, ceilings, water, lava and ooze, by how much of the level each covers and where; the colours the level
/// paints each with), each role's picture (64 x 64 PNG) and the level's sky turned into Spyro the Dragon's sky format.
/// Nothing of the game ships with the editor: all of it is made from the user's own disc.</summary>
public sealed class Spyro2Looks
{
    /// <summary>Raised whenever the measuring changes: a library of an older version is made again (2: each job takes only a
    /// texture that is for it, <see cref="TextureRoles"/>; 3: a texture the level lights mostly with a light of its own is
    /// painted with the level's daylight, <see cref="LitApartDegrees"/>; 4: a texture's colours by light and hue,
    /// <see cref="LevelPaint.Shades"/>, and the pictures of its walls' lips, bands and feet, <see cref="WallDress"/>).</summary>
    public const int CurrentVersion = 4;
    public const string FileName = "spyro2-looks.json", PictureFolder = "pictures", SkyFolder = "skies";

    public int Version { get; init; } = CurrentVersion;
    public IReadOnlyList<Spyro2LookLevel> Levels { get; init; } = [];
    /// <summary>The folder the library was read from or saved in (its pictures and skies lie under it).</summary>
    [JsonIgnore] public string? Folder { get; private set; }

    public static string FolderIn(string editorCacheFolder) => Path.Combine(editorCacheFolder, "spyro2-looks");

    /// <summary>The Spyro 2 levels that give a look: the homeworlds, the levels and Dragon Shores (not speedways, which are
    /// flown over, or boss arenas).</summary>
    public static IEnumerable<Spyro2Level> LookLevels() => Spyro2Levels.All.Where(l => l.Kind is Spyro2LevelKind.Homeworld or Spyro2LevelKind.Level or Spyro2LevelKind.Bonus);

    /// <summary>The picture of texture <paramref name="texture"/> of a level (null without a folder).</summary>
    public string? PicturePath(Spyro2LookLevel level, int texture) => Folder is { } f ? Path.Combine(f, PictureFolder, $"s2-{level.Index:00}-{texture:000}.png") : null;
    /// <summary>A level's sky in Spyro the Dragon's format (null without a folder).</summary>
    public string? SkyPath(Spyro2LookLevel level) => Folder is { } f ? Path.Combine(f, SkyFolder, $"s2-{level.Index:00}.sky") : null;

    /// <summary>The library saved in <paramref name="folder"/>, made from <paramref name="spyro2Disc"/> when there is none
    /// (or it is of an older version). Null without a usable disc and no library. Slow the first time: off the UI thread.</summary>
    public static Spyro2Looks? LoadOrBuild(string folder, string? spyro2Disc, IProgress<string>? progress = null, CancellationToken token = default)
    {
        if (Load(folder) is { } known) return known;
        if (spyro2Disc is null || !File.Exists(spyro2Disc)) return null;
        Spyro2Disc disc;
        try { disc = new Spyro2Disc(spyro2Disc); Spyro2Levels.Read(disc); }
        catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException) { return null; }
        var made = Build(disc, folder, progress, token);
        made.Save(folder);
        return made;
    }

    /// <summary>Measures every look level of the disc and writes its pictures and skies into <paramref name="folder"/>
    /// (<see cref="Save"/> writes the table).</summary>
    public static Spyro2Looks Build(Spyro2Disc disc, string folder, IProgress<string>? progress = null, CancellationToken token = default)
    {
        Directory.CreateDirectory(Path.Combine(folder, PictureFolder));
        Directory.CreateDirectory(Path.Combine(folder, SkyFolder));
        List<Spyro2LookLevel> levels = [];
        foreach (var level in LookLevels())
        {
            token.ThrowIfCancellationRequested();
            progress?.Report($"Measuring the look of Spyro 2's {level.Name}…");
            byte[] entry;
            Spyro2LevelData data;
            try { entry = Spyro2Levels.ReadEntry(disc, level); data = Spyro2LevelData.Parse(level, entry); }
            catch (InvalidDataException) { continue; }
            var look = Measure(level, data, entry, out byte[]? sky);
            if (look == null) continue;
            foreach (var (role, id) in look.Roles.Select(r => (r.Key, r.Value)).Concat(WallDress.BandsOf(RandomLevelLooks.KeyFor(level.Name)).Select(b => (b.Key, b.Value.Id))).Where(r => r.Item2 < data.Textures.Count).DistinctBy(r => r.Item2))
            {
                string path = Path.Combine(folder, PictureFolder, $"s2-{level.Index:00}-{id:000}.png");
                TerrainTexturePngWriter.WriteRgbaAsync(path, 64, 64, PictureFor(data, id, role), token).GetAwaiter().GetResult();
            }
            if (sky != null) File.WriteAllBytes(Path.Combine(folder, SkyFolder, $"s2-{level.Index:00}.sky"), sky);
            levels.Add(look);
        }
        return new Spyro2Looks { Levels = levels, Folder = Path.GetFullPath(folder) };
    }

    /// <summary>A level's look measured from its decoded data (null: the level has no floor to take a look from).
    /// <paramref name="sky"/> is its sky in Spyro the Dragon's format (null when it cannot be made).</summary>
    public static Spyro2LookLevel? Measure(Spyro2Level level, Spyro2LevelData data, byte[]? entry, out byte[]? sky)
    {
        Func<Spyro2SkyData?>? readSky = entry == null ? null : () => Spyro2Sky.Read(level, entry);
        string key = RandomLevelLooks.KeyFor(level.Name);
        return Measure(level.Index, level.Name, level.DataEntry, data.Textures, data.Sectors, data.Collision, data.GroundKinds, data.SkyBackground,
            (id, role) => PictureFor(data.Textures[id], () => data.Picture(id), () => data.SeeThroughPicture(id), role), readSky, out sky,
            TextureRoles.Off ? null : id => TextureRoles.RoleOf(key, id));
    }

    /// <summary>A look measured from a level's ground as Spyro 2 and Year of the Dragon both store it (their textures,
    /// sectors, collision and ground kinds are laid out alike): <paramref name="picture"/> gives a texture's picture as a
    /// look keeps it, <paramref name="readSky"/> the level's sky (null: none). Null: the level has no floor.</summary>
    internal static Spyro2LookLevel? Measure(int index, string name, int entryNumber, IReadOnlyList<YotdTerrainTexture> terrainTextures,
        IReadOnlyList<YotdSector> sectors, IReadOnlyList<YotdCollisionTriangle> collision, IReadOnlyList<YotdGroundKind> groundKinds, ColorRgba? skyBackground,
        Func<int, SurfaceRole, Rgba32[]> picture, Func<Spyro2SkyData?>? readSky, out byte[]? sky, Func<int, TextureRole>? roleOf = null)
    {
        sky = null;
        int n = terrainTextures.Count;
        if (n == 0) return null;
        var (floor, wall, ceiling, water, hot, sink, colours) = Areas(n, sectors, collision, groundKinds, out var light);
        var textures = new List<Spyro2LookTexture>();
        for (int t = 0; t < n; t++)
        {
            if (floor[t] + wall[t] + ceiling[t] + water[t] + hot[t] + sink[t] <= 0) continue;
            var average = SceneryLibrary.AverageOf(picture(t, water[t] >= Math.Max(hot[t], sink[t]) ? SurfaceRole.Water : hot[t] >= sink[t] ? SurfaceRole.Lava : SurfaceRole.Goo));
            // (2026-12-10) A solid texture the level lights mostly with a light of one place of its own (Sunrise Spring Home's
            // paths and cliffs lie in a dark blue grotto) is painted with the level's daylight: a look spreads the texture over a
            // whole new level, and the grotto's blue with it (Year of the Dragon's new Sunny Villa came out dark blue all over).
            // Liquids keep their own light (lava glows).
            bool apart = light.Apart[t] > 0.5 * light.Plain[t] && light.Daylight.Count > 0 && TextureNature.MeasuredLiquid(floor[t], wall[t], ceiling[t], water[t], hot[t], sink[t]) == null;
            textures.Add(new(t, average, Ramp(apart ? light.Daylight : colours[t]), (int)(floor[t] / 16), (int)(wall[t] / 16), (int)(ceiling[t] / 16),
                (int)(water[t] / 16), (int)(hot[t] / 16), (int)(sink[t] / 16), terrainTextures[t].SeeThrough) { Shades = LevelPaint.Shades(apart ? light.Daylight : colours[t]) });
        }
        return Finish(index, name, entryNumber, textures, floor, water, hot, sink, skyBackground, readSky, out sky, roleOf);
    }

    /// <summary>The liquid each of a level's textures is by the level's own ground (<see cref="TextureNature.MeasuredLiquid(double, double, double, double, double, double)"/>:
    /// water, lava, ooze; null: none), as <see cref="Measure(int, string, int, IReadOnlyList{YotdTerrainTexture}, IReadOnlyList{YotdSector}, IReadOnlyList{YotdCollisionTriangle}, IReadOnlyList{YotdGroundKind}, ColorRgba?, Func{int, SurfaceRole, Rgba32[]}, Func{Spyro2SkyData?}?, out byte[]?)"/>
    /// measures a look's: a hosted ground's liquids take only these (Spyro2TerrainCompiler).</summary>
    internal static SurfaceRole?[] LiquidKinds(int textures, IReadOnlyList<YotdSector> sectors, IReadOnlyList<YotdCollisionTriangle> collision, IReadOnlyList<YotdGroundKind> groundKinds)
    {
        var (floor, wall, ceiling, water, hot, sink, _) = Areas(textures, sectors, collision, groundKinds, out _);
        return [.. Enumerable.Range(0, textures).Select(t => TextureNature.MeasuredLiquid(floor[t], wall[t], ceiling[t], water[t], hot[t], sink[t]))];
    }

    /// <summary>How far (degrees between colours) a face's light may turn from the level's own before it is a light of its
    /// place (Sunrise Spring Home's grotto, 30°-40° from the level's light; the shading of daylit ground stays within 20°).</summary>
    public const double LitApartDegrees = 25;

    /// <summary>The level's light: each texture's area on plain ground (not water, burning or sinking ground), how much of
    /// that is lit apart (<see cref="LitApartDegrees"/> from the level's light: the area-weighted mean of its plain faces'
    /// colours), and the vertex colours of every plain face lit as the level is (its daylight).</summary>
    internal sealed record LevelLight(double[] Plain, double[] Apart, List<ColorRgba> Daylight);

    /// <summary>How much of a level's floor, walls, ceilings and water, burning and sinking ground each of its textures covers
    /// (area; walls Spyro does not touch count half) and the vertex colours it is painted with.</summary>
    private static (double[] Floor, double[] Wall, double[] Ceiling, double[] Water, double[] Hot, double[] Sink, List<ColorRgba>[] Colours) Areas(int n,
        IReadOnlyList<YotdSector> sectors, IReadOnlyList<YotdCollisionTriangle> collision, IReadOnlyList<YotdGroundKind> groundKinds, out LevelLight light)
    {
        var (pieces, _, _, _, _) = YearOfTheDragonLevelImport.Pieces(sectors);
        // The ground under each face: every collision triangle votes for the faces that have its three corners.
        var byXY = new Dictionary<(int, int), List<int>>();
        for (int i = 0; i < pieces.Count; i++)
            foreach (var p in pieces[i].Points)
            {
                var key = ((int)p.X, (int)p.Y);
                if (!byXY.TryGetValue(key, out var list)) byXY[key] = list = [];
                if (list.Count == 0 || list[^1] != i) list.Add(i);
            }
        bool Has(YearOfTheDragonLevelImport.Piece p, Vector3f v) => p.Points.Any(q => q.X == v.X && q.Y == v.Y && Math.Abs(q.Z - v.Z) <= 1);
        var touched = new bool[pieces.Count];
        var ground = new char[pieces.Count];   // 'w' water, 'h' hot, 's' sink, '\0' plain
        foreach (var t in collision)
        {
            if (!byXY.TryGetValue(((int)t.A.X, (int)t.A.Y), out var list)) continue;
            char kind = t.Water ? 'w' : t.Kind != 0x3F && t.Kind < groundKinds.Count ? groundKinds[t.Kind].Type switch { 0 => 's', 1 => 'h', _ => '\0' } : '\0';
            foreach (int i in list)
                if (Has(pieces[i], t.A) && Has(pieces[i], t.B) && Has(pieces[i], t.C))
                {
                    touched[i] = true;
                    if (kind != '\0') ground[i] = kind;
                }
        }
        // Which way the level's faces look up: most of a level's floor area looks up (as the scenery library reads it).
        double sum = 0;
        foreach (var p in pieces)
        {
            double up = SceneryCutter.Up(p.Points, p.FrontReversed);
            if (Math.Abs(up) >= 0.9) sum += Math.Sign(up) * SceneryCutter.Area(p.Points);
        }
        int sign = sum < 0 ? -1 : 1;
        double[] floor = new double[n], wall = new double[n], ceiling = new double[n], water = new double[n], hot = new double[n], sink = new double[n];
        var colours = Enumerable.Range(0, n).Select(_ => new List<ColorRgba>()).ToArray();
        for (int i = 0; i < pieces.Count; i++)
        {
            var p = pieces[i];
            if (p.Texture < 0 || p.Texture >= n) continue;
            double area = SceneryCutter.Area(p.Points), up = sign * SceneryCutter.Up(p.Points, p.FrontReversed);
            if (p.TwoSided) up = Math.Abs(up);
            int t = p.Texture;
            colours[t].AddRange(p.Near);
            switch (ground[i])
            {
                case 'w': water[t] += area; continue;
                case 'h': hot[t] += area; continue;
                case 's': sink[t] += area; continue;
            }
            if (up > 0.6) { if (touched[i]) floor[t] += area; }
            else if (up < -0.6) ceiling[t] += area;
            else wall[t] += touched[i] ? area : area / 2;
        }
        light = Light(n, pieces, ground);
        return (floor, wall, ceiling, water, hot, sink, colours);
    }

    private static LevelLight Light(int n, List<YearOfTheDragonLevelImport.Piece> pieces, char[] ground)
    {
        double[] plain = new double[n], apart = new double[n];
        List<ColorRgba> daylight = [];
        var lit = new List<(int Index, double Area, double R, double G, double B)>();
        for (int i = 0; i < pieces.Count; i++)
        {
            var p = pieces[i];
            if (p.Texture < 0 || p.Texture >= n || ground[i] != '\0' || p.Near.Length == 0) continue;
            lit.Add((i, SceneryCutter.Area(p.Points), p.Near.Average(c => (double)c.R), p.Near.Average(c => (double)c.G), p.Near.Average(c => (double)c.B)));
        }
        double total = lit.Sum(x => x.Area);
        if (total <= 0) return new(plain, apart, daylight);
        double lr = lit.Sum(x => x.Area * x.R) / total, lg = lit.Sum(x => x.Area * x.G) / total, lb = lit.Sum(x => x.Area * x.B) / total, ll = Math.Sqrt(lr * lr + lg * lg + lb * lb);
        foreach (var (i, area, r, g, b) in lit)
        {
            double l = Math.Sqrt(r * r + g * g + b * b);
            double degrees = l < 1 || ll < 1 ? 0 : Math.Acos(Math.Clamp((r * lr + g * lg + b * lb) / (l * ll), -1, 1)) * 180 / Math.PI;
            int t = pieces[i].Texture;
            plain[t] += area;
            if (degrees > LitApartDegrees) apart[t] += area;
            else daylight.AddRange(pieces[i].Near);
        }
        return new(plain, apart, daylight);
    }

    private static Spyro2LookLevel? Finish(int index, string name, int entryNumber, List<Spyro2LookTexture> textures, double[] floor, double[] water, double[] hot, double[] sink,
        ColorRgba? skyBackground, Func<Spyro2SkyData?>? readSky, out byte[]? sky, Func<int, TextureRole>? roleOf = null)
    {
        sky = null;
        var roles = RolesOf(textures, roleOf);
        if (roles == null) return null;
        // The sky: the level's own, as a 360° picture, then as Spyro the Dragon's sky (its colours across the sky).
        ColorRgba background = skyBackground ?? new ColorRgba(80, 128, 112), top = background, horizon = background, below = background;
        if (readSky != null)
        {
            try
            {
                if (readSky() is { } s2sky)
                {
                    var panorama = SkyPanorama.FromImage(Spyro2Sky.Render(s2sky, 1024));
                    background = s2sky.Background;
                    static ColorRgba C((byte R, byte G, byte B) c) => new(c.R, c.G, c.B);
                    top = C(panorama.AverageBetween(0, 0.15)); horizon = C(panorama.AverageBetween(0.4, 0.5)); below = C(panorama.AverageBetween(0.55, 0.8));
                    foreach (int triangles in new[] { 2600, 1800, 1200 })
                    {
                        var built = NativeSkyBuilder.Build(panorama, new SkyBuildOptions(triangles));
                        if (built.Parts <= 254) { sky = built.Block; break; }
                    }
                }
            }
            catch (InvalidDataException) { sky = null; }
        }
        var liquids = new (SurfaceRole Role, double Area)[] { (SurfaceRole.Water, water.Sum()), (SurfaceRole.Lava, hot.Sum()), (SurfaceRole.Goo, sink.Sum()) };
        var liquid = liquids.Where(l => l.Area > 0.01 * Math.Max(1, floor.Sum())).OrderByDescending(l => l.Area).Select(l => (SurfaceRole?)l.Role).FirstOrDefault() ?? SurfaceRole.Water;
        return new(index, name, entryNumber, roles, textures, background, top, horizon, below, liquid);
    }

    /// <summary>A texture's picture as a look keeps it: as the level draws it; a see-through liquid (Spyro 2's water is
    /// blended with what lies under it) laid over a bed of its own colour, so it reads as water, lava or ooze where it is
    /// drawn solid (every level of Spyro the Dragon draws its liquids solid; Spyro 2's compiler brings pictures in solid).</summary>
    internal static Rgba32[] PictureFor(Spyro2LevelData data, int id, SurfaceRole role) =>
        PictureFor(data.Textures[id], () => data.Picture(id), () => data.SeeThroughPicture(id), role);

    /// <summary>As <see cref="PictureFor(Spyro2LevelData, int, SurfaceRole)"/> for a texture of either game's ground (its
    /// picture as drawn, and with each texel's alpha).</summary>
    internal static Rgba32[] PictureFor(YotdTerrainTexture texture, Func<Rgba32[]> plain, Func<Rgba32[]> seeThrough, SurfaceRole role)
    {
        if (!texture.SeeThrough) return plain();
        var bed = role switch { SurfaceRole.Lava => (R: 170, G: 60, B: 24), SurfaceRole.Goo => (R: 86, G: 60, B: 112), _ => (R: 34, G: 82, B: 150) };
        int blend = texture.Blend;
        return [.. seeThrough().Select(c => c.A switch
        {
            0 => new Rgba32((byte)bed.R, (byte)bed.G, (byte)bed.B, 255),
            255 => c with { A = 255 },
            _ => blend switch
            {
                0 => new Rgba32((byte)((bed.R + c.R) / 2), (byte)((bed.G + c.G) / 2), (byte)((bed.B + c.B) / 2), 255),
                2 => new Rgba32((byte)Math.Max(0, bed.R - c.R), (byte)Math.Max(0, bed.G - c.G), (byte)Math.Max(0, bed.B - c.B), 255),
                3 => new Rgba32((byte)Math.Min(255, bed.R + c.R / 4), (byte)Math.Min(255, bed.G + c.G / 4), (byte)Math.Min(255, bed.B + c.B / 4), 255),
                _ => new Rgba32((byte)Math.Min(255, bed.R + c.R), (byte)Math.Min(255, bed.G + c.G), (byte)Math.Min(255, bed.B + c.B), 255),
            },
        })];
    }

    /// <summary>Six steps of a texture's vertex colours, darkest to lightest (by brightness; the twelfths' middles).</summary>
    private static ColorRgba[] Ramp(List<ColorRgba> colours)
    {
        if (colours.Count == 0) return [new(72, 72, 72), new(96, 96, 96), new(112, 112, 112), new(128, 128, 128), new(144, 144, 144), new(160, 160, 160)];
        var sorted = colours.OrderBy(c => 0.3 * c.R + 0.59 * c.G + 0.11 * c.B).ToList();
        return [.. Enumerable.Range(0, 6).Select(k => sorted[Math.Min(sorted.Count - 1, (2 * k + 1) * sorted.Count / 12)]).Select(c => new ColorRgba(c.R, c.G, c.B))];
    }

    private static double Distance(ColorRgba a, ColorRgba b) =>
        Math.Sqrt(0.3 * (a.R - b.R) * (a.R - b.R) + 0.59 * (a.G - b.G) * (a.G - b.G) + 0.11 * (a.B - b.B) * (a.B - b.B));

    /// <summary>Which texture does each job, from what each covers (null: the level has no floor). The ground is the
    /// floor it has most of; a path the next floor of another colour; the banks the next; rock walls the wall it has most of,
    /// rims and stepping stones the next, castle walls the next; ceilings and the undersides of floating land what it
    /// has overhead; water, lava and ooze what lies on its water, burning and sinking ground. Jobs it has nothing for are
    /// left to the look's usual stand-ins (<see cref="RandomLevelLooks"/>).</summary>
    /// <param name="roleOf">What each texture is for in its level (<see cref="TextureRoles"/>): each job takes only a texture
    /// that is for it (the ground natural ground, paths paths, rock walls natural rock, castle walls built walls, roofs
    /// roofs, planks planks), the biggest of those as before; never a trim, a door, a window, an emblem or a piece of a
    /// picture. A job the level has no texture for is left to the look's stand-ins. Null: every texture may do any job (as
    /// before 2026-11-29).</param>
    public static Dictionary<SurfaceRole, int>? RolesOf(IReadOnlyList<Spyro2LookTexture> textures, Func<int, TextureRole>? roleOf = null)
    {
        var solid = textures.Where(t => !t.SeeThrough).ToList();
        double floorTotal = solid.Sum(t => (double)t.Floor), wallTotal = solid.Sum(t => (double)t.Wall), all = solid.Sum(t => (double)(t.Floor + t.Wall + t.Ceiling));
        if (floorTotal <= 0) return null;
        // (A level none of whose textures the table holds: as before.)
        if (roleOf != null && textures.All(t => roleOf(t.Id) == TextureRole.Unknown)) roleOf = null;
        bool Is(Spyro2LookTexture t, params TextureRole[] ok) => roleOf == null || roleOf(t.Id) is var r && (r == TextureRole.Unknown || ok.Contains(r));
        // (With roles: a fill only, never a trim or a one-purpose picture.)
        var fill = roleOf == null ? solid : [.. solid.Where(t => Is(t, TextureRole.Ground, TextureRole.Path, TextureRole.Rock, TextureRole.Wall, TextureRole.Wood, TextureRole.Roof))];
        var floors = fill.Where(t => t.Floor >= 0.02 * floorTotal && t.Floor >= t.Wall).OrderByDescending(t => t.Floor).ThenBy(t => t.Id).ToList();
        if (floors.Count == 0) floors = [.. fill.Where(t => t.Floor > 0).OrderByDescending(t => t.Floor).ThenBy(t => t.Id)];
        if (floors.Count == 0) floors = [.. solid.Where(t => t.Floor > 0).OrderByDescending(t => t.Floor).ThenBy(t => t.Id)];
        // The ground: natural ground where the level has it (else its paving, which the look's natural faces then leave).
        var ground = floors.FirstOrDefault(t => Is(t, TextureRole.Ground)) ?? floors.FirstOrDefault(t => Is(t, TextureRole.Path)) ?? floors[0];
        var roles = new Dictionary<SurfaceRole, int> { [SurfaceRole.Ground] = ground.Id };
        var groundColour = ground.Average;
        var rest = floors.Where(t => t != ground).Take(5).ToList();
        var path = rest.Where(t => Is(t, TextureRole.Path, TextureRole.Ground) && Distance(t.Average, groundColour) >= 36).OrderByDescending(t => t.Floor).FirstOrDefault();
        if (path != null) { roles[SurfaceRole.Path] = path.Id; rest.Remove(path); }
        if (rest.FirstOrDefault(t => Is(t, TextureRole.Ground)) is { } alt) { roles[SurfaceRole.GroundAlt] = alt.Id; rest.Remove(alt); }
        if (path == null && rest.FirstOrDefault(t => Is(t, TextureRole.Path, TextureRole.Ground)) is { } next) { roles[SurfaceRole.Path] = next.Id; rest.Remove(next); }
        if (rest.FirstOrDefault(t => Is(t, TextureRole.Path)) is { } paving && paving.Floor >= 0.05 * floorTotal) roles[SurfaceRole.Paving] = paving.Id;
        var used = roles.Values.ToHashSet();
        var walls = fill.Where(t => t.Wall >= 0.02 * Math.Max(1, wallTotal) && t.Wall > t.Floor && !used.Contains(t.Id)).OrderByDescending(t => t.Wall).ThenBy(t => t.Id).ToList();
        if (walls.Count == 0) walls = [.. fill.Where(t => t.Wall > 0).OrderByDescending(t => t.Wall).ThenBy(t => t.Id).Take(1)];
        // Rock walls natural rock; castle walls built walls (with roles: each the biggest of its kind).
        var rock = walls.Where(t => Is(t, TextureRole.Rock)).ToList();
        if (rock.Count > 0) roles[SurfaceRole.Cliff] = rock[0].Id;
        if (rock.Count > 1) roles[SurfaceRole.Rock] = rock[1].Id;
        if (roleOf == null) { if (walls.Count > 2) roles[SurfaceRole.Brick] = walls[2].Id; }
        else if (walls.FirstOrDefault(t => Is(t, TextureRole.Wall)) is { } wall) roles[SurfaceRole.Brick] = wall.Id;
        if (roleOf != null)
        {
            // A level without natural rock: its walls for the castle's walls and the job's stand-ins for the rock.
            if (!roles.ContainsKey(SurfaceRole.Cliff) && roles.TryGetValue(SurfaceRole.Brick, out int brick)) roles[SurfaceRole.Cliff] = brick;
            if (fill.Where(t => Is(t, TextureRole.Roof) && roleOf(t.Id) == TextureRole.Roof).MaxBy(t => t.Floor + t.Wall) is { } roof) roles[SurfaceRole.Roof] = roof.Id;
            if (fill.Where(t => roleOf(t.Id) == TextureRole.Wood).MaxBy(t => t.Floor + t.Wall) is { } planks) roles[SurfaceRole.Wood] = planks.Id;
        }
        var overhead = fill.Where(t => t.Ceiling > 0.01 * all && Is(t, TextureRole.Rock, TextureRole.Wall)).OrderByDescending(t => t.Ceiling).ThenBy(t => t.Id).FirstOrDefault();
        if (overhead != null) { roles[SurfaceRole.Ceiling] = overhead.Id; roles[SurfaceRole.Underside] = overhead.Id; }
        void Liquid(SurfaceRole role, Func<Spyro2LookTexture, int> area)
        {
            if (textures.Where(t => area(t) > 0).OrderByDescending(area).ThenBy(t => t.Id).FirstOrDefault() is { } best) roles[role] = best.Id;
        }
        Liquid(SurfaceRole.Water, t => t.Water);
        Liquid(SurfaceRole.Lava, t => t.Hot);
        Liquid(SurfaceRole.Goo, t => t.Sink);
        return roles;
    }

    // ---- storage ----

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = false, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    /// <summary>Saves the table (the pictures and skies are written by <see cref="Build"/>).</summary>
    public void Save(string folder)
    {
        Directory.CreateDirectory(folder);
        static uint U(ColorRgba c) => (uint)(c.R << 16 | c.G << 8 | c.B);
        var dto = new Stored(Version, [.. Levels.Select(l => new StoredLevel(l.Index, l.Name, l.Entry, l.Roles.ToDictionary(r => r.Key.ToString(), r => r.Value),
            [.. l.Textures.Select(t => new StoredTexture(t.Id, U(t.Average), [.. t.Ramp.Select(U)], t.Floor, t.Wall, t.Ceiling, t.Water, t.Hot, t.Sink, t.SeeThrough, [.. (t.Shades ?? []).Select(U)]))],
            U(l.SkyBackground), U(l.SkyTop), U(l.SkyHorizon), U(l.SkyBelow), l.Liquid.ToString()))]);
        string temp = Path.Combine(folder, FileName + ".tmp");
        File.WriteAllText(temp, JsonSerializer.Serialize(dto, Json));
        File.Move(temp, Path.Combine(folder, FileName), overwrite: true);
        Folder = Path.GetFullPath(folder);
    }

    /// <summary>The library saved in <paramref name="folder"/> (null: none, unreadable, of an older version, or its pictures
    /// are missing).</summary>
    public static Spyro2Looks? Load(string folder)
    {
        string path = Path.Combine(folder, FileName);
        if (!File.Exists(path)) return null;
        try
        {
            var dto = JsonSerializer.Deserialize<Stored>(File.ReadAllText(path), Json);
            if (dto == null || dto.Version != CurrentVersion || dto.Levels == null) return null;
            static ColorRgba C(uint v) => new((byte)(v >> 16), (byte)(v >> 8), (byte)v);
            var levels = dto.Levels.Select(l => new Spyro2LookLevel(l.Index, l.Name, l.Entry,
                l.Roles.ToDictionary(r => Enum.Parse<SurfaceRole>(r.Key), r => r.Value),
                [.. l.Textures.Select(t => new Spyro2LookTexture(t.Id, C(t.Average), [.. t.Ramp.Select(C)], t.Floor, t.Wall, t.Ceiling, t.Water, t.Hot, t.Sink, t.SeeThrough) { Shades = t.Shades is { Length: > 0 } shades ? [.. shades.Select(C)] : null })],
                C(l.Background), C(l.Top), C(l.Horizon), C(l.Below), Enum.Parse<SurfaceRole>(l.Liquid))).ToList();
            var library = new Spyro2Looks { Version = dto.Version, Levels = levels, Folder = Path.GetFullPath(folder) };
            if (levels.Any(l => l.Roles.Values.Any(id => library.PicturePath(l, id) is not { } p || !File.Exists(p)))) return null;
            return library;
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException or ArgumentException or FormatException or InvalidDataException) { return null; }
    }

    private sealed record Stored(int Version, IReadOnlyList<StoredLevel>? Levels);
    private sealed record StoredLevel(int Index, string Name, int Entry, Dictionary<string, int> Roles, IReadOnlyList<StoredTexture> Textures,
        uint Background, uint Top, uint Horizon, uint Below, string Liquid);
    private sealed record StoredTexture(int Id, uint Average, uint[] Ramp, int Floor, int Wall, int Ceiling, int Water, int Hot, int Sink, bool SeeThrough, uint[]? Shades = null);
}
