using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.Powers;

/// <summary>What a Random Game's Spyro 2 level gives up so that a power-up and its metal box fit in it. The other games' objects
/// come first and fill the level's list of kinds, its memory or its pictures, so without this most levels had no room for the
/// two. Nothing that counts is given up: gems, what holds them, dragons, eggs and signs all stay.</summary>
public static class Spyro2GuestRoom
{
    /// <summary>One thing given up: the brought objects it is about and the level the plain chest they become comes from (null: they
    /// go).</summary>
    public sealed record Step(IReadOnlyList<int> Ids, string? ChestFrom);

    /// <summary>The chest any hit opens, which needs nothing about it: whatever chest it takes the place of can be opened there.</summary>
    public const int PlainChest = 0x0C2;
    private const string PlainChestHome = "artisans";
    /// <summary>The brought chests that hold gems and may become one (not the locked chest, whose key would be left over).</summary>
    private static readonly int[] Chests = [0x0C3, 0x138, 0x149, 0x186];

    /// <summary>What a level can give up, in the order to do it: first its brought chests of the rarer kinds become plain ones, with
    /// the same gems; then brought creatures go, the rarest kind first, at most half of the kinds; last, the most frequent kind of
    /// chest too.</summary>
    public static IReadOnlyList<Step> Steps(Spyro2LevelEdits edits)
    {
        var guests = (edits.FromSpyro1?.Objects ?? []).Where(o => o.Random == true && o.Objective != true).ToList();
        List<Step> steps = [];
        var chests = guests.Where(o => Chests.Contains(o.Class)).GroupBy(o => (o.Class, o.SourceLevel)).OrderBy(g => g.Count()).ThenBy(g => g.Key.Class).ThenBy(g => g.Key.SourceLevel, StringComparer.Ordinal).ToList();
        string? plain = guests.FirstOrDefault(o => o.Class == PlainChest)?.SourceLevel;
        // (Without a plain chest there, there is a kind less only from the second kind on.)
        bool fewer = plain is not null || chests.Count >= 2;
        Step Plain(IEnumerable<Spyro2Spyro1Object> kind) => new([.. kind.Select(o => o.Id)], plain ?? PlainChestHome);
        if (fewer) steps.AddRange(chests.SkipLast(1).Select(Plain));
        var creatures = guests.Where(o => o.GemValue is null && o.Replaces is null && !CrossoverBonus.IsEgg(o.Class) && o.Class != CrossoverBonus.Sign
                && Spyro2Spyro1Catalog.Find(o.Class)?.Role is Spyro2Spyro1Role.Enemy or Spyro2Spyro1Role.Fodder)
            .GroupBy(o => (o.Class, o.SourceLevel)).OrderBy(g => g.Count()).ThenBy(g => g.Key.Class).ThenBy(g => g.Key.SourceLevel, StringComparer.Ordinal).ToList();
        foreach (var kind in creatures.Take(creatures.Count / 2)) steps.Add(new([.. kind.Select(o => o.Id)], null));
        if (fewer) steps.AddRange(chests.TakeLast(1).Select(Plain));
        return steps;
    }

    /// <summary>Gives up what <paramref name="step"/> says; returns how many objects went.</summary>
    public static int Give(Spyro2LevelEdits edits, Step step)
    {
        if (edits.FromSpyro1 is not { } from) return 0;
        if (step.ChestFrom is not { } home) return from.Objects.RemoveAll(o => step.Ids.Contains(o.Id));
        foreach (var o in from.Objects.Where(o => step.Ids.Contains(o.Id))) { o.Class = PlainChest; o.SourceLevel = home; }
        return 0;
    }
}
