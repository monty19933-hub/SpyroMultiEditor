using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Objectives;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.Logic;

/// <summary>One place of a Spyro the Dragon game made anew, as its logic sees it: what is in it (Random objects places
/// everything on the level's walk, so all of it is got on foot), its locked chest with the key in the same level, and a
/// homeworld's doorways and balloonist.</summary>
public sealed record Spyro1LogicPlace(int LevelId)
{
    public int Treasure { get; init; }
    public int Dragons { get; init; }
    /// <summary>Egg thieves' eggs.</summary>
    public int Eggs { get; init; }
    /// <summary>Year of the Dragon eggs (the game counts them with its own eggs, 0x80075810).</summary>
    public int YotdEggs { get; init; }
    public int Orbs { get; init; }
    public bool LockedChest { get; init; }
    public string? RouteProblem { get; init; }
    /// <summary>A homeworld's doorways: the levels they lead to (null: every level of its world).</summary>
    public IReadOnlyCollection<int>? Doorways { get; init; }
    /// <summary>A homeworld's balloonist stands in it (false: Spyro cannot fly on, nor back).</summary>
    public bool Balloonist { get; init; } = true;
}

/// <summary>Spyro the Dragon's side of <see cref="RandomGameLogic"/>: a Random Game's places (from its record, its plan, or
/// the project's built levels as Create BIN takes them) plugged into the game's map, with the doorway to Gnasty's Loot
/// asking for what the project's end goal asks of the game as it now holds.</summary>
public static class Spyro1RandomGameLogic
{
    public const string Host = "spyro1";
    private static LogicMap? _map;
    /// <summary>The shipped map (Data/spyro1.logic.json).</summary>
    public static LogicMap Map => _map ??= LogicMap.Load("spyro1");

    /// <summary>The ending, every boss and every level (Gnasty's Loot too: it is a level of the game).</summary>
    public static RandomGameLogicRules Rules { get; } = new()
    {
        Goals = ["toasty_beaten", "doctorshemp_beaten", "blowhard_beaten", "metalhead_beaten", "jacques_beaten", "hundred"],
        EveryLevel = true,
    };

    public const string LootDoorway = "gnastysworld>gnastysloot";

    /// <summary>The place's level as the map sees it.</summary>
    public static LogicLevelPlan Plan(Spyro1LogicPlace place)
    {
        var slot = RandomGameSlots.Find(place.LevelId) ?? throw new ArgumentException($"Level {place.LevelId} is not a place of Spyro the Dragon.");
        var gives = new Dictionary<string, int>(StringComparer.Ordinal);
        void Add(string item, int n) { if (n > 0) gives[item] = gives.GetValueOrDefault(item) + n; }
        Add(LogicMap.GemItem, place.Treasure); Add("dragon", place.Dragons); Add("egg", place.Eggs + place.YotdEggs); Add("orb", place.Orbs);
        List<LogicReachGroup> groups =
        [
            new("foot", gives) { Kind = "level", Name = $"{slot.Name} (made anew): what stands on its walk", Evidence = "Random objects places on the walked floor (LevelScatter, FloorGrid.Walk); counted from the level's objects" },
        ];
        if (place.LockedChest)
        {
            groups.Add(new LogicReachGroup("foot", new Dictionary<string, int> { [$"key.{slot.Key}"] = 1 }) { Kind = "key", Name = $"{slot.Name}'s key" });
            groups.Add(new LogicReachGroup("", new Dictionary<string, int> { ["lockedchest"] = 1 }) { Kind = "chest", Name = $"{slot.Name}'s locked chest", Needs = LogicNeed.Item($"key.{slot.Key}") });
        }
        // A boss's level made anew has no boss (his dragon stands as a plain statue): the place is played all the same.
        // Gnasty Gnorc's is not: the ending happens there (RandomGameSlots.Kept keeps it).
        if (slot.Role == RandomGameRole.Boss && slot.LevelId != 63)
            groups.Add(new LogicReachGroup("foot", new Dictionary<string, int> { [$"{slot.Key}_beaten"] = 1 }) { Kind = "event", Name = $"{slot.Name}'s place played (made anew: no boss)" });
        Dictionary<string, LogicNeed> gates = new(StringComparer.Ordinal);
        if (slot.Role == RandomGameRole.Homeworld)
        {
            int world = slot.LevelId / 10;
            foreach (var level in RandomGameSlots.SpyroTheDragon.Where(s => s.LevelId / 10 == world && s.LevelId != slot.LevelId))
                if (place.Doorways != null && !place.Doorways.Contains(level.LevelId))
                    gates[$"{slot.Key}>{level.Key}"] = LogicNeed.Never($"{slot.Name} made anew has no doorway to {level.Name}");
            if (!place.Balloonist)
                foreach (var c in Map.Connections.Where(c => c.Kind == "balloon" && Map.Region(c.From)?.Level == slot.Key))
                    gates[c.Key] = LogicNeed.Never($"{slot.Name} made anew has no balloonist");
        }
        return LogicLevelPlan.FromReach(new LogicReach(slot.Key, slot.Name, groups) { Gates = gates.Count > 0 ? gates : null });
    }

    /// <summary>The game with these places made anew; the doorway to Gnasty's Loot asks for what <paramref name="goal"/>
    /// asks (the project's end goal; null: the game's own rule).</summary>
    public static RandomGameLogicGame Build(IEnumerable<Spyro1LogicPlace> places, ObjectiveEndGoal? goal = null, long seed = 0) =>
        BuildPlaces(places.OrderBy(p => p.LevelId).ToList(), goal, seed);

    private static RandomGameLogicGame BuildPlaces(List<Spyro1LogicPlace> places, ObjectiveEndGoal? goal, long seed)
    {
        var game = RandomGameLogic.Build(Map, places.Select(Plan), EndGate(goal ?? ObjectiveEndGoal.Everything), Host, seed);
        return game with
        {
            RouteProblems = [.. places.Where(p => p.RouteProblem != null).Select(p =>
            {
                string key = RandomGameSlots.Find(p.LevelId)!.Key;
                return new RandomGameLogicProblem("route", key, p.RouteProblem!) { Levels = [key] };
            })],
        };
    }

    /// <summary>The doorway to Gnasty's Loot (and 100%) as the finished game asks: with the game's own rule, every dragon,
    /// egg and orb the game holds (Create BIN writes the game's totals: NativeDragonTotals, NativeEggTotals) and 12,000
    /// treasure; a whole-game total of dragons, eggs and orbs; or a percentage (up to 100 the same as everything; above 100
    /// it can only be had with Gnasty's Loot's own treasure, so the doorway never opens).</summary>
    public static Func<LogicMap, LogicMap> EndGate(ObjectiveEndGoal goal) => map =>
    {
        int Total(string item) => map.Locations.Sum(l => l.Gives.GetValueOrDefault(item));
        int dragons = Total("dragon"), eggs = Total("egg"), orbs = Total("orb");
        var everything = LogicNeed.All(LogicNeed.Item("dragon", dragons), LogicNeed.Item("egg", eggs), new LogicGems(12000, true),
            orbs > 0 ? LogicNeed.Item("orb", orbs) : LogicNeed.Nothing);
        // The retail label says twelve eggs even when a guest egg and orb are required.
        // Describe the same inventory totals that the gate and the exporter actually use.
        static string Count(int n, string kind) => $"{n} {kind}{(n == 1 ? "" : "s")}";
        string items = Count(dragons, "dragon") + ", " + Count(eggs, "egg") +
            (orbs > 0 ? ", " + Count(orbs, "orb") : "") + ", 12,000 treasure";
        LogicNeed gate = goal.Kind switch
        {
            ObjectiveGoalKind.Total => new LogicCount(["dragon", "egg", "orb"], goal.Value),
            ObjectiveGoalKind.Percent when goal.Value > 100 => LogicNeed.Never($"the end goal asks for {goal.Value}% complete, and above 100% only Gnasty's Loot's own treasure counts"),
            _ => everything,
        };
        return map with
        {
            Connections = [.. map.Connections.Select(c => c.Key == LootDoorway ? c with { Needs = gate } : c)],
            Goals = [.. map.Goals.Select(g => g.Id switch
            {
                "hundred" => g with { Needs = everything, Name = $"100% ({items})" },
                "loot" when goal.Kind != ObjectiveGoalKind.Everything => g with { Name = "Gnasty's Loot opened" },
                "loot" when orbs > 0 => g with { Name = $"Gnasty's Loot opened ({items})" },
                _ => g,
            })],
        };
    };

    /// <summary>The places a Random Game's record says were made anew, with what each got.</summary>
    public static IReadOnlyList<Spyro1LogicPlace> FromRecord(RandomGameRecord record) =>
        [.. record.Made.Where(m => m.Made && RandomGameSlots.Find(m.LevelId) != null).Select(m =>
        {
            var slot = RandomGameSlots.Find(m.LevelId)!;
            bool home = slot.Role == RandomGameRole.Homeworld;
            return new Spyro1LogicPlace(m.LevelId)
            {
                Treasure = m.Treasure, Dragons = m.Dragons, Eggs = m.Thieves, YotdEggs = m.YotdEggs, Orbs = m.Orbs, LockedChest = m.LockedChest,
                // (The record counts doorways: the ones missing are taken from the end of the world's levels.)
                Doorways = home ? WorldLevels(slot).Take(m.Doorways).ToList() : null, Balloonist = !home || m.Exit,
            };
        })];

    /// <summary>The places a plan makes anew, each holding everything planned for it.</summary>
    public static IReadOnlyList<Spyro1LogicPlace> FromPlan(RandomGamePlan plan) =>
        [.. plan.Levels.Select(l => new Spyro1LogicPlace(l.LevelId)
        {
            Treasure = l.Treasure, Dragons = l.Dragons, Eggs = l.Thieves, YotdEggs = l.YotdEggs, Orbs = l.Orbs, LockedChest = l.LockedChest,
            Doorways = l.Homeworld ? WorldLevels(l.Slot).Take(l.Level.Doorways).ToList() : null, Balloonist = true,
        })];

    /// <summary>A level built in a place of the game (a saved scene), counted from its objects as Create BIN takes them:
    /// treasure (each object's value), dragon statues, egg thieves, orbs and Year of the Dragon eggs, a locked chest with a
    /// key, a homeworld's doorways and balloonist.</summary>
    public static Spyro1LogicPlace FromScene(SceneDocument scene, int levelId)
    {
        var objects = scene.Objects.Select(o => o.Value).Where(m => !m.IsRemoved).ToList();
        var slot = RandomGameSlots.Find(levelId);
        bool home = slot?.Role == RandomGameRole.Homeworld;
        string? problem = null;
        // Read the final scene after object imports and row fitting. Generated levels
        // retain their design and placement identifiers. Leave blank projects alone.
        if (scene.Design is { Count: > 0 } && scene.RandomObjects is { Count: > 0 })
        {
            var floor = new LevelFill.FloorGrid(scene);
            var route = floor.RewardWalk(scene.Spawn, scene.Swimming);
            bool OnRoute(Scene.Moby m)
            {
                var p = m.Position;
                // Enemy treasure drops at the actor's feet. Some models have a high
                // pivot (the Tin Soldier stands 54.5 units above its floor). Check
                // the same ground anchor the importer used, even between storeys.
                if (!m.IsGemLike && m.TreasureValue > 0 && UniversalGroundOffsets.For(m.ClassId) is float lift)
                    p = p with { Z = p.Z - lift };
                if (floor.OnRewardFloor(p, route)) return true;
                return scene.Swimming && m.IsGemLike &&
                    floor.DiveBed(p.X, p.Y, p.Z - Exporting.NativeSwimming.TreasureOverBed, route) != null;
            }
            bool Count(Scene.Moby m)
            {
                if (m.TreasureValue <= 0 && !m.IsKey && !m.IsLockedChestShell && !WorldAccess.IsBalloonist(m)
                    && !CrossoverBonus.IsJapanese(m.ClassId) && m.ClassId is not (LevelCompletionCheck.DragonStatueClass
                        or LevelCompletionCheck.EggThiefClass or LevelCompletionCheck.ReturnHomeClass
                        or ObjectiveCollectibles.EggClass or ObjectiveCollectibles.OrbClass)) return true;
                if (OnRoute(m)) return true;
                problem ??= $"{scene.Name} has no return route to {(string.IsNullOrWhiteSpace(m.Label) ? "an object" : m.Label)} at ({m.Position.X:0}, {m.Position.Y:0}, {m.Position.Z:0}).";
                return false;
            }
            objects = objects.Where(Count).ToList();
            if (objects.Count(m => m.IsLockedChestShell) > objects.Count(m => m.IsKey))
                problem ??= $"{scene.Name} needs a reachable key for its locked chest.";
        }
        return new Spyro1LogicPlace(levelId)
        {
            RouteProblem = problem,
            // A metal chest's treasure counts only when a supercharge can break it there (SuperchargeRules), or a superflame
            // power-up stands in the level (Powers.Spyro1Powers: its enemies are the level's own).
            Treasure = objects.Where(m => m.ClassId != SuperchargeRules.Spyro1MetalChestClass || SuperchargeRules.MetalChestBreakable(scene, m.Position)
                    || objects.Any(o => o.ClassId == Powers.Spyro1Powers.GateClass))
                .Sum(m => m.TreasureValue),
            Dragons = objects.Count(m => m.ClassId == LevelCompletionCheck.DragonStatueClass),
            Eggs = objects.Count(m => m.ClassId == LevelCompletionCheck.EggThiefClass),
            YotdEggs = objects.Count(m => m.ClassId == ObjectiveCollectibles.EggClass),
            Orbs = objects.Count(m => m.ClassId == ObjectiveCollectibles.OrbClass),
            LockedChest = objects.Any(m => m.IsLockedChestShell) && objects.Any(m => m.IsKey),
            Doorways = home ? [.. (scene.Portals ?? []).Select(p => p.DestinationLevelId)] : null,
            Balloonist = !home || WorldAccess.HasBalloonist(objects),
        };
    }

    /// <summary>A homeworld's levels in the game's order.</summary>
    public static IEnumerable<int> WorldLevels(RandomGameSlot homeworld) =>
        RandomGameSlots.SpyroTheDragon.Where(s => s.LevelId / 10 == homeworld.LevelId / 10 && s.LevelId != homeworld.LevelId).Select(s => s.LevelId);

    /// <summary>The world (1-6) a place belongs to.</summary>
    public static int World(int levelId) => levelId / 10;
}

/// <summary>What a Spyro the Dragon Random Game carries out of places with no save rows for all they were to hold
/// (treasure, orbs, Year of the Dragon eggs, a locked chest with its key): only to a later place of the SAME world, so the
/// treasure and eggs a balloonist or the doorway to Gnasty's Loot counts never move past them. What no place of its world
/// takes stays owed (<see cref="Left"/>): the fix loop then puts it in a roomy place of that world or an earlier one
/// (<see cref="Takers"/>; earlier never makes a gate dearer), and says so.</summary>
public sealed class Spyro1Carry
{
    /// <summary>What a world owes: treasure, orbs, eggs, the places whose locked chest and key are still to go in, and
    /// the places it all comes from (in words).</summary>
    public sealed record Owed(int Treasure, int Orbs, int Eggs, IReadOnlyList<int> LockedChests, string From)
    {
        public static Owed None { get; } = new(0, 0, 0, [], "");
        public bool Any => Treasure > 0 || Orbs > 0 || Eggs > 0 || LockedChests.Count > 0;
    }
    private readonly Dictionary<int, Owed> _owed = [];

    /// <summary>What <paramref name="levelId"/>'s place could not hold (negative counts are taken as nothing).</summary>
    public void Owe(int levelId, string name, int treasure, int orbs = 0, int eggs = 0, bool lockedChest = false)
    {
        int world = Spyro1RandomGameLogic.World(levelId);
        var was = _owed.GetValueOrDefault(world) ?? Owed.None;
        bool adds = treasure > 0 || orbs > 0 || eggs > 0 || lockedChest;
        _owed[world] = was with
        {
            Treasure = was.Treasure + Math.Max(0, treasure), Orbs = was.Orbs + Math.Max(0, orbs), Eggs = was.Eggs + Math.Max(0, eggs),
            LockedChests = lockedChest ? [.. was.LockedChests, levelId] : was.LockedChests,
            From = !adds || was.From.Split(" and ").Contains(name) ? was.From : was.From.Length == 0 ? name : was.From + " and " + name,
        };
    }

    /// <summary>What a roomy place of the world takes: all its world's treasure, orbs and eggs up to its room, and one locked
    /// chest with its key when it has none of its own.</summary>
    public Owed Take(int levelId, int orbRoom, int eggRoom, bool canTakeLockedChest, bool canTakeTreasure = true)
    {
        int world = Spyro1RandomGameLogic.World(levelId);
        if (_owed.GetValueOrDefault(world) is not { Any: true } owed) return Owed.None;
        int orbs = Math.Min(owed.Orbs, Math.Max(0, orbRoom)), eggs = Math.Min(owed.Eggs, Math.Max(0, eggRoom));
        IReadOnlyList<int> chest = canTakeLockedChest && owed.LockedChests.Count > 0 ? [owed.LockedChests[0]] : [];
        int treasure = canTakeTreasure ? owed.Treasure : 0;
        var left = owed with { Treasure = owed.Treasure - treasure, Orbs = owed.Orbs - orbs, Eggs = owed.Eggs - eggs, LockedChests = [.. owed.LockedChests.Skip(chest.Count)] };
        _owed[world] = left.Any ? left : Owed.None;
        return new Owed(treasure, orbs, eggs, chest, owed.From);
    }

    /// <summary>Only a locked chest with its key (a place with rows for four more objects but not for the world's treasure).</summary>
    public Owed TakeLockedChest(int levelId)
    {
        int world = Spyro1RandomGameLogic.World(levelId);
        if (_owed.GetValueOrDefault(world) is not { LockedChests.Count: > 0 } owed) return Owed.None;
        var left = owed with { LockedChests = [.. owed.LockedChests.Skip(1)] };
        _owed[world] = left.Any ? left : Owed.None;
        return new Owed(0, 0, 0, [owed.LockedChests[0]], owed.From);
    }

    /// <summary>The note a place carries when its locked chest and key went to another place of its world.</summary>
    public const string PairWentNote = "Its locked chest and key went to";

    /// <summary>What each world still owes once a game is made: what its places in the game were to hold of their own
    /// (their place's share: treasure, orbs, eggs) less what they hold, so treasure one place took for another counts
    /// against its world's shortfall; and every place's locked chest with its key that no place of the game holds (its own
    /// is missing and the place it went to, if any, is not in the game). <paramref name="inGame"/>: the place's built level
    /// goes into the game (not left out).</summary>
    public static Spyro1Carry Still(RandomGameRecord record, RandomGamePlan plan, Func<int, bool> inGame)
    {
        var carry = new Spyro1Carry();
        var made = record.Made.Where(m => m.Made && inGame(m.LevelId) && plan.For(m.LevelId) != null).ToList();
        foreach (var world in made.GroupBy(m => Spyro1RandomGameLogic.World(m.LevelId)).OrderBy(g => g.Key))
        {
            int Own(Func<RandomGameLevel, int> f) => world.Sum(m => f(plan.For(m.LevelId)!));
            int treasure = Own(l => l.Treasure) - world.Sum(m => m.Treasure), orbs = Own(l => l.Orbs) - world.Sum(m => m.Orbs), eggs = Own(l => l.YotdEggs) - world.Sum(m => m.YotdEggs);
            var shortOf = world.Where(m => plan.For(m.LevelId) is { } l && (m.Treasure < l.Treasure || m.Orbs < l.Orbs || m.YotdEggs < l.YotdEggs)).ToList();
            if (shortOf.Count == 0) continue;
            carry.Owe(shortOf[0].LevelId, string.Join(" and ", shortOf.Select(m => m.Place)), treasure, orbs, eggs);
        }
        foreach (var m in made.Where(m => plan.For(m.LevelId)!.LockedChest && !m.LockedChest))
        {
            string? to = m.Notes.FirstOrDefault(n => n.StartsWith(PairWentNote, StringComparison.Ordinal))?[PairWentNote.Length..].Trim().TrimEnd('.');
            if (to != null && made.Any(x => x.Place == to && x.LockedChest)) continue;
            carry.Owe(m.LevelId, m.Place, 0, lockedChest: true);
        }
        return carry;
    }

    /// <summary>What each world still owes (worlds 1-6).</summary>
    public IReadOnlyDictionary<int, Owed> Left => _owed.Where(p => p.Value.Any).ToDictionary(p => p.Key, p => p.Value);

    /// <summary>The places that may take what <paramref name="world"/> owes, best first: its own, then earlier worlds'
    /// (latest first); never a later world's.</summary>
    public static IEnumerable<int> Takers(int world, IEnumerable<int> remade) =>
        remade.Where(id => Spyro1RandomGameLogic.World(id) <= world && RandomGameSlots.Find(id)?.Role != RandomGameRole.Bonus)
            .OrderByDescending(Spyro1RandomGameLogic.World).ThenBy(id => id);
}
