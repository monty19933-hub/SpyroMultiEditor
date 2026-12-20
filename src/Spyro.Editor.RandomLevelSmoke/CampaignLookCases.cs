using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

internal static class CampaignLookCases
{
    public static void Run(RandomLevelLooks looks, Action<bool,string> check, int seeds)
    {
        foreach (var host in new[]{SceneryGame.SpyroTheDragon, SceneryGame.Spyro2, SceneryGame.YearOfTheDragon})
        {
            int[] weak = new int[2], repeats = new int[2];
            int count = 0;
            bool stable = true, unique = true;
            for (int seed = 1; seed <= seeds; seed++)
            {
                var game = new RandomGameOptions { Seed = seed, Kinds = LookGames.AllGames, Looks = LookGames.AllGames,
                    Sources = RandomSources.Everything(SourceGames.All, BonusAssets.None, host) };
                List<(int, RandomLevelOptions)> places = host switch
                {
                    SceneryGame.SpyroTheDragon => [.. RandomGamePlanner.Make(game).Levels.Select(l => (l.LevelId, l.Level))],
                    SceneryGame.Spyro2 => [.. Spyro2Levels.All.Where(l => l.Kind == Spyro2LevelKind.Level).Select(l => (l.Index, RandomGamePlanner.Spyro2LevelOptions(game, l.Index)))],
                    _ => [.. YotdRandomGame.Plan(new YotdRandomGameOptions { Game = game })
                        .Where(p => p.Way == YotdRandomGameWay.NewGround).Select(p => (p.Level.Index, p.Ground))]
                };
                count += places.Count;
                var before = RandomGameDeal.Deal(game with { MatchCampaignLooks = false }, places, looks);
                var after = RandomGameDeal.Deal(game, places, looks);
                stable &= after.SequenceEqual(RandomGameDeal.Deal(game, [.. places.AsEnumerable().Reverse()], looks));
                stable &= before.Zip(after).All(p => p.First with { Options = p.First.Options with { Theme = p.Second.Options.Theme } } == p.Second
                    && looks.Find(p.First.Options.Theme)?.Game == looks.Find(p.Second.Options.Theme)?.Game);
                for (int k = 0; k < 2; k++)
                {
                    var list = (k == 0 ? before : after).Select(d => RandomLevelGenerator.KindAndLook(d.Options, looks)).ToList();
                    weak[k] += list.Count(p => RandomLevelLooks.Weight(p.Look, p.Kind) < 1);
                    repeats[k] += list.Zip(list.Skip(1)).Count(p => SceneryPalette.LookOf(p.First.Look.Spyro1Key) == SceneryPalette.LookOf(p.Second.Look.Spyro1Key));
                    foreach (var group in list.GroupBy(p => p.Look.Game))
                        unique &= group.Chunk(looks.OfGame(group.Key).Count).All(c => c.Select(p => p.Look.Key).Distinct().Count() == c.Length);
                }
            }
            check(stable && unique && count > 0, $"{host}: {seeds} campaigns and {count} places preserve layout, seeds, sources, tracks, order and look cycles");
            check(weak[1] <= weak[0] && repeats[1] <= repeats[0], $"{host}: fallback terrain pairings {weak[0]} -> {weak[1]}, same neighbouring palette families {repeats[0]} -> {repeats[1]}");
        }
    }
}
