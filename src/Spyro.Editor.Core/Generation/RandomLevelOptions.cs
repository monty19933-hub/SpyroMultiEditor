using Spyro.Editor.Core.Editing;

namespace Spyro.Editor.Core.Generation;

/// <summary>The kind of level the generator lays out.</summary>
public enum LevelStyle
{
    /// <summary>Clearings among steep green banks, joined by sloping paths (Artisans, Stone Hill, Dark Hollow).</summary>
    Valley,
    /// <summary>Islands in water, joined by bridges, stepping stones and glides (Twilight Harbor, Cliff Town's water).</summary>
    Islands,
    /// <summary>Islands floating in the sky with nothing below (Lofty Castle, Dream Weavers).</summary>
    SkyIslands,
    /// <summary>Caves under rock joined by tunnels, with an open entrance (High Caves, Dark Passage).</summary>
    Caverns,
    /// <summary>Rooms and trails between tall rock walls (Dry Canyon, Peace Keepers).</summary>
    Canyon,
    /// <summary>Courtyards behind thick walls, towers and a moat (Town Square, Haunted Towers).</summary>
    Castle,
    // Spyro 2: Ripto's Rage!'s kinds of level, laid out by rules measured from its levels (LevelKinds).
    /// <summary>A lagoon in the middle, the land climbing round it in terraces (Idol Springs, Sunny Beach, Summer Forest).</summary>
    Lagoon,
    /// <summary>A coast: the sea along one side with beaches and islets off them, the land rising inland to banks behind
    /// (Sunny Beach, Dragon Shores, Breeze Harbor).</summary>
    Coast,
    /// <summary>A temple town: paved terraces stacked up flights of steps, temples and towers on them (Glimmer, Colossus,
    /// Cloud Temples, Zephyr).</summary>
    TempleTown,
    /// <summary>Badlands: wide, low mesas a step or two high spread over a dry floor, with lava between them (Skelos
    /// Badlands, Fracture Hills, Scorch).</summary>
    Badlands,
    // Spyro: Year of the Dragon's kinds of level, laid out by rules measured from its levels (LevelKinds).
    /// <summary>A mountain: climbed in tall terraces between high cliffs, glides down from its heights (Sheila's Alp, Icy
    /// Peak, Cloud Spires, Midnight Mountain, Sgt. Byrd's Base).</summary>
    Mountain,
    /// <summary>A swamp: low land laced with shallow water, marshes and rivers crossed by boardwalks and bridges (Spooky
    /// Swamp, Lost Fleet, Crystal Islands).</summary>
    Swamp,
    /// <summary>Ruins: the low walled yards of an old town on sand, temples among them, now and then lava in their pools
    /// (Desert Ruins, Haunted Tomb, Fireworks Factory).</summary>
    Ruins,
}

/// <summary>The kinds of level by game, and what each Spyro 2 kind takes from the Spyro the Dragon kind it is built like.
/// The Spyro 2 kinds' rules are measured from Spyro 2's levels (Spyro.Editor.Spyro2TerrainSmoke --layout-stats on the
/// USA disc, floor by area): Idol Springs, Sunny Beach and Summer Forest are 8 to 11% swimming water, lying 190 to 270 under
/// the middle of the floor, on 6 to 9 terraces over 930 to 1,430 units of height; Dragon Shores is 42% water; Glimmer,
/// Colossus and Zephyr stand on 9 or 10 terraces over 830 to 1,080 units with up to 1.8 times as much wall as floor (Cloud
/// Temples 1,530 units); Skelos Badlands, Fracture Hills and Scorch on 8 to 11 terraces over only 540 to 730 units, their
/// floors spread thin (Skelos fills 45% of its outline's box) with 6 to 22% burning ground. Year of the Dragon's kinds are
/// measured the same way from its levels' main areas (RandomLevelSmoke --yotd-layout-stats on the USA Rev 1 disc): Sheila's
/// Alp, Icy Peak, Cloud Spires, Midnight Mountain and Sgt. Byrd's Base climb 1,210 to 2,270 units on 7 to 13 terraces, with
/// 1.5 to 2.6 times as much wall as floor and their floors spread thin (35 to 64% of their outline's box, Sgt. Byrd's 98%);
/// Spooky Swamp is 39% water lying 120 under the middle of its floor, its floor spanning only 670 units on 9 terraces and
/// filling 94% of its box, Lost Fleet and Crystal Islands 11 and 12% water; Desert Ruins, Haunted Tomb and Fireworks Factory
/// span 640 to 890 units on 7 to 9 terraces with 1.5 to 2.2 times as much wall as floor, Desert Ruins' floor 21% burning
/// and Fireworks Factory's 11%.</summary>
public static class LevelKinds
{
    public static readonly IReadOnlyList<LevelStyle> Spyro1 = [LevelStyle.Valley, LevelStyle.Islands, LevelStyle.SkyIslands, LevelStyle.Caverns, LevelStyle.Canyon, LevelStyle.Castle];
    public static readonly IReadOnlyList<LevelStyle> Spyro2 = [LevelStyle.Lagoon, LevelStyle.Coast, LevelStyle.TempleTown, LevelStyle.Badlands];
    public static readonly IReadOnlyList<LevelStyle> Yotd = [LevelStyle.Mountain, LevelStyle.Swamp, LevelStyle.Ruins];
    public static bool IsSpyro2(LevelStyle style) => style is LevelStyle.Lagoon or LevelStyle.Coast or LevelStyle.TempleTown or LevelStyle.Badlands;
    public static bool IsYotd(LevelStyle style) => style is LevelStyle.Mountain or LevelStyle.Swamp or LevelStyle.Ruins;
    /// <summary>A kind with rules of its own measured from its game's levels (Spyro 2's and Year of the Dragon's), built like
    /// a Spyro the Dragon kind (<see cref="Base"/>).</summary>
    public static bool HasOwnRules(LevelStyle style) => IsSpyro2(style) || IsYotd(style);
    /// <summary>The game a kind of level comes from.</summary>
    public static SceneryGame GameOf(LevelStyle style) => IsSpyro2(style) ? SceneryGame.Spyro2 : IsYotd(style) ? SceneryGame.YearOfTheDragon : SceneryGame.SpyroTheDragon;
    /// <summary>The kinds of a game.</summary>
    public static IReadOnlyList<LevelStyle> Of(SceneryGame game) => game switch { SceneryGame.Spyro2 => Spyro2, SceneryGame.YearOfTheDragon => Yotd, _ => Spyro1 };
    /// <summary>The "surprise me" choices of the kinds of level: Spyro the Dragon's (null, as before), Spyro 2's, both games',
    /// Year of the Dragon's, all three games'.</summary>
    public static readonly IReadOnlyList<LookGames?> Surprises = [null, LookGames.Spyro2, LookGames.BothGames, LookGames.YearOfTheDragon, LookGames.AllGames];
    /// <summary>The games whose kinds a "surprise me" choice of kinds picks among (null: Spyro the Dragon's).</summary>
    public static IReadOnlyList<SceneryGame> GamesOf(LookGames? kinds) => kinds switch
    {
        LookGames.Spyro2 => [SceneryGame.Spyro2],
        LookGames.BothGames or LookGames.Mixed => [SceneryGame.SpyroTheDragon, SceneryGame.Spyro2],
        LookGames.YearOfTheDragon => [SceneryGame.YearOfTheDragon],
        LookGames.AllGames or LookGames.MixedAll => [SceneryGame.SpyroTheDragon, SceneryGame.Spyro2, SceneryGame.YearOfTheDragon],
        _ => [SceneryGame.SpyroTheDragon],
    };
    /// <summary>The Spyro the Dragon kind a kind is built like (its enclosure, floors, buildings and looks); a Spyro the
    /// Dragon kind is its own.</summary>
    public static LevelStyle Base(LevelStyle style) => style switch
    {
        LevelStyle.Lagoon or LevelStyle.Coast or LevelStyle.Swamp => LevelStyle.Valley,
        LevelStyle.TempleTown or LevelStyle.Ruins => LevelStyle.Castle,
        LevelStyle.Badlands or LevelStyle.Mountain => LevelStyle.Canyon,
        _ => style,
    };
    /// <summary>The kind whose looks suit a kind when the seed picks one (a lagoon or a coast: islands in the water's
    /// harbour and bog looks; a temple town: castles'; badlands: canyons').</summary>
    public static LevelStyle LookStyle(LevelStyle style) => style switch
    {
        LevelStyle.Lagoon or LevelStyle.Coast or LevelStyle.Swamp => LevelStyle.Islands,
        LevelStyle.Ruins => LevelStyle.Canyon,
        _ => Base(style),
    };

    /// <summary>A Spyro 2 kind's chance of each of the level's features left to chance: 0 caves, 1 glides, 2 pools and
    /// marshes, 3 bridges, 4 rivers, 5 houses, 6 castle walls.</summary>
    public static double Chance(LevelStyle style, int feature) => (style, feature) switch
    {
        (LevelStyle.Lagoon, 0) => 0.15, (LevelStyle.Lagoon, 2) => 0.35, (LevelStyle.Lagoon, 4) => 0.2, (LevelStyle.Lagoon, 5) => 0.5, (LevelStyle.Lagoon, 6) => 0.25,
        (LevelStyle.Coast, 0) => 0.2, (LevelStyle.Coast, 2) => 0.3, (LevelStyle.Coast, 4) => 0.4, (LevelStyle.Coast, 5) => 0.75, (LevelStyle.Coast, 6) => 0.3,
        (LevelStyle.TempleTown, 0) => 0.2, (LevelStyle.TempleTown, 1) => 0.85, (LevelStyle.TempleTown, 2) => 0.3, (LevelStyle.TempleTown, 3) => 0.5,
        (LevelStyle.TempleTown, 4) => 0.1, (LevelStyle.TempleTown, 5) => 0.95, (LevelStyle.TempleTown, 6) => 0.7,
        (LevelStyle.Badlands, 0) => 0.3, (LevelStyle.Badlands, 1) => 0.6, (LevelStyle.Badlands, 2) => 0.9, (LevelStyle.Badlands, 3) => 0.6,
        (LevelStyle.Badlands, 4) => 0.6, (LevelStyle.Badlands, 5) => 0.2, (LevelStyle.Badlands, 6) => 0.1,
        // Year of the Dragon's: a mountain glides from its heights and has few walls; a swamp is water, marshes and
        // boardwalks; ruins are walled yards with temples and pools.
        (LevelStyle.Mountain, 0) => 0.25, (LevelStyle.Mountain, 1) => 0.9, (LevelStyle.Mountain, 2) => 0.25, (LevelStyle.Mountain, 3) => 0.6,
        (LevelStyle.Mountain, 4) => 0.15, (LevelStyle.Mountain, 5) => 0.35, (LevelStyle.Mountain, 6) => 0.1,
        (LevelStyle.Swamp, 0) => 0.1, (LevelStyle.Swamp, 1) => 0.5, (LevelStyle.Swamp, 2) => 1.0, (LevelStyle.Swamp, 3) => 0.9,
        (LevelStyle.Swamp, 4) => 0.85, (LevelStyle.Swamp, 5) => 0.45, (LevelStyle.Swamp, 6) => 0.1,
        (LevelStyle.Ruins, 0) => 0.2, (LevelStyle.Ruins, 1) => 0.6, (LevelStyle.Ruins, 2) => 0.8, (LevelStyle.Ruins, 3) => 0.4,
        (LevelStyle.Ruins, 4) => 0.2, (LevelStyle.Ruins, 5) => 0.7, (LevelStyle.Ruins, 6) => 0.6,
        (_, 1) => 0.75, (_, 3) => 0.7, (_, 4) => 0.6, (_, 5) => 0.5, (_, 6) => 0.3, _ => 0.5,
    };

    /// <summary>The layouts a Spyro 2 kind takes, with how often (null: its Spyro the Dragon kind's).</summary>
    public static IReadOnlyList<(string Shape, double Weight)>? Layouts(LevelStyle style) => style switch
    {
        // The lagoon is the great room's middle, the rest round it.
        LevelStyle.Lagoon => [("arena", 1)],
        LevelStyle.Coast => [("journey", 3), ("loop", 2), ("field", 1.5), ("terraces", 1.5)],
        LevelStyle.TempleTown => [("terraces", 4), ("climb", 2.5), ("courts", 1.5), ("plateaus", 1), ("web", 0.8)],
        LevelStyle.Badlands => [("plateaus", 4), ("field", 2.5), ("gorge", 1.2), ("web", 1)],
        // (A mountain climbs: measured, its floors span 1,210 to 2,270 units; a swamp lies low and wide; ruins are yards.)
        LevelStyle.Mountain => [("climb", 4), ("terraces", 3), ("journey", 1.5), ("gorge", 1)],
        LevelStyle.Swamp => [("field", 3), ("web", 2), ("loop", 1.5), ("journey", 1)],
        LevelStyle.Ruins => [("courts", 3), ("plateaus", 2), ("field", 1.5), ("web", 1)],
        _ => null,
    };

    /// <summary>How often a kind of level shows its way on each way (<see cref="RouteStyle"/>), measured from the three games'
    /// own levels of the kind (RandomLevelSmoke --route-study: a level has a trodden path or a paved road where strips of a
    /// floor drawn in another colour than its ground, laid in it or between banks rising either side and running on into
    /// floor at their ends, cover 4% of its floor or more; earthy colours are trodden, the rest paved; else ways over its
    /// water where bridges and boardwalks cover 4% of it; else none), each count with half a level added for every way the
    /// kind can be made (so a way no level of the kind measured is still now and then seen). The levels by kind: Valley:
    /// Artisans, Stone Hill, Dark Hollow, Magic Crafters, Alpine Ridge, Autumn Plains, Shady Oasis, Winter Tundra, Robotica
    /// Farms, Sheila's Alp, Crawdad Farm, Midday Garden, Agent 9's Lab (trodden 2, paved 6, bridges 1, none 4); Islands:
    /// Cliff Town, Beast Makers, Misty Bog, Gnorc Cove, Twilight Harbor, Crystal Glacier, Mystic Marsh, Spooky Swamp, Crystal
    /// Islands (1, 1, bridges 4, none 3); Sky islands: Tree Tops, Dream Weavers, Lofty Castle, Cloud Spires (0, 3, 0, 1);
    /// Caverns: Ice Cavern, High Caves, Dark Passage, Gnasty's World, Magma Cone, Icy Peak (0, 5, 1, 0); Canyon: Peace
    /// Keepers, Dry Canyon, Bentley's Outpost, Desert Ruins, Dino Mines (2, 3, 0, 0); Castle: Town Square, Toasty, Wizard Peak,
    /// Haunted Towers, Hurricos, Metropolis, Enchanted Towers, Fireworks Factory, Charmed Ridge, Midnight Mountain, Haunted
    /// Tomb (1, 7, 0, 3); Lagoon: Summer Forest, Idol Springs, Aquaria Towers, Sunrise Spring, Evening Lake (1, 2, 2, 0);
    /// Coast: Sunny Beach, Breeze Harbor, Sunny Villa, Seashell Shore, Lost Fleet (1, 2, 2, 0); Temple town: Terrace Village,
    /// Glimmer, Colossus, Zephyr, Cloud Temples, Bamboo Terrace, Frozen Altars (4, 3, 0, 0); Badlands: Skelos Badlands,
    /// Scorch, Fracture Hills, Molten Crater (1, 2, 1, 0). Of the 69 levels 19% have trodden paths, 49% paved roads, 16% ways
    /// over water, 16% none.</summary>
    public static IReadOnlyList<(RouteStyle Route, double Weight)> RouteShares(LevelStyle style)
    {
        (int Trodden, int Paved, int Water, int None) measured = style switch
        {
            LevelStyle.Valley => (2, 6, 1, 4), LevelStyle.Islands => (1, 1, 4, 3), LevelStyle.SkyIslands => (0, 3, 0, 1), LevelStyle.Caverns => (0, 5, 1, 0),
            LevelStyle.Canyon => (2, 3, 0, 0), LevelStyle.Castle => (1, 7, 0, 3), LevelStyle.Lagoon => (1, 2, 2, 0), LevelStyle.Coast => (1, 2, 2, 0),
            LevelStyle.TempleTown => (4, 3, 0, 0), LevelStyle.Badlands => (1, 2, 1, 0),
            // Year of the Dragon's own kinds: Mountain (Sheila's Alp, Icy Peak, Cloud Spires, Midnight Mountain, Sgt. Byrd's
            // Base), Swamp (Spooky Swamp, Lost Fleet, Crystal Islands), Ruins (Desert Ruins, Haunted Tomb, Fireworks Factory).
            LevelStyle.Mountain => (0, 3, 1, 1), LevelStyle.Swamp => (0, 1, 2, 0), LevelStyle.Ruins => (1, 2, 0, 0), _ => (1, 1, 0, 1),
        };
        List<(RouteStyle, double)> shares = [(RouteStyle.Trodden, measured.Trodden + 0.5), (RouteStyle.Paved, measured.Paved + 0.5), (RouteStyle.None, measured.None + 0.5)];
        // Ways over water: between islands, bridges or stepping stones (half each); on land, rivers crossed by bridges where
        // the kind has rivers.
        if (style is LevelStyle.Islands or LevelStyle.SkyIslands) { shares.Add((RouteStyle.Bridges, measured.Water / 2.0 + 0.5)); shares.Add((RouteStyle.Stones, measured.Water / 2.0 + 0.5)); }
        else if (style is LevelStyle.Valley or LevelStyle.Caverns or LevelStyle.Lagoon or LevelStyle.Coast or LevelStyle.Badlands or LevelStyle.Mountain or LevelStyle.Swamp) shares.Add((RouteStyle.Bridges, measured.Water + 0.5));
        else shares[2] = (RouteStyle.None, shares[2].Item2 + measured.Water);
        return shares;
    }

    /// <summary>The Spyro 2 levels a kind is measured from (their looks are the likeliest for it).</summary>
    public static IReadOnlyList<string> Spyro2Levels(LevelStyle style) => style switch
    {
        LevelStyle.Lagoon => ["Idol Springs", "Sunny Beach", "Summer Forest", "Aquaria Towers"],
        LevelStyle.Coast => ["Sunny Beach", "Dragon Shores", "Breeze Harbor", "Idol Springs"],
        LevelStyle.TempleTown => ["Glimmer", "Colossus", "Cloud Temples", "Zephyr"],
        LevelStyle.Badlands => ["Skelos Badlands", "Fracture Hills", "Scorch"],
        _ => [],
    };

    /// <summary>The Year of the Dragon levels a kind is measured from (their looks are the likeliest for it among Year of the
    /// Dragon's).</summary>
    public static IReadOnlyList<string> YotdLevels(LevelStyle style) => style switch
    {
        LevelStyle.Mountain => ["Sheila's Alp", "Icy Peak", "Cloud Spires", "Midnight Mountain Home", "Sgt. Byrd's Base"],
        LevelStyle.Swamp => ["Spooky Swamp", "Lost Fleet", "Crystal Islands", "Crawdad Farm"],
        LevelStyle.Ruins => ["Desert Ruins", "Haunted Tomb", "Fireworks Factory", "Enchanted Towers"],
        _ => [],
    };
}

public enum LevelSize { Small, Medium, Large }

/// <summary>How hard the level is to get through. Every jump, glide and climb stays inside what Spyro can do; what
/// changes is how much room there is to spare: easy levels have wide paths, bridges and short hops; hard ones narrow
/// paths, stepping stones, more ledges and lookouts, and water that costs a life; Kaizo leaves next to nothing to spare.</summary>
public enum LevelDifficulty { Easy, Medium, Hard, Kaizo }

/// <summary>Where the level's pictures come from: the textures of the level its look is taken from (the ones that level
/// itself uses for its ground, banks, rock and paths), pictures the generator paints in the look's colours, or the user's
/// own pictures for some or all surfaces.</summary>
public enum LevelTextureMode { GameTextures, GeneratedPictures }

/// <summary>How a random level's textures go together (<see cref="RandomLevelOptions.TextureMix"/>).</summary>
public enum TextureMix
{
    /// <summary>The usual: the level's look decides a family of textures, and its rock, buildings, trees and rocks come only
    /// from levels whose pictures match it (pieces that would clash are painted with the level's own textures instead).</summary>
    Matching,
    /// <summary>The old mix: a mix of looks and pieces of any level whose look suits the level, whatever their colours.</summary>
    AnythingGoes,
}

/// <summary>How much of a random level is laid out from whole places of the games' own levels
/// (<see cref="RandomLevelOptions.Places"/>).</summary>
public enum PlacesMix { None, Some, Many }

/// <summary>Whether a random level has trodden paths or paved roads across its rooms (<see cref="RandomLevelOptions.Paths"/>).</summary>
public enum LevelPaths
{
    /// <summary>The usual: as often as the games' own levels of its kind have them (<see cref="LevelKinds.RouteShares"/>);
    /// the others are open ground with the way on shown by other things.</summary>
    Usual,
    /// <summary>Always: trodden paths (paving in castles), as every level had before.</summary>
    Always,
    /// <summary>Never: open ground; the way on is shown by landmarks, scenery along it, plazas and the gems.</summary>
    Never,
}

/// <summary>How a level shows the way from room to room (<see cref="RandomLevelReport.Route"/>).</summary>
public enum RouteStyle
{
    /// <summary>Trodden paths of worn ground across the rooms and along the ways between them.</summary>
    Trodden,
    /// <summary>Paved roads: the same ways laid in the look's paving.</summary>
    Paved,
    /// <summary>Stepping stones between islands (no paths on them).</summary>
    Stones,
    /// <summary>Bridges between islands (no paths on them).</summary>
    Bridges,
    /// <summary>No path: open ground, the way on shown by landmarks, scenery along the way, plazas and gems.</summary>
    None,
}

/// <summary>What a face of the level is for; each theme gives every role a texture.</summary>
public enum SurfaceRole
{
    Ground, GroundAlt, Path, Dirt, Sand, Cliff, CliffTop, Rock, CaveWall, Ceiling, Brick, Paving, Roof, Wood,
    Water, Lava, Goo, Underside, Charge,
    /// <summary>Made trees: their crowns, pines' tiers and trunks.</summary>
    Leaves, Needles, Bark,
    /// <summary>A natural landform's rock and ground where the look's own textures for the job are built
    /// (<see cref="TextureNature"/>): a natural texture of the Spyro the Dragon look beside it.</summary>
    NaturalRock, NaturalGround,
    /// <summary>The bands of a cliff and of a built wall (<see cref="WallDress"/>): the lip along its top, a band across it
    /// and its foot.</summary>
    CliffLip, CliffBand, CliffFoot, BrickLip, BrickBand, BrickFoot,
}

/// <summary>Everything the generator is asked for. A null choice is left to the seed ("surprise me").</summary>
public sealed record RandomLevelOptions
{
    public long Seed { get; init; }
    /// <summary>The place's seed before its first remake, when making the place again in a campaign.</summary>
    internal long? OriginalCampaignSeed { get; init; }
    /// <summary>Dry floor to aim for in square editor units. Set by Fit encounters for busy stages.
    /// Zero keeps the first layout that passes the route checks.</summary>
    public int EncounterFloor { get; init; }
    public LevelStyle? Style { get; init; }
    /// <summary>Which game's kinds the seed picks from when <see cref="Style"/> is null: Spyro the Dragon's (null or
    /// <see cref="LookGames.SpyroTheDragon"/>, as before), Spyro 2's, or both.</summary>
    public LookGames? Kinds { get; init; }
    public LevelSize Size { get; init; } = LevelSize.Medium;
    public LevelDifficulty Difficulty { get; init; } = LevelDifficulty.Medium;
    /// <summary>How the level is laid out: "journey" (a way from room to room with a clear end), "loop" (a ring that
    /// comes back over its start), "hub" (a clearing with rooms off it all round), "arena" (one great room with a hill,
    /// a mound or a moat in its middle), "climb" (a hill of terraces), "gorge" (a winding gorge), "web" (rooms with
    /// more than one way round); null leaves it to the seed.</summary>
    public string? Layout { get; init; }
    /// <summary>A key of <see cref="LevelThemes.All"/> (or, with <see cref="RandomLevelLooks"/>, of a Spyro 2 look,
    /// "spyro2:glimmer", or a mix, "mix:&lt;floors&gt;+&lt;rock&gt;"); null picks one that suits the style from
    /// <see cref="Looks"/>.</summary>
    public string? Theme { get; init; }
    /// <summary>Which games' looks the seed picks from when <see cref="Theme"/> is null: Spyro the Dragon's (null, as
    /// before), Spyro 2's, either game's, or a mix of a look of each (<see cref="LookGames.Mixed"/>). Spyro 2's looks need
    /// the <see cref="RandomLevelLooks"/> made from the user's Spyro 2 disc.</summary>
    public LookGames? Looks { get; init; }
    public bool? Caves { get; init; }
    /// <summary>A ramp too steep to walk, climbed by charging, up to a hidden nook.</summary>
    public bool? ChargePaths { get; init; }
    /// <summary>Supercharge tracks: a straight run of supercharge ground down from a room to a vault where a metal chest
    /// waits that only a supercharged Spyro breaks (<see cref="SuperchargeRules"/>; Random objects puts the chest there).
    /// False (the default, so a level asked for as before is the level it was): none; true: one (two in a large level)
    /// where there is room; null: left to the seed, by the kind of level.</summary>
    public bool? SuperchargeTracks { get; init; } = false;
    /// <summary>Gaps and high ledges crossed by gliding.</summary>
    public bool? Glides { get; init; }
    /// <summary>Water, lava or ooze pools and moats.</summary>
    public bool? Hazards { get; init; }
    /// <summary>Bridges over water and chasms.</summary>
    public bool? Bridges { get; init; }
    /// <summary>Hidden nooks off the level's rooms, with room for treasure.</summary>
    public bool? Secrets { get; init; }
    /// <summary>Rivers (of the level's water, ooze or lava) across big rooms, with bridges.</summary>
    public bool? Rivers { get; init; }
    /// <summary>Houses round the rooms, a village or two.</summary>
    public bool? Houses { get; init; }
    /// <summary>Castle walls with towers along rooms' edges, and battlements along a castle's walls.</summary>
    public bool? Walls { get; init; }
    /// <summary>Lakes Spyro swims in: a beach to wade in from and walk back out on, deep water to dive in, treasure on the
    /// deep floor and now and then an islet reached only by swimming. Null leaves it to the seed; false (the default, so a
    /// level asked for as before is the level it was) none. A level with lakes is marked to swim
    /// (<see cref="SceneDocument.Swimming"/>); on the Spyro 2 tab only in a level with Spyro 2's own swimming water.</summary>
    public bool? Swimming { get; init; } = false;
    /// <summary>The liquid of the level's rivers, marshes, pools and moats (Water, Goo for ooze, Lava); null: the look's
    /// own as a rule, now and then another.</summary>
    public SurfaceRole? Liquid { get; init; }
    public LevelTextureMode Textures { get; init; } = LevelTextureMode.GameTextures;
    /// <summary>The user's own pictures (PNG or JPEG, any size) for roles, in place of the theme's.</summary>
    public IReadOnlyDictionary<SurfaceRole, string> Pictures { get; init; } = new Dictionary<SurfaceRole, string>();
    /// <summary>True: a sky painted in the look's colours; false: the sky of the level the look comes from.</summary>
    public bool PaintedSky { get; init; }
    /// <summary>The level's music (a track id from MusicTrackCatalog); null picks one of the look's own songs.</summary>
    public int? Music { get; init; }
    /// <summary>The level plays a brand-new song (<see cref="Core.Music.NewSongs.NewSong"/>) made from its seed, its mood by what
    /// the level looks like, with sounds from the music of these games. Null: no brand-new song (<see cref="Music"/>, or the look's own).</summary>
    public Core.Music.NewSongs.NewSongGame? NewSongSounds { get; init; }
    /// <summary>What the game's other levels play: the level's brand-new song is the one least like them of some its seed gives
    /// (null: its seed's first).</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public IReadOnlyCollection<Core.Music.NewSongs.NewSongNeighbour>? NewSongsBeside { get; init; }
    /// <summary>A part of the look's own level stood in the new one, cut out whole (Stone Hill's keep, Artisans' castle
    /// bowl; <see cref="LevelCuts"/>); needs the look's level to be readable and the game's textures. Null: every level but a homeworld or islands in
    /// the water tries for one (it stands where a room is big enough for one of the look's parts).</summary>
    public bool? Cuts { get; init; }
    /// <summary>Where the level's trees, rocks and crystals come from when a scenery library is given
    /// (<see cref="SceneryLibrary"/>): the game the level is made for, or both games mixed by the level's look. Null (the
    /// default): the game it is made for, with the other game's pieces whose look fits the level added in. Made trees and
    /// boulders stand where the games' own run out (and in every level without a library).</summary>
    public SceneryFrom? SceneryFrom { get; init; }
    /// <summary>Optional per-game filter for trees, rocks and buildings in a custom source selection.</summary>
    public SourceGames? SceneryGames { get; init; }
    /// <summary>The game the level is made for: Spyro the Dragon (File › Random Level…) or Spyro 2 (the Spyro 2 tab's
    /// Random Level Here, compiled by <see cref="Spyro2.Spyro2TerrainCompiler"/>).</summary>
    public SceneryGame ForGame { get; init; } = SceneryGame.SpyroTheDragon;
    /// <summary>The game whose buildings and trees are the level's own (<see cref="SceneryFrom.ThisGame"/>, and the likeliest
    /// by default); null: <see cref="ForGame"/>. Year of the Dragon's tab: Year of the Dragon, though its new grounds are made
    /// as Spyro 2's are.</summary>
    public SceneryGame? SceneryHome { get; init; }
    /// <summary>On the Spyro 2 tab, the name of the level the random level is made in: its own pieces keep its own
    /// textures (no new pictures).</summary>
    public string? HostLevel { get; init; }
    /// <summary>The level's name (capital letters, spaces and apostrophes); null makes one up.</summary>
    public string? Name { get; init; }
    /// <summary>How the level's textures go together: matching (the usual: one family of textures, decided by its look) or
    /// anything goes (the old mix; a level made with it is the level it always was).</summary>
    public TextureMix TextureMix { get; init; } = TextureMix.Matching;
    /// <summary>Whether the level has paths: as its kind of level usually has (the usual), always (as every level had
    /// before: such a level is the level it always was), or never.</summary>
    public LevelPaths Paths { get; init; } = LevelPaths.Usual;
    /// <summary>Whole places of the games' own levels (<see cref="RealPlace"/>: a court, a square, a canyon bend) the level is
    /// laid out from; none (the default, so a level asked for as before is the level it was), some or many.</summary>
    public PlacesMix Places { get; init; } = PlacesMix.None;
    /// <summary>Places not to take (a Random Game's: those its other levels have; <see cref="StoodPlace.Id"/>).</summary>
    public IReadOnlySet<string>? NotPlaces { get; init; }
    /// <summary>Made-up names not to take (a Random Game's: those its other levels have, so no two doorways of a game lead
    /// to a level of the same name). A name typed by hand is kept.</summary>
    public IReadOnlySet<string>? NotNames { get; init; }
    /// <summary>A Random Game's: how many of its levels, this one with them, still have the places not taken to share
    /// (0: a level of its own). Each takes no more than its share, so the last levels have as many as the first.</summary>
    public int PlaceShare { get; init; }
    /// <summary>The places themselves, chosen by hand (the lab's).</summary>
    internal PlaceDeal? GivenPlaces { get; init; }
    /// <summary>The real place the level's look was chosen by (<see cref="PlaceDealer.Main"/>).</summary>
    internal string? MainPlace { get; init; }
    /// <summary>A homeworld: this many doorways (0: an ordinary level). The level is then a plaza where Spyro arrives
    /// with rooms off it all round, and a place for each doorway at a room's far side with open floor in front of it
    /// (<see cref="RandomLevelResult.Doorways"/>).</summary>
    public int Doorways { get; init; }
    /// <summary>The levels behind a homeworld's doorways, in the doorways' order: each one's place in its game and the key of
    /// its look (<see cref="DoorwayStyles.Behind"/>); a Random Game puts in the looks it gives them. Null: not known.</summary>
    public string? DoorwayLooks { get; init; }
}
