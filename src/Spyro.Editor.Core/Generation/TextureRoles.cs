using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Generation;

/// <summary>What a terrain texture is for in its own level (<see cref="TextureRoles"/>).</summary>
public enum TextureRole
{
    /// <summary>Not known (a level the table does not hold, a painted picture): any job may take it, as before.</summary>
    Unknown,
    /// <summary>Natural ground: grass, earth, sand, snow.</summary>
    Ground,
    /// <summary>A path or paving: flagstones, tiles, cobbles, a trodden way.</summary>
    Path,
    /// <summary>Natural rock and cliffs.</summary>
    Rock,
    /// <summary>A built wall: bricks, stone blocks, masonry, metal plating.</summary>
    Wall,
    /// <summary>Wood planks.</summary>
    Wood,
    /// <summary>A roof's tiles or shingles.</summary>
    Roof,
    /// <summary>A natural edge: grass hanging over rock, a cliff's lip.</summary>
    Edge,
    /// <summary>A trim: a border, rim, moulding, band, roof edge, row of rivets.</summary>
    Trim,
    /// <summary>A one-purpose picture: a door, window, sign, emblem, face, eye, lamp, banner, carved panel.</summary>
    Feature,
    /// <summary>A piece of a larger picture: it only makes sense beside its neighbours.</summary>
    Piece,
    Liquid,
    /// <summary>See-through glass and glows, black and empty pictures.</summary>
    Other,
}

/// <summary>Textures do only the jobs they are for (2026-11-29, the owner: "a texture that only has one purpose to it, like
/// the dragon eye or a side of a building, being used to create mountainsides, or terrain, which makes it look really
/// weird"). Every terrain texture of the three games' levels has a role (<see cref="TextureRole"/>) measured from how its
/// own level uses it (how many faces, whether it lies beside itself and tiles, which way its faces look, whether Spyro
/// touches it, which textures it always stands beside) and from its picture (big shapes, bands, contrast), then reviewed
/// by eye (<see cref="TextureRoleTable"/>; outputs/TextureRoles-20261129). A random level's ground takes only natural
/// ground, its hills, banks and cliffs only natural rock (or ground), its paths paths, its walls walls, its roofs roofs and
/// its bridges planks (<see cref="For"/>); trims, one-purpose pictures and pieces of larger pictures are never fill. A look
/// whose texture for a job is not for it takes the look's own texture that is, else one of a look like it (same game
/// first, same kind, nearest in colour), else Spyro the Dragon's nearest in colour (<see cref="Fix"/>); never another
/// role's.</summary>
public static class TextureRoles
{
    /// <summary>Tests and studies: the rule off (levels as they were made before 2026-11-29). <see cref="TextureNature.RuleOff"/>
    /// switches it off too (the levels pinned before 2026-11-24).</summary>
    [ThreadStatic] internal static bool RuleOff;
    /// <summary>Whether the rule is off (<see cref="RuleOff"/> or <see cref="TextureNature.RuleOff"/>).</summary>
    internal static bool Off => RuleOff || TextureNature.RuleOff;

    /// <summary>The role of texture <paramref name="id"/> of the level whose look key is <paramref name="level"/>
    /// ("artisans", "spyro2:glimmer", "yotd:sunnyvilla"). A texture the natural/built review calls built
    /// (<see cref="TextureNature"/>) is a path where its level has it as ground, a wall where as rock.</summary>
    public static TextureRole RoleOf(string? level, int id)
    {
        if (level == null || id < 0 || !TextureRoleTable.Levels.TryGetValue(level, out var letters) || id >= letters.Length) return TextureRole.Unknown;
        var role = Of(letters[id]);
        if (TextureNature.IsReviewedBuilt($"{level}:{id}")) role = role switch { TextureRole.Ground => TextureRole.Path, TextureRole.Rock or TextureRole.Edge => TextureRole.Wall, _ => role };
        return role;
    }

    /// <summary>The role of a look's texture (tinted ones, the game's plain liquids, charge arrows and leaves, are not
    /// terrain fill: unknown).</summary>
    public static TextureRole RoleOf(ThemeTexture? t) => t == null || t.Tint != null ? TextureRole.Unknown : RoleOf(t.Level, t.Id);

    /// <summary>The role of the texture reviewed under <paramref name="key"/> ("artisans:61", "yotd:sunnyvilla:82").</summary>
    public static TextureRole RoleOf(string? key)
    {
        int at = key?.LastIndexOf(':') ?? -1;
        return at > 0 && int.TryParse(key![(at + 1)..], out int id) ? RoleOf(key[..at], id) : TextureRole.Unknown;
    }

    private static TextureRole Of(char c) => c switch
    {
        'G' => TextureRole.Ground, 'P' => TextureRole.Path, 'R' => TextureRole.Rock, 'W' => TextureRole.Wall, 'D' => TextureRole.Wood, 'F' => TextureRole.Roof,
        'N' => TextureRole.Edge, 'T' => TextureRole.Trim, 'E' => TextureRole.Feature, 'X' => TextureRole.Piece, 'L' => TextureRole.Liquid, 'O' => TextureRole.Other,
        _ => TextureRole.Unknown,
    };

    /// <summary>A role that is never fill: trims, one-purpose pictures, pieces of larger pictures, glass and glows.</summary>
    public static bool IsOnePurpose(TextureRole role) => role is TextureRole.Trim or TextureRole.Feature or TextureRole.Piece or TextureRole.Other;

    /// <summary>A role that is built (paths and paving, walls, planks, roofs, and the one-purpose pictures of buildings).</summary>
    public static bool IsBuiltRole(TextureRole role) => role is TextureRole.Path or TextureRole.Wall or TextureRole.Wood or TextureRole.Roof
        or TextureRole.Trim or TextureRole.Feature or TextureRole.Piece;

    /// <summary>The terrain jobs whose textures this rule checks (not liquids, charge arrows or made trees).</summary>
    public static bool IsTerrainJob(SurfaceRole job) => job is not (SurfaceRole.Water or SurfaceRole.Lava or SurfaceRole.Goo or SurfaceRole.Charge
        or SurfaceRole.Leaves or SurfaceRole.Needles or SurfaceRole.Bark);

    /// <summary>The roles a job's faces may be drawn with, best first: <paramref name="natural"/> a natural landform's
    /// (banks, cliffs, hills, mounds, hollows, islets), else a built or plain face's (a castle's walls, a room's floor).</summary>
    public static IReadOnlyList<TextureRole> For(SurfaceRole job, bool natural) => job switch
    {
        SurfaceRole.Ground or SurfaceRole.GroundAlt or SurfaceRole.Sand or SurfaceRole.Dirt or SurfaceRole.NaturalGround =>
            natural ? [TextureRole.Ground] : [TextureRole.Ground, TextureRole.Path],
        SurfaceRole.Path or SurfaceRole.Paving => [TextureRole.Path, TextureRole.Ground],
        SurfaceRole.CliffTop => natural ? [TextureRole.Rock, TextureRole.Edge, TextureRole.Ground] : [TextureRole.Rock, TextureRole.Wall, TextureRole.Edge, TextureRole.Ground],
        SurfaceRole.Cliff or SurfaceRole.Rock or SurfaceRole.CaveWall or SurfaceRole.Ceiling or SurfaceRole.Underside or SurfaceRole.NaturalRock =>
            natural ? [TextureRole.Rock, TextureRole.Ground] : [TextureRole.Rock, TextureRole.Wall, TextureRole.Ground],
        SurfaceRole.Brick => [TextureRole.Wall, TextureRole.Rock],
        SurfaceRole.Roof => [TextureRole.Roof, TextureRole.Wall],
        SurfaceRole.Wood => [TextureRole.Wood, TextureRole.Path, TextureRole.Wall],
        // (A wall's bands: the look's own level runs these along its walls, each chosen by eye, WallDressTable.)
        _ when WallDress.IsBand(job) => [TextureRole.Trim, TextureRole.Edge, TextureRole.Feature, TextureRole.Piece, TextureRole.Rock, TextureRole.Wall, TextureRole.Ground, TextureRole.Path, TextureRole.Wood, TextureRole.Roof],
        _ => [],
    };

    /// <summary>On another game's level that has no texture of those roles of its own (Year of the Dragon cannot take in
    /// pictures): what the level's own ground and walls give a job instead, its paving for ground, its walls for rock (as
    /// that level draws its own cliffs), never a trim, a one-purpose picture or a piece of one.</summary>
    public static IReadOnlyList<TextureRole> HostedLast(SurfaceRole job) => job switch
    {
        SurfaceRole.Ground or SurfaceRole.GroundAlt or SurfaceRole.Sand or SurfaceRole.Dirt or SurfaceRole.NaturalGround => [TextureRole.Path, TextureRole.Rock],
        SurfaceRole.Path or SurfaceRole.Paving => [TextureRole.Rock, TextureRole.Wall],
        SurfaceRole.Cliff or SurfaceRole.CliffTop or SurfaceRole.Rock or SurfaceRole.CaveWall or SurfaceRole.Ceiling or SurfaceRole.Underside or SurfaceRole.NaturalRock => [TextureRole.Wall, TextureRole.Path],
        SurfaceRole.Brick => [TextureRole.Ground, TextureRole.Path],
        SurfaceRole.Roof => [TextureRole.Rock, TextureRole.Wood],
        SurfaceRole.Wood => [TextureRole.Rock, TextureRole.Ground],
        _ => [],
    };

    /// <summary>Whether a texture of <paramref name="role"/> may draw <paramref name="job"/>'s faces (an unknown one may, as
    /// before; jobs the rule does not check take anything).</summary>
    public static bool Fits(SurfaceRole job, bool natural, TextureRole role) =>
        role == TextureRole.Unknown || !IsTerrainJob(job) || For(job, natural).Contains(role);

    /// <summary>Whether a look's texture may draw <paramref name="job"/>'s faces.</summary>
    public static bool Fits(SurfaceRole job, bool natural, ThemeTexture? t) => Fits(job, natural, RoleOf(t)) || job is SurfaceRole.Path or SurfaceRole.Paving && IsWalkedStone(t);

    /// <summary>Stone a level both builds its cliffs of and lays its ways with: Twilight Harbor's cracked slabs are 30 % of its
    /// own floors (measured, 2026-12-21).</summary>
    public static bool IsWalkedStone(ThemeTexture? t) => t is { Tint: null } && IsWalkedStone(TextureNature.KeyOf(t));

    /// <summary>The same by a texture's key.</summary>
    public static bool IsWalkedStone(string? key) => string.Equals(key, "twilightharbor:29", StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether folding job <paramref name="from"/> into <paramref name="to"/> (a level with too many textures) would
    /// draw <paramref name="from"/>'s faces with a texture not for them.</summary>
    public static bool FoldMisfits(LevelTheme theme, SurfaceRole from, SurfaceRole to) =>
        IsTerrainJob(from) && theme.Textures.TryGetValue(to, out var t) && !Fits(from, natural: false, t);

    /// <summary>The look with a texture for each terrain job that is for it: where the look's own texture for a job is
    /// not (a trim, a one-purpose picture, a piece of one, a roof on the ground…), the look's own texture of another job
    /// that is; else one of a look like it that is (<paramref name="looks"/>: the same game's first, a look of the same
    /// kind, nearest in colour); else Spyro the Dragon's nearest in colour. <paramref name="changed"/> names the jobs
    /// given another texture.</summary>
    public static LevelTheme Fix(LevelTheme theme, RandomLevelLooks? looks, out IReadOnlyList<SurfaceRole> changed)
    {
        Dictionary<SurfaceRole, ThemeTexture>? textures = null;
        List<SurfaceRole> jobs = [];
        foreach (var (job, t) in theme.Textures.OrderBy(kv => kv.Key))
        {
            if (!IsTerrainJob(job) || Fits(job, natural: false, t)) continue;
            var colour = t.MeasuredAverage ?? t.Average ?? new ColorRgba(128, 128, 128);
            var instead = Instead(theme, job, colour, looks);
            if (instead == null) continue;
            (textures ??= new(theme.Textures))[job] = instead;
            jobs.Add(job);
        }
        changed = jobs;
        if (textures == null) return theme;
        var colours = new Dictionary<SurfaceRole, ThemeColors>(theme.Colors);
        var painted = LevelThemes.PaintColours(textures);
        foreach (var job in jobs) colours[job] = painted[job];
        return theme with { Textures = textures, Colors = colours };
    }

    /// <summary>A texture for <paramref name="job"/> near <paramref name="colour"/> that is for it (<see cref="Fix"/>'s order);
    /// null: none anywhere (never).</summary>
    internal static ThemeTexture? Instead(LevelTheme theme, SurfaceRole job, ColorRgba colour, RandomLevelLooks? looks)
    {
        var wanted = For(job, natural: false);
        var kind = SceneryPalette.LookOf(theme.Spyro1Key);
        IEnumerable<LevelTheme> all = looks?.AllThree ?? LevelThemes.All;
        // The look's own, then looks of its game and kind, then of its kind, then Spyro the Dragon's.
        var tiers = new List<IEnumerable<ThemeTexture>>
        {
            theme.Textures.Values,
            all.Where(l => l.Key != theme.Key && l.Game == theme.Game && SceneryPalette.LookOf(l.Spyro1Key) == kind).SelectMany(l => l.Textures.Values),
            all.Where(l => l.Key != theme.Key && SceneryPalette.LookOf(l.Spyro1Key) == kind).SelectMany(l => l.Textures.Values),
            LevelThemes.All.SelectMany(l => l.Textures.Values),
        };
        foreach (var role in wanted)
            foreach (var tier in tiers)
            {
                var best = tier.Where(t => t.Tint == null && RoleOf(t) == role && (t.Average ?? t.MeasuredAverage) != null)
                    .DistinctBy(TextureNature.KeyOf).OrderBy(TextureNature.KeyOf, StringComparer.Ordinal)
                    .MinBy(t => TextureCoherence.DeltaE((t.MeasuredAverage ?? t.Average)!.Value, colour));
                if (best != null) return best;
            }
        return null;
    }

    /// <summary>Spyro the Dragon's texture for <paramref name="job"/> nearest <paramref name="colour"/> that is for it (a
    /// look's picture a level cannot carry stands in so).</summary>
    public static ThemeTexture? NearestFitting(SurfaceRole job, ColorRgba colour, bool natural)
    {
        foreach (var role in For(job, natural))
        {
            var best = LevelThemes.All.SelectMany(l => l.Textures.Values).Where(t => t.Tint == null && t.Picture == null && RoleOf(t) == role && t.Average != null)
                .DistinctBy(TextureNature.KeyOf).OrderBy(TextureNature.KeyOf, StringComparer.Ordinal).MinBy(t => TextureCoherence.DeltaE(t.Average!.Value, colour));
            if (best != null) return best;
        }
        return null;
    }
}
