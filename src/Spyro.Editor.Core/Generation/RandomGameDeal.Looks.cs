namespace Spyro.Editor.Core.Generation;

public static partial class RandomGameDeal
{
    // The last level in a bag used to get whatever was left, even if that meant
    // using a castle's masonry palette in a swamp. Keep the source-game order,
    // but consider the whole bag, including unused choices in a short campaign.
    private static Dictionary<int, LevelTheme> MatchLooks(
        IReadOnlyList<(int Place, RandomLevelOptions Options)> levels, Dictionary<int, LevelStyle> kinds,
        IReadOnlyList<SceneryGame> deck, RandomLevelLooks looks, LevelRandom random)
    {
        var slots = new List<(int Place, LevelStyle Kind, SceneryGame Game)>();
        foreach (var (place, options) in levels)
        {
            if (options.Theme != null) continue;
            if (!kinds.TryGetValue(place, out var kind))
                kind = KindOf(options, options.OriginalCampaignSeed ?? options.Seed);
            slots.Add((place, kind, deck[slots.Count]));
        }

        // Start from a seeded weighted draw. Swaps are confined to one source
        // and one cycle, so no look can be repeated before that cycle is full.
        var picks = new LevelTheme[slots.Count];
        var bags = new Dictionary<SceneryGame, Bag<LevelTheme>>();
        for (int i = 0; i < slots.Count; i++)
        {
            var (_, kind, game) = slots[i];
            if (!bags.TryGetValue(game, out var bag)) bags[game] = bag = new(looks.OfGame(game));
            picks[i] = bag.Take(random, t => RandomLevelLooks.Weight(t, kind));
        }

        // Disc-derived matches get priority. Among good fits keep the original
        // variety instead of using the single highest weight for every seed.
        double Fit(int i, LevelTheme theme) =>
            Math.Log2(Math.Clamp(RandomLevelLooks.Weight(theme, slots[i].Kind), 0.125, 3));
        double Repeat(int i)
        {
            if (i < 1 || i >= picks.Length) return 0;
            var a = picks[i - 1]; var b = picks[i];
            if (a.Key == b.Key) return 3;
            if (a.Spyro1Key == b.Spyro1Key) return 1.6;
            return SceneryPalette.LookOf(a.Spyro1Key) == SceneryPalette.LookOf(b.Spyro1Key) ? 0.85 : 0;
        }

        foreach (var source in Enumerable.Range(0, slots.Count).GroupBy(i => slots[i].Game))
        {
            var pool = looks.OfGame(source.Key);
            foreach (var cycle in source.Chunk(pool.Count))
            {
                var used = cycle.Select(i => picks[i].Key).ToHashSet();
                var spare = pool.Where(t => !used.Contains(t.Key)).ToList();
                random.Shuffle(spare);
                // A small bounded search. Score just the seams affected by a
                // swap, counting a shared seam only once.
                for (int pass = 0; pass < 3; pass++)
                {
                    bool changed = false;
                    for (int x = 0; x < cycle.Length; x++)
                    {
                        int i = cycle[x], best = -1;
                        double gain = 0.001;
                        for (int y = x + 1; y < cycle.Length + spare.Count; y++)
                        {
                            int j = y < cycle.Length ? cycle[y] : -1;
                            LevelTheme a = picks[i], b = j >= 0 ? picks[j] : spare[y - cycle.Length];
                            double delta = Fit(i, b) - Fit(i, a);
                            if (j >= 0) delta += Fit(j, a) - Fit(j, b);
                            if (delta < -0.001) continue;
                            double Seams() => Repeat(i) + Repeat(i + 1) +
                                (j < 0 ? 0 : (j == i + 1 ? 0 : Repeat(j)) + Repeat(j + 1));
                            delta += Seams();
                            picks[i] = b;
                            if (j >= 0) picks[j] = a;
                            delta -= Seams();
                            picks[i] = a;
                            if (j >= 0) picks[j] = b;
                            if (delta > gain) { best = y; gain = delta; }
                        }
                        if (best < 0) continue;
                        if (best < cycle.Length) (picks[i], picks[cycle[best]]) = (picks[cycle[best]], picks[i]);
                        else (picks[i], spare[best - cycle.Length]) = (spare[best - cycle.Length], picks[i]);
                        changed = true;
                    }
                    if (!changed) break;
                }
            }
        }
        return Enumerable.Range(0, slots.Count).ToDictionary(i => slots[i].Place, i => picks[i]);
    }
}
