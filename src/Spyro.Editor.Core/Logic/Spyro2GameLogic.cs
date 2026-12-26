using System.Text;
using Spyro.Editor.Core.Objectives;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.Core.Logic;

/// <summary>What a Spyro 2 level made anew (a new ground) holds, as the progression map sees it: the gems Spyro reaches on
/// it (null: all the level's own, as Create BIN keeps them), the people who give orbs and talismans whom he cannot reach
/// (each a task that cannot be done), and the original tasks preserved by the new terrain (<see cref="Carried"/>).</summary>
public sealed record Spyro2NewGroundLogic(int Level)
{
    public int? Gems { get; init; }
    public IReadOnlyList<string> PeopleOff { get; init; } = [];
    public IReadOnlySet<string> Carried { get; init; } = new HashSet<string>();
    /// <summary>Tasks that would be started and never end (<see cref="Spyro2OldThings.Waiting"/>).</summary>
    public IReadOnlyList<string> Waiting { get; init; } = [];
    /// <summary>Orbs and talismans whose reward is placed on the new ground as a collectible on Spyro's walk
    /// (<see cref="Spyro2Rewards"/>, an all-new game): got on foot, whatever their task needed.</summary>
    public IReadOnlySet<string> Placed { get; init; } = new HashSet<string>();
}

/// <summary>A Spyro 2 Random Game's plan against the progression map: the levels that get a new ground, those that keep
/// their own (and why, in plain words), and the shared check's verdict for that game (<see cref="RandomGameLogic.Check"/>).</summary>
public sealed record Spyro2GamePlan(IReadOnlyList<int> NewGrounds, IReadOnlyList<(int Level, string Why)> Kept, RandomGameLogicVerdict Verdict)
{
    /// <summary>An all-new game (<see cref="Spyro2GameLogic.ChooseEverything"/>): checked for every boss, Dragon Shores and 100%.</summary>
    public bool Everything { get; init; }
    /// <summary>The game's extra homeworld (its places are levels of the plan too; null: none).</summary>
    public Spyro2NewWorldPlan? World { get; init; }
    public LogicResult Result => Verdict.Result;
    /// <summary>The ending (Ripto), Crush and Gulp reached and every level entered (the shared check).</summary>
    public bool Finishable => Verdict.Finishable;
}

/// <summary>The Spyro 2 Random Game's logic (randomizer stage 2): the progression map (<c>Logic/Data/spyro2.logic.json</c>)
/// with each level that gets a new ground plugged in as what the new ground holds (<see cref="LogicMap.WithLevel"/>), put
/// through the checker before Create BIN:
/// <list type="bullet">
/// <item>a new ground keeps the level's objects (moved onto its floor), so an orb or talisman whose task relies only on
/// people and objects is got as in the game (with the moves it needs); one whose task relies on the old ground (a race
/// course, the drained towers, the rink, a climb) cannot be got there and counts as lost, unless its piece came along;</item>
/// <item>the gates that were pieces of the old ground (bridges, the wall, the Professor's stuck door, the submarine, the
/// elevator) are gone (what lay behind them is open) and Moneybags who sold them is taken out (<see cref="Spyro2GroundGates"/>):
/// no payment for nothing; his other prices (moves, portals) stay;</item>
/// <item>the gates that move with their doorways (portals, the boss doors with Elora, the Professor's portals) keep the
/// game's own numbers (the owner's choice), as do the doors to Crush (6 talismans), Gulp (14) and Ripto (40 orbs).</item>
/// </list>
/// <see cref="Choose"/> keeps a level's own ground where its new one would lose what the game needs (a talisman every boss
/// door counts, or orbs Ripto's door needs), most needed first, until the game can be finished and every level entered;
/// what still cannot is refused in plain words (<see cref="Refusal"/>).</summary>
public static class Spyro2GameLogic
{
    /// <summary>The route the checker found for a Random Game, beside random-game-spyro2.json.</summary>
    public const string RouteFile = "random-game-spyro2-route.txt";

    private static LogicMap? _map;
    private static (string Plan, LogicMap Map)? _worldMap;
    /// <summary>The game's own map (read once).</summary>
    public static LogicMap Map() => _map ??= LogicMap.Load("spyro2");

    /// <summary>The game's map with its extra homeworld (<see cref="Spyro2NewWorldLogic.With(LogicMap, Spyro2NewWorldPlan)"/>;
    /// the game's own without one).</summary>
    public static LogicMap Map(Spyro2NewWorldPlan? world)
    {
        if (world is null || world.IsEmpty) return Map();
        string key = System.Text.Json.JsonSerializer.Serialize(world);
        if (_worldMap is { } cached && cached.Plan == key) return cached.Map;
        var map = Spyro2NewWorldLogic.With(Map(), world);
        _worldMap = (key, map);
        return map;
    }

    /// <summary>A level of the game (or of its extra homeworld) by index.</summary>
    private static Spyro2Level LevelOf(int index, Spyro2NewWorldPlan? world) => Spyro2NewWorld.LevelOf(index, world);

    /// <summary>A level's key in the map (its name's letters, lower case: "summerforest"; an extra homeworld's place: its
    /// level's key in <see cref="Spyro2NewWorldLogic"/>, "newworld", "newworld1", "newworld2").</summary>
    public static string Key(Spyro2Level level) => level.IsExtraPlace ? Spyro2NewWorldLogic.PlaceKey(level.Index) : new([.. level.Name.ToLowerInvariant().Where(char.IsLetter)]);

    /// <summary>Rewards of a game that would work on a new ground, but is only offered once a game that does not has been
    /// won: Hunter of Fracture Hills stands in golden boots until the Alchemist has been brought to him (his way is a piece
    /// of the old ground), and asks for the Earthshapers after that.</summary>
    public static readonly IReadOnlySet<string> AfterALostGame = new HashSet<string>(StringComparer.Ordinal) { "fracturehills.orb1" };

    /// <summary>Whether a thing's task was built round the level's own ground (its race course, towers, rink, ladder…):
    /// <c>reliesOn</c> names a piece of ground or a path, and none of the flying levels' courses (those are never made anew).</summary>
    public static bool NeedsOwnGround(LogicLocation l) => AfterALostGame.Contains(l.Id) || Spyro2OldThings.MissesAPart(l.Id) ||
        l.ReliesOn.Any(r => r.StartsWith("ground:", StringComparison.Ordinal) || r.StartsWith("path:", StringComparison.Ordinal));

    /// <summary>The homeworlds whose boss's door works on a new ground: all three. A boss's door is a piece of the
    /// homeworld's own ground (a door in a wall that opens in the door's scene, a hole behind it Spyro drops through, the
    /// boss's trigger at the bottom: class 1045, Spyro within 128 units and below it); on a new ground the trigger stands
    /// where the boss's name stands and asks for the door's own condition instead of the drop (Elora's flag with six or
    /// fourteen talismans, forty orbs for Ripto's: <see cref="Spyro2Homeworlds.BossDoorOverlay"/>, written by Create BIN),
    /// so the keeper's scene plays and the door opens on the game's own numbers.</summary>
    public static readonly IReadOnlySet<int> BossDoorsCarried = new HashSet<int>(Spyro2Homeworlds.BossTriggers.Keys);

    /// <summary>The way from a homeworld to its boss (the boss's door), or null.</summary>
    public static LogicConnection? BossDoor(Spyro2Level home, LogicMap? map = null)
    {
        map ??= Map();
        if (Spyro2Homeworlds.BossOf(home) is not { } boss) return null;
        string key = Key(home), bossKey = Key(boss);
        return map.Connections.FirstOrDefault(c => c.Kind == "boss-door" && map.Region(c.From)?.Level == key && map.Region(c.To)?.Level == bossKey);
    }

    /// <summary>Whether a homeworld's new ground loses the way to its boss (its door is not carried).</summary>
    public static bool LosesBossDoor(Spyro2Level level) => level.IsHomeworld && Spyro2Homeworlds.BossOf(level) is not null && !BossDoorsCarried.Contains(level.Index);

    /// <summary>The things a level's new ground loses (orbs, talismans, events whose task needs the old ground), less those
    /// whose piece came along.</summary>
    public static IReadOnlyList<LogicLocation> Lost(Spyro2Level level, IReadOnlySet<string>? carried = null, LogicMap? map = null)
    {
        map ??= Map();
        string key = Key(level);
        return [.. map.Locations.Where(l => map.Region(l.Region)?.Level == key && l.Kind is "orb" or "talisman" or "event" && NeedsOwnGround(l) && !(carried?.Contains(l.Id) ?? false))];
    }

    /// <summary>The level's plan on a new ground: one region (its entry), its gems got on foot, its orbs and talisman as the
    /// new ground leaves them, its Moneybags' prices less those for gates of the old ground.</summary>
    public static LogicLevelPlan Plan(Spyro2NewGroundLogic made, LogicMap? map = null, Spyro2NewWorldPlan? world = null)
    {
        map ??= Map(world);
        var level = LevelOf(made.Level, world);
        string key = Key(level), region = key + ".new";
        var old = map.Locations.Where(l => map.Region(l.Region)?.Level == key).ToList();
        int gems = made.Gems ?? old.Where(l => l.Kind is "gems" or "gem").Sum(l => l.Gives.TryGetValue(LogicMap.GemItem, out int n) ? n : 0);
        List<LogicLocation> locations = [];
        if (gems > 0)
            locations.Add(new LogicLocation($"{key}.new.gems", region, new Dictionary<string, int> { [LogicMap.GemItem] = gems }, LogicNeed.Nothing)
            { Kind = "gems", Name = $"{level.Name} (new ground): {gems:N0} gems", Evidence = "Random Game: the gems placed on the new ground's walk (Spyro2Scatter) or moved onto its floor" });
        var lost = Lost(level, made.Carried, map).Select(l => l.Id).ToHashSet();
        foreach (var l in old.Where(l => l.Kind is "orb" or "talisman" or "event"))
        {
            LogicNeed needs = l.Needs;
            string? evidence = "Random Game: its people and objects moved onto the new ground's floor; the task relies on nothing of the old ground";
            if (made.Placed.Contains(l.Id))
            {
                // Its reward stands on Spyro's walk as a collectible the game counts as its own (Spyro2Rewards).
                needs = LogicNeed.Nothing;
                evidence = lost.Contains(l.Id) ? $"Random Game (everything new): its task ({l.Task}) needed the old ground; the {l.Kind} is placed on the new ground's walk as a collectible"
                    : "Random Game (everything new): its giver stood off Spyro's walk; the reward is placed on it as a collectible";
            }
            else if (made.Carried.Contains(l.Id))
            {
                evidence = "Random Game: the original challenge's actors and routes were fitted to the new terrain";
            }
            else if (lost.Contains(l.Id))
            {
                var ground = l.ReliesOn.Where(r => r.StartsWith("ground:", StringComparison.Ordinal) || r.StartsWith("path:", StringComparison.Ordinal)).Select(r => r[(r.IndexOf(':') + 1)..].Trim());
                needs = LogicNeed.Never(Spyro2OldThings.MissesAPart(l.Id) ? $"its task ({l.Task}) waits for something that went with {Possessive(level.Name)} own ground"
                    : $"its task ({l.Task}) needs {Possessive(level.Name)} own ground ({string.Join("; ", ground)}), which a new ground does not have");
                evidence = "Random Game: the ground the task uses is gone";
            }
            else if (made.Waiting.Contains(l.Id))
            {
                needs = LogicNeed.Never($"its task ({l.Task}) waits for something that is not on the new ground");
                evidence = "Random Game: the level as Create BIN writes it (Spyro2OldThings.Waiting)";
            }
            else if (made.PeopleOff.Count > 0 && l.ReliesOn.Any(r => r.StartsWith("objects:", StringComparison.Ordinal)) && Names(l, made.PeopleOff))
            {
                needs = LogicNeed.Never($"{string.Join(", ", made.PeopleOff)} stand{(made.PeopleOff.Count == 1 ? "s" : "")} where Spyro cannot reach on the new ground");
                evidence = "Random Game: the new ground's walk from Spyro's start (Spyro2ScatterFloor.Walk) does not reach everyone";
            }
            else if (l.ReliesOn.Any(r => r.StartsWith("objects:", StringComparison.Ordinal)) && l.Needs.Names().Any(n => n is "climb"))
            {
                // A climb on the old ground (a ladder, a wall) is gone with it; the people and objects are on the new floor.
                needs = LogicNeed.Nothing;
            }
            locations.Add(l with { Id = l.Id, Region = region, Needs = needs, Evidence = evidence });
        }
        // Prices: the level's own, less Moneybags' gates of the old ground (he is taken out on a new ground); none when a
        // Moneybags stands where Spyro can't reach.
        var gone = Spyro2GroundGates.OfGround.Where(g => g.Level == level.TemplateIndex).Select(g => Spyro2NewWorldLogic.IdPrefix(level) + g.Cost).ToHashSet();
        var costs = made.PeopleOff.Any(p => p.StartsWith("Moneybags", StringComparison.Ordinal)) ? []
            : map.Costs.Where(c => map.Region(c.Region)?.Level == key && !gone.Contains(c.Id)).Select(c => c with { Region = region }).ToList();
        // A homeworld's boss's door is a piece of its own ground (BossDoorsCarried).
        Dictionary<string, LogicNeed>? gates = null;
        if (LosesBossDoor(level) && BossDoor(level, map) is { } door)
            gates = new() { [door.Key] = LogicNeed.Never($"{door.Name ?? "the boss's door"} and the hole behind it are a piece of {Possessive(level.Name)} own ground; on a new ground Spyro can't get down to {Spyro2Homeworlds.BossOf(level)!.Name}") };
        return new LogicLevelPlan(key, region)
        {
            Regions = [new LogicRegion(region, key, level.Name + " (new ground)") { Evidence = "Random Game" }],
            Locations = locations,
            Costs = costs,
            Gates = gates,
        };
    }

    /// <summary>Whether a thing's task names one of these people (their class names: "Elora", "Hunter (Scorch)", …).</summary>
    private static bool Names(LogicLocation l, IReadOnlyList<string> people)
    {
        string words = string.Join(" ", l.ReliesOn.Append(l.Task ?? "").Append(l.Name ?? "")).ToLowerInvariant();
        return people.Any(p => p.Split(' ', '(')[0].ToLowerInvariant() is { Length: > 2 } first && words.Contains(first, StringComparison.Ordinal));
    }

    /// <summary>The game's map with these levels' new grounds plugged in.</summary>
    public static LogicMap MapWith(IEnumerable<Spyro2NewGroundLogic> made, LogicMap? map = null, Spyro2NewWorldPlan? world = null)
    {
        var result = map ?? Map(world);
        foreach (var m in made.OrderBy(m => m.Level)) result = result.WithLevel(Plan(m, map ?? Map(world), world));
        return result;
    }

    /// <summary>What the shared check asks of a Spyro 2 Random Game: the ending (Ripto), Crush and Gulp, every level.</summary>
    public static readonly RandomGameLogicRules Rules = new() { Goals = ["crush", "gulp"], EveryLevel = true };

    /// <summary>What it asks of an all-new game (every level and homeworld a new ground, the rewards of lost tasks placed):
    /// every boss, Dragon Shores' park (55 orbs, 8,000 gems) and 100% (64 orbs, 14 talismans, 10,000 gems) too.</summary>
    public static readonly RandomGameLogicRules RulesEverything = new() { Goals = ["crush", "gulp", "dragonshores", "hundred"], EveryLevel = true };

    /// <summary>The game with these new grounds, for the shared check (<see cref="RandomGameLogic.Build"/>).</summary>
    public static RandomGameLogicGame Game(IEnumerable<Spyro2NewGroundLogic> made, long seed = 0, Spyro2NewWorldPlan? world = null) =>
        RandomGameLogic.Build(Map(world), made.OrderBy(m => m.Level).Select(m => Plan(m, Map(world), world)), host: "spyro2", seed: seed);

    /// <summary>The shared check's verdict for these new grounds (<paramref name="everything"/>: an all-new game's rules;
    /// <paramref name="world"/>: the extra homeworld, whose places are checked with the rest).</summary>
    public static RandomGameLogicVerdict Verdict(IEnumerable<Spyro2NewGroundLogic> made, long seed = 0, bool everything = false, Spyro2NewWorldPlan? world = null) =>
        RandomGameLogic.Check(Game(made, seed, world), everything ? RulesEverything : Rules);

    /// <summary>The orbs and talismans a level's new ground can't give by their tasks (their task needs the old ground, or
    /// names someone standing off Spyro's walk): what an all-new game places as collectibles (<see cref="Spyro2Rewards"/>).</summary>
    public static IReadOnlyList<string> ToPlace(Spyro2Level level, IReadOnlyList<string>? peopleOff = null, LogicMap? map = null,
        Spyro2NewWorldPlan? world = null, IReadOnlySet<string>? carried = null)
    {
        map ??= Map(world);
        string key = Key(level);
        var lost = Lost(level, carried, map).Where(l => l.Kind is "orb" or "talisman").Select(l => l.Id).ToHashSet();
        if (peopleOff is { Count: > 0 })
            foreach (var l in map.Locations.Where(l => map.Region(l.Region)?.Level == key && l.Kind is "orb" or "talisman" && l.ReliesOn.Any(r => r.StartsWith("objects:", StringComparison.Ordinal)) && Names(l, peopleOff)))
                if (carried?.Contains(l.Id) != true) lost.Add(l.Id);
        // (An extra homeworld's place takes its orbs only: a placed talisman is saved for the game's own 29 levels.)
        return [.. lost.Where(id => Spyro2Rewards.CanPlace(id) && !(level.IsExtraPlace && id.EndsWith(".talisman", StringComparison.Ordinal))).Order(StringComparer.Ordinal)];
    }

    /// <summary>An all-new game's plan: every level asked for gets a new ground and every reward its new ground loses is
    /// placed (<see cref="ToPlace"/>), checked against <see cref="RulesEverything"/>. <paramref name="made"/>: what each
    /// level's new ground really holds (null: the plan's guess, the lost rewards placed).</summary>
    public static Spyro2GamePlan ChooseEverything(IEnumerable<int> asked, Func<int, Spyro2NewGroundLogic>? made = null, long seed = 0, Spyro2NewWorldPlan? world = null) =>
        ChooseWithRewards(asked, made, seed, world) with { Everything = true };

    /// <summary>Check the chosen new grounds through 100% with the lost rewards placed. Unselected levels
    /// keep their original ground and rewards.</summary>
    public static Spyro2GamePlan ChooseWithRewards(IEnumerable<int> asked, Func<int, Spyro2NewGroundLogic>? made = null,
        long seed = 0, Spyro2NewWorldPlan? world = null)
    {
        made ??= level => new Spyro2NewGroundLogic(level) { Placed = ToPlace(LevelOf(level, world), world: world).ToHashSet() };
        var make = asked.Distinct().Order().ToList();
        return new Spyro2GamePlan(make, [], Verdict(make.Select(made), seed, everything: true, world)) { World = world };
    }

    /// <summary>Adds the imported dragons and eggs which the game's shrines count, in the levels that hold them.</summary>
    public static LogicMap WithGuestCollectibles(LogicMap map, Spyro2Edits edits)
    {
        var locations = map.Locations.ToList();
        foreach (var edit in edits.Levels)
        {
            if (edit.Level < 0 || edit.Level >= Spyro2Levels.Count || edit.FromSpyro1 is not { } imported) continue;
            string key = Key(Spyro2Levels.All[edit.Level]);
            if (map.Regions.FirstOrDefault(r => r.Level == key) is not { } region) continue;
            foreach (var o in imported.Objects.Where(o => o.Objective == true))
            {
                string? item = o.Class switch
                {
                    Spyro2Objectives.DragonModelClass => ObjectiveLedger.Dragon.Id,
                    Spyro2Objectives.EggId => ObjectiveLedger.YotdEgg.Id,
                    _ => null,
                };
                if (item != null)
                    locations.Add(new LogicLocation($"{key}.guest.{o.Id}", region.Id, new Dictionary<string, int> { [item] = 1 }, LogicNeed.Nothing)
                    { Kind = item, Name = Spyro2Objectives.KindFor(o.Class)?.Name });
            }
        }
        return map with { Locations = locations };
    }

    /// <summary>The ending can be reached and every level entered (each boss beaten, each new level open).</summary>
    public static bool Done(LogicResult result) =>
        result.Finishable && result.Map.Levels.All(level => result.Map.Regions.Where(r => r.Level == level).Any(r => result.Reached.Contains(r.Id)));

    /// <summary>The levels whose new ground the game can take: each level asked for gets one unless keeping its own ground is
    /// needed for the game to be finishable, levels whose new ground loses a talisman first (every boss door counts them),
    /// then the most orbs lost, ordinary levels before homeworlds. <paramref name="made"/>: what each level's new ground
    /// holds (null: the plan's guess, everything the level had and everyone reached).</summary>
    public static Spyro2GamePlan Choose(IEnumerable<int> asked, Func<int, Spyro2NewGroundLogic>? made = null, IReadOnlyDictionary<int, string>? alreadyKept = null, long seed = 0,
        Spyro2NewWorldPlan? world = null, int? onlyKeep = null, bool requireComplete = false)
    {
        made ??= level => new Spyro2NewGroundLogic(level);
        var make = asked.Distinct().Order().ToList();
        List<(int, string)> kept = [.. (alreadyKept ?? new Dictionary<int, string>()).OrderBy(k => k.Key).Select(k => (k.Key, k.Value))];
        make.RemoveAll(l => kept.Any(k => k.Item1 == l));
        while (true)
        {
            var lands = make.Select(made).ToList();
            var verdict = Verdict(lands, seed, everything: requireComplete, world: world);
            var result = verdict.Result;
            if (verdict.Finishable || make.Count == 0) return new Spyro2GamePlan(make, kept, verdict) { World = world };
            string missing = requireComplete && result.Finishable && result.Goal("hundred")?.Met != true
                ? "the Guidebook needs all 64 orbs, 14 talismans and 10,000 gems" : Missing(result);
            var candidates = lands.Where(m => onlyKeep is null || m.Level == onlyKeep).Select(m =>
            {
                var level = LevelOf(m.Level, world);
                var map = Map(world);
                var lost = Lost(level, m.Carried, map);
                int talismans = lost.Count(l => l.Kind == "talisman"), orbs = lost.Count(l => l.Kind == "orb");
                if (m.PeopleOff.Count > 0) { talismans = Math.Max(talismans, map.Locations.Count(l => map.Region(l.Region)?.Level == Key(level) && l.Kind == "talisman")); orbs = map.Locations.Count(l => map.Region(l.Region)?.Level == Key(level) && l.Kind == "orb"); }
                int gemsShort = m.Gems is int g ? Math.Max(0, Plan(new Spyro2NewGroundLogic(m.Level), map, world).Locations.Where(l => l.Kind == "gems").Sum(l => l.Gives[LogicMap.GemItem]) - g) : 0;
                // A homeworld without the way to its boss is kept first (every boss is on the way to the ending).
                if (LosesBossDoor(level)) talismans += 100;
                return (Made: m, Level: level, Lost: lost, Talismans: talismans, Score: talismans * 1000 + orbs * 10 + (gemsShort > 0 ? 1 : 0));
            }).Where(c => c.Score > 0).OrderByDescending(c => c.Talismans).ThenBy(c => c.Level.IsHomeworld).ThenByDescending(c => c.Score).ThenBy(c => c.Level.Index).ToList();
            if (candidates.Count == 0) return new Spyro2GamePlan(make, kept, verdict) { World = world };
            var pick = candidates[0];
            make.Remove(pick.Made.Level);
            kept.Add((pick.Made.Level, Why(pick.Made, pick.Lost, missing, world)));
        }
    }

    /// <summary>What the game still misses (the first goal not met, in words).</summary>
    public static string Missing(LogicResult result)
    {
        var unmet = result.Goals.Where(g => !g.Met && g.Goal.Id is "crush" or "gulp" or "ending").ToList();
        if (unmet.Count == 0) return "every level to be entered";
        var first = unmet.OrderBy(g => g.Goal.Id switch { "crush" => 0, "gulp" => 1, _ => 2 }).First();
        var (door, boss) = first.Goal.Id switch { "crush" => ("Crush's door", "crushsdungeon"), "gulp" => ("Gulp's door", "gulpsoverlook"), _ => ("Ripto's door", "riptosarena") };
        // The boss's door that stayed shut, and what it misses (the talismans or orbs it counts).
        var shut = result.Blocks.FirstOrDefault(b => b.What == "way" && result.Map.Connections.FirstOrDefault(c => c.Key == b.Id) is { Kind: "boss-door" } c && result.Map.Region(c.To)?.Level == boss);
        return shut != null ? $"{door} asks for {shut.Missing}" : $"{door} is never reached ({first.Missing})";
    }

    /// <summary>Why a level keeps its own ground, in plain words.</summary>
    public static string Why(Spyro2NewGroundLogic made, IReadOnlyList<LogicLocation> lost, string missing, Spyro2NewWorldPlan? world = null)
    {
        var level = LevelOf(made.Level, world);
        if (LosesBossDoor(level) && Spyro2Homeworlds.BossOf(level) is { } boss)
        {
            string who = boss.Index switch { 8 => "Crush", 20 => "Gulp", _ => "Ripto" };
            return $"{level.Name} keeps its own ground: {who}'s door and the hole Spyro drops through to {boss.Name} are a piece of it, which a new ground does not have yet (the door's scene would play, but Spyro could not get down to {who}), and every boss is on the way to the ending.";
        }
        if (made.PeopleOff.Count > 0)
            return $"{level.Name} keeps its own ground: on its new ground {string.Join(", ", made.PeopleOff)} stood where Spyro can't reach, and {missing}.";
        int talismans = lost.Count(l => l.Kind == "talisman"), orbs = lost.Count(l => l.Kind == "orb");
        var parts = new List<string>();
        if (talismans > 0) parts.Add("its talisman");
        if (orbs > 0) parts.Add(orbs == 1 ? "an orb" : $"{orbs} orbs");
        string what = parts.Count == 0 ? "some of its gems" : string.Join(" and ", parts);
        var grounds = lost.SelectMany(l => l.ReliesOn.Where(r => r.StartsWith("ground:", StringComparison.Ordinal) || r.StartsWith("path:", StringComparison.Ordinal)).Select(r => r[(r.IndexOf(':') + 1)..].Trim())).Distinct().Take(4).ToList();
        return $"{level.Name} keeps its own ground: on a new ground {what} could not be won (the task{(lost.Count == 1 ? "" : "s")} need{(lost.Count == 1 ? "s" : "")} {Possessive(level.Name)} own ground: {string.Join("; ", grounds)}), and {missing}.";
    }

    private static string Possessive(string name) => name.EndsWith('s') ? name + "'" : name + "'s";

    /// <summary>One plain line for the result: can be finished or not, the bosses' steps, the orbs for Ripto's door, the
    /// levels that kept their own ground, and the park and 100% when they can't be had.</summary>
    public static string Line(Spyro2GamePlan plan)
    {
        var r = plan.Result;
        int orbs = r.Final.Count("orb"), talismans = r.Final.Count("talisman");
        var sb = new StringBuilder();
        // (With the extra homeworld its own orbs and talismans count on top of the game's 64 and 14.)
        string world = plan.World is { IsEmpty: false } w ? $" (with {w.Name}'s: the game's 100% still asks for its own 64 and 14)" : "";
        int totalOrbs = r.Map.Items.FirstOrDefault(i => i.Id == "orb")?.Total ?? 64, totalTalismans = r.Map.Items.FirstOrDefault(i => i.Id == "talisman")?.Total ?? 14;
        if (plan.Finishable && r.Goal("hundred")?.Met == true)
        {
            string description = plan.Everything ? "this all-new game" : "this game";
            sb.Append($"Logic: {description} can be finished to 100% — Crush at step {r.Goal("crush")?.Step}, Gulp at step {r.Goal("gulp")?.Step}, Ripto at step {r.Goal("ending")?.Step}, Dragon Shores' park at step {r.Goal("dragonshores")?.Step}, 100% at step {r.Goal("hundred")?.Step} ({plan.Verdict.Steps} steps; every level can be reached); {talismans} of {totalTalismans} talismans and {orbs} of {totalOrbs} orbs can be won{world}.");
            return sb.ToString();
        }
        if (plan.Finishable)
        {
            sb.Append($"Logic: this game can be finished — Crush at step {r.Goal("crush")?.Step}, Gulp at step {r.Goal("gulp")?.Step}, Ripto at step {r.Goal("ending")?.Step} ({plan.Verdict.Steps} steps; every level can be reached); {talismans} of {totalTalismans} talismans and {orbs} of {totalOrbs} orbs can be won (Ripto's door asks for 40){world}.");
        }
        else sb.Append($"Logic: this game CANNOT be finished — {Missing(r)}. {plan.Verdict.Refusal}");
        if (plan.Kept.Count > 0) sb.Append($" Kept their own ground: {string.Join(", ", plan.Kept.Select(k => LevelOf(k.Level, plan.World).Name))}.");
        if (plan.Finishable && r.Goal("dragonshores")?.Met != true) sb.Append($" Dragon Shores' park (55 orbs and 8,000 gems) stays shut: {orbs} orbs.");
        if (plan.Finishable && r.Goal("hundred")?.Met != true) sb.Append(" 100% can't be had.");
        return sb.ToString();
    }

    /// <summary>The route the checker found, with the levels kept and why (written to <see cref="RouteFile"/>).</summary>
    public static string Route(Spyro2GamePlan plan)
    {
        var sb = new StringBuilder(Line(plan)).AppendLine().AppendLine();
        foreach (var (level, why) in plan.Kept) sb.AppendLine("- " + why);
        if (plan.Kept.Count > 0) sb.AppendLine();
        sb.Append(plan.Result.Report());
        return sb.ToString();
    }

    /// <summary>Whether a game was made to keep every orb and talisman within reach (100%): its choice says so, or every new
    /// ground was made since 1.0.3, whose generator sees to it. An older game made without its displaced rewards may lose some
    /// orbs and still be finished.</summary>
    public static bool KeepsEveryReward(Generation.Spyro2RandomGameSettings? settings, IEnumerable<Spyro2NewGround> grounds) =>
        settings?.KeepRewards == true || grounds.All(g => g.CheckCompletion);

    /// <summary>Why Create BIN refuses a Spyro 2 Random Game, or null: the levels that now have a new ground (of those the
    /// game made, and any made since) are checked as the plan checks them.</summary>
    public static string? Refusal(IEnumerable<int> newGrounds, Func<int, IReadOnlySet<string>>? placed = null,
        Spyro2NewWorldPlan? world = null, bool keepRewards = false, Func<int, IReadOnlySet<string>>? carried = null)
    {
        var levels = newGrounds.Where(i => Spyro2NewWorld.FindLevel(i, world) is { Kind: Spyro2LevelKind.Level or Spyro2LevelKind.Homeworld }).Distinct().ToList();
        if (levels.Count == 0) return null;
        var made = levels.Select(l => new Spyro2NewGroundLogic(l)
        {
            Placed = placed?.Invoke(l) ?? new HashSet<string>(),
            Carried = carried?.Invoke(l) ?? new HashSet<string>(),
        }).ToList();
        var verdict = Verdict(made, everything: keepRewards, world: world);
        if (verdict.Finishable) return null;
        var map = Map(world);
        var lost = made.Select(m => (Level: LevelOf(m.Level, world), Lost: Lost(LevelOf(m.Level, world), m.Placed.Concat(m.Carried).ToHashSet(), map)))
            .Where(x => x.Lost.Count > 0).OrderByDescending(x => x.Lost.Count(l => l.Kind == "talisman"))
            .ThenByDescending(x => x.Lost.Count).ToList();
        string reason = keepRewards ? $"Keep all rewards reachable requires a route to 100%. {verdict.Refusal}"
            : $"This random Spyro 2 game can't be finished: {Missing(verdict.Result)}.";
        return reason + (lost.Count > 0 ? $" The new grounds of {string.Join(", ", lost.Take(6).Select(x => x.Level.Name))}{(lost.Count > 6 ? " and others" : "")} lose orbs or talismans whose tasks need their own ground: put back their own ground (Create › Put Back Its Own Ground) or make the Random Game again." : "");
    }

    // ---- What a new ground really holds (the Random Game's check after the levels are made) ----

    /// <summary>The people on a level's new ground whom Spyro does not reach from his start (by the scatter's walk: on foot, a
    /// held jump, a glide), and the gems he reaches. <paramref name="data"/>: the level as Create BIN writes it
    /// (<see cref="Spyro2Export.Preview"/>).</summary>
    public static Spyro2Reach Reach(Spyro2LevelData data, Func<Vector3f, bool>? talkerMay = null, IReadOnlyList<Vector3f>? stayNear = null,
        Spyro2LevelEdits? edits = null)
    {
        var lanes = Spyro2LampChase.Lanes(data.Level, edits);
        var floor = Spyro2ScatterFloor.From(data);
        var walk = floor.Walk(data.Start, requireReturn: true);
        HashSet<Spyro2ScatterFloor.Place>? dives = null;
        bool Reached(Vector3f p, bool treasure) => floor.Under(p, 24, treasure ? 96 : 160) is { } at &&
            (walk.ContainsKey(at) || treasure && (dives ??= floor.DiveSites(walk)).Contains(at));
        // Taken out: removed, or parked far under the ground (people revive, so a new ground parks them instead).
        static bool Gone(Spyro2Object o) => o.Removed || o.Position.Z < -4096;
        // Spots: walked plain level floor, a cell clear of everything else (3 cells, 96 units, round each object).
        var taken = new HashSet<(int, int)>();
        void Take(Vector3f p) { var (cx, cy) = Spyro2ScatterFloor.CellOf(p.X, p.Y); for (int dx = -3; dx <= 3; dx++) for (int dy = -3; dy <= 3; dy++) taken.Add((cx + dx, cy + dy)); }
        foreach (var o in data.Objects.Where(o => !Gone(o))) Take(o.Position);
        var spots = walk.Keys.Where(p => floor.IsPlain(p) && floor.IsLevel(p) && floor.Openness(p, 1) >= 1 && !floor.NearDoorway(floor.Point(p), 160)).OrderBy(p => p.X).ThenBy(p => p.Y).ThenBy(p => p.Layer).Select(floor.Point).ToList();
        Vector3f? SpotFor(Vector3f near, float lift, bool talker)
        {
            Vector3f? best = null; float bestD = float.MaxValue;
            foreach (var q in spots)
            {
                float d = (q.X - near.X) * (q.X - near.X) + (q.Y - near.Y) * (q.Y - near.Y);
                if (d >= bestD || taken.Contains(Spyro2ScatterFloor.CellOf(q.X, q.Y)) || talker && talkerMay is not null && !talkerMay(q)) continue;
                if (!lanes.Clear(q, talker ? 170 : 132) || talker && Spyro2TalkGround.Facing(floor, q, 0) is null) continue;
                best = q; bestD = d;
            }
            if (best is { } b) { Take(b); return b with { Z = b.Z + lift }; }
            return null;
        }
        int gems = 0, all = 0;
        List<(Spyro2Object, Vector3f?)> people = [], lostGems = [];
        foreach (var o in data.Objects.Where(o => !Gone(o)))
        {
            bool person = Spyro2Classes.Find(o.Class).Category == Spyro2ClassCategory.Npc && !Spyro2TerrainCompiler.Helpers.Contains(o.Class);
            if (o.Gems > 0) all += o.Gems;
            if (o.Gems <= 0 && !person) continue;
            // A person also needs floor in front of them for Spyro to stand on while they talk (Spyro2TalkGround).
            if (Reached(o.Position, o.Gems > 0) && (!Spyro2TalkGround.Talks(o) || Spyro2TalkGround.Facing(floor, o.Position, o.Heading) is not null)) { gems += o.Gems; continue; }
            // People who stand at a doorway or the boss's door (they open it, keep it) stay where the new ground put them.
            if (person && stayNear is not null && stayNear.Any(s => (s.X - o.Position.X) * (s.X - o.Position.X) + (s.Y - o.Position.Y) * (s.Y - o.Position.Y) < Spyro2Homeworlds.BossKeeperRadius * Spyro2Homeworlds.BossKeeperRadius))
            { people.Add((o, null)); continue; }
            // As high over the floor as it stands now (a gem floats a little over it, a checkpoint fairy 96).
            float lift = floor.Under(o.Position, 64, 400) is { } under ? Math.Clamp(o.Position.Z - floor.Point(under).Z, 0, person ? 128 : 64) : 0;
            var spot = SpotFor(o.Position, lift, person);
            if (person) people.Add((o, spot)); else lostGems.Add((o, spot));
        }
        return new Spyro2Reach(gems, all, people, lostGems) { Waiting = Spyro2OldThings.Waiting(data) };
    }
}

/// <summary>What Spyro reaches on a level (<see cref="Spyro2GameLogic.Reach"/>): the gems (of all the level's), and the people
/// and gems off his walk, each with the nearest free spot on it (null: none, or it stays).</summary>
public sealed record Spyro2Reach(int Gems, int AllGems, IReadOnlyList<(Spyro2Object Thing, Vector3f? Spot)> PeopleOff, IReadOnlyList<(Spyro2Object Thing, Vector3f? Spot)> GemsOff)
{
    /// <summary>Tasks whose giver waits for something that is not there (<see cref="Spyro2OldThings.Waiting"/>).</summary>
    public IReadOnlyList<string> Waiting { get; init; } = [];
    public int GemsOffValue => GemsOff.Sum(g => g.Thing.Gems);
}
