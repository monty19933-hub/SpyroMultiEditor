using System.Text.Json.Nodes;
using Spyro.Editor.Core.Logic;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>The progression map (<see cref="LogicMap"/>) with an extra homeworld (<see cref="Spyro2NewWorld"/>,
/// <see cref="YearOfTheDragonNewWorld"/>) in it, so the checker counts what it holds and knows how it is reached:
/// <list type="bullet">
/// <item>a region "newworld" (the copied homeworld: its own regions' locations, gems and the rest, gathered in it) reached
/// from the homeworld it copies under the same need as the entrance level's doorway (Spyro 2's default: Dragon Shores',
/// after Ripto);</item>
/// <item>each new level as a copy of its source level's regions, connections, locations and costs (ids prefixed
/// "newworld1." / "newworld2."), reached from "newworld" by its doorway; its prices pay the game's same Moneybags row as
/// the source (one paid flag);</item>
/// <item>the items' totals grow by what the copies give (the game's goals keep their own numbers).</item>
/// </list></summary>
public static class Spyro2NewWorldLogic
{
    public const string HomeRegion = "newworld";

    /// <summary>The map's level of an extra homeworld's place (its regions' "level"): the homeworld's "newworld", its
    /// levels' "newworld1" and "newworld2".</summary>
    public static string PlaceKey(int index) => index == Spyro2NewWorld.HomeIndex ? HomeRegion : $"{HomeRegion}{index - Spyro2NewWorld.HomeIndex}";

    /// <summary>What the map puts before the ids of a place's locations and costs copied from its template ("newworld.",
    /// "newworld1.", "newworld2."; "" for the game's own levels).</summary>
    public static string IdPrefix(Spyro2Level level) => level.IsExtraPlace ? PlaceKey(level.Index) + "." : "";

    /// <summary>An id with an extra homeworld's prefix taken off (the template's id: "newworld1.mysticmarsh.orb1" ->
    /// "mysticmarsh.orb1").</summary>
    public static string Bare(string id)
    {
        if (!id.StartsWith(HomeRegion, StringComparison.Ordinal)) return id;
        int dot = id.IndexOf('.');
        return dot > 0 && id[HomeRegion.Length..dot] is "" or "1" or "2" ? id[(dot + 1)..] : id;
    }

    /// <summary>A level name as the maps name levels and regions ("Mystic Marsh" -> "mysticmarsh").</summary>
    public static string Key(string name) => new([.. name.ToLowerInvariant().Where(char.IsAsciiLetterOrDigit)]);

    /// <summary>Spyro 2's map with the plan's new world.</summary>
    public static LogicMap With(LogicMap map, Spyro2NewWorldPlan plan) =>
        With(map, plan.Name, Spyro2Levels.All[plan.Home].Name, Spyro2Levels.All[plan.Entrance].Name, [.. plan.Levels.Select(l => (Spyro2Levels.All[l.Source].Name, l.Name))]);

    /// <summary>Year of the Dragon's map with the plan's new world.</summary>
    public static LogicMap With(LogicMap map, YotdNewWorldPlan plan) =>
        With(map, plan.Name, YotdName(plan.Home), YotdName(plan.Entrance), [.. plan.Levels.Select(l => (YotdName(l.Source), l.Name))]);

    /// <summary>A Year of the Dragon level's name as its map names it (the homeworlds without " Home").</summary>
    private static string YotdName(int index) => YearOfTheDragonLevels.All[index].Name.Replace(" Home", "", StringComparison.Ordinal);

    public static LogicMap With(LogicMap map, string name, string home, string entrance, IReadOnlyList<(string Source, string Name)> levels)
    {
        var root = JsonNode.Parse(map.ToJson())!.AsObject();
        var regions = root["regions"]!.AsArray();
        var connections = root["connections"]!.AsArray();
        var locations = root["locations"]!.AsArray();
        var costs = root["costs"]?.AsArray();
        string homeKey = Key(home), entranceKey = Key(entrance);
        var homeLevel = regions.Where(r => (string?)r!["level"] == homeKey).Select(r => (string)r!["id"]!).ToList();
        string homeRegion = homeLevel.Contains(homeKey) ? homeKey : homeLevel.FirstOrDefault() ?? throw new InvalidDataException($"The progression map has no {home}.");
        // The way in: as the entrance level's doorway is reached from its homeworld.
        var entranceRegions = regions.Where(r => (string?)r!["level"] == entranceKey).Select(r => (string)r!["id"]!).ToHashSet();
        var entranceWay = connections.FirstOrDefault(c => entranceRegions.Contains((string?)c!["to"] ?? "") && homeLevel.Contains((string?)c!["from"] ?? ""));
        regions.Add(new JsonObject { ["id"] = HomeRegion, ["level"] = HomeRegion, ["name"] = name, ["evidence"] = $"the extra homeworld: a copy of {home} (Create BIN, spare level place)" });
        var way = new JsonObject { ["from"] = homeRegion, ["to"] = HomeRegion, ["kind"] = "doorway", ["name"] = $"{home}'s doorway to {entrance}, leading to {name}", ["twoWay"] = true,
            ["evidence"] = "Create BIN retargets the doorway record (+66) to the new homeworld's id" };
        if (entranceWay?["needs"] is { } needs) way["needs"] = needs.DeepClone();
        connections.Add(way);
        var totals = new Dictionary<string, int>();
        void Count(JsonNode? gives) { if (gives is JsonObject o) foreach (var (k, v) in o) totals[k] = totals.GetValueOrDefault(k) + (int)v!; }
        // The copied homeworld's own locations, gathered in the new homeworld's region.
        foreach (var l in locations.Where(l => homeLevel.Contains((string?)l!["region"] ?? "")).ToList())
        {
            var c = l!.DeepClone().AsObject(); c["id"] = $"{HomeRegion}.{(string)l["id"]!}"; c["region"] = HomeRegion; Count(c["gives"]); locations.Add(c);
        }
        for (int k = 0; k < levels.Count; k++)
        {
            string source = Key(levels[k].Source), prefix = $"{HomeRegion}{k + 1}.", level = $"{HomeRegion}{k + 1}";
            var ids = regions.Where(r => (string?)r!["level"] == source).Select(r => (string)r!["id"]!).ToHashSet();
            if (ids.Count == 0) throw new InvalidDataException($"The progression map has no {levels[k].Source}.");
            string Map(string id) => ids.Contains(id) ? prefix + id : id;
            foreach (var r in regions.Where(r => ids.Contains((string)r!["id"]!)).ToList())
            {
                var c = r!.DeepClone().AsObject(); c["id"] = prefix + (string)r["id"]!; c["level"] = level; c["name"] = $"{levels[k].Name} (a copy of {(string?)r["name"]})"; regions.Add(c);
            }
            foreach (var cn in connections.Where(c => ids.Contains((string)c!["from"]!) && ids.Contains((string)c!["to"]!)).ToList())
            {
                var c = cn!.DeepClone().AsObject(); c["from"] = Map((string)cn["from"]!); c["to"] = Map((string)cn["to"]!); if (c["id"] is { } id) c["id"] = prefix + (string)id!; connections.Add(c);
            }
            connections.Add(new JsonObject { ["from"] = HomeRegion, ["to"] = prefix + (ids.Contains(source) ? source : ids.Contains(source + ".main") ? source + ".main" : ids.First()), ["kind"] = "doorway", ["twoWay"] = true, ["name"] = $"{name}'s doorway to {levels[k].Name}", ["evidence"] = "Create BIN retargets the copy's doorway record to the level's new id" });
            foreach (var l in locations.Where(l => ids.Contains((string)l!["region"]!)).ToList())
            {
                var c = l!.DeepClone().AsObject(); c["id"] = prefix + (string)l["id"]!; c["region"] = Map((string)l["region"]!); Count(c["gives"]); locations.Add(c);
            }
            if (costs != null)
                foreach (var cost in costs.Where(c => ids.Contains((string)c!["region"]!)).ToList())
                {
                    var c = cost!.DeepClone().AsObject(); c["id"] = prefix + (string)cost["id"]!; c["region"] = Map((string)cost["region"]!); costs.Add(c);
                }
        }
        foreach (var item in root["items"]!.AsArray())
            if (item is JsonObject o && totals.TryGetValue((string)o["id"]!, out int more) && o["total"] is { } t) o["total"] = (int)t + more;
        return LogicMap.Parse(root.ToJsonString());
    }
}
