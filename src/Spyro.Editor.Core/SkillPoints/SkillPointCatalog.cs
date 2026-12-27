namespace Spyro.Editor.Core.SkillPoints;

/// <summary>The skill points of the game's own levels: the editor's own challenges, in its own words.</summary>
public static class SkillPointCatalog
{
    /// <summary>What the hints call a foot: Spyro is about ten long.</summary>
    public const int UnitsPerFoot = 6;

    private static SkillPoint Beat(string name, string hint, int count, params int[] classes) => new(name, hint, SkillPointKind.Defeat) { Count = count, Classes = classes };
    private static SkillPoint Unhurt(string name, string hint, int count, params int[] classes) => Beat(name, hint, count, classes) with { Unhurt = true };
    private static SkillPoint Boss(string name, string who, int boss, int end = -1) => Unhurt(name, $"BEAT {who} WITHOUT A SCRATCH", 1, boss) with { EndState = end };
    private static SkillPoint Glide(string name, int feet) => new(name, $"GLIDE {feet} FEET IN ONE GO", SkillPointKind.Glide) { Distance = feet * UnitsPerFoot };
    private static SkillPoint Only(string name, string what, int count) => new(name, what + " AND NOTHING ELSE", SkillPointKind.Flight) { Only = count };

    /// <summary>By level number. The flights' counts: Sunny barrels, arches, planes, chests; Night rings, chests, arches, lights;
    /// Crystal rings, arches, planes, chests; Wild boats, arches, planes, chests; Icy lights, chests, barrels, copters.</summary>
    public static IReadOnlyDictionary<int, SkillPoint> Original { get; } = new Dictionary<int, SkillPoint>
    {
        [10] = Beat("COUNTING SHEEP", "TOAST 5 SHEEP IN A ROW", 5, 10) with { Seconds = 10 },
        [11] = Glide("KING OF THE HILL", 200),
        [12] = Unhurt("LIGHTS OUT", "BEAT ALL 16 GNORCS UNHURT", 16, 165, 115, 166),
        [13] = Unhurt("NO MORE BULL", "BEAT ALL BULLS AND MATADORS UNHURT", 10, 23, 395),
        [14] = Boss("PERFECT TOAST", "TOASTY", 314, 98),
        [15] = Only("SHORT FUSE", "ALL THE BARRELS", 0),
        [20] = Unhurt("NO SURRENDER", "BEAT ALL 16 GNORCS UNHURT", 16, 216, 214),
        [21] = Glide("CANYON CRUISER", 250),
        [22] = Unhurt("BIRDS OF A FEATHER", "BEAT ALL 7 VULTURES UNHURT", 7, 230),
        [23] = Beat("BATS ALL FOLKS!", "CATCH 16 BATS IN ONE VISIT", 16, 213),
        [24] = Boss("CLEAN BILL OF HEALTH", "DOCTOR SHEMP", 371),
        [25] = new("NIGHT OWL", "HIT ALL 32 THINGS IN ONE FLIGHT", SkillPointKind.Flight),
        [30] = Beat("DRUID DROPOUTS", "BEAT ALL 20 DRUIDS", 20, 271, 270),
        [31] = Unhurt("BEAST FEAST", "BEAT ALL 10 BEASTS UNHURT", 10, 253),
        [32] = Beat("ARACHNOPHOBIA", "BEAT ALL 5 METAL SPIDERS", 5, 305),
        [33] = Unhurt("SNOW DAY", "BEAT ALL 10 SNOW GNORCS UNHURT", 10, 66),
        [34] = Boss("CALM WEATHER", "BLOWHARD", 495, 7),
        [35] = Only("DOGFIGHT", "ALL THE PLANES", 2),
        [40] = Beat("FRIED CHICKEN", "TOAST ALL 8 CHICKENS", 8, 466),
        [41] = Unhurt("SHORT CIRCUIT", "BEAT ALL 9 ELECTRO GNORCS UNHURT", 9, 461),
        [42] = Unhurt("WEED KILLER", "BEAT ALL 9 HUNGRY PLANTS UNHURT", 9, 476),
        [43] = Unhurt("MONKEY BUSINESS", "BEAT ALL 11 BANANA BOYS UNHURT", 11, 100),
        [44] = Unhurt("HEAVY LIFTING", "BEAT ALL 11 STRONGARMS UNHURT", 11, 170),       // Metalhead himself doesn't come back once beaten
        [45] = Only("MAN OVERBOARD!", "ALL THE BOATS", 0),
        [50] = Beat("WAKE UP CALL", "BEAT ALL 18 MONKS", 18, 92, 130),
        [51] = Beat("BAD DOGS", "BEAT ALL 30 DEVIL DOGS", 30, 50, 51),
        [52] = Beat("UP AND AWAY", "BEAT ALL 9 BALLOON GNORCS", 9, 298),                    // the fairies he freed stay free
        [53] = Beat("TIN CAN ALLEY", "BEAT ALL 25 TIN SOLDIERS", 25, 203),
        [54] = Boss("JACK OUT OF THE BOX", "JACQUES", 150),
        [55] = Only("NO FLY ZONE", "ALL THE COPTERS", 3),
        [60] = Beat("RAT RACE", "TOAST 3 RATS IN A ROW", 3, 236) with { Seconds = 10 },
        [61] = Unhurt("BARREL OF LAUGHS", "BEAT ALL 10 BARREL THROWERS UNHURT", 10, 201),
        [62] = Unhurt("CEASE FIRE", "BEAT ALL 13 MACHINE GUNNERS UNHURT", 13, 145),
        [63] = Boss("NOT SO GNASTY", "GNASTY GNORC", 161, 8),
        [64] = Beat("STOP THIEF!", "CATCH BOTH KEY THIEVES IN A ROW", 2, 179) with { Seconds = 30 },
    };
}
