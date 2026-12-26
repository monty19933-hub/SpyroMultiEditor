using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Generation;

/// <summary>Which games' looks a random level may take when its look is left to the seed
/// (<see cref="RandomLevelOptions.Looks"/>; null: Spyro the Dragon's, as before).</summary>
public enum LookGames
{
    SpyroTheDragon,
    Spyro2,
    /// <summary>Any look of either game.</summary>
    BothGames,
    /// <summary>A look of one game with a look of the other: the floors (ground, banks, paths, paving) of one, the rock
    /// (walls, rims, stepping stones, ceilings, castle walls, roofs) of the other.</summary>
    Mixed,
    /// <summary>Spyro: Year of the Dragon's looks (measured from the user's Year of the Dragon disc).</summary>
    YearOfTheDragon,
    /// <summary>Any look of all three games.</summary>
    AllGames,
    /// <summary>A look of one of the three games with a look of another: the floors of one, the rock of another.</summary>
    MixedAll,
}

/// <summary>Every look a random level can take: Spyro the Dragon's own (<see cref="LevelThemes.All"/>), Spyro 2's and
/// Year of the Dragon's, measured from the user's discs (<see cref="Spyro2Looks"/>, <see cref="YearOfTheDragonLooks"/>),
/// and mixes of two. A Spyro 2 look's keys are "spyro2:&lt;level&gt;" ("spyro2:glimmer"), a Year of the Dragon look's
/// "yotd:&lt;level&gt;" ("yotd:sunnyvilla"), a mix's "mix:&lt;floors&gt;+&lt;rock&gt;" ("mix:spyro2:glimmer+stonehill").
/// Built once per library; read-only. The whole-game generator chooses looks here (<see cref="Find"/>,
/// <see cref="Choose"/>), so a level of any game can be made in the look of a level of any game.</summary>
public sealed class RandomLevelLooks
{
    public const string Spyro2Prefix = "spyro2:", YotdPrefix = "yotd:", MixPrefix = "mix:";

    /// <summary>Spyro 2's looks (none without the user's Spyro 2 disc).</summary>
    public IReadOnlyList<LevelTheme> Spyro2 { get; }
    /// <summary>Year of the Dragon's looks (none without the user's Year of the Dragon disc).</summary>
    public IReadOnlyList<LevelTheme> Yotd { get; }
    /// <summary>Spyro the Dragon's looks, then Spyro 2's ("both games", as before Year of the Dragon came in).</summary>
    public IReadOnlyList<LevelTheme> All { get; }
    /// <summary>All three games' looks: Spyro the Dragon's, Spyro 2's, Year of the Dragon's.</summary>
    public IReadOnlyList<LevelTheme> AllThree { get; }

    public RandomLevelLooks(IReadOnlyList<LevelTheme> spyro2) : this(spyro2, []) { }

    public RandomLevelLooks(IReadOnlyList<LevelTheme> spyro2, IReadOnlyList<LevelTheme> yotd)
    {
        (spyro2, yotd) = WithLiquidStandIns(spyro2, yotd);
        Spyro2 = spyro2;
        Yotd = yotd;
        All = [.. LevelThemes.All, .. spyro2];
        AllThree = [.. All, .. yotd];
    }

    /// <summary>Spyro the Dragon's looks only.</summary>
    public static RandomLevelLooks Spyro1Only { get; } = new([]);

    /// <summary>The looks of a measured library (its pictures and skies in the library's folder).</summary>
    public static RandomLevelLooks From(Spyro2Looks? library) => From(library, null);

    /// <summary>The looks of the measured libraries of Spyro 2 and Year of the Dragon (either may be missing).</summary>
    public static RandomLevelLooks From(Spyro2Looks? library, YearOfTheDragonLooks? yotd)
    {
        if (library is not { Levels.Count: > 0 } && yotd is not { Levels.Count: > 0 }) return Spyro1Only;
        static byte[]? Read(string? path)
        {
            try { return path is { } p && File.Exists(p) ? File.ReadAllBytes(p) : null; }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
        }
        List<LevelTheme> themes = [], third = [];
        if (library != null)
            foreach (var level in library.Levels) themes.Add(Theme(level, id => library.PicturePath(level, id), Read(library.SkyPath(level))));
        if (yotd != null)
            foreach (var level in yotd.Levels)
            {
                try { third.Add(YotdTheme(level, id => yotd.PicturePath(level, id), Read(yotd.SkyPath(level)), yotd.NativeSkyPath(level) is { } n && File.Exists(n) ? n : null)); }
                catch (InvalidDataException) { }
            }
        return new(themes, third);
    }

    /// <summary>The looks with a liquid of each kind for those whose own is not one (<see cref="LevelTheme.LiquidStandIns"/>):
    /// of the three games' looks' own liquids of the kind, the one nearest in colour (as drawn) to the texture the look's
    /// level gave the job, from a look of the same kind (green, snowy, dark…) where there is one.</summary>
    private static (IReadOnlyList<LevelTheme>, IReadOnlyList<LevelTheme>) WithLiquidStandIns(IReadOnlyList<LevelTheme> spyro2, IReadOnlyList<LevelTheme> yotd)
    {
        var all = LevelThemes.All.Concat(spyro2).Concat(yotd).ToList();
        var pool = new List<(LevelTheme Look, SurfaceRole Kind, ThemeTexture Texture, ColorRgba Drawn)>();
        foreach (var look in all)
            foreach (var kind in new[] { SurfaceRole.Water, SurfaceRole.Lava, SurfaceRole.Goo })
                if (look.Textures.TryGetValue(kind, out var t) && TextureNature.IsLiquid(t, kind) && TextureNature.DrawnLiquid(t) is { } drawn
                    && !pool.Any(p => p.Kind == kind && TextureNature.KeyOf(p.Texture) == TextureNature.KeyOf(t)))
                    pool.Add((look, kind, t, drawn));
        LevelTheme Fix(LevelTheme look)
        {
            Dictionary<SurfaceRole, ThemeTexture>? standIns = null;
            foreach (var kind in new[] { SurfaceRole.Water, SurfaceRole.Lava, SurfaceRole.Goo })
            {
                if (!look.Textures.TryGetValue(kind, out var own) || own.Picture == null || TextureNature.IsLiquid(own, kind)) continue;
                var colour = TextureNature.DrawnLiquid(own) ?? new ColorRgba(128, 128, 128);
                var lookKind = SceneryPalette.LookOf(look.Spyro1Key);
                var options = pool.Where(p => p.Kind == kind && p.Look.Key != look.Key && SceneryPalette.LookOf(p.Look.Spyro1Key) == lookKind).ToList();
                if (options.Count == 0) options = [.. pool.Where(p => p.Kind == kind && p.Look.Key != look.Key)];
                if (options.Count == 0) continue;
                (standIns ??= [])[kind] = options.MinBy(p => TextureCoherence.DeltaE(p.Drawn, colour)).Texture;
            }
            return standIns == null ? look : look with { LiquidStandIns = standIns };
        }
        return ([.. spyro2.Select(Fix)], [.. yotd.Select(Fix)]);
    }

    public static string KeyFor(string spyro2Level) => Spyro2Prefix + Slug(spyro2Level);
    /// <summary>The key of a Year of the Dragon level's look ("yotd:sunnyvilla").</summary>
    public static string YotdKeyFor(string yotdLevel) => YotdPrefix + Slug(yotdLevel);
    private static string Slug(string name) => new([.. name.ToLowerInvariant().Where(char.IsAsciiLetterOrDigit)]);
    public static bool IsSpyro2Key(string? key) => key?.StartsWith(Spyro2Prefix, StringComparison.OrdinalIgnoreCase) == true;
    public static bool IsYotdKey(string? key) => key?.StartsWith(YotdPrefix, StringComparison.OrdinalIgnoreCase) == true;
    public static bool IsMixKey(string? key) => key?.StartsWith(MixPrefix, StringComparison.OrdinalIgnoreCase) == true;
    /// <summary>A key only these looks know (a Spyro 2 or Year of the Dragon look, or a mix).</summary>
    public static bool IsCrossKey(string? key) => IsSpyro2Key(key) || IsYotdKey(key) || IsMixKey(key);

    /// <summary>Whether a key or a choice of games may need Year of the Dragon's looks (a Year of the Dragon look, a mix
    /// with one, "all three games").</summary>
    public static bool NeedsYotd(string? key, LookGames? games) =>
        games is LookGames.YearOfTheDragon or LookGames.AllGames or LookGames.MixedAll || IsYotdKey(key) || IsMixKey(key) && key!.Contains(YotdPrefix, StringComparison.OrdinalIgnoreCase);

    /// <summary>What a random level says when its look was asked of a game whose looks are not here (null: they are):
    /// a key these looks do not know, or a choice of games none of whose looks were measured.</summary>
    public string? MissingNote(string? key, LookGames? games, LevelTheme? named)
    {
        const string Spyro2Words = "Spyro 2's looks are measured from your Spyro 2 disc: choose it on the Spyro 2 tab.";
        const string YotdWords = "Year of the Dragon's looks are measured from your Year of the Dragon disc: choose it (Create ▾ › New Level from Spyro: Year of the Dragon… › Choose Year of the Dragon disc…).";
        if (named == null && key != null && IsCrossKey(key))
            return (IsYotdKey(key) || IsMixKey(key) && key.Contains(YotdPrefix, StringComparison.OrdinalIgnoreCase) && Yotd.Count == 0 ? YotdWords : Spyro2Words) + " A look of Spyro the Dragon was used instead.";
        if (named != null) return null;
        return games switch
        {
            LookGames.Spyro2 or LookGames.Mixed when Spyro2.Count == 0 => Spyro2Words + " A look of Spyro the Dragon was used instead.",
            LookGames.YearOfTheDragon when Yotd.Count == 0 => YotdWords + " A look of Spyro the Dragon was used instead.",
            LookGames.AllGames or LookGames.MixedAll when Yotd.Count == 0 => YotdWords + " The other two games' looks were used.",
            _ => null,
        };
    }
    public static string MixKey(LevelTheme floors, LevelTheme rock) => $"{MixPrefix}{floors.Key}+{rock.Key}";

    /// <summary>The look of a key: Spyro the Dragon's, Spyro 2's or a mix of two (null: no such look here).</summary>
    public LevelTheme? Find(string? key)
    {
        if (key == null) return null;
        if (IsMixKey(key))
        {
            string parts = key[MixPrefix.Length..];
            // The rock's key follows the last '+' that leaves two known looks.
            for (int at = parts.IndexOf('+'); at > 0; at = parts.IndexOf('+', at + 1))
                if (Find(parts[..at]) is { } floors && !IsMixKey(floors.Key) && Find(parts[(at + 1)..]) is { } rock && !IsMixKey(rock.Key)) return Mix(floors, rock);
            return null;
        }
        if (IsSpyro2Key(key)) return Spyro2.FirstOrDefault(t => string.Equals(t.Key, key, StringComparison.OrdinalIgnoreCase));
        if (IsYotdKey(key)) return Yotd.FirstOrDefault(t => string.Equals(t.Key, key, StringComparison.OrdinalIgnoreCase));
        return LevelThemes.Find(key);
    }

    /// <summary>The looks a level may take when the seed chooses (no mixes).</summary>
    internal static IReadOnlyList<LevelTheme> Pool(RandomLevelLooks? looks, LookGames? games) => looks == null ? LevelThemes.All : games switch
    {
        LookGames.Spyro2 when looks.Spyro2.Count > 0 => looks.Spyro2, LookGames.YearOfTheDragon when looks.Yotd.Count > 0 => looks.Yotd,
        LookGames.BothGames or LookGames.Mixed => looks.All, LookGames.AllGames or LookGames.MixedAll => looks.AllThree, _ => LevelThemes.All,
    };

    /// <summary>A look for <paramref name="style"/> from <paramref name="games"/>, by the looks' weights for the style; a
    /// mix takes the second look from the other game, likeliest one of the same kind (green, snowy, dark…).</summary>
    /// <param name="kind">A Spyro 2 kind of level: the looks of the Spyro 2 levels it is measured from are the likeliest.</param>
    /// <param name="matching">Matching textures (<see cref="TextureMix.Matching"/>): a mix takes its rock only from a look
    /// whose rock matches the first look's own in colour (<see cref="RockMatches"/>), else no mix is made (the first look
    /// alone).</param>
    public LevelTheme Choose(LevelStyle style, LookGames games, LevelRandom rnd, LevelStyle? kind = null, bool matching = false)
    {
        IReadOnlyList<LevelTheme> pool = games switch
        {
            LookGames.Spyro2 when Spyro2.Count > 0 => Spyro2,
            LookGames.YearOfTheDragon when Yotd.Count > 0 => Yotd,
            LookGames.BothGames or LookGames.Mixed => All,
            LookGames.AllGames or LookGames.MixedAll => AllThree,
            _ => LevelThemes.All,
        };
        var measured = kind is { } k ? LevelKinds.Spyro2Levels(k) : [];
        var measuredYotd = kind is { } y ? LevelKinds.YotdLevels(y) : [];
        double Weight(LevelTheme t, LevelStyle s) => (t.Styles.TryGetValue(s, out double w) ? w : 0.15)
            * (t.Spyro2Level != null && measured.Contains(t.Spyro2Level) || t.YotdLevel != null && measuredYotd.Contains(t.YotdLevel) ? 8 : 1);
        // All three games: each game whose looks are here as likely as the others (its looks by their weights), so Year of
        // the Dragon's and Spyro 2's are not outnumbered by Spyro the Dragon's.
        if (games is LookGames.AllGames or LookGames.MixedAll)
        {
            IReadOnlyList<LevelTheme>[] lists = [.. new[] { LevelThemes.All, Spyro2, Yotd }.Where(l => l.Count > 0)];
            pool = rnd.Pick<IReadOnlyList<LevelTheme>>([.. lists.Select(l => (l, 1.0))]);
        }
        var first = rnd.Pick<LevelTheme>([.. pool.Select(t => (t, Weight(t, style)))]);
        if (games is not (LookGames.Mixed or LookGames.MixedAll)) return first;
        // "Mix both games": the other of Spyro the Dragon and Spyro 2; "mix all three": any of the other two games.
        IReadOnlyList<LevelTheme> other = games == LookGames.Mixed ? (first.Game == SceneryGame.Spyro2 ? LevelThemes.All : Spyro2)
            : [.. AllThree.Where(t => t.Game != first.Game)];
        if (other.Count == 0) return first;
        var lookKind = SceneryPalette.LookOf(first.Spyro1Key);
        if (matching)
        {
            // The rock of a look of the same kind (green, snowy, dark…) that matches either look's own, the floors either
            // way round (as the seed picks).
            var fits = other.Where(t => SceneryPalette.LookOf(t.Spyro1Key) == lookKind && RockMatches(first, t)).ToList();
            if (fits.Count == 0) return first;
            var pair = rnd.Pick<LevelTheme>([.. fits.Select(t => (t, Weight(t, style)))]);
            return rnd.Chance(0.5) ? Mix(first, pair) : Mix(pair, first);
        }
        var second = rnd.Pick<LevelTheme>([.. other.Select(t => (t, Weight(t, style) * (SceneryPalette.LookOf(t.Spyro1Key) == lookKind ? 4 : 1)))]);
        return rnd.Chance(0.5) ? Mix(first, second) : Mix(second, first);
    }

    /// <summary>A game's looks here (none without its disc).</summary>
    public IReadOnlyList<LevelTheme> OfGame(SceneryGame game) => game switch { SceneryGame.Spyro2 => Spyro2, SceneryGame.YearOfTheDragon => Yotd, _ => LevelThemes.All };

    /// <summary>How likely a look is for a kind of level when the seed picks one (as <see cref="Choose"/> weighs them): by the
    /// look's weight for the kind's look style, eight times as likely when its level is one the kind is measured from.</summary>
    public static double Weight(LevelTheme look, LevelStyle kind)
    {
        var style = LevelKinds.LookStyle(kind);
        return (look.Styles.TryGetValue(style, out double w) ? w : 0.15)
            * (look.Spyro2Level != null && LevelKinds.Spyro2Levels(kind).Contains(look.Spyro2Level) || look.YotdLevel != null && LevelKinds.YotdLevels(kind).Contains(look.YotdLevel) ? 8 : 1);
    }

    /// <summary>How far (ΔE) a mix's rock may be drawn from the rock it takes the place of.</summary>
    public const double RockMatch = 22;

    /// <summary>Whether two looks' rock goes with either's floors: their walls, rims, cliff tops and castle walls drawn
    /// (each texture's colour under the paint its level gives it) within <see cref="RockMatch"/> of each other on average.</summary>
    public static bool RockMatches(LevelTheme a, LevelTheme b)
    {
        double sum = 0; int n = 0;
        foreach (var role in new[] { SurfaceRole.Cliff, SurfaceRole.Rock, SurfaceRole.CliffTop, SurfaceRole.Brick })
            if (DrawnOf(a, role) is { } x && DrawnOf(b, role) is { } y) { sum += TextureCoherence.DeltaE(x, y); n++; }
        return n > 0 && sum / n <= RockMatch;
    }

    /// <summary>A look's texture for a surface as drawn (its colour under the middle of its level's paint for it).</summary>
    public static ColorRgba? DrawnOf(LevelTheme look, SurfaceRole role)
    {
        if (!look.Textures.TryGetValue(role, out var t) || t.Average is not { } average) return null;
        return TextureCoherence.Drawn(average, t.Ramp is { Count: > 0 } ramp ? ramp[ramp.Count / 2] : new ColorRgba(128, 128, 128));
    }

    /// <summary>The roles a mix takes from its rock look; the rest (floors, liquids, made trees) come from its floors look.</summary>
    public static readonly IReadOnlySet<SurfaceRole> RockRoles = new HashSet<SurfaceRole>
    {
        SurfaceRole.Cliff, SurfaceRole.CliffTop, SurfaceRole.Rock, SurfaceRole.CaveWall, SurfaceRole.Ceiling, SurfaceRole.Brick, SurfaceRole.Roof, SurfaceRole.Underside,
    };

    /// <summary>A look with the floors of <paramref name="floors"/> and the rock of <paramref name="rock"/>; its sky,
    /// liquids, music and name words are the floors look's.</summary>
    public static LevelTheme Mix(LevelTheme floors, LevelTheme rock)
    {
        var textures = new Dictionary<SurfaceRole, ThemeTexture>(floors.Textures);
        var colours = new Dictionary<SurfaceRole, ThemeColors>(floors.Colors);
        foreach (var role in RockRoles)
        {
            if (rock.Textures.TryGetValue(role, out var t)) textures[role] = t;
            if (rock.Colors.TryGetValue(role, out var c)) colours[role] = c;
        }
        string? partner = floors.Game == SceneryGame.SpyroTheDragon ? floors.Key : rock.Game == SceneryGame.SpyroTheDragon ? rock.Key : floors.Partner;
        // (A mix keeps the floors look's own sky: a Year of the Dragon look's for a Spyro 2 level too.)
        return floors with
        {
            Key = MixKey(floors, rock), Name = $"{floors.Name} and {rock.Name}", Title = $"{floors.Title} with {rock.Title}{(rock.Title.EndsWith('s') ? "'" : "'s")} rock",
            Textures = textures, Colors = colours, Partner = partner, WallTextures = rock.WallTextures,
        };
    }

    /// <summary>A measured Spyro 2 level as a look: its own textures for the jobs it has textures for (each with the
    /// Spyro the Dragon texture nearest in colour that does the same job, should a level not carry its picture), the usual
    /// stand-ins for the rest, its sky, liquid and colours; made trees, music, name words and the kind of trees and rocks
    /// it takes come from the Spyro the Dragon look nearest it (<see cref="LevelTheme.Partner"/>).</summary>
    public static LevelTheme Theme(Spyro2LookLevel level, Func<int, string?> picture, byte[]? sky) => Theme(level, picture, sky, KeyFor(level.Name));

    private static LevelTheme Theme(Spyro2LookLevel level, Func<int, string?> picture, byte[]? sky, string wallKey)
    {
        string key = KeyFor(level.Name);
        var kind = SceneryClassifier.LevelLook(SceneryGame.Spyro2, level.Name);
        var groundColour = level.Texture(level.Roles[SurfaceRole.Ground])!.Average;
        // The partner: the look of Spyro the Dragon nearest in its ground's colour among those of a kind the level is
        // (green, snowy, dark, desert, castle, seaside, magical: the scenery library's kinds of Spyro 2's levels).
        var candidates = LevelThemes.All.Where(t => kind != SceneryLook.None && kind.HasFlag(SceneryPalette.LookOf(t.Key))).ToList();
        if (candidates.Count == 0) candidates = [.. LevelThemes.All];
        var partner = candidates.MinBy(t => Distance(t.Textures[SurfaceRole.Ground].Average ?? new(128, 128, 128), groundColour))!;
        var map = new Dictionary<SurfaceRole, ThemeTexture>();
        ThemeTexture? Take(SurfaceRole role, int id) => level.Texture(id) is not { } measured || picture(id) is not { } file ? null : new ThemeTexture(key, id)
        {
            Picture = file, Entry = level.Entry, Measured = measured.Ramp, MeasuredShades = measured.Shades, MeasuredAverage = measured.Average,
            Instead = Nearest(role, measured.Average), Liquid = TextureNature.MeasuredLiquid(measured),
        };
        foreach (var (role, id) in level.Roles) if (Take(role, id) is { } t) map[role] = t;
        var walls = new Dictionary<SurfaceRole, ThemeTexture>();
        foreach (var (role, band) in WallDress.BandsOf(wallKey))
            if (Take(WallDress.IsBand(role) ? WallDress.BodyOf(role) : role, band.Id) is { } t && (!File.Exists(t.Picture) ? null : t) is { } drawn)
                walls[role] = drawn with { Turn = band.Turn, BandHeight = band.Height };
        if (!map.ContainsKey(SurfaceRole.Ground)) throw new InvalidDataException($"Spyro 2's {level.Name} has no picture for its ground.");
        // (A level with no rock or wall the roles allow: its ground stands for the rock until a look like it gives rock,
        // TextureRoles.Fix.)
        map.TryAdd(SurfaceRole.Cliff, map[SurfaceRole.Ground]);
        foreach (var (role, from) in LevelThemes.FallbackRoles) if (!map.ContainsKey(role)) map[role] = map[from];
        map.TryAdd(SurfaceRole.Water, LevelThemes.PlainWater);
        map.TryAdd(SurfaceRole.Lava, LevelThemes.PlainLava);
        map.TryAdd(SurfaceRole.Goo, LevelThemes.PlainGoo);
        map[SurfaceRole.Charge] = LevelThemes.ChargeArrows;
        foreach (var role in new[] { SurfaceRole.Leaves, SurfaceRole.Needles, SurfaceRole.Bark }) map[role] = partner.Textures[role];
        return new LevelTheme(key, level.Name, map, LevelThemes.PaintColours(map), key, partner.Music, partner.Adjectives, partner.Nouns)
        {
            Styles = partner.Styles, Liquid = level.Liquid, SunAzimuth = partner.SunAzimuth, SunElevation = partner.SunElevation, Ambient = partner.Ambient,
            Light = partner.Light, SkyTop = level.SkyTop, SkyHorizon = level.SkyHorizon, SkyBelow = level.SkyBelow, SkySun = partner.SkySun,
            SkyClouds = partner.SkyClouds, CloudAmount = partner.CloudAmount, Stars = partner.Stars, Peaks = partner.Peaks, SkyHills = partner.SkyHills,
            Game = SceneryGame.Spyro2, Title = $"Spyro 2's {level.Name}", Partner = partner.Key, Sky = sky, SkyBackground = level.SkyBackground, Spyro2Level = level.Name,
            WallTextures = walls,
        };
    }

    /// <summary>A measured Year of the Dragon level as a look, as <see cref="Theme"/> makes Spyro 2's: its own textures
    /// for the jobs it has textures for (each with the nearest Spyro the Dragon texture standing by), its sky, liquid and
    /// colours; made trees, music, name words and the kind of trees and rocks it takes from the Spyro the Dragon look
    /// nearest it. <paramref name="nativeSky"/>: its own sky as Year of the Dragon keeps it (Spyro 2's layout), for a
    /// Spyro 2 level.</summary>
    public static LevelTheme YotdTheme(Spyro2LookLevel level, Func<int, string?> picture, byte[]? sky, string? nativeSky = null)
    {
        string key = YotdKeyFor(level.Name);
        var made = Theme(level, picture, sky, key);
        var partner = LevelThemes.Find(made.Partner) ?? LevelThemes.All[0];
        // The partner by the scenery library's kinds of Year of the Dragon's levels (green, snowy, dark…), nearest in colour.
        var kind = SceneryClassifier.LevelLook(SceneryGame.YearOfTheDragon, level.Name);
        if (kind != SceneryLook.None)
        {
            var groundColour = level.Texture(level.Roles[SurfaceRole.Ground])!.Average;
            var candidates = LevelThemes.All.Where(t => kind.HasFlag(SceneryPalette.LookOf(t.Key))).ToList();
            if (candidates.Count > 0) partner = candidates.MinBy(t => Distance(t.Textures[SurfaceRole.Ground].Average ?? new(128, 128, 128), groundColour))!;
        }
        var map = made.Textures.ToDictionary(t => t.Key, t => t.Value.Picture != null ? t.Value with { Level = key } : t.Value);
        foreach (var role in new[] { SurfaceRole.Leaves, SurfaceRole.Needles, SurfaceRole.Bark }) map[role] = partner.Textures[role];
        return made with
        {
            Key = key, Textures = map, Colors = LevelThemes.PaintColours(map), SkyLevel = key, Music = partner.Music, Adjectives = partner.Adjectives, Nouns = partner.Nouns,
            Styles = partner.Styles, SunAzimuth = partner.SunAzimuth, SunElevation = partner.SunElevation, Ambient = partner.Ambient, Light = partner.Light,
            SkySun = partner.SkySun, SkyClouds = partner.SkyClouds, CloudAmount = partner.CloudAmount, Stars = partner.Stars, Peaks = partner.Peaks, SkyHills = partner.SkyHills,
            Game = SceneryGame.YearOfTheDragon, Title = $"Year of the Dragon's {level.Name}", Partner = partner.Key, Spyro2Level = null, YotdLevel = level.Name, NativeSky = nativeSky,
            WallTextures = made.WallTextures.ToDictionary(t => t.Key, t => t.Value with { Level = key }),
        };
    }

    /// <summary>The Spyro the Dragon texture nearest <paramref name="colour"/> among those the game's looks use for
    /// <paramref name="role"/>.</summary>
    /// <param name="natural">Only natural textures (<see cref="TextureNature"/>): for a natural landform's job.</param>
    public static ThemeTexture Nearest(SurfaceRole role, ColorRgba colour, bool natural = false)
    {
        var options = LevelThemes.All.Select(t => t.Textures.GetValueOrDefault(role)).OfType<ThemeTexture>().Where(t => t.Picture == null && t.Tint == null && !(natural && TextureNature.IsBuilt(t))).Distinct().ToList();
        if (options.Count == 0) options = [.. LevelThemes.All.Select(t => t.Textures[SurfaceRole.Ground])];
        return options.MinBy(t => Distance(t.Average ?? new(128, 128, 128), colour))!;
    }

    private static double Distance(ColorRgba a, ColorRgba b) =>
        Math.Sqrt(0.3 * (a.R - b.R) * (a.R - b.R) + 0.59 * (a.G - b.G) * (a.G - b.G) + 0.11 * (a.B - b.B) * (a.B - b.B));
}
