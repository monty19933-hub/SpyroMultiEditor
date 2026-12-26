using System.Text.Json;
using System.Text.Json.Serialization;
using Spyro.Editor.Core.Objectives;

namespace Spyro.Editor.Core.Generation;

/// <summary>What a place of the game is to a Random Game: an ordinary level (randomized by default), a homeworld (by
/// Random Homeworld, when asked), a boss's level, a flight level (always kept: Spyro flies the whole time there) or the
/// bonus level past 100% (Gnasty's Loot).</summary>
public enum RandomGameRole { Level, Homeworld, Boss, Flight, Bonus }

/// <summary>One place of Spyro the Dragon (USA) and what it holds in the finished game: its dragons, its egg thieves'
/// eggs, its treasure (the executable's table at 0x5FC38 the inventory and 100% count by), whether it has a locked chest
/// with its key and a Return Home vortex.</summary>
public sealed record RandomGameSlot(int LevelId, string Key, string Name, RandomGameRole Role, int Dragons, int Eggs, int Treasure,
    bool LockedChest, bool Exit)
{
    /// <summary>The game's level index (0-35: six a world), the order of its tables.</summary>
    public int Index => (LevelId / 10 - 1) * 6 + LevelId % 10;
    public bool CanRandomize => Role != RandomGameRole.Flight;
    /// <summary>The place's start-up code is the game's short one, with no room for a level made anew's: the first two such
    /// places of a game take the executable's two spare slots, every other one its own short start-up rewritten
    /// (NativeClearedRetailBinding), so any number of them can be made anew.</summary>
    public bool SharesStartup => RandomGameSlots.ShortStartup.Contains(LevelId);
}

/// <summary>Spyro the Dragon's places as a Random Game sees them. The figures are the USA game's own (checked against a
/// disc by <c>Spyro.Editor.RandomGameSmoke --disc</c>): 80 dragons, 12 egg thieves, 14,000 treasure of which Gnasty's
/// Loot holds 2,000 above 100%.</summary>
public static class RandomGameSlots
{
    private static RandomGameSlot S(int id, string key, string name, RandomGameRole role, int dragons, int eggs, int treasure, bool locked = false) =>
        new(id, key, name, role, dragons, eggs, treasure, locked,
            // (Gnasty Gnorc's level ends in the game's ending, not a vortex.)
            role is RandomGameRole.Level or RandomGameRole.Bonus || role == RandomGameRole.Boss && id != 63);

    /// <summary>The levels behind a homeworld's doorways by their names (<see cref="RandomLevelOptions.DoorwayLooks"/>); a level
    /// of the player's own world has no look the game knows.</summary>
    public static string Behind(IEnumerable<string> names) => DoorwayStyles.Behind(names.Select(n => SpyroTheDragon.FirstOrDefault(s => s.Name == n) is { } s ? (s.LevelId, s.Key) : (0, "")));

    public static IReadOnlyList<RandomGameSlot> SpyroTheDragon { get; } =
    [
        S(10, "artisans", "Artisans", RandomGameRole.Homeworld, 4, 0, 100),
        S(11, "stonehill", "Stone Hill", RandomGameRole.Level, 4, 1, 200, locked: true),
        S(12, "darkhollow", "Dark Hollow", RandomGameRole.Level, 3, 0, 100, locked: true),
        S(13, "townsquare", "Town Square", RandomGameRole.Level, 4, 1, 200),
        S(14, "toasty", "Toasty", RandomGameRole.Boss, 1, 0, 100),
        S(15, "sunnyflight", "Sunny Flight", RandomGameRole.Flight, 0, 0, 300),
        S(20, "peacekeepers", "Peace Keepers", RandomGameRole.Homeworld, 3, 1, 200, locked: true),
        S(21, "drycanyon", "Dry Canyon", RandomGameRole.Level, 4, 1, 400, locked: true),
        S(22, "clifftown", "Cliff Town", RandomGameRole.Level, 3, 1, 400),
        S(23, "icecavern", "Ice Cavern", RandomGameRole.Level, 5, 0, 400, locked: true),
        S(24, "doctorshemp", "Doctor Shemp", RandomGameRole.Boss, 1, 0, 300, locked: true),
        S(25, "nightflight", "Night Flight", RandomGameRole.Flight, 0, 0, 300),
        S(30, "magiccrafters", "Magic Crafters", RandomGameRole.Homeworld, 3, 2, 300, locked: true),
        S(31, "alpineridge", "Alpine Ridge", RandomGameRole.Level, 4, 1, 500),
        S(32, "highcaves", "High Caves", RandomGameRole.Level, 3, 2, 500),
        S(33, "wizardpeak", "Wizard Peak", RandomGameRole.Level, 3, 2, 500),
        S(34, "blowhard", "Blowhard", RandomGameRole.Boss, 1, 0, 400),
        S(35, "crystalflight", "Crystal Flight", RandomGameRole.Flight, 0, 0, 300),
        S(40, "beastmakers", "Beast Makers", RandomGameRole.Homeworld, 2, 0, 300, locked: true),
        S(41, "terracevillage", "Terrace Village", RandomGameRole.Level, 2, 0, 400),
        S(42, "mistybog", "Misty Bog", RandomGameRole.Level, 4, 0, 500),
        S(43, "treetops", "Tree Tops", RandomGameRole.Level, 3, 0, 500, locked: true),
        S(44, "metalhead", "Metalhead", RandomGameRole.Boss, 1, 0, 500, locked: true),
        S(45, "wildflight", "Wild Flight", RandomGameRole.Flight, 0, 0, 300),
        S(50, "dreamweavers", "Dream Weavers", RandomGameRole.Homeworld, 3, 0, 300),
        S(51, "darkpassage", "Dark Passage", RandomGameRole.Level, 5, 0, 500),
        S(52, "loftycastle", "Lofty Castle", RandomGameRole.Level, 3, 0, 400, locked: true),
        S(53, "hauntedtowers", "Haunted Towers", RandomGameRole.Level, 3, 0, 500),
        S(54, "jacques", "Jacques", RandomGameRole.Boss, 2, 0, 500, locked: true),
        S(55, "icyflight", "Icy Flight", RandomGameRole.Flight, 0, 0, 300),
        S(60, "gnastysworld", "Gnasty's World", RandomGameRole.Homeworld, 2, 0, 200),
        S(61, "gnorccove", "Gnorc Cove", RandomGameRole.Level, 2, 0, 400, locked: true),
        S(62, "twilightharbor", "Twilight Harbor", RandomGameRole.Level, 2, 0, 400),
        S(63, "gnastygnorc", "Gnasty Gnorc", RandomGameRole.Boss, 0, 0, 500),
        S(64, "gnastysloot", "Gnasty's Loot", RandomGameRole.Bonus, 0, 0, 2000),
    ];

    /// <summary>Places whose start-up code is the game's short one (measured on the USA disc by RandomGameSmoke --disc): a
    /// level made anew there needs the game's full start-up. The first two of a game get a copy of it in the executable's
    /// two spare slots; every further one gets its own short start-up rewritten to set the five callbacks its level owns
    /// and share the first copy's other four (NativeClearedRetailBinding). Each start-up stays its level's own (Create BIN
    /// writes the level's copy buffer and callbacks into it), so every one of them can be made anew in one game.</summary>
    public static IReadOnlySet<int> ShortStartup { get; } = new HashSet<int>([12, 14, 23, 24, 31, 32, 33, 34, 41, 42, 43, 44, 51, 52, 53, 54, 61, 62, 63, 64]);

    public static RandomGameSlot? Find(int levelId) => SpyroTheDragon.FirstOrDefault(s => s.LevelId == levelId);
    public static RandomGameSlot? Find(string key) => SpyroTheDragon.FirstOrDefault(s => string.Equals(s.Key, key, StringComparison.OrdinalIgnoreCase));

    /// <summary>The places a Random Game makes anew when nothing else is asked: every ordinary level (not the homeworlds,
    /// the bosses' levels, the flights or Gnasty's Loot).</summary>
    public static IReadOnlyList<int> Ordinary { get; } = [.. SpyroTheDragon.Where(s => s.Role == RandomGameRole.Level).Select(s => s.LevelId)];

    /// <summary>Why a place stays as the game made it in any Random Game (null: it can be made anew).</summary>
    public static string? Kept(RandomGameSlot slot) => slot.Role switch
    {
        RandomGameRole.Flight => $"{slot.Name} stays: Spyro flies the whole time in a flight level, and a random level is walked.",
        RandomGameRole.Homeworld when slot.LevelId == 60 => "Gnasty's World stays: its doorway to Gnasty's Loot asks for the game's end goal, and a homeworld made anew would not have it.",
        // (The randomizer's logic: a game without Gnasty Gnorc has no ending. Data/spyro1.logic.json, goal "ending".)
        RandomGameRole.Boss when slot.LevelId == 63 => "Gnasty Gnorc stays: the game ends there (beating him plays the ending), and a level made anew would have no Gnasty.",
        _ => null,
    };
}

/// <summary>Which game supplies the loose gem models independently of holders and creatures.</summary>
public enum RandomGemSource
{
    MatchObjects,
    SpyroTheDragon,
    Spyro2,
    YearOfTheDragon,
    Mixed,
}

/// <summary>Terrain choices shared by every ordinary level generated for a campaign.</summary>
public sealed record RandomGameTerrain(LevelStyle? Style, string? Layout, LevelPaths Paths)
{
    internal RandomLevelOptions Apply(RandomLevelOptions level, bool homeworld) => level with
    {
        // Homeworld layouts need a central plaza and enough room for every portal.
        Style = homeworld ? level.Style : Style,
        Layout = homeworld ? level.Layout : Layout,
        Paths = Paths,
    };
}

/// <summary>The choices shared by single-seed whole-game generation.</summary>
public sealed record RandomGameOptions
{
    /// <summary>The game's seed: each place's level is made from this and the place (<see cref="RandomGamePlanner.SlotSeed"/>),
    /// so the same seed and choices always make the same game, and making one place again leaves the others as they were.</summary>
    public long Seed { get; init; } = 1;
    public LevelDifficulty Difficulty { get; init; } = LevelDifficulty.Medium;
    /// <summary>Deal selected source games throughout the campaign. Earlier saves use their original shuffle.</summary>
    public bool SpreadSourceGames { get; init; } = true;
    /// <summary>Balance terrain and palettes over a whole set. Saved games without this setting keep their original deals.</summary>
    public bool MatchCampaignLooks { get; init; } = true;
    /// <summary>Whose looks each level's seed picks from (null: Spyro the Dragon's, as File › Random Level does).</summary>
    public LookGames? Looks { get; init; }
    /// <summary>Whose kinds of level each level's seed picks from (null: Spyro the Dragon's).</summary>
    public LookGames? Kinds { get; init; }
    /// <summary>Where trees, rocks and buildings come from (null: the generator's usual).</summary>
    public SceneryFrom? SceneryFrom { get; init; }
    /// <summary>Whole places of the games' own levels in the levels made (<see cref="RandomLevelOptions.Places"/>); none in saved games without this setting.</summary>
    public PlacesMix Places { get; init; }
    /// <summary>Objects from both games (Spyro 2's gems, pots, chests, animals… among Spyro the Dragon's).</summary>
    public bool BothGamesObjects { get; init; }
    /// <summary>Objects from all three games: Year of the Dragon's gems, baskets, vases, animals, rhynoc and scorpion and
    /// torches as well (with <see cref="BothGamesObjects"/>; needs the Year of the Dragon disc).</summary>
    public bool AllGamesObjects { get; init; }
    public RandomSources? Sources { get; init; }
    /// <summary>Every level made plays a brand-new song of its own (<see cref="Core.Music.NewSongs.NewSongChooser"/>), its sounds
    /// from the music of <see cref="NewSongSounds"/>. Games saved before it keep picking the games' songs.</summary>
    public bool NewSongs { get; init; }
    public RandomGemSource GemSource { get; init; }
    public RandomGameTerrain? Terrain { get; init; }
    /// <summary>Exact Spyro the Dragon treasure targets for selected places; unset places absorb the difference in their world.</summary>
    public IReadOnlyDictionary<int, int>? TreasureByLevel { get; init; }
    public bool? ObjectsFollowLook { get; init; }
    /// <summary>Lakes to swim in: null leaves it to each level's seed, true asks for them, false none.</summary>
    public bool? Swimming { get; init; }
    /// <summary>Every level the same size (null: each level's seed picks small or medium; large levels are left out of a
    /// whole game so every level fits its memory).</summary>
    public LevelSize? Size { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool FitEncounters { get; init; }
    /// <summary>The places made anew (level ids); null: <see cref="RandomGameSlots.Ordinary"/>. Places that always stay
    /// (<see cref="RandomGameSlots.Kept"/>) are left out whatever is asked.</summary>
    public IReadOnlyList<int>? Levels { get; init; }
    /// <summary>Spyro 2 orbs spread over the levels made anew (a whole-game total; each is a collectible counted in 100%).</summary>
    public int Orbs { get; init; }
    /// <summary>Year of the Dragon eggs spread over the levels made anew (each one of the game's eggs).</summary>
    public int YotdEggs { get; init; }
    /// <summary>Rescues in the generated Spyro the Dragon levels. Null keeps the original counts.</summary>
    public int? DragonRescues { get; init; }
    /// <summary>Superflame power-ups in about a third of the levels made anew (a metal chest beside each), and the power shrine
    /// in the sixth homeworld, the project's new world (Powers.Spyro1Powers; the App adds them after the levels).</summary>
    public bool Powers { get; init; }
    /// <summary>Places made again another way (level id → how many times): such a place takes another seed of its own, the
    /// rest of the game stays as it is.</summary>
    public IReadOnlyDictionary<int, int>? Turns { get; init; }
    internal RandomLevelOptions WithTerrain(RandomLevelOptions level, bool homeworld)
    {
        var options = Terrain?.Apply(level, homeworld) ?? level;
        return Sources == null ? options : options with { SceneryGames = Sources.Objects, SceneryFrom = Generation.SceneryFrom.AllGames };
    }

    /// <summary>A level's options with the names and the places the game's other levels have left out, so none is seen twice in a
    /// game, and its share of the places left: the levels still to be made (<paramref name="levels"/> without the made ones) have as many each.
    /// A level made again the same way (its seed as it was) is told what it was told the first time: the levels made after it
    /// kept off its places and its name.</summary>
    /// <param name="levels">The game's levels that can have places (its homeworlds have none).</param>
    public static RandomLevelOptions Without(RandomLevelOptions level, IEnumerable<RandomGameMade>? made, int levelId, IEnumerable<int> levels)
    {
        if (RandomGameMade.ToldBefore(made, levelId, level.Seed) is { } told) return told.Tell(level);
        var others = (made ?? []).Where(m => m.LevelId != levelId).ToList();
        var names = others.Select(m => m.Name.ToUpperInvariant()).Where(n => n.Length > 0).ToHashSet();
        if (names.Count > 0) level = level with { NotNames = names };
        if (level.Places == PlacesMix.None) return level;
        var done = others.Select(m => m.LevelId).ToHashSet();
        return level with { NotPlaces = others.SelectMany(m => m.Places ?? []).ToHashSet(), PlaceShare = 1 + levels.Distinct().Count(l => l != levelId && !done.Contains(l)) };
    }

    /// <summary>The games whose music brand-new songs take their sounds from, of those whose discs are there
    /// (<paramref name="available"/>): the source mix's Music row, all of them without one. Null: no brand-new songs.</summary>
    public Core.Music.NewSongs.NewSongGame? NewSongSounds(Core.Music.NewSongs.NewSongGame available)
    {
        if (!NewSongs || available == Core.Music.NewSongs.NewSongGame.None) return null;
        var asked = (Core.Music.NewSongs.NewSongGame)(int)(Sources?.Music ?? SourceGames.All) & available;
        return asked == Core.Music.NewSongs.NewSongGame.None ? available : asked;
    }

    public int TurnOf(int levelId) => Turns != null && Turns.TryGetValue(levelId, out int turn) ? turn : 0;
}

/// <summary>One place's level in a Random Game: the random level's options (its own seed) and the objects it gets to keep
/// the place's role in the game.</summary>
/// <param name="ObjectsSeed">Random objects' seed for the level (the same game: the same arrangement).</param>
/// <param name="Orbs">Spyro 2 orbs it holds (its share of the game's).</param>
/// <param name="YotdEggs">Year of the Dragon eggs it holds.</param>
public sealed record RandomGameLevel(RandomGameSlot Slot, RandomLevelOptions Level, long ObjectsSeed, int Orbs, int YotdEggs)
{
    public int LevelId => Slot.LevelId;
    /// <summary>The treasure it holds, as the place had (so the game still comes to 12,000 for 100%).</summary>
    public int Treasure => Slot.Treasure;
    public int Dragons => Slot.Dragons;
    /// <summary>Its egg thieves (each carries one of the game's eggs): the place's own, none added.</summary>
    public int Thieves => Slot.Eggs;
    public bool LockedChest => Slot.LockedChest;
    public bool Homeworld => Slot.Role == RandomGameRole.Homeworld;
}

/// <summary>A kind of objective across the whole game: how many the levels made anew hold, how many the places kept hold,
/// and whether it counts above 100% (a bonus).</summary>
public sealed record RandomGameTotal(ObjectiveKindInfo Kind, int InNewLevels, int InKeptPlaces, bool Bonus = false)
{
    public int Total => InNewLevels + InKeptPlaces;
}

/// <summary>A whole Random Game: every place's level, the places kept as they are (and why), each kind's whole-game total.</summary>
public sealed record RandomGamePlan(RandomGameOptions Options, IReadOnlyList<RandomGameLevel> Levels, IReadOnlyList<(RandomGameSlot Slot, string Why)> Kept,
    IReadOnlyList<RandomGameTotal> Totals)
{
    public string? TreasureRefusal { get; init; }

    public RandomGameLevel? For(int levelId) => Levels.FirstOrDefault(l => l.LevelId == levelId);
    public RandomGameTotal? Total(string kindId) => Totals.FirstOrDefault(t => t.Kind.Id == kindId);

    /// <summary>The game's completion percentage with every core objective found (100 exactly: each kind its own total) and
    /// with the bonus too (Gnasty's Loot's treasure takes Spyro the Dragon to 120).</summary>
    public (int Core, int WithBonus) Percent()
    {
        var core = Totals.Where(t => !t.Bonus).Select(t => new ObjectiveCount(t.Kind, t.Total, t.Total)).ToList();
        // Treasure is one kind in Spyro the Dragon: the bonus treasure is counted on top of the 12,000.
        int bonusTreasure = Totals.Where(t => t.Bonus && t.Kind.Id == "gem").Sum(t => t.Total);
        int coreTreasure = core.FirstOrDefault(c => c.Kind.Id == "gem")?.Total ?? 0;
        var withBonus = core.Select(c => c.Kind.Id == "gem" ? c with { Found = coreTreasure + bonusTreasure, Total = coreTreasure + bonusTreasure } : c).ToList();
        return (ObjectiveLedger.SpyroTheDragon(core), ObjectiveLedger.SpyroTheDragon(withBonus));
    }

    /// <summary>The totals in one line, each kind its own: "Dragons 80 (57 in new levels) · Eggs 12 (9) · …".</summary>
    public string DescribeTotals() => string.Join(" · ", Totals.Where(t => t.Total > 0 || t.Kind.Id is "dragon" or "gem" or "egg").Select(t =>
        $"{t.Kind.Name} {t.Total:N0}" + (t.Bonus ? " above 100%" : "") + (t.InKeptPlaces > 0 && t.InNewLevels > 0 ? $" ({t.InNewLevels:N0} in the new levels)" : t.InKeptPlaces == 0 && t.Total > 0 ? " (all in the new levels)" : "")));
}

public static class RandomGamePlanner
{
    /// <summary>A place's own seed in a game: a mix of the game's seed and the place (1 to 999,999,999, so it can be typed
    /// into File › Random Level… to make that one level again).</summary>
    public static long SlotSeed(long gameSeed, int levelId, int turn = 0)
    {
        ulong z = (ulong)gameSeed * 0x9E3779B97F4A7C15UL + (ulong)levelId * 0xD1B54A32D192ED03UL + 0x5241_4E44_4741_4D45UL + (ulong)turn * 0xA0761D6478BD642FUL;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        z ^= z >> 31;
        return (long)(z % 999_999_999UL) + 1;
    }

    /// <summary>Most orbs or Year of the Dragon eggs one level is given (the Random objects card's own most).</summary>
    public const int MostPerLevel = 12;

    /// <summary>The whole game's plan: every place asked for (or every ordinary level) gets its own random level and keeps
    /// its role: its dragons, its egg thieves, its treasure (so the game still comes to 100% exactly), its locked chest
    /// and key where it had one, its way out (a Return Home vortex; a homeworld's balloonist and doorways). Orbs and Year
    /// of the Dragon eggs are spread over the levels made anew, more where there is more treasure.</summary>
    public static RandomGamePlan Make(RandomGameOptions options, IReadOnlyList<RandomGameSlot>? slots = null)
    {
        slots ??= RandomGameSlots.SpyroTheDragon;
        var asked = (options.Levels ?? RandomGameSlots.Ordinary).ToHashSet();
        List<(RandomGameSlot, string)> kept = [];
        List<RandomGameSlot> made = [];
        // (Places with the game's short start-up code are made anew like any other: NativeClearedRetailBinding gives each
        // one a start-up of its own.)
        foreach (var slot in slots.OrderBy(s => s.LevelId))
        {
            if (RandomGameSlots.Kept(slot) is { } why) { kept.Add((slot, why)); continue; }
            if (!asked.Contains(slot.LevelId)) { kept.Add((slot, $"{slot.Name} stays as the game made it (not chosen).")); continue; }
            made.Add(slot);
        }
        string? treasureProblem = ApplyTreasureTargets(made, options.TreasureByLevel);
        // The host supplies each rescue scene. Keep dragons in earlier worlds first because they unlock balloon routes.
        if (options.DragonRescues is int desired)
        {
            int remove = made.Sum(s => s.Dragons) - Math.Max(0, desired);
            var rescueOrder = new LevelRandom(options.Seed ^ 0x44524147);
            foreach (var world in made.Select((s, i) => (Slot: s, Index: i)).GroupBy(p => p.Slot.LevelId / 10).Reverse())
            {
                if (remove <= 0) break;
                var slotsInWorld = world.Where(p => p.Slot.Dragons > 0).Select(p => p.Index).ToList();
                rescueOrder.Shuffle(slotsInWorld);
                while (remove > 0 && slotsInWorld.Count > 0)
                {
                    foreach (int i in slotsInWorld)
                    {
                        if (remove <= 0) break;
                        made[i] = made[i] with { Dragons = made[i].Dragons - 1 };
                        remove--;
                    }
                    slotsInWorld.RemoveAll(i => made[i].Dragons == 0);
                }
            }
        }
        // Orbs and eggs: one random for the whole game, so a place's share does not change with another place's choices
        // other than which places are made anew.
        var spread = new LevelRandom(options.Seed ^ 0x4F52_4253);
        // (Never in Gnasty's Loot: its doorway asks for every orb and egg of the game, so one inside it could never be
        // counted before it. The randomizer's logic, RandomGameLogic.)
        var takers = made.Where(s => s.Role != RandomGameRole.Bonus).ToList();
        int[] Rewards(int requested, SceneryGame game, int cap)
        {
            int total = Math.Clamp(requested, 0, Math.Min(MostPerLevel * takers.Count, cap));
            if (options.Sources is not { } choice) return Spread(total, takers, spread);
            if (!choice.Includes(choice.Collectibles, game)) return new int[takers.Count];
            return SpreadRoute(total, takers, spread.Aside(game.ToString()));
        }
        int[] orbsTaken = Rewards(options.Orbs, SceneryGame.Spyro2, int.MaxValue);
        int[] eggsTaken = Rewards(options.YotdEggs, SceneryGame.YearOfTheDragon, ObjectiveCollectibles.MaxEggs - slots.Sum(s => s.Eggs));
        int[] orbs = [.. made.Select(s => takers.IndexOf(s) is var i and >= 0 ? orbsTaken[i] : 0)], eggs = [.. made.Select(s => takers.IndexOf(s) is var i and >= 0 ? eggsTaken[i] : 0)];
        var levels = made.Select((slot, i) => new RandomGameLevel(slot, LevelOptions(options, slot), SlotSeed(options.Seed ^ 0x4F42_4A53, slot.LevelId, options.TurnOf(slot.LevelId)), orbs[i], eggs[i])).ToList();

        var keptSlots = kept.Select(k => k.Item1).ToList();
        int Core(IEnumerable<RandomGameSlot> s) => s.Where(x => x.Role != RandomGameRole.Bonus).Sum(x => x.Treasure);
        int Bonus(IEnumerable<RandomGameSlot> s) => s.Where(x => x.Role == RandomGameRole.Bonus).Sum(x => x.Treasure);
        List<RandomGameTotal> totals =
        [
            new(ObjectiveLedger.Gem, Core(made), Core(keptSlots)),
            new(ObjectiveLedger.Dragon, made.Sum(s => s.Dragons), keptSlots.Sum(s => s.Dragons)),
            new(ObjectiveLedger.Egg, made.Sum(s => s.Eggs), keptSlots.Sum(s => s.Eggs)),
            new(ObjectiveLedger.YotdEgg, eggs.Sum(), 0),
            new(ObjectiveLedger.Orb, orbs.Sum(), 0),
            new(ObjectiveLedger.Gem with { Name = "Treasure in Gnasty's Loot" }, Bonus(made), Bonus(keptSlots), Bonus: true),
        ];
        return new(options, levels, kept, totals) { TreasureRefusal = treasureProblem };
    }

    private static string? ApplyTreasureTargets(List<RandomGameSlot> made, IReadOnlyDictionary<int, int>? requested)
    {
        if (requested is not { Count: > 0 }) return null;

        // Keep each world's original budget for balloon gates and preserve Gnasty's Loot's separate bonus.
        var worlds = made.Select((slot, index) => (slot, index)).Where(p => p.slot.Role != RandomGameRole.Bonus)
            .GroupBy(p => p.slot.LevelId / 10);
        var targets = new Dictionary<int, int>();
        foreach (var world in worlds)
        {
            var fixedLevels = world.Where(p => requested.ContainsKey(p.slot.LevelId)).ToList();
            if (fixedLevels.Count == 0) continue;
            int budget = world.Sum(p => p.slot.Treasure);
            long fixedTotal = fixedLevels.Sum(p => (long)requested[p.slot.LevelId]);
            string name = RandomGameSlots.Find(world.Key * 10)?.Name ?? fixedLevels[0].slot.Name;
            if (fixedLevels.Any(p => requested[p.slot.LevelId] < 0) || fixedTotal > budget)
                return $"The selected levels in {name} share {budget:N0} treasure. Enter nonnegative targets within that budget.";
            var flexible = world.Where(p => !requested.ContainsKey(p.slot.LevelId)).ToList();
            if (flexible.Count == 0 && fixedTotal != budget)
                return $"The treasure targets in {name} must add up to {budget:N0}. Clear a target to let the generator balance the total.";

            foreach (var p in fixedLevels) targets[p.index] = requested[p.slot.LevelId];
            int remaining = budget - (int)fixedTotal;
            int weights = flexible.Sum(p => Math.Max(1, p.slot.Treasure));
            var shares = flexible.Select(p =>
            {
                long proportional = (long)remaining * Math.Max(1, p.slot.Treasure);
                return (p.index, Value: (int)(proportional / weights), Remainder: proportional % weights);
            }).OrderByDescending(p => p.Remainder).ThenBy(p => p.index).ToList();
            int extra = remaining - shares.Sum(p => p.Value);
            for (int i = 0; i < shares.Count; i++)
                targets[shares[i].index] = shares[i].Value + (i < extra ? 1 : 0);
        }

        foreach (var (index, target) in targets)
            made[index] = made[index] with { Treasure = target };
        return null;
    }

    public const string FitLabel = "Fit encounters";
    public const string FitTip = "Fit encounters gives busy levels more room and keeps quieter ones compact. Homeworlds need room for their portals. A level can shrink to fit PlayStation memory.";

    // Estimate the floor needed before compiling a campaign slot. A creature
    // needs a clear approach, a healing animal a small clearing. Collectible
    // trails can share ground. The normal compiler fit checks still run.
    public static LevelSize EncounterSize(int enemies, int animals, int treasureObjects, int objectives = 0,
        bool canTryLarge = false)
    {
        long demand = 4L * enemies + 2L * animals + treasureObjects + 5L * objectives;
        // On the third disc, a full roster and long trails can
        // need more than the 42-cell layout. Always try Medium on refusal.
        if (canTryLarge && (enemies >= 30 || enemies >= 22 && demand >= 215)) return LevelSize.Large;
        return demand >= 165 ? LevelSize.Medium : LevelSize.Small;
    }

    // Estimate the space to fight, turn and collect loot. A 400-unit square gives a
    // creature an approach. Healing stops can be smaller, and gems share trails.
    // Use this only to compare valid layouts of the chosen size. Never remove a
    // reward, an encounter or a route to hit a density target.
    public static int EncounterFloor(int enemies, int animals, int treasureObjects, int objectives = 0)
    {
        if (enemies < 12) return 0;
        long area = 160_000L * enemies + 55_000L * animals + 22_000L * treasureObjects + 80_000L * objectives;
        return (int)Math.Clamp(area, 0, 14_000_000);
    }

    /// <summary>The random level's options for a place: its own seed, the game's choices, a homeworld with a doorway for
    /// each of its world's levels.</summary>
    public static RandomLevelOptions LevelOptions(RandomGameOptions options, RandomGameSlot slot)
    {
        int turn = options.TurnOf(slot.LevelId);
        long seed = SlotSeed(options.Seed, slot.LevelId, turn);
        var rnd = new LevelRandom(seed ^ 0x5349_5A45);
        var size = options.FitEncounters
            ? EncounterSize(Editing.LevelScatter.EnemiesFor(slot.Treasure, options.Difficulty),
                Editing.LevelScatter.AnimalsFor(options.Difficulty), slot.Treasure / 2, slot.Dragons + slot.Eggs)
            : options.Size ?? (rnd.Chance(0.35) ? LevelSize.Small : LevelSize.Medium);
        bool home = slot.Role == RandomGameRole.Homeworld;
        return options.WithTerrain(new RandomLevelOptions
        {
            OriginalCampaignSeed = turn == 0 ? null : SlotSeed(options.Seed, slot.LevelId),
            Seed = seed, Size = home ? LevelSize.Medium : size, Difficulty = options.Difficulty, Looks = options.Looks, Kinds = options.Kinds,
            EncounterFloor = !home && options.FitEncounters ? EncounterFloor(Editing.LevelScatter.EnemiesFor(slot.Treasure, options.Difficulty),
                Editing.LevelScatter.AnimalsFor(options.Difficulty), slot.Treasure / 2, slot.Dragons + slot.Eggs) : 0,
            SceneryFrom = options.SceneryFrom, Places = options.Places, Swimming = home ? false : options.Swimming,
            // Supercharge tracks down to metal chests: left to each level's seed and kind (none in a homeworld).
            SuperchargeTracks = home ? false : null,
            Doorways = home ? RandomGameSlots.SpyroTheDragon.Count(s => s.LevelId / 10 == slot.LevelId / 10 && s.LevelId != slot.LevelId) : 0,
            DoorwayLooks = home ? RandomGameSlots.Behind(RandomGameSlots.SpyroTheDragon.Where(s => s.LevelId / 10 == slot.LevelId / 10 && s.LevelId != slot.LevelId).OrderBy(s => s.LevelId).Select(s => s.Name)) : null,
            // One shared empty set of pictures: two plans' options for a place are then equal as records.
            Pictures = NoPictures,
        }, home);
    }
    private static readonly IReadOnlyDictionary<SurfaceRole, string> NoPictures = new Dictionary<SurfaceRole, string>();

    /// <summary>Spyro 2 as the host (the Spyro 2 tab's Random Game…): a Spyro 2 level's new ground, from the game's seed and
    /// the level (its index in Spyro 2's order; <see cref="RandomGameOptions.Turns"/> by index). Small unless every level is
    /// asked to be medium: a Spyro 2 level's memory holds a small level, most a medium one.</summary>
    public static RandomLevelOptions Spyro2LevelOptions(RandomGameOptions options, int levelIndex) => options.WithTerrain(new RandomLevelOptions
    {
        OriginalCampaignSeed = options.TurnOf(levelIndex) == 0 ? null : SlotSeed(options.Seed, 1000 + levelIndex),
        Seed = SlotSeed(options.Seed, 1000 + levelIndex, options.TurnOf(levelIndex)), Size = options.Size == LevelSize.Medium ? LevelSize.Medium : LevelSize.Small,
        Difficulty = options.Difficulty, Looks = options.Looks, Kinds = options.Kinds, SceneryFrom = options.SceneryFrom, Places = options.Places, Swimming = options.Swimming, Pictures = NoPictures,
        Doorways = levelIndex is >= 0 and < Spyro2.Spyro2Levels.Count ? Spyro2.Spyro2Homeworlds.DoorwayCount(Spyro2.Spyro2Levels.All[levelIndex]) : 0,
        DoorwayLooks = levelIndex is >= 0 and < Spyro2.Spyro2Levels.Count ? Spyro2.Spyro2Homeworlds.Behind(Spyro2.Spyro2Levels.All[levelIndex]) : null,
        // Supercharge tracks down to metal boxes (Spyro2Supercharge): left to the seed and kind, as Spyro the Dragon's levels.
        SuperchargeTracks = levelIndex is >= 0 and < Spyro2.Spyro2Levels.Count && SuperchargeRules.Spyro2TracksRefusal(Spyro2.Spyro2Levels.All[levelIndex]) is null ? null : false,
    }, levelIndex is >= 0 and < Spyro2.Spyro2Levels.Count && Spyro2.Spyro2Levels.All[levelIndex].IsHomeworld);

    /// <summary>One reproducible alternative to a layout whose compiled side paths are cut off.</summary>
    public static long BranchRetrySeed(long initialSeed) => (initialSeed - 1 + 104_729L) % 999_999_999 + 1;

    /// <summary>Random objects' seed for a Spyro 2 level of the game.</summary>
    public static long Spyro2ObjectsSeed(RandomGameOptions options, int levelIndex) => SlotSeed(options.Seed ^ 0x4F42_4A53, 1000 + levelIndex, options.TurnOf(levelIndex));

    // A few bonuses should span the campaign instead of clustering in one world. Once every
    // level has one, favour richer levels, taking each level's memory limit into account.
    private static int[] SpreadRoute(int total, IReadOnlyList<RandomGameSlot> levels, LevelRandom random)
    {
        var share = new int[levels.Count];
        int first = Math.Min(total, levels.Count);
        for (int i = 0; i < first; i++)
        {
            int lo = i * levels.Count / first, hi = (i + 1) * levels.Count / first;
            share[lo + random.Next(hi - lo)]++;
        }
        if (first == total) return share;
        var order = Enumerable.Range(0, levels.Count).ToArray();
        random.Shuffle(order);
        for (int given = first; given < total; given++)
        {
            int next = order.Where(i => share[i] < MostPerLevel).MinBy(i => (share[i] + 0.5) / Math.Max(100, levels[i].Treasure));
            share[next]++;
        }
        return share;
    }

    /// <summary><paramref name="total"/> things over the levels, more where there is more treasure, at most
    /// <see cref="MostPerLevel"/> a level.</summary>
    public static int[] Spread(int total, IReadOnlyList<RandomGameSlot> levels, LevelRandom rnd)
    {
        int[] share = new int[levels.Count];
        if (total <= 0 || levels.Count == 0) return share;
        double weights = levels.Sum(l => Math.Max(100, l.Treasure));
        for (int i = 0; i < levels.Count; i++) share[i] = Math.Min(MostPerLevel, (int)(total * Math.Max(100, levels[i].Treasure) / weights));
        int left = total - share.Sum();
        for (int guard = 0; left > 0 && guard < 10_000; guard++)
        {
            int i = rnd.Next(levels.Count);
            if (share[i] >= MostPerLevel) continue;
            share[i]++; left--;
        }
        return share;
    }
}

/// <summary>Spyro 2's additional generation choices. A game saved before these choices were recorded uses its existing defaults.</summary>
public sealed record Spyro2RandomGameSettings(bool FillIn, bool FlyIn, bool Powers, bool Everything, int Dragons, int Eggs,
    bool OwnSky = false, bool ClearObjects = false, bool UseLookObjects = true, bool? KeepRewards = null)
{
    [JsonIgnore]
    public bool KeepsRewards => Everything || KeepRewards == true;
}

/// <summary>A project's Random Game (random-game.json in the project folder): the choices it was made with and what each
/// place got, so the game can be shown, a level made again and the whole game made again the same way.</summary>
public sealed record RandomGameRecord
{
    public const string FileName = "random-game.json";
    public const int SchemaVersion = 1;
    public int Schema { get; init; } = SchemaVersion;
    /// <summary>"spyro1" (Spyro the Dragon's levels) or "spyro2" (the Spyro 2 tab's).</summary>
    public string Host { get; init; } = "spyro1";
    public long Seed { get; init; }
    public LevelDifficulty Difficulty { get; init; } = LevelDifficulty.Medium;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool SpreadSourceGames { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool MatchCampaignLooks { get; init; }
    public LookGames? Looks { get; init; }
    public LookGames? Kinds { get; init; }
    public SceneryFrom? SceneryFrom { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public PlacesMix Places { get; init; }
    public bool BothGamesObjects { get; init; }
    public bool AllGamesObjects { get; init; }
    public RandomSources? Sources { get; init; }
    public RandomGemSource GemSource { get; init; }
    public RandomGameTerrain? Terrain { get; init; }
    public Dictionary<int, int>? TreasureByLevel { get; init; }
    public bool? ObjectsFollowLook { get; init; }
    public bool? Swimming { get; init; }
    public LevelSize? Size { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool FitEncounters { get; init; }
    public List<int> Levels { get; init; } = [];
    public int Orbs { get; init; }
    public int YotdEggs { get; init; }
    public int? DragonRescues { get; init; }
    /// <summary>Places made again another way (level id → times).</summary>
    public Dictionary<int, int>? Turns { get; init; }
    public bool Powers { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool NewSongs { get; init; }
    public Spyro2RandomGameSettings? Spyro2Settings { get; init; }
    public List<RandomGameMade> Made { get; init; } = [];

    public RandomGameOptions Options() => new()
    {
        SpreadSourceGames = SpreadSourceGames,
        MatchCampaignLooks = MatchCampaignLooks,
        Seed = Seed, Difficulty = Difficulty, Looks = Looks, Kinds = Kinds, SceneryFrom = SceneryFrom, Places = Places, BothGamesObjects = BothGamesObjects, AllGamesObjects = AllGamesObjects, Sources = Sources, GemSource = GemSource, Terrain = Terrain, TreasureByLevel = TreasureByLevel, ObjectsFollowLook = ObjectsFollowLook,
        Swimming = Swimming, Size = Size, FitEncounters = FitEncounters, Levels = Levels, Orbs = Orbs, YotdEggs = YotdEggs, DragonRescues = DragonRescues, Turns = Turns, Powers = Powers,
        NewSongs = NewSongs,
    };

    private static readonly int[] Spyro2OrdinaryPlaces =
        [.. Spyro2.Spyro2Levels.All.Where(l => l.Kind == Spyro2.Spyro2LevelKind.Level).Select(l => l.Index)];

    public static RandomGameRecord From(RandomGameOptions o, string host, IEnumerable<RandomGameMade>? made = null) => new()
    {
        SpreadSourceGames = o.SpreadSourceGames,
        MatchCampaignLooks = o.MatchCampaignLooks,
        Host = host, Seed = o.Seed, Difficulty = o.Difficulty, Looks = o.Looks, Kinds = o.Kinds, SceneryFrom = o.SceneryFrom, Places = o.Places, BothGamesObjects = o.BothGamesObjects, AllGamesObjects = o.AllGamesObjects, Sources = o.Sources, GemSource = o.GemSource, Terrain = o.Terrain, TreasureByLevel = o.TreasureByLevel is { Count: > 0 } targets ? new(targets) : null, ObjectsFollowLook = o.ObjectsFollowLook,
        Swimming = o.Swimming, Size = o.Size, FitEncounters = o.FitEncounters, Levels = [.. o.Levels ?? (host == "spyro2" ? Spyro2OrdinaryPlaces : RandomGameSlots.Ordinary)], Orbs = o.Orbs, YotdEggs = o.YotdEggs, DragonRescues = o.DragonRescues, Powers = o.Powers,
        Turns = o.Turns is { Count: > 0 } t ? new Dictionary<int, int>(t) : null, Made = [.. made ?? []],
        NewSongs = o.NewSongs,
    };

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };
    public static string PathFor(string projectRoot, string host = "spyro1") =>
        Path.Combine(projectRoot, host == "spyro1" ? FileName : $"random-game-{host}.json");
    public static RandomGameRecord? Read(string projectRoot, string host = "spyro1")
    {
        string path = PathFor(projectRoot, host);
        if (!File.Exists(path)) return null;
        return FromJson(File.ReadAllText(path));
    }
    public void Save(string projectRoot)
    {
        string path = PathFor(projectRoot, Host), temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(this, Json));
        File.Move(temp, path, overwrite: true);
    }
    public string ToJson() => JsonSerializer.Serialize(this, Json);
    public static RandomGameRecord? FromJson(string json)
    {
        try
        {
            var record = JsonSerializer.Deserialize<RandomGameRecord>(json, Json);
            if (record?.Sources is { } sources && !sources.Valid()) return null;
            // Older whole-game Spyro 2 records used the first game's default list.
            return record is { Host: "spyro2" } && record.Levels.SequenceEqual(RandomGameSlots.Ordinary)
                ? record with { Levels = [.. Spyro2OrdinaryPlaces] }
                : record;
        }
        catch (JsonException) { return null; }
    }
    /// <summary>This record with a place's result replacing the one it had.</summary>
    public RandomGameRecord With(RandomGameMade made) => this with { Made = [.. Made.Where(m => m.LevelId != made.LevelId).Append(made).OrderBy(m => m.LevelId)] };
}

/// <summary>What a level of a Random Game was told of the others when it was made: the names and the games' places those made
/// before it had, how many levels were to share the places left, and the songs those before it play. Told of every other
/// level instead, a level made again "the same way" came out another one (2026-12-23).</summary>
public sealed record RandomGameTold
{
    /// <summary>The seed it was asked for with; made from another one, a level keeps off all the others.</summary>
    public long Seed { get; init; }
    public List<string>? NotNames { get; init; }
    public List<string>? NotPlaces { get; init; }
    public int PlaceShare { get; init; }
    /// <summary>The brand-new songs of the levels before it, by track number, and whether each is of its own homeworld.</summary>
    public Dictionary<int, bool>? Songs { get; init; }

    public static RandomGameTold Of(RandomLevelOptions level) => new()
    {
        Seed = level.Seed, NotNames = level.NotNames is { Count: > 0 } n ? [.. n.Order(StringComparer.Ordinal)] : null,
        NotPlaces = level.NotPlaces is { Count: > 0 } p ? [.. p.Order(StringComparer.Ordinal)] : null, PlaceShare = level.PlaceShare,
        Songs = level.NewSongsBeside is { Count: > 0 } s ? s.DistinctBy(x => x.Song.TrackId).ToDictionary(x => x.Song.TrackId, x => x.Near) : null,
    };

    internal RandomLevelOptions Tell(RandomLevelOptions level)
    {
        if (NotNames is { Count: > 0 }) level = level with { NotNames = NotNames.ToHashSet() };
        return level.Places == PlacesMix.None ? level : level with { NotPlaces = (NotPlaces ?? []).ToHashSet(), PlaceShare = PlaceShare };
    }

    public IReadOnlyCollection<Core.Music.NewSongs.NewSongNeighbour> SongsBeside() =>
        [.. (Songs ?? []).Select(s => (Song: Core.Music.NewSongs.NewSong.Of(s.Key), s.Value)).Where(s => s.Song != null)
            .Select(s => new Core.Music.NewSongs.NewSongNeighbour(s.Song!, s.Value))];
}

/// <summary>What a place got in a Random Game: its level (name, seed, look, kind, faces) and what was placed in it, by kind,
/// against what it was to hold; and anything said about it in plain words (what did not fit, what was made smaller).</summary>
public sealed record RandomGameMade
{
    public int LevelId { get; init; }
    public string Place { get; init; } = "";
    public string Name { get; init; } = "";
    public long Seed { get; init; }
    public string Look { get; init; } = "";
    public string Kind { get; init; } = "";
    /// <summary>The games' places it is laid out from (<see cref="StoodPlace.Id"/>): no other level of the game takes them.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<string>? Places { get; init; }
    /// <summary>What it was told of the game's other levels when it was made (null: a game of an older version).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public RandomGameTold? Told { get; init; }
    /// <summary>What a level was told when it was made from this seed; null: it was not, or an older version made it.</summary>
    public static RandomGameTold? ToldBefore(IEnumerable<RandomGameMade>? made, int levelId, long seed) =>
        made?.FirstOrDefault(m => m.LevelId == levelId)?.Told is { } told && told.Seed == seed ? told : null;
    public LevelSize Size { get; init; }
    public int Faces { get; init; }
    public bool Made { get; init; }
    /// <summary>The mood a brand-new song for it has (what the level looks like).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Core.Music.NewSongs.NewSongMood? SongMood { get; init; }
    public int Treasure { get; init; }
    public int TreasureWanted { get; init; }
    public int Dragons { get; init; }
    public int DragonsWanted { get; init; }
    public int Thieves { get; init; }
    public int ThievesWanted { get; init; }
    public int Orbs { get; init; }
    public int OrbsWanted { get; init; }
    public int YotdEggs { get; init; }
    public int YotdEggsWanted { get; init; }
    public bool LockedChest { get; init; }
    public bool LockedChestWanted { get; init; }
    public bool Exit { get; init; }
    public int Doorways { get; init; }
    /// <summary>Optional side paths with no verified round trip. Independent of collectible totals.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int UnverifiedBranchEnds { get; init; }
    /// <summary>Original campaign slot seed when a better connected layout replaced it. Seed is the actual built level.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public long BranchRetryOf { get; init; }
    public List<string> Notes { get; init; } = [];
    /// <summary>The bytes the level as made leaves below a PlayStation's 2 MB limit, measured by the editor's composition
    /// when it was made (Spyro the Dragon; null: not measured). Every level Random Game makes keeps some room: Create BIN
    /// adds a little (2026-11-29, seed 4242's Dream Weavers: the editor's composition and the game Create BIN made ended
    /// within a few hundred bytes of each other).</summary>
    public int? PlayStationRoom { get; init; }
    /// <summary>Everything the place was to hold is in it.</summary>
    [JsonIgnore]
    public bool Complete => Made && Treasure == TreasureWanted && Dragons >= DragonsWanted && Thieves >= ThievesWanted && Orbs >= OrbsWanted && YotdEggs >= YotdEggsWanted &&
        (LockedChest || !LockedChestWanted);
}
