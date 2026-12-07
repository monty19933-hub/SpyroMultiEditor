using Spyro.Editor.App.Views;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;

/// <summary><c>crossgame</c>: both games in Spyro the Dragon. The level RANDOM_HOME (default stonehill) is opened, File ›
/// Random Level… makes a level in its place in a look of Spyro 2 (RANDOM_LOOK, default spyro2:glimmer; RANDOM_LOOK_GAMES for
/// the seed's choice among both games' looks or a mix), then Objects › Random objects fills it from both games with Spyro
/// 2's orbs and Year of the Dragon's eggs (RANDOM_TREASURE, RANDOM_ORBS, RANDOM_YOTD_EGGS). The level must carry the look's
/// pictures and sky, Random objects must place Spyro 2's kinds among Spyro the Dragon's with the treasure exact and the
/// orbs and eggs asked for, and Create BIN's dry run must take it. Writes crossgame.json (the level's objects) for the
/// emulator; run <c>export</c> next (NEW_LEVEL_EXPORT_FROM=the same level).</summary>
internal static partial class NewLevelBuildCases
{
    private static void CrossGameStep(MainWindow window, string outDir)
    {
        string home = Environment.GetEnvironmentVariable("RANDOM_HOME") is { Length: > 0 } h ? h : "stonehill";
        Load(window, home);
        var options = new RandomLevelOptions
        {
            Seed = long.Parse(Environment.GetEnvironmentVariable("RANDOM_SEED") ?? "4242"),
            Style = Environment.GetEnvironmentVariable("RANDOM_STYLE") is { Length: > 0 } s ? Enum.Parse<LevelStyle>(s) : LevelStyle.Valley,
            Size = Enum.TryParse<LevelSize>(Environment.GetEnvironmentVariable("RANDOM_SIZE"), out var size) ? size : LevelSize.Small,
            Theme = Environment.GetEnvironmentVariable("RANDOM_LOOK") is { Length: > 0 } look ? (look == "-" ? null : look) : "spyro2:glimmer",
            Looks = Enum.TryParse<LookGames>(Environment.GetEnvironmentVariable("RANDOM_LOOK_GAMES"), out var games) ? games : null,
            Difficulty = LevelDifficulty.Easy,
        };
        window.RandomLevelChoiceForTesting = () => new(options, MainWindow.RandomLevelPlace.OpenLevel);
        var task = (Task)Invoke(window, "RandomLevelAsync")!;
        Wait(() => task.IsCompleted, "File > Random Level", 1800);
        task.GetAwaiter().GetResult();
        window.RandomLevelChoiceForTesting = null;
        var made = window.LastRandomLevelForTesting ?? throw new InvalidOperationException("No random level was made: " + Status(window));
        Console.WriteLine("status: " + Status(window));
        Console.WriteLine("summary: " + made.Report.Summary);
        foreach (string note in made.Report.Notes) Console.WriteLine("note: " + note);
        var saved = window.FreshSceneForTesting ?? throw new InvalidOperationException("The random level was not opened.");
        int carried = saved.Surfaces.Select(f => f.Material).OfType<AuthoredMaterial>().Where(m => m.Image != null).Distinct().Count();
        Console.WriteLine($"look {made.Report.Theme} ({made.Report.LookGame}), {made.Report.LookPictures} of its own textures, {made.Report.LookStandIns} stood in; {carried} pictures carried; sky {(saved.CustomSky?.Length ?? 0):N0} bytes; objects level {made.Report.ObjectsLevel}");
        if (made.Report.LookGame == SceneryGame.Spyro2 && (made.Report.LookPictures == 0 || carried == 0)) throw new InvalidOperationException("The Spyro 2 look's textures did not come with it.");
        if (made.Report.Spyro2Level != null && !RandomLevelLooks.IsMixKey(made.Report.Theme) && saved.CustomSky == null) throw new InvalidOperationException("The Spyro 2 look's sky did not come with it.");
        Snapshot(window, Path.Combine(outDir, "crossgame-level.png"));

        int treasure = int.Parse(Environment.GetEnvironmentVariable("RANDOM_TREASURE") ?? "200");
        int orbs = int.Parse(Environment.GetEnvironmentVariable("RANDOM_ORBS") ?? "2"), yotd = int.Parse(Environment.GetEnvironmentVariable("RANDOM_YOTD_EGGS") ?? "2");
        var choice = new MainWindow.RandomObjectsChoice(made.Report.ObjectsLevel, "", 0, MainWindow.RandomObjectsEnemies(LevelDifficulty.Easy, treasure), treasure, 0,
            Seed: 7, Difficulty: LevelDifficulty.Easy, BothGames: true, Orbs: orbs, YotdEggs: yotd);
        var fill = (Task)Invoke(window, "RandomizeObjectsAsync", choice)!;
        Wait(() => fill.IsCompleted, "Random objects", 1800);
        fill.GetAwaiter().GetResult();
        Console.WriteLine("objects: " + Status(window));
        var placed = window.LastRandomObjects;
        var spyro2 = window.LastRandomObjectsFromSpyro2;
        Console.WriteLine("    " + string.Join(", ", placed.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => $"{p.Value} {p.Key}")));
        Console.WriteLine("    from Spyro 2: " + string.Join(", ", spyro2.Select(p => $"{p.Value} {p.Key}")));
        if (window.LastRandomObjectsRefusal is { } refusal) throw new InvalidOperationException("Create BIN would refuse what Random objects placed: " + refusal);
        var live = Get<List<Spyro.Editor.Core.Scene.Moby>>(window, "_currentMobys").Where(m => !m.IsRemoved).ToList();
        int total = live.Sum(m => m.TreasureValue);
        if (total != treasure) throw new InvalidOperationException($"The level's treasure is {total}, not {treasure}.");
        if (spyro2.Count == 0) throw new InvalidOperationException("Random objects placed nothing of Spyro 2's.");
        if (placed.GetValueOrDefault("Spyro 2 orb") != orbs || placed.GetValueOrDefault("Year of the Dragon egg") != yotd)
            throw new InvalidOperationException($"{placed.GetValueOrDefault("Spyro 2 orb")} orbs and {placed.GetValueOrDefault("Year of the Dragon egg")} Year of the Dragon eggs were placed, not {orbs} and {yotd}.");
        var save = (Task<bool>)Invoke(window, "SaveFreshSceneAsync")!;
        Wait(() => save.IsCompleted, "Save Level", 120);
        if (!save.GetAwaiter().GetResult()) throw new InvalidOperationException("The level did not save: " + Status(window));
        Snapshot(window, Path.Combine(outDir, "crossgame-objects.png"));
        File.WriteAllText(Path.Combine(outDir, "crossgame.json"), System.Text.Json.JsonSerializer.Serialize(new
        {
            level = home, name = saved.Name, look = made.Report.Theme, summary = made.Report.Summary, treasure, orbs, yotdEggs = yotd,
            spawn = new[] { saved.Spawn.X, saved.Spawn.Y, saved.Spawn.Z },
            objects = live.Where(m => m.IsAdded).Select(m => new
            {
                label = m.DisplayLabel, cls = m.SourceByte36 | m.SourceByte37 << 8, at = new[] { m.Position.X, m.Position.Y, m.Position.Z }, value = m.TreasureValue,
                source = m.CrossLevelSourceLevelKey, row = m.CrossLevelSourceTrueIndex,
            }).ToArray(),
        }, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine("NEW_LEVEL_CROSSGAME_OK");
    }
}
