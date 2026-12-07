namespace Spyro.Editor.Core.Objectives;

/// <summary>A kind of collectible objective, whatever game it comes from and whatever game hosts it.</summary>
/// <param name="Id">Stable id ("dragon", "gem", "egg", "yotd-egg", "orb", ...).</param>
/// <param name="Name">For screens and messages.</param>
/// <param name="Origin">The game it comes from.</param>
/// <param name="Bonus">Counted above 100% (its share is added on top) instead of inside it.</param>
public sealed record ObjectiveKindInfo(string Id, string Name, string Origin, bool Bonus = false);

/// <summary>What a game (or one level) holds of a kind and how much of it is found.</summary>
public sealed record ObjectiveCount(ObjectiveKindInfo Kind, int Found, int Total)
{
    public bool Present => Total > 0;
}

/// <summary>The kinds a game knows and how its completion percentage is made, engine-neutral: each core kind present has a
/// share of 100% (its weight over the weights of every core kind present), so a game reaches exactly 100% when everything
/// core is found, whatever mix it holds, and a kind it does not hold takes no share. A bonus kind adds its own share on top
/// (a host's bonus: Year of the Dragon's is the Super Bonus Round's treasure and egg, which take its game to 117%; see
/// <see cref="YearOfTheDragon.YearOfTheDragonObjectives.Percent"/>). Hosts write it in their own code: Spyro the
/// Dragon's (<see cref="SpyroTheDragon"/>) keeps the game's own weights per item, which this reproduces exactly.</summary>
public static class ObjectiveLedger
{
    public static readonly ObjectiveKindInfo Dragon = new("dragon", "Dragons", "Spyro the Dragon");
    public static readonly ObjectiveKindInfo Gem = new("gem", "Treasure", "Spyro the Dragon");
    public static readonly ObjectiveKindInfo Egg = new("egg", "Eggs", "Spyro the Dragon");
    public static readonly ObjectiveKindInfo YotdEgg = new("yotd-egg", "Year of the Dragon eggs", "Spyro: Year of the Dragon");
    public static readonly ObjectiveKindInfo Orb = new("orb", "Orbs", "Spyro 2: Ripto's Rage!");
    public static readonly ObjectiveKindInfo DragonflyEgg = new("dragonfly-egg", "Dragonfly eggs", "Spyro the Dragon (Japan)");
    /// <summary>A bonus kind for the ledger's own checks. (Year of the Dragon's skill points are a list of their own: measured on
    /// the game, they count toward no percentage.)</summary>
    public static readonly ObjectiveKindInfo SkillPoint = new("skill-point", "Skill points", "Spyro: Year of the Dragon", Bonus: true);
    /// <summary>Spyro 2's talismans (a level's percentage counts its own; <see cref="Spyro2.Spyro2Objectives.Weight"/>).</summary>
    public static readonly ObjectiveKindInfo Talisman = new("talisman", "Talismans", "Spyro 2: Ripto's Rage!");

    /// <summary>Spyro the Dragon's weights per item, extended: a gem 50 (12,000 of them before Gnasty's Loot), a dragon
    /// 6,000, an egg 10,000 (the egg thieves' and Year of the Dragon's), an orb 10,000 and a dragonfly egg 10,000. Treasure
    /// past 12,000 is the game's own bonus (+1% a hundred gems, to 120%).</summary>
    public static int SpyroTheDragonWeight(ObjectiveKindInfo kind) => kind.Id switch
    {
        "gem" => 50, "dragon" => 6000, _ => 10000,
    };

    /// <summary>The percentage of found over total with these weights per item: core kinds share 100%, bonus kinds add
    /// their own weight on top (over the same divisor). Integer division, as the games do: exactly 100 with every core item
    /// found, never 100 with one missing (all weights are multiples of 50 and the divisor is weights / 100).</summary>
    public static int Percent(IEnumerable<ObjectiveCount> counts, Func<ObjectiveKindInfo, int> weight)
    {
        long core = 0, found = 0, bonus = 0;
        foreach (var c in counts)
        {
            if (c.Total < 0 || c.Found < 0 || c.Found > c.Total) throw new ArgumentException($"{c.Kind.Name}: {c.Found} of {c.Total}.");
            long w = weight(c.Kind);
            if (c.Kind.Bonus) bonus += w * c.Found;
            else { core += w * c.Total; found += w * c.Found; }
        }
        if (core == 0) return 0;
        long divisor = core / 100;
        return (int)((found + bonus) / divisor);
    }

    /// <summary>Spyro the Dragon's percentage for a game holding these counts (treasure above 12,000 counted the game's way:
    /// with everything else found, 100 + (treasure - 12,000) / 100; Gnasty's Loot's 2,000 take it to 120).</summary>
    public static int SpyroTheDragon(IReadOnlyList<ObjectiveCount> counts)
    {
        var gem = counts.FirstOrDefault(c => c.Kind.Id == "gem");
        if (gem != null && gem.Found > 12000)
        {
            bool rest = counts.Where(c => c.Kind.Id != "gem" && !c.Kind.Bonus).All(c => c.Found == c.Total);
            if (rest) return 100 + (gem.Found - 12000) / 100;
        }
        var capped = counts.Select(c => c.Kind.Id == "gem" ? c with { Found = Math.Min(c.Found, 12000), Total = 12000 } : c);
        return Percent(capped, SpyroTheDragonWeight);
    }

    /// <summary>The kinds present in a level or a game, in a fixed order (the game's own first).</summary>
    public static IReadOnlyList<ObjectiveCount> Present(IEnumerable<ObjectiveCount> counts) =>
        [.. counts.Where(c => c.Present).OrderBy(c => Order.IndexOf(c.Kind.Id) is var i && i < 0 ? int.MaxValue : i)];

    private static readonly List<string> Order = ["gem", "dragon", "egg", "yotd-egg", "orb", "talisman", "dragonfly-egg", "skill-point"];
}
