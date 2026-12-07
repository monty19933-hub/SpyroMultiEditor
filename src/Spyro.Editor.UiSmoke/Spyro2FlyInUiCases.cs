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

/// <summary>The Spyro 2 tab's fly-in switch (no disc: a made-up Spyro 2 game): off unless chosen, saved in the project,
/// refused for a homeworld; the Random Level and Random Game windows' answers give it to the levels they make.</summary>
internal static class Spyro2FlyInUiCases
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
        string root = Directory.CreateTempSubdirectory("spyro2-flyin-ui-").FullName;
        string previous = Environment.CurrentDirectory;
        string? workspace = Environment.GetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE"), release = Environment.GetEnvironmentVariable("SPYRO_EDITOR_RELEASE");
        File.WriteAllText(Path.Combine(root, "spyro-level-catalog.json"), "{\"levels\":[]}");
        string editsFile = Path.Combine(root, "_local", "spyro2", "spyro2-edits.json");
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
            Wait(() => window.Spyro2LevelForTesting?.Index == 1);

            // Glimmer: the switch on the Look card, off unless chosen.
            var box = Find<CheckBox>(window, "Spyro2FlyIn");
            Check(box.IsEnabled && box.IsChecked == false, "Glimmer's fly-in switch is there and off.");
            Check((box.Content as string) == "Fly-in when Spyro enters (like Spyro the Dragon)", "Its words: " + box.Content);
            Check((ToolTip.GetTip(box) as string ?? "").Contains("Spyro 2's lettering", StringComparison.Ordinal), "Its tip says what it shows.");
            box.IsChecked = true; Pump();
            Wait(() => File.Exists(editsFile) && Spyro2LookEditing.HasFlyIn(Spyro2Edits.Read(editsFile), Spyro2Levels.All[1]), 10);
            Check(Spyro2LookEditing.HasFlyIn(Spyro2Edits.Read(editsFile), Spyro2Levels.All[1]), "Turned on: saved in the project.");
            Check((Find<TextBlock>(window, "Spyro2Status").Text ?? "").Contains("fly-in", StringComparison.Ordinal), "The status says so.");
            box = Find<CheckBox>(window, "Spyro2FlyIn"); box.IsChecked = false; Pump();
            Wait(() => !Spyro2LookEditing.HasFlyIn(Spyro2Edits.Read(editsFile), Spyro2Levels.All[1]), 10);
            Check(!Spyro2LookEditing.HasFlyIn(Spyro2Edits.Read(editsFile), Spyro2Levels.All[1]), "Turned off: gone from the project.");

            // Summer Forest (a homeworld): greyed out, and says why.
            Find<Button>(window, "Spyro2NavigatorLevel_0").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Wait(() => window.Spyro2LevelForTesting?.Index == 0);
            var home = Find<CheckBox>(window, "Spyro2FlyIn");
            Check(!home.IsEnabled && home.IsChecked == false, "A homeworld's switch is greyed out.");
            Check((Find<TextBlock>(window, "Spyro2FlyInNote").Text ?? "").Contains("homeworld", StringComparison.Ordinal), "Its note says it is a homeworld.");

            // The windows' answers: every level made that can have one gets it (homeworlds, speedways and bosses don't).
            // (Each level measured as Create BIN measures it with the fly-in; a made-up game has no disc to refuse it.)
            var giving = (Task<(int Given, List<string> Without)>)Invoke(window, "GiveSpyro2FlyInAsync", new[] { 0, 1, 2, 7, 8, 10 })!;
            Wait(() => giving.IsCompleted);
            int given = giving.Result.Given;
            Check(given == 3, $"Random Game: Glimmer, Idol Springs and Skelos Badlands get it, not Summer Forest, Ocean Speedway or Crush ({given}).");
            Check(new RandomLevelChoiceProbe().FlyInCarried(), "Random Level Here's answer carries the fly-in to the new ground's choice.");
            Console.WriteLine($"SPYRO2_FLYIN_UI_OK checks={checks}");
        }
        finally
        {
            MainWindow.Spyro2SourceForTesting = null;
            MainWindow.Spyro2DiscPickerForTesting = null;
            window?.Close();
            Environment.CurrentDirectory = previous;
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE", workspace);
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_RELEASE", release);
            try { Directory.Delete(root, true); } catch (IOException) { }
        }
    }

    /// <summary>The window records carry the choice (RandomLevelChoice.FlyIn into Spyro2GroundChoice.FlyIn, Random Game's request).</summary>
    private sealed class RandomLevelChoiceProbe
    {
        public bool FlyInCarried()
        {
            var types = typeof(MainWindow).GetNestedTypes(BindingFlags.NonPublic | BindingFlags.Public);
            bool Has(string type) => types.Single(t => t.Name == type).GetProperty("FlyIn") is { PropertyType: var p } && p == typeof(bool);
            return Has("RandomLevelChoice") && Has("Spyro2GroundChoice") && Has("Spyro2RandomGameRequest");
        }
    }

    private static object? Invoke(object target, string name, params object[] args) => target.GetType().GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(target, args);
    private static T Find<T>(Control root, string name) where T : Control => root.GetLogicalDescendants().OfType<T>().Distinct().Single(c => c.Name == name);
    private static void Pump() { Dispatcher.UIThread.RunJobs(); }
    private static void Wait(Func<bool> predicate, int seconds = 20) { var until = DateTime.UtcNow.AddSeconds(seconds); while (!predicate()) { Pump(); if (DateTime.UtcNow > until) throw new TimeoutException(); Thread.Sleep(5); } Pump(); }
}
