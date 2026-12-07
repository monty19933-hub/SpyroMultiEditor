using System.Reflection;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Spyro.Editor.App.Views;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Rendering;
using Spyro.Editor.Core.Scene;
using Spyro.Editor.Core.Spyro2;

/// <summary>Spyro 2 as the objectives' host on its tab (no disc: a made-up Spyro 2 game): the dragons and eggs saved in a
/// project are listed by their names, counted for the level and the whole game, can be taken away; Add Object offers
/// them under Collectibles › Objectives and says which disc each needs.</summary>
internal static class Spyro2ObjectivesUiCases
{
    private sealed class MadeUpGame(string folder) : ISpyro2Source
    {
        public IReadOnlyList<Spyro2LevelRow> Levels { get; } =
        [
            new(0, "Summer Forest", "Summer Forest", "Homeworld"),
            new(1, "Glimmer", "Summer Forest", "Level"),
        ];

        public async Task<Spyro2LevelShown> LoadAsync(Spyro2LevelRow level, string pictureFolder, CancellationToken token)
        {
            Directory.CreateDirectory(pictureFolder);
            string picture = Path.Combine(pictureFolder, "ground.png");
            await TerrainTexturePngWriter.WriteRgbaAsync(picture, 8, 8, [.. Enumerable.Repeat(new Rgba32(40, 140, 50, 255), 64)]);
            var material = new AuthoredMaterial(-1, 0) { Image = picture };
            var surfaces = new List<AuthoredSurface>
            {
                new(Guid.NewGuid().ToString("N"), [new(0, 0, 512), new(1024, 0, 512), new(1024, 1024, 512), new(0, 1024, 512)], new ColorRgba(128, 128, 128), material),
            };
            var scene = SceneDocument.New(level.Name) with { Surfaces = surfaces };
            IReadOnlyList<Spyro2ObjectRow> objects = [new(0, 0x0A0, "Red gem", "gem", new Vector3f(200, 200, 520), 0, 1)];
            return new Spyro2LevelShown(scene, objects, new ColorRgba(90, 140, 230), $"{level.Name}: made up for the test.", new Vector3f(300, 600, 520), 32);
        }

        public bool IsGemHolder(int cls) => false;
        public Spyro2Disc? Disc => null;
        public IReadOnlyList<string> Check(Spyro2Edits edits) => [];
        public Task<string> BuildAsync(Spyro2Edits edits, string outputBin, CancellationToken token) => Task.FromResult(outputBin);
    }

    internal static void Run()
    {
        int checks = 0;
        void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); checks++; }
        string root = Directory.CreateTempSubdirectory("spyro2-objectives-ui-").FullName;
        string previous = Environment.CurrentDirectory;
        string? workspace = Environment.GetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE"), release = Environment.GetEnvironmentVariable("SPYRO_EDITOR_RELEASE");
        File.WriteAllText(Path.Combine(root, "spyro-level-catalog.json"), "{\"levels\":[]}");
        // The project holds, in Glimmer, a dragon and an egg (the objectives) and a talking dragon statue (not one).
        var saved = new Spyro2Edits();
        var glimmer = new Spyro2LevelEdits { Level = 1, LevelName = "Glimmer", FromSpyro1 = new() };
        Spyro2Objectives.Add(glimmer.FromSpyro1, Spyro2ObjectiveKind.Dragon, "stonehill", new Vector3f(300, 300, 520), 0);
        Spyro2Objectives.Add(glimmer.FromSpyro1, Spyro2ObjectiveKind.YotdEgg, "stonehill", new Vector3f(400, 300, 520), 0);
        glimmer.FromSpyro1.Add(0x0FA, "stonehill", new Vector3f(500, 300, 520), 0);
        saved.Levels.Add(glimmer);
        string editsFile = Path.Combine(root, "_local", "spyro2", "spyro2-edits.json");
        Directory.CreateDirectory(Path.GetDirectoryName(editsFile)!);
        saved.Write(editsFile);
        MainWindow? window = null;
        try
        {
            Environment.CurrentDirectory = root;
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE", root);
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_RELEASE", "1");
            window = new MainWindow();
            Invoke(window, "ApplyFreshScene", SceneDocument.New("Spyro One Level"));
            window.Show(); Pump();
            Find<Button>(window, "GameTabSpyro2").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
            var game = new MadeUpGame(Path.Combine(root, "made-up"));
            MainWindow.Spyro2SourceForTesting = () => game;
            MainWindow.Spyro2DiscPickerForTesting = () => Task.CompletedTask;
            var open = ((MenuFlyout)Find<Button>(window, "Spyro2Menu").Flyout!).Items.OfType<MenuItem>().Single(i => (i.Header as string) == "Open Game…");
            open.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)); Pump();
            Find<Button>(window, "Spyro2NavigatorLevel_1").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Wait(() => window.Spyro2LevelForTesting?.Index == 1 && window.Spyro2RowsForTesting.Count >= 4);

            // The level's rows: the dragon and the egg by their names, kept apart from the talking statue.
            var rows = window.Spyro2RowsForTesting.Where(r => r.Spyro1Id != null).ToList();
            Check(rows.Count == 3, "Glimmer lists its three objects from the other games.");
            var dragon = rows.Single(r => r.Name == Spyro2Objectives.DragonName);
            var egg = rows.Single(r => r.Name == Spyro2Objectives.EggName);
            var statue = rows.Single(r => r.Name.StartsWith("Dragon statue", StringComparison.Ordinal));
            Check(dragon.Kind == "orb" && egg.Kind == "orb", "The dragon and the egg are collectibles (shown with the orbs).");
            Check(statue.Kind == "character", "The talking statue is still a character, not counted.");
            Check(dragon.Class == Spyro2Objectives.DragonModelClass && egg.Class == Spyro2Objectives.EggId, "Their classes as the edits keep them.");
            Check(window.Spyro2ObjectiveTotals() == (1, 1, 1), "The whole game holds one dragon and one egg, in one level.");

            // Adding without Spyro the Dragon's disc: each objective says which disc it needs, nothing is added.
            var add = window.AddSpyro2ObjectiveAsync(Spyro2ObjectiveKind.Dragon); Wait(() => add.IsCompleted, 60);
            string status = Find<TextBlock>(window, "Spyro2Status").Text ?? "";
            Check(status == Spyro2Objectives.NoSpyro1, "A dragon needs Spyro the Dragon's disc: " + status);
            add = window.AddSpyro2ObjectiveAsync(Spyro2ObjectiveKind.YotdEgg); Wait(() => add.IsCompleted, 60);
            status = Find<TextBlock>(window, "Spyro2Status").Text ?? "";
            Check(status.Contains("Spyro the Dragon (USA) disc", StringComparison.Ordinal), "An egg comes in through Spyro the Dragon's objects: " + status);
            Check(window.Spyro2RowsForTesting.Count(r => r.Spyro1Id != null) == 3 && window.Spyro2ObjectiveTotals() == (1, 1, 1), "Nothing was added.");

            // Add Object's Collectibles › Objectives entries: the dragon and the egg, each refused with its reason.
            var choicesTask = (Task)Invoke(window, "Spyro2ObjectiveChoicesAsync", Spyro2Levels.All[1])!;
            Wait(() => choicesTask.IsCompleted, 60);
            var choices = ((System.Collections.IEnumerable)choicesTask.GetType().GetProperty("Result")!.GetValue(choicesTask)!).Cast<object>()
                .Select(c => ((string)c.GetType().GetField("Item2")!.GetValue(c)!, (string?)c.GetType().GetField("Item3")!.GetValue(c))).ToList();
            Check(choices.Select(c => c.Item1).SequenceEqual([Spyro2Objectives.DragonName, Spyro2Objectives.EggName]), "Collectibles › Objectives offers the dragon and the egg.");
            Check(choices[0].Item2 == Spyro2Objectives.NoSpyro1 && choices[1].Item2 is { } eggWhy && eggWhy.Contains("disc", StringComparison.Ordinal), "Without the discs each says what it needs.");
            Check(Spyro2Objectives.DragonNote.Contains("Guidebook", StringComparison.Ordinal) && Spyro2Objectives.EggNote.Contains("memory card", StringComparison.Ordinal), "Their notes say how they are counted and kept.");

            // Taking the dragon away leaves the egg; the saved project follows.
            window.RemoveSpyro2Object(window.Spyro2RowsForTesting.Single(r => r.Name == Spyro2Objectives.DragonName)); Pump();
            Check(window.Spyro2ObjectiveTotals() == (0, 1, 1), "Taking the dragon away leaves the egg.");
            var reread = Spyro2Edits.Read(editsFile);
            Check(Spyro2Objectives.In(reread.Find(1)) == (0, 1) && reread.Find(1)!.FromSpyro1!.Objects.Count == 2, "The saved project keeps the egg (flagged) and the statue.");
            Console.WriteLine($"SPYRO2_OBJECTIVES_UI_OK checks={checks}");
        }
        finally
        {
            MainWindow.Spyro2SourceForTesting = null;
            MainWindow.Spyro2DiscPickerForTesting = null;
            MainWindow.Spyro2AddObjectChoiceForTesting = null;
            window?.Close();
            Environment.CurrentDirectory = previous;
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE", workspace);
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_RELEASE", release);
            try { Directory.Delete(root, true); } catch (IOException) { }
        }
    }

    private static object? Invoke(object target, string name, params object[] args) => target.GetType().GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(target, args);
    private static T Find<T>(Control root, string name) where T : Control => root.GetLogicalDescendants().OfType<T>().Distinct().Single(c => c.Name == name);
    private static void Pump() { Dispatcher.UIThread.RunJobs(); }
    private static void Wait(Func<bool> predicate, int seconds = 20) { var until = DateTime.UtcNow.AddSeconds(seconds); while (!predicate()) { Pump(); if (DateTime.UtcNow > until) throw new TimeoutException(); Thread.Sleep(5); } Pump(); }
}
