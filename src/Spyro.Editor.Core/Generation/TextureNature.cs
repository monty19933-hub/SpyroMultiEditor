using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Generation;

/// <summary>Which of the three games' look textures are built (masonry, bricks, tiles, paving, planks, metal plates,
/// carved or gilded ornament) rather than natural (rock, earth, grass, sand, snow, ice, a tree's wood). Reviewed by eye on
/// sheets of every look's textures by job (2026-11-24: Spyro the Dragon's 18 looks, Spyro 2's 22 and Year of the Dragon's
/// 28, the USA discs). A random level's natural landforms (its banks and cliffs, a hill's or a mound's sides and top, a
/// hollow's rim, islets, cave rock, the land under floating islands) take only natural textures: where the look gives a
/// job such a face does a built texture, the face takes the look's own natural texture for the job nearest it
/// (<see cref="NaturalFor"/>), else the natural one of the Spyro the Dragon look beside it, else Spyro the Dragon's natural
/// texture nearest in colour. Built walls (a castle's yards and steps, ramparts, houses) keep the look's stonework.</summary>
public static class TextureNature
{
    /// <summary>Tests and studies: the rules of 2026-11-24 off, as levels were made before them: a castle's hills walled and
    /// paved in its stonework, every face its look's texture for its job, and the games' buildings and trees weighed by the
    /// level's own game (<see cref="SceneryPalette"/>).</summary>
    [ThreadStatic] internal static bool RuleOff;

    /// <summary>The built textures, as "level:id": a Spyro the Dragon level's key, a Spyro 2 look's ("spyro2:glimmer") or a
    /// Year of the Dragon look's ("yotd:sunnyvilla"), and the texture's number in its level.</summary>
    private static readonly HashSet<string> Built = new(StringComparer.OrdinalIgnoreCase)
    {
        // Spyro the Dragon
        "artisans:17", "artisans:21", "artisans:22", "artisans:44",
        "stonehill:13", "stonehill:18", "stonehill:19", "stonehill:20", "stonehill:21",
        "darkhollow:1", "darkhollow:8", "darkhollow:22", "darkhollow:24", "darkhollow:25", "darkhollow:28", "darkhollow:30",
        "townsquare:3", "townsquare:15", "townsquare:28", "townsquare:32", "townsquare:36", "townsquare:50",
        "peacekeepers:18", "peacekeepers:27", "drycanyon:28", "drycanyon:33", "clifftown:14", "clifftown:26", "clifftown:30",
        "icecavern:30", "icecavern:31", "magiccrafters:37", "highcaves:16", "highcaves:64", "highcaves:86", "wizardpeak:69",
        "mistybog:23", "mistybog:25", "treetops:12", "dreamweavers:35", "dreamweavers:37", "dreamweavers:39", "dreamweavers:41",
        "darkpassage:18", "darkpassage:23", "darkpassage:31", "darkpassage:38",
        "loftycastle:15", "loftycastle:19", "loftycastle:23", "loftycastle:25", "loftycastle:30",
        "hauntedtowers:16", "hauntedtowers:69", "hauntedtowers:73", "hauntedtowers:78", "hauntedtowers:80", "hauntedtowers:82",
        "twilightharbor:14", "twilightharbor:38",
        // Spyro 2: Ripto's Rage!
        "spyro2:summerforest:18", "spyro2:summerforest:68", "spyro2:summerforest:69", "spyro2:idolsprings:70", "spyro2:idolsprings:74",
        "spyro2:colossus:16", "spyro2:colossus:71", "spyro2:hurricos:10", "spyro2:hurricos:21", "spyro2:hurricos:38",
        "spyro2:aquariatowers:25", "spyro2:aquariatowers:87", "spyro2:sunnybeach:24", "spyro2:sunnybeach:27",
        "spyro2:autumnplains:17", "spyro2:autumnplains:19", "spyro2:autumnplains:46", "spyro2:autumnplains:80",
        "spyro2:breezeharbor:44", "spyro2:breezeharbor:45", "spyro2:breezeharbor:50", "spyro2:breezeharbor:52", "spyro2:breezeharbor:60", "spyro2:breezeharbor:83",
        "spyro2:zephyr:37", "spyro2:scorch:21", "spyro2:scorch:37", "spyro2:scorch:38", "spyro2:shadyoasis:41", "spyro2:shadyoasis:58",
        "spyro2:fracturehills:64", "spyro2:wintertundra:47", "spyro2:wintertundra:80", "spyro2:mysticmarsh:37",
        "spyro2:cloudtemples:60", "spyro2:cloudtemples:61", "spyro2:cloudtemples:86", "spyro2:roboticafarms:32", "spyro2:roboticafarms:68",
        "spyro2:metropolis:53", "spyro2:dragonshores:27", "spyro2:dragonshores:46", "spyro2:dragonshores:53",
        // Spyro: Year of the Dragon
        "yotd:sunnyvilla:45", "yotd:sunnyvilla:66", "yotd:sunnyvilla:71", "yotd:sunnyvilla:74", "yotd:sunnyvilla:82",
        "yotd:cloudspires:10", "yotd:cloudspires:24", "yotd:cloudspires:51", "yotd:moltencrater:22", "yotd:seashellshore:42", "yotd:seashellshore:66",
        "yotd:middaygardenhome:52", "yotd:icypeak:61",
        "yotd:enchantedtowers:37", "yotd:enchantedtowers:40", "yotd:enchantedtowers:61", "yotd:enchantedtowers:63", "yotd:enchantedtowers:73", "yotd:enchantedtowers:75",
        "yotd:spookyswamp:51", "yotd:spidertown:1", "yotd:spidertown:4", "yotd:spidertown:5", "yotd:spidertown:6", "yotd:spidertown:14",
        "yotd:eveninglakehome:52", "yotd:eveninglakehome:60", "yotd:frozenaltars:37", "yotd:lostfleet:44",
        "yotd:fireworksfactory:39", "yotd:fireworksfactory:42", "yotd:fireworksfactory:72", "yotd:charmedridge:56", "yotd:charmedridge:57",
        "yotd:bentleysoutpost:13", "yotd:midnightmountainhome:55", "yotd:midnightmountainhome:68", "yotd:midnightmountainhome:71",
        "yotd:desertruins:57", "yotd:desertruins:58", "yotd:hauntedtomb:17", "yotd:hauntedtomb:22", "yotd:hauntedtomb:46", "yotd:hauntedtomb:47", "yotd:hauntedtomb:50",
        "yotd:dinomines:32", "yotd:dinomines:39", "yotd:agent9slab:10", "yotd:agent9slab:53", "yotd:superbonusround:55",
    };

    /// <summary>The key a texture is reviewed under ("artisans:61", "spyro2:glimmer:9", "yotd:sunnyvilla:82").</summary>
    public static string KeyOf(ThemeTexture t) => $"{t.Level}:{t.Id}";

    /// <summary>Whether a look's texture is built (stonework, tiles, planks, metal, ornament); painted and tinted ones (the
    /// liquids, charge arrows) are not. With the role rule (<see cref="TextureRoles"/>) every texture whose role is built is
    /// too (paths, walls, planks, roofs, trims, one-purpose pictures and their pieces).</summary>
    public static bool IsBuilt(ThemeTexture? t) => t != null && t.Tint == null && (Built.Contains(KeyOf(t)) || !TextureRoles.Off && TextureRoles.IsBuiltRole(TextureRoles.RoleOf(t)));
    /// <summary>Whether the texture reviewed under <paramref name="key"/> (<see cref="KeyOf"/>) is built.</summary>
    public static bool IsBuilt(string? key) => key != null && (Built.Contains(key) || !TextureRoles.Off && TextureRoles.IsBuiltRole(TextureRoles.RoleOf(key)));
    /// <summary>Whether the natural/built review of 2026-11-24 named the texture built.</summary>
    internal static bool IsReviewedBuilt(string key) => Built.Contains(key);

    /// <summary>The jobs natural landforms' faces do: walls and slopes (rock) and floors (ground).</summary>
    public static bool IsRockJob(SurfaceRole role) => role is SurfaceRole.Cliff or SurfaceRole.CliffTop or SurfaceRole.Rock or SurfaceRole.CaveWall or SurfaceRole.Ceiling or SurfaceRole.Underside or SurfaceRole.NaturalRock;
    public static bool IsGroundJob(SurfaceRole role) => role is SurfaceRole.Ground or SurfaceRole.GroundAlt or SurfaceRole.Sand or SurfaceRole.Dirt or SurfaceRole.NaturalGround;

    /// <summary>A job natural landforms do (rock or ground).</summary>
    public static bool IsNaturalJob(SurfaceRole role) => IsRockJob(role) || IsGroundJob(role);

    /// <summary>Whether folding a job into another (a level with too many textures) would put a natural texture's faces on a
    /// built one.</summary>
    public static bool FoldsToBuilt(LevelTheme theme, SurfaceRole from, SurfaceRole to) =>
        IsNaturalJob(from) && theme.Textures.TryGetValue(from, out var a) && !IsBuilt(a) && theme.Textures.TryGetValue(to, out var b) && IsBuilt(b);

    /// <summary>The look's own jobs a natural face of a job may take instead, nearest first (their textures are the level's
    /// own, so the level keeps its colours).</summary>
    private static IReadOnlyList<SurfaceRole> InsteadOf(SurfaceRole role) => role switch
    {
        SurfaceRole.Cliff => [SurfaceRole.Rock, SurfaceRole.CaveWall, SurfaceRole.CliffTop, SurfaceRole.Underside],
        SurfaceRole.CliffTop => [SurfaceRole.Cliff, SurfaceRole.Rock, SurfaceRole.CaveWall],
        SurfaceRole.Rock => [SurfaceRole.Cliff, SurfaceRole.CaveWall, SurfaceRole.Underside],
        SurfaceRole.CaveWall or SurfaceRole.Ceiling => [SurfaceRole.Cliff, SurfaceRole.Rock, SurfaceRole.Underside],
        SurfaceRole.Underside => [SurfaceRole.Cliff, SurfaceRole.Rock, SurfaceRole.CaveWall],
        SurfaceRole.Ground => [SurfaceRole.GroundAlt, SurfaceRole.Dirt, SurfaceRole.Sand],
        SurfaceRole.GroundAlt => [SurfaceRole.Ground, SurfaceRole.Dirt, SurfaceRole.Sand],
        SurfaceRole.Sand => [SurfaceRole.Dirt, SurfaceRole.Ground, SurfaceRole.GroundAlt],
        SurfaceRole.Dirt => [SurfaceRole.Sand, SurfaceRole.Ground, SurfaceRole.GroundAlt],
        _ => [],
    };

    /// <summary>The job a natural face of <paramref name="role"/> takes in <paramref name="theme"/>: its own when its texture
    /// is natural; else the look's own job for it whose texture is natural (<see cref="InsteadOf"/>); else
    /// <see cref="SurfaceRole.NaturalRock"/> or <see cref="SurfaceRole.NaturalGround"/>, whose textures
    /// <see cref="WithNatural"/> gives the look. Liquids, paths and built jobs keep their own.</summary>
    public static SurfaceRole NaturalFor(LevelTheme theme, SurfaceRole role)
    {
        if (!IsRockJob(role) && !IsGroundJob(role)) return role;
        // Unknown pictures may be fragments of a multi-tile building. Positive
        // identification matters most here, where one tile covers an entire bank.
        bool Fits(ThemeTexture t) => t.Tint == null && (TextureRoles.Off ? !IsBuilt(t) :
            TextureRoles.For(role, true).Contains(TextureRoles.RoleOf(t)));
        if (theme.Textures.TryGetValue(role, out var own) && Fits(own)) return role;
        foreach (var other in InsteadOf(role))
            if (theme.Textures.TryGetValue(other, out var t) && Fits(t)) return other;
        return IsRockJob(role) ? SurfaceRole.NaturalRock : SurfaceRole.NaturalGround;
    }

    /// <summary>The look with textures for <see cref="SurfaceRole.NaturalRock"/> and <see cref="SurfaceRole.NaturalGround"/>
    /// (for natural faces whose look has no natural texture of its own for the job): the Spyro the Dragon look beside it
    /// (its partner, or itself), its rock or ground when natural; else Spyro the Dragon's natural texture for the job nearest
    /// in colour to the look's own.</summary>
    public static LevelTheme WithNatural(LevelTheme theme)
    {
        if (theme.Textures.ContainsKey(SurfaceRole.NaturalRock) && theme.Textures.ContainsKey(SurfaceRole.NaturalGround)) return theme;
        var partner = LevelThemes.Find(theme.Spyro1Key) ?? LevelThemes.All[0];
        ThemeTexture Pick(SurfaceRole[] jobs, SurfaceRole like)
        {
            bool Safe(ThemeTexture t) => TextureRoles.Off ? !IsBuilt(t) : TextureRoles.For(like, true).Contains(TextureRoles.RoleOf(t));
            foreach (var job in jobs)
                if (partner.Textures.TryGetValue(job, out var t) && Safe(t) && t.Tint == null && t.Picture == null) return t;
            var colour = theme.Textures.TryGetValue(like, out var own) ? own.MeasuredAverage ?? own.Average : null;
            var options = LevelThemes.All.SelectMany(l => jobs.Select(j => l.Textures.GetValueOrDefault(j))).OfType<ThemeTexture>()
                .Where(t => Safe(t) && t.Tint == null && t.Picture == null && t.Average != null).Distinct().ToList();
            return colour is { } c ? options.MinBy(t => TextureCoherence.DeltaE(t.Average!.Value, c))! : options[0];
        }
        var textures = new Dictionary<SurfaceRole, ThemeTexture>(theme.Textures)
        {
            [SurfaceRole.NaturalRock] = Pick([SurfaceRole.Cliff, SurfaceRole.Rock, SurfaceRole.CaveWall], SurfaceRole.Cliff),
            [SurfaceRole.NaturalGround] = Pick([SurfaceRole.Ground, SurfaceRole.GroundAlt, SurfaceRole.Sand], SurfaceRole.Ground),
        };
        var colours = new Dictionary<SurfaceRole, ThemeColors>(theme.Colors);
        if (colours.TryGetValue(SurfaceRole.Cliff, out var rock)) colours[SurfaceRole.NaturalRock] = rock;
        if (colours.TryGetValue(SurfaceRole.Ground, out var ground)) colours[SurfaceRole.NaturalGround] = ground;
        foreach (var (role, c) in LevelThemes.PaintColours(textures)) colours.TryAdd(role, c);
        return theme with { Textures = textures, Colors = colours };
    }

    // ---- liquids (2026-11-24, the owner: "If its water, it should be only a water type, same with swamp, lava, etc. It
    // should never pull from other textures like buildings and solid ground.") ----

    /// <summary>Tests and studies: the liquid rule of 2026-11-24 off (as test build 21 made levels): a look's water, lava and
    /// ooze whatever its level's measure gave them (a wall's stone where a level's water lay under it), lava that a level
    /// could not carry the nearest ground in colour, a castle's ponds walled in its stonework, a hosted ground's liquids
    /// the level's own texture nearest in colour whatever it is. <see cref="RuleOff"/> switches it off too (the levels
    /// pinned before 2026-11-24).</summary>
    [ThreadStatic] internal static bool LiquidRuleOff;
    /// <summary>Whether the liquid rule is off (<see cref="LiquidRuleOff"/> or <see cref="RuleOff"/>).</summary>
    internal static bool LiquidOff => LiquidRuleOff || RuleOff;

    /// <summary>The jobs that are liquids: water, lava and ooze (Spyro 2's and Year of the Dragon's sinking ground: their
    /// swamps' mud, acid and goo).</summary>
    public static bool IsLiquidJob(SurfaceRole role) => role is SurfaceRole.Water or SurfaceRole.Lava or SurfaceRole.Goo;

    /// <summary>The liquid a surface kind is (water, swum water and deadly water: water; lava; ooze), or null.</summary>
    public static SurfaceRole? LiquidOf(Editing.AuthoredSurfaceKind? kind) => kind switch
    {
        { Type: 3 } => SurfaceRole.Water,
        { Type: 0, Param2: 0 } => SurfaceRole.Water,
        { Type: 0, Param2: 1 } => SurfaceRole.Lava,
        { Type: 0, Param2: 2 } => SurfaceRole.Goo,
        _ => null,
    };

    /// <summary>A share of a texture's area (floor, walls, ceilings and liquid ground together) on one liquid ground that
    /// makes it that liquid by measure (Spyro 2's and Year of the Dragon's looks: every liquid the review kept lies 76% or
    /// more on its ground; Fracture Hills' swirled rock 45%, Charmed Ridge's stone 1%).</summary>
    public const double LiquidShare = 0.6;

    /// <summary>The liquids, reviewed by eye on sheets of every look's water, lava and ooze with their levels' measures
    /// (2026-11-24; the USA discs), by key (<see cref="KeyOf"/>): Spyro the Dragon's (its water a grey or purple picture the
    /// levels paint blue), and the textures Spyro 2's and Year of the Dragon's own liquid ground lies under (their
    /// see-through water, their lava, their sinking acid, mud and goo).</summary>
    private static readonly Dictionary<string, SurfaceRole> Liquids = new(StringComparer.OrdinalIgnoreCase)
    {
        // Spyro the Dragon
        ["alpineridge:36"] = SurfaceRole.Water, ["artisans:27"] = SurfaceRole.Water, ["stonehill:32"] = SurfaceRole.Water,
        ["gnastygnorc:14"] = SurfaceRole.Lava, ["drycanyon:24"] = SurfaceRole.Goo, ["mistybog:38"] = SurfaceRole.Goo,
        ["clifftown:33"] = SurfaceRole.Goo, ["icecavern:13"] = SurfaceRole.Goo, ["beastmakers:41"] = SurfaceRole.Goo, ["terracevillage:53"] = SurfaceRole.Goo, ["metalhead:67"] = SurfaceRole.Goo, ["peacekeepers:26"] = SurfaceRole.Goo, ["peacekeepers:2"] = SurfaceRole.Water, ["darkhollow:16"] = SurfaceRole.Water,
        ["townsquare:0"] = SurfaceRole.Water, ["magiccrafters:52"] = SurfaceRole.Water, ["highcaves:67"] = SurfaceRole.Water, ["wizardpeak:67"] = SurfaceRole.Water,
        ["loftycastle:78"] = SurfaceRole.Water, ["darkpassage:30"] = SurfaceRole.Water, ["dreamweavers:13"] = SurfaceRole.Water, ["hauntedtowers:79"] = SurfaceRole.Water,
        ["gnorccove:10"] = SurfaceRole.Water,
        // Spyro 2: Ripto's Rage!
        ["spyro2:summerforest:87"] = SurfaceRole.Water, ["spyro2:idolsprings:45"] = SurfaceRole.Water, ["spyro2:aquariatowers:58"] = SurfaceRole.Water,
        ["spyro2:sunnybeach:2"] = SurfaceRole.Water, ["spyro2:autumnplains:86"] = SurfaceRole.Water, ["spyro2:wintertundra:2"] = SurfaceRole.Water,
        ["spyro2:mysticmarsh:46"] = SurfaceRole.Water, ["spyro2:dragonshores:0"] = SurfaceRole.Water,
        ["spyro2:skelosbadlands:43"] = SurfaceRole.Lava, ["spyro2:breezeharbor:43"] = SurfaceRole.Lava, ["spyro2:magmacone:64"] = SurfaceRole.Lava,
        ["spyro2:crystalglacier:49"] = SurfaceRole.Goo, ["spyro2:shadyoasis:30"] = SurfaceRole.Goo, ["spyro2:mysticmarsh:1"] = SurfaceRole.Goo,
        // Spyro: Year of the Dragon
        ["yotd:sunrisespringhome:32"] = SurfaceRole.Water, ["yotd:sunnyvilla:97"] = SurfaceRole.Water, ["yotd:seashellshore:0"] = SurfaceRole.Water,
        ["yotd:sheilasalp:1"] = SurfaceRole.Water, ["yotd:middaygardenhome:77"] = SurfaceRole.Water, ["yotd:spookyswamp:39"] = SurfaceRole.Water,
        ["yotd:bambooterrace:77"] = SurfaceRole.Water, ["yotd:eveninglakehome:0"] = SurfaceRole.Water, ["yotd:lostfleet:73"] = SurfaceRole.Water,
        ["yotd:crystalislands:0"] = SurfaceRole.Water, ["yotd:hauntedtomb:80"] = SurfaceRole.Water, ["yotd:dinomines:5"] = SurfaceRole.Water,
        ["yotd:agent9slab:0"] = SurfaceRole.Water,
        ["yotd:moltencrater:68"] = SurfaceRole.Lava, ["yotd:sgtbyrdsbase:24"] = SurfaceRole.Lava, ["yotd:fireworksfactory:75"] = SurfaceRole.Lava,
        ["yotd:desertruins:8"] = SurfaceRole.Lava, ["yotd:superbonusround:31"] = SurfaceRole.Lava,
        ["yotd:enchantedtowers:1"] = SurfaceRole.Goo, ["yotd:charmedridge:50"] = SurfaceRole.Goo, ["yotd:midnightmountainhome:27"] = SurfaceRole.Goo,
        ["yotd:agent9slab:3"] = SurfaceRole.Goo,
    };

    /// <summary>Textures their level's measure puts on its liquid ground that are not liquids by eye: Charmed Ridge's stone
    /// wall (its water's only texture, 1% of it), Scorch's speckled ground over its sinking sand, Fracture Hills' swirled
    /// rock (its walls' and overhangs' as much as its lava's).</summary>
    private static readonly HashSet<string> NotLiquid = new(StringComparer.OrdinalIgnoreCase)
    {
        "yotd:charmedridge:54", "spyro2:scorch:6", "spyro2:fracturehills:51",
    };

    /// <summary>The liquid a measured texture of Spyro 2's or Year of the Dragon's is by its level's own ground: the liquid
    /// ground (water, burning, sinking) that holds <see cref="LiquidShare"/> or more of all it covers; else null.</summary>
    public static SurfaceRole? MeasuredLiquid(double floor, double wall, double ceiling, double water, double hot, double sink)
    {
        double total = floor + wall + ceiling + water + hot + sink;
        if (total <= 0) return null;
        var (role, area) = water >= hot && water >= sink ? (SurfaceRole.Water, water) : hot >= sink ? (SurfaceRole.Lava, hot) : (SurfaceRole.Goo, sink);
        return area > 0 && area >= LiquidShare * total ? role : null;
    }
    public static SurfaceRole? MeasuredLiquid(Spyro2LookTexture t) => MeasuredLiquid(t.Floor, t.Wall, t.Ceiling, t.Water, t.Hot, t.Sink);

    /// <summary>The liquid a look's texture is (water, lava or ooze), or null: reviewed (<see cref="Liquids"/>,
    /// <see cref="NotLiquid"/>), else as its level measured it (<see cref="ThemeTexture.Liquid"/>).</summary>
    public static SurfaceRole? LiquidOf(ThemeTexture? t)
    {
        if (t == null) return null;
        string key = KeyOf(t);
        if (NotLiquid.Contains(key)) return null;
        return Liquids.TryGetValue(key, out var kind) ? kind : t.Liquid;
    }
    /// <summary>The liquid the texture reviewed under <paramref name="key"/> is (null: not one, or not reviewed).</summary>
    public static SurfaceRole? LiquidOf(string? key) => key != null && !NotLiquid.Contains(key) && Liquids.TryGetValue(key, out var kind) ? kind : null;

    /// <summary>Whether a look's texture is the liquid <paramref name="kind"/>.</summary>
    public static bool IsLiquid(ThemeTexture? t, SurfaceRole kind) => LiquidOf(t) == kind;

    /// <summary>The game's plain liquid of a kind (Spyro the Dragon's water, lava and ooze).</summary>
    public static ThemeTexture PlainLiquid(SurfaceRole kind) => kind switch
    {
        SurfaceRole.Lava => LevelThemes.PlainLava, SurfaceRole.Goo => LevelThemes.PlainGoo, _ => LevelThemes.PlainWater,
    };

    /// <summary>The look with a liquid of its own kind for each of its water, lava and ooze: its own where that is one; else
    /// the liquid <see cref="LevelTheme.LiquidStandIns"/> gives it (the nearest in colour of the kind from a look of the
    /// three games like it); else the game's plain one. Never a ground's, a wall's or a building's texture.</summary>
    public static LevelTheme WithLiquids(LevelTheme theme)
    {
        Dictionary<SurfaceRole, ThemeTexture>? textures = null;
        foreach (var role in new[] { SurfaceRole.Water, SurfaceRole.Lava, SurfaceRole.Goo })
        {
            if (theme.Textures.TryGetValue(role, out var own) && IsLiquid(own, role)) continue;
            var instead = theme.LiquidStandIns?.GetValueOrDefault(role) is { } s && IsLiquid(s, role) ? s : PlainLiquid(role);
            (textures ??= new(theme.Textures))[role] = instead;
        }
        if (textures == null) return theme;
        var colours = new Dictionary<SurfaceRole, ThemeColors>(theme.Colors);
        var painted = LevelThemes.PaintColours(textures);
        foreach (var role in new[] { SurfaceRole.Water, SurfaceRole.Lava, SurfaceRole.Goo })
            if (!ReferenceEquals(textures[role], theme.Textures.GetValueOrDefault(role))) colours[role] = painted[role];
        return theme with { Textures = textures, Colors = colours };
    }

    /// <summary>A liquid's colour as drawn: its picture's average under the middle of its level's paint for it.</summary>
    public static ColorRgba? DrawnLiquid(ThemeTexture t) => t.Average is { } a
        ? TextureCoherence.Drawn(a, t.Tint ?? (t.Ramp is { Count: > 0 } ramp ? ramp[ramp.Count / 2] : new ColorRgba(128, 128, 128))) : null;

    /// <summary>The Spyro the Dragon liquid of <paramref name="kind"/> that stands in for a look's liquid a level cannot
    /// carry: the Spyro the Dragon look beside it's own (<paramref name="partner"/>) when it is near in colour, else the
    /// game's liquid of the kind nearest in colour as drawn. Never another job's texture (lava's stand-in was the nearest
    /// ground before: Spyro the Dragon's lava is tinted, and tinted textures were left out).</summary>
    public static ThemeTexture SpyroLiquid(SurfaceRole kind, ColorRgba? colour, LevelTheme? partner)
    {
        var options = LevelThemes.All.Select(l => l.Textures.GetValueOrDefault(kind)).OfType<ThemeTexture>().Append(PlainLiquid(kind))
            .Where(t => t.Picture == null && IsLiquid(t, kind)).Distinct().ToList();
        if (colour is not { } c) return partner?.Textures.GetValueOrDefault(kind) is { } p && options.Contains(p) ? p : PlainLiquid(kind);
        if (partner?.Textures.GetValueOrDefault(kind) is { } own && options.Contains(own) && DrawnLiquid(own) is { } d && TextureCoherence.DeltaE(d, c) <= 30) return own;
        return options.Where(t => DrawnLiquid(t) != null).MinBy(t => TextureCoherence.DeltaE(DrawnLiquid(t)!.Value, c)) ?? PlainLiquid(kind);
    }
}
