namespace Spyro.Editor.Core.Generation;

/// <summary>The buildings of the three games' levels that were looked at one by one (drawn from the user's own discs,
/// 2026-11-21, front and back) and found whole and free-standing: houses, huts, towers, castle pieces, temples, arches,
/// big statues and pillars, and Year of the Dragon's trees, pines and rocks. Named as <see cref="SceneryReview.Pieces"/>
/// are: by game, level and where the piece's foot stands there (editor units, within two). Big: cut as a building
/// (<see cref="CutRules.Structures"/>); otherwise among the small pieces. Faces: the piece's face count where another piece
/// shares its foot (0: any). Left out on purpose: roofs without walls, walls of courtyards, the levels' doorway arches into
/// other areas, ship masts, rope bridges, the box rooms of Year of the Dragon's character levels, anything too tall
/// (over 1,300 units) or too wide to stand in a random level's room.</summary>
internal static partial class SceneryReview
{
    private const SceneryGame S3 = SceneryGame.YearOfTheDragon;

    internal static readonly (SceneryGame Game, string Level, int X, int Y, SceneryKind Kind, SceneryLook Look, bool Big, int Faces)[] Buildings =
    [
        (S1, "artisans", 5312, 1467, SceneryKind.Castle, SceneryLook.None, true, 0), // s1:artisans:b5
        (S1, "artisans", 4963, 4760, SceneryKind.Castle, SceneryLook.None, true, 0), // s1:artisans:b9
        (S1, "darkpassage", 3312, 3974, SceneryKind.Tower, SceneryLook.None, true, 0), // s1:darkpassage:b3
        (S1, "drycanyon", 7020, 5517, SceneryKind.Castle, SceneryLook.None, true, 0), // s1:drycanyon:b0
        (S1, "drycanyon", 9542, 3035, SceneryKind.Castle, SceneryLook.None, true, 0), // s1:drycanyon:b2
        (S1, "magiccrafters", 7897, 4229, SceneryKind.Statue, SceneryLook.Castle, true, 0), // s1:magiccrafters:b2
        (S1, "magiccrafters", 3647, 1019, SceneryKind.Statue, SceneryLook.Castle, true, 0), // s1:magiccrafters:b3
        (S1, "mistybog", 8816, 7717, SceneryKind.Castle, SceneryLook.None, true, 0), // s1:mistybog:b4
        (S1, "nightflight", 8760, 6285, SceneryKind.Statue, SceneryLook.None, true, 0), // s1:nightflight:b1
        (S1, "nightflight", 10507, 7962, SceneryKind.House, SceneryLook.None, true, 0), // s1:nightflight:b2
        (S1, "nightflight", 8456, 9834, SceneryKind.Temple, SceneryLook.None, true, 0), // s1:nightflight:b3
        (S1, "nightflight", 9128, 9527, SceneryKind.Castle, SceneryLook.None, true, 0), // s1:nightflight:b4
        (S1, "peacekeepers", 7495, 6368, SceneryKind.Castle, SceneryLook.None, true, 0), // s1:peacekeepers:b1
        (S1, "sunnyflight", 8591, 8571, SceneryKind.Statue, SceneryLook.None, true, 0), // s1:sunnyflight:b1
        (S1, "sunnyflight", 6424, 9275, SceneryKind.Arch, SceneryLook.None, true, 0), // s1:sunnyflight:b3
        (S1, "sunnyflight", 5348, 9690, SceneryKind.Tower, SceneryLook.None, true, 0), // s1:sunnyflight:b5
        (S1, "sunnyflight", 11970, 9940, SceneryKind.Tower, SceneryLook.None, true, 0), // s1:sunnyflight:b7
        (S1, "sunnyflight", 9627, 11223, SceneryKind.Statue, SceneryLook.None, true, 0), // s1:sunnyflight:b8
        (S1, "terracevillage", 3332, 6161, SceneryKind.Castle, SceneryLook.None, true, 0), // s1:terracevillage:b1
        (S1, "townsquare", 5925, 6866, SceneryKind.Castle, SceneryLook.None, true, 0), // s1:townsquare:b0
        (S1, "townsquare", 8676, 8820, SceneryKind.Tower, SceneryLook.None, true, 0), // s1:townsquare:b3
        (S2, "Aquaria Towers", 4399, 3465, SceneryKind.Tower, SceneryLook.None, true, 0), // s2:05:b3
        (S2, "Aquaria Towers", 4680, 4329, SceneryKind.Tower, SceneryLook.None, true, 0), // s2:05:b4
        (S2, "Autumn Plains", 7043, 5851, SceneryKind.Temple, SceneryLook.None, true, 0), // s2:09:b0
        (S2, "Breeze Harbor", 6451, 1183, SceneryKind.Temple, SceneryLook.None, true, 0), // s2:12:b1
        (S2, "Cloud Temples", 1904, 4031, SceneryKind.Temple, SceneryLook.None, true, 0), // s2:23:b0
        (S2, "Cloud Temples", 6336, 2360, SceneryKind.Temple, SceneryLook.None, true, 0), // s2:23:b2
        (S2, "Colossus", 5291, 3850, SceneryKind.Castle, SceneryLook.None, true, 0), // s2:03:b0
        (S2, "Colossus", 8852, 4740, SceneryKind.Castle, SceneryLook.None, true, 0), // s2:03:b1
        (S2, "Colossus", 5822, 3768, SceneryKind.Castle, SceneryLook.None, true, 0), // s2:03:b7
        (S2, "Colossus", 6596, 7227, SceneryKind.Arch, SceneryLook.None, true, 0), // s2:03:b8
        (S2, "Crystal Glacier", 2406, 2051, SceneryKind.Temple, SceneryLook.None, true, 0), // s2:11:b0
        (S2, "Crystal Glacier", 2803, 3830, SceneryKind.Temple, SceneryLook.None, true, 0), // s2:11:b1
        (S2, "Dragon Shores", 5279, 3331, SceneryKind.Statue, SceneryLook.None, true, 0), // s2:27:b0
        (S2, "Dragon Shores", 6660, 3429, SceneryKind.Statue, SceneryLook.None, true, 0), // s2:27:b1
        (S2, "Fracture Hills", 8214, 3313, SceneryKind.Temple, SceneryLook.None, true, 0), // s2:18:b4
        (S2, "Fracture Hills", 6882, 9671, SceneryKind.House, SceneryLook.None, true, 0), // s2:18:b5
        (S2, "Glimmer", 3000, 3254, SceneryKind.Temple, SceneryLook.None, true, 0), // s2:01:b1
        (S2, "Glimmer", 5025, 6857, SceneryKind.Temple, SceneryLook.None, true, 0), // s2:01:b3
        (S2, "Idol Springs", 7021, 3365, SceneryKind.Temple, SceneryLook.None, true, 0), // s2:02:b0
        (S2, "Metro Speedway", 7872, 6016, SceneryKind.Arch, SceneryLook.None, true, 0), // s2:14:b3
        (S2, "Metropolis", 6844, 6282, SceneryKind.Tower, SceneryLook.None, true, 0), // s2:26:b4
        (S2, "Mystic Marsh", 2946, 3584, SceneryKind.Temple, SceneryLook.None, true, 0), // s2:22:b3
        (S2, "Mystic Marsh", 3470, 2096, SceneryKind.Hut, SceneryLook.None, true, 0), // s2:22:b5
        (S2, "Robotica Farms", 2634, 2426, SceneryKind.House, SceneryLook.None, true, 0), // s2:25:b8
        (S2, "Scorch", 8068, 3155, SceneryKind.Temple, SceneryLook.None, true, 0), // s2:15:b2
        (S2, "Skelos Badlands", 3453, 7245, SceneryKind.Temple, SceneryLook.None, true, 0), // s2:10:b4
        (S2, "Winter Tundra", 5165, 5687, SceneryKind.Temple, SceneryLook.None, true, 0), // s2:21:b6
        (S2, "Zephyr", 8148, 3914, SceneryKind.Castle, SceneryLook.None, true, 0), // s2:13:b4
        (S3, "Cloud Spires", 2939, 4478, SceneryKind.Statue, SceneryLook.None, true, 0), // s3:02:b2
        (S3, "Crystal Islands", 6908, 6449, SceneryKind.Tower, SceneryLook.None, true, 0), // s3:28:b2
        (S3, "Dino Mines", 3608, 3436, SceneryKind.House, SceneryLook.None, true, 0), // s3:31:b1
        (S3, "Dino Mines", 2788, 2903, SceneryKind.House, SceneryLook.None, true, 0), // s3:31:b2
        (S3, "Dino Mines", 6528, 2578, SceneryKind.Tower, SceneryLook.None, true, 0), // s3:31:b6
        (S3, "Enchanted Towers", 4388, 1491, SceneryKind.House, SceneryLook.None, true, 0), // s3:11:b0
        (S3, "Enchanted Towers", 5234, 4820, SceneryKind.Tower, SceneryLook.None, true, 0), // s3:11:b1
        (S3, "Enchanted Towers", 4431, 1437, SceneryKind.Temple, SceneryLook.None, true, 0), // s3:11:b2
        (S3, "Enchanted Towers", 2220, 2938, SceneryKind.Temple, SceneryLook.None, true, 0), // s3:11:b3
        (S3, "Evening Lake Home", 3005, 3330, SceneryKind.Arch, SceneryLook.None, true, 0), // s3:18:b13
        (S3, "Evening Lake Home", 2741, 4096, SceneryKind.Tower, SceneryLook.None, true, 0), // s3:18:b6
        (S3, "Fireworks Factory", 4423, 3520, SceneryKind.Castle, SceneryLook.None, true, 0), // s3:21:b1
        (S3, "Fireworks Factory", 2270, 5889, SceneryKind.Temple, SceneryLook.None, true, 0), // s3:21:b8
        (S3, "Icy Peak", 5105, 3740, SceneryKind.Tower, SceneryLook.None, true, 0), // s3:10:b3
        (S3, "Midnight Mountain Home", 2078, 2664, SceneryKind.Temple, SceneryLook.None, true, 0), // s3:27:b0
        (S3, "Seashell Shore", 3644, 4962, SceneryKind.Tower, SceneryLook.None, true, 0), // s3:04:b0
        (S3, "Seashell Shore", 3348, 4811, SceneryKind.Hut, SceneryLook.None, true, 0), // s3:04:b1
        (S3, "Seashell Shore", 5496, 2979, SceneryKind.Hut, SceneryLook.None, true, 0), // s3:04:b14
        (S3, "Seashell Shore", 4312, 2832, SceneryKind.Temple, SceneryLook.None, true, 0), // s3:04:b2
        (S3, "Seashell Shore", 7874, 5371, SceneryKind.Statue, SceneryLook.Castle, true, 0), // s3:04:b6
        (S3, "Seashell Shore", 7285, 5992, SceneryKind.Statue, SceneryLook.Castle, true, 0), // s3:04:b7
        (S3, "Sgt. Byrd's Base", 3407, 2879, SceneryKind.Castle, SceneryLook.None, true, 0), // s3:15:b4
        (S1, "alpineridge", 9014, 3691, SceneryKind.Tower, SceneryLook.None, false, 0), // s1:alpineridge:0
        (S1, "artisans", 8850, 3579, SceneryKind.Tower, SceneryLook.None, false, 0), // s1:artisans:11
        (S1, "artisans", 8652, 3243, SceneryKind.Tower, SceneryLook.None, false, 0), // s1:artisans:12
        (S1, "artisans", 4912, 1516, SceneryKind.Tower, SceneryLook.None, false, 0), // s1:artisans:2
        (S1, "artisans", 8840, 2875, SceneryKind.Tower, SceneryLook.None, false, 0), // s1:artisans:3
        (S1, "artisans", 5712, 1516, SceneryKind.Tower, SceneryLook.None, false, 0), // s1:artisans:5
        (S1, "artisans", 8629, 3700, SceneryKind.Tower, SceneryLook.None, false, 0), // s1:artisans:7
        (S1, "clifftown", 10091, 7168, SceneryKind.Tower, SceneryLook.None, false, 0), // s1:clifftown:6
        (S1, "darkpassage", 6515, 4588, SceneryKind.Tower, SceneryLook.None, false, 0), // s1:darkpassage:27
        (S1, "doctorshemp", 3206, 3810, SceneryKind.Tower, SceneryLook.None, false, 0), // s1:doctorshemp:0
        (S1, "doctorshemp", 4168, 5650, SceneryKind.Arch, SceneryLook.None, false, 0), // s1:doctorshemp:13
        (S1, "doctorshemp", 2380, 1900, SceneryKind.Castle, SceneryLook.None, false, 0), // s1:doctorshemp:3
        (S1, "doctorshemp", 3323, 5444, SceneryKind.Tower, SceneryLook.None, false, 0), // s1:doctorshemp:8
        (S1, "dreamweavers", 4480, 4240, SceneryKind.Arch, SceneryLook.None, false, 0), // s1:dreamweavers:11
        (S1, "dreamweavers", 973, 2162, SceneryKind.Arch, SceneryLook.None, false, 0), // s1:dreamweavers:14
        (S1, "drycanyon", 10900, 6985, SceneryKind.Tower, SceneryLook.None, false, 0), // s1:drycanyon:1
        (S1, "drycanyon", 9050, 8156, SceneryKind.Tower, SceneryLook.None, false, 0), // s1:drycanyon:8
        (S1, "gnastysworld", 5429, 4559, SceneryKind.Castle, SceneryLook.None, false, 0), // s1:gnastysworld:0
        (S1, "gnorccove", 4600, 4902, SceneryKind.Tower, SceneryLook.None, false, 0), // s1:gnorccove:7
        (S1, "icecavern", 3292, 6056, SceneryKind.Tower, SceneryLook.None, false, 0), // s1:icecavern:0
        (S1, "icyflight", 5546, 3211, SceneryKind.Arch, SceneryLook.None, false, 0), // s1:icyflight:2
        (S1, "loftycastle", 2033, 2826, SceneryKind.Tower, SceneryLook.None, false, 0), // s1:loftycastle:4
        (S1, "magiccrafters", 4654, 2039, SceneryKind.Arch, SceneryLook.None, false, 0), // s1:magiccrafters:17
        (S1, "magiccrafters", 8020, 3392, SceneryKind.Arch, SceneryLook.None, false, 0), // s1:magiccrafters:18
        (S1, "metalhead", 2901, 6361, SceneryKind.Hut, SceneryLook.None, false, 0), // s1:metalhead:16
        (S1, "metalhead", 2625, 6362, SceneryKind.Arch, SceneryLook.None, false, 0), // s1:metalhead:26
        (S1, "metalhead", 1698, 5648, SceneryKind.Arch, SceneryLook.None, false, 0), // s1:metalhead:3
        (S1, "metalhead", 5069, 3177, SceneryKind.Arch, SceneryLook.None, false, 0), // s1:metalhead:6
        (S1, "mistybog", 5784, 9152, SceneryKind.Arch, SceneryLook.None, false, 0), // s1:mistybog:4
        (S1, "nightflight", 12156, 7804, SceneryKind.Tower, SceneryLook.None, false, 0), // s1:nightflight:0
        (S1, "nightflight", 9614, 4373, SceneryKind.Crystal, SceneryLook.None, false, 0), // s1:nightflight:23
        (S1, "nightflight", 7243, 5821, SceneryKind.Crystal, SceneryLook.None, false, 0), // s1:nightflight:25
        (S1, "nightflight", 8850, 9076, SceneryKind.Tower, SceneryLook.None, false, 0), // s1:nightflight:3
        (S1, "nightflight", 11519, 9739, SceneryKind.Tower, SceneryLook.None, false, 0), // s1:nightflight:4
        (S1, "nightflight", 9822, 8193, SceneryKind.Tower, SceneryLook.None, false, 0), // s1:nightflight:8
        (S1, "peacekeepers", 3604, 8518, SceneryKind.Tower, SceneryLook.None, false, 0), // s1:peacekeepers:11
        (S1, "peacekeepers", 2412, 6832, SceneryKind.Tower, SceneryLook.None, false, 0), // s1:peacekeepers:12
        (S1, "peacekeepers", 2379, 8222, SceneryKind.Tower, SceneryLook.None, false, 0), // s1:peacekeepers:15
        (S1, "stonehill", 12917, 9393, SceneryKind.Tower, SceneryLook.None, false, 0), // s1:stonehill:17
        (S1, "stonehill", 11172, 8419, SceneryKind.Tower, SceneryLook.None, false, 0), // s1:stonehill:22
        (S1, "stonehill", 7426, 9600, SceneryKind.Tower, SceneryLook.None, false, 0), // s1:stonehill:24
        (S1, "sunnyflight", 10202, 7077, SceneryKind.Crystal, SceneryLook.None, false, 0), // s1:sunnyflight:0
        (S1, "sunnyflight", 4439, 5371, SceneryKind.Tower, SceneryLook.None, false, 0), // s1:sunnyflight:12
        (S1, "sunnyflight", 6862, 9520, SceneryKind.Crystal, SceneryLook.None, false, 0), // s1:sunnyflight:13
        (S1, "sunnyflight", 6972, 7090, SceneryKind.Crystal, SceneryLook.None, false, 0), // s1:sunnyflight:14
        (S1, "sunnyflight", 7172, 9237, SceneryKind.Crystal, SceneryLook.None, false, 0), // s1:sunnyflight:27
        (S1, "sunnyflight", 6139, 8600, SceneryKind.Crystal, SceneryLook.None, false, 0), // s1:sunnyflight:28
        (S1, "terracevillage", 3660, 7302, SceneryKind.Castle, SceneryLook.None, false, 0), // s1:terracevillage:1
        (S1, "toasty", 5367, 6258, SceneryKind.Tower, SceneryLook.None, false, 0), // s1:toasty:3
        (S1, "townsquare", 7500, 6584, SceneryKind.Tower, SceneryLook.None, false, 0), // s1:townsquare:1
        (S1, "townsquare", 7431, 9866, SceneryKind.Tower, SceneryLook.None, false, 0), // s1:townsquare:8
        (S1, "treetops", 7519, 4661, SceneryKind.Arch, SceneryLook.None, false, 0), // s1:treetops:0
        (S1, "treetops", 5315, 4637, SceneryKind.Hut, SceneryLook.None, false, 0), // s1:treetops:16
        (S1, "treetops", 4811, 3949, SceneryKind.Hut, SceneryLook.None, false, 0), // s1:treetops:19
        (S1, "treetops", 11322, 7356, SceneryKind.Hut, SceneryLook.None, false, 0), // s1:treetops:20
        (S1, "treetops", 6676, 3012, SceneryKind.Statue, SceneryLook.Castle, false, 0), // s1:treetops:26
        (S1, "treetops", 4953, 7656, SceneryKind.Statue, SceneryLook.Castle, false, 0), // s1:treetops:30
        (S1, "treetops", 9176, 2343, SceneryKind.Arch, SceneryLook.None, false, 0), // s1:treetops:4
        (S1, "twilightharbor", 3837, 5182, SceneryKind.Tower, SceneryLook.None, false, 0), // s1:twilightharbor:12
        (S2, "Aquaria Towers", 5212, 4124, SceneryKind.Tower, SceneryLook.None, false, 0), // s2:05:12
        (S2, "Aquaria Towers", 3692, 4126, SceneryKind.Tower, SceneryLook.None, false, 0), // s2:05:13
        (S2, "Autumn Plains", 5899, 6566, SceneryKind.Arch, SceneryLook.None, false, 0), // s2:09:21
        (S2, "Autumn Plains", 6574, 10647, SceneryKind.Tower, SceneryLook.None, false, 0), // s2:09:4
        (S2, "Breeze Harbor", 5466, 1313, SceneryKind.Hut, SceneryLook.None, false, 0), // s2:12:8
        (S2, "Canyon Speedway", 6363, 2600, SceneryKind.Castle, SceneryLook.None, false, 0), // s2:24:1
        (S2, "Canyon Speedway", 1700, 3718, SceneryKind.Castle, SceneryLook.None, false, 0), // s2:24:3
        (S2, "Canyon Speedway", 2844, 2034, SceneryKind.Castle, SceneryLook.None, false, 0), // s2:24:4
        (S2, "Crystal Glacier", 4034, 928, SceneryKind.Temple, SceneryLook.None, false, 0), // s2:11:2
        (S2, "Dragon Shores", 5722, 8440, SceneryKind.Tower, SceneryLook.None, false, 0), // s2:27:24
        (S2, "Fracture Hills", 10134, 5264, SceneryKind.Hut, SceneryLook.None, false, 0), // s2:18:22
        (S2, "Fracture Hills", 10134, 5664, SceneryKind.Hut, SceneryLook.None, false, 0), // s2:18:23
        (S2, "Fracture Hills", 9814, 9440, SceneryKind.Hut, SceneryLook.None, false, 0), // s2:18:8
        (S2, "Glimmer", 5176, 8020, SceneryKind.House, SceneryLook.None, false, 0), // s2:01:8
        (S2, "Idol Springs", 1896, 3471, SceneryKind.Statue, SceneryLook.None, false, 0), // s2:02:16
        (S2, "Idol Springs", 7677, 4953, SceneryKind.Statue, SceneryLook.None, false, 0), // s2:02:2
        (S2, "Idol Springs", 5818, 5001, SceneryKind.Statue, SceneryLook.Castle, false, 0), // s2:02:27
        (S2, "Magma Cone", 5089, 5809, SceneryKind.Hut, SceneryLook.None, false, 0), // s2:17:11
        (S2, "Magma Cone", 2553, 4553, SceneryKind.Hut, SceneryLook.None, false, 0), // s2:17:18
        (S2, "Magma Cone", 3263, 7632, SceneryKind.Hut, SceneryLook.None, false, 0), // s2:17:9
        (S2, "Metropolis", 4944, 6688, SceneryKind.Tower, SceneryLook.None, false, 0), // s2:26:13
        (S2, "Metropolis", 6844, 6282, SceneryKind.Statue, SceneryLook.Castle, false, 0), // s2:26:22
        (S2, "Metropolis", 6046, 7355, SceneryKind.Tower, SceneryLook.None, false, 0), // s2:26:9
        (S2, "Mystic Marsh", 3848, 3072, SceneryKind.Hut, SceneryLook.None, false, 0), // s2:22:12
        (S2, "Robotica Farms", 1631, 2232, SceneryKind.House, SceneryLook.None, false, 0), // s2:25:1
        (S2, "Robotica Farms", 4054, 5157, SceneryKind.House, SceneryLook.None, false, 0), // s2:25:13
        (S2, "Robotica Farms", 3090, 6111, SceneryKind.Tower, SceneryLook.None, false, 0), // s2:25:15
        (S2, "Robotica Farms", 5017, 3339, SceneryKind.Tower, SceneryLook.None, false, 0), // s2:25:20
        (S2, "Robotica Farms", 5126, 2046, SceneryKind.House, SceneryLook.None, false, 0), // s2:25:21
        (S2, "Shady Oasis", 1702, 5185, SceneryKind.Statue, SceneryLook.Castle, false, 0), // s2:16:18
        (S2, "Shady Oasis", 894, 5575, SceneryKind.Arch, SceneryLook.None, false, 0), // s2:16:19
        (S2, "Shady Oasis", 1216, 4358, SceneryKind.Statue, SceneryLook.Castle, false, 0), // s2:16:21
        (S2, "Shady Oasis", 1904, 3530, SceneryKind.Statue, SceneryLook.Castle, false, 0), // s2:16:22
        (S2, "Shady Oasis", 3556, 3978, SceneryKind.Statue, SceneryLook.Castle, false, 0), // s2:16:26
        (S2, "Skelos Badlands", 3801, 2575, SceneryKind.Hut, SceneryLook.None, false, 0), // s2:10:3
        (S2, "Skelos Badlands", 3060, 6106, SceneryKind.Hut, SceneryLook.None, false, 0), // s2:10:7
        (S2, "Winter Tundra", 5331, 4007, SceneryKind.Arch, SceneryLook.None, false, 0), // s2:21:1
        (S2, "Winter Tundra", 4531, 5105, SceneryKind.Arch, SceneryLook.None, false, 0), // s2:21:12
        (S2, "Winter Tundra", 3712, 4864, SceneryKind.Arch, SceneryLook.None, false, 0), // s2:21:5
        (S2, "Winter Tundra", 3625, 4135, SceneryKind.Arch, SceneryLook.None, false, 0), // s2:21:9
        (S3, "Agent 9's Lab", 7354, 5353, SceneryKind.Hut, SceneryLook.None, false, 0), // s3:33:0
        (S3, "Agent 9's Lab", 6818, 5995, SceneryKind.Hut, SceneryLook.None, false, 0), // s3:33:15
        (S3, "Agent 9's Lab", 6310, 6972, SceneryKind.Hut, SceneryLook.None, false, 0), // s3:33:5
        (S3, "Bamboo Terrace", 6420, 2256, SceneryKind.Rock, SceneryLook.None, false, 0), // s3:13:1
        (S3, "Bamboo Terrace", 2432, 3749, SceneryKind.House, SceneryLook.None, false, 0), // s3:13:2
        (S3, "Bamboo Terrace", 5129, 5995, SceneryKind.House, SceneryLook.None, false, 0), // s3:13:21
        (S3, "Bentley's Outpost", 1764, 3896, SceneryKind.Pine, SceneryLook.None, false, 0), // s3:24:12
        (S3, "Bentley's Outpost", 1655, 3070, SceneryKind.Pine, SceneryLook.None, false, 0), // s3:24:13
        (S3, "Bentley's Outpost", 3102, 3399, SceneryKind.Arch, SceneryLook.None, false, 0), // s3:24:14
        (S3, "Bentley's Outpost", 2783, 3392, SceneryKind.Arch, SceneryLook.None, false, 0), // s3:24:15
        (S3, "Bentley's Outpost", 1496, 3387, SceneryKind.Arch, SceneryLook.None, false, 0), // s3:24:17
        (S3, "Charmed Ridge", 9290, 4356, SceneryKind.Tower, SceneryLook.None, false, 0), // s3:22:0
        (S3, "Cloud Spires", 4236, 2764, SceneryKind.Temple, SceneryLook.None, false, 0), // s3:02:5
        (S3, "Crawdad Farm", 1421, 5207, SceneryKind.Tree, SceneryLook.None, false, 0), // s3:08:11
        (S3, "Crawdad Farm", 2237, 5653, SceneryKind.Tree, SceneryLook.None, false, 0), // s3:08:13
        (S3, "Crawdad Farm", 3177, 4854, SceneryKind.Tree, SceneryLook.None, false, 0), // s3:08:15
        (S3, "Crawdad Farm", 1462, 5947, SceneryKind.Tree, SceneryLook.None, false, 0), // s3:08:16
        (S3, "Crawdad Farm", 4354, 7486, SceneryKind.Tree, SceneryLook.None, false, 0), // s3:08:17
        (S3, "Crawdad Farm", 3643, 6386, SceneryKind.Tree, SceneryLook.None, false, 0), // s3:08:7
        (S3, "Crawdad Farm", 3440, 3796, SceneryKind.Tree, SceneryLook.None, false, 0), // s3:08:9
        (S3, "Desert Ruins", 2918, 4967, SceneryKind.Statue, SceneryLook.Castle, false, 0), // s3:29:0
        (S3, "Desert Ruins", 2704, 4722, SceneryKind.Statue, SceneryLook.Castle, false, 0), // s3:29:1
        (S3, "Desert Ruins", 7656, 2354, SceneryKind.Statue, SceneryLook.Castle, false, 0), // s3:29:16
        (S3, "Desert Ruins", 6003, 1554, SceneryKind.Statue, SceneryLook.Castle, false, 0), // s3:29:3
        (S3, "Desert Ruins", 6782, 3008, SceneryKind.Statue, SceneryLook.Castle, false, 0), // s3:29:4
        (S3, "Dino Mines", 5931, 3669, SceneryKind.Hut, SceneryLook.None, false, 0), // s3:31:0
        (S3, "Enchanted Towers", 2472, 1723, SceneryKind.Hut, SceneryLook.None, false, 0), // s3:11:12
        (S3, "Fireworks Factory", 3935, 2235, SceneryKind.Temple, SceneryLook.None, false, 0), // s3:21:3
        (S3, "Frozen Altars", 4544, 4800, SceneryKind.Temple, SceneryLook.None, false, 0), // s3:19:11
        (S3, "Frozen Altars", 4518, 6592, SceneryKind.Temple, SceneryLook.None, false, 0), // s3:19:12
        (S3, "Frozen Altars", 4479, 2952, SceneryKind.Statue, SceneryLook.Castle, false, 0), // s3:19:15
        (S3, "Frozen Altars", 4552, 6594, SceneryKind.Statue, SceneryLook.Castle, false, 0), // s3:19:5
        (S3, "Haunted Tomb", 3444, 5671, SceneryKind.Hut, SceneryLook.None, false, 0), // s3:30:0
        (S3, "Haunted Tomb", 2684, 1565, SceneryKind.Statue, SceneryLook.Castle, false, 0), // s3:30:7
        (S3, "Midday Garden Home", 1088, 3072, SceneryKind.Arch, SceneryLook.None, false, 0), // s3:09:15
        (S3, "Midday Garden Home", 2368, 1537, SceneryKind.Hut, SceneryLook.None, false, 62), // s3:09:16
        (S3, "Midday Garden Home", 3560, 3244, SceneryKind.Tower, SceneryLook.None, false, 0), // s3:09:2
        (S3, "Midday Garden Home", 5250, 2112, SceneryKind.Tree, SceneryLook.None, false, 0), // s3:09:3
        (S3, "Midday Garden Home", 3024, 3016, SceneryKind.Hut, SceneryLook.None, false, 0), // s3:09:6
        (S3, "Midnight Mountain Home", 2960, 5876, SceneryKind.Hut, SceneryLook.None, false, 0), // s3:27:12
        (S3, "Midnight Mountain Home", 4992, 6951, SceneryKind.House, SceneryLook.None, false, 0), // s3:27:14
        (S3, "Midnight Mountain Home", 1162, 4667, SceneryKind.Arch, SceneryLook.None, false, 0), // s3:27:4
        (S3, "Molten Crater", 3130, 2557, SceneryKind.Arch, SceneryLook.None, false, 0), // s3:03:13
        (S3, "Molten Crater", 4024, 6126, SceneryKind.DeadTree, SceneryLook.None, false, 0), // s3:03:14
        (S3, "Molten Crater", 1416, 6283, SceneryKind.Hut, SceneryLook.None, false, 0), // s3:03:17
        (S3, "Seashell Shore", 6139, 5546, SceneryKind.Hut, SceneryLook.None, false, 0), // s3:04:13
        (S3, "Seashell Shore", 7992, 4594, SceneryKind.Rock, SceneryLook.None, false, 0), // s3:04:17
        (S3, "Seashell Shore", 3970, 2312, SceneryKind.Rock, SceneryLook.None, false, 0), // s3:04:5
        (S3, "Sheila's Alp", 1664, 4352, SceneryKind.House, SceneryLook.None, false, 68), // s3:06:19
        (S3, "Spooky Swamp", 1326, 2222, SceneryKind.Tree, SceneryLook.None, false, 20), // s3:12:0
        (S3, "Spooky Swamp", 1735, 4822, SceneryKind.Tree, SceneryLook.None, false, 0), // s3:12:11
        (S3, "Spooky Swamp", 5204, 4644, SceneryKind.Tree, SceneryLook.None, false, 0), // s3:12:13
        (S3, "Spooky Swamp", 4415, 2746, SceneryKind.Tree, SceneryLook.None, false, 0), // s3:12:16
        (S3, "Starfish Reef", 4458, 3619, SceneryKind.Rock, SceneryLook.None, false, 0), // s3:26:2
        (S3, "Starfish Reef", 4416, 6144, SceneryKind.Rock, SceneryLook.None, false, 0), // s3:26:5
        (S3, "Starfish Reef", 3719, 3594, SceneryKind.Rock, SceneryLook.None, false, 0), // s3:26:6
        (S3, "Sunny Villa", 4672, 2240, SceneryKind.Statue, SceneryLook.Castle, false, 0), // s3:01:10
        (S3, "Sunny Villa", 2889, 4224, SceneryKind.Arch, SceneryLook.None, false, 0), // s3:01:13
        (S3, "Sunny Villa", 3232, 2080, SceneryKind.House, SceneryLook.None, false, 0), // s3:01:16
        (S3, "Sunny Villa", 4067, 5008, SceneryKind.Temple, SceneryLook.None, false, 0), // s3:01:22
        (S3, "Sunrise Spring Home", 2652, 3441, SceneryKind.Tree, SceneryLook.None, false, 0), // s3:00:0
        (S3, "Sunrise Spring Home", 4591, 2304, SceneryKind.Arch, SceneryLook.None, false, 0), // s3:00:12
        (S3, "Sunrise Spring Home", 6037, 2596, SceneryKind.Arch, SceneryLook.None, false, 0), // s3:00:14
        (S3, "Sunrise Spring Home", 2301, 4076, SceneryKind.Hut, SceneryLook.None, false, 0), // s3:00:3
        (S3, "Sunrise Spring Home", 1621, 3060, SceneryKind.Arch, SceneryLook.None, false, 0), // s3:00:4
        (S3, "Sunrise Spring Home", 2857, 2302, SceneryKind.Tree, SceneryLook.None, false, 0), // s3:00:6
    ];
}
