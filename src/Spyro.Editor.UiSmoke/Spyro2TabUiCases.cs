using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Spyro.Editor.App.Views;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Rendering;
using Spyro.Editor.Core.Scene;

/// <summary>The Spyro 2 tab (no disc needed: a made-up Spyro 2 game stands in for the reader): the two game tabs, the
/// Spyro 2 panel's layout (Your game, the view, Selected, the five tabs), opening a level, objects as markers, the
/// Objects list and Selected box, search, the shortcuts keeping to the shown game, and switching back untouched.</summary>
internal static class Spyro2TabUiCases
{
    private sealed class MadeUpGame(string folder) : ISpyro2Source
    {
        public IReadOnlyList<Spyro2LevelRow> Levels { get; } =
        [
            new(0, "Summer Forest", "Summer Forest", "Homeworld"),
            new(1, "Glimmer", "Summer Forest", "Level"),
            new(2, "Autumn Plains", "Autumn Plains", "Homeworld"),
        ];
        public int Loads;

        public async Task<Spyro2LevelShown> LoadAsync(Spyro2LevelRow level, string pictureFolder, CancellationToken token)
        {
            Loads++;
            Directory.CreateDirectory(pictureFolder);
            string picture = Path.Combine(pictureFolder, "ground.png");
            var pixels = new Rgba32[64 * 64];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Rgba32(40, (byte)(120 + i % 64), 50, 255);
            await TerrainTexturePngWriter.WriteRgbaAsync(picture, 64, 64, pixels);
            var material = new AuthoredMaterial(-1, 0) { Image = picture };
            var surfaces = new List<AuthoredSurface>();
            for (int y = 0; y < 4; y++)
                for (int x = 0; x < 4; x++)
                {
                    float x0 = x * 256, y0 = y * 256, z = 512 + 16 * level.Index;
                    surfaces.Add(new AuthoredSurface(Guid.NewGuid().ToString("N"), [new(x0, y0, z), new(x0 + 256, y0, z), new(x0 + 256, y0 + 256, z), new(x0, y0 + 256, z)],
                        new ColorRgba(128, 128, 128), material));
                }
            var scene = SceneDocument.New(level.Name) with { Surfaces = surfaces };
            IReadOnlyList<Spyro2ObjectRow> objects =
            [
                new(0, 0x0A0, "Red gem", "gem", new Vector3f(200, 200, 520), 0),
                new(1, 0x0C1, "Orb", "orb", new Vector3f(500, 300, 520), 64),
                new(2, 0x1F2, $"Rhynoc of {level.Name}", "enemy", new Vector3f(800, 700, 520), 128),
            ];
            return new Spyro2LevelShown(scene, objects, new ColorRgba(90, 140, 230), $"{level.Name}: made up for the test.");
        }
    }

    internal static void Run(string? shots, string? spyro2Disc = null)
    {
        int checks = 0;
        void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); checks++; }
        string root = Directory.CreateTempSubdirectory("spyro2-tab-ui-").FullName;
        string previous = Environment.CurrentDirectory;
        string? workspace = Environment.GetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE"), release = Environment.GetEnvironmentVariable("SPYRO_EDITOR_RELEASE");
        File.WriteAllText(Path.Combine(root, "spyro-level-catalog.json"), "{\"levels\":[]}");
        MainWindow? window = null;
        try
        {
            Environment.CurrentDirectory = root;
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE", root);
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_RELEASE", "1");
            MainWindow.Spyro2SourceForTesting = null;
            window = new MainWindow();
            Invoke(window, "ApplyFreshScene", SceneDocument.New("Spyro One Level"));
            window.Show(); Pump();

            // Two tabs; Spyro the Dragon shown; Spyro 2's panel not built until it is asked for.
            var tab1 = Find<Button>(window, "GameTabSpyro1"); var tab2 = Find<Button>(window, "GameTabSpyro2");
            Check(tab1.Content as string == "Spyro the Dragon" && tab2.Content as string == "Spyro 2: Ripto's Rage!", "The two game tabs are named after the games.");
            Check(window.EditorGameForTesting == EditorGame.Spyro1 && Get<Control>(window, "_spyro1Root").IsVisible, "The editor opens on Spyro the Dragon.");
            Check(Get<Control?>(window, "_spyro2Root") == null, "Spyro 2's panel is built only when its tab is first opened.");

            // Spyro 2 without a disc: the panel, laid out as Spyro the Dragon's, asks for the disc.
            tab2.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
            Check(window.EditorGameForTesting == EditorGame.Spyro2 && !Get<Control>(window, "_spyro1Root").IsVisible && Get<Control>(window, "_spyro2Root").IsVisible,
                "The Spyro 2 tab shows Spyro 2's panel and hides Spyro the Dragon's.");
            foreach (string name in new[] { "Spyro2Navigator", "Spyro2Viewport", "Spyro2SelectedBox", "Spyro2WorkspaceTabs", "Spyro2SearchBox", "Spyro2CreateMenu", "Spyro2SaveButton", "Spyro2CreateBinButton", "Spyro2Menu" })
                Check(window.GetLogicalDescendants().OfType<Control>().Any(c => c.Name == name), $"Spyro 2's panel has {name}, as Spyro the Dragon's has its own.");
            var tabs = Find<TabControl>(window, "Spyro2WorkspaceTabs");
            Check(string.Join(",", tabs.Items.OfType<TabItem>().Select(t => (t.Header as TextBlock)?.Text)) == "Ground,Objects,Look,Links,Game", "Spyro 2 has the same five tabs: Ground, Objects, Look, Links, Game.");
            Check(!Find<Button>(window, "Spyro2SaveButton").IsEnabled && !Find<Button>(window, "Spyro2CreateBinButton").IsEnabled, "Save and Create BIN wait for Spyro 2 editing.");
            Check(window.GetLogicalDescendants().OfType<Button>().Any(b => b.Name == "Spyro2OpenDiscButton"), "Without a disc, Your game offers Open Spyro 2 Disc….");
            Check(Find<TextBlock>(window, "Spyro2Status").Text!.Contains("disc", StringComparison.OrdinalIgnoreCase), "The status line asks for the Spyro 2 disc.");

            // ⌘S with Spyro 2 shown never saves Spyro the Dragon's hidden level; ⌘K finds in Spyro 2.
            string sceneFile = Path.Combine(root, SceneDocument.FileName);
            var save = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.S, KeyModifiers = KeyModifiers.Meta };
            window.RaiseEvent(save); Pump();
            Check(save.Handled && !File.Exists(sceneFile) && Find<TextBlock>(window, "Spyro2Status").Text!.Contains("nothing to save"), "⌘S on the Spyro 2 tab saves nothing of Spyro the Dragon's.");
            var findKey = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.K, KeyModifiers = KeyModifiers.Meta };
            window.RaiseEvent(findKey); Pump();
            Check(findKey.Handled && Find<TextBox>(window, "Spyro2SearchBox").IsFocused, "⌘K on the Spyro 2 tab goes to Spyro 2's search.");

            // A Spyro 2 game: its homeworlds and levels in Your game.
            string pictures = Path.Combine(root, "made-up-pictures");
            var game = new MadeUpGame(pictures);
            MainWindow.Spyro2SourceForTesting = () => game;
            MainWindow.Spyro2DiscPickerForTesting = () => Task.CompletedTask;
            var menu = Find<Button>(window, "Spyro2Menu");
            var open = ((MenuFlyout)menu.Flyout!).Items.OfType<MenuItem>().Single(i => (i.Header as string) == "Open Spyro 2 Disc…");
            open.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)); Pump();
            Check(Enumerable.Range(0, 3).All(i => window.GetLogicalDescendants().OfType<Button>().Any(b => b.Name == "Spyro2NavigatorLevel_" + i)), "Your game lists every Spyro 2 level.");
            var headings = Find<StackPanel>(window, "Spyro2NavigatorRows").Children.OfType<TextBlock>().Select(t => t.Text).ToList();
            Check(headings.SequenceEqual(["Summer Forest", "Autumn Plains"]), "Levels are grouped under their homeworlds: " + string.Join(", ", headings));

            // Opening a level: its ground in the view with its pictures, its objects as markers, the tabs filled in.
            Find<Button>(window, "Spyro2NavigatorLevel_1").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Wait(() => window.Spyro2LevelForTesting?.Index == 1);
            var view = Find<EditorViewport>(window, "Spyro2Viewport");
            Check(view.Geometry != null && view.Geometry.Polygons.Count == 16, "The level's ground is in the view.");
            Check(view.Mobys.Count == 3 && view.Mobys.Select(m => m.Label).SequenceEqual(["Red gem", "Orb", "Rhynoc of Glimmer"]), "Its objects are markers labelled with their names.");
            Check(Get<Dictionary<string, Avalonia.Media.Imaging.Bitmap>>(view, "_authoredTerrainTextureImages").Count == 16, "Every face shows its picture.");
            Check(Find<TextBlock>(window, "Spyro2LevelTitle").Text == "Glimmer", "The bar names the open level.");
            Check(Find<Button>(window, "Spyro2NavigatorLevel_1").Background is Avalonia.Media.ISolidColorBrush { Color.A: > 0 } && Find<Button>(window, "Spyro2NavigatorLevel_0").Background is Avalonia.Media.ISolidColorBrush { Color.A: 0 },
                "The open level stands out in Your game.");
            tabs.SelectedIndex = 1; Pump();
            var list = Find<ListBox>(window, "Spyro2ObjectList");
            Check(list.ItemCount == 3, "The Objects tab lists the level's objects.");
            Check(list.Items.OfType<string>().SequenceEqual(["Red gem  (gem)", "Orb  (orb)", "Rhynoc of Glimmer  (enemy)"]), "The Objects list is sorted by kind: gems, orbs, … enemies.");
            list.SelectedIndex = 1; Pump();
            Check(Find<TextBlock>(window, "Spyro2SelectedName").Text == "Orb", "Choosing an object in the list shows it in the Selected box.");
            Check(Find<StackPanel>(window, "Spyro2SelectedLines").Children.OfType<TextBlock>().Any(t => t.Text!.Contains("class 0x0C1")), "Selected names the object's class.");
            Check(Find<StackPanel>(window, "Spyro2LinksPanel").Children.Count >= 2 && Find<StackPanel>(window, "Spyro2GamePanel").Children.OfType<TextBlock>().Any(t => t.Text!.Contains("3 levels in 2 homeworlds")),
                "Links and Game describe the level and the game.");
            if (shots != null) { Directory.CreateDirectory(shots); Snapshot(window, Path.Combine(shots, "spyro2-tab-level.png")); }

            // Search: a level's name opens it; an object's name finds it.
            var search = Find<TextBox>(window, "Spyro2SearchBox");
            search.Text = "autumn";
            search.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });
            Wait(() => window.Spyro2LevelForTesting?.Index == 2);
            Check(view.Mobys.Any(m => m.Label == "Rhynoc of Autumn Plains"), "Searching a level's name opens it.");
            search.Text = "orb";
            search.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter }); Pump();
            Check(Find<TextBlock>(window, "Spyro2SelectedName").Text == "Orb" && window.Spyro2LevelForTesting?.Index == 2, "Searching an object's name finds it in the open level.");

            // Back to Spyro the Dragon: its level untouched, its shortcuts its own again.
            tab1.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
            Check(window.EditorGameForTesting == EditorGame.Spyro1 && Get<Control>(window, "_spyro1Root").IsVisible && !Get<Control>(window, "_spyro2Root").IsVisible,
                "Spyro the Dragon's tab brings its panel back.");
            Check(window.FreshSceneForTesting?.Name == "Spyro One Level", "Spyro the Dragon's open level is as it was.");
            var findAgain = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.K, KeyModifiers = KeyModifiers.Meta };
            window.RaiseEvent(findAgain); Pump();
            Check(findAgain.Handled && Get<TextBox>(window, "_commandSearchBox").IsFocused, "⌘K on Spyro the Dragon's tab goes to its own search.");
            tab2.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
            Check(window.Spyro2LevelForTesting?.Index == 2 && view.Mobys.Count == 3 && game.Loads == 2, "Spyro 2's open level is kept while the other game is shown (not loaded again).");

            // With the user's Spyro 2 disc (lab only, not in the gate): Open Spyro 2 Disc… remembers it and Your game
            // lists the game's 29 levels under its three homeworlds.
            if (spyro2Disc != null)
            {
                MainWindow.Spyro2SourceForTesting = null;
                MainWindow.Spyro2DiscPickerForTesting = () => { Spyro.Editor.Core.Spyro2.Spyro2DiscLocator.Configure(new Spyro.Editor.Core.Workspace.EditorWorkspace(root), spyro2Disc); return Task.CompletedTask; };
                open.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)); Pump();
                var rows = Find<StackPanel>(window, "Spyro2NavigatorRows");
                var worlds = rows.Children.OfType<TextBlock>().Select(t => t.Text).ToList();
                int levels = rows.Children.OfType<Button>().Count(b => b.Name?.StartsWith("Spyro2NavigatorLevel_") == true);
                Check(window.Spyro2LevelForTesting == null && view.Geometry == null && view.Mobys.Count == 0 && Find<TextBlock>(window, "Spyro2LevelTitle").Text == "",
                    "Another disc leaves nothing of the last one in the view.");
                Check(worlds.SequenceEqual(["Summer Forest", "Autumn Plains", "Winter Tundra"]) && levels == 29, $"Your disc's 29 levels under its three homeworlds ({levels}: {string.Join(", ", worlds)}).");
                Console.WriteLine("disc levels: " + string.Join(", ", rows.Children.OfType<Button>().Select(b => b.Name![21..])));
                if (shots != null) Snapshot(window, Path.Combine(shots, "spyro2-tab-your-disc.png"));
                // A level of the disc: its ground with pictures, its objects named, the Objects tab counting them.
                foreach (int index in new[] { 1, 0, 11 })
                {
                    Find<Button>(window, "Spyro2NavigatorLevel_" + index).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Wait(() => window.Spyro2LevelForTesting?.Index == index, 120);
                    var shown = window.Spyro2ShownForTesting!;
                    int pictured = Get<Dictionary<string, Avalonia.Media.Imaging.Bitmap>>(view, "_authoredTerrainTextureImages").Count;
                    Console.WriteLine($"{window.Spyro2LevelForTesting!.Name}: {view.Geometry!.Polygons.Count} faces, {pictured} pictured, {view.Mobys.Count} objects; " +
                        string.Join(", ", shown.Objects.GroupBy(o => o.Kind).OrderByDescending(g => g.Count()).Select(g => $"{g.Count()} {g.Key}")));
                    Check(view.Geometry.Polygons.Count > 1000 && pictured > view.Geometry.Polygons.Count / 2 && view.Mobys.Count == shown.Objects.Count && shown.Objects.Count > 5,
                        $"{window.Spyro2LevelForTesting!.Name} shows its ground with pictures and its objects.");
                    if (shots != null) { tabs.SelectedIndex = 1; Pump(); Snapshot(window, Path.Combine(shots, $"spyro2-level-{index:00}.png")); }
                }
            }

            window.Close(); Pump();
            Console.WriteLine($"SPYRO2_TAB_UI_OK checks={checks}");
        }
        finally
        {
            MainWindow.Spyro2SourceForTesting = null;
            MainWindow.Spyro2DiscPickerForTesting = null;
            Environment.CurrentDirectory = previous;
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE", workspace);
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_RELEASE", release);
            try { Directory.Delete(root, true); } catch (IOException) { }
        }
    }

    private static void Snapshot(Window window, string path) { window.InvalidateVisual(); Pump(); using var image = window.CaptureRenderedFrame(); image?.Save(path); }
    private static T Get<T>(object target, string name) => (T)target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(target)!;
    private static object? Invoke(object target, string name, params object[] args) => target.GetType().GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(target, args);
    private static T Find<T>(Control root, string name) where T : Control => root.GetLogicalDescendants().OfType<T>().Distinct().Single(c => c.Name == name);
    private static void Pump() { Dispatcher.UIThread.RunJobs(); }
    private static void Wait(Func<bool> predicate, int seconds = 20) { var until = DateTime.UtcNow.AddSeconds(seconds); while (!predicate()) { Pump(); if (DateTime.UtcNow > until) throw new TimeoutException(); Thread.Sleep(5); } Pump(); }
}
