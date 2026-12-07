using System.Text.Json.Serialization;
using Spyro.Editor.Core.Objectives;

namespace Spyro.Editor.Core.Powers;

/// <summary>A kind of collectible a shrine can ask for: its id (the objective ledger's: "dragon", "orb", "talisman",
/// "gem", "yotd-egg", "egg", "dragonfly-egg"), its name for one and for many, and the game it comes from.</summary>
public sealed record PowerNeedKind(string Id, string One, string Many, string Origin);

/// <summary>What a shrine asks for before it gives its power: at least this many of each kind (found in the whole game;
/// gems are gems found, whatever was paid to Moneybags).</summary>
public sealed class PowerNeeds
{
    private Dictionary<string, int> _counts = [];
    /// <summary>Kind id to count (0 or missing: not asked).</summary>
    public Dictionary<string, int> Counts { get => _counts; set => _counts = value ?? []; }

    [JsonIgnore] public bool IsEmpty => Counts.Values.All(v => v <= 0);

    public int Of(string kind) => Counts.TryGetValue(kind, out int n) ? Math.Max(0, n) : 0;

    public PowerNeeds With(string kind, int count)
    {
        var copy = new PowerNeeds { Counts = new(Counts) };
        if (count <= 0) copy.Counts.Remove(kind); else copy.Counts[kind] = count;
        return copy;
    }

    /// <summary>In words, in the kinds' order: "50 dragons, 40 orbs and 14,000 gems"; "nothing" when empty.</summary>
    public string Words()
    {
        var parts = PowerRequirementKinds.All.Where(k => Of(k.Id) > 0).Select(k => PowerRequirementKinds.Count(k, Of(k.Id))).ToList();
        if (parts.Count == 0) return "nothing";
        return parts.Count == 1 ? parts[0] : string.Join(", ", parts.Take(parts.Count - 1)) + " and " + parts[^1];
    }

    /// <summary>The need for the progression checker (<see cref="Logic.LogicNeed"/> format): every count at once.</summary>
    public string LogicJson()
    {
        var parts = PowerRequirementKinds.All.Where(k => Of(k.Id) > 0).Select(k => k.Id == "gem"
            ? $"{{\"gemsFound\": {Of(k.Id)}}}"
            : $"{{\"count\": {{\"item\": \"{k.Id}\", \"n\": {Of(k.Id)}}}}}").ToList();
        return parts.Count == 0 ? "null" : "{\"all\": [" + string.Join(", ", parts) + "]}";
    }
}

/// <summary>A power shrine: the power it gives for good, and what it asks for first.</summary>
public sealed class PowerShrine
{
    /// <summary>The power's id (<see cref="PowerSupport.Id"/>).</summary>
    public string Power { get; set; } = "superflame";
    private PowerNeeds _needs = new();
    public PowerNeeds Needs { get => _needs; set => _needs = value ?? new(); }

    [JsonIgnore] public PowerKind Kind => PowerSupport.FromId(Power) ?? PowerKind.Superflame;

    public string Words() => $"{PowerSupport.Name(Kind)} for good, for {Needs.Words()}";
}

/// <summary>The collectible kinds, and which a host game can count.</summary>
public static class PowerRequirementKinds
{
    public static readonly PowerNeedKind Dragon = new(ObjectiveLedger.Dragon.Id, "dragon", "dragons", "Spyro the Dragon");
    public static readonly PowerNeedKind Orb = new(ObjectiveLedger.Orb.Id, "orb", "orbs", "Spyro 2");
    public static readonly PowerNeedKind Talisman = new(ObjectiveLedger.Talisman.Id, "talisman", "talismans", "Spyro 2");
    public static readonly PowerNeedKind Gem = new(ObjectiveLedger.Gem.Id, "gem", "gems", "every game");
    public static readonly PowerNeedKind YotdEgg = new(ObjectiveLedger.YotdEgg.Id, "dragon egg", "dragon eggs", "Year of the Dragon");
    /// <summary>Spyro the Dragon's eggs: the egg thieves' and any Year of the Dragon eggs placed in it (the game counts them as
    /// one kind).</summary>
    public static readonly PowerNeedKind ThiefEgg = new(ObjectiveLedger.Egg.Id, "egg", "eggs", "Spyro the Dragon");
    public static readonly PowerNeedKind DragonflyEgg = new(ObjectiveLedger.DragonflyEgg.Id, "dragonfly egg", "dragonfly eggs", "Spyro the Dragon (Japan)");

    public static readonly IReadOnlyList<PowerNeedKind> All = [Dragon, Orb, Talisman, Gem, DragonflyEgg, YotdEgg, ThiefEgg];

    public static PowerNeedKind? Find(string id) => All.FirstOrDefault(k => k.Id == id);

    public static string Count(PowerNeedKind kind, int n) => $"{n:N0} {(n == 1 ? kind.One : kind.Many)}";

    /// <summary>The kinds a shrine in <paramref name="game"/> can count (the game's own and the other games' it hosts as
    /// objectives). Spyro 2 hosts Spyro the Dragon's dragons and Year of the Dragon's eggs; its own are orbs, talismans
    /// and gems. Year of the Dragon hosts dragons and orbs; its own are gems and eggs. Spyro the Dragon counts its dragons,
    /// eggs (the egg thieves' with Year of the Dragon's), gems and the Spyro 2 orbs it hosts.</summary>
    public static IReadOnlyList<PowerNeedKind> ForHost(PowerGame game) => game switch
    {
        PowerGame.Spyro2 => [Dragon, Orb, Talisman, Gem, YotdEgg],
        PowerGame.Yotd => [Dragon, Orb, Gem, YotdEgg],
        _ => [Dragon, ThiefEgg, Gem, Orb],
    };

    /// <summary>Why <paramref name="needs"/> can't be asked in a project of <paramref name="game"/> holding
    /// <paramref name="totals"/> (kind id to how many the whole game holds) — a kind the game can't count, or more than
    /// the game holds (the shrine could never open). Null: fine.</summary>
    public static string? Refusal(PowerGame game, PowerNeeds needs, IReadOnlyDictionary<string, int> totals)
    {
        var host = ForHost(game);
        foreach (var (id, n) in needs.Counts.Where(kv => kv.Value > 0))
        {
            var kind = Find(id);
            if (kind is null) return $"A shrine asks for \"{id}\", which no game has.";
            if (!host.Contains(kind)) return $"A {PowerSupport.GameName(game)} shrine can't count {kind.Many} ({kind.Origin}'s).";
            int have = totals.TryGetValue(id, out int t) ? t : 0;
            if (n > have) return $"A shrine asks for {Count(kind, n)}, but the whole game holds only {Count(kind, have)}: it could never open.";
        }
        return null;
    }

    /// <summary>A shrine's needs made from the game's totals: <paramref name="share"/> of each kind present (rounded down;
    /// gems to a hundred), at least one of a kind that is there. Every kind present is asked (the end homeworld's shrine
    /// sums up the whole game).</summary>
    public static PowerNeeds Derive(PowerGame game, IReadOnlyDictionary<string, int> totals, double share)
    {
        var needs = new PowerNeeds();
        foreach (var kind in ForHost(game))
        {
            int have = totals.TryGetValue(kind.Id, out int t) ? t : 0;
            if (have <= 0) continue;
            int n = (int)Math.Floor(have * Math.Clamp(share, 0, 1));
            if (kind.Id == "gem") n = n / 100 * 100;
            needs.Counts[kind.Id] = Math.Clamp(n, 1, have);
        }
        return needs;
    }
}
