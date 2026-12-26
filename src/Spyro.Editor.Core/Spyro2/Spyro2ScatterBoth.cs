using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.Spyro2;

public static partial class Spyro2Scatter
{
    /// <summary>Random objects with both games (<see cref="Spyro2ScatterOptions.Spyro1"/>), keeping only what the level can
    /// take: the arrangement is built into the level as Create BIN would (<see cref="Spyro2Spyro1Import.Refusal"/>: memory,
    /// model slots, the 255 places gems can have), and while it is refused Spyro the Dragon's enemies, then its animals,
    /// then its gems, then its chests are left out (fewer kinds of each go first, and of the chests the plain one) and fewer groups are its, until it fits (at worst the level's own only, as with this
    /// game alone). The words say what was left out and why. <paramref name="edits"/> are not changed (what an earlier
    /// arrangement brought is taken out of a copy first: <see cref="TakeOutBrought"/>).</summary>
    public static Spyro2ScatterResult ArrangeBoth(Spyro2Disc disc, Spyro2Level level, Spyro2LevelEdits? edits, Spyro2ScatterOptions options, UniversalSourceLibrary spyro1)
    {
        var start = Copy(edits, level);
        TakeOutBrought(start);
        if (options.Spyro1 is not { Count: > 0 }) return Arrange(disc, level, start, options, spyro1);
        var gemsOnly = options with { Spyro1Enemies = false, Spyro1Fodder = false, Spyro1Holders = false };
        var steps = new List<Spyro2ScatterOptions>
        {
            // (The owner, 2026-12-23: every ordinary level should show a chest or two of the first game's: creatures, which cost the most,
            // give way before them.)
            options, options with { Spyro1ChestKinds = 3 }, options with { Spyro1ChestKinds = 3, Spyro1CreatureKinds = 1 },
            options with { Spyro1Enemies = false, Spyro1ChestKinds = 3, Spyro1CreatureKinds = 1 },
        };
        var chests = options with { Spyro1Enemies = false, Spyro1Fodder = false };
        steps.AddRange([chests, chests with { Spyro1ChestKinds = 2 }, chests with { Spyro1ChestKinds = 1 }]);
        // (The first game's gems only where they are not what was asked for.)
        if (options.Spyro1Holders && options.GemSource is not (Generation.RandomGemSource.SpyroTheDragon or Generation.RandomGemSource.Mixed))
            steps.AddRange([chests with { Spyro1Gems = false, Spyro1ChestKinds = 2 }, chests with { Spyro1Gems = false, Spyro1ChestKinds = 1 }]);
        steps.AddRange([chests with { Spyro1WideHolders = false }, gemsOnly]);
        if (options.GemSource == Generation.RandomGemSource.SpyroTheDragon)
            steps.AddRange(new[] { 0.75, 0.5, 0.35, 0.2, 0.15 }.Select(share => gemsOnly with { GemImportShare = share }));
        else
            steps.Add(gemsOnly with { Spyro1Share = Math.Min(0.15, options.Spyro1Share) });
        if (options.Sources is { Extras: not Generation.BonusAssets.None } pools)
        {
            var ordinary = pools with { Extras = Generation.BonusAssets.None };
            steps.AddRange(steps.Select(step => step with { Sources = ordinary }).ToArray());
        }
        string? why = null;
        foreach (var step in steps.Distinct())
        {
            var result = Arrange(disc, level, start, step, spyro1);
            if (result.Brought.Count == 0) continue;
            var trial = Copy(start, level);
            result.ApplyTo(trial);
            Spyro2Rewards.PreviewPending(level, trial);
            why = Spyro2Spyro1Import.Refusal(disc, level, trial, spyro1);
            if (why != null) continue;
            if (step == options) return result;
            return result with { Words = [.. result.Words, $"Some imports were left out to fit {level.Name}'s save and model space."] };
        }
        var alone = Arrange(disc, level, start, options with { Spyro1 = null }, spyro1);
        return alone with { Words = [.. alone.Words, "No Spyro the Dragon objects came in: " + (why ?? $"{level.Name} offers none of them a place.")] };
    }

    private static Spyro2LevelEdits Copy(Spyro2LevelEdits? edits, Spyro2Level level)
    {
        var all = new Spyro2Edits();
        if (edits != null) all.Levels.Add(edits);
        return Spyro2Edits.FromJson(all.ToJson()).Find(level.Index) ?? new Spyro2LevelEdits { Level = level.Index, LevelName = level.Name };
    }
}
