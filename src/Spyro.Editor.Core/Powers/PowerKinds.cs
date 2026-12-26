namespace Spyro.Editor.Core.Powers;

/// <summary>A power Spyro can be given: for a while (a power-up) or for good (a power shrine). The three games have these
/// powers natively in different places; <see cref="PowerSupport"/> says what each game can do.</summary>
public enum PowerKind
{
    /// <summary>Fireballs instead of flame (Spyro 2 and Year of the Dragon power-up gates; Spyro the Dragon's fairy kiss
    /// in Haunted Towers is the same power: a stronger, red flame that breaks armour).</summary>
    Superflame,
    /// <summary>Flying up and about freely for a while.</summary>
    Superfly,
    /// <summary>Spyro glows and harm does not touch him; touching enemies beats them.</summary>
    Invincibility,
    /// <summary>The fast charge supercharge ground gives.</summary>
    Supercharge,
    /// <summary>Ice breath that freezes enemies (Spyro 2's Cloud Temples gate).</summary>
    Superfreeze,
}

/// <summary>The game a project is built in (the host).</summary>
public enum PowerGame { Spyro1, Spyro2, Yotd }

/// <summary>How a game does a power: its own code (native), code the editor brings or writes (ported), only in levels
/// whose own code has it, or not yet.</summary>
public enum PowerHow { Native, NativeInSomeLevels, Ported, NotYet }

/// <summary>What one game can do with one power, for a while (a power-up) and for good (a shrine), in plain words.</summary>
public sealed record PowerAbility(PowerGame Game, PowerKind Kind, PowerHow Temporary, PowerHow Permanent, string Words)
{
    /// <summary>A power-up the editor places (temporary).</summary>
    public bool CanPlace => Temporary is PowerHow.Native or PowerHow.Ported or PowerHow.NativeInSomeLevels;
    /// <summary>A shrine can give it for good.</summary>
    public bool CanShrine => Permanent is PowerHow.Native or PowerHow.Ported;
}

/// <summary>Names and what each game can do (measured: see <c>docs/research/power-ups-20261122.md</c>).</summary>
public static class PowerSupport
{
    public static readonly IReadOnlyList<PowerKind> Kinds = Enum.GetValues<PowerKind>();

    public static string Name(PowerKind kind) => kind switch
    {
        PowerKind.Superflame => "Superflame",
        PowerKind.Superfly => "Superfly",
        PowerKind.Invincibility => "Invincibility",
        PowerKind.Supercharge => "Supercharge",
        PowerKind.Superfreeze => "Superfreeze (ice breath)",
        _ => kind.ToString(),
    };

    /// <summary>A short id for files and logic items ("superflame", ...).</summary>
    public static string Id(PowerKind kind) => kind.ToString().ToLowerInvariant();

    public static PowerKind? FromId(string? id) => Kinds.Cast<PowerKind?>().FirstOrDefault(k => string.Equals(Id(k!.Value), id, StringComparison.OrdinalIgnoreCase));

    public static string GameName(PowerGame game) => game switch
    {
        PowerGame.Spyro1 => "Spyro the Dragon",
        PowerGame.Spyro2 => "Spyro 2: Ripto's Rage!",
        _ => "Spyro: Year of the Dragon",
    };

    /// <summary>Spyro 2's levels whose own code has the supercharge power-up (their gates give it: Idol Springs,
    /// Hurricos, Robotica Farms). Elsewhere the supercharge state's animation is missing and the game stops (seen in
    /// Glimmer).</summary>
    public static readonly IReadOnlySet<int> Spyro2SuperchargeLevels = new HashSet<int> { 2, 4, 25 };
    /// <summary>Spyro 2's level whose own code has the ice breath (Cloud Temples); elsewhere the game stops (seen in Glimmer).</summary>
    public static readonly IReadOnlySet<int> Spyro2SuperfreezeLevels = new HashSet<int> { 23 };

    private static readonly PowerAbility[] Table =
    [
        // Spyro 2: the power-up gate (class 460) and Spyro's power timers are in every level; superfly, supercharge and ice
        // breath need code and poses of Spyro only some levels have.
        new(PowerGame.Spyro2, PowerKind.Superflame, PowerHow.Native, PowerHow.Native,
            "The game's own power-up gate, lit by defeating enemies; for good: the game's own Dragon Shores reward flag."),
        new(PowerGame.Spyro2, PowerKind.Superfly, PowerHow.Native, PowerHow.Ported,
            "The game's own power-up gate; where a level's own code can't fly Spyro, Create BIN brings Glimmer's (Spyro2.Spyro2Superfly) if the level has the memory. For good: the editor keeps the game's superfly timer full."),
        new(PowerGame.Spyro2, PowerKind.Invincibility, PowerHow.Native, PowerHow.Native,
            "The game's own power-up gate; for good: the game's own flag that keeps invincibility on."),
        new(PowerGame.Spyro2, PowerKind.Supercharge, PowerHow.Ported, PowerHow.NotYet,
            "The game's own gate in every level: where a level's own code has no supercharge, Create BIN brings Hurricos' (Spyro2.Spyro2Supercharge). Supercharge for good is not built yet."),
        new(PowerGame.Spyro2, PowerKind.Superfreeze, PowerHow.NativeInSomeLevels, PowerHow.NotYet,
            "Only in Cloud Temples, whose own code has the ice breath; other levels stop the game."),
        // Year of the Dragon (YotdPowers): Spyro's timers are in every level; superflame needs the fireball four levels' main areas have; superfly
        // needs a pose Spyro has in Sunrise Spring only.
        new(PowerGame.Yotd, PowerKind.Superflame, PowerHow.NativeInSomeLevels, PowerHow.Native,
            "Only in the four levels whose main area has superflame's fireball (Midday Garden, Charmed Ridge, Scorch's Pit, Super Bonus Round); elsewhere the game stops when Spyro breathes it. For good: the game's own flag, kept by the editor's code wherever the area loaded has the fireball."),
        new(PowerGame.Yotd, PowerKind.Invincibility, PowerHow.Native, PowerHow.Native,
            "The game's own invincibility (its timer works in every level); for good: the game's own flag that keeps it on."),
        new(PowerGame.Yotd, PowerKind.Superfly, PowerHow.NativeInSomeLevels, PowerHow.NotYet,
            "Only in Sunrise Spring, where Spyro's model has the flying pose; elsewhere the game stops when he flies. Not for good."),
        new(PowerGame.Yotd, PowerKind.Supercharge, PowerHow.NotYet, PowerHow.NotYet, "Year of the Dragon's supercharge is its ground (Molten Crater, Icy Peak), not a power-up."),
        new(PowerGame.Yotd, PowerKind.Superfreeze, PowerHow.NotYet, PowerHow.NotYet, "Year of the Dragon has no ice breath."),
        // Spyro the Dragon (Spyro1Powers): superflame is the Haunted Towers fairy's kiss, its timer kept by the executable in
        // every level; the editor's power-up gives it for a while, its shrine for good (the executable changed in place).
        new(PowerGame.Spyro1, PowerKind.Superflame, PowerHow.Ported, PowerHow.Ported,
            "The fairy's kiss (Haunted Towers' superflame), given by the editor's power-up for a while, or for good by its shrine (kept after a death, a level change and Load Game)."),
        new(PowerGame.Spyro1, PowerKind.Superfly, PowerHow.NotYet, PowerHow.NotYet, "Spyro the Dragon has no superfly."),
        new(PowerGame.Spyro1, PowerKind.Invincibility, PowerHow.NotYet, PowerHow.NotYet, "Spyro the Dragon has no invincibility power."),
        new(PowerGame.Spyro1, PowerKind.Supercharge, PowerHow.NotYet, PowerHow.NotYet, "Spyro the Dragon's supercharge is its ground (Tile Type); the supercharge pads bring more."),
        new(PowerGame.Spyro1, PowerKind.Superfreeze, PowerHow.NotYet, PowerHow.NotYet, "Spyro the Dragon has no ice breath."),
    ];

    public static PowerAbility For(PowerGame game, PowerKind kind) => Table.First(a => a.Game == game && a.Kind == kind);

    public static IReadOnlyList<PowerAbility> Of(PowerGame game) => [.. Table.Where(a => a.Game == game)];

    /// <summary>Why a power-up of <paramref name="kind"/> can't go in level <paramref name="level"/> of
    /// <paramref name="game"/> (null: it can).</summary>
    public static string? PlaceRefusal(PowerGame game, PowerKind kind, int level)
    {
        var a = For(game, kind);
        if (a.Temporary == PowerHow.NotYet) return $"{Name(kind)}: {a.Words}";
        if (game == PowerGame.Spyro2 && kind == PowerKind.Supercharge && !Spyro2.Spyro2Supercharge.Supported(level) && !Spyro2.Spyro2Supercharge.Native.Contains(level))
            return "A supercharge power-up can't go in this level: the editor can't give its code Spyro's supercharge.";
        if (game == PowerGame.Yotd && kind == PowerKind.Superflame && !YotdPowers.SuperflameLevels.Contains(level))
            return "A superflame power-up works only in Midday Garden, Charmed Ridge, Scorch's Pit and the Super Bonus Round: the other levels have no superflame fireball of their own (Bamboo Terrace's and Fireworks Factory's are in a sub-area), and the game stops when Spyro breathes it.";
        if (game == PowerGame.Yotd && kind == PowerKind.Superfly && !YotdPowers.SuperflyLevels.Contains(level))
            return "A superfly power-up works only in Sunrise Spring: elsewhere Spyro's model has no flying pose, and the game stops when he flies.";
        if (game == PowerGame.Spyro2 && kind == PowerKind.Superfreeze && !Spyro2SuperfreezeLevels.Contains(level))
            return "A superfreeze (ice breath) power-up works only in Cloud Temples: the other levels' own code has no ice breath, and the game stops when Spyro breathes it.";
        return null;
    }

    /// <summary>Why a shrine can't give <paramref name="kind"/> for good in <paramref name="game"/> (null: it can).</summary>
    public static string? ShrineRefusal(PowerGame game, PowerKind kind)
    {
        var a = For(game, kind);
        return a.CanShrine ? null : $"{Name(kind)} for good: {a.Words}";
    }
}
