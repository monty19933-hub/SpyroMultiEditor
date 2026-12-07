using JValue = System.Text.Json.Nodes.JsonValue;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Spyro.Editor.Core.Logic;

/// <summary>A place Spyro can stand in: part of a level or homeworld (its level key), reached through connections.</summary>
public sealed record LogicRegion(string Id, string Level, string Name)
{
    public string? Evidence { get; init; }
}

/// <summary>A way from one region to another (a doorway, a portal, a bridge, a wall, a ladder) and what it needs.
/// Two-way ways (the default for doorways: Exit Level always takes Spyro back) are walked both ways.</summary>
public sealed record LogicConnection(string From, string To, LogicNeed Needs)
{
    /// <summary>Its id (default "from>to"): a random level's gate needs are given by it.</summary>
    public string Id { get; init; } = "";
    public string? Kind { get; init; }
    public string? Name { get; init; }
    public bool TwoWay { get; init; }
    public string? Evidence { get; init; }
    public string Key => Id.Length > 0 ? Id : From + ">" + To;
}

/// <summary>A thing Spyro gets in a region when its needs are met: gems (item "gem", the count), a dragon, an egg, an
/// orb, a talisman, a key, an ability, an event ("crush_beaten").</summary>
public sealed record LogicLocation(string Id, string Region, IReadOnlyDictionary<string, int> Gives, LogicNeed Needs)
{
    /// <summary>What it is: gems, dragon, egg, orb, talisman, key, chest, ability, event, boss.</summary>
    public string? Kind { get; init; }
    public string? Name { get; init; }
    /// <summary>What Spyro does to get it (a task, in plain words).</summary>
    public string? Task { get; init; }
    /// <summary>What it relies on in the ground and the objects (a race path, a ladder, switches, a person).</summary>
    public IReadOnlyList<string> ReliesOn { get; init; } = [];
    public string? Evidence { get; init; }
}

/// <summary>A gem payment (Moneybags): paid in a region when its needs are met and the gems are in hand; gives what it
/// opens (an item or event the connections and locations need).</summary>
public sealed record LogicCost(string Id, string Region, int Gems, IReadOnlyDictionary<string, int> Gives, LogicNeed Needs)
{
    public string? Name { get; init; }
    public string? Who { get; init; }
    public string? Evidence { get; init; }
}

/// <summary>A scripted scene: what starts it, what it opens or changes, what it relies on in the ground and the objects,
/// what happens when those move, and the recommended handling (keep-and-move with its gate, keep-ground, skip-open-same).</summary>
public sealed record LogicCutscene(string Id, string Name)
{
    public string? Level { get; init; }
    public string? Trigger { get; init; }
    public IReadOnlyList<string> Opens { get; init; } = [];
    public string? Changes { get; init; }
    public IReadOnlyList<string> ReliesOn { get; init; } = [];
    public string? IfMoved { get; init; }
    public string? Handling { get; init; }
    public string? Evidence { get; init; }
}

/// <summary>Something the whole game can be checked for (a boss beaten, the ending, 100%).</summary>
public sealed record LogicGoal(string Id, string Name, LogicNeed Needs)
{
    public string? Evidence { get; init; }
}

/// <summary>A kind of item a map names: its name in words and how many the game holds.</summary>
public sealed record LogicItem(string Id, string Name)
{
    public int? Total { get; init; }
    public string? Evidence { get; init; }
}

/// <summary>One game's progression map (Data/&lt;game&gt;.logic.json, FORMAT.md): its regions, the ways between them,
/// the things got in them, Moneybags' prices, its scripted scenes and its goals.</summary>
public sealed record LogicMap
{
    public const int FormatVersion = 1;
    /// <summary>The item gems are counted as (a location gives {"gem": 25}).</summary>
    public const string GemItem = "gem";

    public int Format { get; init; } = FormatVersion;
    public string Game { get; init; } = "";
    public string Name { get; init; } = "";
    public string Start { get; init; } = "";
    public IReadOnlyDictionary<string, int> StartWith { get; init; } = new Dictionary<string, int>();
    public bool PaymentsReduceGems { get; init; }
    public string? PaymentsEvidence { get; init; }
    public IReadOnlyList<LogicItem> Items { get; init; } = [];
    public IReadOnlyList<LogicRegion> Regions { get; init; } = [];
    public IReadOnlyList<LogicConnection> Connections { get; init; } = [];
    public IReadOnlyList<LogicLocation> Locations { get; init; } = [];
    public IReadOnlyList<LogicCost> Costs { get; init; } = [];
    public IReadOnlyList<LogicCutscene> Cutscenes { get; init; } = [];
    public IReadOnlyList<LogicGoal> Goals { get; init; } = [];
    /// <summary>The goal that says the game is finished (its ending).</summary>
    public string Goal { get; init; } = "";
    public IReadOnlyList<string> Notes { get; init; } = [];

    public LogicRegion? Region(string id) => Regions.FirstOrDefault(r => r.Id == id);
    public LogicLocation? Location(string id) => Locations.FirstOrDefault(l => l.Id == id);
    public LogicGoal? FindGoal(string id) => Goals.FirstOrDefault(g => g.Id == id);
    public IEnumerable<string> Levels => Regions.Select(r => r.Level).Distinct();

    /// <summary>The map of a game shipped with the editor: "spyro1", "spyro2" or "yotd" (Data/&lt;game&gt;.logic.json).</summary>
    public static LogicMap Load(string game)
    {
        string name = $"Spyro.Editor.Core.Logic.Data.{game}.logic.json";
        using var stream = typeof(LogicMap).Assembly.GetManifestResourceStream(name) ?? throw new ArgumentException($"There is no progression map for '{game}'. Maps: {string.Join(", ", Shipped)}.");
        using var reader = new StreamReader(stream);
        return Parse(reader.ReadToEnd());
    }

    /// <summary>The games whose maps are shipped (embedded) with the editor.</summary>
    public static IReadOnlyList<string> Shipped => [.. typeof(LogicMap).Assembly.GetManifestResourceNames()
        .Where(n => n.StartsWith("Spyro.Editor.Core.Logic.Data.", StringComparison.Ordinal) && n.EndsWith(".logic.json", StringComparison.Ordinal))
        .Select(n => n["Spyro.Editor.Core.Logic.Data.".Length..^".logic.json".Length]).OrderBy(n => n, StringComparer.Ordinal)];

    /// <summary>Reads a map from its JSON (FORMAT.md). Unknown fields are kept out; a wrong need or a missing field throws
    /// <see cref="LogicFormatException"/> naming the entry.</summary>
    public static LogicMap Parse(string json)
    {
        JsonNode? root;
        try { root = JsonNode.Parse(json, documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }); }
        catch (JsonException e) { throw new LogicFormatException("The map is not JSON: " + e.Message); }
        if (root is not JsonObject o) throw new LogicFormatException("A map is a JSON object.");
        int format = o["format"] is { } f ? LogicNeed.Int(f, "format") : FormatVersion;
        if (format > FormatVersion) throw new LogicFormatException($"The map is format {format}; this editor reads format {FormatVersion}.");
        var payments = o["payments"] as JsonObject;
        var goals = List(o, "goals").Select((g, i) => ReadGoal(g, $"goals[{i}]")).ToList();
        string goal = "";
        switch (o["goal"])
        {
            case JValue v: goal = LogicNeed.Text(v, "goal"); break;
            case JsonObject g:
                var main = ReadGoal(g, "goal");
                goals.Insert(0, main);
                goal = main.Id;
                break;
        }
        return new LogicMap
        {
            Format = format,
            Game = Str(o, "game", "map") ?? throw new LogicFormatException("The map has no \"game\"."),
            Name = Str(o, "name", "map") ?? "",
            Start = Str(o, "start", "map") ?? throw new LogicFormatException("The map has no \"start\" region."),
            StartWith = Gives(o["startWith"], "startWith"),
            PaymentsReduceGems = payments?["reduceGems"] is JValue r && r.TryGetValue(out bool reduce) && reduce,
            PaymentsEvidence = payments is null ? null : Str(payments, "evidence", "payments"),
            Items = [.. List(o, "items").Select((x, i) => new LogicItem(Req(x, "id", $"items[{i}]"), Str(x, "name", $"items[{i}]") ?? Req(x, "id", $"items[{i}]"))
            {
                Total = x["total"] is { } t ? LogicNeed.Int(t, $"items[{i}].total") : null,
                Evidence = Str(x, "evidence", $"items[{i}]"),
            })],
            Regions = [.. List(o, "regions").Select((x, i) => new LogicRegion(Req(x, "id", $"regions[{i}]"), Req(x, "level", $"regions[{i}]"), Str(x, "name", $"regions[{i}]") ?? Req(x, "id", $"regions[{i}]"))
            {
                Evidence = Str(x, "evidence", $"regions[{i}]"),
            })],
            Connections = [.. List(o, "connections").Select((x, i) => new LogicConnection(Req(x, "from", $"connections[{i}]"), Req(x, "to", $"connections[{i}]"), LogicNeed.Parse(x["needs"], $"connections[{i}].needs"))
            {
                Id = Str(x, "id", $"connections[{i}]") ?? "",
                Kind = Str(x, "kind", $"connections[{i}]"),
                Name = Str(x, "name", $"connections[{i}]"),
                TwoWay = x["twoWay"] is JValue tw && tw.TryGetValue(out bool two) && two,
                Evidence = Str(x, "evidence", $"connections[{i}]"),
            })],
            Locations = [.. List(o, "locations").Select((x, i) => new LogicLocation(Req(x, "id", $"locations[{i}]"), Req(x, "region", $"locations[{i}]"), Gives(x["gives"], $"locations[{i}].gives"), LogicNeed.Parse(x["needs"], $"locations[{i}].needs"))
            {
                Kind = Str(x, "kind", $"locations[{i}]"),
                Name = Str(x, "name", $"locations[{i}]"),
                Task = Str(x, "task", $"locations[{i}]"),
                ReliesOn = Strings(x, "reliesOn", $"locations[{i}]"),
                Evidence = Str(x, "evidence", $"locations[{i}]"),
            })],
            Costs = [.. List(o, "costs").Select((x, i) => new LogicCost(Req(x, "id", $"costs[{i}]"), Req(x, "region", $"costs[{i}]"), LogicNeed.Int(x["gems"], $"costs[{i}].gems"), Gives(x["gives"], $"costs[{i}].gives"), LogicNeed.Parse(x["needs"], $"costs[{i}].needs"))
            {
                Name = Str(x, "name", $"costs[{i}]"),
                Who = Str(x, "who", $"costs[{i}]"),
                Evidence = Str(x, "evidence", $"costs[{i}]"),
            })],
            Cutscenes = [.. List(o, "cutscenes").Select((x, i) => new LogicCutscene(Req(x, "id", $"cutscenes[{i}]"), Str(x, "name", $"cutscenes[{i}]") ?? Req(x, "id", $"cutscenes[{i}]"))
            {
                Level = Str(x, "level", $"cutscenes[{i}]"),
                Trigger = Str(x, "trigger", $"cutscenes[{i}]"),
                Opens = Strings(x, "opens", $"cutscenes[{i}]"),
                Changes = Str(x, "changes", $"cutscenes[{i}]"),
                ReliesOn = Strings(x, "reliesOn", $"cutscenes[{i}]"),
                IfMoved = Str(x, "ifMoved", $"cutscenes[{i}]"),
                Handling = Str(x, "handling", $"cutscenes[{i}]"),
                Evidence = Str(x, "evidence", $"cutscenes[{i}]"),
            })],
            Goals = goals,
            Goal = goal.Length > 0 ? goal : goals.FirstOrDefault()?.Id ?? "",
            Notes = Strings(o, "notes", "map"),
        };
    }

    private static LogicGoal ReadGoal(JsonNode? x, string where) => new(Req(x, "id", where), Str(x, "name", where) ?? Req(x, "id", where), LogicNeed.Parse(x?["needs"], where + ".needs"))
    {
        Evidence = Str(x, "evidence", where),
    };

    private static IEnumerable<JsonNode> List(JsonObject o, string key) => o[key] switch
    {
        null => [],
        JsonArray a => a.Select((e, i) => e ?? throw new LogicFormatException($"{key}[{i}] is empty.")),
        _ => throw new LogicFormatException($"\"{key}\" is a list."),
    };
    private static string? Str(JsonNode? x, string key, string where) => x?[key] switch
    {
        null => null,
        JValue v when v.TryGetValue(out string? s) => s,
        _ => throw new LogicFormatException($"{where}.{key}: text was expected."),
    };
    private static string Req(JsonNode? x, string key, string where) => Str(x, key, where) is { Length: > 0 } s ? s : throw new LogicFormatException($"{where} has no \"{key}\".");
    private static IReadOnlyList<string> Strings(JsonNode? x, string key, string where) => x?[key] switch
    {
        null => [],
        JValue v when v.TryGetValue(out string? s) => [s],
        JsonArray a => [.. a.Select(e => LogicNeed.Text(e, $"{where}.{key}"))],
        _ => throw new LogicFormatException($"{where}.{key}: a list of text was expected."),
    };
    private static IReadOnlyDictionary<string, int> Gives(JsonNode? node, string where)
    {
        var d = new Dictionary<string, int>(StringComparer.Ordinal);
        switch (node)
        {
            case null: break;
            case JValue v when v.TryGetValue(out string? one): d[one] = 1; break;
            case JsonObject o: foreach (var (k, n) in o) d[k] = LogicNeed.Int(n, $"{where}.{k}"); break;
            default: throw new LogicFormatException($"{where}: gives is {{\"item\": count}}.");
        }
        return d;
    }

    /// <summary>The map as JSON (the same format it is read from).</summary>
    public string ToJson()
    {
        static JsonObject G(IReadOnlyDictionary<string, int> g) { var o = new JsonObject(); foreach (var (k, n) in g.OrderBy(p => p.Key, StringComparer.Ordinal)) o[k] = n; return o; }
        static JsonArray S(IReadOnlyList<string> s) => new([.. s.Select(x => (JsonNode)x)]);
        static void Put(JsonObject o, string key, string? value) { if (value != null) o[key] = value; }
        var root = new JsonObject { ["format"] = Format, ["game"] = Game, ["name"] = Name, ["start"] = Start, ["startWith"] = G(StartWith) };
        var pay = new JsonObject { ["reduceGems"] = PaymentsReduceGems }; Put(pay, "evidence", PaymentsEvidence); root["payments"] = pay;
        root["items"] = new JsonArray([.. Items.Select(i => { var o = new JsonObject { ["id"] = i.Id, ["name"] = i.Name }; if (i.Total is int t) o["total"] = t; Put(o, "evidence", i.Evidence); return (JsonNode)o; })]);
        root["regions"] = new JsonArray([.. Regions.Select(r => { var o = new JsonObject { ["id"] = r.Id, ["level"] = r.Level, ["name"] = r.Name }; Put(o, "evidence", r.Evidence); return (JsonNode)o; })]);
        root["connections"] = new JsonArray([.. Connections.Select(c =>
        {
            var o = new JsonObject(); if (c.Id.Length > 0) o["id"] = c.Id; o["from"] = c.From; o["to"] = c.To;
            if (c.Needs.ToJson() is { } n) o["needs"] = n; Put(o, "kind", c.Kind); Put(o, "name", c.Name); if (c.TwoWay) o["twoWay"] = true; Put(o, "evidence", c.Evidence); return (JsonNode)o;
        })]);
        root["locations"] = new JsonArray([.. Locations.Select(l =>
        {
            var o = new JsonObject { ["id"] = l.Id, ["region"] = l.Region, ["gives"] = G(l.Gives) };
            if (l.Needs.ToJson() is { } n) o["needs"] = n; Put(o, "kind", l.Kind); Put(o, "name", l.Name); Put(o, "task", l.Task);
            if (l.ReliesOn.Count > 0) o["reliesOn"] = S(l.ReliesOn); Put(o, "evidence", l.Evidence); return (JsonNode)o;
        })]);
        root["costs"] = new JsonArray([.. Costs.Select(c =>
        {
            var o = new JsonObject { ["id"] = c.Id, ["region"] = c.Region, ["gems"] = c.Gems, ["gives"] = G(c.Gives) };
            if (c.Needs.ToJson() is { } n) o["needs"] = n; Put(o, "name", c.Name); Put(o, "who", c.Who); Put(o, "evidence", c.Evidence); return (JsonNode)o;
        })]);
        root["cutscenes"] = new JsonArray([.. Cutscenes.Select(c =>
        {
            var o = new JsonObject { ["id"] = c.Id, ["name"] = c.Name }; Put(o, "level", c.Level); Put(o, "trigger", c.Trigger);
            if (c.Opens.Count > 0) o["opens"] = S(c.Opens); Put(o, "changes", c.Changes); if (c.ReliesOn.Count > 0) o["reliesOn"] = S(c.ReliesOn);
            Put(o, "ifMoved", c.IfMoved); Put(o, "handling", c.Handling); Put(o, "evidence", c.Evidence); return (JsonNode)o;
        })]);
        root["goal"] = Goal;
        root["goals"] = new JsonArray([.. Goals.Select(g => { var o = new JsonObject { ["id"] = g.Id, ["name"] = g.Name }; if (g.Needs.ToJson() is { } n) o["needs"] = n; Put(o, "evidence", g.Evidence); return (JsonNode)o; })]);
        if (Notes.Count > 0) root["notes"] = S(Notes);
        return root.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
    }

    /// <summary>What is wrong with the map, in plain words (empty: nothing): ids used twice, regions, items and goals
    /// named but not there, a start that is not a region, a need for an item nothing gives.</summary>
    public IReadOnlyList<string> Problems()
    {
        List<string> p = [];
        var regions = new HashSet<string>(StringComparer.Ordinal);
        foreach (var r in Regions) if (!regions.Add(r.Id)) p.Add($"Region '{r.Id}' is listed twice.");
        if (!regions.Contains(Start)) p.Add($"The start '{Start}' is not a region.");
        foreach (var dup in Locations.Select(l => l.Id).Concat(Costs.Select(c => c.Id)).GroupBy(x => x).Where(g => g.Count() > 1)) p.Add($"'{dup.Key}' is used for more than one location or cost.");
        foreach (var dup in Cutscenes.GroupBy(c => c.Id).Where(g => g.Count() > 1)) p.Add($"Cutscene '{dup.Key}' is listed twice.");
        foreach (var dup in Goals.GroupBy(g => g.Id).Where(g => g.Count() > 1)) p.Add($"Goal '{dup.Key}' is listed twice.");
        var given = new HashSet<string>(StartWith.Keys, StringComparer.Ordinal);
        foreach (var l in Locations) given.UnionWith(l.Gives.Keys);
        foreach (var c in Costs) given.UnionWith(c.Gives.Keys);
        void Need(LogicNeed need, string where)
        {
            foreach (var item in need.Names().Distinct()) if (!given.Contains(item)) p.Add($"{where} needs '{item}', which nothing gives.");
            foreach (var region in need.Regions().Distinct()) if (!regions.Contains(region)) p.Add($"{where} needs region '{region}', which is not in the map.");
        }
        foreach (var c in Connections)
        {
            if (!regions.Contains(c.From)) p.Add($"Connection {c.Key} starts in '{c.From}', which is not a region.");
            if (!regions.Contains(c.To)) p.Add($"Connection {c.Key} leads to '{c.To}', which is not a region.");
            Need(c.Needs, $"Connection {c.Key}");
        }
        foreach (var l in Locations) { if (!regions.Contains(l.Region)) p.Add($"Location '{l.Id}' is in '{l.Region}', which is not a region."); Need(l.Needs, $"Location '{l.Id}'"); }
        foreach (var c in Costs) { if (!regions.Contains(c.Region)) p.Add($"Cost '{c.Id}' is in '{c.Region}', which is not a region."); Need(c.Needs, $"Cost '{c.Id}'"); }
        foreach (var g in Goals) Need(g.Needs, $"Goal '{g.Id}'");
        if (Goal.Length > 0 && FindGoal(Goal) == null) p.Add($"The goal '{Goal}' is not among the goals.");
        foreach (var i in Items.Where(i => i.Total is int))
        {
            int total = Locations.Sum(l => l.Gives.TryGetValue(i.Id, out int n) ? n : 0) + Costs.Sum(c => c.Gives.TryGetValue(i.Id, out int n) ? n : 0) + (StartWith.TryGetValue(i.Id, out int s) ? s : 0);
            if (total != i.Total) p.Add($"The map gives {total:N0} {i.Name}, not the game's {i.Total:N0}.");
        }
        return p;
    }

    /// <summary>This map with one level made anew (a random level, a new ground): the level's own regions, locations, inner
    /// connections (and its costs, unless kept) are replaced by the plan's; ways into the level lead to the plan's entry
    /// (or to a region of the same id the plan keeps), ways out of it leave from its exit; a gate's needs can be given
    /// anew by the connection's key.</summary>
    public LogicMap WithLevel(LogicLevelPlan plan)
    {
        var old = Regions.Where(r => r.Level == plan.Level).Select(r => r.Id).ToHashSet(StringComparer.Ordinal);
        if (old.Count == 0) throw new ArgumentException($"The map has no level '{plan.Level}'.");
        var fresh = plan.Regions.Select(r => r.Id).ToHashSet(StringComparer.Ordinal);
        if (!fresh.Contains(plan.Entry)) throw new ArgumentException($"The plan's entry '{plan.Entry}' is not one of its regions.");
        string exit = plan.Exit ?? plan.Entry;
        List<LogicConnection> connections = [];
        foreach (var c in Connections)
        {
            bool from = old.Contains(c.From), to = old.Contains(c.To);
            if (from && to) continue;
            var moved = c;
            if (to) moved = moved with { To = fresh.Contains(c.To) ? c.To : plan.Entry, Id = c.Key };
            if (from) moved = moved with { From = fresh.Contains(c.From) ? c.From : exit, Id = c.Key };
            if (plan.Gates != null && plan.Gates.TryGetValue(c.Key, out var gate)) moved = moved with { Needs = gate };
            connections.Add(moved);
        }
        connections.AddRange(plan.Connections);
        var costs = Costs.Where(c => !old.Contains(c.Region)).ToList();
        if (plan.KeepCosts) costs.AddRange(Costs.Where(c => old.Contains(c.Region)).Select(c => fresh.Contains(c.Region) ? c : c with { Region = plan.Entry }));
        costs.AddRange(plan.Costs);
        // A need for reaching one of the level's old regions now asks for the plan's region of that id, else its entry.
        string Moved(string region) => old.Contains(region) && !fresh.Contains(region) ? plan.Entry : region;
        connections = [.. connections.Select(c => c with { Needs = MoveRegions(c.Needs, Moved) })];
        costs = [.. costs.Select(c => c with { Needs = MoveRegions(c.Needs, Moved) })];
        return this with
        {
            Start = old.Contains(Start) ? plan.Entry : Start,
            Goals = [.. Goals.Select(g => g with { Needs = MoveRegions(g.Needs, Moved) })],
            Regions = [.. Regions.Where(r => !old.Contains(r.Id)), .. plan.Regions],
            Connections = connections,
            Locations = [.. Locations.Where(l => !old.Contains(l.Region)).Select(l => l with { Needs = MoveRegions(l.Needs, Moved) }), .. plan.Locations],
            Costs = costs,
        };
    }

    private static LogicNeed MoveRegions(LogicNeed need, Func<string, string> moved) => need switch
    {
        LogicReachNeed r => moved(r.Region) is var to && to != r.Region ? new LogicReachNeed(to) : r,
        LogicAll a => a.Parts.Any(p => p.Regions().Any()) ? new LogicAll([.. a.Parts.Select(p => MoveRegions(p, moved))]) : a,
        LogicAny a => a.Parts.Any(p => p.Regions().Any()) ? new LogicAny([.. a.Parts.Select(p => MoveRegions(p, moved))]) : a,
        _ => need,
    };
}

/// <summary>A level made anew, as the map sees it: its regions (the first its entry unless told), the ways inside it and
/// out of it, what is got where and what that needs.</summary>
public sealed record LogicLevelPlan(string Level, string Entry)
{
    public IReadOnlyList<LogicRegion> Regions { get; init; } = [];
    public IReadOnlyList<LogicConnection> Connections { get; init; } = [];
    public IReadOnlyList<LogicLocation> Locations { get; init; } = [];
    public IReadOnlyList<LogicCost> Costs { get; init; } = [];
    /// <summary>The level's own Moneybags stay (moved to the entry when their region is gone), as a new ground keeps its
    /// standing objects.</summary>
    public bool KeepCosts { get; init; }
    /// <summary>The region the level's ways out leave from (null: the entry; Exit Level leaves from anywhere).</summary>
    public string? Exit { get; init; }
    /// <summary>New needs for the gates into or out of the level, by connection key ("from>to" or its id).</summary>
    public IReadOnlyDictionary<string, LogicNeed>? Gates { get; init; }

    /// <summary>A plan from what a random level's reachability says: one region for the level, a location per group of
    /// things got the same way. A group's <see cref="LogicReachGroup.How"/>: "foot" (nothing), "never" (cannot be got:
    /// <see cref="LogicReachGroup.Why"/>), or an ability or item it needs ("glide", "swim", "climb", "headbash"…).</summary>
    public static LogicLevelPlan FromReach(LogicReach reach)
    {
        string region = reach.Level + ".new";
        var locations = reach.Groups.Select((g, i) => new LogicLocation($"{reach.Level}.new.{i + 1}", region, g.Gives, g.Needs ?? NeedOf(g))
        {
            Kind = g.Kind, Name = g.Name ?? $"{reach.Name}: {Words(g)}", Task = g.Task, ReliesOn = g.ReliesOn, Evidence = g.Evidence ?? "random level's reachability",
        }).ToList();
        return new LogicLevelPlan(reach.Level, region)
        {
            Regions = [new LogicRegion(region, reach.Level, reach.Name + " (made anew)") { Evidence = "random level" }],
            Locations = [.. locations, .. reach.Extra],
            Connections = reach.Connections,
            KeepCosts = reach.KeepCosts,
            Gates = reach.Gates,
        };
        static LogicNeed NeedOf(LogicReachGroup g) => g.How switch
        {
            "foot" or "" => LogicNeed.Nothing,
            "never" => LogicNeed.Never(g.Why ?? "the random level does not let Spyro reach it"),
            _ => LogicNeed.Item(g.How),
        };
        static string Words(LogicReachGroup g) => string.Join(", ", g.Gives.Select(p => $"{p.Value} {p.Key}")) + (g.How is "foot" or "" ? "" : $" ({g.How})");
    }
}

/// <summary>What a random level's reachability says about the things in it: groups of things got the same way.</summary>
public sealed record LogicReach(string Level, string Name, IReadOnlyList<LogicReachGroup> Groups)
{
    public IReadOnlyList<LogicLocation> Extra { get; init; } = [];
    public IReadOnlyList<LogicConnection> Connections { get; init; } = [];
    public bool KeepCosts { get; init; }
    public IReadOnlyDictionary<string, LogicNeed>? Gates { get; init; }
}

/// <summary>Things in a random level got the same way: <see cref="How"/> is "foot", "never" or the ability/item needed;
/// <see cref="Needs"/> overrides it with any need.</summary>
public sealed record LogicReachGroup(string How, IReadOnlyDictionary<string, int> Gives)
{
    public LogicNeed? Needs { get; init; }
    public string? Kind { get; init; }
    public string? Name { get; init; }
    public string? Task { get; init; }
    public string? Why { get; init; }
    public IReadOnlyList<string> ReliesOn { get; init; } = [];
    public string? Evidence { get; init; }
}
