using System.Text;

namespace Spyro.Editor.Core.Logic;

public sealed record LogicCheckOptions
{
    /// <summary>Pay a price only when nothing else can be got (a player keeps the gems until a gate asks for them); false:
    /// pay every price that can be paid as soon as it can.</summary>
    public bool PayOnlyWhenStuck { get; init; } = true;
    /// <summary>Prices never paid (to see what a game is without them).</summary>
    public IReadOnlySet<string>? NeverPay { get; init; }
    /// <summary>Things never got (to see what a game is without them).</summary>
    public IReadOnlySet<string>? Skip { get; init; }
}

/// <summary>One step of the playthrough: a sphere (everything reachable with what the steps before gave) or one price paid.</summary>
public sealed record LogicStep(int Number, IReadOnlyList<string> NewRegions, IReadOnlyList<LogicLocation> Got, LogicCost? Paid, int GemsFound, int GemsInHand,
    IReadOnlyDictionary<string, int> Has)
{
    public string Describe(LogicMap map)
    {
        var sb = new StringBuilder($"Step {Number}: ");
        if (Paid != null) sb.Append($"pay {Paid.Gems:N0} gems: {Paid.Name ?? Paid.Id}");
        else
        {
            if (NewRegions.Count > 0) sb.Append("reach " + string.Join(", ", NewRegions.Select(r => map.Region(r)?.Name ?? r)) + "; ");
            var kinds = Got.GroupBy(l => l.Kind ?? "thing").Select(g => g.Key is "gems" or "gem" ? $"{g.Sum(l => l.Gives.TryGetValue(LogicMap.GemItem, out int n) ? n : 0):N0} gems"
                : $"{g.Count()} {LogicNeed.Plural(g.Key, g.Count())}");
            sb.Append("get " + string.Join(", ", kinds));
            var notable = Got.Where(l => l.Kind is not ("gems" or "gem" or "dragon" or "egg" or "key" or "chest")).Select(l => l.Name ?? l.Id).Take(12).ToList();
            if (notable.Count > 0) sb.Append(" (" + string.Join("; ", notable) + (Got.Count(l => l.Kind is not ("gems" or "gem" or "dragon" or "egg" or "key" or "chest")) > notable.Count ? "; …" : "") + ")");
        }
        sb.Append($" → gems {GemsFound:N0} found, {GemsInHand:N0} in hand");
        return sb.ToString();
    }
}

/// <summary>A goal's result: met or not, at which step, and what was still missing.</summary>
public sealed record LogicGoalResult(LogicGoal Goal, bool Met, int? Step, string Missing);

/// <summary>Something the playthrough could not do: a way that stayed shut, a thing not got, a price not paid, a region
/// nothing leads to; and what it was missing.</summary>
public sealed record LogicBlock(string What, string Id, string Name, string Missing);

public sealed record LogicResult(LogicMap Map, IReadOnlyList<LogicStep> Steps, IReadOnlyList<LogicGoalResult> Goals, IReadOnlyList<LogicBlock> Blocks,
    IReadOnlySet<string> Got, IReadOnlySet<string> Paid, IReadOnlySet<string> Reached, LogicState Final)
{
    /// <summary>The game's ending can be reached.</summary>
    public bool Finishable => Goal(Map.Goal)?.Met == true;
    /// <summary>Every location got and every price paid.</summary>
    public bool Everything => Got.Count == Map.Locations.Count && Paid.Count == Map.Costs.Count;
    public LogicGoalResult? Goal(string id) => Goals.FirstOrDefault(g => g.Goal.Id == id);

    /// <summary>The result in plain words: finishable or not, each goal, what blocks, then the route step by step.</summary>
    public string Report(bool route = true)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"{Map.Name}: {(Finishable ? "can be finished" : "CANNOT be finished")} ({Steps.Count} steps; {Got.Count} of {Map.Locations.Count} things got, {Paid.Count} of {Map.Costs.Count} prices paid; gems {Final.GemsFound:N0} found, {Final.GemsPaid:N0} paid).");
        foreach (var g in Goals)
            sb.AppendLine($"  goal {g.Goal.Name}: " + (g.Met ? $"met at step {g.Step}" : "NOT met — missing " + g.Missing));
        if (Blocks.Count > 0)
        {
            sb.AppendLine("  blocked:");
            foreach (var b in Blocks) sb.AppendLine($"    {b.What} {b.Name}: {b.Missing}");
        }
        if (route) foreach (var s in Steps) sb.AppendLine("  " + s.Describe(Map));
        return sb.ToString();
    }
}

/// <summary>The progression checker: plays a map sphere by sphere from nothing (what the map starts Spyro with). Each
/// sphere reaches every region the open ways lead to and gets everything there whose needs the spheres before gave; when
/// nothing more can be got a price is paid (the one that opens something still shut, then the cheapest, then the first
/// listed); this repeats until nothing changes. The result says whether the ending can be reached, which goals are met
/// at which step, what stays blocked and why, and the steps as a route a player could follow. The same map always gives
/// the same result.</summary>
public static class LogicChecker
{
    public static LogicResult Check(LogicMap map, LogicCheckOptions? options = null)
    {
        options ??= new LogicCheckOptions();
        var state = new LogicState(map.PaymentsReduceGems);
        state.Add(map.StartWith);
        var got = new HashSet<string>(StringComparer.Ordinal);
        var paid = new HashSet<string>(StringComparer.Ordinal);
        var steps = new List<LogicStep>();
        var goalStep = new Dictionary<string, int>(StringComparer.Ordinal);
        var skip = options.Skip ?? new HashSet<string>();
        var neverPay = options.NeverPay ?? new HashSet<string>();

        void Reach()
        {
            if (map.Region(map.Start) != null) state.Reached.Add(map.Start);
            bool changed;
            do
            {
                changed = false;
                foreach (var c in map.Connections)
                {
                    if (state.Reached.Contains(c.From) && !state.Reached.Contains(c.To) && c.Needs.Met(state)) { state.Reached.Add(c.To); changed = true; }
                    if (c.TwoWay && state.Reached.Contains(c.To) && !state.Reached.Contains(c.From) && c.Needs.Met(state)) { state.Reached.Add(c.From); changed = true; }
                }
            } while (changed);
        }
        void Goals(int step)
        {
            foreach (var g in map.Goals) if (!goalStep.ContainsKey(g.Id) && g.Needs.Met(state)) goalStep[g.Id] = step;
        }

        Reach();
        Goals(0);
        var before = new HashSet<string>(StringComparer.Ordinal) { map.Start };
        var unmetNames = new Func<HashSet<string>>(() =>
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var c in map.Connections) if (!(state.Reached.Contains(c.From) && state.Reached.Contains(c.To)) && !c.Needs.Met(state)) names.UnionWith(c.Needs.Names());
            foreach (var l in map.Locations) if (!got.Contains(l.Id) && !l.Needs.Met(state)) names.UnionWith(l.Needs.Names());
            foreach (var g in map.Goals) if (!g.Needs.Met(state)) names.UnionWith(g.Needs.Names());
            return names;
        });
        // What a price would open at once: the needs of shut ways out of reached regions and of things in reached regions.
        var nearNames = new Func<HashSet<string>>(() =>
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var c in map.Connections)
            {
                bool outward = state.Reached.Contains(c.From) && !state.Reached.Contains(c.To) || c.TwoWay && state.Reached.Contains(c.To) && !state.Reached.Contains(c.From);
                if (outward && !c.Needs.Met(state)) names.UnionWith(c.Needs.Names());
            }
            foreach (var l in map.Locations) if (!got.Contains(l.Id) && state.Reached.Contains(l.Region) && !l.Needs.Met(state)) names.UnionWith(l.Needs.Names());
            return names;
        });
        for (int number = 1; number < 100_000; number++)
        {
            Reach();
            var newRegions = map.Regions.Select(r => r.Id).Where(r => state.Reached.Contains(r) && !before.Contains(r)).ToList();
            before.UnionWith(newRegions);
            var sphere = map.Locations.Where(l => !got.Contains(l.Id) && !skip.Contains(l.Id) && state.Reached.Contains(l.Region) && l.Needs.Met(state)).ToList();
            LogicCost? pay = null;
            if (sphere.Count == 0 || !options.PayOnlyWhenStuck)
            {
                var wanted = unmetNames();
                var near = nearNames();
                pay = map.Costs.Select((c, i) => (c, i))
                    .Where(x => !paid.Contains(x.c.Id) && !neverPay.Contains(x.c.Id) && state.Reached.Contains(x.c.Region) && x.c.Needs.Met(state) && state.GemsInHand >= x.c.Gems)
                    .OrderBy(x => x.c.Gives.Keys.Any(near.Contains) ? 0 : x.c.Gives.Keys.Any(wanted.Contains) ? 1 : 2).ThenBy(x => x.c.Gems).ThenBy(x => x.i).Select(x => x.c).FirstOrDefault();
            }
            if (pay != null)
            {
                // One price a step (paid as soon as it can be when asked, else only when nothing more can be got).
                paid.Add(pay.Id);
                state.GemsPaid += pay.Gems;
                state.Add(pay.Gives);
                steps.Add(new LogicStep(number, newRegions, [], pay, state.GemsFound, state.GemsInHand, Snapshot(state)));
            }
            else if (sphere.Count > 0)
            {
                foreach (var l in sphere) { got.Add(l.Id); state.Add(l.Gives); }
                steps.Add(new LogicStep(number, newRegions, sphere, null, state.GemsFound, state.GemsInHand, Snapshot(state)));
            }
            else
            {
                if (newRegions.Count > 0) steps.Add(new LogicStep(number, newRegions, [], null, state.GemsFound, state.GemsInHand, Snapshot(state)));
                break;
            }
            Reach();
            Goals(number);
        }
        Reach();

        // What stayed blocked: the ways out of reached regions that stayed shut, things in reached regions not got, prices
        // not paid, and regions nothing open leads to.
        List<LogicBlock> blocks = [];
        foreach (var c in map.Connections)
        {
            if (state.Reached.Contains(c.From) && !state.Reached.Contains(c.To))
                blocks.Add(new LogicBlock("way", c.Key, $"{map.Region(c.From)?.Name ?? c.From} → {map.Region(c.To)?.Name ?? c.To}", c.Needs.Missing(state)));
            else if (c.TwoWay && state.Reached.Contains(c.To) && !state.Reached.Contains(c.From))
                blocks.Add(new LogicBlock("way", c.Key, $"{map.Region(c.To)?.Name ?? c.To} → {map.Region(c.From)?.Name ?? c.From}", c.Needs.Missing(state)));
        }
        foreach (var l in map.Locations.Where(l => !got.Contains(l.Id) && state.Reached.Contains(l.Region)))
            blocks.Add(new LogicBlock("thing", l.Id, l.Name ?? l.Id, skip.Contains(l.Id) ? "left out by choice" : l.Needs.Missing(state)));
        foreach (var c in map.Costs.Where(c => !paid.Contains(c.Id) && state.Reached.Contains(c.Region)))
            blocks.Add(new LogicBlock("price", c.Id, c.Name ?? c.Id, neverPay.Contains(c.Id) ? "not paid by choice" : !c.Needs.Met(state) ? c.Needs.Missing(state) : $"{c.Gems:N0} gems in hand (has {state.GemsInHand:N0})"));
        var linked = new HashSet<string>(map.Connections.Select(c => c.To).Concat(map.Connections.Where(c => c.TwoWay).Select(c => c.From)), StringComparer.Ordinal) { map.Start };
        foreach (var r in map.Regions.Where(r => !state.Reached.Contains(r.Id) && !linked.Contains(r.Id)))
            blocks.Add(new LogicBlock("region", r.Id, r.Name, "no way leads there"));
        int unreachedThings = map.Locations.Count(l => !state.Reached.Contains(l.Region));
        if (unreachedThings > 0)
            blocks.Add(new LogicBlock("summary", "unreached", "things in regions not reached", $"{unreachedThings} things ({string.Join(", ", map.Locations.Where(l => !state.Reached.Contains(l.Region)).GroupBy(l => l.Kind ?? "thing").Select(g => $"{g.Count()} {g.Key}"))})"));

        var goals = map.Goals.Select(g => new LogicGoalResult(g, goalStep.ContainsKey(g.Id), goalStep.TryGetValue(g.Id, out int s) ? s : null, g.Needs.Met(state) ? "" : g.Needs.Missing(state))).ToList();
        return new LogicResult(map, steps, goals, blocks, got, paid, state.Reached, state);
    }

    private static IReadOnlyDictionary<string, int> Snapshot(LogicState state) => new SortedDictionary<string, int>(state.Items, StringComparer.Ordinal);
}
