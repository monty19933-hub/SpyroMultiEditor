using System.Text.Json.Nodes;
using Spyro.Editor.Core.Logic;

namespace Spyro.Editor.Core.Powers;

/// <summary>A power-up or shrine where the progression checker sees it: the level (its key, as the logic maps name
/// levels), the power, whether for good, a shrine's needs and the enemies a gate waits for.</summary>
public sealed record PowerPlacement(string Id, string LevelKey, PowerKind Kind, bool Permanent, PowerNeeds? Needs = null, int Enemies = 0)
{
    /// <summary>A region of the level to stand in (null: the level's first region).</summary>
    public string? Region { get; init; }
    /// <summary>Not a power but something only the power beats or opens (a metal box only superflame breaks): a location
    /// needing the power for good or the level's own power-up, giving <see cref="Gives"/>.</summary>
    public bool Lock { get; init; }
    public IReadOnlyDictionary<string, int>? Gives { get; init; }
}

/// <summary>Power-ups and shrines as items and needs of the progression checker (<see cref="LogicChecker"/>, FORMAT.md):
/// <list type="bullet">
/// <item>a shrine is a location in its level that gives the power for good (item <c>superflame</c>), needing every count
/// it asks (<c>{"count": {"item": "orb", "n": 40}}</c>, gems as <c>{"gemsFound": n}</c>);</item>
/// <item>a power-up gate is a location that gives the power in its own level only (item <c>superflame@level</c>): a
/// power-up runs out, so what needs it must be in the same level;</item>
/// <item>something only a power beats or opens needs <see cref="Needs"/>: the power for good, or the level's own
/// power-up.</item>
/// </list></summary>
public static class PowerLogic
{
    public static string Item(PowerKind kind) => PowerSupport.Id(kind);
    public static string LevelItem(PowerKind kind, string levelKey) => PowerSupport.Id(kind) + "@" + levelKey;

    /// <summary>What a thing in <paramref name="levelKey"/> that only <paramref name="kind"/> beats needs.</summary>
    public static LogicNeed Needs(PowerKind kind, string levelKey) => LogicNeed.Any(LogicNeed.Item(Item(kind)), LogicNeed.Item(LevelItem(kind, levelKey)));

    /// <summary>The map with the placements added as locations (and their power items as items). A placement in a level
    /// the map does not have is left out (returned in <paramref name="left"/>).</summary>
    public static LogicMap With(LogicMap map, IEnumerable<PowerPlacement> placements, out List<PowerPlacement> left)
    {
        left = [];
        var locations = map.Locations.ToList();
        var items = map.Items.ToList();
        foreach (var p in placements)
        {
            var region = p.Region is { } r && map.Region(r) is not null ? r : map.Regions.FirstOrDefault(x => x.Level == p.LevelKey)?.Id;
            if (region is null) { left.Add(p); continue; }
            if (p.Lock)
            {
                locations.Add(new LogicLocation(p.Id, region, p.Gives ?? new Dictionary<string, int> { ["opened:" + p.Id] = 1 }, Needs(p.Kind, p.LevelKey))
                {
                    Kind = "chest", Name = $"something only {PowerSupport.Name(p.Kind)} opens", Task = $"{PowerSupport.Name(p.Kind).ToLowerInvariant()} it",
                    ReliesOn = ["objects: the locked object", "objects: a power-up of the level or the power for good"],
                    Evidence = "editor: Powers.PowerLogic (objects only a power opens)",
                });
                continue;
            }
            string item = p.Permanent ? Item(p.Kind) : LevelItem(p.Kind, p.LevelKey);
            var needs = p.Permanent && p.Needs is { } n ? LogicNeed.Parse(JsonNode.Parse(n.LogicJson()), p.Id) : LogicNeed.Nothing;
            locations.Add(new LogicLocation(p.Id, region, new Dictionary<string, int> { [item] = 1 }, needs)
            {
                Kind = "ability",
                Name = p.Permanent ? $"{PowerSupport.Name(p.Kind)} shrine (for good)" : $"{PowerSupport.Name(p.Kind)} power-up",
                Task = p.Permanent ? $"walk into the shrine with {p.Needs?.Words() ?? "nothing"}" :
                    p.Enemies > 0 ? $"defeat {p.Enemies} enemies in the level, then pass through the gate" : "pass through the gate",
                ReliesOn = [p.Permanent ? "objects: the power shrine" : "objects: the power-up gate"],
                Evidence = "editor: Powers.PowerLogic (power-ups and shrines placed by the editor)",
            });
            if (!items.Any(i => i.Id == item)) items.Add(new LogicItem(item, p.Permanent ? $"{PowerSupport.Name(p.Kind)} for good" : $"{PowerSupport.Name(p.Kind)} in {p.LevelKey}"));
        }
        return map with { Locations = locations, Items = items };
    }

    /// <summary>Checks the placements against the map: every shrine can be reached and its needs met in some playthrough
    /// (else it could never be opened), and every power-up gate can be reached. Returns problems in words (empty: fine).</summary>
    public static IReadOnlyList<string> Problems(LogicMap map, IReadOnlyList<PowerPlacement> placements)
    {
        var with = With(map, placements, out var left);
        List<string> problems = [.. left.Select(p => $"{p.Id}: its level ({p.LevelKey}) is not in {map.Name}'s map.")];
        var result = LogicChecker.Check(with);
        var got = result.Got.ToHashSet();
        foreach (var p in placements.Where(p => !left.Contains(p)))
            if (!got.Contains(p.Id))
            {
                var block = result.Blocks.FirstOrDefault(b => b.Id == p.Id);
                problems.Add($"{(p.Lock ? "What only a power opens," : p.Permanent ? "The shrine" : "The power-up")} {p.Id} ({PowerSupport.Name(p.Kind)}) can never be had: {block?.Missing ?? "its place can't be reached"}.");
            }
        return problems;
    }
}

/// <summary>Where a Random Game puts its power shrines: one homeworld per host (the owner, 2026-11-22: the last
/// randomized homeworld — Spyro the Dragon's sixth, the project's new world; Spyro 2's Winter Tundra; Year of the
/// Dragon's Midnight Mountain), a setting so more homeworlds can change it in one place.</summary>
public static class PowerShrineHomes
{
    /// <summary>The homeworld (level index in the host's own numbering: Spyro the Dragon's new world 70, Spyro 2's 21,
    /// Year of the Dragon's 27) and its name.</summary>
    public static (int Level, string Name) For(PowerGame game) => game switch
    {
        PowerGame.Spyro1 => (70, "the sixth homeworld (the project's new world)"),
        PowerGame.Spyro2 => (21, "Winter Tundra"),
        _ => (27, "Midnight Mountain"),
    };

    /// <summary>The shrines a Random Game makes, in order: the power and the share of the whole game's collectibles it
    /// asks for. Superflame for everything (as Dragon Shores gives it in Spyro 2), the others for less.</summary>
    public static IReadOnlyList<(PowerKind Kind, double Share)> Plan(PowerGame game) =>
        [.. new (PowerKind, double)[] { (PowerKind.Invincibility, 0.5), (PowerKind.Superfly, 0.75), (PowerKind.Superflame, 1.0) }
            .Where(p => PowerSupport.ShrineRefusal(game, p.Item1) is null)];
}
