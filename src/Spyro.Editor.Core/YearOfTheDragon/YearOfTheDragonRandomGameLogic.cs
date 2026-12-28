using Spyro.Editor.Core.Logic;

namespace Spyro.Editor.Core.YearOfTheDragon;

/// <summary>How a task of Year of the Dragon fares on a new ground: it works there (played in the emulator), it relies on
/// a piece of the level's own ground (measured: the level keeps its own ground for it), or it has not been played on a new
/// ground yet (treated as not working: the level keeps its own ground until it is).</summary>
public enum YotdTaskOnNewGround { Works, OwnGround, Untried }

/// <summary>A task's standing on a new ground, why, and where that was found.</summary>
public sealed record YotdTaskFact(YotdTaskOnNewGround On, string Why, string? Evidence = null);

/// <summary>One thing a new ground broke: its level, what (a map id) and why, in words.</summary>
public sealed record YotdLogicBreak(int Level, string Id, string Name, string Why);

/// <summary>The randomizer's logic for Year of the Dragon (stage 2): the progression map (<c>Logic/Data/yotd.logic.json</c>)
/// played with what a made Random Game changes (<see cref="Check"/>). The game's own numbers are kept (eggs at the doors,
/// Moneybags' prices, 100 for the Sorceress, 149 eggs and 15,000 gems for the Super Bonus Round), there is no doorway
/// shuffle, so what a new ground can change is whether each thing in the level can still be got:
/// <list type="bullet">
/// <item>eggs, gems and gem holders lying on the ground are placed afresh on floor Spyro reaches from the start
/// (<see cref="YearOfTheDragonNewGroundObjects"/>): they stay;</item>
/// <item>a sub-area is reached through its doorway: on a new ground each stands in a frame the random level keeps, its
/// condition (a friend's first egg, a Moneybags payment) kept (<see cref="YearOfTheDragonSubDoorways"/>); a ground made
/// before that left the doorway at the old ground's place: the sub-area can't be reached;</item>
/// <item>a task (a person's errand, an egg thief's run, a friend's level's eggs) works or not on a new ground as
/// <see cref="Tasks"/> says; one that does not makes the level keep its own ground (<see cref="Check"/>'s culprits);</item>
/// <item>a homeworld made anew ("homeworlds too") keeps its doorways, their people and the boss's return; its vehicle,
/// Bianca's portal and Moneybags' chase as <see cref="Tasks"/> says.</item>
/// </list>
/// A game is handed out only when every goal in <see cref="RequiredGoals"/> can be reached: Buzz, Spike, Scorch, the
/// Sorceress and the Super Bonus Round (so all 150 eggs and every gem outside it).</summary>
public static class YearOfTheDragonRandomGameLogic
{
    /// <summary>The goals a Random Game must keep reachable.</summary>
    public static readonly IReadOnlyList<string> RequiredGoals = ["buzz", "spike", "scorch", "ending", "bonus", "hundred"];

    private const string Untried = "its task was made for the level's own ground and hasn't been played on a new ground yet";

    /// <summary>The tasks of the levels a Random Game can make anew, by the map's location (or connection) id: measured,
    /// played or not yet played. A task missing here is untried.</summary>
    public static readonly IReadOnlyDictionary<string, YotdTaskFact> Tasks = new Dictionary<string, YotdTaskFact>
    {
        ["sunnyvilla.egg0"] = new(YotdTaskOnNewGround.Works,
            "the mayor (placed afresh with his rhynoc) speaks once Spyro has flamed the rhynoc he watches (own word 10 names it) and gives the egg",
            "emulator 2026-11-22: random Sunny Villa (seed 2611 game): the mayor silent, rhynoc #58 flamed, the mayor spoke, egg 0 set (0x800703E1 bit 0)"),
        ["moltencrater.egg0"] = new(YotdTaskOnNewGround.Works,
            "the tiki lodge's chief (placed afresh) gives the egg when Spyro reaches him",
            "emulator 2026-11-22: random Molten Crater (seed 2611 game): Spyro walked to the chief (#92), he spoke, egg 0 set (0x800703E3 bit 0)"),
        ["cloudspires.egg0"] = new(YotdTaskOnNewGround.OwnGround,
            "the bellows Moneybags opens blow the clouds that carry Spyro to the cloud generator, and those clouds are moving pieces of Cloud Spires' own ground (each bellows restarts ground animations by number); a new ground has none",
            "Cloud Spires' overlay class 0x3E9 (0x80081D68): a timer from own word 0, then 0x80021EFC(own words 2/3, 252, 0), which restarts the level's ground-animation lists 0x8006E430; the bellows' places are never read"),
        ["charmedridge.egg0"] = new(YotdTaskOnNewGround.OwnGround, "the castle steps Moneybags raises are a piece of Charmed Ridge's own ground, and the fairy princess waits up them"),
        ["crystalislands.egg0"] = new(YotdTaskOnNewGround.OwnGround, "Moneybags' extending bridge spans a gap of Crystal Islands' own ground to the crystal tower"),
        ["desertruins.egg0"] = new(YotdTaskOnNewGround.OwnGround, "the Tomb of the Stone Golem's door is a piece of Desert Ruins' own ground"),
        ["bambooterrace.egg5"] = new(YotdTaskOnNewGround.OwnGround, "the egg thief runs a path laid over Bamboo Terrace's own ground"),
        ["crystalislands.egg5"] = new(YotdTaskOnNewGround.OwnGround, "the flying thief flies a path laid over Crystal Islands' own ground"),
        ["icypeak.egg0"] = new(YotdTaskOnNewGround.OwnGround, "Doug is freed with the cannon and ice blocks set across Icy Peak's own ground"),
        ["fireworksfactory.egg0"] = new(YotdTaskOnNewGround.OwnGround, "Handel's rocket is shot down with a cannon across Fireworks Factory's own ground"),
        ["bambooterrace.egg0"] = new(YotdTaskOnNewGround.OwnGround, "the pandas' path ends at a drawbridge of Bamboo Terrace's own ground"),
        ["middaygarden.egg2"] = new(YotdTaskOnNewGround.OwnGround, "the egg thief runs a path laid over Midday Garden's own ground"),
        ["midnightmountain.egg2"] = new(YotdTaskOnNewGround.OwnGround, "the egg thief runs a path laid over Midnight Mountain's own ground"),
        ["midnightmountain.moneybagschase"] = new(YotdTaskOnNewGround.OwnGround,
            "Moneybags runs his chase along a route laid over Midnight Mountain's own ground (the chase gives back every payment and the 150th egg)"),
        ["sunrisespring.egg0"] = new(YotdTaskOnNewGround.OwnGround, "Hunter's glide lesson is glided between ledges of Sunrise Spring's own ground"),
        ["middaygarden.doodad"] = new(YotdTaskOnNewGround.OwnGround, "the doodad Spyro spits a rock at stands above Enchanted Towers' doorway on Midday Garden's own ground"),
        // A homeworld made anew: its vehicle and Bianca's portal.
        ["balloon:sunrisespring>buzzsdungeon"] = new(YotdTaskOnNewGround.Untried, "the balloon's pieces and its five people's places were laid out for Sunrise Spring's own ground: not yet played on a new ground"),
        ["whirligig:middaygarden>spikesarena"] = new(YotdTaskOnNewGround.Untried, "the whirligig's pieces were laid out for Midday Garden's own ground (an \"everything new\" ground keeps them whole)"),
        ["rocket:eveninglake>scorchspit"] = new(YotdTaskOnNewGround.Untried, "the rocket's pieces were laid out for Evening Lake's own ground (an \"everything new\" ground keeps them whole)"),
        ["midnightmountain>sorceressslair"] = new(YotdTaskOnNewGround.Untried, "Bianca opens the Sorceress's portal at a place kept in the portal's own data, on Midnight Mountain's own ground: not yet moved with the portal"),
    };

    /// <summary>The map's Moneybags chase.</summary>
    public const string ChaseId = "midnightmountain.moneybagschase";

    /// <summary>The group of an "everything new" homeworld that keeps a way out working ("vehicle", "portal"; null: none),
    /// only where it was played on a new ground (<see cref="TogetherEvidence"/>): Sunrise Spring's balloon, Midday Garden's
    /// whirligig, Evening Lake's rocket and the way to the Sorceress, so the four homeworlds all take new grounds.
    /// What brings each vehicle out (Year of the Dragon USA Rev 1, read from the homeworld overlays' code 2026-11-28 and
    /// played): Midday Garden's whirligig (class 0x28B, 0x80080A7C) shows only while the level being
    /// played (0x8006C69C) is Midday Garden (20) and all five first eggs of Icy Peak, Enchanted Towers, Spooky Swamp,
    /// Bamboo Terrace and Sgt. Byrd's Base are got (egg bits 0x800703E0 + level, bit 0, the levels by the table
    /// 0x800670AC); it then moves to its pad (a one-point run in its own data, which moves with it), sets flag 23
    /// (0x80071667) and waits for Spyro; with one to four eggs it shows the half-built whirligig (class 690 + eggs). Evening
    /// Lake's rocket (class 0x204, 0x8007D4B0) always stands there and is ready (flag 24, 0x80071668) with the five first
    /// eggs of Frozen Altars, Lost Fleet, Fireworks Factory, Charmed Ridge and Bentley's Outpost. Sunrise Spring's balloon
    /// comes down when its five helpers (each shown by its level's first egg) stand at it. The earlier memory setup missed
    /// the level-being-played word (a warp by level index leaves it at Sunrise Spring's).</summary>
    public static string? TogetherKind(string connection) =>
        connection.StartsWith("balloon:", StringComparison.Ordinal) || connection.StartsWith("whirligig:", StringComparison.Ordinal) || connection.StartsWith("rocket:", StringComparison.Ordinal) ? "vehicle"
        : connection == "midnightmountain>sorceressslair" ? "portal" : null;

    /// <summary>Where each kept-whole homeworld piece was played on a new ground.</summary>
    public static readonly IReadOnlyDictionary<string, string> TogetherEvidence = new Dictionary<string, string>
    {
        ["vehicle"] = "emulator 2026-11-28 (all-new seed 2611, Sunrise Spring's new ground): with the five first eggs and Rocky's and the seal's door flags set in memory, the five people walked to the balloon at its new place, Rocky called them to the balloon, the basket came down, Spyro got in, 'Where to?', the ambush, Buzz's Dungeon loaded; "
            + "emulator 2026-11-28 (all-new seed 2611, all 23 places new, Midday Garden's new ground): with Midday Garden being played and its five first eggs set in memory, the whirligig stood on its pad at its new place with its five people round it, Doug called them over, Spyro got on, 'Where to? Stay Here / Sunrise Spring / Evening Lake', Evening Lake, the ambush, Spike's Arena loaded; "
            + "(same game, Evening Lake's new ground): with its five first eggs set the rocket stood ready at its new place with its builders, Spyro got in, 'Where to? Stay Here / Sunrise Spring / Spike's Arena / Midnight Mountain', Midnight Mountain, the ambush, Scorch's Pit loaded",
        ["portal"] = "emulator 2026-11-28 (same game, Midnight Mountain's new ground): with 100 eggs in memory Spyro came to the gate, Bianca spoke and went, the gate opened, Spyro walked into the portal where its data now opens it, the Sorceress's Lair loaded",
        ["chase"] = "emulator 2026-11-28 (same game): with the Sorceress's egg set in memory Moneybags stood at his new place, spoke when Spyro came near, ran along the new run over the floor and dropped gems when flamed",
    };

    /// <summary>A location's task standing on a new ground (null: nothing in it depends on the ground: an egg or gems lying
    /// there, a sub-area's).</summary>
    public static YotdTaskFact? TaskOf(LogicLocation location, string? ground)
    {
        if (Tasks.TryGetValue(location.Id, out var fact)) return fact;
        return ground switch
        {
            "person" => new(YotdTaskOnNewGround.Untried, Untried),
            "thief" => new(YotdTaskOnNewGround.OwnGround, "the egg thief runs a path laid over the level's own ground"),
            "level" => new(YotdTaskOnNewGround.Untried, "the friend's own errand belongs to the level's old ground"),
            _ => null,
        };
    }

    /// <summary>How the Random Game's checker is asked: the map's ending (the Sorceress), Buzz, Spike, Scorch and the Super
    /// Bonus Round (149 eggs and 15,000 gems, so every egg and gem outside it), and every level the game reaches.</summary>
    public static RandomGameLogicRules Rules { get; } = new() { Goals = [.. RequiredGoals.Where(g => g != "ending")], EveryLevel = true };

    /// <summary>What a level's new ground breaks, by the map: each thing it can no longer give, with why (empty: nothing).</summary>
    public static IReadOnlyList<YotdLogicBreak> Breaks(YearOfTheDragonLevel level, YotdNewGround? ground, LogicMap? map = null) => PlanOf(level, ground, map ?? LogicMap.Load("yotd")).Breaks;

    /// <summary>Why a level always keeps its own ground in a Random Game (a task on its main ground that does not work on a
    /// new one: <see cref="Tasks"/>), or null.</summary>
    public static string? KeepsOwnGround(YearOfTheDragonLevel level, LogicMap? map = null)
    {
        map ??= LogicMap.Load("yotd");
        string main = YearOfTheDragonSubDoorways.Key(level) + ".main";
        var grounds = GroundTypes(map);
        foreach (var l in map.Locations.Where(l => l.Region == main && l.Kind != "gems"))
            if (TaskOf(l, grounds.GetValueOrDefault(l.Id)) is { On: not YotdTaskOnNewGround.Works } fact) return $"'{l.Name}': {fact.Why}";
        foreach (var c in map.Connections.Where(c => c.From == main))
            if (Tasks.TryGetValue(c.Key, out var fact) && fact.On != YotdTaskOnNewGround.Works) return $"{c.Name ?? c.Key}: {fact.Why}";
        return null;
    }

    /// <summary>A level with a new ground as the map sees it (<see cref="LogicLevelPlan"/>, for <see cref="RandomGameLogic.Build"/>):
    /// its own regions, ways and things, each thing or way the new ground can no longer give made "never" (with why), and
    /// those breaks.</summary>
    public static (LogicLevelPlan Plan, List<YotdLogicBreak> Breaks) PlanOf(YearOfTheDragonLevel level, YotdNewGround? ground, LogicMap map, string? chestProblem = null)
    {
        string key = YearOfTheDragonSubDoorways.Key(level), main = key + ".main";
        var ids = map.Regions.Where(r => r.Level == key).Select(r => r.Id).ToHashSet(StringComparer.Ordinal);
        if (ids.Count == 0) throw new ArgumentException($"The map has no level '{key}'.");
        var grounds = GroundTypes(map);
        List<YotdLogicBreak> breaks = [];
        // Ways into the sub-areas: through a doorway the new ground keeps for it.
        List<LogicConnection> inner = [];
        Dictionary<string, string> shut = [];
        foreach (var way in map.Connections.Where(c => ids.Contains(c.From) && ids.Contains(c.To)))
        {
            if (way.From == main && way.To.StartsWith(key + ".sub", StringComparison.Ordinal) && int.TryParse(way.To[(key.Length + 4)..], out int area)
                && ground?.SubDoors?.Any(r => r.Length > 0 && r[0] == area) != true)
            {
                string why = $"{level.Name}'s doorway into sub-area {area} stayed where its old ground had it (the ground was made before the editor moved sub-area doorways): make {level.Name} again";
                inner.Add(way with { Needs = LogicNeed.Never(why) });
                breaks.Add(new(level.Index, way.Key, way.Name ?? way.Key, why));
                shut[way.To] = why;
            }
            else inner.Add(way);
        }
        // Tasks on the main ground (and, for a homeworld, its vehicle, Bianca's portal, the chase).
        List<LogicLocation> locations = [];
        List<string> broken = [];
        // "Everything new" (YearOfTheDragonEverythingNew): every main-area egg on the ground lies there to pick up, on floor
        // Spyro reaches from his start; a homeworld doorway that waited for a piece of the old ground opens on its eggs.
        var lyingEggs = ground?.Eggs?.ToHashSet();
        bool doorsOpened = ground?.OwnWords is { Count: > 0 };
        foreach (var l in map.Locations.Where(l => ids.Contains(l.Region)))
        {
            // What lies in a sub-area whose doorway is gone can't be got (so the checker lays what is missing to this level).
            if (shut.TryGetValue(l.Region, out string? gone)) { locations.Add(l with { Needs = LogicNeed.Never(gone) }); continue; }
            if (l.Region == main && l.Kind == "egg" && YearOfTheDragonEverythingNew.EggOf(l.Id, key) is int egg)
            {
                if (ground?.ThiefChases?.Any(c => c.EggNumber == egg) == true)
                {
                    locations.Add(l with { Task = "catch the egg thief on the new ground", ReliesOn = ["a thief's chase on reachable ground"] });
                    continue;
                }
                if (ground?.Tasks?.FirstOrDefault(t => t.Orb == egg) is { } asked)
                {
                    locations.Add(l with { Needs = LogicNeed.Nothing, Task = "somebody " + YearOfTheDragonTasks.Words(asked, []), ReliesOn = ["a new objective on the new ground"] });
                    continue;
                }
                if (lyingEggs?.Contains(egg) == true)
                {
                    locations.Add(l with { Needs = LogicNeed.Nothing, Task = "pick it up", ReliesOn = ["an egg to pick up on the new ground (everything new)"] });
                    continue;
                }
            }
            if (l.Region == main && doorsOpened && YearOfTheDragonEverythingNew.GroundDoorFlags.Any(f => f.Event == l.Id))
            {
                locations.Add(l with { Needs = LogicNeed.Nothing, Task = "nothing: the doorway opens on its eggs" });
                continue;
            }
            // Moneybags' chase run over the new ground (YearOfTheDragonEverythingNew.ChasePath): as the game has it.
            if (l.Id == ChaseId && ground?.Together?.Contains("chase") == true) { locations.Add(l); continue; }
            if (l.Region == main && !(l.Kind == "gems" && grounds.GetValueOrDefault(l.Id) == "person")
                && TaskOf(l, grounds.GetValueOrDefault(l.Id)) is { On: not YotdTaskOnNewGround.Works } fact)
            {
                string why = $"{level.Name}'s '{l.Name}': {fact.Why}";
                locations.Add(l with { Needs = LogicNeed.Never(why) });
                breaks.Add(new(level.Index, l.Id, l.Name ?? l.Id, why));
                broken.Add(l.Name ?? l.Id);
            }
            else locations.Add(l);
        }
        // A metal chest no supercharge track leads to keeps its gems (SuperchargeRules.HostedMetalChestBreakable): the
        // level's gems lying on the ground can't all be had.
        if (chestProblem is not null)
            for (int i = 0; i < locations.Count; i++)
            {
                var l = locations[i];
                if (l.Region != main || l.Kind != "gems" || grounds.GetValueOrDefault(l.Id) == "person") continue;
                locations[i] = l with { Needs = LogicNeed.Never(chestProblem) };
                breaks.Add(new(level.Index, l.Id, l.Name ?? l.Id, chestProblem));
            }
        // The level's other gems (creatures' drops and task rewards) come only when its tasks work.
        if (broken.Count > 0)
            for (int i = 0; i < locations.Count; i++)
            {
                var l = locations[i];
                if (l.Region != main || l.Kind != "gems" || grounds.GetValueOrDefault(l.Id) != "person") continue;
                string why = $"some of {level.Name}'s gems are rewards of tasks that don't work on its new ground ({string.Join(", ", broken)})";
                locations[i] = l with { Needs = LogicNeed.Never(why) };
                breaks.Add(new(level.Index, l.Id, l.Name ?? l.Id, why));
            }
        // Ways out of the level that rely on its ground (a homeworld's vehicle, Bianca's portal).
        Dictionary<string, LogicNeed> gates = [];
        foreach (var way in map.Connections.Where(c => ids.Contains(c.From) && !ids.Contains(c.To)))
        {
            if (!Tasks.TryGetValue(way.Key, out var fact) || fact.On == YotdTaskOnNewGround.Works) continue;
            // A vehicle or the way to the Sorceress kept whole on an "everything new" ground (YearOfTheDragonEverythingNew.Groups).
            if (TogetherKind(way.Key) is { } kind && ground?.Together?.Contains(kind) == true) continue;
            string why = $"{level.Name}'s {way.Name ?? way.Key}: {fact.Why}";
            gates[way.Key] = LogicNeed.Never(why);
            breaks.Add(new(level.Index, way.Key, way.Name ?? way.Key, why));
        }
        // Moneybags left out with the piece of the old ground he sold: his price is no longer asked.
        var opened = (ground?.OpenedRows ?? []).Select(r => YearOfTheDragonEverythingNew.GroundGates.GetValueOrDefault(r)).OfType<string>().ToHashSet(StringComparer.Ordinal);
        var plan = new LogicLevelPlan(key, main)
        {
            Regions = [.. map.Regions.Where(r => ids.Contains(r.Id))], Connections = inner, Locations = locations, KeepCosts = opened.Count == 0, Exit = main,
            Costs = opened.Count == 0 ? Array.Empty<LogicCost>() : map.Costs.Where(c => ids.Contains(c.Region) && !opened.Contains(c.Id)).ToList(),
            Gates = gates.Count > 0 ? gates : null,
        };
        return (plan, breaks);
    }

    /// <summary>Each location's "ground" note in the shipped map (free, sub, person, thief, level).</summary>
    public static IReadOnlyDictionary<string, string> GroundTypes(LogicMap map) => _grounds ??= ReadGrounds();
    private static Dictionary<string, string>? _grounds;
    private static Dictionary<string, string> ReadGrounds()
    {
        using var stream = typeof(LogicMap).Assembly.GetManifestResourceStream("Spyro.Editor.Core.Logic.Data.yotd.logic.json")
            ?? throw new InvalidDataException("Year of the Dragon's progression map is missing.");
        var root = System.Text.Json.Nodes.JsonNode.Parse(stream, documentOptions: new() { CommentHandling = System.Text.Json.JsonCommentHandling.Skip, AllowTrailingCommas = true });
        Dictionary<string, string> result = [];
        foreach (var node in root?["locations"]?.AsArray() ?? [])
            if (node?["id"]?.GetValue<string>() is { } id && node["ground"]?.GetValue<string>() is { } g) result[id] = g;
        return result;
    }

    /// <summary>The game as the checker sees it (<see cref="RandomGameLogic.Build"/>, host "yotd"): the shipped map, each
    /// level with a new ground in the edits plugged in (<see cref="PlanOf"/>).</summary>
    public static RandomGameLogicGame Game(YotdEdits edits, long seed = 0, LogicMap? map = null)
    {
        map ??= LogicMap.Load("yotd");
        var plans = YearOfTheDragonLevels.All.Where(l => edits.Find(l.Index, 0)?.NewGround is { IsEmpty: false })
            .Select(l => PlanOf(l, edits.Find(l.Index, 0)!.NewGround, map, YearOfTheDragonSupercharge.ChestProblem(l, edits.Find(l.Index, 0))).Plan).ToList();
        return RandomGameLogic.Build(map, plans, m => WithExtraHomeworld(m, edits.NewWorld), host: "yotd", seed: seed);
    }

    private static LogicMap WithExtraHomeworld(LogicMap map, YotdNewWorldPlan? world)
    {
        if (world is null || YearOfTheDragonNewWorld.Refusal(world) is not null) return map;
        string Main(int index) => YearOfTheDragonSubDoorways.Key(YearOfTheDragonLevels.All[index]) + ".main";
        string home = Main(world.Home);
        string entrance = Main(world.Entrance);
        string exit = Main(world.WayBack);
        const string extra = "extra-homeworld.main";
        var doorways = map.Connections.Where(c => c.From == home && c.Kind == "doorway").ToList();
        if (doorways.FirstOrDefault(c => c.To == entrance) is not { } entry) return map;

        // Copy the doorway requirements. Keep the original progression items and totals: collectibles inside a
        // copied level have their own save slots, but the checker still requires the original game's route.
        List<LogicRegion> regions = [.. map.Regions, new(extra, "extra-homeworld", world.Name)];
        List<LogicConnection> ways = [.. map.Connections.Select(c => c == entry ? c with { To = extra, TwoWay = false } : c)];
        var copies = world.Levels.Select((l, i) => (Source: Main(l.Source), Level: l, Key: $"extra-level-{i + 1}")).ToDictionary(l => l.Source);
        foreach (var door in doorways)
        {
            string to = door.To;
            string? name = door.Name;
            bool returns = false;
            if (door.To == exit) { to = home; name = $"Return from {world.Name}"; }
            else if (copies.TryGetValue(door.To, out var copy))
            {
                to = copy.Key + ".main";
                name = $"{copy.Level.Name}'s doorway";
                returns = true;
                regions.Add(new(to, copy.Key, copy.Level.Name));
            }
            ways.Add(door with { Id = extra + ">" + to, From = extra, To = to, TwoWay = returns, Name = name });
        }
        return map with { Regions = regions, Connections = ways };
    }

    /// <summary>Checks the game the edits make (<see cref="RandomGameLogic.Check"/> with <see cref="Rules"/>).</summary>
    public static RandomGameLogicVerdict Check(YotdEdits edits, long seed = 0, LogicMap? map = null) => RandomGameLogic.Check(Game(edits, seed, map), Rules);

    /// <summary>The fix loop's outcome in one plain line: the bosses, the Sorceress and the Super Bonus Round reached (or why
    /// not), and what was changed to get there.</summary>
    public static string Words(RandomGameLogicOutcome outcome)
    {
        var v = outcome.Verdict;
        if (!v.Finishable) return outcome.Words;
        var steps = v.Result;
        string line = $"This game can be finished: Buzz, Spike and Scorch beaten, the Sorceress beaten (the ending), 100% in the Atlas and the Super Bonus Round opened with all {LogicMap.Load("yotd").Items.FirstOrDefault(i => i.Id == "egg")?.Total ?? 150} eggs, every level reached ({v.RequiredLevels.Count}), in {v.Steps} steps.";
        return line + (outcome.Done.Count > 0 ? " To get there: " + string.Join(" ", outcome.Done) : "");
    }

    /// <summary>A level of the map by its key.</summary>
    public static YearOfTheDragonLevel? LevelOf(string key) => YearOfTheDragonLevels.All.FirstOrDefault(l => YearOfTheDragonSubDoorways.Key(l) == key);
}
