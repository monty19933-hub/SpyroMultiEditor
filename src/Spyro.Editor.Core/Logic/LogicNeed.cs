using JValue = System.Text.Json.Nodes.JsonValue;
using System.Text.Json.Nodes;

namespace Spyro.Editor.Core.Logic;

/// <summary>What the checker knows at a moment of a playthrough: what Spyro has (items, abilities, events, each with a
/// count), the gems found and paid, and the places he can reach.</summary>
public sealed class LogicState
{
    public LogicState(bool paymentsReduceGems) => PaymentsReduceGems = paymentsReduceGems;
    public Dictionary<string, int> Items { get; } = new(StringComparer.Ordinal);
    public HashSet<string> Reached { get; } = new(StringComparer.Ordinal);
    /// <summary>Whether paying Moneybags takes the gems from the count the game asks the next price of (Spyro 2: yes,
    /// 0x800670CC goes down; the per-level counts and 100% do not).</summary>
    public bool PaymentsReduceGems { get; }
    public int GemsPaid { get; set; }
    public int Count(string item) => Items.TryGetValue(item, out int n) ? n : 0;
    public int GemsFound => Count(LogicMap.GemItem);
    /// <summary>The gems the game compares a price with: found, less what was paid when payments take them.</summary>
    public int GemsInHand => PaymentsReduceGems ? GemsFound - GemsPaid : GemsFound;
    public void Add(IReadOnlyDictionary<string, int> gives)
    {
        foreach (var (item, n) in gives) Items[item] = Count(item) + n;
    }
}

/// <summary>A need: what must hold before a way opens, a thing can be got, a price paid or a goal met. Written in a map
/// as JSON (FORMAT.md): <c>{"all":[…]}</c>, <c>{"any":[…]}</c>, <c>{"item":"climb"}</c>, <c>{"event":"crush_beaten"}</c>,
/// <c>{"count":{"item":"talisman","n":6}}</c>, <c>{"gems":400}</c> (in hand), <c>{"gemsFound":8000}</c>,
/// <c>{"reach":"region id"}</c>, <c>{"never":"why"}</c>; nothing (or <c>{}</c> / <c>true</c>) needs nothing.</summary>
public abstract record LogicNeed
{
    public static LogicNeed Nothing { get; } = new LogicAll([]);
    public abstract bool Met(LogicState state);
    /// <summary>The need in plain words ("6 talismans and climb").</summary>
    public abstract string Describe();
    /// <summary>What is still missing, in plain words, given the state (empty when met).</summary>
    public abstract string Missing(LogicState state);
    /// <summary>The items and events the need names (for checking a map: something must give each).</summary>
    public abstract IEnumerable<string> Names();
    /// <summary>The regions the need names.</summary>
    public virtual IEnumerable<string> Regions() => [];
    public abstract JsonNode? ToJson();
    public bool IsNothing => this is LogicAll { Parts.Count: 0 };

    public static LogicNeed All(params LogicNeed[] parts) => parts.Length == 1 ? parts[0] : new LogicAll([.. parts.Where(p => !p.IsNothing)]);
    public static LogicNeed Any(params LogicNeed[] parts) => parts.Length == 1 ? parts[0] : new LogicAny(parts);
    public static LogicNeed Item(string name, int n = 1) => new LogicCount([name], n);
    public static LogicNeed Gems(int n) => new LogicGems(n, false);
    public static LogicNeed Never(string why) => new LogicNever(why);

    /// <summary>Reads a need from a map's JSON; <paramref name="where"/> names the entry for the error message.</summary>
    public static LogicNeed Parse(JsonNode? node, string where)
    {
        switch (node)
        {
            case null: return Nothing;
            case JValue v when v.TryGetValue(out bool b): return b ? Nothing : new LogicNever("never (false)");
            case JsonArray a: return new LogicAll([.. a.Select((p, i) => Parse(p, $"{where}[{i}]"))]);
            case JsonObject o:
                if (o.Count == 0) return Nothing;
                var keys = o.Select(p => p.Key).Where(k => k != "note").ToList();
                if (keys.Count == 0) return Nothing;
                string key = keys[0];
                if (keys.Count > 1 && !(keys.Count == 2 && keys.Contains("item") && keys.Contains("n")))
                    throw new LogicFormatException($"{where}: a need has one key (all, any, item, event, count, gems, gemsFound, reach, never); this one has {string.Join(", ", keys)}.");
                if (keys.Count == 2) key = "item";
                JsonNode? value = o[key];
                switch (key)
                {
                    case "all": return new LogicAll([.. Array(value, where).Select((p, i) => Parse(p, $"{where}.all[{i}]"))]);
                    case "any": return new LogicAny([.. Array(value, where).Select((p, i) => Parse(p, $"{where}.any[{i}]"))]);
                    case "item": return new LogicCount([Text(value, where)], o["n"] is { } n ? Int(n, where) : 1);
                    case "event": return new LogicCount([Text(value, where)], 1, Event: true);
                    case "count":
                        if (value is not JsonObject c) throw new LogicFormatException($"{where}: count takes {{\"item\": name, \"n\": number}} or {{\"items\": [names], \"n\": number}}.");
                        List<string> items = c["items"] is JsonArray list ? [.. list.Select(x => Text(x, where))] : [Text(c["item"], where)];
                        return new LogicCount(items, Int(c["n"], where));
                    case "gems": return new LogicGems(Int(value, where), false);
                    case "gemsFound": return new LogicGems(Int(value, where), true);
                    case "reach": return new LogicReachNeed(Text(value, where));
                    case "never": return new LogicNever(Text(value, where));
                    default: throw new LogicFormatException($"{where}: '{key}' is not a need (all, any, item, event, count, gems, gemsFound, reach, never).");
                }
            default: throw new LogicFormatException($"{where}: a need is an object such as {{\"item\": \"climb\"}}.");
        }
    }

    private static JsonArray Array(JsonNode? node, string where) => node as JsonArray ?? throw new LogicFormatException($"{where}: all/any take a list.");
    internal static string Text(JsonNode? node, string where) =>
        node is JValue v && v.TryGetValue(out string? s) && !string.IsNullOrWhiteSpace(s) ? s : throw new LogicFormatException($"{where}: a name was expected.");
    internal static int Int(JsonNode? node, string where) =>
        node is JValue v && v.TryGetValue(out int n) && n >= 0 ? n : throw new LogicFormatException($"{where}: a whole number (0 or more) was expected.");
    internal static string Plural(string name, int n) => n == 1 ? name : name.EndsWith('s') ? name : name + "s";
}

public sealed record LogicAll(IReadOnlyList<LogicNeed> Parts) : LogicNeed
{
    public override bool Met(LogicState state) => Parts.All(p => p.Met(state));
    public override string Describe() => Parts.Count == 0 ? "nothing" : string.Join(" and ", Parts.Select(p => p is LogicAny ? "(" + p.Describe() + ")" : p.Describe()));
    public override string Missing(LogicState state) => string.Join(" and ", Parts.Where(p => !p.Met(state)).Select(p => p.Missing(state)));
    public override IEnumerable<string> Names() => Parts.SelectMany(p => p.Names());
    public override IEnumerable<string> Regions() => Parts.SelectMany(p => p.Regions());
    public override JsonNode? ToJson() => Parts.Count == 0 ? null : new JsonObject { ["all"] = new JsonArray([.. Parts.Select(p => p.ToJson() ?? new JsonObject())]) };
    public bool Equals(LogicAll? other) => other is not null && Parts.SequenceEqual(other.Parts);
    public override int GetHashCode() => Parts.Count;
}

public sealed record LogicAny(IReadOnlyList<LogicNeed> Parts) : LogicNeed
{
    public override bool Met(LogicState state) => Parts.Any(p => p.Met(state));
    public override string Describe() => string.Join(" or ", Parts.Select(p => p is LogicAll { Parts.Count: > 1 } ? "(" + p.Describe() + ")" : p.Describe()));
    public override string Missing(LogicState state) => Met(state) ? "" : "one of: " + string.Join("; ", Parts.Select(p => p.Missing(state)));
    public override IEnumerable<string> Names() => Parts.SelectMany(p => p.Names());
    public override IEnumerable<string> Regions() => Parts.SelectMany(p => p.Regions());
    public override JsonNode? ToJson() => new JsonObject { ["any"] = new JsonArray([.. Parts.Select(p => p.ToJson() ?? new JsonObject())]) };
    public bool Equals(LogicAny? other) => other is not null && Parts.SequenceEqual(other.Parts);
    public override int GetHashCode() => Parts.Count + 1;
}

/// <summary>At least <paramref name="N"/> of the items (their counts summed): an ability, an event, talismans, orbs…</summary>
public sealed record LogicCount(IReadOnlyList<string> Items, int N, bool Event = false) : LogicNeed
{
    public override bool Met(LogicState state) => Items.Sum(state.Count) >= N;
    public override string Describe() => Event ? Items[0].Replace('_', ' ') : N == 1 && Items.Count == 1 ? Items[0] : $"{N} {Plural(string.Join("/", Items), N)}";
    public override string Missing(LogicState state) => Met(state) ? "" : Event || N == 1 && Items.Count == 1 ? Describe() : $"{Describe()} (has {Items.Sum(state.Count)})";
    public override IEnumerable<string> Names() => Items;
    public override JsonNode? ToJson() => Event ? new JsonObject { ["event"] = Items[0] }
        : Items.Count == 1 && N == 1 ? new JsonObject { ["item"] = Items[0] }
        : Items.Count == 1 ? new JsonObject { ["count"] = new JsonObject { ["item"] = Items[0], ["n"] = N } }
        : new JsonObject { ["count"] = new JsonObject { ["items"] = new JsonArray([.. Items.Select(i => (JsonNode)i)]), ["n"] = N } };
    public bool Equals(LogicCount? other) => other is not null && N == other.N && Event == other.Event && Items.SequenceEqual(other.Items);
    public override int GetHashCode() => HashCode.Combine(N, Items.Count, Event);
}

/// <summary>Gems: in hand (what a price is compared with: found less paid, where payments take gems) or found (whatever
/// was paid: Spyro 2's Dragon Shores sums the levels' own counts; Spyro the Dragon's balloonists count treasure found).</summary>
public sealed record LogicGems(int N, bool Found) : LogicNeed
{
    public override bool Met(LogicState state) => (Found ? state.GemsFound : state.GemsInHand) >= N;
    public override string Describe() => Found ? $"{N:N0} gems found" : $"{N:N0} gems in hand";
    public override string Missing(LogicState state) => Met(state) ? "" : $"{Describe()} (has {(Found ? state.GemsFound : state.GemsInHand):N0})";
    public override IEnumerable<string> Names() => [LogicMap.GemItem];
    public override JsonNode? ToJson() => new JsonObject { [Found ? "gemsFound" : "gems"] = N };
}

/// <summary>Spyro can reach a region (a task in one place that needs something done in another).</summary>
public sealed record LogicReachNeed(string Region) : LogicNeed
{
    public override bool Met(LogicState state) => state.Reached.Contains(Region);
    public override string Describe() => "reaching " + Region;
    public override string Missing(LogicState state) => Met(state) ? "" : Describe();
    public override IEnumerable<string> Names() => [];
    public override IEnumerable<string> Regions() => [Region];
    public override JsonNode? ToJson() => new JsonObject { ["reach"] = Region };
}

/// <summary>Can never be done (a task that does not work any more, a place Spyro cannot reach): why, in plain words.</summary>
public sealed record LogicNever(string Why) : LogicNeed
{
    public override bool Met(LogicState state) => false;
    public override string Describe() => "never: " + Why;
    public override string Missing(LogicState state) => Describe();
    public override IEnumerable<string> Names() => [];
    public override JsonNode? ToJson() => new JsonObject { ["never"] = Why };
}

public sealed class LogicFormatException(string message) : Exception(message);
