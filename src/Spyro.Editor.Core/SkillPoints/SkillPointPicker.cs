using System.Buffers.Binary;
using System.Text.RegularExpressions;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.SkillPoints;

/// <summary>A level's skill point for the level as the game will have it: the game's own level keeps the one written for it as
/// long as what it asks for is still there; a level made anew, or changed too much, gets one from what stands in it now.</summary>
public static partial class SkillPointPicker
{
    /// <summary>Enemies (Spyro the Dragon's classes) that a flame or a charge beats, each seen beaten in the game: the game puts
    /// them away. Those only a superflame beats are not here.</summary>
    public static IReadOnlySet<int> Foes { get; } = new HashSet<int>
    {
        // Artisans: gnorcs, rams, shepherds, bulls, matadors, Toasty's dogs
        114, 165, 115, 166, 121, 113, 23, 395, 335,
        // Peace Keepers: gunners, soldiers, vultures, snow gnorcs, snowballers
        186, 216, 214, 226, 230, 198, 211,
        // Magic Crafters: druids, wizards, beasts, snow gnorcs
        271, 270, 283, 253, 66,
        // Beast Makers: frogs, electro gnorcs, plants, banana boys, strongarms
        403, 461, 476, 100, 101, 170,
        // Dream Weavers: monks, dogs, puffers, balloon gnorcs
        92, 130, 50, 51, 62, 298,
        // Gnasty's World: dockworkers, barrel throwers, gunners
        200, 201, 145,
    };

    /// <summary>The small animals that give Sparx his butterflies.</summary>
    public static IReadOnlySet<int> Animals { get; } = new HashSet<int> { 10, 193, 213, 236, 238, 412, 413, 466 };

    /// <summary>What lies or stands where Spyro can get to it: gems and the chests he opens by himself.</summary>
    private static readonly HashSet<int> Treasure = [0x53, 0x54, 0x55, 0x56, 0x57, 0xC2, 0xC3];

    private const int FewestFoes = 4, FewestAnimals = 3, MostUnhurt = 18, FewestSteps = 150, SpotRadius = 90;

    // The editor's own names, by what is asked for.
    private static readonly string[] Fights =
    [
        "NOT A SCRATCH", "CLEAN SWEEP", "UNTOUCHABLE", "HOT STREAK", "NO CONTEST", "NERVES OF STEEL", "BORN TO BURN", "TOO HOT TO HANDLE",
        "FEARLESS FLAME", "DRAGON'S PRIDE", "SMOOTH SAILING", "SCALES OF JUSTICE", "HORNS OF PLENTY", "SMOKE AND FIRE", "WING AND A PRAYER", "TOP DRAGON",
        "HOME ON THE RAGE", "EASY DOES IT", "PEACE AND QUIET", "NOTHING BUT ASHES", "CAN'T TOUCH THIS TAIL", "COOL HEAD, HOT BREATH", "ALL FIRED UP", "FULL HOUSE",
        "BRAVE LITTLE DRAGON", "FULL STEAM AHEAD", "LAST ONE STANDING", "PURPLE THUNDER", "HEAT WAVE", "ON A ROLL", "SPOTLESS RECORD", "HOLD THE LINE",
        "BIG TROUBLE, TINY WINGS", "ROASTED AND TOASTED", "KEEP YOUR COOL", "NO REST FOR SPYRO",
    ];
    private static readonly string[] Hunts =
        ["SPARX'S LUNCH", "BUTTERFLY COLLECTOR", "SNACK TIME", "WILD AT HEART", "PEST CONTROL", "SMALL FRY", "BUFFET FOR ONE BUG", "HERE, LITTLE CRITTER", "DINNER BELL", "BARBECUE SEASON", "ANIMAL MAGNET", "SECOND HELPING"];
    private static readonly string[] Climbs =
        ["TOP OF THE WORLD", "HIGH HOPES", "HEAD IN THE CLOUDS", "WHAT A VIEW!", "PEAK CONDITION", "THE HIGH LIFE", "UP WE GO", "NO FEAR OF HEIGHTS", "LOOKOUT POINT", "HIGHER GROUND"];

    /// <summary>The names drawn as the game can (no commas).</summary>
    private static string Letters(string name) => name.Replace(",", "");

    /// <summary>The skill point of a level (<paramref name="level"/>: as the game will have it), or null when nothing in it makes
    /// one. <paramref name="original"/>: the game's own level (null for a level it doesn't have). <paramref name="kindOf"/>: which
    /// class of the game a class number of this level stands for (objects brought in from other levels get free numbers).
    /// <paramref name="used"/>: names taken by other levels.</summary>
    public static SkillPoint? For(int levelId, UniversalLevelData level, UniversalLevelData? original, Func<int, int> kindOf, ISet<string> used)
    {
        var rows = Rows(level);
        if (SkillPointCatalog.Original.TryGetValue(levelId, out var own) && original != null && Fitted(own, rows, Rows(original), SameGround(level, original)) is { } kept)
        { used.Add(kept.Name); return kept; }
        var foes = Most(rows, Foes, kindOf); var animals = Most(rows, Animals, kindOf);
        // Which one: from the level itself, so the same game always asks for the same.
        uint seed = (uint)levelId * 2654435761u;
        foreach (var r in rows) seed = (seed ^ (uint)(r.Class + r.X * 31 + r.Y * 17)) * 16777619u;
        string Name(string[] names)
        {
            for (int i = 0; i < names.Length; i++) { string n = Letters(names[(int)((seed >> 8) % (uint)names.Length + i) % names.Length]); if (used.Add(n)) return n; }
            return Letters(names[(int)((seed >> 8) % (uint)names.Length)]);
        }
        bool fight = foes.Count >= FewestFoes, hunt = animals.Count >= FewestAnimals;
        if (fight && (!hunt || seed % 4 != 0))
        {
            // Many of them are enough of a challenge without that. (A lost life starts the count again.)
            bool unhurt = foes.Count <= MostUnhurt;
            string how = unhurt ? "UNHURT" : "IN ONE LIFE";
            return new(Name(Fights), "BEAT EVERY ENEMY " + how, SkillPointKind.Defeat) { Classes = foes.Classes, Count = foes.Count, Unhurt = unhurt };
        }
        if (hunt)
            return new(Name(Hunts), "TOAST EVERY LITTLE ANIMAL", SkillPointKind.Defeat) { Classes = animals.Classes, Count = animals.Count };
        // Nobody to chase: the highest treasure marks a place Spyro can get to.
        var treasure = rows.Where(r => Treasure.Contains(kindOf(r.Class))).OrderByDescending(r => r.Z).ThenBy(r => r.X).ToList();
        if (treasure.Count >= 5 && treasure[0].Z - treasure[^1].Z >= FewestSteps)
            return new(Name(Climbs), "GO WHERE THE HIGHEST TREASURE WAS", SkillPointKind.Place) { Spot = (treasure[0].X, treasure[0].Y, treasure[0].Z), Radius = SpotRadius };
        return null;
    }

    /// <summary>The level's own skill point with the numbers of the level now; null when what it asks for is gone.</summary>
    public static SkillPoint? Fitted(SkillPoint own, IReadOnlyList<Row> now, IReadOnlyList<Row> before, bool sameGround)
    {
        if (own.Kind == SkillPointKind.Flight) return own;
        if (own.Kind != SkillPointKind.Defeat) return sameGround ? own : null;
        int Count(IReadOnlyList<Row> rows) => rows.Count(r => own.Classes.Contains(r.Class));
        int here = Count(now), were = Count(before);
        if (here == were) return own;
        // A few of many, or a boss: any that are left do.
        if (own.Count < were || own.EndState >= 0 || own.Count == 1) return here >= own.Count ? own : null;
        if (here < Math.Min(own.Count, FewestFoes) || own.Seconds > 0) return null;
        int count = Math.Min(here, SkillPoint.MaxCount);
        var hinted = own with { Count = count, Hint = Number().Replace(own.Hint, count.ToString(), 1) };
        return hinted.Problem() is null ? hinted : null;
    }

    /// <summary>The level's kinds of them, those there are most of first, and how many that makes (as many as can be counted).</summary>
    private static (IReadOnlyList<int> Classes, int Count) Most(IReadOnlyList<Row> rows, IReadOnlySet<int> kinds, Func<int, int> kindOf)
    {
        var groups = rows.Where(r => kinds.Contains(kindOf(r.Class))).GroupBy(r => r.Class).Select(g => (Class: g.Key, N: g.Count())).OrderByDescending(g => g.N).ThenBy(g => g.Class).ToList();
        var taken = groups.Take(SkillPoint.MaxClasses).ToList();
        return ([.. taken.Select(g => g.Class)], Math.Min(taken.Sum(g => g.N), SkillPoint.MaxCount));
    }

    public readonly record struct Row(int Class, int X, int Y, int Z);

    public static List<Row> Rows(UniversalLevelData level)
    {
        List<Row> rows = [];
        for (int i = 0, n = level.Scene().RowCount; i < n; i++)
        {
            byte[] r = level.Row(i);
            int At(int o) => BinaryPrimitives.ReadInt32LittleEndian(r.AsSpan(o)) / 16;
            rows.Add(new(BinaryPrimitives.ReadUInt16LittleEndian(r.AsSpan(0x36)), At(12), At(16), At(20)));
        }
        return rows;
    }

    /// <summary>Whether Spyro stands on the same ground: the levels' solid ground (the world's first part) is the same.</summary>
    internal static bool SameGround(UniversalLevelData a, UniversalLevelData b)
    {
        static ReadOnlySpan<byte> Ground(UniversalLevelData d) { var (at, length) = d.Subfiles()[1]; return d.Bytes.AsSpan(at, Math.Clamp(d.U32(at), 0, length)); }
        return Ground(a).SequenceEqual(Ground(b));
    }

    [GeneratedRegex(@"\d+")] private static partial Regex Number();
}
