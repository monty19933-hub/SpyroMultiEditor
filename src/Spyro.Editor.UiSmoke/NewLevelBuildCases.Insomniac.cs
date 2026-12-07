using Spyro.Editor.App.Views;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;

/// <summary><c>insomniac-objects</c> (proof, not in the gate): File › Random Level… (the RANDOM_ variables as for
/// <c>random-level</c>), then Objects › Random objects once as the card fills it (RANDOM_TREASURE, default 300; seed
/// RANDOM_OBJECTS_SEED, default 101), saved, for the emulator pictures of how Random objects lays a level out.</summary>
internal static partial class NewLevelBuildCases
{
    private static void InsomniacObjectsStep(MainWindow window, string outDir)
    {
        RandomLevelStep(window, outDir);
        int treasure = int.Parse(Environment.GetEnvironmentVariable("RANDOM_TREASURE") ?? "300");
        long seed = long.Parse(Environment.GetEnvironmentVariable("RANDOM_OBJECTS_SEED") ?? "101");
        var made = window.LastRandomLevelForTesting!;
        var choice = new MainWindow.RandomObjectsChoice(made.Report.ObjectsLevel, "", 0, MainWindow.RandomObjectsEnemies(LevelDifficulty.Medium, treasure), treasure, 0, Seed: seed);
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
}
