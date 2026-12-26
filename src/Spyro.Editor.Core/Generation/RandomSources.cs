namespace Spyro.Editor.Core.Generation;

/// <summary>Allowed donors for one job. A host's required story objects, doors and save rows are never donors.</summary>
[Flags]
public enum SourceGames { None = 0, Spyro1 = 1, Spyro2 = 2, Spyro3 = 4, All = 7 }

[Flags]
public enum BonusAssets { None = 0, DragonflyEggs = 1, Signs = 2, Crash = 4 }

/// <summary>Shared by Random Level, Random Homeworld and Random Game. A null recipe retains legacy seed behaviour.</summary>
public sealed record RandomSources(SourceGames Gems, SourceGames Objects, SourceGames Enemies,
    SourceGames Music, SourceGames Terrain, SourceGames Looks, SourceGames Collectibles,
    BonusAssets Extras = BonusAssets.None, bool Chaos = false)
{
    // Old recipes and jobs still request a single egg. Story eggs have their own totals.
    public const int MaxHuntSize = 8;
    public int EggsPerLevel { get; init; } = 1;
    /// <summary>Every level made plays a brand-new song of its own, made with sounds from the games of the Music row. Recipes saved
    /// before it (and their seeds) keep picking the games' songs.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool NewSongs { get; init; }
    [System.Text.Json.Serialization.JsonIgnore]
    public int HuntSize => Extras.HasFlag(BonusAssets.DragonflyEggs) ? Math.Clamp(EggsPerLevel, 1, MaxHuntSize) : 0;

    public string? HuntResult(int placed, bool sign)
    {
        if (HuntSize == 0 && !Extras.HasFlag(BonusAssets.Signs)) return null;
        var parts = new List<string>();
        if (HuntSize > 0) parts.Add($"{placed} of {HuntSize} dragonfly eggs");
        if (Extras.HasFlag(BonusAssets.Signs)) parts.Add(sign ? "guide sign placed" : "guide sign omitted");
        return "Bonus hunt · " + string.Join(" · ", parts) + ".";
    }

    public static SourceGames Bit(SceneryGame game) => (SourceGames)(1 << (int)game);
    public static SceneryGame[] Pool(SourceGames games) =>
        [.. Enum.GetValues<SceneryGame>().Where(g => (games & Bit(g)) != 0)];
    public static RandomSources Everything(SourceGames available, BonusAssets extras, SceneryGame host) =>
        new(available, available, available, available, SourceGames.All, available, available,
            extras, true) { NewSongs = true };

    /// <summary>A space-constrained Spyro 1 fill uses one allowed source per object
    /// category, preferring the host. Keep objectives, bonus hunts and all other choices.</summary>
    public RandomSources CompactObjects()
    {
        static SourceGames One(SourceGames allowed) => allowed.HasFlag(SourceGames.Spyro1) ? SourceGames.Spyro1 :
            allowed.HasFlag(SourceGames.Spyro2) ? SourceGames.Spyro2 : allowed & SourceGames.Spyro3;
        return this with { Objects = One(Objects), Enemies = One(Enemies), Gems = One(Gems), Chaos = false };
    }

    public bool Valid() =>
        new[] { Gems, Objects, Enemies, Music, Terrain, Looks, Collectibles }.All(m => m != 0 && (m & ~SourceGames.All) == 0)
        && EggsPerLevel is >= 1 and <= MaxHuntSize
        && (Extras & ~(BonusAssets.DragonflyEggs | BonusAssets.Signs | BonusAssets.Crash)) == 0;

    /// <summary>Adapt a saved recipe to the discs open in a different editor. Layout
    /// families are generated locally. Each other row needs at least one usable source.</summary>
    public RandomSources ForHost(SceneryGame host, SourceGames available, BonusAssets extras)
    {
        var own = Bit(host);
        available |= own;
        if (Chaos) return Everything(available, extras, host) with { EggsPerLevel = EggsPerLevel, NewSongs = NewSongs };
        SourceGames Row(SourceGames wanted) => (wanted & available) == 0 ? own : wanted & available;
        return new(Row(Gems), Row(Objects), Row(Enemies), Row(Music), Terrain, Row(Looks),
            (Collectibles & available) | own, Extras & extras) { EggsPerLevel = EggsPerLevel, NewSongs = NewSongs };
    }

    public bool Includes(SourceGames games, SceneryGame game) => (games & Bit(game)) != 0;
    public bool Uses(SceneryGame game) => Includes(Objects | Enemies, game);
    public int Count(SceneryGame game, int? count, int suggested) =>
        !Includes(Collectibles, game) ? 0 : count is > 0 ? count.Value : suggested;

    public RandomGemSource GemChoice() => Gems switch
    {
        SourceGames.Spyro1 => RandomGemSource.SpyroTheDragon,
        SourceGames.Spyro2 => RandomGemSource.Spyro2,
        SourceGames.Spyro3 => RandomGemSource.YearOfTheDragon,
        // Both sequels share the same gem cut on sequel hosts.
        _ => RandomGemSource.Mixed,
    };

    public SceneryGame Pick(SourceGames games, long seed, string stream) =>
        new LevelRandom(seed).Aside(stream).Pick(Pool(games));

    public LookGames PickLook(SourceGames games, long seed, string stream) =>
        Pick(games, seed, stream) switch
        {
            SceneryGame.Spyro2 => LookGames.Spyro2,
            SceneryGame.YearOfTheDragon => LookGames.YearOfTheDragon,
            _ => LookGames.SpyroTheDragon,
        };
}
