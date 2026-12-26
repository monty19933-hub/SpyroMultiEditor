namespace Spyro.Editor.Core.Generation;

/// <summary>The places looked at one by one (cut out, seen from inside, from their openings and from above, and stood in made
/// levels, and left out where they looked torn, holed or plain): each a level and a point on its floor (<see cref="PlaceFinder"/> tells the room round it), what it is and what it
/// is called. Everything else about them is read from the player's own discs (<see cref="PlaceStore"/>).</summary>
internal static class PlaceTable
{
    /// <summary>Raised when a place or the way places are cut changes: the places kept on the player's machine are made again.</summary>
    public const int Version = 25;

    public static IReadOnlyList<PlaceDefinition> All { get; } =
    [
        new(SceneryGame.Spyro2, "Autumn Plains", "colonnade", [(6579, 9498, 1984)]) { Kind = PlaceKind.Hall },
        new(SceneryGame.Spyro2, "Autumn Plains", "palace corridor", [(5651, 10330, 1984)]) { Kind = PlaceKind.Hall },
        new(SceneryGame.Spyro2, "Cloud Temples", "temple terraces", [(6166, 3843, 1216)]) { Kind = PlaceKind.Court },
        new(SceneryGame.Spyro2, "Fracture Hills", "night garden", [(9877, 2733, 2198)]) { Kind = PlaceKind.Court },
        new(SceneryGame.Spyro2, "Fracture Hills", "stone circle", [(10069, 8845, 1961)]) { Kind = PlaceKind.Court },
        new(SceneryGame.Spyro2, "Glimmer", "garden rotunda", [(3228, 3503, 630)]) { Kind = PlaceKind.Court },
        new(SceneryGame.Spyro2, "Glimmer", "golden pavilion", [(4636, 7407, 576)]) { Kind = PlaceKind.Court },
        new(SceneryGame.Spyro2, "Robotica Farms", "farm bridge", [(3447, 5187, 464)]) { Kind = PlaceKind.Way },
        new(SceneryGame.Spyro2, "Scorch", "desert terrace", [(5914, 6002, 656)]) { Kind = PlaceKind.Court },
        new(SceneryGame.Spyro2, "Scorch", "palace square", [(7674, 3698, 832)]) { Kind = PlaceKind.Court },
        new(SceneryGame.Spyro2, "Scorch", "pillar court", [(7450, 2770, 832)]) { Kind = PlaceKind.Court },
        new(SceneryGame.Spyro2, "Shady Oasis", "arched gate", [(2320, 3040, 520)]) { Kind = PlaceKind.Way },
        new(SceneryGame.Spyro2, "Shady Oasis", "domed court", [(1360, 4640, 776)]) { Kind = PlaceKind.Court },
        new(SceneryGame.Spyro2, "Shady Oasis", "sun court", [(2768, 3744, 328)]) { Kind = PlaceKind.Court },
        new(SceneryGame.Spyro2, "Skelos Badlands", "bone yard", [(4841, 3991, 1632)]) { Kind = PlaceKind.Court },
        new(SceneryGame.Spyro2, "Skelos Badlands", "rib tunnel", [(8169, 6455, 1671)]) { Kind = PlaceKind.Way },
        new(SceneryGame.Spyro2, "Sunny Beach", "beach cliffs", [(6028, 3878, 1568)]) { Kind = PlaceKind.Court },
        new(SceneryGame.Spyro2, "Winter Tundra", "winter gate", [(4929, 3794, 2292)]) { Kind = PlaceKind.Court },
        new(SceneryGame.Spyro2, "Zephyr", "fortress yard", [(4261, 4023, 832)]) { Kind = PlaceKind.Court },
        new(SceneryGame.Spyro2, "Zephyr", "stone chamber", [(5797, 5335, 832)]) { Kind = PlaceKind.Hall },
        new(SceneryGame.SpyroTheDragon, "artisans", "walled garden", [(8272, 3624, 124)]) { Kind = PlaceKind.Court },
        new(SceneryGame.SpyroTheDragon, "clifftown", "square hall", [(9168, 2724, 960)]) { Kind = PlaceKind.Hall },
        new(SceneryGame.SpyroTheDragon, "darkhollow", "castle court", [(3544, 3063, 1104)]) { Kind = PlaceKind.Court },
        new(SceneryGame.SpyroTheDragon, "highcaves", "pillar cave", [(4124, 2928, 2620)]) { Kind = PlaceKind.Hall },
        new(SceneryGame.SpyroTheDragon, "highcaves", "temple court", [(9404, 3472, 2672)]) { Kind = PlaceKind.Court },
        new(SceneryGame.SpyroTheDragon, "icecavern", "frozen keep", [(4316, 2768, 1538)]) { Kind = PlaceKind.Court },
        new(SceneryGame.SpyroTheDragon, "icecavern", "great hall", [(6620, 2384, 1182)]) { Kind = PlaceKind.Hall },
        new(SceneryGame.SpyroTheDragon, "magiccrafters", "chequered hall", [(3724, 4863, 1600)]) { Kind = PlaceKind.Hall },
        new(SceneryGame.SpyroTheDragon, "metalhead", "arched court", [(2898, 6369, 193)]) { Kind = PlaceKind.Court },
        new(SceneryGame.SpyroTheDragon, "mistybog", "bog bank", [(8404, 8234, 717)]) { Kind = PlaceKind.Court },
        new(SceneryGame.SpyroTheDragon, "mistybog", "bog clearing", [(4020, 6026, 285)]) { Kind = PlaceKind.Court },
        new(SceneryGame.SpyroTheDragon, "stonehill", "round stone court", [(9936, 10384, 1081)]) { Kind = PlaceKind.Court },
        new(SceneryGame.SpyroTheDragon, "terracevillage", "palisade village", [(5520, 6176, 640)]) { Kind = PlaceKind.Court },
        new(SceneryGame.SpyroTheDragon, "terracevillage", "palisade", [(3184, 6368, 448)]) { Kind = PlaceKind.Court },
        new(SceneryGame.SpyroTheDragon, "toasty", "palace hall", [(5381, 6686, 1086)]) { Kind = PlaceKind.Hall },
        new(SceneryGame.SpyroTheDragon, "townsquare", "town court", [(6510, 6957, 608)]) { Kind = PlaceKind.Court },
        new(SceneryGame.SpyroTheDragon, "townsquare", "town gate", [(7406, 9421, 736)]) { Kind = PlaceKind.Court },
        new(SceneryGame.SpyroTheDragon, "twilightharbor", "iron tunnel", [(4793, 6941, 640)]) { Kind = PlaceKind.Way },
        new(SceneryGame.SpyroTheDragon, "wizardpeak", "crystal hall", [(4313, 3242, 1728)]) { Kind = PlaceKind.Hall },
        new(SceneryGame.SpyroTheDragon, "wizardpeak", "crystal tunnel", [(7833, 3978, 1023)]) { Kind = PlaceKind.Way },
        new(SceneryGame.YearOfTheDragon, "Bamboo Terrace", "bamboo pavilion", [(3357, 4801, 992)]) { Kind = PlaceKind.Way },
        new(SceneryGame.YearOfTheDragon, "Bamboo Terrace", "terrace gate", [(2941, 3937, 864)]) { Kind = PlaceKind.Court },
        new(SceneryGame.YearOfTheDragon, "Bentley's Outpost", "ice tunnel", [(4712, 2354, 746)]) { Kind = PlaceKind.Way },
        new(SceneryGame.YearOfTheDragon, "Charmed Ridge", "castle garden", [(7218, 5507, 1310)]) { Kind = PlaceKind.Court },
        new(SceneryGame.YearOfTheDragon, "Cloud Spires", "cloud chamber", [(4784, 4656, 576)]) { Kind = PlaceKind.Hall },
        new(SceneryGame.YearOfTheDragon, "Dino Mines", "wooden house", [(4759, 6310, 1376)]) { Kind = PlaceKind.Hall },
        new(SceneryGame.YearOfTheDragon, "Enchanted Towers", "crystal rotunda", [(4394, 1455, 1088)]) { Kind = PlaceKind.Hall },
        new(SceneryGame.YearOfTheDragon, "Fireworks Factory", "dragon hall", [(1072, 7098, 640)]) { Kind = PlaceKind.Hall },
        new(SceneryGame.YearOfTheDragon, "Fireworks Factory", "festival hall", [(5136, 3514, 800)]) { Kind = PlaceKind.Way },
        new(SceneryGame.YearOfTheDragon, "Haunted Tomb", "tomb court", [(5171, 6177, 1136)]) { Kind = PlaceKind.Court },
        new(SceneryGame.YearOfTheDragon, "Midday Garden Home", "garden house", [(4176, 1040, 448)]) { Kind = PlaceKind.Hall },
        new(SceneryGame.YearOfTheDragon, "Seashell Shore", "shell hall", [(5550, 2994, 1290)]) { Kind = PlaceKind.Hall },
        new(SceneryGame.YearOfTheDragon, "Sunny Villa", "arch garden", [(1454, 3887, 960)]) { Kind = PlaceKind.Way },
        new(SceneryGame.YearOfTheDragon, "Sunny Villa", "arch plaza", [(3982, 1455, 736)]) { Kind = PlaceKind.Court },
        new(SceneryGame.YearOfTheDragon, "Sunny Villa", "villa hall", [(3246, 3055, 1120)]) { Kind = PlaceKind.Hall },
        new(SceneryGame.YearOfTheDragon, "Sunny Villa", "villa road", [(4686, 4879, 896)]) { Kind = PlaceKind.Court },
    ];
}
