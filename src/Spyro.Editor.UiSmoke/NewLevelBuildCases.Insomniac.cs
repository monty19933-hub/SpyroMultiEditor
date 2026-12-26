using Spyro.Editor.App.Views;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Universal;

/// <summary><c>insomniac-objects</c> (proof, not in the gate): File › Random Level… (the RANDOM_ variables as for
/// <c>random-level</c>), then Objects › Random objects once as the card fills it (RANDOM_TREASURE, default 300; seed
/// RANDOM_OBJECTS_SEED, default 101; RANDOM_OBJECTS_GAMES=2 or 3 takes kinds of that many games;
/// RANDOM_OBJECTS_FULL=1 first adds big kinds of other levels by hand until no more fit), saved, for the emulator pictures of how Random objects lays a level out.</summary>
internal static partial class NewLevelBuildCases
{
    private static void InsomniacObjectsStep(MainWindow window, string outDir)
    {
        RandomLevelStep(window, outDir);
        int treasure = int.Parse(Environment.GetEnvironmentVariable("RANDOM_TREASURE") ?? "300");
        long seed = long.Parse(Environment.GetEnvironmentVariable("RANDOM_OBJECTS_SEED") ?? "101");
        var made = window.LastRandomLevelForTesting!;
        if (Environment.GetEnvironmentVariable("RANDOM_OBJECTS_FULL") == "1") FillWithOtherKinds(window, made.Report.ObjectsLevel);
        var choice = new MainWindow.RandomObjectsChoice(made.Report.ObjectsLevel, "", 0, MainWindow.RandomObjectsEnemies(LevelDifficulty.Medium, treasure), treasure, 0, Seed: seed,
            BothGames: Environment.GetEnvironmentVariable("RANDOM_OBJECTS_GAMES") is "2" or "3", Yotd: Environment.GetEnvironmentVariable("RANDOM_OBJECTS_GAMES") == "3");
        var task = (Task)Invoke(window, "RandomizeObjectsAsync", choice)!;
        Wait(() => task.IsCompleted, "Random objects", 1800);
        task.GetAwaiter().GetResult();
        Console.WriteLine("random objects: " + Status(window));
        if (window.LastRandomObjectsRefusal is { } refusal) throw new InvalidOperationException("Create BIN would refuse what Random objects placed: " + refusal);
        var save = (Task<bool>)Invoke(window, "SaveFreshSceneAsync")!;
        Wait(() => save.IsCompleted, "save", 120);
        if (!save.Result) throw new InvalidOperationException("The level was not saved: " + Status(window));
        Console.WriteLine("NEW_LEVEL_INSOMNIAC_OBJECTS_OK");
    }

    /// <summary>Adds one of each big kind of the other levels, biggest first, as long as the level still takes it; a kind it has
    /// no room for is taken out again. Little memory is left for what Random objects brings.</summary>
    private static void FillWithOtherKinds(MainWindow window, string look)
    {
        var (browser, entries) = OpenBrowserReporting(window); browser.Close(); Pump(10);
        var lib = Library(window); var japanese = (UniversalJapaneseSource?)Invoke(window, "ResolveUniversalJapaneseSource"); var special = Invoke(window, "UniversalSpecials", japanese, lib);
        var capture = (Task<Spyro.Editor.Core.Exporting.INativeAuthoredCompilation>)Invoke(window, "CaptureFreshNativeAsync")!;
        Wait(() => capture.IsCompleted, "the level's build", 600); var level = capture.Result;
        int placed = 0, refused = 0, left = 0;
        foreach (var entry in entries.Where(e => e.Placeable && !UniversalSpecialCatalog.IsSpecial(e.Default) && e.Default.SourceLevelKey != look && e.Default.ModelBytes is > 1500 and < 40000 && e.Name != "Metal Chest").OrderByDescending(e => e.Default.ModelBytes))
        {
            if (left is > 0 and < 12000) break;
            var before = Mobys(window).ToHashSet();
            var add = (Task)Invoke(window, "AddUniversalMobyAsync", lib, entry, entry.Default, false, japanese)!;
            Wait(() => add.IsCompleted, "add " + entry.Name, 180); if (add.IsFaulted) throw add.Exception!;
            var added = Mobys(window).Where(m => !before.Contains(m)).ToList(); if (added.Count == 0) continue;
            var all = Invoke(window, "CurrentUniversalPlacements"); // (tried off the window's thread, as Random objects does: it waits for that thread)
            var trial = Task.Run(() => ((UniversalComposeResult?, string?))Invoke(window, "DryRunFresh", level, lib, all, special)!); Wait(() => trial.IsCompleted, "try " + entry.Name, 180);
            var (fits, error) = trial.Result;
            if (fits != null) { placed++; left = fits.Ram.FinalHeadroom; Console.WriteLine($"full: {entry.Name} in, {left} bytes left"); continue; }
            SetField(window, "_selectedMoby", added[0]); Invoke(window, "RemoveSelectedMoby");
            if (refused < 3) Console.WriteLine($"full: {entry.Name} ({entry.Default.ModelBytes} bytes) refused: {error}");
            if (++refused == 12) break;
        }
        Console.WriteLine($"full: {placed} other kinds placed; {left} bytes left");
    }
}
