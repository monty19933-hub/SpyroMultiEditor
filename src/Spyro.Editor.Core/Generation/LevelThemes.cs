using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Generation;

/// <summary>An original level's terrain texture (level key, 0-based texture id) and the shade it is drawn with (128 = as
/// stored).</summary>
public sealed record ThemeTexture(string Level, int Id, byte Shade = 128)
{
    /// <summary>A shade per channel (lava's orange) instead of <see cref="Shade"/>.</summary>
    public ColorRgba? Tint { get; init; }
    /// <summary>The colours the original level itself paints this texture with, darkest to lightest, when measured
    /// (<see cref="LevelDnaTable"/>, or for a Spyro 2 level's texture <see cref="Measured"/>); the generator's faces take
    /// their colours from it.</summary>
    public IReadOnlyList<ColorRgba>? Ramp => Tint == null ? Measured ?? LevelDna.Ramp(Level, Id) : null;
    /// <summary>The same colours by light and by hue (<see cref="LevelPaint.Shades"/>), when measured.</summary>
    public IReadOnlyList<ColorRgba>? Shades => Tint == null ? MeasuredShades ?? LevelDna.Shades(Level, Id) : null;
    public IReadOnlyList<ColorRgba>? MeasuredShades { get; init; }
    /// <summary>The texture's own colour (what it looks like far away), when measured.</summary>
    public ColorRgba? Average => MeasuredAverage ?? LevelDna.Average(Level, Id);

    /// <summary>A Spyro 2 level's texture (<see cref="Spyro2Looks"/>): its picture, a 64 x 64 PNG the editor made from the
    /// user's disc (null: a Spyro the Dragon texture, which a built level names by WAD entry and number). A Spyro the
    /// Dragon level carries the picture in a spare texture slot; a Spyro 2 level takes it in as a texture of its own (or,
    /// in the level the texture comes from, uses it as it is).</summary>
    public string? Picture { get; init; }
    /// <summary>The Spyro 2 level's data entry (with <see cref="Picture"/>).</summary>
    public int Entry { get; init; }
    /// <summary>The Spyro 2 level's own vertex colours for the texture, darkest to lightest, and its picture's average.</summary>
    public IReadOnlyList<ColorRgba>? Measured { get; init; }
    public ColorRgba? MeasuredAverage { get; init; }
    /// <summary>The Spyro the Dragon texture that stands in for a <see cref="Picture"/> a level cannot carry (no spare slot
    /// left, no Spyro the Dragon disc for the slots): the texture nearest in colour that does the same job.</summary>
    public ThemeTexture? Instead { get; init; }
    /// <summary>The liquid a Spyro 2 or Year of the Dragon level's texture is by that level's own ground (water, lava, ooze:
    /// <see cref="TextureNature.MeasuredLiquid(Spyro2LookTexture)"/>; null: not a liquid, or a Spyro the Dragon texture,
    /// which <see cref="TextureNature"/> reviews by key).</summary>
    public SurfaceRole? Liquid { get; init; }
    /// <summary>For a wall's band (<see cref="WallDress"/>): how high it is and how many quarter turns its level draws it
    /// round (null: as its game usually draws its walls).</summary>
    public int BandHeight { get; init; }
    public int? Turn { get; init; }
}

/// <summary>What was measured from the original levels (<see cref="LevelDnaTable"/>), by level key and texture id.</summary>
public static class LevelDna
{
    private static readonly Dictionary<(string, int), (ColorRgba Average, ColorRgba[] Ramp)> Entries = Load();

    private static Dictionary<(string, int), (ColorRgba, ColorRgba[])> Load()
    {
        static ColorRgba C(uint v) => new((byte)(v >> 16), (byte)(v >> 8), (byte)v);
        var map = new Dictionary<(string, int), (ColorRgba, ColorRgba[])>();
        foreach (var (level, textures) in LevelDnaTable.Levels)
            foreach (var (id, average, ramp) in textures) map[(level, id)] = (C(average), [.. ramp.Select(C)]);
        return map;
    }

    /// <summary>Six steps of light. The old table's were read from the levels' colours for the near distance, which hold the
    /// texture's own colour already (grass lit bright green, and green twice over); with <see cref="LevelPaint"/> they are the
    /// middle hues of <see cref="Shades"/>, read from the colours up close.</summary>
    public static IReadOnlyList<ColorRgba>? Ramp(string level, int id) => LevelPaint.On && Shades(level, id) is { Count: LevelPaint.LightSteps * LevelPaint.HueSteps } shades
        ? [.. Enumerable.Range(0, LevelPaint.LightSteps).Select(l => shades[l * LevelPaint.HueSteps + LevelPaint.HueSteps / 2])] : Measured(level, id);
    internal static IReadOnlyList<ColorRgba>? Measured(string level, int id) => Entries.TryGetValue((level, id), out var e) ? e.Ramp : null;
    /// <summary>The level's colours for the texture by light and hue (<see cref="LevelPaint.Shades"/>); null: not measured.</summary>
    public static IReadOnlyList<ColorRgba>? Shades(string level, int id) => Painted.Value.GetValueOrDefault((level, id));
    private static readonly Lazy<Dictionary<(string, int), ColorRgba[]>> Painted = new(() =>
    {
        var map = new Dictionary<(string, int), ColorRgba[]>();
        foreach (var (level, textures) in LevelShadesTable.Levels)
            foreach (var (id, shades) in textures)
                map[(level, id)] = [.. Enumerable.Range(0, shades.Length / 6).Select(k => new ColorRgba(Convert.ToByte(shades.Substring(6 * k, 2), 16), Convert.ToByte(shades.Substring(6 * k + 2, 2), 16), Convert.ToByte(shades.Substring(6 * k + 4, 2), 16)))];
        return map;
    });
    public static ColorRgba? Average(string level, int id) => Entries.TryGetValue((level, id), out var e) ? e.Average : null;
    /// <summary>Whether a built level can carry the level's texture (a still picture in the game's usual layout).</summary>
    public static bool Static(string level, int id) => LevelDnaTable.Static.TryGetValue(level, out var ids) && Array.IndexOf(ids, id) >= 0;
}

/// <summary>The colours a role is painted in when the generator paints its own pictures: base, dark and light.</summary>
public sealed record ThemeColors(ColorRgba Base, ColorRgba Dark, ColorRgba Light);

/// <summary>A look for a generated level: a texture and colours for every role, the light, the sky, the music and the
/// words its name is made from.</summary>
public sealed record LevelTheme(string Key, string Name, IReadOnlyDictionary<SurfaceRole, ThemeTexture> Textures,
    IReadOnlyDictionary<SurfaceRole, ThemeColors> Colors, string SkyLevel, IReadOnlyList<int> Music,
    IReadOnlyList<string> Adjectives, IReadOnlyList<string> Nouns)
{
    /// <summary>Styles this theme suits, with weights (themes are chosen for a style by these).</summary>
    public IReadOnlyDictionary<LevelStyle, double> Styles { get; init; } = new Dictionary<LevelStyle, double>();
    /// <summary>The liquid of the theme's pools and moats.</summary>
    public SurfaceRole Liquid { get; init; } = SurfaceRole.Water;
    /// <summary>Sun direction (degrees round from east, degrees up), how bright faces turned away from it stay (0-1), and
    /// the light's colour (128 = white).</summary>
    public double SunAzimuth { get; init; } = 225;
    public double SunElevation { get; init; } = 50;
    public double Ambient { get; init; } = 0.62;
    public ColorRgba Light { get; init; } = new(128, 128, 128);
    /// <summary>The painted sky: top, horizon, below the horizon, the sun (or moon), clouds; stars for a night sky.</summary>
    public ColorRgba SkyTop { get; init; } = new(64, 112, 200);
    public ColorRgba SkyHorizon { get; init; } = new(176, 208, 240);
    public ColorRgba SkyBelow { get; init; } = new(96, 128, 112);
    public ColorRgba SkySun { get; init; } = new(255, 244, 200);
    public ColorRgba SkyClouds { get; init; } = new(244, 244, 250);
    public double CloudAmount { get; init; } = 0.45;
    public bool Stars { get; init; }
    /// <summary>The land round the level runs up into jagged peaks (Magic Crafters) instead of rounded hilltops.</summary>
    public bool Peaks { get; init; }
    /// <summary>Distant hills painted round the horizon (their colour; null: none).</summary>
    public ColorRgba? SkyHills { get; init; } = new(88, 120, 104);

    /// <summary>The game the look comes from (a mix of both: the game of its floors).</summary>
    public SceneryGame Game { get; init; } = SceneryGame.SpyroTheDragon;
    /// <summary>How the look is named in sentences ("Artisans", "Spyro 2's Glimmer", "Glimmer with Stone Hill's rock").</summary>
    public string Title { get => _title ?? Name; init => _title = value; }
    private readonly string? _title;
    /// <summary>The Spyro the Dragon look a look of Spyro 2 (or a mix) goes with, the one nearest it in kind and colour:
    /// its made trees, music, doorway shapes and the kind of trees and rocks it takes, and the level whose objects Random
    /// objects starts on (null: the look is one of Spyro the Dragon's own).</summary>
    public string? Partner { get; init; }
    /// <summary>The look's own sky as a Spyro the Dragon level keeps one (a Spyro 2 level's sky turned into the game's sky
    /// format) and its background colour; null: <see cref="SkyLevel"/>'s sky.</summary>
    public byte[]? Sky { get; init; }
    public ColorRgba? SkyBackground { get; init; }
    /// <summary>A sky without blue, low or high (Misty Bog, Tree Tops): what lies under it holds none either.</summary>
    public bool MurkySky => SkyHorizon.B < SkyHorizon.G && SkyHorizon.R < 1.15 * SkyHorizon.G && SkyTop.B < 1.15 * SkyTop.G;
    /// <summary>A Spyro 2 look's level (its name): on the Spyro 2 tab the level takes that level's sky.</summary>
    public string? Spyro2Level { get; init; }
    /// <summary>A Year of the Dragon look's level (its name).</summary>
    public string? YotdLevel { get; init; }
    /// <summary>A Year of the Dragon look's own sky as that game keeps it (a file in the project's editor-cache, in Spyro 2's
    /// sky layout): a Spyro 2 level made in the look takes it (null: none).</summary>
    public string? NativeSky { get; init; }
    /// <summary>The Spyro the Dragon look whose key settles what depends on a level of Spyro the Dragon (its scenery kinds,
    /// doorways, Random objects' level type).</summary>
    public string Spyro1Key => Partner ?? Key;
    /// <summary>For a look whose own water, lava or ooze is not that liquid (a wall's stone where its level's water lay
    /// under it): the liquid of the kind from a look of the three games like it (green, snowy, dark…) nearest in colour to
    /// what its level drew there (<see cref="RandomLevelLooks.From(Spyro2Looks?, YearOfTheDragonLooks?)"/>;
    /// <see cref="TextureNature.WithLiquids"/>). Null: none needed.</summary>
    public IReadOnlyDictionary<SurfaceRole, ThemeTexture>? LiquidStandIns { get; init; }
    /// <summary>What the look's own level builds its walls of (<see cref="WallDress"/>): the bodies, lips, bands and feet of
    /// its cliffs and of its built walls.</summary>
    public IReadOnlyDictionary<SurfaceRole, ThemeTexture> WallTextures { get; init; } = new Dictionary<SurfaceRole, ThemeTexture>();
}

public static class LevelThemes
{
    private static readonly ThemeTexture Lava = new("gnastygnorc", 14) { Tint = new ColorRgba(200, 92, 52) };
    private static readonly ThemeTexture Water = new("alpineridge", 36);
    private static readonly ThemeTexture Goo = new("drycanyon", 24);
    /// <summary>The liquids the looks' own levels have, by the ground under them (2026-12-21, <c>--paint-liquids</c>): Dark Hollow's
    /// is a deep blue, Twilight Harbor's (whose sea is see-through) its neighbour Gnorc Cove's indigo, Cliff Town's ooze is tar.
    /// Every look had Alpine Ridge's cyan and Dry Canyon's purple before; Misty Bog's swamp was that look's ground, though Spyro
    /// loses a life on it.</summary>
    private static readonly Dictionary<string, (ThemeTexture? Water, ThemeTexture? Goo)> OwnLiquids = new()
    {
        // (A look with no ooze of its own takes its neighbours', tar by the harbour, else Dry Canyon's purple. Not Misty Bog's swamp:
        // in the Artisans' paved yards that was asphalt, and painted green a lawn, and Spyro is hurt by it.)
        ["artisans"] = (null, null), ["stonehill"] = (null, null), ["toasty"] = (null, null),
        ["icecavern"] = (null, new("icecavern", 13)), ["doctorshemp"] = (null, new("clifftown", 33)), ["beastmakers"] = (null, new("beastmakers", 41)),
        ["terracevillage"] = (null, new("terracevillage", 53)), ["metalhead"] = (null, new("metalhead", 67)), ["gnorccove"] = (new("gnorccove", 10), new("clifftown", 33)),
        ["darkhollow"] = (new("darkhollow", 16), null), ["townsquare"] = (new("townsquare", 0), null), ["peacekeepers"] = (new("peacekeepers", 2), new("peacekeepers", 26)),
        ["magiccrafters"] = (new("magiccrafters", 52), null), ["highcaves"] = (new("highcaves", 67), null), ["wizardpeak"] = (new("wizardpeak", 67), null),
        ["loftycastle"] = (new("loftycastle", 78), null), ["darkpassage"] = (new("darkpassage", 30), null), ["dreamweavers"] = (new("dreamweavers", 13), null),
        ["hauntedtowers"] = (new("hauntedtowers", 79), null), ["twilightharbor"] = (new("gnorccove", 10), new("clifftown", 33)),
        ["clifftown"] = (null, new("clifftown", 33)), ["mistybog"] = (null, new("mistybog", 38)), ["treetops"] = (null, null),
    };
    private static readonly ThemeTexture Chevrons = new("loftycastle", 22);
    // Leaves are lit brighter than the levels they come from paint them (Artisans' hedges stand in shade): a tree's top
    // a little over the picture's own brightness, its underside in shadow.
    private static readonly ThemeTexture HedgeLeaves = new("artisans", 32) { Tint = new ColorRgba(150, 160, 144) },
        MossyLeaves = new("mistybog", 27) { Tint = new ColorRgba(93, 109, 129) },
        PineNeedles = new("artisans", 30) { Tint = new ColorRgba(144, 156, 144) }, Bark = new("mistybog", 7);

    /// <summary>Roles a look does not name take another role's texture, in this order.</summary>
    private static readonly (SurfaceRole Role, SurfaceRole From)[] Fallbacks =
    [
        (SurfaceRole.GroundAlt, SurfaceRole.Ground), (SurfaceRole.Path, SurfaceRole.Ground), (SurfaceRole.Paving, SurfaceRole.Path),
        (SurfaceRole.Dirt, SurfaceRole.Path), (SurfaceRole.Sand, SurfaceRole.Path), (SurfaceRole.CliffTop, SurfaceRole.Cliff),
        (SurfaceRole.Rock, SurfaceRole.Cliff), (SurfaceRole.CaveWall, SurfaceRole.Cliff), (SurfaceRole.Ceiling, SurfaceRole.CaveWall),
        (SurfaceRole.Underside, SurfaceRole.Rock), (SurfaceRole.Brick, SurfaceRole.Cliff), (SurfaceRole.Roof, SurfaceRole.Brick),
        (SurfaceRole.Wood, SurfaceRole.Paving),
    ];
    /// <summary>Roles a look does not name take another role's texture, in this order (for looks of other games).</summary>
    internal static IReadOnlyList<(SurfaceRole Role, SurfaceRole From)> FallbackRoles => Fallbacks;

    /// <summary>A look taken from one of the game's levels: the textures that level itself uses for its ground, banks,
    /// rock and paths (by how much of each the level is made of), painted with the level's own colours
    /// (<see cref="LevelDnaTable"/>), under its sky, to its music.</summary>
    private static LevelTheme Look(string level, string name, int[] music, string[] adjectives, string[] nouns,
        (LevelStyle Style, double Weight)[] styles, params (SurfaceRole Role, int Id)[] textures)
    {
        var map = textures.ToDictionary(t => t.Role, t => new ThemeTexture(level, t.Id));
        foreach (var (role, from) in Fallbacks) if (!map.ContainsKey(role)) map[role] = map[from];
        // A look's own water where the level has still water; else the game's plainest.
        var (water, goo) = OwnLiquids.GetValueOrDefault(level);
        map.TryAdd(SurfaceRole.Water, water ?? Water);
        map[SurfaceRole.Lava] = Lava; map[SurfaceRole.Goo] = goo ?? Goo; map[SurfaceRole.Charge] = Chevrons;
        // Made trees take the game's leafiest pictures: Artisans' hedge for crowns (Misty Bog's dark leaves in bogs and
        // at dusk), Artisans' dark grass for pines' needles, Misty Bog's wood grain for trunks. Snowy looks keep their
        // own frost on crowns and needles.
        bool snowy = level is "icecavern" or "wizardpeak", dusk = level is "mistybog" or "darkhollow" or "hauntedtowers" or "darkpassage" or "treetops";
        map[SurfaceRole.Leaves] = snowy ? map[SurfaceRole.GroundAlt] : dusk ? MossyLeaves : HedgeLeaves;
        map[SurfaceRole.Needles] = snowy ? map[SurfaceRole.GroundAlt] : PineNeedles;
        map[SurfaceRole.Bark] = Bark;
        return new LevelTheme(level, name, map, PaintColours(map), level, music, adjectives, nouns) { Styles = styles.ToDictionary(x => x.Style, x => x.Weight), WallTextures = WallDress.Spyro1(level) };
    }

    /// <summary>For the tests: a look as it was before the looks had liquids of their own (Alpine Ridge's water and Dry Canyon's ooze
    /// everywhere, Misty Bog's swamp as that look's ground).</summary>
    internal static LevelTheme Before(LevelTheme theme)
    {
        if (!OwnLiquids.TryGetValue(theme.Key, out var own)) return theme;
        var map = new Dictionary<SurfaceRole, ThemeTexture>(theme.Textures);
        if (theme.Key == "mistybog")
        {
            foreach (var (role, id) in new[] { (SurfaceRole.Ground, 38), (SurfaceRole.GroundAlt, 27), (SurfaceRole.Cliff, 7), (SurfaceRole.CliffTop, 37), (SurfaceRole.CaveWall, 7) }) map[role] = new(theme.Key, id);
        }
        if (own.Water != null && map[SurfaceRole.Water] == own.Water) map[SurfaceRole.Water] = Water; // (Artisans' look names its lake itself)
        map[SurfaceRole.Goo] = Goo;
        if (map[SurfaceRole.Leaves] == MossyLeaves) map[SurfaceRole.Leaves] = new("mistybog", 38) { Tint = new ColorRgba(146, 156, 132) };
        return theme with { Textures = map, Colors = PaintColours(map) };
    }

    /// <summary>The colours a painted picture of each surface is made in: the texture's own colour under the level's paint
    /// (the game's plain water, lava, ooze and charge arrows in their own colours).</summary>
    internal static Dictionary<SurfaceRole, ThemeColors> PaintColours(IReadOnlyDictionary<SurfaceRole, ThemeTexture> map)
    {
        var colours = new Dictionary<SurfaceRole, ThemeColors>();
        foreach (var (role, t) in map)
        {
            var average = t.Average ?? new ColorRgba(128, 128, 128);
            var ramp = (t.Tint == null && t.Measured == null ? LevelDna.Measured(t.Level, t.Id) : t.Ramp) ?? [new(72, 72, 72), new(128, 128, 128), new(160, 160, 160)];
            ColorRgba Lit(ColorRgba paint) => new((byte)Math.Min(255, average.R * paint.R / 128), (byte)Math.Min(255, average.G * paint.G / 128), (byte)Math.Min(255, average.B * paint.B / 128));
            colours[role] = new(Lit(ramp[ramp.Count / 2]), Lit(ramp[ramp.Count / 5]), Lit(ramp[ramp.Count - 2]));
        }
        if (map[SurfaceRole.Water] == Water) colours[SurfaceRole.Water] = new(new(48, 112, 200), new(30, 70, 124), new(60, 140, 250));
        if (map[SurfaceRole.Lava] == Lava) colours[SurfaceRole.Lava] = new(new(232, 96, 24), new(144, 60, 15), new(255, 120, 30));
        if (map[SurfaceRole.Goo] == Goo) colours[SurfaceRole.Goo] = new(new(150, 48, 170), new(93, 30, 105), new(188, 60, 212));
        colours[SurfaceRole.Charge] = new(new(240, 200, 64), new(149, 124, 40), new(255, 250, 80));
        return colours;
    }

    /// <summary>The game's plain liquids, charge arrows and made trees' pictures (Spyro the Dragon's), for looks of other
    /// games that have none of their own.</summary>
    internal static ThemeTexture PlainWater => Water;
    internal static ThemeTexture PlainLava => Lava;
    internal static ThemeTexture PlainGoo => Goo;
    internal static ThemeTexture ChargeArrows => Chevrons;

    private static readonly string[] MeadowAdjectives = ["SUNNY", "GREEN", "BREEZY", "MEADOW", "CLOVER", "GOLDEN"], MeadowNouns = ["HILLS", "FIELDS", "GLEN", "DOWNS", "GARDENS", "VALE"];
    private static readonly string[] StoneAdjectives = ["STONY", "WINDY", "OLD", "MOSSY", "SHEPHERDS", "QUIET"], StoneNouns = ["HILL", "KEEP", "WELLS", "FOLD", "RIDGE", "HEIGHTS"];
    private static readonly string[] DuskAdjectives = ["MISTY", "DUSKY", "SILENT", "SHADOW", "STARRY", "MOONLIT"], DuskNouns = ["HOLLOW", "GROVE", "MOOR", "GLADE", "RUINS", "DELL"];
    private static readonly string[] DesertAdjectives = ["DUSTY", "SCORCHED", "SANDY", "RED", "DRY", "AMBER"], DesertNouns = ["MESA", "DUNES", "GULCH", "BLUFFS", "CANYON", "OASIS"];
    private static readonly string[] IceAdjectives = ["FROZEN", "ICY", "SNOWY", "FROSTY", "CHILLY", "WHITE"], IceNouns = ["PEAKS", "GLACIER", "DRIFTS", "SUMMIT", "FJORD", "PASS"];
    private static readonly string[] MagicAdjectives = ["CRYSTAL", "MYSTIC", "WIZARDS", "CHARMED", "ARCANE", "SPELL"], MagicNouns = ["PEAKS", "CRAGS", "SPIRES", "RIDGE", "CAVES", "PASS"];
    private static readonly string[] SwampAdjectives = ["MURKY", "FOGGY", "MOSSY", "SOGGY", "GLOOMY", "DAMP"], SwampNouns = ["BOG", "MARSH", "FEN", "MIRE", "BAYOU", "WETLANDS"];
    private static readonly string[] SkyAdjectives = ["LOFTY", "CLOUDY", "SKY", "AIRY", "HIGH", "DREAMY"], SkyNouns = ["SPIRES", "HEIGHTS", "ISLES", "REACH", "TOWERS", "HAVEN"];
    private static readonly string[] CastleAdjectives = ["ROYAL", "GRAND", "KINGS", "NOBLE", "SILVER", "HAUNTED"], CastleNouns = ["KEEP", "CITADEL", "BASTION", "RAMPARTS", "COURT", "TOWERS"];
    private static readonly string[] HarbourAdjectives = ["RUSTY", "IRON", "TWILIGHT", "SALTY", "GNORC", "SMOKY"], HarbourNouns = ["HARBOR", "DOCKS", "COVE", "WHARF", "QUAY", "YARD"];

    /// <summary>Which of these lists a level's name was made from (0 meadow, 1 stone, 2 dusk, 3 desert, 4 ice, 5 magic, 6 swamp, 7 sky, 8
    /// castle, 9 harbour), by its first word; one two lists share is told by its last; -1: none.</summary>
    internal static int NameKind(string name)
    {
        string[] words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return -1;
        string[][] first = [MeadowAdjectives, StoneAdjectives, DuskAdjectives, DesertAdjectives, IceAdjectives, MagicAdjectives, SwampAdjectives, SkyAdjectives, CastleAdjectives, HarbourAdjectives],
            last = [MeadowNouns, StoneNouns, DuskNouns, DesertNouns, IceNouns, MagicNouns, SwampNouns, SkyNouns, CastleNouns, HarbourNouns];
        var kinds = Enumerable.Range(0, first.Length).Where(k => first[k].Contains(words[0], StringComparer.OrdinalIgnoreCase)).ToList();
        return kinds.Count == 0 ? -1 : kinds.Where(k => last[k].Contains(words[^1], StringComparer.OrdinalIgnoreCase)).DefaultIfEmpty(kinds[0]).First();
    }

    public static LevelTheme Artisans { get; } = Look("artisans", "Artisans", [0, 2, 26], MeadowAdjectives, MeadowNouns,
        [(LevelStyle.Valley, 4), (LevelStyle.Castle, 2), (LevelStyle.Islands, 2), (LevelStyle.Canyon, 1), (LevelStyle.SkyIslands, 1), (LevelStyle.Caverns, 1)],
        (SurfaceRole.Ground, 39), (SurfaceRole.GroundAlt, 64), (SurfaceRole.Path, 44), (SurfaceRole.Cliff, 61), (SurfaceRole.CliffTop, 47),
        (SurfaceRole.Rock, 59), (SurfaceRole.Brick, 21), (SurfaceRole.Paving, 17), (SurfaceRole.Roof, 22), (SurfaceRole.Wood, 24), (SurfaceRole.Ceiling, 57),
        (SurfaceRole.Water, 27));

    public static LevelTheme StoneHill { get; } = Look("stonehill", "Stone Hill", [2, 0], StoneAdjectives, StoneNouns,
        [(LevelStyle.Valley, 4), (LevelStyle.Islands, 3), (LevelStyle.Castle, 2), (LevelStyle.Canyon, 1)],
        (SurfaceRole.Ground, 40), (SurfaceRole.GroundAlt, 40), (SurfaceRole.Path, 13), (SurfaceRole.Cliff, 11), (SurfaceRole.CliffTop, 12),
        (SurfaceRole.Rock, 19), (SurfaceRole.Brick, 21), (SurfaceRole.Paving, 18), (SurfaceRole.Roof, 20), (SurfaceRole.Wood, 29), (SurfaceRole.Sand, 30),
        (SurfaceRole.Water, 32));

    public static LevelTheme DarkHollow { get; } = Look("darkhollow", "Dark Hollow", [32], DuskAdjectives, DuskNouns,
        [(LevelStyle.Valley, 3), (LevelStyle.Castle, 3), (LevelStyle.Caverns, 1), (LevelStyle.SkyIslands, 1)],
        (SurfaceRole.Ground, 34), (SurfaceRole.GroundAlt, 9), (SurfaceRole.Path, 30), (SurfaceRole.Cliff, 24), (SurfaceRole.CliffTop, 8),
        (SurfaceRole.Rock, 25), (SurfaceRole.Brick, 22), (SurfaceRole.Paving, 1), (SurfaceRole.Roof, 28)) with
    {
        SkyTop = new(24, 28, 72), SkyHorizon = new(120, 96, 140), SkyBelow = new(28, 36, 56), SkySun = new(232, 236, 255), SkyClouds = new(72, 72, 110),
        CloudAmount = 0.3, Stars = true, SkyHills = new(24, 40, 48),
    };

    public static LevelTheme PeaceKeepers { get; } = Look("peacekeepers", "Peace Keepers", [17, 3], DesertAdjectives, DesertNouns,
        [(LevelStyle.Canyon, 4), (LevelStyle.Valley, 1), (LevelStyle.Caverns, 1), (LevelStyle.Islands, 1)],
        (SurfaceRole.Ground, 36), (SurfaceRole.GroundAlt, 15), (SurfaceRole.Path, 17), (SurfaceRole.Cliff, 35), (SurfaceRole.CliffTop, 20),
        (SurfaceRole.Rock, 30), (SurfaceRole.Brick, 27), (SurfaceRole.Paving, 18), (SurfaceRole.Wood, 12), (SurfaceRole.CaveWall, 33),
        (SurfaceRole.Ceiling, 7), (SurfaceRole.Underside, 34)) with
    {
        Liquid = SurfaceRole.Goo, SkyTop = new(96, 136, 216), SkyHorizon = new(240, 216, 176), SkyBelow = new(200, 150, 96), CloudAmount = 0.2, SkyHills = new(184, 112, 72),
    };

    public static LevelTheme DryCanyon { get; } = Look("drycanyon", "Dry Canyon", [3, 27], DesertAdjectives, DesertNouns,
        [(LevelStyle.Canyon, 5), (LevelStyle.Caverns, 2), (LevelStyle.Islands, 1)],
        (SurfaceRole.Ground, 45), (SurfaceRole.GroundAlt, 43), (SurfaceRole.Path, 28), (SurfaceRole.Cliff, 34), (SurfaceRole.CliffTop, 37),
        (SurfaceRole.Rock, 35), (SurfaceRole.Brick, 33), (SurfaceRole.Wood, 21), (SurfaceRole.CaveWall, 41), (SurfaceRole.Ceiling, 40),
        (SurfaceRole.Underside, 38), (SurfaceRole.Sand, 27)) with
    {
        Liquid = SurfaceRole.Goo, SkyTop = new(80, 120, 208), SkyHorizon = new(244, 200, 150), SkyBelow = new(190, 120, 80), CloudAmount = 0.2, SkyHills = new(170, 96, 60),
    };

    public static LevelTheme IceCavern { get; } = Look("icecavern", "Ice Cavern", [13], IceAdjectives, IceNouns,
        [(LevelStyle.Caverns, 4), (LevelStyle.Canyon, 3), (LevelStyle.Islands, 1), (LevelStyle.SkyIslands, 1)],
        (SurfaceRole.Ground, 34), (SurfaceRole.GroundAlt, 32), (SurfaceRole.Path, 30), (SurfaceRole.Cliff, 21), (SurfaceRole.CliffTop, 54),
        (SurfaceRole.Rock, 8), (SurfaceRole.Brick, 31), (SurfaceRole.CaveWall, 49), (SurfaceRole.Ceiling, 8), (SurfaceRole.Underside, 15)) with
    {
        SkyTop = new(96, 128, 196), SkyHorizon = new(212, 224, 240), SkyBelow = new(224, 232, 240), CloudAmount = 0.5, SkyHills = new(196, 208, 228),
    };

    public static LevelTheme MagicCrafters { get; } = Look("magiccrafters", "Magic Crafters", [31, 22], MagicAdjectives, MagicNouns,
        [(LevelStyle.Valley, 4), (LevelStyle.Canyon, 2), (LevelStyle.SkyIslands, 2), (LevelStyle.Caverns, 1)],
        (SurfaceRole.Ground, 17), (SurfaceRole.GroundAlt, 17), (SurfaceRole.Path, 37), (SurfaceRole.Cliff, 28), (SurfaceRole.CliffTop, 47),
        (SurfaceRole.Rock, 16), (SurfaceRole.CaveWall, 27), (SurfaceRole.Ceiling, 45), (SurfaceRole.Underside, 45)) with
    {
        Peaks = true, SkyTop = new(70, 90, 190), SkyHorizon = new(200, 180, 235), SkyBelow = new(150, 140, 200), SkyHills = new(170, 150, 210),
    };

    public static LevelTheme WizardPeak { get; } = Look("wizardpeak", "Wizard Peak", [9], MagicAdjectives, IceNouns,
        [(LevelStyle.Canyon, 3), (LevelStyle.Valley, 2), (LevelStyle.SkyIslands, 2)],
        (SurfaceRole.Ground, 31), (SurfaceRole.Path, 69), (SurfaceRole.Cliff, 60), (SurfaceRole.CliffTop, 68), (SurfaceRole.Rock, 38),
        (SurfaceRole.Brick, 61), (SurfaceRole.Underside, 26)) with
    {
        Peaks = true, SkyTop = new(50, 80, 180), SkyHorizon = new(190, 210, 245), SkyBelow = new(200, 210, 235), SkyHills = new(190, 200, 235),
    };

    public static LevelTheme MistyBog { get; } = Look("mistybog", "Misty Bog", [21, 15], SwampAdjectives, SwampNouns,
        [(LevelStyle.Islands, 3), (LevelStyle.Valley, 3), (LevelStyle.Canyon, 1)],
        (SurfaceRole.Ground, 27), (SurfaceRole.GroundAlt, 35), (SurfaceRole.Path, 52), (SurfaceRole.Cliff, 12), (SurfaceRole.CliffTop, 64),
        (SurfaceRole.Rock, 35), (SurfaceRole.Brick, 25), (SurfaceRole.Paving, 23), (SurfaceRole.Wood, 56), (SurfaceRole.Ceiling, 12),
        (SurfaceRole.Underside, 12), (SurfaceRole.Sand, 16)) with
    {
        Liquid = SurfaceRole.Goo, SkyTop = new(88, 104, 112), SkyHorizon = new(168, 180, 160), SkyBelow = new(72, 96, 64), SkyClouds = new(176, 184, 176),
        CloudAmount = 0.75, SkyHills = new(56, 80, 56),
    };

    public static LevelTheme TreeTops { get; } = Look("treetops", "Tree Tops", [29], SwampAdjectives, ["TREETOPS", "BOUGHS", "CANOPY", "PERCH", "NESTS", "HEIGHTS"],
        [(LevelStyle.SkyIslands, 5), (LevelStyle.Islands, 1), (LevelStyle.Valley, 1)],
        (SurfaceRole.Ground, 21), (SurfaceRole.GroundAlt, 19), (SurfaceRole.Path, 35), (SurfaceRole.Cliff, 80), (SurfaceRole.Rock, 54),
        (SurfaceRole.Brick, 12), (SurfaceRole.Wood, 68), (SurfaceRole.Underside, 60)) with
    {
        SkyTop = new(90, 110, 90), SkyHorizon = new(190, 200, 150), SkyBelow = new(60, 80, 50), CloudAmount = 0.5, SkyHills = new(50, 80, 50),
    };

    public static LevelTheme DreamWeavers { get; } = Look("dreamweavers", "Dream Weavers", [34], SkyAdjectives, SkyNouns,
        [(LevelStyle.SkyIslands, 5), (LevelStyle.Castle, 2)],
        (SurfaceRole.Ground, 43), (SurfaceRole.GroundAlt, 10), (SurfaceRole.Path, 35), (SurfaceRole.Cliff, 37), (SurfaceRole.CliffTop, 39),
        (SurfaceRole.Rock, 30), (SurfaceRole.Roof, 41), (SurfaceRole.Underside, 31)) with
    {
        SkyTop = new(40, 60, 150), SkyHorizon = new(190, 150, 220), SkyBelow = new(120, 100, 180), CloudAmount = 0.7, SkyHills = null,
    };

    public static LevelTheme LoftyCastle { get; } = Look("loftycastle", "Lofty Castle", [14, 34], SkyAdjectives, SkyNouns,
        [(LevelStyle.SkyIslands, 5), (LevelStyle.Castle, 2), (LevelStyle.Islands, 1)],
        (SurfaceRole.Ground, 65), (SurfaceRole.Path, 15), (SurfaceRole.Cliff, 25), (SurfaceRole.CliffTop, 19), (SurfaceRole.Rock, 57),
        (SurfaceRole.Paving, 30), (SurfaceRole.Roof, 23), (SurfaceRole.Wood, 24)) with
    {
        SkyTop = new(72, 136, 232), SkyHorizon = new(200, 224, 252), SkyBelow = new(232, 236, 248), CloudAmount = 0.7, SkyHills = null,
    };

    public static LevelTheme HauntedTowers { get; } = Look("hauntedtowers", "Haunted Towers", [4, 12], CastleAdjectives, CastleNouns,
        [(LevelStyle.Castle, 5), (LevelStyle.Valley, 1), (LevelStyle.SkyIslands, 1)],
        (SurfaceRole.Ground, 82), (SurfaceRole.GroundAlt, 80), (SurfaceRole.Path, 78), (SurfaceRole.Cliff, 69), (SurfaceRole.CliffTop, 73),
        (SurfaceRole.Rock, 0), (SurfaceRole.Brick, 16)) with
    {
        SkyTop = new(16, 20, 60), SkyHorizon = new(70, 80, 140), SkyBelow = new(20, 28, 56), SkySun = new(232, 236, 255), SkyClouds = new(64, 72, 110),
        CloudAmount = 0.35, Stars = true, SkyHills = new(24, 32, 56),
    };

    public static LevelTheme TwilightHarbor { get; } = Look("twilightharbor", "Twilight Harbor", [24, 5], HarbourAdjectives, HarbourNouns,
        [(LevelStyle.Islands, 4), (LevelStyle.Canyon, 2), (LevelStyle.Castle, 1)],
        (SurfaceRole.Ground, 47), (SurfaceRole.Path, 38), (SurfaceRole.Cliff, 29), (SurfaceRole.CliffTop, 49), (SurfaceRole.Rock, 0),
        (SurfaceRole.Brick, 14), (SurfaceRole.Wood, 15), (SurfaceRole.Underside, 10)) with
    {
        SkyTop = new(40, 40, 90), SkyHorizon = new(230, 130, 60), SkyBelow = new(70, 50, 60), SkySun = new(255, 190, 110), SkyClouds = new(120, 80, 90),
        CloudAmount = 0.5, SkyHills = new(60, 44, 56),
    };

    public static LevelTheme TownSquare { get; } = Look("townsquare", "Town Square", [26, 0], CastleAdjectives, ["SQUARE", "TOWN", "MARKET", "COURT", "ROOFTOPS", "PLAZA"],
        [(LevelStyle.Castle, 5), (LevelStyle.SkyIslands, 2), (LevelStyle.Valley, 1)],
        (SurfaceRole.Ground, 6), (SurfaceRole.GroundAlt, 5), (SurfaceRole.Path, 50), (SurfaceRole.Cliff, 16), (SurfaceRole.CliffTop, 32),
        (SurfaceRole.Rock, 36), (SurfaceRole.Brick, 15), (SurfaceRole.Paving, 28), (SurfaceRole.Roof, 3));

    public static LevelTheme CliffTown { get; } = Look("clifftown", "Cliff Town", [27, 3], DesertAdjectives, ["TOWN", "PUEBLO", "BLUFFS", "MESA", "TERRACES", "CLIFFS"],
        [(LevelStyle.Canyon, 4), (LevelStyle.Castle, 2), (LevelStyle.Islands, 1), (LevelStyle.Caverns, 1)],
        (SurfaceRole.Ground, 41), (SurfaceRole.GroundAlt, 1), (SurfaceRole.Path, 30), (SurfaceRole.Cliff, 29), (SurfaceRole.CliffTop, 35),
        (SurfaceRole.Rock, 27), (SurfaceRole.Brick, 26), (SurfaceRole.Paving, 14), (SurfaceRole.Wood, 15), (SurfaceRole.CaveWall, 36),
        (SurfaceRole.Underside, 37)) with
    {
        Liquid = SurfaceRole.Goo, SkyTop = new(90, 110, 200), SkyHorizon = new(250, 180, 110), SkyBelow = new(200, 120, 70), CloudAmount = 0.25, SkyHills = new(180, 100, 60),
    };

    public static LevelTheme HighCaves { get; } = Look("highcaves", "High Caves", [46, 31], MagicAdjectives, MagicNouns,
        [(LevelStyle.Caverns, 5), (LevelStyle.Valley, 2), (LevelStyle.Canyon, 2)],
        (SurfaceRole.Ground, 37), (SurfaceRole.GroundAlt, 69), (SurfaceRole.Path, 86), (SurfaceRole.Cliff, 85), (SurfaceRole.CliffTop, 16),
        (SurfaceRole.Rock, 28), (SurfaceRole.Brick, 64), (SurfaceRole.CaveWall, 84), (SurfaceRole.Ceiling, 23), (SurfaceRole.Underside, 24)) with
    {
        Peaks = true, SkyTop = new(70, 90, 190), SkyHorizon = new(200, 180, 235), SkyBelow = new(150, 140, 200), SkyHills = new(170, 150, 210),
    };

    public static LevelTheme DarkPassage { get; } = Look("darkpassage", "Dark Passage", [12, 34], DuskAdjectives, ["PASSAGE", "GROTTO", "CRYPT", "HOLLOW", "DEPTHS", "RUINS"],
        [(LevelStyle.Caverns, 3), (LevelStyle.Castle, 3), (LevelStyle.Valley, 2), (LevelStyle.SkyIslands, 1)],
        (SurfaceRole.Ground, 23), (SurfaceRole.GroundAlt, 31), (SurfaceRole.Path, 38), (SurfaceRole.Cliff, 21), (SurfaceRole.CliffTop, 13),
        (SurfaceRole.Rock, 29), (SurfaceRole.Brick, 18), (SurfaceRole.CaveWall, 12), (SurfaceRole.Ceiling, 29)) with
    {
        Peaks = true, SkyTop = new(8, 12, 40), SkyHorizon = new(48, 64, 112), SkyBelow = new(16, 24, 48), SkySun = new(232, 236, 255), SkyClouds = new(56, 64, 96),
        CloudAmount = 0.3, Stars = true, SkyHills = new(20, 28, 48),
    };

    public static IReadOnlyList<LevelTheme> All { get; } =
    [
        Artisans, StoneHill, DarkHollow, TownSquare, PeaceKeepers, DryCanyon, CliffTown, IceCavern, MagicCrafters, HighCaves, WizardPeak,
        MistyBog, TreeTops, DreamWeavers, DarkPassage, LoftyCastle, HauntedTowers, TwilightHarbor,
    ];

    /// <summary>The looks of the first generator, by the level that now stands for each.</summary>
    private static readonly Dictionary<string, string> Earlier = new(StringComparer.OrdinalIgnoreCase)
    {
        ["meadow"] = "artisans", ["highland"] = "stonehill", ["sky"] = "loftycastle", ["desert"] = "drycanyon", ["winter"] = "icecavern",
        ["swamp"] = "mistybog", ["volcano"] = "peacekeepers", ["castle"] = "hauntedtowers", ["night"] = "darkpassage",
    };

    /// <summary>The doorway shapes that suit a look (<see cref="Editing.DoorwayShapes"/>), the likeliest first: round
    /// stone arches in the Artisans' world, square and slanted gates among the Peace Keepers' rocks, pointed and tall
    /// arches for the Magic Crafters, six-sided and gabled gates for the Beast Makers, rings for the Dream Weavers,
    /// wide arches and heavy gates in Gnasty's world.</summary>
    public static IReadOnlyList<(Editing.DoorwayShape Shape, double Weight)> DoorwayShapes(string? key) => Find(key)?.Key switch
    {
        "peacekeepers" or "drycanyon" or "clifftown" or "icecavern" =>
            [(Editing.DoorwayShapes.SquareGate, 4), (Editing.DoorwayShapes.SlantedGate, 3), (Editing.DoorwayShapes.GableGate, 2), (Editing.DoorwayShapes.StoneArch, 1)],
        "magiccrafters" or "highcaves" or "wizardpeak" =>
            [(Editing.DoorwayShapes.PointedArch, 5), (Editing.DoorwayShapes.TallArch, 3), (Editing.DoorwayShapes.HexGate, 1)],
        "mistybog" or "treetops" =>
            [(Editing.DoorwayShapes.HexGate, 4), (Editing.DoorwayShapes.GableGate, 3), (Editing.DoorwayShapes.SlantedGate, 2), (Editing.DoorwayShapes.WideArch, 1)],
        "dreamweavers" or "darkpassage" or "loftycastle" or "hauntedtowers" =>
            [(Editing.DoorwayShapes.RoundRing, 5), (Editing.DoorwayShapes.PointedArch, 2), (Editing.DoorwayShapes.TallArch, 2), (Editing.DoorwayShapes.HexGate, 1)],
        "twilightharbor" =>
            [(Editing.DoorwayShapes.WideArch, 4), (Editing.DoorwayShapes.SquareGate, 3), (Editing.DoorwayShapes.SlantedGate, 2)],
        _ => [(Editing.DoorwayShapes.StoneArch, 5), (Editing.DoorwayShapes.WideArch, 2), (Editing.DoorwayShapes.TallArch, 2), (Editing.DoorwayShapes.SquareGate, 1)],
    };

    /// <summary>The first choice of <see cref="DoorwayShapes"/>.</summary>
    public static Editing.DoorwayShape DoorwayShape(string? key) => DoorwayShapes(key)[0].Shape;

    public static LevelTheme? Find(string? key) => key == null ? null
        : All.FirstOrDefault(t => string.Equals(t.Key, Earlier.GetValueOrDefault(key, key), StringComparison.OrdinalIgnoreCase));

    /// <summary>A theme for <paramref name="style"/>, by the themes' weights for it.</summary>
    public static LevelTheme For(LevelStyle style, LevelRandom random) =>
        random.Pick<LevelTheme>([.. All.Select(t => (t, t.Styles.TryGetValue(style, out double w) ? w : 0.15))]);
}
