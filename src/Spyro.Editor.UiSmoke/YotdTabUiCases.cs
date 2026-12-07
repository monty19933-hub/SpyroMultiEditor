using System.Diagnostics;
using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Spyro.Editor.App.Views;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Scene;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>The Year of the Dragon tab. <see cref="Run"/> (the gate; no disc: a made-up game stands in for the reader):
/// three game tabs, the panel laid out as Spyro 2's (Your game, the view, Selected, five tabs) with Save, Add Object…, Undo
/// and Create BIN waiting for a disc, homeworlds with their levels and sub-areas, opening a level and a sub-area, markers, the Objects list and
/// Selected box, Delete and ⌘Z, a cached object picture in the view/list/Selected box and a symbol for a kind with no model, the Links
/// tab's areas, search, the shortcuts keeping to the shown game, a level that can't be read said in a window (the open
/// one stays), and the other two tabs untouched. <see cref="RunLab"/> (needs the disc, never in the gate): one level of
/// each homeworld, a sub-area and a character level opened from the user's disc, counted, pictured and timed.</summary>
internal static class YotdTabUiCases
{
    internal sealed class MadeUpGame : IYotdSource
    {
        public IReadOnlyList<YotdAreaRow> Areas { get; } =
        [
            new(0, 0, "Sunrise Spring Home", "Sunrise Spring", "homeworld"),
            new(1, 0, "Sunny Villa", "Sunrise Spring", "level"),
            new(1, 1, "Sub-area 1", "Sunrise Spring", "level") { LevelName = "Sunny Villa" },
            new(1, 2, "Sub-area 2", "Sunrise Spring", "level") { LevelName = "Sunny Villa" },
            new(6, 0, "Sheila's Alp", "Sunrise Spring", "Sheila's level", "Sheila"),
            new(9, 0, "Midday Garden Home", "Midday Garden", "homeworld"),
        ];
        public int Loads;

        public async Task<YotdAreaShown> LoadAsync(YotdAreaRow area, string pictureFolder, CancellationToken token)
        {
            Loads++;
            if (area.Level == 6) throw new InvalidDataException("This Spyro: Year of the Dragon disc's Sheila's Alp differs from the USA Rev 1 release.");
            Directory.CreateDirectory(pictureFolder);
            string picture = Path.Combine(pictureFolder, "ground.png");
            var pixels = new Rgba32[64 * 64];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Rgba32(200, 120, (byte)(40 + i % 64), 255);
            await TerrainTexturePngWriter.WriteRgbaAsync(picture, 64, 64, pixels);
            var material = new AuthoredMaterial(-1, 0) { Image = picture };
            int side = area.Area == 0 ? 4 : 2;
            var surfaces = new List<AuthoredSurface>();
            for (int y = 0; y < side; y++)
                for (int x = 0; x < side; x++)
                {
                    float x0 = x * 256, y0 = y * 256, z = 512 + 16 * area.Level;
                    surfaces.Add(new AuthoredSurface(Guid.NewGuid().ToString("N"), [new(x0, y0, z), new(x0 + 256, y0, z), new(x0 + 256, y0 + 256, z), new(x0, y0 + 256, z)],
                        new ColorRgba(128, 128, 128), material));
                }
            var scene = SceneDocument.New("MADE UP") with { Surfaces = surfaces, ViewOnlyGame = YearOfTheDragonScene.GameName };
            IReadOnlyList<YotdObjectRow> objects = area.Area == 0
                ? [
                    new(0, 0x001, "Gem (5)", "gem", new Vector3f(200, 200, 520), 0, 5),
                    new(1, 0x3F3, "Object 0x3F3", "controller", new Vector3f(500, 300, 520), 64, Named: false),
                    new(2, 0x0FD, $"Rhynoc of {area.Name}", "enemy", new Vector3f(800, 700, 520), 128),
                    new(3, 0x084, "Dragon egg", "egg", new Vector3f(600, 600, 520), 0),
                ]
                : [new(0, 0x0C9, "Gem vase (10)", "container", new Vector3f(100, 100, 520), 0, 10)];
            return new YotdAreaShown(scene, objects, new ColorRgba(200, 120, 60), $"{area.FullName}: made up for the test.", new Vector3f(300, 300, 540), 32);
        }

        public Spyro.Editor.Core.Music.YearOfTheDragonDisc? Disc => null;
    }

    internal static void Run(string? shots)
    {
        int checks = 0;
        bool trace = Environment.GetEnvironmentVariable("YOTD_TAB_UI_TRACE") == "1";
        void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); checks++; if (trace) Console.WriteLine($"  {checks}: {message}"); }
        string root = Directory.CreateTempSubdirectory("yotd-tab-ui-").FullName;
        string previous = Environment.CurrentDirectory;
        string? workspace = Environment.GetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE"), release = Environment.GetEnvironmentVariable("SPYRO_EDITOR_RELEASE");
        File.WriteAllText(Path.Combine(root, "spyro-level-catalog.json"), "{\"levels\":[]}");
        MainWindow? window = null;
        try
        {
            Environment.CurrentDirectory = root;
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE", root);
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_RELEASE", "1");
            MainWindow.YotdSourceForTesting = null;
            MainWindow.YotdNoticesForTesting.Clear();
            window = new MainWindow();
            Invoke(window, "ApplyFreshScene", SceneDocument.New("Spyro One Level"));
            window.Show(); Pump();

            // Three tabs; the Year of the Dragon panel is built only when first shown.
            var tab1 = Find<Button>(window, "GameTabSpyro1"); var tab2 = Find<Button>(window, "GameTabSpyro2"); var tab3 = Find<Button>(window, "GameTabYotd");
            Check(tab1.Content as string == "Spyro the Dragon" && tab2.Content as string == "Spyro 2: Ripto's Rage!" && tab3.Content as string == "Spyro: Year of the Dragon",
                "The three game tabs are named after the games.");
            Check(window.EditorGameForTesting == EditorGame.Spyro1 && Get<Control?>(window, "_yotdRoot") == null && Get<Control?>(window, "_spyro2Root") == null,
                "The editor opens on Spyro the Dragon; the other games' panels are built when first shown.");

            // Year of the Dragon without a disc: the panel asks for it; nothing saves or builds here.
            tab3.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
            Check(window.EditorGameForTesting == EditorGame.YearOfTheDragon && !Get<Control>(window, "_spyro1Root").IsVisible && Get<Control>(window, "_yotdRoot").IsVisible && Get<Control?>(window, "_spyro2Root") == null,
                "The Year of the Dragon tab shows its own panel and hides Spyro the Dragon's.");
            // The shared shell's parts (MainWindow.GameShell.cs): the same as Spyro the Dragon's, under this game's names.
            foreach (string name in new[] { "YotdNavigator", "YotdViewport", "YotdSelectedBox", "YotdWorkspaceTabs", "YotdSearchBox", "YotdMenu", "YotdViewMap", "YotdViewFly", "YotdFitAll",
                "YotdCheckBadge", "YotdSelectedBoxFold", "YotdCreateMenu", "YotdSaveButton", "YotdCreateBinButton" })
                Check(window.GetLogicalDescendants().OfType<Control>().Any(c => c.Name == name), $"The panel has {name}, as Spyro 2's has its own.");
            Check(new[] { "YotdSaveButton", "YotdCreateBinButton", "YotdAddObjectButton", "YotdUndoButton" }.All(n => !Find<Button>(window, n).IsEnabled), "Save, Add Object…, Undo and Create BIN wait for a disc.");
            var tabs = Find<TabControl>(window, "YotdWorkspaceTabs");
            Check(string.Join(",", tabs.Items.OfType<TabItem>().Select(t => (t.Header as TextBlock)?.Text)) == "Ground,Objects,Look,Links,Game", "The same five tabs: Ground, Objects, Look, Links, Game.");
            Check(window.GetLogicalDescendants().OfType<Button>().Any(b => b.Name == "YotdOpenDiscButton") && Find<TextBlock>(window, "YotdStatus").Text!.Contains("disc", StringComparison.OrdinalIgnoreCase),
                "Without a disc, Your game offers Open Year of the Dragon Disc… and the status line asks for it.");
            var view = Find<EditorViewport>(window, "YotdViewport");
            Check(view.BatchAuthoredTerrain && view.PlainLabels && view.ObjectHint!.Contains("drag to move", StringComparison.OrdinalIgnoreCase), "The view draws the ground in batches, with plain labels and an editing hint.");

            // ⌘S never saves Spyro the Dragon's hidden level from here; ⌘K goes to this game's search.
            string sceneFile = Path.Combine(root, SceneDocument.FileName);
            var save = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.S, KeyModifiers = KeyModifiers.Meta };
            window.RaiseEvent(save); Pump();
            Check(save.Handled && !File.Exists(sceneFile) && Find<TextBlock>(window, "YotdStatus").Text!.Contains("Year of the Dragon changes are saved"), "⌘S on this tab saves its own changes (and never Spyro the Dragon's level).");
            var findKey = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.K, KeyModifiers = KeyModifiers.Meta };
            window.RaiseEvent(findKey); Pump();
            Check(findKey.Handled && Find<TextBox>(window, "YotdSearchBox").IsFocused, "⌘K on this tab goes to its search.");

            // A game: homeworlds with their levels, sub-areas under their level.
            var game = new MadeUpGame();
            MainWindow.YotdSourceForTesting = () => game;
            MainWindow.YotdDiscPickerForTesting = () => Task.CompletedTask;
            var open = ((MenuFlyout)Find<Button>(window, "YotdMenu").Flyout!).Items.OfType<MenuItem>().Single(i => (i.Header as string) == "Open Game…");
            open.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)); Pump();
            var rows = Find<StackPanel>(window, "YotdNavigatorRows");
            Check(ShellRows.Worlds(rows).SequenceEqual(["Sunrise Spring", "Midday Garden"]), "Levels are grouped under their homeworlds (headings that fold, as Spyro the Dragon's worlds).");
            var buttons = ShellRows.Levels(rows);
            Check(buttons.Select(b => b.Name).SequenceEqual(["YotdNavigatorArea_0_0", "YotdNavigatorArea_1_0", "YotdNavigatorArea_1_1", "YotdNavigatorArea_1_2", "YotdNavigatorArea_6_0", "YotdNavigatorArea_9_0"]),
                "Every level is listed in the game's order, each sub-area under its level.");
            string Words(Button b) => ShellRows.Words(b);
            Check(Words(buttons[2]) == "↳ Sub-area 1" && buttons[2].Margin.Left > buttons[1].Margin.Left && Words(buttons[4]) == "Sheila's Alp Sheila's level" && Words(buttons[0]) == "Sunrise Spring Home homeworld",
                "Sub-areas are indented under their level; a level says what it is (homeworld, Sheila's level).");
            var filter = Find<TextBox>(window, "YotdNavigatorFilter");
            filter.Text = "villa"; Pump();
            Check(ShellRows.Levels(rows).Count == 3, "Finding a level keeps its sub-areas with it.");
            filter.Text = ""; Pump();

            // A picture of the gem (5) already in the project's cache, and the controller marked as having no model anywhere.
            string iconFolder = Path.Combine(root, "editor-cache", "yotd-icons", $"v{YearOfTheDragonModelPictures.Version}", $"01.0-{YearOfTheDragonLevels.All[1].EntrySha256[..16]}");
            Directory.CreateDirectory(iconFolder);
            var gemKey = (0x001, Spyro.Editor.Core.Spyro2.Spyro2ModelPictures.GemPart(5), Spyro.Editor.Core.Spyro2.Spyro2ModelPictures.GemLight(5));
            Task.Run(() => TerrainTexturePngWriter.WriteRgbaAsync(Path.Combine(iconFolder, YearOfTheDragonModelPictures.FileName(gemKey) + ".png"), 96, 96,
                [.. Enumerable.Range(0, 96 * 96).Select(i => i % 96 is >= 10 and < 86 && i / 96 is >= 10 and < 86 ? new Rgba32(250, 0, 250, 255) : new Rgba32(0, 0, 0, 0))])).GetAwaiter().GetResult();
            File.WriteAllText(Path.Combine(iconFolder, YearOfTheDragonModelPictures.FileName((0x3F3, 0, ((byte, byte, byte)?)null)) + ".none"), "no model");

            // Opening a level.
            Find<Button>(window, "YotdNavigatorArea_1_0").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Wait(() => window.YotdAreaForTesting?.Key == "01.0");
            Check(view.Geometry != null && view.Geometry.Polygons.Count == 16, "The level's ground is in the view.");
            Check(view.Mobys.Select(m => m.Label).SequenceEqual(["Gem (5)", "Object 0x3F3", "Rhynoc of Sunny Villa", "Dragon egg", "Spyro's start"]), "Its objects are markers labelled with their names, and Spyro's start.");
            Check(Get<Dictionary<string, Avalonia.Media.Imaging.Bitmap>>(view, "_authoredTerrainTextureImages").Count == 16, "Every face shows its picture.");
            Check(Find<TextBlock>(window, "YotdLevelTitle").Text == "Sunny Villa" && Find<TextBlock>(window, "YotdStatus").Text!.StartsWith("Sunny Villa: 16 faces, 4 objects"), "The bar and the status line name the open level.");
            Check(Find<Button>(window, "YotdNavigatorArea_1_0").Background is Avalonia.Media.ISolidColorBrush { Color.A: > 0 } && Find<Button>(window, "YotdNavigatorArea_0_0").Background is Avalonia.Media.ISolidColorBrush { Color.A: 0 },
                "The open level stands out in Your game.");
            tabs.SelectedIndex = 1; Pump();
            var list = Find<ListBox>(window, "YotdObjectList");
            Check(list.Items.Select(i => i?.ToString()).SequenceEqual(["Spyro's start  (start)", "Gem (5)  (gem)", "Dragon egg  (egg)", "Rhynoc of Sunny Villa  (enemy)", "Object 0x3F3  (controller)"]),
                "The Objects list is sorted by kind: the start, gems, eggs, … enemies, then unseen helpers.");
            Wait(() => window.YotdIconsPendingForTesting == 0 && window.YotdIconsReadyForTesting == 3);
            Check(window.YotdIconForTesting(view.Mobys[0]) != null && window.YotdIconForTesting(view.Mobys[2]) == null && window.YotdIconForTesting(view.Mobys[3]) == null,
                "The gem's picture (from the project's cache) is its marker's; kinds whose picture isn't made keep their coloured markers.");
            Check(window.YotdIconForTesting(view.Mobys[1]) is { } symbol && symbol.PixelSize.Width == 96, "A kind with no model anywhere gets a symbol instead of a dot.");
            int drawnPicture = PixelsOf(view, 250, 0, 250);
            Check(drawnPicture > 40, $"The view draws the gem as its picture ({drawnPicture} of its pixels on screen).");
            var batched = view.TerrainBatchStatsForTesting;
            Check(batched.BatchedFaces == 16 && batched.Batches == 1 && batched.SeparateFaces == 0, $"The ground is drawn in one batch ({batched.BatchedFaces} faces in {batched.Batches}).");
            Pump();
            // The list is under the Add, Random and Your changes cards (as Spyro the Dragon's): scrolled into sight, its rows are drawn.
            var panelScroller = list.GetVisualAncestors().OfType<ScrollViewer>().First();
            panelScroller.Offset = new Avalonia.Vector(0, panelScroller.Extent.Height);
            int Pictures() { window.UpdateLayout(); Pump(); return list.GetVisualDescendants().OfType<Avalonia.Controls.Image>().Count(i => i.IsVisible && i.Source != null); }
            try { Wait(() => Pictures() == 3, 5); } catch (TimeoutException) { }
            int listPictures = Pictures();
            Check(listPictures == 3, $"The Objects list shows the gem's picture and the start's and the helper's symbols beside their names ({listPictures}).");
            list.SelectedIndex = 1; Pump();
            Check(Find<Avalonia.Controls.Image>(window, "YotdSelectedPicture") is { IsVisible: true, Source: not null } && Find<TextBlock>(window, "YotdSelectedName").Text == "Gem (5)",
                "The Selected box shows the gem's picture beside its name.");
            Check(Find<StackPanel>(window, "YotdSelectedLines").Children.OfType<TextBlock>().Any(t => t.Text!.Contains("class 0x001") && t.Text.Contains("worth 5")), "Selected names the class and the gem's worth.");
            list.SelectedIndex = 4; Pump();
            Check(Find<TextBlock>(window, "YotdSelectedName").Text == "Object 0x3F3" && Find<StackPanel>(window, "YotdSelectedLines").Children.OfType<TextBlock>().Any(t => t.Text!.Contains("no name for this kind")),
                "An unnamed kind says so (its picture comes from its own model).");
            // Clicking an object in the view shows it too.
            view.FocusMobys([view.Mobys[2]]); Pump();
            Check(Find<TextBlock>(window, "YotdSelectedName").Text == "Rhynoc of Sunny Villa", "Choosing an object in the view shows it in the Selected box.");
            // Delete takes the object out (kept in the project); ⌘Z brings it back (editing itself: --yotd-edit-ui).
            view.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Delete }); Pump();
            Check(view.Mobys.Count == 5 && view.Mobys[2].IsRemoved && File.ReadAllText(YotdEdits.WorkspacePath(root)).Contains("\"removed\": true"), "Delete removes the object (kept in the project).");
            view.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Z, KeyModifiers = KeyModifiers.Meta }); Pump();
            Check(!view.Mobys[2].IsRemoved && !File.ReadAllText(YotdEdits.WorkspacePath(root)).Contains("removed"), "⌘Z puts it back.");
            Check(Find<StackPanel>(window, "YotdGamePanel").Children.OfType<TextBlock>().Any(t => t.Text!.Contains("4 levels in 2 homeworlds, with 2 sub-areas")), "Game describes the game.");
            if (shots != null) { Directory.CreateDirectory(shots); Snapshot(window, Path.Combine(shots, "yotd-tab-level.png")); }

            // Links: the level's areas; a sub-area opens from there.
            tabs.SelectedIndex = 3; Pump();
            var links = Find<StackPanel>(window, "YotdLinksPanel");
            Check(links.GetLogicalDescendants().OfType<Button>().Where(b => b.Name?.StartsWith("YotdLinksArea_") == true).Select(b => b.Name).SequenceEqual(["YotdLinksArea_0", "YotdLinksArea_1", "YotdLinksArea_2"]) && !Find<Button>(window, "YotdLinksArea_0").IsEnabled,
                "Links lists the level's areas (the open one greyed).");
            Find<Button>(window, "YotdLinksArea_2").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Wait(() => window.YotdAreaForTesting?.Key == "01.2");
            Check(view.Geometry!.Polygons.Count == 4 && view.Mobys.Single().Label == "Gem vase (10)" && Find<TextBlock>(window, "YotdLevelTitle").Text == "Sunny Villa – sub-area 2",
                "A sub-area opens with its own ground and objects, named after its level.");
            Check(Find<StackPanel>(window, "YotdLookPanel").GetLogicalDescendants().OfType<TextBlock>().Any(t => t.Text?.Contains("uses Sunny Villa's pictures") == true), "Look › Level details says a sub-area uses its level's pictures and sky.");

            // A level that can't be read: a window says so in plain words; the open one stays; nothing breaks.
            var notices = new List<string>();
            MainWindow.YotdNoticeAnswerForTesting = (heading, text, b) => { notices.Add($"{heading}|{text}"); return 0; };
            Find<Button>(window, "YotdNavigatorArea_6_0").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Wait(() => notices.Count == 1);
            Check(notices[0].StartsWith("Sheila's Alp can't be shown|Sheila's Alp could not be read from your Year of the Dragon disc: This Spyro: Year of the Dragon disc's Sheila's Alp differs", StringComparison.Ordinal) &&
                notices[0].Contains("Sunny Villa – sub-area 2 stays open") && window.YotdAreaForTesting?.Key == "01.2" && view.Mobys.Count == 1,
                "A level that can't be read is said in a window; the open one stays: " + notices[0]);
            MainWindow.YotdNoticeAnswerForTesting = null;

            // Search: a level's name opens it; an object's name finds it.
            var search = Find<TextBox>(window, "YotdSearchBox");
            search.Text = "midday";
            search.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });
            Wait(() => window.YotdAreaForTesting?.Key == "09.0");
            Check(view.Mobys.Any(m => m.Label == "Rhynoc of Midday Garden Home"), "Searching a level's name opens it.");
            search.Text = "egg";
            search.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter }); Pump();
            Check(Find<TextBlock>(window, "YotdSelectedName").Text == "Dragon egg", "Searching an object's name finds it in the open level.");
            int loads = game.Loads;

            // Spyro 2's tab still opens as before; Spyro the Dragon's is untouched; the open level is kept while away.
            tab2.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
            Check(window.EditorGameForTesting == EditorGame.Spyro2 && Get<Control>(window, "_spyro2Root").IsVisible && !Get<Control>(window, "_yotdRoot").IsVisible && !Get<Control>(window, "_spyro1Root").IsVisible,
                "Spyro 2's tab shows its own panel and hides Year of the Dragon's.");
            tab1.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
            Check(window.EditorGameForTesting == EditorGame.Spyro1 && Get<Control>(window, "_spyro1Root").IsVisible && !Get<Control>(window, "_yotdRoot").IsVisible && !Get<Control>(window, "_spyro2Root").IsVisible,
                "Spyro the Dragon's tab brings its panel back.");
            Check(window.FreshSceneForTesting?.Name == "Spyro One Level", "Spyro the Dragon's open level is as it was.");
            var findAgain = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.K, KeyModifiers = KeyModifiers.Meta };
            window.RaiseEvent(findAgain); Pump();
            Check(findAgain.Handled && Get<TextBox>(window, "_commandSearchBox").IsFocused, "⌘K on Spyro the Dragon's tab goes to its own search.");
            tab3.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
            Check(window.YotdAreaForTesting?.Key == "09.0" && view.Mobys.Count == 5 && game.Loads == loads, "Year of the Dragon's open level is kept while another game is shown (not read again).");
            Check(window.GetVisualDescendants().OfType<Button>().Count(b => b.Name is "GameTabSpyro1" or "GameTabSpyro2" or "GameTabYotd") == 3 &&
                tab3.Background == Avalonia.Media.Brushes.White && tab1.Background == Avalonia.Media.Brushes.Transparent, "The shown game's tab stands out.");

            window.Close(); Pump();
            Console.WriteLine($"YOTD_TAB_UI_OK checks={checks}");
        }
        finally
        {
            MainWindow.YotdSourceForTesting = null;
            MainWindow.YotdDiscPickerForTesting = null;
            MainWindow.YotdNoticeAnswerForTesting = null;
            Environment.CurrentDirectory = previous;
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE", workspace);
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_RELEASE", release);
            try { Directory.Delete(root, true); } catch (IOException) { }
        }
    }

    /// <summary>Lab (needs the disc): --yotd-tab-lab &lt;Year of the Dragon disc&gt; &lt;out folder&gt; [areas, e.g. 1.0,9.0,1.2]: the
    /// disc opened as the user would, each area opened from Your game (faces, objects, pictures made and cached), pictures
    /// of the window and the view (map and Game Camera), and the view's drawing timed while moving (Release builds).</summary>
    internal static void RunLab(string disc, string outDir, string list)
    {
        outDir = Path.GetFullPath(outDir);
        Directory.CreateDirectory(outDir);
        var window = Spyro2TabLabCases.OpenWindow(outDir, null);
        var results = new List<Spyro2TabLabCases.Timing>();
        var lines = new List<string>();
        void Say(string line) { Console.WriteLine(line); lines.Add(line); }
        try
        {
            window.SelectEditorGame(EditorGame.YearOfTheDragon); Spyro2TabLabCases.Pump();
            MainWindow.YotdDiscPickerForTesting = () =>
            {
                Spyro.Editor.Core.Music.YearOfTheDragonDiscLocator.Configure(new Spyro.Editor.Core.Workspace.EditorWorkspace(Environment.GetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE")!), disc);
                return Task.CompletedTask;
            };
            var menu = Spyro2TabLabCases.Find<Button>(window, "YotdMenu");
            ((MenuFlyout)menu.Flyout!).Items.OfType<MenuItem>().Single(i => (i.Header as string) == "Open Game…").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Spyro2TabLabCases.Pump();
            var view = Spyro2TabLabCases.Find<EditorViewport>(window, "YotdViewport");
            var notices = new List<string>();
            MainWindow.YotdNoticeAnswerForTesting = (h, t, b) => { notices.Add(h + ": " + t); return 0; };
            foreach (string item in list.Split(',', StringSplitOptions.RemoveEmptyEntries))
            {
                var parts = item.Split('.');
                int level = int.Parse(parts[0]), area = parts.Length > 1 ? int.Parse(parts[1]) : 0;
                var sw = Stopwatch.StartNew();
                Spyro2TabLabCases.Find<Button>(window, $"YotdNavigatorArea_{level}_{area}").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Spyro2TabLabCases.Wait(() => window.YotdAreaForTesting?.Key == $"{level:00}.{area}" || notices.Count > 0, 300);
                if (notices.Count > 0) { Say($"{item}: NOTICE {notices[0]}"); notices.Clear(); continue; }
                var shown = window.YotdShownForTesting!;
                string name = window.YotdAreaForTesting!.FullName;
                Say($"{name}: opened in {sw.Elapsed.TotalSeconds:0.00} s (read + build {shown.LoadMilliseconds:0} ms); {view.Geometry?.Polygons.Count} faces, {view.Mobys.Count} objects " +
                    $"({shown.Objects.Count(o => o.Named)} named), {shown.Scene.FarMeshes.Count} distant meshes, sky {(shown.SkyBlock == null ? "none" : "yes")}");
                foreach (string r in shown.Report ?? []) Say("    " + r);
                sw.Restart();
                Spyro2TabLabCases.Wait(() => window.YotdIconsPendingForTesting == 0, 300);
                int pictured = view.Mobys.Count(m => window.YotdIconForTesting(m) != null);
                Say($"  pictures ready after {sw.Elapsed.TotalSeconds:0.0} s: {pictured} of {view.Mobys.Count} objects shown with a picture (a model's or a symbol)");
                // The sky is drawn in the background.
                var settle = Stopwatch.StartNew();
                while (settle.Elapsed < TimeSpan.FromSeconds(2)) { Spyro2TabLabCases.Pump(); Thread.Sleep(20); }
                string slug = string.Concat(name.Where(char.IsAsciiLetterOrDigit)).ToLowerInvariant();
                results.AddRange(Spyro2TabLabCases.Measure(view, "YOTD", slug.Length > 16 ? slug[..16] : slug, outDir));
                var tabs = Spyro2TabLabCases.Find<TabControl>(window, "YotdWorkspaceTabs");
                tabs.SelectedIndex = 1; Spyro2TabLabCases.Pump();
                // YOTD_TAB_LAB_FIND: the Objects tab's find box filled in first (e.g. "Egg to pick up").
                if (Environment.GetEnvironmentVariable("YOTD_TAB_LAB_FIND") is { Length: > 0 } find) { Spyro2TabLabCases.Find<TextBox>(window, "YotdObjectFind").Text = find; Spyro2TabLabCases.Pump(); }
                var objects = Spyro2TabLabCases.Find<ListBox>(window, "YotdObjectList");
                objects.SelectedIndex = Math.Min(objects.ItemCount - 1, Environment.GetEnvironmentVariable("YOTD_TAB_LAB_FIND") is { Length: > 0 } ? 0 : 2); Spyro2TabLabCases.Pump();
                Shot(window, Path.Combine(outDir, $"yotd-{slug}-window.png"));
                // The Game Camera from where the level starts (behind Spyro's start, as a player first sees it).
                view.SetViewMode(ViewportViewMode.Map); view.ResetView(); view.SetViewMode(ViewportViewMode.Fly3D); Spyro2TabLabCases.Pump();
                Shot(window, Path.Combine(outDir, $"yotd-{slug}-camera.png"));
                view.SetViewMode(ViewportViewMode.Map); view.ResetView(); Spyro2TabLabCases.Pump();
            }
        }
        finally
        {
            MainWindow.YotdDiscPickerForTesting = null;
            MainWindow.YotdNoticeAnswerForTesting = null;
            try { window.Close(); Spyro2TabLabCases.Pump(); } catch { }
        }
        foreach (var r in results) lines.Add(r.ToString());
        Console.WriteLine(string.Join("\n", results.Select(r => r.ToString())));
        File.WriteAllLines(Path.Combine(outDir, $"lab-{DateTime.Now:yyyyMMdd-HHmmss}.txt"), lines);
        Console.WriteLine("YOTD_TAB_LAB_OK");
    }

    private static void Shot(Window window, string path) { window.InvalidateVisual(); Spyro2TabLabCases.Pump(); using var image = window.CaptureRenderedFrame(); image?.Save(path); }

    /// <summary>How many of the view's pixels have this colour (within a few levels), drawn as on screen.</summary>
    private static int PixelsOf(EditorViewport view, byte r, byte g, byte b, int tolerance = 8)
    {
        int w = (int)view.Bounds.Width, h = (int)view.Bounds.Height;
        using var target = new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize(w, h));
        using (var context = target.CreateDrawingContext()) view.Render(context);
        string file = Path.Combine(Path.GetTempPath(), $"yotd-view-{Guid.NewGuid():N}.png");
        try
        {
            target.Save(file);
            var pixels = PngRgbaImage.ReadRgba(file, out _, out _);
            return pixels.Count(p => Math.Abs(p.R - r) < tolerance && Math.Abs(p.G - g) < tolerance && Math.Abs(p.B - b) < tolerance);
        }
        finally { File.Delete(file); }
    }

    private static void Snapshot(Window window, string path) { window.InvalidateVisual(); Pump(); using var image = window.CaptureRenderedFrame(); image?.Save(path); }
    private static T Get<T>(object target, string name) => (T)target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(target)!;
    private static object? Invoke(object target, string name, params object[] args) => target.GetType().GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(target, args);
    private static T Find<T>(Control root, string name) where T : Control => root.GetLogicalDescendants().OfType<T>().Distinct().Single(c => c.Name == name);
    private static void Pump() { Dispatcher.UIThread.RunJobs(); }
    private static void Wait(Func<bool> predicate, int seconds = 20) { var until = DateTime.UtcNow.AddSeconds(seconds); while (!predicate()) { Pump(); if (DateTime.UtcNow > until) throw new TimeoutException(); Thread.Sleep(5); } Pump(); }
}
