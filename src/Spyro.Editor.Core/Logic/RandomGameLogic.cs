using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Spyro.Editor.Core.Logic;

/// <summary>A Random Game as the checker sees it (shared by the three tabs; FORMAT.md "Random games"): the game as the
/// project makes it without random levels (<see cref="Baseline"/>: the shipped map with the host's own adjustments, such
/// as the end gate's numbers), the same with every remade place plugged in (<see cref="Map"/>, by
/// <see cref="LogicMap.WithLevel"/>), and the levels remade.</summary>
public sealed record RandomGameLogicGame(LogicMap Baseline, LogicMap Map, IReadOnlyList<string> Remade)
{
    /// <summary>"spyro1", "spyro2" or "yotd" (the route file's name follows it).</summary>
    public string Host { get; init; } = "";
    public long Seed { get; init; }
    public IReadOnlyList<RandomGameLogicProblem> RouteProblems { get; init; } = [];
}

/// <summary>What a Random Game must keep of its game: the goals that must be met and whether every level the game
/// reaches without random levels must still be reached ("the requirements and unlocks head to bosses and new levels").</summary>
public sealed record RandomGameLogicRules
{
    /// <summary>Goals that must be met besides the map's ending (ids); each only if the game without random levels meets
    /// it too.</summary>
    public IReadOnlyList<string> Goals { get; init; } = [];
    /// <summary>Every level the game without random levels reaches must be reached (default true).</summary>
    public bool EveryLevel { get; init; } = true;
    /// <summary>Levels that need not be reached (keys).</summary>
    public IReadOnlySet<string>? MayMiss { get; init; }
}

/// <summary>One thing that keeps a Random Game from being finished, in plain words, and the remade levels it is laid to
/// (most to blame first): a way that stays shut ("way"), a level nothing reaches ("level"), a goal never met ("goal").</summary>
public sealed record RandomGameLogicProblem(string Kind, string Id, string Words)
{
    public IReadOnlyList<string> Levels { get; init; } = [];
}

/// <summary>The checker's verdict on a Random Game: finishable or not, why not in plain words, the remade levels to blame,
/// and the route (the checker's steps).</summary>
public sealed record RandomGameLogicVerdict(RandomGameLogicGame Game, LogicResult Result, IReadOnlyList<RandomGameLogicProblem> Problems,
    IReadOnlyList<LogicGoal> Required, IReadOnlyList<string> RequiredLevels)
{
    public bool Finishable => Problems.Count == 0;
    /// <summary>The remade levels the problems are laid to, most to blame first.</summary>
    public IReadOnlyList<string> Offending => [.. Problems.SelectMany(p => p.Levels).Distinct(StringComparer.Ordinal)];
    /// <summary>The step by which every required goal is met and every required level reached (the route's length).</summary>
    public int Steps
    {
        get
        {
            int last = 0;
            foreach (var g in Required) if (Result.Goal(g.Id)?.Step is int s) last = Math.Max(last, s);
            foreach (string level in RequiredLevels) if (RandomGameLogic.LevelStep(Result, level) is int s) last = Math.Max(last, s);
            return last;
        }
    }

    /// <summary>One line for the result: "This game can be finished: the 5 bosses and the ending (Gnasty Gnorc beaten)
    /// reached in 5 steps; every level can be reached." or the refusal.</summary>
    public string Line
    {
        get
        {
            if (!Finishable) return Refusal;
            var map = Game.Map;
            var ending = map.FindGoal(map.Goal);
            int bosses = Required.Count(g => g.Id != map.Goal && g.Id.EndsWith("_beaten", StringComparison.Ordinal));
            string what = (bosses > 0 ? $"the {bosses} {(bosses == 1 ? "boss" : "bosses")} and " : "") + (ending != null ? $"the ending ({ending.Name.Replace(" (the ending)", "", StringComparison.Ordinal)})" : "its goals");
            string levels = RequiredLevels.Count > 0 ? $"; every level can be reached ({RequiredLevels.Count} levels)" : "";
            return $"This game can be finished: {what} reached in {Steps} steps{levels}.";
        }
    }

    /// <summary>Why the game cannot be finished, in plain words naming what is blocked ("CRAY's balloon from Beast Makers to
    /// Dream Weavers needs 50 dragons; only 47 can be reached before it.").</summary>
    public string Refusal => Finishable ? "" : "This game cannot be finished. " + string.Join(" ", Problems.Select(p => p.Words));
}

/// <summary>What the fix loop did and where it ended: the verdict after the last change and each change in words.</summary>
public sealed record RandomGameLogicOutcome(RandomGameLogicVerdict Verdict, IReadOnlyList<string> Done)
{
    public bool Finishable => Verdict.Finishable;
    /// <summary>The line to show: the verdict's line, with what was changed to get there.</summary>
    public string Words => Verdict.Line + (Done.Count > 0 ? (Finishable ? " To get there: " : " Tried: ") + string.Join(" ", Done) : "");
}

/// <summary>A tab's Random Game, as the fix loop works on it (<see cref="RandomGameLogic.FixAsync"/>). Each step returns
/// what it did in words, or null when it could do nothing (the loop goes on to the next step).</summary>
public interface IRandomGameLogicHost
{
    /// <summary>The game's logic as it stands now: every remade place with what it really holds and what Spyro can reach.</summary>
    RandomGameLogicGame Logic();
    /// <summary>Step 1: the collectibles that may move (treasure carried out of a full place, a locked chest with its key,
    /// orbs and eggs) placed again so the problems go, within the host's own rules.</summary>
    Task<string?> MoveCollectiblesAsync(RandomGameLogicVerdict verdict);
    /// <summary>Step 2: <paramref name="level"/> made again with another seed (<paramref name="attempt"/> 1, 2, …).</summary>
    Task<string?> RemakeAsync(string level, int attempt, RandomGameLogicVerdict verdict);
    /// <summary>Step 3: the place keeps the game's own level.</summary>
    Task<string?> KeepOriginalAsync(string level, RandomGameLogicVerdict verdict);
}

/// <summary>The logic of a Random Game, shared by the three tabs: build the game's map with each remade place
/// (<see cref="Build"/>), check it (<see cref="Check"/>: finishable, the plain-words refusal, the levels to blame, the
/// route), fix it in order (<see cref="FixAsync"/>: move collectibles, make the offending level again with another seed,
/// keep that place's original level) and keep the route in the project (<see cref="RandomGameRoute"/>). A whole check
/// is a few milliseconds.</summary>
public static class RandomGameLogic
{
    /// <summary>How many other seeds a level is tried with before its place keeps the game's own level.</summary>
    public const int RemakeTries = 2;

    /// <summary>The game's map with each plan plugged in. <paramref name="adjust"/> (optional) is the host's own change of
    /// the map, applied to the game without random levels and to the game with them alike: it may read the map it is
    /// given (an end gate that asks for every dragon the map holds).</summary>
    public static RandomGameLogicGame Build(LogicMap original, IEnumerable<LogicLevelPlan> plans, Func<LogicMap, LogicMap>? adjust = null, string host = "", long seed = 0)
    {
        adjust ??= m => m;
        var map = original;
        List<string> remade = [];
        foreach (var plan in plans)
        {
            map = map.WithLevel(plan);
            remade.Add(plan.Level);
        }
        return new RandomGameLogicGame(adjust(original), adjust(map), remade) { Host = host, Seed = seed };
    }

    /// <summary>Checks the game: it must meet the map's ending (and <see cref="RandomGameLogicRules.Goals"/>) and reach every
    /// level, each wherever the game without random levels does.</summary>
    public static RandomGameLogicVerdict Check(RandomGameLogicGame game, RandomGameLogicRules? rules = null)
    {
        rules ??= new RandomGameLogicRules();
        var baseline = LogicChecker.Check(game.Baseline);
        var result = LogicChecker.Check(game.Map);
        var map = game.Map;
        // What the game without random levels gets to is what the random game must get to.
        var required = new[] { game.Baseline.Goal }.Concat(rules.Goals).Distinct(StringComparer.Ordinal)
            .Where(id => baseline.Goal(id)?.Met == true).Select(id => map.FindGoal(id) ?? game.Baseline.FindGoal(id)!).ToList();
        var mayMiss = rules.MayMiss ?? new HashSet<string>();
        var requiredLevels = !rules.EveryLevel ? new List<string>() : [.. map.Levels.Union(game.Baseline.Levels, StringComparer.Ordinal).Where(l => !mayMiss.Contains(l) && Reached(baseline, game.Baseline, l))];

        // An unreachable reward can make the whole game look short. Deal with
        // its exact slot before blaming another level that shared its treasure.
        // This also catches a stranded key or exit with no effect on the totals.
        if (game.RouteProblems.Count > 0)
            return new RandomGameLogicVerdict(game, result, game.RouteProblems, required, requiredLevels);
        List<RandomGameLogicProblem> problems = [];
        var lost = requiredLevels.Where(l => !Reached(result, map, l)).ToList();
        var unmetGoals = required.Where(g => result.Goal(g.Id)?.Met != true).ToList();
        if (lost.Count > 0 || unmetGoals.Count > 0)
        {
            var shortfall = Shortfalls(game);
            var final = result.Final;
            // The ways that stay shut into a region of a level that must be reached (or that holds a goal's things).
            var wanted = new HashSet<string>(lost, StringComparer.Ordinal);
            foreach (var g in unmetGoals) foreach (var l in Givers(map, g.Needs)) if (map.Region(l.Region) is { } r && !result.Reached.Contains(r.Id)) wanted.Add(r.Level);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var c in map.Connections)
            {
                bool outward = result.Reached.Contains(c.From) && !result.Reached.Contains(c.To);
                bool back = c.TwoWay && result.Reached.Contains(c.To) && !result.Reached.Contains(c.From);
                if (!outward && !back) continue;
                string to = outward ? c.To : c.From, from = outward ? c.From : c.To;
                if (map.Region(to) is not { } toRegion || !wanted.Contains(toRegion.Level) || !seen.Add(c.Key)) continue;
                string name = c.Name ?? $"the way from {map.Region(from)?.Name ?? from} to {toRegion.Name}";
                var (words, blame) = Explain(map, c.Needs, final, shortfall, game.Remade, [map.Region(from)?.Level ?? "", toRegion.Level]);
                problems.Add(new RandomGameLogicProblem("way", c.Key, Sentence(name, words)) { Levels = blame });
            }
            if (lost.Count > 0)
            {
                var names = lost.Select(l => LevelName(game.Baseline, l)).ToList();
                var blame = problems.SelectMany(p => p.Levels).ToList();
                // A removed region or doorway has no blocked connection to explain in the new map.
                var missingWays = game.Baseline.Connections.Where(c => !map.Connections.Any(way => way.Key == c.Key)
                    && lost.Any(l => Touches(game.Baseline, c, l)));
                blame.AddRange(game.Remade.Where(r => !map.Levels.Contains(r) && lost.Contains(r) || missingWays.Any(c => Touches(game.Baseline, c, r))));
                string which = names.Count > 8 ? $"{names.Count} levels ({string.Join(", ", names.Take(6))} and {names.Count - 6} more)" : Join(names);
                problems.Add(new RandomGameLogicProblem("level", string.Join(",", lost), (problems.Count > 0 ? "So " : "") + which + " cannot be reached.") { Levels = [.. blame.Distinct(StringComparer.Ordinal)] });
            }
            foreach (var g in unmetGoals)
            {
                // A goal whose thing nothing gives any more (a boss's level made anew without him).
                var gone = g.Needs.Names().Where(item => !map.Locations.Any(l => l.Gives.ContainsKey(item)) && !map.Costs.Any(c => c.Gives.ContainsKey(item)) && !map.StartWith.ContainsKey(item)).Distinct().ToList();
                if (gone.Count > 0)
                {
                    var blame = game.Remade.Where(r => game.Baseline.Locations.Any(l => game.Baseline.Region(l.Region)?.Level == r && l.Gives.Keys.Any(gone.Contains))).ToList();
                    problems.Add(new RandomGameLogicProblem("goal", g.Id, $"{Capital(g.Name)} can never happen: nothing in the game gives it any more" +
                        (blame.Count > 0 ? $" ({Join(blame.Select(b => LevelName(map, b)))} made anew)." : ".")) { Levels = blame });
                }
                else
                {
                    var (why, blame) = Explain(map, g.Needs, final, shortfall, game.Remade, []);
                    problems.Add(new RandomGameLogicProblem("goal", g.Id, $"{Capital(g.Name)} cannot be reached." +
                        (why.Length > 0 && (problems.Count == 0 || blame.Any(l => !problems.Any(p => p.Levels.Contains(l)))) ? " " + Capital(why) + "." : ""))
                    {
                        Levels = [.. blame.Concat(problems.SelectMany(p => p.Levels)).Distinct(StringComparer.Ordinal)],
                    });
                }
            }
        }
        return new RandomGameLogicVerdict(game, result, problems, required, requiredLevels);
    }

    /// <summary>Checks the game and, while it cannot be finished, fixes it in order: (1) the collectibles that may move are
    /// placed again, (2) each offending level is made again with another seed (<paramref name="tries"/> seeds a level),
    /// (3) the offending places keep the game's own levels. Ends with the verdict after the last change: finishable, or
    /// the refusal in plain words.</summary>
    public static async Task<RandomGameLogicOutcome> FixAsync(IRandomGameLogicHost host, RandomGameLogicRules? rules = null, int tries = RemakeTries, CancellationToken cancel = default)
    {
        List<string> done = [];
        var verdict = Check(host.Logic(), rules);
        if (verdict.Finishable) return new(verdict, done);
        cancel.ThrowIfCancellationRequested();
        if (await host.MoveCollectiblesAsync(verdict) is { } moved)
        {
            done.Add(moved);
            verdict = Check(host.Logic(), rules);
            if (verdict.Finishable) return new(verdict, done);
        }
        HashSet<string> tried = new(StringComparer.Ordinal);
        HashSet<string> restored = new(StringComparer.Ordinal);
        while (!verdict.Finishable)
        {
            if (verdict.Offending.FirstOrDefault(tried.Add) is { } level)
            {
                for (int attempt = 1; attempt <= tries && !verdict.Finishable && verdict.Offending.Contains(level); attempt++)
                {
                    cancel.ThrowIfCancellationRequested();
                    if (await host.RemakeAsync(level, attempt, verdict) is not { } words) break;
                    done.Add(words);
                    verdict = Check(host.Logic(), rules);
                }
                continue;
            }
            if (verdict.Offending.FirstOrDefault(restored.Add) is not { } keep) break;
            cancel.ThrowIfCancellationRequested();
            if (await host.KeepOriginalAsync(keep, verdict) is not { } kept) continue;
            done.Add(kept);
            verdict = Check(host.Logic(), rules);
        }
        return new(verdict, done);
    }

    /// <summary>The same, for a host whose steps are not asynchronous (tests, a plan before anything is made).</summary>
    public static RandomGameLogicOutcome Fix(IRandomGameLogicHost host, RandomGameLogicRules? rules = null, int tries = RemakeTries) =>
        FixAsync(host, rules, tries).GetAwaiter().GetResult();

    /// <summary>The step a level was first reached at (0: from the start; null: never).</summary>
    public static int? LevelStep(LogicResult result, string level)
    {
        var map = result.Map;
        if (map.Region(map.Start)?.Level == level) return 0;
        foreach (var step in result.Steps) if (step.NewRegions.Any(r => map.Region(r)?.Level == level)) return step.Number;
        return null;
    }

    /// <summary>A level's name as the map words it (its first region's name).</summary>
    public static string LevelName(LogicMap map, string level) => map.Regions.FirstOrDefault(r => r.Level == level)?.Name is { } n
        ? n.Replace(" (made anew)", "", StringComparison.Ordinal).Replace(" (homeworld)", "", StringComparison.Ordinal) : level;

    private static bool Reached(LogicResult result, LogicMap map, string level) => map.Regions.Any(r => r.Level == level && result.Reached.Contains(r.Id));
    private static bool Touches(LogicMap map, LogicConnection c, string level) => map.Region(c.From)?.Level == level || map.Region(c.To)?.Level == level;

    /// <summary>Per remade level, how much less of each item it gives than the game's own level did (only items it is short of).</summary>
    public static IReadOnlyDictionary<string, IReadOnlyDictionary<string, int>> Shortfalls(RandomGameLogicGame game)
    {
        var result = new Dictionary<string, IReadOnlyDictionary<string, int>>(StringComparer.Ordinal);
        foreach (string level in game.Remade.Distinct())
        {
            var before = Gives(game.Baseline, level, possibleOnly: false);
            var after = Gives(game.Map, level, possibleOnly: true);
            var short_ = before.Where(p => p.Value > after.GetValueOrDefault(p.Key)).ToDictionary(p => p.Key, p => p.Value - after.GetValueOrDefault(p.Key), StringComparer.Ordinal);
            if (short_.Count > 0) result[level] = short_;
        }
        return result;
    }

    private static Dictionary<string, int> Gives(LogicMap map, string level, bool possibleOnly)
    {
        var sum = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var l in map.Locations)
        {
            if (map.Region(l.Region)?.Level != level || possibleOnly && l.Needs is LogicNever) continue;
            foreach (var (item, n) in l.Gives) sum[item] = sum.GetValueOrDefault(item) + n;
        }
        return sum;
    }

    private static IEnumerable<LogicLocation> Givers(LogicMap map, LogicNeed need)
    {
        var names = need.Names().ToHashSet(StringComparer.Ordinal);
        var regions = need.Regions().ToHashSet(StringComparer.Ordinal);
        foreach (var l in map.Locations) if (l.Gives.Keys.Any(names.Contains)) yield return l;
        foreach (var r in regions) if (map.Region(r) is { } region) yield return new LogicLocation(r, region.Id, new Dictionary<string, int>(), LogicNeed.Nothing);
    }

    /// <summary>A shut way's need in words ("needs 50 dragons; only 47 can be reached before it") and the remade levels it
    /// is laid to: those short of what it asks for (most short first), or the level whose way it is when it can never open.</summary>
    private static (string Words, List<string> Blame) Explain(LogicMap map, LogicNeed need, LogicState state, IReadOnlyDictionary<string, IReadOnlyDictionary<string, int>> shortfall,
        IReadOnlyList<string> remade, IReadOnlyList<string> ends)
    {
        List<string> parts = [];
        var blame = new List<(string Level, int By)>();
        void Short(string item)
        {
            foreach (var (level, items) in shortfall) if (items.TryGetValue(item, out int by)) blame.Add((level, by));
        }
        void Walk(LogicNeed n)
        {
            if (n.Met(state)) return;
            switch (n)
            {
                case LogicAll all: foreach (var p in all.Parts) Walk(p); break;
                case LogicCount { Event: true } e:
                    parts.Add($"needs {e.Describe()} first"); foreach (var i in e.Items) Short(i); break;
                case LogicCount c:
                    int has = c.Items.Sum(state.Count);
                    string what = c.Items.Count == 1 ? ItemName(map, c.Items[0], c.N) : string.Join(", ", c.Items.Select(i => ItemName(map, i, 2)));
                    parts.Add(c.N == 1 && c.Items.Count == 1 && has == 0 ? $"needs {what}" : $"needs {c.N:N0} {what}; only {has:N0} can be reached before it");
                    foreach (var i in c.Items) Short(i);
                    break;
                case LogicGems g:
                    string gems = ItemName(map, LogicMap.GemItem, g.N);
                    int had = g.Found ? state.GemsFound : state.GemsInHand;
                    parts.Add(g.Found ? $"needs {g.N:N0} {gems} found; only {had:N0} can be reached before it" : $"needs {g.N:N0} {gems} in hand; only {had:N0} can be had before it");
                    Short(LogicMap.GemItem);
                    break;
                case LogicNever never:
                    parts.Add("can never open: " + never.Why);
                    foreach (var e in ends) if (remade.Contains(e)) blame.Add((e, int.MaxValue));
                    break;
                case LogicReachNeed r:
                    parts.Add($"needs {map.Region(r.Region)?.Name ?? r.Region} reached first"); break;
                case LogicAny any:
                    parts.Add("needs one of: " + string.Join("; ", any.Parts.Select(p => p.Missing(state))));
                    foreach (var i in any.Names()) Short(i);
                    break;
                default: parts.Add("needs " + n.Missing(state)); break;
            }
        }
        Walk(need);
        return (string.Join(", and ", parts), [.. blame.OrderByDescending(b => b.By).Select(b => b.Level).Distinct()]);
    }

    /// <summary>An item's name as the map words it ("dragons", "treasure"), singular for one.</summary>
    public static string ItemName(LogicMap map, string item, int n)
    {
        if (map.Items.FirstOrDefault(i => i.Id == item)?.Name is not { } name)
            return item == LogicMap.GemItem ? "gems" : LogicNeed.Plural(item.Replace('_', ' ').Replace('.', ' '), n);
        return n == 1 && name.EndsWith("s", StringComparison.Ordinal) && name is not ("gems" or "treasure") ? name[..^1] : name;
    }

    private static string Sentence(string name, string words) => Capital(name) + " " + words + ".";
    private static string Capital(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
    private static string Join(IEnumerable<string> items)
    {
        var list = items.ToList();
        return list.Count <= 1 ? string.Concat(list) : string.Join(", ", list.Take(list.Count - 1)) + " and " + list[^1];
    }
}

/// <summary>A Random Game's route (<c>random-game-route.json</c> in the project; Spyro 2's <c>random-game-route-spyro2.json</c>,
/// Year of the Dragon's <c>random-game-route-yotd.json</c>): the checker's verdict and its steps, each with the places
/// newly reached, what is got there and what Spyro then has, so a player (or a script) can follow it.</summary>
public sealed record RandomGameRoute
{
    public const string FileName = "random-game-route.json";
    public const int SchemaVersion = 1;
    public int Schema { get; init; } = SchemaVersion;
    public string Host { get; init; } = "";
    public long Seed { get; init; }
    public bool Finishable { get; init; }
    public string Line { get; init; } = "";
    public int Steps { get; init; }
    public List<string> Remade { get; init; } = [];
    public List<string> Problems { get; init; } = [];
    /// <summary>What the fix loop changed to make the game finishable.</summary>
    public List<string> Fixed { get; init; } = [];
    public List<RandomGameRouteGoal> Goals { get; init; } = [];
    public List<RandomGameRouteStep> Route { get; init; } = [];

    public static RandomGameRoute From(RandomGameLogicVerdict verdict, IEnumerable<string>? fixedBy = null)
    {
        var map = verdict.Game.Map;
        var levelsBefore = new HashSet<string>(StringComparer.Ordinal);
        if (map.Region(map.Start) is { } start) levelsBefore.Add(start.Level);
        List<RandomGameRouteStep> steps = [];
        foreach (var s in verdict.Result.Steps)
        {
            var levels = s.NewRegions.Select(r => map.Region(r)?.Level).OfType<string>().Where(levelsBefore.Add).ToList();
            steps.Add(new RandomGameRouteStep
            {
                Number = s.Number, Words = s.Describe(map), Levels = levels,
                Reach = [.. s.NewRegions.Select(r => map.Region(r)?.Name ?? r)],
                Got = [.. s.Got.Select(l => new RandomGameRouteThing { Id = l.Id, Name = l.Name ?? l.Id, Kind = l.Kind ?? "", Level = map.Region(l.Region)?.Level ?? "", Gives = new(l.Gives) })],
                Paid = s.Paid?.Name ?? s.Paid?.Id, GemsFound = s.GemsFound, GemsInHand = s.GemsInHand, Has = new(s.Has),
            });
        }
        return new RandomGameRoute
        {
            Host = verdict.Game.Host, Seed = verdict.Game.Seed, Finishable = verdict.Finishable, Line = verdict.Line, Steps = verdict.Finishable ? verdict.Steps : verdict.Result.Steps.Count,
            Remade = [.. verdict.Game.Remade], Problems = [.. verdict.Problems.Select(p => p.Words)], Fixed = [.. fixedBy ?? []],
            Goals = [.. verdict.Result.Goals.Select(g => new RandomGameRouteGoal { Id = g.Goal.Id, Name = g.Goal.Name, Met = g.Met, Step = g.Step, Required = verdict.Required.Any(r => r.Id == g.Goal.Id) }),
                .. verdict.Required.Where(g => verdict.Result.Goal(g.Id) is null).Select(g => new RandomGameRouteGoal { Id = g.Id, Name = g.Name, Required = true })],
            Route = steps,
        };
    }

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };
    public static string PathFor(string projectRoot, string host = "spyro1") =>
        Path.Combine(projectRoot, host is "spyro1" or "" ? FileName : $"random-game-route-{host}.json");
    public static RandomGameRoute? Read(string projectRoot, string host = "spyro1")
    {
        string path = PathFor(projectRoot, host);
        if (!File.Exists(path)) return null;
        try { return JsonSerializer.Deserialize<RandomGameRoute>(File.ReadAllText(path), Json); }
        catch (JsonException) { return null; }
    }
    public void Save(string projectRoot)
    {
        string path = PathFor(projectRoot, Host), temp = path + ".tmp";
        File.WriteAllText(temp, ToJson());
        File.Move(temp, path, overwrite: true);
    }
    public string ToJson() => JsonSerializer.Serialize(this, Json);
    public static RandomGameRoute? FromJson(string json) { try { return JsonSerializer.Deserialize<RandomGameRoute>(json, Json); } catch (JsonException) { return null; } }
}

public sealed record RandomGameRouteGoal
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public bool Met { get; init; }
    public int? Step { get; init; }
    /// <summary>The game must meet it (the game without random levels does).</summary>
    public bool Required { get; init; }
}

/// <summary>One step of the route: the places newly reached (their levels), what is got, what Spyro has after it.</summary>
public sealed record RandomGameRouteStep
{
    public int Number { get; init; }
    public string Words { get; init; } = "";
    public List<string> Reach { get; init; } = [];
    public List<string> Levels { get; init; } = [];
    public List<RandomGameRouteThing> Got { get; init; } = [];
    public string? Paid { get; init; }
    public int GemsFound { get; init; }
    public int GemsInHand { get; init; }
    public Dictionary<string, int> Has { get; init; } = [];
}

public sealed record RandomGameRouteThing
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string Kind { get; init; } = "";
    public string Level { get; init; } = "";
    public Dictionary<string, int> Gives { get; init; } = [];
}
