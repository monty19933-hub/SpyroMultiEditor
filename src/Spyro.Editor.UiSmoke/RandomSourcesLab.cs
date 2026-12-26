using Spyro.Editor.Core.Crash;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Universal;
using Spyro.Editor.Core.Workspace;

/// <summary>Optional source selection for the three existing disc-backed Random Game labs.
/// Set RANDOM_GAME_SOURCES to the JSON for RandomSources. Only configure the labs' disposable projects.</summary>
internal static class RandomSourcesLab
{
    internal static void BonusDiscs(string root)
    {
        var workspace = new EditorWorkspace(root);
        if (Environment.GetEnvironmentVariable("RANDOM_GAME_JAPAN") is { Length: > 0 } japan)
            UniversalJapaneseDiscLocator.Configure(workspace, japan);
        if (Environment.GetEnvironmentVariable("RANDOM_GAME_CRASH") is { Length: > 0 } crash)
            CrashWarpedDiscLocator.Configure(workspace, crash);
    }

    internal static RandomGameOptions Select(RandomGameOptions options)
    {
        // RANDOM_PLACES=many|some: whole places of the games in its levels.
        if (Enum.TryParse<PlacesMix>(Environment.GetEnvironmentVariable("RANDOM_PLACES"), true, out var places)) options = options with { Places = places };
        // RANDOM_GAME_WINDOW=1: as the window offers a new game with all three discs: every game's kinds, looks and objects.
        if (Environment.GetEnvironmentVariable("RANDOM_GAME_WINDOW") == "1")
            options = options with { Kinds = LookGames.AllGames, Looks = LookGames.AllGames, BothGamesObjects = true, AllGamesObjects = true, ObjectsFollowLook = true };
        if (Environment.GetEnvironmentVariable("RANDOM_GAME_FIT") == "1")
            options = options with { FitEncounters = true, Size = null };
        if (Environment.GetEnvironmentVariable("RANDOM_GAME_SOURCES") is not { Length: > 0 } json) return options;
        var sources = System.Text.Json.JsonSerializer.Deserialize<RandomSources>(json);
        if (sources?.Valid() != true) throw new InvalidDataException("Missing or invalid random sources.");
        return options with
        {
            Sources = sources, Kinds = LookGames.AllGames, Looks = LookGames.AllGames,
            BothGamesObjects = sources.Uses(SceneryGame.Spyro2), AllGamesObjects = sources.Uses(SceneryGame.YearOfTheDragon),
            GemSource = sources.GemChoice(), Orbs = sources.Count(SceneryGame.Spyro2, options.Orbs, 1),
            YotdEggs = sources.Count(SceneryGame.YearOfTheDragon, options.YotdEggs, 1)
        };
    }
}
