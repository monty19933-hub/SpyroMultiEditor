using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.Generation;

/// <summary>A picture the generator made for a role (64 x 64), to be written to <see cref="Path"/> before the level is
/// saved; the level's materials name that path.</summary>
public sealed record RandomLevelPicture(SurfaceRole Role, string Path, Rgba32[] Pixels);

/// <summary>Texture slots of the original game that can carry a picture (<see cref="Crash.CrashLevelPictures.Carriers"/>,
/// smallest first) and the project folder the pictures go in.</summary>
public sealed record PictureCarriers(IReadOnlyList<(int Wad, int Id)> Slots, string Folder);

public sealed record RandomLevelReport
{
    public long Seed { get; init; }
    public LevelStyle Style { get; init; }
    public string Theme { get; init; } = "";
    /// <summary>The game the look comes from (a mix: the game of its floors).</summary>
    public SceneryGame LookGame { get; init; } = SceneryGame.SpyroTheDragon;
    /// <summary>The Spyro the Dragon level whose objects suit the level (the look's own, or the look of Spyro the Dragon
    /// a Spyro 2 look goes with): Random objects starts on it.</summary>
    public string ObjectsLevel { get; init; } = "";
    /// <summary>A Spyro 2 look's level (its name; null for Spyro the Dragon's looks).</summary>
    public string? Spyro2Level { get; init; }
    /// <summary>The look's textures that came as they are and those that took a Spyro the Dragon texture instead.</summary>
    public int LookPictures { get; init; }
    public int LookStandIns { get; init; }
    public LevelSize Size { get; init; }
    public LevelDifficulty Difficulty { get; init; } = LevelDifficulty.Medium;
    /// <summary>How the level is laid out (<see cref="RandomLevelOptions.Layout"/>): journey, loop, hub, arena, climb,
    /// gorge or web (trail: the plain layout a level falls back on).</summary>
    public string Layout { get; init; } = "";
    public string Features { get; init; } = "";
    public int Areas { get; init; }
    /// <summary>How far apart in height the floors the level is played on lie (between the lowest and highest fiftieth).</summary>
    public int HeightSpan { get; init; }
    public int Faces { get; init; }
    public int Materials { get; init; }
    public IReadOnlyDictionary<string, int> Counts { get; init; } = new Dictionary<string, int>();
    public IReadOnlyList<LevelLink> Links { get; init; } = [];
    public int Attempts { get; init; }
    /// <summary>Sampled floors the level needs, and how many of them Spyro cannot reach from the start or cannot get back
    /// from.</summary>
    public int RequiredFloors { get; init; }
    public int Unreached { get; init; }
    public int NoWayBack { get; init; }
    public int Traps { get; init; }
    public int GlideOnlyAreas { get; init; }
    public int Plates { get; init; }
    public int GlideMoves { get; init; }
    public string? DrawPlan { get; init; }
    /// <summary>The games' own scenery standing in the level, by what it is and its game ("house (Spyro 2)": 3), what was
    /// made here instead (buildings where none of the games' own fitted, trees, rocks; without a library: everything) and
    /// why the buildings were made.</summary>
    public IReadOnlyDictionary<string, int> RealScenery { get; init; } = new Dictionary<string, int>();
    public IReadOnlyDictionary<string, int> MadeScenery { get; init; } = new Dictionary<string, int>();
    public IReadOnlyDictionary<string, int> MadeWhy { get; init; } = new Dictionary<string, int>();
    public IReadOnlyList<string> Notes { get; init; } = [];
    /// <summary>How well the level's textures go together (<see cref="TextureCoherence"/>), measured as the games' own
    /// levels are.</summary>
    public TextureCoherenceScore? Coherence { get; init; }
    /// <summary>How the level shows the way from room to room (trodden paths, paved roads, stepping stones, bridges or
    /// none), and in words what shows it where there are no paths.</summary>
    public RouteStyle RouteStyle { get; init; } = RouteStyle.Trodden;
    public string? Route { get; init; }
    /// <summary>The level in a few plain sentences, for the dialog.</summary>
    public string Summary { get; init; } = "";
}

/// <summary>A place the generator kept for a homeworld's doorway: the bottom middle of its opening on the floor, and
/// the way Spyro walks into it (0-255, 0 = +X, 64 = +Y). In front of it the floor is open for Spyro to come back out
/// onto. <paramref name="Plaza"/>: it stands in the room Spyro starts in.</summary>
public sealed record DoorwaySpot(Vector3f Position, int Heading, bool Plaza)
{
    /// <summary>The look the generator chose for the doorway that stands here, to suit the level: a shape of the look's
    /// kind (<see cref="LevelThemes.DoorwayShapes"/>), its size, the level's own stonework for its front and for its
    /// sides, and the colours the level paints those with (128 grey leaves the texture as it is). Null: the caller's choice.</summary>
    public string? Shape { get; init; }
    public float Scale { get; init; } = 1;
    public AuthoredMaterial? Face { get; init; }
    public AuthoredMaterial? Side { get; init; }
    public ColorRgba? FaceTint { get; init; }
    public ColorRgba? SideTint { get; init; }
    /// <summary>How far the room's floor is kept open and level in front of the doorway and behind it (Spyro comes back
    /// out of a doorway in front of it, or with some homeworlds' doorways a little way behind it).</summary>
    public float ClearFront { get; init; }
    public float ClearBehind { get; init; }
    /// <summary>The games' own arch that stands round the doorway in the level (<see cref="RealArches"/>), in words ("an
    /// arch of Winter Tundra (Spyro 2)"): the doorway's opening fits inside it and it has no made frame of its own. Null:
    /// the doorway's frame is made of its shape (<see cref="Shape"/>).</summary>
    public string? Arch { get; init; }
}

public sealed record RandomLevelResult(SceneDocument Scene, RandomLevelReport Report, IReadOnlyList<RandomLevelPicture> Pictures,
    IReadOnlyList<AuthoredMaterial> Materials)
{
    /// <summary>The same level under <paramref name="name"/> (a name typed in the Random Level window) wherever it is named:
    /// its scene and the summary that describes it (which starts with the name). A name the game's level window cannot show
    /// (<see cref="RandomLevelGenerator.IsLevelName"/>) leaves the level as it is.</summary>
    public RandomLevelResult Named(string? name)
    {
        if (name == null || !RandomLevelGenerator.IsLevelName(name)) return this;
        string upper = name.Trim().ToUpperInvariant(), old = Scene.Name;
        if (upper == old) return this;
        string summary = Report.Summary.StartsWith(old + ":", StringComparison.Ordinal) ? upper + Report.Summary[old.Length..] : Report.Summary;
        return this with { Scene = Scene with { Name = upper }, Report = Report with { Summary = summary } };
    }

    /// <summary>A homeworld's doorway places (<see cref="RandomLevelOptions.Doorways"/>), the plaza's first and then
    /// from the nearest room to the farthest; fewer than asked for when the level had no room for more.</summary>
    public IReadOnlyList<DoorwaySpot> Doorways { get; init; } = [];
    /// <summary>The texture for doorway frames: one the level already uses (its stonework, else its rock).</summary>
    public AuthoredMaterial? DoorwayMaterial { get; init; }
    /// <summary>A top-down picture of the level (one pixel per 30 units, north up): height-shaded floor colours.</summary>
    /// <summary>For the study tools: one entry per face of the scene, true for the floor the level is played on (rooms,
    /// paths, ledges; not banks, cliff tops, water, walls, roofs or things that stand on the land).</summary>
    internal IReadOnlyList<bool> PlayFloor { get; init; } = [];
    /// <summary>For the study tools: one entry per face of the level's own (as <see cref="PlayFloor"/>): its surface, whether
    /// it is a wall, and the kind of floor it belongs to (a zone's kind, or the enclosure, fill, sea or a lake's bed).</summary>
    internal IReadOnlyList<(SurfaceRole Role, bool Wall, string Zone, string? Group)> Faces { get; init; } = [];
    /// <summary>The level's layout by name (for reports and the study tools).</summary>
    internal int ReroutedTrails { get; init; }
    internal OpeningRoute.Result Opening { get; init; }
    internal string Shape { get; init; } = "";
    /// <summary>For the study tools: every face's texture as the level shows it (<see cref="TextureCoherence"/>).</summary>
    internal IReadOnlyList<TextureSwatch> Swatches { get; init; } = [];
    /// <summary>For the study tools: one entry per face of the scene (as <see cref="Faces"/>): the texture a face of the land
    /// shows as reviewed by <see cref="TextureNature"/> ("artisans:61", "yotd:sunnyvilla:82"; null for the games' pieces,
    /// the look level's own faces and painted pictures), and whether it is a natural landform's (<see cref="TerrainPiece.Natural"/>).</summary>
    internal IReadOnlyList<(string? Texture, bool Natural)> FaceTextures { get; init; } = [];
    /// <summary>For the study tools and the liquid checks: one entry per face of the scene (as <see cref="Faces"/>): the
    /// liquid it is (its surface water, lava or ooze, or its ground a liquid's) and the liquid its texture is
    /// (<see cref="TextureNature.LiquidOf(ThemeTexture?)"/>; null: not one); both null for a face that is no liquid.</summary>
    internal IReadOnlyList<(SurfaceRole? Wanted, SurfaceRole? Shown)> FaceLiquids { get; init; } = [];
    /// <summary>Each surface's job (its texture's: ground, rock, path, wall…; null: a piece of scenery's or of the look's
    /// level), the texture it shows (null: a painted picture) and whether it is a natural landform's, by surface, for the texture role measure (<see cref="TextureRoles"/>).</summary>
    internal IReadOnlyList<(SurfaceRole? Job, string? Texture, bool Natural)> FaceJobs { get; init; } = [];
    public required Rgba32[] Map { get; init; }
    public required int MapWidth { get; init; }
    public required int MapHeight { get; init; }
}

/// <summary>File ▾ › Random Level…: makes a level like the game's own from a seed and a few choices. Everything Spyro must
/// reach is built inside his measured moves and checked by <see cref="LevelReach"/>; the faces are ordinary built-level
/// faces, so the level is edited, painted and filled with objects like any level you build.</summary>
public static class RandomLevelGenerator
{
    /// <summary>The most doorways a homeworld can be made with: Spyro the Dragon's homeworlds keep at most
    /// <see cref="NativeHubPortals.MaxDoorways"/> (its callers ask no more), Year of the Dragon's Midnight Mountain has seven.</summary>
    public const int MaxDoorways = 8;

    public const int Origin = 2048;
    /// <summary>Mixed into the seed for swimming's own random numbers.</summary>
    private const long SwimSalt = 0x5357494D, KindSalt = 0x4B494E44, SuperchargeSalt = 0x53555052, RouteSalt = 0x524F555445;
    public static int CellsFor(LevelSize size) => size switch { LevelSize.Small => 32, LevelSize.Large => 52, _ => 42 };

    /// <summary>Roles folded into others, in order, when a level must use fewer textures (liquids never fold).</summary>
    public static readonly (SurfaceRole From, SurfaceRole To)[] Folds =
    [
        // Trees' own pictures go first when a level must use fewer textures.
        (SurfaceRole.Needles, SurfaceRole.Leaves), (SurfaceRole.Bark, SurfaceRole.Wood), (SurfaceRole.Leaves, SurfaceRole.GroundAlt),
        (SurfaceRole.GroundAlt, SurfaceRole.Ground), (SurfaceRole.Ceiling, SurfaceRole.CaveWall), (SurfaceRole.Underside, SurfaceRole.Cliff),
        (SurfaceRole.CaveWall, SurfaceRole.Cliff), (SurfaceRole.Paving, SurfaceRole.Path), (SurfaceRole.Sand, SurfaceRole.Dirt),
        (SurfaceRole.Rock, SurfaceRole.Cliff), (SurfaceRole.Roof, SurfaceRole.Brick), (SurfaceRole.Dirt, SurfaceRole.Path),
        (SurfaceRole.Charge, SurfaceRole.Path), (SurfaceRole.CliffTop, SurfaceRole.Cliff), (SurfaceRole.Brick, SurfaceRole.Cliff),
        // (A natural landform's own rock and ground, where its look's are built, last of all.)
        (SurfaceRole.NaturalGround, SurfaceRole.Ground), (SurfaceRole.NaturalRock, SurfaceRole.Rock),
    ];

    /// <summary>The kind and look of the level a seed and the choices make (without making it): for the share studies and
    /// the Random Game's deal.</summary>
    public static (LevelStyle Kind, LevelTheme Look) KindAndLook(RandomLevelOptions options, RandomLevelLooks? looks)
    {
        var (kind, theme, _) = Pick(options, looks, new LevelRandom(options.Seed));
        return (kind, theme);
    }

    /// <summary>The level's kind and look, from the level's own random numbers (the first it draws) and its choices.</summary>
    private static (LevelStyle Kind, LevelTheme Theme, string? Note) Pick(RandomLevelOptions options, RandomLevelLooks? looks, LevelRandom rnd)
    {
        // The kind of level: asked for, or the seed's among Spyro the Dragon's kinds (as before), Spyro 2's or both games'
        // (from a random of their own). A Spyro 2 kind is built like a Spyro the Dragon kind (its enclosure, floors and
        // buildings: LevelKinds.Base) with rules of its own measured from Spyro 2's levels.
        var kind = options.Style ?? (options.Kinds is LookGames.Spyro2 or LookGames.BothGames or LookGames.Mixed
            ? new LevelRandom(options.Seed ^ KindSalt).Pick<LevelStyle>([.. (options.Kinds == LookGames.Spyro2 ? LevelKinds.Spyro2 : [.. LevelKinds.Spyro1, .. LevelKinds.Spyro2]).Select(k => (k, 1.0))])
            // Year of the Dragon's kinds, or all three games': each game as likely as the others, then one of its kinds.
            : options.Kinds is LookGames.YearOfTheDragon or LookGames.AllGames or LookGames.MixedAll ? KindOf(LevelKinds.GamesOf(options.Kinds), new LevelRandom(options.Seed ^ KindSalt))
            : rnd.Pick<LevelStyle>([(LevelStyle.Valley, 3), (LevelStyle.Islands, 2), (LevelStyle.SkyIslands, 2),
                (LevelStyle.Caverns, 2), (LevelStyle.Canyon, 2), (LevelStyle.Castle, 1.5)]));
        string? lookNote = null;
        LevelTheme theme;
        // A level of Spyro the Dragon's looks is chosen exactly as before (the same seed and choices make the same level).
        if (options.Looks is null or LookGames.SpyroTheDragon && !RandomLevelLooks.IsCrossKey(options.Theme))
            theme = LevelThemes.Find(options.Theme) ?? LevelThemes.For(LevelKinds.LookStyle(kind), rnd);
        else
        {
            looks ??= RandomLevelLooks.Spyro1Only;
            var named = looks.Find(options.Theme);
            // (Spyro 2's or Year of the Dragon's looks asked for without their disc: said in plain words.)
            lookNote = looks.MissingNote(options.Theme, options.Looks, named);
            theme = named ?? looks.Choose(LevelKinds.LookStyle(kind), options.Looks ?? LookGames.BothGames, rnd, kind, options.TextureMix == TextureMix.Matching);
            // (Matching textures: a mix asked of the seed whose rock no look of the other games matches is the first look alone.)
            if (named == null && options.Looks is LookGames.Mixed or LookGames.MixedAll && !RandomLevelLooks.IsMixKey(theme.Key) && options.TextureMix == TextureMix.Matching)
                lookNote ??= $"No other game's look has rock that matches {theme.Title}{(theme.Title.EndsWith('s') ? "'" : "'s")} own, so it keeps its own rock (Textures: anything goes mixes any two).";
        }
        return (kind, theme, lookNote);
    }

    /// <summary>A kind of level from some games: the game first (each as likely as the others), then one of its kinds.</summary>
    internal static LevelStyle KindOf(IReadOnlyList<SceneryGame> games, LevelRandom rnd)
    {
        var game = rnd.Pick<SceneryGame>([.. games.Select(g => (g, 1.0))]);
        return rnd.Pick<LevelStyle>([.. LevelKinds.Of(game).Select(k => (k, 1.0))]);
    }

    /// <param name="source">The terrain of a look's level by level key, when it can be read (the editor's level cache):
    /// the level's own towers, trees and rocks are then stood in the new level. Null: none.</param>
    /// <param name="scenery">The games' own scenery (<see cref="SceneryLibrary"/>, made from the user's discs): the level's
    /// trees, rocks and crystals are then the games' own where they suit its look (<see cref="RandomLevelOptions.SceneryFrom"/>),
    /// made ones where those run out. Spyro 2's pieces in a Spyro the Dragon level need <paramref name="carriers"/> for their
    /// pictures. Null: made trees and rocks.</param>
    /// <param name="looks">Every look the level can take (<see cref="RandomLevelLooks"/>: Spyro the Dragon's and, made from
    /// the user's Spyro 2 disc, Spyro 2's and mixes of both): needed for a <see cref="RandomLevelOptions.Theme"/> of Spyro 2
    /// or a mix and for <see cref="RandomLevelOptions.Looks"/>. A Spyro 2 look's pictures ride in <paramref name="carriers"/>
    /// in a Spyro the Dragon level (those that find no slot take the Spyro the Dragon texture nearest them); on the Spyro 2
    /// tab they are the level's own or come in as new textures. Null: Spyro the Dragon's looks.</param>
    /// <summary>The textures a level may have as a rule (its terrain at most <see cref="TerrainTextures"/> of them; the
    /// games' trees, rocks and buildings the rest): the editor asks for fewer while they do not fit the level's texture
    /// memory, the buildings' pictures going first, then the trees' and rocks', then the terrain's.</summary>
    public const int TextureBudget = 40, TerrainTextures = 24;

    public static RandomLevelResult Generate(RandomLevelOptions options, LevelCatalog catalog, PictureCarriers? carriers = null,
        int textureBudget = TextureBudget, bool compile = true, CancellationToken token = default, Func<string, LevelPropSource?>? source = null, SceneryLibrary? scenery = null,
        RandomLevelLooks? looks = null)
    {
        var rnd = new LevelRandom(options.Seed);
        var (kind, theme, lookNote) = Pick(options, looks, rnd);
        var style = LevelKinds.Base(kind);
        // Matching textures: the look of another game makes its trees of its own textures (see MatchingTrees).
        if (options.TextureMix == TextureMix.Matching) theme = MatchingTrees(theme);
        // Liquids are liquids (TextureNature.WithLiquids): water, lava and ooze each a liquid of its own kind, never a
        // ground's, a wall's or a building's texture.
        if (!TextureNature.LiquidOff) theme = TextureNature.WithLiquids(theme);
        // Textures do only the jobs they are for (TextureRoles): where the look's texture for a job is a trim, a one-purpose
        // picture (a door, a window, an emblem, an eye), a piece of a larger picture or another job's (a roof on the
        // ground), the look's own texture for the job takes its place, else one of a look like it.
        IReadOnlyList<SurfaceRole> refitted = [];
        if (!TextureRoles.Off) theme = TextureRoles.Fix(theme, looks, out refitted);
        bool F(bool? choice, double chance) => choice ?? rnd.Chance(chance);
        // A Spyro 2 kind's own chances (its measured levels: a lagoon's or a coast's water is its lake or sea, a temple
        // town's terraces carry temples and walls, badlands are bare with lava between their mesas).
        double K(int feature, double before) => LevelKinds.HasOwnRules(kind) ? LevelKinds.Chance(kind, feature) : before;
        var features = new FeatureSet(
            Caves: style == LevelStyle.Caverns || F(options.Caves, K(0, style is LevelStyle.Valley or LevelStyle.Canyon ? 0.5 : 0.25)),
            ChargePaths: F(options.ChargePaths, 0.5), Glides: F(options.Glides, K(1, 0.75)), Hazards: F(options.Hazards, K(2, 0.8)),
            Bridges: style is LevelStyle.Islands or LevelStyle.SkyIslands ? options.Bridges ?? true : F(options.Bridges, K(3, 0.7)),
            Secrets: F(options.Secrets, 0.6),
            Rivers: style is not (LevelStyle.Islands or LevelStyle.SkyIslands) && F(options.Rivers, K(4, style == LevelStyle.Caverns ? 0.35 : 0.6)),
            Houses: F(options.Houses, K(5, style switch { LevelStyle.Castle => 0.85, LevelStyle.Valley => 0.6, LevelStyle.Canyon => 0.55, LevelStyle.Islands => 0.45, LevelStyle.SkyIslands => 0.3, _ => 0.1 })),
            Walls: F(options.Walls, K(6, style switch { LevelStyle.Castle => 0.95, LevelStyle.SkyIslands => 0.35, LevelStyle.Valley => 0.4, LevelStyle.Canyon => 0.25, LevelStyle.Islands => 0.2, _ => 0.0 })),
            // Swimming draws on its own random numbers: a level asked for without it is the level it always was. (A
            // lagoon's or a coast's water is swum in unless swimming is left out.)
            Swim: options.Swimming ?? new LevelRandom(options.Seed ^ SwimSalt).Chance(kind is LevelStyle.Lagoon or LevelStyle.Coast ? 1 : kind == LevelStyle.Swamp ? 0.8 : 0.6),
            // Supercharge tracks too (a homeworld has none): left to the seed, from a random of their own, by the kind's
            // share of the game's levels with supercharge ramps.
            SuperchargeTracks: options.Doorways > 0 ? 0 : options.SuperchargeTracks switch
            {
                true => options.Size == LevelSize.Large ? 2 : 1, false => 0,
                null => new LevelRandom(options.Seed ^ SuperchargeSalt).Chance(SpyroPlanner.SuperchargeChance(kind)) ? 1 : 0,
            });
        // How the level shows its way on: as its kind of level usually does (measured from the three games' levels), from a
        // random of its own; always trodden paths, as every level had before; or never.
        var route = RouteOf(options, kind);
        // (Ways over water on land: its rooms crossed by rivers with bridges, where the level has a liquid for them.)
        if (route == RouteStyle.Bridges && style is not (LevelStyle.Islands or LevelStyle.SkyIslands)) features = features with { Rivers = true };
        for (int shrink = 0; ; shrink++)
        {
            var notes = new List<string>();
            if (lookNote != null) notes.Add(lookNote);
            if (shrink > 0) notes.Add("Built smaller than usual so the game can hold and draw it.");
            try { return Build(options, catalog, carriers, textureBudget, compile, token, rnd.Fork("size" + shrink), style, theme, features, shrink, notes, source, scenery, kind, route); }
            catch (InvalidDataException e) when (compile && shrink < 3)
            {
                if (Environment.GetEnvironmentVariable("SPYRO_RANDOM_LEVEL_DEBUG") == "1") Console.Error.WriteLine($"shrink {shrink}: {e.Message}");
            }
        }
    }

    private static RandomLevelResult Build(RandomLevelOptions options, LevelCatalog catalog, PictureCarriers? carriers, int textureBudget, bool compile,
        CancellationToken token, LevelRandom rnd, LevelStyle style, LevelTheme theme, FeatureSet features, int shrink, List<string> notes,
        Func<string, LevelPropSource?>? source, SceneryLibrary? scenery = null, LevelStyle? kindAsked = null, RouteStyle route = RouteStyle.Trodden)
    {
        var kind = kindAsked ?? style;
        // The look's own things, when its level can be read and the level keeps the game's textures.
        List<LevelProp>? props = null;
        List<LevelCut>? cuts = null;
        bool gameTextures = options.Textures == LevelTextureMode.GameTextures && options.Pictures.Count == 0;
        if (source != null && gameTextures && textureBudget >= 20 && catalog.FindByKey(theme.Key) != null && source(theme.Key) is { } terrain)
        {
            props = LevelProps.Extract(terrain, id => LevelDna.Static(theme.Key, id));
            // A part of the look's own level, cut out whole, when asked for.
            // (Not said: every level tries for one, where a room is big enough for one of the look's parts, about half
            // of them; never a homeworld, whose rooms are for its doorways, nor islands in the water: the big island a
            // part needs leaves the others few and low, the level half as varied in height.)
            bool wanted = options.Cuts ?? Environment.GetEnvironmentVariable("SPYRO_RANDOM_CUTS") switch
            {
                "1" => true, "0" => false,
                _ => options.Doorways == 0 && style != LevelStyle.Islands,
            };
            if (wanted)
                cuts = LevelCuts.For(terrain, id => LevelDna.Static(theme.Key, id));
        }
        // A few layouts are tried; the first whose every floor is proved reachable both ways is taken (else the best).
        // (Each tried on the sheet as first planned, so a seed takes the plan and size it always did: TerrainMesher.AsPlanned.)
        // The games' own trees and rocks for the level's look (chosen from a random of their own, so a level made without a
        // library is the same as before); its buildings for each plan tried (what the plan builds decides which).
        bool gamePictures = options.Textures == LevelTextureMode.GameTextures || options.ForGame == SceneryGame.Spyro2;
        var basePalette = gamePictures ? SceneryPalette.Choose(scenery, theme.Spyro1Key, options, carriers is { Slots.Count: >= 40 }, textureBudget,
            new LevelRandom(options.Seed ^ 0x5CE7E2 ^ shrink), theme.Spyro2Level, kind, new LevelRandom(options.Seed ^ 0x484F555345 ^ shrink), theme) : null;
        (PlannedLevel Planned, TerrainMesher Mesher, (int Required, int Unreached, int NoWayBack, List<(double X, double Y)> Bad, int SwimRegions, int StrandedSwimRegions) Check, bool Arrival, SceneryPalette? Palette)? best = null;
        bool wantsSwim = options.Swimming == true && style != LevelStyle.SkyIslands;
        int SwimFaults(int regions, int stranded) => stranded + (wantsSwim && regions == 0 ? 1 : 0);
        (int Land, int Swim, int Draft)? bestScore = null;
        double bestArea = -1;
        int viable = 0;
        int attempts = 0, squeeze = 0;
        long planSeed = (long)rnd.Fork("plan0").Next64();
        // Side branches cost faces (a cliff's walls round each nook; far fewer between banks): a level with too many has
        // as many as its faces allow (what a branch costs measured on the plan without them); its rooms are made smaller
        // only when the rooms alone have too many, and then it has its branches back as far as they fit.
        int branchCap = -1, branchSteps = 0, reachSteps = 0, branchAttempts = 0;
        // (Since 2026-11-30, LevelFeel: a plan well under its faces is laid again with bigger rooms, up to GrowSteps times;
        // once it is grown it is never grown again, and a grown plan with too many faces comes back a step.)
        bool grown = false;
        int? branchBase = null;
        (int Faces, int Count)? withBranches = null;
        // Historical layouts shrink on a failed landing instead of trying a
        // different plan. Keep that behavior when replaying the older rules.
        bool retryLanding = LevelFeel.On;
        // Keep the normal budget for every usable map. If none of the first
        // eight plans has a safe landing and a way back, give the same recipe
        // four more tries before presenting a warning. Never drop the requested
        // features, change the seed or relax a route check to make it pass.
        for (int attempt = 0, plans = 0; attempt < 24 + branchAttempts && plans < 12; attempt++)
        {
            token.ThrowIfCancellationRequested();
            if (plans >= 8 || attempt >= 16 + branchAttempts)
            {
                if (!retryLanding || best == null) break;
                if (best.Value.Arrival && bestScore is { Land: 0, Swim: 0 }) break;
            }
            attempts++;
            PlannedLevel tried;
            SpyroPlanner.RealHouses = basePalette?.Houses;
            SpyroPlanner.Game = options.ForGame;
            try
            {
                tried = SpyroPlanner.Build(style, options.Size, features, theme, new LevelRandom(planSeed), shrink, options.Difficulty, Math.Clamp(options.Doorways, 0, MaxDoorways),
                    options.Layout, squeeze, options.Liquid, cuts, features.Swim ? options.Seed ^ SwimSalt ^ ((long)shrink << 40) : null, kind, branchCap, route);
            }
            finally { SpyroPlanner.RealHouses = null; SpyroPlanner.Game = SceneryGame.SpyroTheDragon; }
            // Into the built level's coordinates: whole units from 0, the lowest floor (and what hangs under floating
            // land) well above the bottom.
            // (By the level as laid before its side branches: a level with branches is that level with them added.)
            var (bx0, by0, bx1, by1) = tried.Plan.Bounds(baseOnly: true);
            double lowest = tried.Plan.Zones.Min(z => Math.Min(z.Z, z.Z1));
            double under = tried.Plan.Kind == EnclosureKind.Sky ? 320 + 0.55 * tried.Plan.Zones.Where(z => !z.IsPath).Max(z => z.Radius) : 0;
            Shift(tried, Math.Round(Origin - bx0), Math.Round(Origin - by0), Math.Round(BaseHeight + under - lowest));
            // The games' own buildings where the plan built houses: their blocks laid flat for them (before the ground is
            // meshed), each from a random of its own.
            var triedPalette = basePalette?.WithBuildings(tried, kind, textureBudget, new LevelRandom(planSeed ^ 0x4255494C44));
            SpyroPlanner.RealHousesPlanned = basePalette?.Houses.Count > 0;
            if (triedPalette != null) SpyroPlanner.StandRealBuildings(tried, triedPalette, new LevelRandom(planSeed ^ 0x484F555345));
            var mesh = new TerrainMesher(tried.Plan, tried.Spacing) { AsPlanned = true };
            mesh.Build(new LevelRandom(planSeed ^ 0x6D657368));
            // More faces than a level of this size may have (the game must hold and draw them): the same level
            // again with smaller rooms.
            int cutFaces = tried.Plan.Zones.Where(z => z.Cut != null && mesh.Sewn.Contains(z.Id)).Sum(z => z.Cut!.Cut.Faces.Count);
            if (Environment.GetEnvironmentVariable("SPYRO_RANDOM_LEVEL_DEBUG") == "faces") Console.Error.WriteLine($"plan {plans} squeeze {squeeze}: {mesh.Pieces.Count} + {cutFaces} faces of {FaceTarget(options.Size)}; {tried.Areas.Count} areas, {tried.Areas.Count(SpyroPlanner.IsBranch)} branches");
            int target = FaceTarget(options.Size), faces = mesh.Pieces.Count + cutFaces, branched = tried.Areas.Count(SpyroPlanner.IsBranch);
            bool over = faces > target;
            // (Not every level: some stay small, as some of the games' levels are, the seed's choice; and only between
            // banks, where the land between parts is seen over: a canyon's or a castle's walls stand as high round bigger rooms.)
            if (LevelFeel.On && !grown && !over && squeeze <= 0 && squeeze > -GrowSteps && branchBase == null && reachSteps == 0 && faces < GrowBelow * target
                && tried.Plan.Kind is EnclosureKind.Bank or EnclosureKind.Peaks && Math.Max(bx1 - bx0, by1 - by0) * SpyroPlanner.GrowRoom <= GrowExtent
                && new LevelRandom(planSeed ^ 0x47524F57).Chance(GrowShare))
            {
                squeeze--; branchCap = -1; branchSteps = 0; withBranches = null; branchAttempts++;
                continue;
            }
            if (squeeze < 0 && (over || faces >= GrowBelow * target)) grown = true;
            if (branchSteps < 6)
            {
                // Too many: the plan without its branches first.
                if (over && branched > 0 && branchBase == null) { withBranches = (faces, branched); branchCap = 0; branchSteps++; branchAttempts++; continue; }
                if (!over && branched == 0 && branchCap == 0 && branchBase == null && reachSteps == 0)
                {
                    // It fits without them: as many as fit (one fewer, to spare), by what they cost.
                    branchBase = faces;
                    double each = withBranches is { } w ? Math.Max(12.0, (w.Faces - faces) / (double)w.Count) : 40;
                    int fit = (int)Math.Floor((target - faces) / each) - 1;
                    if (fit > 0) { branchCap = fit; branchSteps++; branchAttempts++; continue; }
                }
                // Still too many: half as many.
                else if (over && branched > 0) { branchCap = branched / 2; branchSteps++; branchAttempts++; continue; }
            }
            if (over && squeeze < 5) { if (squeeze < 0) grown = true; squeeze++; branchCap = 0; branchBase = null; continue; }
            // Face budgeting is done on the draft. Paths, shoreline edges and the
            // landing pad can move vertices afterwards. Check the exact mesh we
            // will return, including any change made for a portal landing.
            var at = new Vector3f((float)Math.Round(tried.Start.X), (float)Math.Round(tried.Start.Y),
                (float)Math.Round(tried.Plan.Height(tried.StartZone, tried.Start.X, tried.Start.Y)) + 32);
            bool Arrival(TerrainMesher m) => !compile || NativeAuthoredSpawn.PortalArrivalCovered(at,
                m.Pieces.Where(p => p.Collides).Select(p => p.Corners)
                    .Concat(tried.Plan.Zones.Where(z => z.Cut != null && m.Sewn.Contains(z.Id))
                    .SelectMany(z => z.Cut!.Faces()).Where(p => p.Collides).Select(p => p.Corners)));
            TerrainMesher Finish(long seed)
            {
                var laid = new TerrainMesher(tried.Plan, tried.Spacing);
                laid.Build(new LevelRandom(seed));
                if (!Arrival(laid))
                {
                    laid = new TerrainMesher(tried.Plan, tried.Spacing) { Keep = tried.Start };
                    laid.Build(new LevelRandom(seed));
                }
                return laid;
            }
            // A route that works on both alignments is preferable to one
            // depending on a single fortunate vertex. Keep the draft check
            // for this distinction, but only report the final surface.
            var draft = mesh.Reach(tried.Start.X, tried.Start.Y, tried.Glides);
            int draftFaults = draft.Unreached + draft.NoWayBack + SwimFaults(draft.SwimRegions, draft.StrandedSwimRegions);
            bool arrival = Arrival(mesh);
            long warp = planSeed ^ 0x6D657368;
            var final = Finish(warp);
            var reach = final.Reach(tried.Start.X, tried.Start.Y, tried.Glides);
            // A narrow ledge can miss by one triangle. Try another alignment
            // of the same rooms before deleting a reward branch or replacing
            // the layout. Never spend this retry on a missing water feature.
            if (LevelFeel.On && (reach.Unreached + reach.NoWayBack > 0 || reach.StrandedSwimRegions > 0))
            {
                for (int retry = 1; retry <= 2; retry++)
                {
                    token.ThrowIfCancellationRequested();
                    var candidate = Finish(warp ^ (retry * 0x4C414E45L));
                    if (candidate.Pieces.Count > Math.Max(final.Pieces.Count, target) ||
                        !candidate.Sewn.SetEquals(final.Sewn) || !Arrival(candidate)) continue;
                    var test = candidate.Reach(tried.Start.X, tried.Start.Y, tried.Glides);
                    if (test.Required == 0 || test.Unreached + test.NoWayBack > reach.Unreached + reach.NoWayBack ||
                        SwimFaults(test.SwimRegions, test.StrandedSwimRegions) > SwimFaults(reach.SwimRegions, reach.StrandedSwimRegions) ||
                        test.Unreached + test.NoWayBack + test.StrandedSwimRegions >= reach.Unreached + reach.NoWayBack + reach.StrandedSwimRegions)
                        continue;
                    final = candidate;
                    reach = test;
                    if (reach.Unreached + reach.NoWayBack + reach.StrandedSwimRegions == 0) break;
                }
            }
            if (Environment.GetEnvironmentVariable("SPYRO_RANDOM_LEVEL_DEBUG") is "1" or "first")
                Console.Error.WriteLine($"plan {plans} {tried.Shape}: {reach.Unreached} unreached, {reach.NoWayBack} no way back of {reach.Required}; {string.Join(" ", reach.Bad.Take(12).Select(b => $"{b.X:0},{b.Y:0}"))}");
            var score = (Land: reach.Unreached + reach.NoWayBack, Swim: SwimFaults(reach.SwimRegions, reach.StrandedSwimRegions), Draft: draftFaults);
            // Compare floor area only between fully reachable layouts. Keep the same
            // size, theme and features. Leave a fitting first plan alone and bound
            // the additional work even if every candidate is cramped.
            bool landed = arrival && Arrival(final);
            bool valid = score == (0, 0, 0) && landed;
            double area = valid && options.EncounterFloor > 0 ? final.EncounterArea() : 0;
            // A route score alone cannot qualify an unusable spawn. In
            // particular, a tied later plan with a safe start must win.
            bool improves = bestScore == null || score.CompareTo(bestScore.Value) < 0 ||
                valid && options.EncounterFloor > 0 && area > bestArea;
            if (retryLanding && best is { } previous && previous.Arrival != landed) improves = landed;
            if (improves)
            {
                bestScore = score;
                bestArea = valid ? area : -1;
                best = (tried, final, reach, landed, triedPalette);
            }
            if (Environment.GetEnvironmentVariable("SPYRO_RANDOM_LEVEL_DEBUG") == "first") break;
            if (valid || (!retryLanding && score == (0, 0, 0)))
            {
                if (options.EncounterFloor <= 0 || area >= options.EncounterFloor || ++viable >= 3) break;
            }
            // A floor not proved reachable on a plan with side branches: the same plan with fewer of them, then none, before
            // another plan altogether (a branch never costs a level its layout).
            if (score != (0, 0, 0) && branched > 0 && reachSteps < 2) { branchCap = reachSteps == 0 ? branched / 2 : 0; reachSteps++; branchSteps++; branchAttempts++; continue; }
            // Another plan altogether.
            plans++; squeeze = 0; branchCap = -1; branchSteps = 0; reachSteps = 0; branchBase = null; withBranches = null; grown = false;
            planSeed = (long)rnd.Fork("plan" + plans).Next64();
        }
        var (planned, mesher, check, landing, palette) = best ??
            throw new InvalidDataException("The terrain did not fit. Try a smaller level.");
        if (!landing) throw new InvalidDataException("Portal arrival needs a continuous solid landing area round the start.");
        if (Environment.GetEnvironmentVariable("SPYRO_RANDOM_LEVEL_DEBUG") == "plan")
        {
            foreach (var a in planned.Areas) Console.Error.WriteLine($"area {a.Id} {a.Kind} at {a.X:0},{a.Y:0} r {a.R:0} out {a.Reach:0} z {a.Z:0} look {a.Look} group {a.Group} want {a.Want} piece {a.Piece}");
            foreach (var j in planned.Joins) Console.Error.WriteLine($"join {j.A}-{j.B} {j.Kind}");
            foreach (var d in planned.Doors) Console.Error.WriteLine($"door area {d.Area} at {d.X:0},{d.Y:0} walk {d.Dx:0.00},{d.Dy:0.00} front {d.Front:0} behind {d.Behind:0}");
            foreach (var z in planned.Plan.Zones.Where(z => z.Kind != "room" && z.Kind != "path")) Console.Error.WriteLine($"zone {z.Id} {z.Kind} area {z.Area} z {z.Z:0} discs {string.Join(" ", z.Discs.Select(c => $"{c.X:0},{c.Y:0},{c.R:0}"))} boxes {string.Join(" ", z.Boxes.Select(c => $"{c.X:0},{c.Y:0}"))} spine {string.Join(" ", z.Spine.Take(1).Concat(z.Spine.TakeLast(1)).Select(c => $"{c.X:0},{c.Y:0}"))}");
        }
        var plan = planned.Plan;
        var pieces = mesher.Pieces;
        var opening = OpeningRoute.Aim(planned, mesher);
        planned.Look = theme.Name;
        pieces.AddRange(SpyroStructures.Build(planned, style, rnd.Fork("structures"), props, features, theme.Spyro1Key, palette));
        // The games' own arch round each of a homeworld's doorways, where one was chosen (else their made frames, counted).
        var arched = StandArches(planned, palette, options, pieces);
        if (palette != null)
        {
            if (palette.Describe() is { } stood) notes.Add(stood);
            notes.AddRange(palette.Notes);
        }
        // The parts of the look's level, as that level has them, where the ground was sewn to them.
        foreach (var zone in plan.Zones.Where(z => z.Cut != null))
        {
            if (mesher.Sewn.Contains(zone.Id)) pieces.AddRange(zone.Cut!.Faces());
            else notes.Add($"{zone.Cut!.Cut.Name} could not be joined to the ground round it and was left out.");
        }
        // Finish the outer sea after ground, structures and doorway placement.
        // Appending also preserves existing surface IDs for the same seed.
        mesher.FinishSea();
        if (check.Unreached + check.NoWayBack > 0)
            notes.Add($"{check.Unreached + check.NoWayBack} of {check.Required} floors could not be proved reachable both ways; play it through once.");
        token.ThrowIfCancellationRequested();

        // Natural landforms take natural textures (TextureNature): a bank's, a cliff's, a hill's or a mound's face whose look
        // gives its job a built texture (stonework, tiles, ornament) takes the look's own natural texture for a job nearest
        // it, else a natural one of the Spyro the Dragon look beside it. (The game's textures only: a user's own or painted
        // picture stays on its job.)
        if ((gameTextures || options.ForGame != SceneryGame.SpyroTheDragon) && !TextureNature.RuleOff)
        {
            bool other = false;
            for (int k = 0; k < pieces.Count; k++)
            {
                var p = pieces[k];
                if (!p.Natural || p.Texture != null || p.Kind != null) continue;
                // A library rock bypasses the theme pass when it carries a raw
                // picture. Only retain that picture if it really depicts terrain.
                if (p.Scenery is int id && palette != null)
                {
                    p = NaturalStone(p, palette.Library.Pictures[id]);
                    if (p.Scenery != null) continue;
                    pieces[k] = p;
                }
                var natural = TextureNature.NaturalFor(theme, p.Role);
                if (natural == p.Role) continue;
                pieces[k] = p with { Role = natural };
                other |= natural is SurfaceRole.NaturalRock or SurfaceRole.NaturalGround;
            }
            if (other) theme = TextureNature.WithNatural(theme);
        }

        // Materials: a texture per surface, fewer surfaces when the level must use fewer textures.
        var used = pieces.Where(p => p.Texture == null).Select(p => p.Role).Distinct().ToList();
        var fold = used.ToDictionary(r => r, r => r);
        var landforms = pieces.Where(p => p.Natural && p.Texture == null && p.Scenery == null &&
            p.Kind == null && TextureNature.IsNaturalJob(p.Role)).Select(p => p.Role).ToHashSet();
        foreach (var (from, to) in Folds)
        {
            if (fold.Values.Distinct().Count() <= Math.Min(textureBudget, TerrainTextures)) break;
            // (A natural job's natural texture is not folded into a built one: the hills would be stonework again.)
            if (!TextureNature.RuleOff && TextureNature.FoldsToBuilt(theme, from, to)) continue;
            // (Nor into a texture not for the job: a ground drawn with a castle's wall.)
            if (!TextureRoles.Off && TextureRoles.FoldMisfits(theme, from, to)) continue;
            if (!TextureRoles.Off && landforms.Any(job => fold[job] == from &&
                !TextureRoles.For(job, true).Contains(TextureRoles.RoleOf(theme.Textures.GetValueOrDefault(to))))) continue;
            foreach (var k in fold.Keys.ToList()) if (fold[k] == from) fold[k] = to;
        }
        var pictures = new List<RandomLevelPicture>();
        var materialOf = new Dictionary<SurfaceRole, AuthoredMaterial?>();
        // The texture each surface ended with (a Spyro 2 look's, or the Spyro the Dragon one standing in for it).
        var textureOf = new Dictionary<SurfaceRole, ThemeTexture>();
        var averages = new Dictionary<AuthoredMaterial, ColorRgba>();
        int slot = 0;
        string slug = $"random-{(ulong)options.Seed:x}";
        // Spyro 2 pictures already given a material (by its level's data entry and texture), shared by the look's surfaces
        // and the scenery of the same picture.
        var spyro2Carried = new Dictionary<(int Entry, int Texture), AuthoredMaterial?>();
        List<SurfaceRole> uncarried = [];
        string? hostKey = options.ForGame == SceneryGame.Spyro2 && options.HostLevel != null ? RandomLevelLooks.KeyFor(options.HostLevel) : null;
        AuthoredMaterial? LookPicture(ThemeTexture t, string file, SurfaceRole role)
        {
            if (spyro2Carried.TryGetValue((t.Entry, t.Id), out var known)) return known;
            AuthoredMaterial? m = null;
            if (options.ForGame == SceneryGame.Spyro2)
                // On the Spyro 2 tab: the level's own texture as it is in the level it comes from, else its picture,
                // which the compiler brings in as a new texture (or matches by colour where it has no room).
                m = string.Equals(t.Level, hostKey, StringComparison.OrdinalIgnoreCase) ? new AuthoredMaterial(t.Entry, t.Id)
                    : File.Exists(file) ? new AuthoredMaterial(t.Entry, t.Id) { Image = file } : null;
            else if (carriers != null && slot < carriers.Slots.Count && File.Exists(file))
            {
                // In a Spyro the Dragon level: carried by a spare texture slot of the original disc, its picture written
                // into the level's own pictures folder.
                var pixels = PngRgbaImage.ReadResizedRgba(file, 64, 64).ToArray();
                string path = Path.GetFullPath(Path.Combine(carriers.Folder, $"{slug}-{(RandomLevelLooks.IsYotdKey(t.Level) ? "yotd" : "spyro2")}-{t.Entry:00}-{t.Id:000}.png"));
                pictures.Add(new(role, path, pixels));
                var (wad, id) = carriers.Slots[slot++];
                m = new AuthoredMaterial(wad, id) { Image = path };
            }
            return spyro2Carried[(t.Entry, t.Id)] = m;
        }
        foreach (var role in fold.Values.Distinct().OrderBy(r => r))
        {
            bool own = options.Pictures.ContainsKey(role);
            if (carriers != null && (own || options.Textures == LevelTextureMode.GeneratedPictures) && slot < carriers.Slots.Count)
            {
                Rgba32[] pixels = own ? PngRgbaImage.ReadResizedRgba(options.Pictures[role], 64, 64).ToArray()
                    : ProceduralPictures.Paint(role, theme, rnd.Fork("picture" + role));
                string path = Path.GetFullPath(Path.Combine(carriers.Folder, $"{slug}-{role.ToString().ToLowerInvariant()}.png"));
                pictures.Add(new(role, path, pixels));
                var (wad, id) = carriers.Slots[slot++];
                materialOf[role] = new AuthoredMaterial(wad, id) { Image = path };
                continue;
            }
            if ((own || options.Textures == LevelTextureMode.GeneratedPictures) && carriers == null && !notes.Any(x => x.StartsWith("Pictures")))
                notes.Add("Pictures need the original disc's texture slots; the game's own textures were used instead.");
            var t = theme.Textures[role];
            if (t.Picture is { } file)
            {
                // A Spyro 2 look's texture: its picture, carried as the level's game carries it; else the Spyro the
                // Dragon texture nearest it in colour that does the same job.
                if (LookPicture(t, file, role) is { } carried)
                {
                    materialOf[role] = carried; textureOf[role] = t;
                    if (t.MeasuredAverage is { } measured) averages[carried] = measured;
                    continue;
                }
                uncarried.Add(role);
                // (A liquid's stand-in is Spyro the Dragon's liquid of its kind: the look beside it's own when near in
                // colour, else the nearest. Matching textures: the Spyro the Dragon look beside it stands in for all of
                // them where its texture for the job is near in colour, so the stand-ins come from one level.)
                if (!TextureNature.LiquidOff && TextureNature.IsLiquidJob(role))
                    t = TextureNature.SpyroLiquid(role, TextureNature.DrawnLiquid(t), LevelThemes.Find(theme.Partner));
                else t = (options.TextureMix == TextureMix.Matching ? PartnerStandIn(theme, role, t) : null)
                    ?? t.Instead ?? RandomLevelLooks.Nearest(role, t.MeasuredAverage ?? new ColorRgba(128, 128, 128));
                // (A natural job's stand-in is natural too: never another level's stonework on the hills.)
                if (!TextureNature.RuleOff && TextureNature.IsNaturalJob(role) && TextureNature.IsBuilt(t))
                    t = RandomLevelLooks.Nearest(role, theme.Textures[role].MeasuredAverage ?? new ColorRgba(128, 128, 128), natural: true);
                // (And one for the job: never a door, a window or a trim of Spyro the Dragon's levels.)
                if (!TextureRoles.Off && !TextureRoles.Fits(role, false, t)
                    && TextureRoles.NearestFitting(role, theme.Textures[role].MeasuredAverage ?? t.Average ?? new ColorRgba(128, 128, 128), false) is { } fitting)
                    t = fitting;
            }
            // Revalidate the final material after the picture budget and partner substitution.
            if (!TextureRoles.Off && landforms.Any(job => fold[job] == role) &&
                !TextureRoles.For(role, true).Contains(TextureRoles.RoleOf(t)))
                t = TextureRoles.NearestFitting(role, t.Average ?? new ColorRgba(128,128,128), true) ?? t;
            textureOf[role] = t;
            materialOf[role] = catalog.FindByKey(t.Level) is { } level ? new AuthoredMaterial(level.SourceWadEntry, t.Id) : null;
            if (materialOf[role] is { } game && LevelDna.Average(t.Level, t.Id) is { } average) averages[game] = average;
        }
        string? standIns = null;
        int lookPictures = textureOf.Values.Where(t => t.Picture != null).Select(t => (t.Entry, t.Id)).Distinct().Count();
        if (uncarried.Count > 0)
        {
            string why = options.ForGame == SceneryGame.Spyro2 ? "their pictures could not be read"
                : carriers == null ? "Spyro the Dragon carries other games' pictures in spare texture slots of your original disc, and none were given"
                : "the game's spare texture slots ran out";
            standIns = $"{theme.Title} came with {lookPictures} of its own textures; {string.Join(", ", uncarried.Select(r => RoleWords(r)))} " +
                $"took Spyro the Dragon's texture nearest in colour instead ({why}).";
            notes.Insert(0, standIns);
        }
        var surfaces = new List<AuthoredSurface>();
        var faceRandom = rnd.Fork("faces");
        var lookLevel = catalog.FindByKey(theme.Key);
        var propMaterials = new Dictionary<int, AuthoredMaterial>();
        var sceneryMaterials = new Dictionary<int, AuthoredMaterial?>();
        // A picture of the games' own pieces as a texture of the level (null: none could be given).
        AuthoredMaterial? SceneryMaterial(int at)
        {
            if (sceneryMaterials.TryGetValue(at, out var known)) return known;
            var picture = palette!.Library.Pictures[at];
            AuthoredMaterial? m = null;
            if (picture.Game == SceneryGame.SpyroTheDragon) m = new AuthoredMaterial(picture.Entry, picture.Texture);
            else if (options.ForGame == SceneryGame.Spyro2)
                m = picture.Game == SceneryGame.Spyro2 && string.Equals(picture.Level, options.HostLevel, StringComparison.OrdinalIgnoreCase)
                    ? new AuthoredMaterial(picture.Entry, picture.Texture) : new AuthoredMaterial(picture.Entry, picture.Texture) { Image = palette.Library.PicturePath(picture) };
            else if (picture.Game != SceneryGame.SpyroTheDragon && spyro2Carried.TryGetValue((picture.Entry, picture.Texture), out var shared) && shared != null)
                m = shared; // the look's own texture, already carried
            else if (carriers != null && slot < carriers.Slots.Count && palette.Library.PicturePath(picture) is { } file && File.Exists(file))
            {
                // A Spyro 2 or Year of the Dragon picture in a Spyro the Dragon level: carried by a texture slot of the
                // original disc, written into the level's own pictures folder with the level's other pictures.
                var pixels = PngRgbaImage.ReadResizedRgba(file, 64, 64).ToArray();
                string game = picture.Game == SceneryGame.YearOfTheDragon ? "yotd" : "spyro2";
                string path = Path.GetFullPath(Path.Combine(carriers.Folder, $"{slug}-{game}-{picture.Entry:00}-{picture.Texture:000}.png"));
                pictures.Add(new(SurfaceRole.Leaves, path, pixels));
                var (wad, id) = carriers.Slots[slot++];
                m = new AuthoredMaterial(wad, id) { Image = path };
            }
            if (m != null && m.Image == null) averages[m] = picture.Average;
            return sceneryMaterials[at] = m;
        }
        // Each face's texture as the level shows it, for the texture coherence measure (TextureCoherence).
        var swatches = new List<TextureSwatch>();
        var faceTextures = new List<(string?, bool)>();
        // Each face's liquid, wanted and shown (for the liquid measure, TextureNature.LiquidOf).
        var faceLiquids = new List<(SurfaceRole?, SurfaceRole?)>();
        // Each face's job (its texture's: ground, rock, path…), for the texture role measure (TextureRoles; null: a piece
        // of scenery's or of the look's level).
        var faceJobs = new List<(SurfaceRole?, string?, bool)>();
        bool roles = !TextureRoles.Off;
        void Swatch(Vector3f[] corners, ColorRgba[] paint, string source, SceneryGame game, string part, ColorRgba? average, bool liquid = false)
        {
            if (average is { } a) swatches.Add(new(source, game, part, SceneryCutter.Area(corners), TextureCoherence.Drawn(a, TextureCoherence.Mean(paint)), liquid));
        }
        foreach (var p in pieces)
        {
            if (p.Scenery is int pic && p.Paint is { } painted)
            {
                // A face of one of the games' pieces, as its level has it.
                // (Never without a picture: the palette takes only pieces whose pictures it can give. Should one go
                // missing, the face keeps its place with the level's first texture.)
                // A rock cut from an original level still needs a rock texture when the host
                // cannot carry its own picture. Keep the job through the host's remapping pass.
                var picture = SceneryMaterial(pic) ?? (p.Natural ? materialOf.GetValueOrDefault(fold.GetValueOrDefault(SurfaceRole.Rock, SurfaceRole.Rock)) : null)
                    ?? materialOf.Values.OfType<AuthoredMaterial>().First();
                surfaces.Add(new AuthoredSurface(faceRandom.Id(), p.Corners, Average(painted), picture, painted)
                { TwoSided = p.TwoSided, FrontReversed = p.FrontReversed, NoCollision = !p.Collides, DistantColors = Distant(painted, picture, averages), Group = p.Group,
                  Job = roles && p.Natural ? SurfaceRole.Rock : null, NaturalJob = roles && p.Natural });
                var shown = palette!.Library.Pictures[pic];
                Swatch(p.Corners, painted, SourceKey(shown.Game, shown.Level), shown.Game, "scenery", shown.Average);
                faceTextures.Add((null, p.Natural));
                faceLiquids.Add((null, null));
                faceJobs.Add((p.Natural ? SurfaceRole.Rock : null, null, p.Natural));
                continue;
            }
            if (p.Texture is int texture && p.Paint is { } paint && lookLevel != null)
            {
                // A face of the look's level, as that level has it.
                if (!propMaterials.TryGetValue(texture, out var own))
                {
                    propMaterials[texture] = own = new AuthoredMaterial(lookLevel.SourceWadEntry, texture);
                    if (LevelDna.Average(theme.Key, texture) is { } average) averages[own] = average;
                }
                surfaces.Add(new AuthoredSurface(faceRandom.Id(), p.Corners, Average(paint), own, paint)
                { TwoSided = p.TwoSided, FrontReversed = p.FrontReversed, DistantColors = Distant(paint, own, averages) });
                Swatch(p.Corners, paint, SourceKey(theme.Key), SceneryGame.SpyroTheDragon, "own", LevelDna.Average(theme.Key, texture));
                faceTextures.Add((null, p.Natural));
                faceLiquids.Add((null, null));
                faceJobs.Add((p.Natural ? SurfaceRole.Rock : null, null, p.Natural));
                continue;
            }
            var role = fold[p.Role];
            var material = materialOf[role];
            var shownAs = textureOf.GetValueOrDefault(role) ?? theme.Textures[role];
            var ramp = Ramp(shownAs, theme.Colors[role], material);
            var near = p.Light.Select(u => Paint(ramp, u)).ToArray();
            surfaces.Add(new AuthoredSurface(faceRandom.Id(), p.Corners, Average(near), material, near)
            { Kind = p.Kind, NoCollision = !p.Collides && material != null, TwoSided = p.TwoSided, FrontReversed = p.FrontReversed, DistantColors = Distant(near, material, averages), Group = p.Group,
              Job = roles ? p.Role : null, NaturalJob = roles && p.Natural && p.Kind == null });
            faceJobs.Add((p.Role, material?.Image != null && shownAs.Picture == null ? null : TextureNature.KeyOf(shownAs), p.Natural && p.Kind == null));
            bool painting = material?.Image != null && shownAs.Picture == null;
            Swatch(p.Corners, near, painting ? "painted" : SourceKey(shownAs.Level), painting ? options.ForGame : GameOf(shownAs.Level), PartOf(role), painting ? Average(near) : shownAs.Average,
                role is SurfaceRole.Water or SurfaceRole.Lava or SurfaceRole.Goo || p.Kind != null);
            // A grouped outcrop is still natural terrain. Keep the same flag in the study
            // and in the job exported for the sequels, even if it uses a scenery picture.
            faceTextures.Add((painting || p.Group != null ? null : TextureNature.KeyOf(shownAs), p.Natural && p.Kind == null));
            // (A painted liquid is painted as one: ProceduralPictures.)
            var wanted = TextureNature.IsLiquidJob(p.Role) ? p.Role : TextureNature.LiquidOf(p.Kind);
            faceLiquids.Add((wanted, painting ? (TextureNature.IsLiquidJob(role) ? role : null) : TextureNature.LiquidOf(shownAs)));
        }
        var coherence = TextureCoherence.Measure(swatches);
        // Sectors: faces are grouped by where they are (squares a few faces across), as the game's levels group theirs.
        // A face with a sector keeps its four corners, as the game's own faces do (they are not flat either); without
        // one the compiler would cut every face that is not perfectly flat into two triangles.
        // The game holds 127 sectors: the squares grow until the level needs comfortably fewer.
        for (float size = SectorSize; ; size *= 1.2f)
        {
            var sectors = new Dictionary<(int, int), int>();
            var of = new int[surfaces.Count];
            for (int k = 0; k < surfaces.Count; k++)
            {
                var v = surfaces[k].Vertices;
                var key = ((int)MathF.Floor(v.Average(c => c.X) / size), (int)MathF.Floor(v.Average(c => c.Y) / size));
                if (!sectors.TryGetValue(key, out int id)) sectors[key] = id = sectors.Count;
                of[k] = id;
            }
            if (sectors.Count > MaxSectors && size < 4096) continue;
            TowerGeometry.KeepTogether(pieces, of, sectors.Count, MaxSectors);
            for (int k = 0; k < surfaces.Count; k++) surfaces[k] = surfaces[k] with { Sector = of[k], CloseDetail = true };
            break;
        }
        // The start, facing into the level.
        var spawn = new Vector3f((float)Math.Round(planned.Start.X), (float)Math.Round(planned.Start.Y),
            (float)Math.Round(plan.Height(planned.StartZone, planned.Start.X, planned.Start.Y)) + 32);
        int heading = opening.Heading;
        // The made-up name is always drawn, so a name typed in its place changes nothing else about the level.
        string madeUp = Name(theme, rnd);
        string name = options.Name is { } given && TextTargetName(given) ? given.Trim().ToUpperInvariant() : madeUp;
        var gems = planned.Gems.Select(g => new Vector3f((float)Math.Round(g.X), (float)Math.Round(g.Y), (float)Math.Round(plan.Height(g.Zone, g.X, g.Y)))).Distinct().Take(120).ToArray();
        var scene = SceneDocument.New(name) with
        {
            Id = rnd.Id(), Spawn = spawn, Heading = heading, Surfaces = surfaces, SkyColor = theme.SkyHorizon,
            MusicTrack = options.Music is int music ? music : rnd.Pick(theme.Music),
            SkySourceWadEntry = catalog.FindByKey(theme.SkyLevel)?.SourceWadEntry,
            GemSpots = gems,
            // Below the horizon the sky takes the ground's colour, so the hairline gaps the game leaves between finely
            // cut and whole tiles near the camera show ground, not sky (NativeSkyBelow). Sky islands keep their sky:
            // what is under them is meant to be seen.
            // Historical layouts retain their original automatic tint in the saved scene.
            SkyBelow = style == LevelStyle.SkyIslands ? null : GroundColour(surfaces, legacy: !TrueSpyro.On),
            Ways = Ways(planned),
            Design = Design(planned, pieces),
            // The seabed is ordinary visible ground. The outer movement limit
            // remains separate from the rocky outline the player sees.
            Swimming = surfaces.Any(f => f.Kind == AuthoredSurfaceKind.SwimWater),
            CollisionFaces = mesher.Hidden.Count > 0 ? [.. mesher.Hidden.Select(v => new AuthoredCollisionFace(v))] : null,
        };
        // A look of another game brings its own sky (turned into the game's sky format), unless a painted one is asked for.
        if (!options.PaintedSky && theme.Sky is { } ownSky && options.ForGame == SceneryGame.SpyroTheDragon)
            scene = scene with { CustomSky = ownSky, SkySourceWadEntry = null, SkyColor = theme.SkyBackground ?? theme.SkyHorizon };
        if (options.PaintedSky)
        {
            try
            {
                var block = ProceduralSky.Build(theme, rnd.Fork("sky"));
                scene = scene with { CustomSky = block, SkySourceWadEntry = null };
            }
            catch (InvalidDataException e) { notes.Add("The painted sky could not be made (" + e.Message + "); the theme's game sky is used."); }
        }
        scene.Validate();
        var materials = surfaces.Select(s => s.Material).OfType<AuthoredMaterial>().Distinct().ToList();
        // A homeworld's doorway places, on the floor as it was built, the plaza's first and then outwards.
        // Their look is the level's: a shape of the look's kind (one for the whole homeworld as a rule, as the game's
        // homeworlds have; now and then each doorway its own), each its own size, the last (the farthest in) the
        // grandest; framed in the level's own stonework, painted as the level paints it.
        var doorRandom = rnd.Fork("doorways");
        var shapes = LevelThemes.DoorwayShapes(theme.Spyro1Key);
        var mainShape = doorRandom.Pick<DoorwayShape>(shapes);
        bool mixed = doorRandom.Chance(0.3);
        (AuthoredMaterial Material, ColorRgba Tint)? Stone(SurfaceRole[] roles, AuthoredMaterial? not, double bright)
        {
            var options = roles.Where(role => fold.TryGetValue(role, out var folded) && materialOf.GetValueOrDefault(folded) is { } m && m != not).Select(role => fold[role]).Distinct().ToList();
            if (options.Count == 0) return null;
            var chosen = doorRandom.Pick(options);
            return (materialOf[chosen]!, Paint(Ramp(textureOf.GetValueOrDefault(chosen) ?? theme.Textures[chosen], theme.Colors[chosen], materialOf[chosen]), bright));
        }
        var face = Stone([SurfaceRole.Brick, SurfaceRole.Rock, SurfaceRole.Cliff, SurfaceRole.CaveWall, SurfaceRole.Paving], null, 0.66)
            ?? Stone([SurfaceRole.CliffTop, SurfaceRole.Underside, SurfaceRole.Wood, SurfaceRole.Path, SurfaceRole.Ground], null, 0.66);
        var side = Stone([SurfaceRole.Rock, SurfaceRole.Cliff, SurfaceRole.CliffTop, SurfaceRole.Paving, SurfaceRole.Brick, SurfaceRole.CaveWall], face?.Material, 0.5) ?? face;
        var ordered = planned.Doors.OrderBy(d => d.Area == 0 ? 0 : 1).ThenBy(d => planned.Areas[d.Area].Depth).ThenBy(d => d.Area).ToList();
        var doorways = ordered.Select((d, index) =>
        {
            var area = planned.Areas[d.Area];
            var at = new Vector3f((float)Math.Round(d.X), (float)Math.Round(d.Y), (float)Math.Round(plan.Height(area.Zone.Id, d.X, d.Y)));
            var shape = mixed ? doorRandom.Pick<DoorwayShape>(shapes) : mainShape;
            bool grand = index == ordered.Count - 1 && ordered.Count > 1;
            // In steps of a twentieth, as the Doorways tool's sizes are.
            float scale = (float)Math.Round((grand ? 1.15 + 0.15 * doorRandom.NextDouble() : 0.9 + 0.25 * doorRandom.NextDouble()) * 20) / 20;
            // (Round the games' own arch: the biggest opening that fits in it, and no frame of its own.)
            if (arched.TryGetValue(planned.Doors.IndexOf(d), out var arch)) { shape = arch.Shape; scale = (float)arch.Scale; }
            return new DoorwaySpot(at, (int)Math.Round(Math.Atan2(d.Dy, d.Dx) * 128 / Math.PI) & 0xFF, d.Area == 0)
            { Shape = shape.Id, Scale = scale, Face = face?.Material, Side = side?.Material, FaceTint = face?.Tint, SideTint = side?.Tint, ClearFront = (float)d.Front, ClearBehind = (float)d.Behind,
              Arch = arch == null ? null : $"an arch of {arch.Piece.LevelName} ({SceneryLibrary.GameName(arch.Piece.Game)})" };
        }).ToArray();
        if (options.Doorways > 0 && doorways.Length < Math.Min(options.Doorways, MaxDoorways))
            notes.Add($"The level has room for {doorways.Length} of the {options.Doorways} doorways; another seed or a larger size may fit them all.");
        AuthoredMaterial? doorwayMaterial = new[] { SurfaceRole.Brick, SurfaceRole.Rock, SurfaceRole.Cliff, SurfaceRole.CaveWall, SurfaceRole.CliffTop, SurfaceRole.Paving, SurfaceRole.Path }
            .Select(role => fold.TryGetValue(role, out var folded) ? materialOf.GetValueOrDefault(folded) : null).FirstOrDefault(m => m != null) ?? materials.FirstOrDefault();
        string? drawPlan = null;
        if (compile)
        {
            NativeAuthoredSpawn.RequirePortalArrivalSupported(scene);
            NativeAuthoredMesh.Compile(scene, materials);
            drawPlan = NativeAuthoredMeshRenderer.LastDrawPlan?.Describe();
            if (NativeAuthoredMeshRenderer.LastDrawPlan?.Note() is { } note) notes.Add(note);
        }
        notes.AddRange(planned.Notes);
        if (check.StrandedSwimRegions > 0)
            notes.Add($"{check.StrandedSwimRegions} swim areas have no verified way in and out. Random objects skips treasure in water it cannot reach safely.");
        var playFloor = pieces.Select(p => !p.Wall && p.Collides && (p.Layer >= 0 || p.Layer == TerrainPlan.Fill) && p.Kind == null && p.Texture == null && p.Role != SurfaceRole.Ceiling).ToArray();
        var floorHeights = pieces.Where((_, k) => playFloor[k]).Select(p => p.Corners.Average(c => c.Z)).Order().ToList();
        int heightSpan = floorHeights.Count == 0 ? 0 : (int)Math.Round(floorHeights[Math.Min(floorHeights.Count - 1, (int)(0.98 * floorHeights.Count))] - floorHeights[(int)(0.02 * floorHeights.Count)]);
        var report = new RandomLevelReport
        {
            Seed = options.Seed, Style = kind, Theme = theme.Key, LookGame = theme.Game, ObjectsLevel = theme.Spyro1Key, Spyro2Level = theme.Spyro2Level,
            Size = options.Size, Difficulty = options.Difficulty, Layout = planned.Shape,
            Features = string.Join(", ", new[] { features.Caves ? "caves" : null, features.ChargePaths ? "supercharge paths" : null, features.SuperchargeTracks > 0 ? "supercharge tracks" : null, features.Glides ? "glides" : null,
                features.Hazards ? "hazards" : null, features.Bridges ? "bridges" : null, features.Secrets ? "secrets" : null,
                scene.Swimming ? "swimming" : null }.OfType<string>()),
            Areas = planned.Areas.Count, HeightSpan = heightSpan, Faces = surfaces.Count, Materials = materials.Count, Counts = planned.Counts, Links = planned.Links,
            Attempts = attempts, RequiredFloors = check.Required, Unreached = check.Unreached, NoWayBack = check.NoWayBack,
            GlideMoves = planned.Glides.Count, DrawPlan = drawPlan, Notes = notes,
            RealScenery = palette?.RealCounts() ?? new Dictionary<string, int>(),
            MadeScenery = palette?.MadeCounts() ?? new[] { "house", "tower", "tree", "rock" }.Where(planned.Counts.ContainsKey).ToDictionary(k => k, k => planned.Counts[k]),
            MadeWhy = palette?.MadeWhy ?? new Dictionary<string, int>(),
            Coherence = coherence, RouteStyle = route, Route = RouteWords(route, planned),
        };
        report = report with { Summary = Summarise(report, theme, name) + " " + report.Route + (standIns != null ? " " + standIns : ""), LookPictures = lookPictures, LookStandIns = uncarried.Count };
        var (map, mw, mh) = Map(pieces, surfaces, averages);
        float mapX = surfaces.Min(f => f.Vertices.Min(v => v.X)), mapY = surfaces.Min(f => f.Vertices.Min(v => v.Y));
        foreach (var (x, y) in check.Bad)
        {
            int col = (int)((x - mapX) / 30), row = (int)((y - mapY) / 30);
            if (col >= 0 && col < mw && row >= 0 && row < mh) map[(mh - 1 - row) * mw + col] = new Rgba32(255, 0, 0, 255);
        }
        // Doorways show on the map as a bright bar across the way in.
        foreach (var door in doorways)
        {
            var (fx, fy) = DoorwayShapes.Facing(door.Heading);
            for (int k = -3; k <= 3; k++)
            {
                int col = (int)((door.Position.X - fy * k * 30 - mapX) / 30), row = (int)((door.Position.Y + fx * k * 30 - mapY) / 30);
                if (col >= 0 && col < mw && row >= 0 && row < mh) map[(mh - 1 - row) * mw + col] = new Rgba32(255, 236, 96, 255);
            }
        }
        return new(scene, report, pictures, materials) { Map = map, MapWidth = mw, MapHeight = mh, Opening = opening, ReroutedTrails = planned.ReroutedTrails, Doorways = doorways, DoorwayMaterial = doorwayMaterial, PlayFloor = playFloor, Shape = planned.Shape, Swatches = swatches, FaceTextures = faceTextures, FaceLiquids = faceLiquids, FaceJobs = faceJobs,
            Faces = [.. pieces.Select(p => (p.Role, p.Wall, p.Group != null || p.Scenery != null || p.Texture != null ? "scenery" : p.Layer >= 0 && p.Layer < plan.Zones.Count ? plan.Zones[p.Layer].Kind : p.Layer switch
            {
                TerrainPlan.Enclosure => "enclosure", TerrainPlan.Sea => "sea", TerrainPlan.Fill => "fill", TerrainPlan.Bed => "bed", TerrainPlan.SeaRim => "sea rim", _ => "other",
            }, p.Group))] };
    }

    /// <summary>The most faces the land of a level of a size is made of, before its towers and trees (the game's own
    /// levels have 2,000 to 7,000; a built level draws all of its land, so it has fewer).</summary>
    public static int FaceTarget(LevelSize size) => size switch { LevelSize.Small => 2000, LevelSize.Large => 3700, _ => 2850 };

    /// <summary>A plan with fewer faces than this share of <see cref="FaceTarget"/> is laid again with bigger rooms
    /// (<see cref="SpyroPlanner.GrowRoom"/>), at most <see cref="GrowSteps"/> times (since 2026-11-30, <see cref="LevelFeel"/>).</summary>
    public const double GrowBelow = 0.84;
    public const int GrowSteps = 2;
    /// <summary>The share of plans that may grow (the rest keep the size the seed gave them: the games' levels differ in
    /// size, and so do these).</summary>
    public const double GrowShare = 0.6;
    /// <summary>A plan grows only while it would stay this far across (its side branches need room within the built
    /// level's 9,000).</summary>
    public const double GrowExtent = 7600;

    /// <summary>The games' own arch (<see cref="SceneryPalette.Doorway"/>) stood round each of a homeworld's doorways, its
    /// opening's middle on the doorway's, its way through along Spyro's way in; by the doorway's index in the plan. Where
    /// none was chosen, a Spyro the Dragon homeworld's doorways keep their made frames, counted as made. The level's
    /// bridges (between islands, over rivers, the boardwalks over marshes) are still made: counted too.</summary>
    private static Dictionary<int, RealArches.Fit> StandArches(PlannedLevel planned, SceneryPalette? palette, RandomLevelOptions options, List<TerrainPiece> pieces)
    {
        var arched = new Dictionary<int, RealArches.Fit>();
        if (palette == null) return arched;
        for (int k = 0; k < planned.Doors.Count; k++)
        {
            var d = planned.Doors[k];
            if (palette.Doorway is not { } arch)
            {
                if (options.ForGame == SceneryGame.SpyroTheDragon) palette.MadeOne("doorway arch", "no arch of the games' own fits a doorway");
                continue;
            }
            var area = planned.Areas[d.Area];
            pieces.AddRange(RealArches.Stand(arch, d.X, d.Y, planned.Plan.Height(area.Zone.Id, d.X, d.Y), d.Dx, d.Dy, $"doorway arch {k + 1}"));
            palette.Used[arch.Piece.Id] = palette.Used.GetValueOrDefault(arch.Piece.Id) + 1;
            arched[k] = arch;
        }
        int bridges = planned.Counts.GetValueOrDefault("bridge") + planned.Counts.GetValueOrDefault("river with a bridge") + planned.Counts.GetValueOrDefault("marsh with a boardwalk");
        // (Since 2026-11-30 the games' own bridges over the gaps they fit: RealBridges.)
        int real = LevelFeel.On ? StandBridges(planned, palette, pieces) : 0;
        for (int k = real; k < bridges; k++) palette.MadeOne("bridge", LevelFeel.On ? palette.Bridges.Count == 0 ? "no bridge of the games' own for the look" : "none of the games' bridges fits the gap" : "no bridge of the games' own is cut for random levels yet");
        return arched;
    }

    /// <summary>Each of the plan's bridges whose gap one of the palette's bridges fits (<see cref="RealBridges"/>): the
    /// made faces over the gap taken out, the games' bridge stood across it. How many stood.</summary>
    private static int StandBridges(PlannedLevel planned, SceneryPalette palette, List<TerrainPiece> pieces)
    {
        if (palette.Bridges.Count == 0) return 0;
        var plan = planned.Plan;
        int stood = 0;
        foreach (var zone in plan.Zones.Where(z => z.Kind == "bridge").ToList())
        {
            if (RealBridges.Gap(plan, zone, pieces) is not { } gap) continue;
            double span = Math.Sqrt((gap.To.X - gap.From.X) * (gap.To.X - gap.From.X) + (gap.To.Y - gap.From.Y) * (gap.To.Y - gap.From.Y));
            double zFrom = plan.Height(zone.Id, gap.From.X, gap.From.Y), zTo = plan.Height(zone.Id, gap.To.X, gap.To.Y);
            if (span < 1 || Math.Abs(zTo - zFrom) > RealBridges.MostSlope * span) continue;
            // The palette's first bridge that fits, else the one nearest its size.
            var fit = palette.Bridges.Select(b => (B: b, S: RealBridges.Scale(b, span))).FirstOrDefault(b => b.S != null);
            if (Environment.GetEnvironmentVariable("SPYRO_RANDOM_LEVEL_DEBUG") == "bridges")
                Console.Error.WriteLine($"bridge zone {zone.Id}: gap {span:0} climbs {zTo - zFrom:0}; bridges {string.Join(", ", palette.Bridges.Select(b => $"{b.Id} {2 * b.HalfDepth:0}x{2 * b.HalfWidth:0}"))}; {(fit.B == null ? "none fits" : $"{fit.B.Id} at {fit.S}")}");
            if (fit.B == null) continue;
            // Out to the deck's ends: a little onto the floor each side.
            double ux = (gap.To.X - gap.From.X) / span, uy = (gap.To.Y - gap.From.Y) / span, half = fit.B.HalfDepth * fit.S!.Value.Along;
            double mx = (gap.From.X + gap.To.X) / 2, my = (gap.From.Y + gap.To.Y) / 2;
            // (Each end on the floor's own height where it lies: the landing the made bridge leaves there.)
            var from = (mx - ux * half, my - uy * half, plan.Height(zone.Id, mx - ux * half, my - uy * half));
            var to = (mx + ux * half, my + uy * half, plan.Height(zone.Id, mx + ux * half, my + uy * half));
            foreach (int i in gap.Faces.OrderByDescending(i => i)) pieces.RemoveAt(i);
            pieces.AddRange(RealBridges.Stand(fit.B, fit.S.Value, from, to, $"bridge {stood + 1}"));
            palette.Used[fit.B.Id] = palette.Used.GetValueOrDefault(fit.B.Id) + 1;
            stood++;
        }
        return stood;
    }

    /// <summary>The side of the squares faces are grouped into sectors by.</summary>
    public const float SectorSize = 640;
    /// <summary>Most sectors a generated level is grouped into (the game holds 127; big sectors are split when compiled).</summary>
    public const int MaxSectors = 96;

    /// <summary>The lowest floor's height in the built level.</summary>
    public const int BaseHeight = 512;

    private static void Shift(PlannedLevel L, double dx, double dy, double dz)
    {
        foreach (var z in L.Plan.Zones.Concat(L.Plan.Decals).Concat(L.Plan.KeepClear))
        {
            for (int k = 0; k < z.Discs.Count; k++) z.Discs[k] = (z.Discs[k].X + dx, z.Discs[k].Y + dy, z.Discs[k].R);
            for (int k = 0; k < z.Boxes.Count; k++) z.Boxes[k] = z.Boxes[k] with { X = z.Boxes[k].X + dx, Y = z.Boxes[k].Y + dy };
            foreach (var h in z.Hulls) { h.X += dx; h.Y += dy; }
            for (int k = 0; k < z.Spine.Count; k++) z.Spine[k] = (z.Spine[k].X + dx, z.Spine[k].Y + dy);
            z.Z += dz; z.Z1 += dz;
            if (z.Cut != null) { z.Cut.X += dx; z.Cut.Y += dy; z.Cut.Z += dz; }
        }
        L.Plan.SeaLevel += dz;
        for (int k = 0; k < L.Plan.Walled.Count; k++) L.Plan.Walled[k] = (L.Plan.Walled[k].X + dx, L.Plan.Walled[k].Y + dy, L.Plan.Walled[k].R);
        L.Plan.CoastOffset += dx * L.Plan.CoastX + dy * L.Plan.CoastY;
        foreach (var a in L.Areas) { a.X += dx; a.Y += dy; a.Z += dz; }
        for (int k = 0; k < L.Gems.Count; k++) L.Gems[k] = (L.Gems[k].X + dx, L.Gems[k].Y + dy, L.Gems[k].Zone);
        for (int k = 0; k < L.Links.Count; k++)
        {
            var l = L.Links[k];
            Vector3f M(Vector3f v) => new((float)(v.X + dx), (float)(v.Y + dy), (float)(v.Z + dz));
            L.Links[k] = l with { From = M(l.From), To = M(l.To) };
        }
        L.Start = (L.Start.X + dx, L.Start.Y + dy); L.Facing = (L.Facing.X + dx, L.Facing.Y + dy);
        for (int k = 0; k < L.Doors.Count; k++) L.Doors[k] = L.Doors[k] with { X = L.Doors[k].X + dx, Y = L.Doors[k].Y + dy };
        for (int k = 0; k < L.Landmarks.Count; k++) L.Landmarks[k] = L.Landmarks[k] with { X = L.Landmarks[k].X + dx, Y = L.Landmarks[k].Y + dy };
        for (int k = 0; k < L.Spots.Count; k++) L.Spots[k] = L.Spots[k] with { X = L.Spots[k].X + dx, Y = L.Spots[k].Y + dy, Tx = L.Spots[k].Tx + dx, Ty = L.Spots[k].Ty + dy };
        if (L.StartAt is { } at) L.StartAt = (at.X + dx, at.Y + dy);
    }

    /// <summary>The colours a face is drawn in far away, where the game draws it without its texture: the texture's
    /// colour as it looks up close (measured from the picture the player sees) under the face's paint. Left to Create
    /// BIN (null) for a picture of the user's or a texture that was not measured; Create BIN's own figure comes from the
    /// texture's distant tile, which for water is another colour than the water up close.</summary>
    private static ColorRgba[]? Distant(ColorRgba[] near, AuthoredMaterial? material, Dictionary<AuthoredMaterial, ColorRgba> averages)
    {
        if (material == null || material.Image != null || !averages.TryGetValue(material, out var a)) return null;
        static byte Mix(byte shade, byte texture) => (byte)Math.Clamp((shade * texture + 64) / 128, 0, 255);
        return [.. near.Select(c => new ColorRgba(Mix(c.R, a.R), Mix(c.G, a.G), Mix(c.B, a.B), c.A))];
    }

    /// <summary>The paint of a surface, darkest to lightest: the original level's own colours for the texture when they
    /// were measured, else the texture's shade from dim to bright; a plain grey scale for a picture, which has its own colours.</summary>
    private static IReadOnlyList<ColorRgba> Ramp(ThemeTexture t, ThemeColors c, AuthoredMaterial? material)
    {
        if (material == null) return [c.Dark, c.Base, c.Light];
        // (A Spyro 2 look's picture is painted with its level's own colours, as a game texture is.)
        if (material.Image == null || t.Picture != null)
        {
            if (t.Ramp is { } measured) return measured;
            var b = t.Tint ?? new ColorRgba(t.Shade, t.Shade, t.Shade);
            ColorRgba S(double f) => new((byte)Math.Clamp(b.R * f, 8, 255), (byte)Math.Clamp(b.G * f, 8, 255), (byte)Math.Clamp(b.B * f, 8, 255));
            return [S(0.42), S(0.75), S(1.12)];
        }
        return [new(54, 54, 54), new(98, 98, 98), new(142, 142, 142)];
    }

    /// <summary>The ramp's colour at <paramref name="u"/> (0-1), in steps of four so neighbouring faces share colours (a
    /// sector holds 64).</summary>
    private static ColorRgba Paint(IReadOnlyList<ColorRgba> ramp, double u)
    {
        double at = Math.Clamp(u, 0, 1) * (ramp.Count - 1);
        int k = Math.Min((int)at, ramp.Count - 2);
        double f = at - k;
        byte C(byte a, byte b) => (byte)Math.Clamp((int)Math.Round((a + (b - a) * f) / 4) * 4, 8, 252);
        return new(C(ramp[k].R, ramp[k + 1].R), C(ramp[k].G, ramp[k + 1].G), C(ramp[k].B, ramp[k + 1].B));
    }

    private static bool TextTargetName(string s) => NewWorldDocument.IsValidName(s.Trim().ToUpperInvariant()) && s.Trim().All(c => !char.IsDigit(c));
    /// <summary>Whether a typed name can name a random level (the game's level window shows it: letters, at most 15).</summary>
    public static bool IsLevelName(string s) => TextTargetName(s);

    /// <summary>A made-up name no longer than the game's level window shows (15 letters): a homeworld made in a new
    /// world's place gives the world its name, and Create BIN refuses a longer one.</summary>
    private static string Name(LevelTheme theme, LevelRandom rnd)
    {
        for (int k = 0; k < 20; k++)
        {
            string s = rnd.Pick(theme.Adjectives) + " " + rnd.Pick(theme.Nouns);
            if (s.Length <= Math.Min(NewWorldDocument.MaxNameLength, Spyro.Editor.Core.Exporting.NativeLevelWindow.MaxNameLength)) return s;
        }
        return rnd.Pick(theme.Nouns);
    }

    private static ColorRgba Average(ColorRgba[] c) =>
        new((byte)c.Average(x => x.R), (byte)c.Average(x => x.G), (byte)c.Average(x => x.B));

    /// <summary>The level's design spots on their floors (<see cref="PlannedLevel.Spots"/>), for Random objects.</summary>
    private static IReadOnlyList<DesignSpot>? Design(PlannedLevel L, IReadOnlyList<TerrainPiece> pieces)
    {
        var plan = L.Plan; List<DesignSpot> spots = [];
        // A lake bed's height as its faces have it (between their corners the plan's bed curves on).
        float? OnBed(double x, double y)
        {
            foreach (var p in pieces)
            {
                if (p.Layer != TerrainPlan.Bed) continue;
                var c = p.Corners;
                for (int t = 1; t + 1 < c.Length; t++)
                {
                    var (a, b, e) = (c[0], c[t], c[t + 1]);
                    double den = (b.Y - e.Y) * (a.X - e.X) + (e.X - b.X) * (a.Y - e.Y);
                    if (Math.Abs(den) < 1e-9) continue;
                    double l1 = ((b.Y - e.Y) * (x - e.X) + (e.X - b.X) * (y - e.Y)) / den, l2 = ((e.Y - a.Y) * (x - e.X) + (a.X - e.X) * (y - e.Y)) / den, l3 = 1 - l1 - l2;
                    if (l1 >= -1e-6 && l2 >= -1e-6 && l3 >= -1e-6) return (float)(l1 * a.Z + l2 * b.Z + l3 * e.Z);
                }
            }
            return null;
        }
        foreach (var s in L.Spots)
        {
            // Treasure under water lies on the bed of a lake or of the sea.
            if (s.Kind == "underwater")
            {
                if (OnBed(s.X, s.Y) is float bed)
                    spots.Add(new DesignSpot(s.Kind, new((float)Math.Round(s.X), (float)Math.Round(s.Y), (float)Math.Round(bed)), new((float)Math.Round(s.X), (float)Math.Round(s.Y), (float)Math.Round(bed)), s.Area));
                continue;
            }
            int layer = s.Zone >= 0 && s.Zone < plan.Zones.Count ? s.Zone : plan.ZoneAt(s.X, s.Y);
            if (layer < 0) continue;
            float z = (float)Math.Round(plan.Height(layer, s.X, s.Y));
            spots.Add(new DesignSpot(s.Kind, new((float)Math.Round(s.X), (float)Math.Round(s.Y), z), new((float)Math.Round(s.Tx), (float)Math.Round(s.Ty), z), s.Area));
        }
        return spots.Count > 0 ? spots : null;
    }

    /// <summary>The level's ways, for lamps along them: each path between rooms and each trodden path across a room,
    /// as points about 120 apart on its floor.</summary>
    private static IReadOnlyList<Vector3f[]>? Ways(PlannedLevel L)
    {
        var plan = L.Plan; List<Vector3f[]> ways = [];
        // (Not a side branch's path: a side way to a nook, no way on.)
        foreach (var z in plan.Zones.Where(z => z.Kind == "path" && z.IsPath && z.Liquid == null && z.Roof <= 0 && !(z.Area >= 0 && z.Area < L.Areas.Count && SpyroPlanner.IsBranch(L.Areas[z.Area])))
            .Concat(plan.Decals.Where(d => d.Kind == "trail")))
        {
            List<Vector3f> line = [];
            // Along the line, a point every 120 units of its length (the distance carried on from one stretch to the next).
            double next = 0, walked = 0;
            for (int k = 0; k + 1 < z.Spine.Count; k++)
            {
                var (a, b) = (z.Spine[k], z.Spine[k + 1]);
                double len = Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y));
                for (; next <= walked + len && len > 0; next += 120)
                {
                    double s = next - walked, x = a.X + (b.X - a.X) * s / len, y = a.Y + (b.Y - a.Y) * s / len;
                    int layer = z.Kind == "trail" ? plan.ZoneAt(x, y) : z.Id;
                    if (layer >= 0) line.Add(new Vector3f((float)Math.Round(x), (float)Math.Round(y), (float)Math.Round(plan.Height(layer, x, y))));
                }
                walked += len;
            }
            if (line.Count >= 2) ways.Add([.. line]);
        }
        return ways.Count > 0 ? ways : null;
    }

    /// <summary>Upgrade an automatically chosen ground tint on export. Respect a custom tint, scenes
    /// with no automatic tint and skies intentionally left open under floating islands.</summary>
    internal static ColorRgba? ExportGroundColour(SceneDocument scene)
    {
        if (scene.SkyBelow is not { } saved || scene.Design is not { Count: > 0 }) return scene.SkyBelow;
        var floor = GroundColour(scene.Surfaces);
        return floor != saved && saved == GroundColour(scene.Surfaces, legacy: true) ? floor ?? saved : saved;
    }

    /// <summary>Estimate the visible colour of the floors, weighted by surface area.
    /// The old calculation included decorative ocean tiles extending far beyond the shore.</summary>
    internal static ColorRgba? GroundColour(IReadOnlyList<AuthoredSurface> surfaces, bool legacy = false)
    {
        double r = 0, g = 0, b = 0, w = 0;
        foreach (var s in surfaces)
        {
            if (s.Kind != null || s.Vertices.Length < 3) continue;
            var v = s.Vertices;
            double nx = 0, ny = 0, nz = 0;
            for (int i = 1; i + 1 < v.Length; i++)
            {
                double ax = v[i].X - v[0].X, ay = v[i].Y - v[0].Y, az = v[i].Z - v[0].Z, bx = v[i + 1].X - v[0].X, by = v[i + 1].Y - v[0].Y, bz = v[i + 1].Z - v[0].Z;
                nx += ay * bz - az * by; ny += az * bx - ax * bz; nz += ax * by - ay * bx;
            }
            double area = Math.Sqrt(nx * nx + ny * ny + nz * nz) / 2;
            if (area <= 0 || Math.Abs(nz) / (2 * area) < 0.8) continue;
            if (!legacy && (s.NoCollision || s.Group != null || (s.FrontReversed ? -nz : nz) <= 0 ||
                s.Job is SurfaceRole.Water or SurfaceRole.Goo or SurfaceRole.Lava or SurfaceRole.Underside or
                    SurfaceRole.Roof or SurfaceRole.Ceiling or SurfaceRole.Cliff or SurfaceRole.CliffTop or
                    SurfaceRole.Bark or SurfaceRole.Leaves or SurfaceRole.Needles)) continue;
            var c = s.DistantColors ?? s.NearColors ?? [s.Color];
            r += area * c.Average(x => x.R); g += area * c.Average(x => x.G); b += area * c.Average(x => x.B); w += area;
        }
        return w <= 0 ? null : new ColorRgba((byte)Math.Round(r / w), (byte)Math.Round(g / w), (byte)Math.Round(b / w));
    }

    /// <summary>A top-down picture of the level (one pixel per 30 units, north up): every face that looks up, lowest
    /// first, in its texture's colour under its paint.</summary>
    private static (Rgba32[] Pixels, int W, int H) Map(IReadOnlyList<TerrainPiece> pieces, IReadOnlyList<AuthoredSurface> surfaces, Dictionary<AuthoredMaterial, ColorRgba> averages)
    {
        const float unit = RandomLevelMap.Units;
        float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
        foreach (var s in surfaces) foreach (var v in s.Vertices) { x0 = Math.Min(x0, v.X); y0 = Math.Min(y0, v.Y); x1 = Math.Max(x1, v.X); y1 = Math.Max(y1, v.Y); }
        int w = Math.Max(1, (int)Math.Ceiling((x1 - x0) / unit) + 2), h = Math.Max(1, (int)Math.Ceiling((y1 - y0) / unit) + 2);
        var px = new Rgba32[w * h];
        Array.Fill(px, new Rgba32(24, 28, 40, 255));
        var order = Enumerable.Range(0, surfaces.Count).Where(k => !pieces[k].Wall).OrderBy(k => surfaces[k].Vertices.Average(v => v.Z)).ThenBy(k => k);
        foreach (int k in order)
        {
            var s = surfaces[k];
            ColorRgba? avg = s.Material != null && averages.TryGetValue(s.Material, out var found) ? found : null;
            var c = s.Color;
            var colour = avg is { } a
                ? new Rgba32((byte)Math.Min(255, a.R * c.R / 128), (byte)Math.Min(255, a.G * c.G / 128), (byte)Math.Min(255, a.B * c.B / 128), 255)
                : new Rgba32((byte)Math.Min(255, c.R * 2), (byte)Math.Min(255, c.G * 2), (byte)Math.Min(255, c.B * 2), 255);
            var v = s.Vertices;
            float minY = v.Min(p => p.Y), maxY = v.Max(p => p.Y);
            for (int row = (int)MathF.Floor((minY - y0) / unit); row <= (int)MathF.Ceiling((maxY - y0) / unit); row++)
            {
                float y = y0 + (row + 0.5f) * unit, lo = float.MaxValue, hi = float.MinValue;
                for (int e = 0; e < v.Length; e++)
                {
                    var p = v[e]; var q = v[(e + 1) % v.Length];
                    if (p.Y == q.Y || y < Math.Min(p.Y, q.Y) || y >= Math.Max(p.Y, q.Y)) continue;
                    float x = p.X + (q.X - p.X) * (y - p.Y) / (q.Y - p.Y);
                    lo = Math.Min(lo, x); hi = Math.Max(hi, x);
                }
                if (lo > hi || row < 0 || row >= h) continue;
                for (int col = Math.Max(0, (int)MathF.Round((lo - x0) / unit)); col <= Math.Min(w - 1, (int)MathF.Round((hi - x0) / unit)); col++)
                    px[(h - 1 - row) * w + col] = colour;
            }
        }
        return (px, w, h);
    }

    private static string Summarise(RandomLevelReport r, LevelTheme theme, string name)
    {
        string style = r.Style switch
        {
            LevelStyle.Valley => "clearings among the hills", LevelStyle.Islands => "islands in the water", LevelStyle.SkyIslands => "islands in the sky",
            LevelStyle.Caverns => "caverns under the rock", LevelStyle.Canyon => "a canyon",
            LevelStyle.Lagoon => "a lagoon with the land climbing round it", LevelStyle.Coast => "a coast along the sea",
            LevelStyle.TempleTown => "a temple town of terraces", LevelStyle.Badlands => "badlands of low mesas",
            LevelStyle.Mountain => "a mountain climbed in terraces", LevelStyle.Swamp => "a swamp of shallow water and boardwalks",
            LevelStyle.Ruins => "the ruins of an old town", _ => "castle courtyards"
        };
        var parts = r.Counts.Where(c => c.Value > 0 && c.Key != SpyroStructures.OwnThings).OrderBy(c => c.Key == "doorway" ? 0 : 1).ThenByDescending(c => c.Value).ThenBy(c => c.Key, StringComparer.Ordinal)
            .Select(c => c.Key == "doorway" ? $"a place for {(c.Value == 1 ? "its doorway" : $"each of its {c.Value} doorways")}" : $"{c.Value} {Plural(c.Key, c.Value)}").ToList();
        string own = r.Counts.TryGetValue(SpyroStructures.OwnThings, out int things) && things > 0
            ? $"{things} of {theme.Title}{(theme.Title.EndsWith('s') ? "'" : "'s")} own towers, trees and rocks stand in it. " : "";
        string reach = r.Unreached + r.NoWayBack == 0 ? "The floor check found routes out and back." :
            $"Check the red marks on the map. {r.Unreached} floor sections have no confirmed route in and {r.NoWayBack} have no confirmed route back.";
        bool homeworld = r.Counts.ContainsKey("doorway");
        string layout = r.Layout switch
        {
            "journey" => "a way from room to room to its end", "loop" => "a ring that comes back over its start", "hub" => "a clearing with rooms off it all round",
            "arena" => "one great room and the rooms off it", "climb" => "a hill of terraces", "gorge" => "a winding gorge", "web" => "a web of rooms with more than one way round",
            "field" => "a wide land with raised and sunken parts", "plateaus" => "a low floor with plateaus to climb", "terraces" => "terraces climbing a hillside",
            "courts" => "yards side by side at their own heights",
            _ => "a winding trail",
        };
        return $"{name}: {(homeworld ? "a homeworld, " : "")}{style} in the style of {theme.Title}, laid out as {layout}, {r.Difficulty.ToString().ToLowerInvariant()}, {r.Areas} areas, {r.Faces:N0} faces, {r.Materials} textures; its floors lie {r.HeightSpan:N0} units apart in height. " +
               (parts.Count > 0 ? "It has " + string.Join(", ", parts) + ". " : "") + own + reach;
    }

    /// <summary>How a level of a kind shows its way on (<see cref="RandomLevelOptions.Paths"/>): as its kind usually does,
    /// from a random of its own (<see cref="LevelKinds.RouteShares"/>); trodden paths always, as before; or never.</summary>
    public static RouteStyle RouteOf(RandomLevelOptions options, LevelStyle kind) => options.Paths switch
    {
        LevelPaths.Always => RouteStyle.Trodden,
        LevelPaths.Never => RouteStyle.None,
        _ => new LevelRandom(options.Seed ^ RouteSalt).Pick<RouteStyle>([.. LevelKinds.RouteShares(kind)]),
    };

    /// <summary>How the level shows its way on, in a sentence for its summary.</summary>
    private static string RouteWords(RouteStyle route, PlannedLevel planned)
    {
        int plazas = planned.Counts.GetValueOrDefault("stone plaza"), marks = planned.Landmarks.Count;
        string landmarks = marks > 0 ? $"{(marks == 1 ? "a landmark" : $"{marks} landmarks")}, " : "";
        return route switch
        {
            RouteStyle.Trodden => planned.Counts.GetValueOrDefault("trodden path") > 0 ? "Trodden paths lead across its rooms." : "Paths join its rooms.",
            RouteStyle.Paved => "Paved roads lead across its rooms.",
            RouteStyle.Bridges => planned.Plan.Kind is EnclosureKind.Sea or EnclosureKind.Sky ? "No paths: bridges carry the way from island to island." : "No paths: the way on crosses rivers on bridges, marked by lines of gems.",
            RouteStyle.Stones => "No paths: stepping stones carry the way from island to island.",
            _ => $"No paths: open ground, the way on shown by {landmarks}{(plazas > 0 ? $"{(plazas == 1 ? "a stone plaza" : $"{plazas} stone plazas")}, " : "")}the trees and rocks standing clear of it and lines of gems.",
        };
    }

    /// <summary>A look of Spyro 2 or Year of the Dragon with matching textures: its made trees' crowns and needles of its own
    /// banks' texture and their trunks of its own planks (else its rock), painted as its level paints those, in place of
    /// Spyro the Dragon's leaves and bark (the same goes for trees of other levels painted with the level's own textures);
    /// and its built surfaces (castle walls, roofs, planks, paving, rims), taken from its level by how much of each it has,
    /// where one is drawn far from all of its ground, banks, paths and rock (ΔE over <see cref="BuiltOdd"/>: a green slime
    /// wall in a night harbour), the one of those nearest it in colour instead. A look of Spyro the Dragon keeps its own
    /// (chosen by hand) and the game's own leaves and bark, as before.</summary>
    internal static LevelTheme MatchingTrees(LevelTheme theme)
    {
        if (theme.Game == SceneryGame.SpyroTheDragon) return theme;
        var map = new Dictionary<SurfaceRole, ThemeTexture>(theme.Textures);
        string own = theme.Textures[SurfaceRole.Ground].Level;
        ThemeTexture Own(params SurfaceRole[] roles) => roles.Select(r => theme.Textures[r]).FirstOrDefault(t => t.Level == own && t.Picture != null) ?? theme.Textures[roles[^1]];
        map[SurfaceRole.Leaves] = map[SurfaceRole.Needles] = Own(SurfaceRole.GroundAlt, SurfaceRole.Ground);
        map[SurfaceRole.Bark] = Own(SurfaceRole.Wood, SurfaceRole.Cliff);
        SurfaceRole[] main = [SurfaceRole.Ground, SurfaceRole.GroundAlt, SurfaceRole.Path, SurfaceRole.Cliff];
        foreach (var role in new[] { SurfaceRole.Brick, SurfaceRole.Roof, SurfaceRole.Wood, SurfaceRole.Paving, SurfaceRole.Rock, SurfaceRole.CliffTop })
        {
            if (RandomLevelLooks.DrawnOf(theme, role) is not { } drawn) continue;
            var near = main.Select(m => (Role: m, Drawn: RandomLevelLooks.DrawnOf(theme, m))).Where(m => m.Drawn != null).Select(m => (m.Role, Distance: TextureCoherence.DeltaE(m.Drawn!.Value, drawn))).ToList();
            if (near.Count > 0 && near.Min(m => m.Distance) > BuiltOdd) map[role] = theme.Textures[near.MinBy(m => m.Distance).Role];
        }
        var colours = new Dictionary<SurfaceRole, ThemeColors>(theme.Colors);
        foreach (var (role, c) in LevelThemes.PaintColours(map)) if (!ReferenceEquals(map[role], theme.Textures[role])) colours[role] = c;
        return theme with { Textures = map, Colors = colours };
    }

    /// <summary>How far (ΔE) a built surface of another game's look may be drawn from all of its ground, banks, paths and rock.</summary>
    public const double BuiltOdd = 40;

    /// <summary>The texture of the Spyro the Dragon look beside a Spyro 2 or Year of the Dragon look
    /// (<see cref="LevelTheme.Partner"/>) for a job, standing in for <paramref name="t"/> where it is drawn near it in colour
    /// (null: the nearest of all Spyro the Dragon's looks stands in, as before).</summary>
    private static ThemeTexture? PartnerStandIn(LevelTheme theme, SurfaceRole role, ThemeTexture t)
    {
        if (LevelThemes.Find(theme.Partner) is not { } partner || !partner.Textures.TryGetValue(role, out var own) || own.Picture != null || own.Tint != null) return null;
        if (RandomLevelLooks.DrawnOf(partner, role) is not { } drawn || t.MeasuredAverage is not { } measured) return null;
        var shown = TextureCoherence.Drawn(measured, t.Measured is { Count: > 0 } ramp ? ramp[ramp.Count / 2] : new ColorRgba(128, 128, 128));
        return TextureCoherence.DeltaE(drawn, shown) <= 30 ? own : null;
    }

    /// <summary>The level a texture comes from, for the texture coherence measure: "s1:stonehill", "s2:glimmer",
    /// "s3:sunnyvilla" (a look's key, a Spyro 2 or Year of the Dragon look's key, or a game and a level's name).</summary>
    internal static string SourceKey(string level) =>
        RandomLevelLooks.IsSpyro2Key(level) ? "s2:" + level[RandomLevelLooks.Spyro2Prefix.Length..]
        : RandomLevelLooks.IsYotdKey(level) ? "s3:" + level[RandomLevelLooks.YotdPrefix.Length..] : "s1:" + level;
    internal static string SourceKey(SceneryGame game, string level)
    {
        string slug = new([.. level.ToLowerInvariant().Where(char.IsAsciiLetterOrDigit)]);
        if (game == SceneryGame.YearOfTheDragon && slug.EndsWith("home", StringComparison.Ordinal)) slug = slug[..^4];
        return game switch { SceneryGame.Spyro2 => "s2:", SceneryGame.YearOfTheDragon => "s3:", _ => "s1:" } + slug;
    }
    internal static TerrainPiece NaturalStone(TerrainPiece piece, SceneryPicture picture)
    {
        if (!piece.Natural || piece.Paint == null || piece.Scenery == null || TextureRoles.Off) return piece;
        string level = picture.Game switch
        {
            SceneryGame.Spyro2 => RandomLevelLooks.KeyFor(picture.Level),
            SceneryGame.YearOfTheDragon => RandomLevelLooks.YotdKeyFor(picture.Level),
            _ => picture.Level,
        };
        if (TextureRoles.For(SurfaceRole.Rock, true).Contains(TextureRoles.RoleOf(level, picture.Texture))) return piece;
        // Keep the silhouette, collision and per-corner shadows. Resolve the
        // replacement through the same natural-material budget as the cliff.
        return piece with { Scenery = null, Paint = null, Role = SurfaceRole.Rock,
            Light = [.. piece.Paint.Select(c => (0.3 * c.R + 0.59 * c.G + 0.11 * c.B) / 255.0)] };
    }

    private static SceneryGame GameOf(string level) =>
        RandomLevelLooks.IsSpyro2Key(level) ? SceneryGame.Spyro2 : RandomLevelLooks.IsYotdKey(level) ? SceneryGame.YearOfTheDragon : SceneryGame.SpyroTheDragon;
    private static string PartOf(SurfaceRole role) => role switch
    {
        SurfaceRole.Ground or SurfaceRole.GroundAlt or SurfaceRole.Path or SurfaceRole.Dirt or SurfaceRole.Sand or SurfaceRole.Paving or SurfaceRole.Charge or SurfaceRole.NaturalGround => "floor",
        SurfaceRole.Brick or SurfaceRole.Roof or SurfaceRole.Wood => "built",
        SurfaceRole.Leaves or SurfaceRole.Needles or SurfaceRole.Bark => "made trees",
        SurfaceRole.Water or SurfaceRole.Lava or SurfaceRole.Goo => "liquid",
        _ => "rock",
    };

    /// <summary>What a surface is, in a few words (for the summary).</summary>
    internal static string RoleWords(SurfaceRole role) => role switch
    {
        SurfaceRole.Ground => "the ground", SurfaceRole.GroundAlt => "the banks", SurfaceRole.Path => "the paths", SurfaceRole.Dirt => "bare earth",
        SurfaceRole.Sand => "sand", SurfaceRole.Cliff => "rock walls", SurfaceRole.CliffTop => "rock tops", SurfaceRole.Rock => "rims and stones",
        SurfaceRole.CaveWall => "cave walls", SurfaceRole.Ceiling => "ceilings", SurfaceRole.Brick => "castle walls", SurfaceRole.Paving => "paving",
        SurfaceRole.Roof => "roofs", SurfaceRole.Wood => "planks", SurfaceRole.Underside => "undersides", SurfaceRole.Water => "water",
        SurfaceRole.Lava => "lava", SurfaceRole.Goo => "ooze", SurfaceRole.Charge => "charge ramps", SurfaceRole.NaturalRock => "the hills' rock",
        SurfaceRole.NaturalGround => "the hills' ground", _ => role.ToString().ToLowerInvariant(),
    };

    private static string Plural(string what, int n) => n == 1 ? what : what switch
    {
        "chain of stepping stones" => "chains of stepping stones", "nook up a charge ramp" => "nooks up charge ramps",
        "lookout with a glide" => "lookouts with glides", "step between rooms" => "steps between rooms", "flight of steps" => "flights of steps",
        "terrace up a ramp" => "terraces up ramps", "glide from a high place" => "glides from high places", "islet in a pool" => "islets in pools",
        "moat round an island" => "moats round islands", "overlook over an earlier room" => "overlooks over earlier rooms",
        "overlook back over the start" => "overlooks back over the start", "river with a bridge" => "rivers with bridges",
        "marsh with a boardwalk" => "marshes with boardwalks", "marsh with stepping stones" => "marshes with stepping stones",
        "gem trail across open ground" => "gem trails across open ground",
        "lake to swim in" => "lakes to swim in", "islet in a lake" => "islets in lakes", "lagoon to swim in" => "lagoons to swim in",
        "nook up a side path" => "nooks up side paths", "perch a jump up" => "perches a jump up",
        _ when what.EndsWith("s") => what, _ => what + "s"
    };
}
