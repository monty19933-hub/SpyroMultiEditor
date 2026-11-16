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
                new(0, 0x0A0, "Red gem", "gem", new Vector3f(200, 200, 520), 0, 1),
                new(1, 0x0C1, "Orb", "orb", new Vector3f(500, 300, 520), 64),
                new(2, 0x1F2, $"Rhynoc of {level.Name}", "enemy", new Vector3f(800, 700, 520), 128),
            ];
            return new Spyro2LevelShown(scene, objects, new ColorRgba(90, 140, 230), $"{level.Name}: made up for the test.", new Vector3f(300, 600, 520), 32);
        }

        public bool IsGemHolder(int cls) => cls == 0x0A0;

        public Spyro.Editor.Core.Spyro2.Spyro2Disc? Disc => null;

        /// <summary>As the real check: each level's gems must add up as the game has them (1 here).</summary>
        public IReadOnlyList<string> Check(Spyro.Editor.Core.Spyro2.Spyro2Edits edits) =>
            [.. edits.Levels.Where(l => !l.IsEmpty).Select(l => (l, Gems: (l.Find(0) is { Removed: true } ? 0 : l.Find(0)?.GemValue ?? 1) + l.Added.Where(a => a.Source == 0).Sum(a => a.GemValue ?? 1)))
                .Where(p => p.Gems != 1).Select(p => $"{p.l.LevelName}'s gems would add up to {p.Gems}, not 1.")];

        public int Builds;
        public async Task<string> BuildAsync(Spyro.Editor.Core.Spyro2.Spyro2Edits edits, string outputBin, CancellationToken token)
        {
            Builds++;
            await File.WriteAllTextAsync(outputBin, "made-up game", token);
            string cue = Path.ChangeExtension(outputBin, ".cue");
            await File.WriteAllTextAsync(cue, "FILE made-up BINARY", token);
            return cue;
        }
    }

    internal static void Run(string? shots, string? spyro2Disc = null, string? spyro1Disc = null)
    {
        int checks = 0;
        void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); checks++; }
        string root = Directory.CreateTempSubdirectory("spyro2-tab-ui-").FullName;
        string previous = Environment.CurrentDirectory;
        string? workspace = Environment.GetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE"), release = Environment.GetEnvironmentVariable("SPYRO_EDITOR_RELEASE");
        // Spyro the Dragon's levels only when its disc is given (its objects into Spyro 2 need them); else an empty catalogue.
        string realCatalog = Path.Combine(Environment.CurrentDirectory, "spyro-level-catalog.json");
        if (spyro1Disc != null && File.Exists(realCatalog)) File.Copy(realCatalog, Path.Combine(root, "spyro-level-catalog.json"));
        else File.WriteAllText(Path.Combine(root, "spyro-level-catalog.json"), "{\"levels\":[]}");
        MainWindow? window = null;
        try
        {
            Environment.CurrentDirectory = root;
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE", root);
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_RELEASE", "1");
            MainWindow.Spyro2SourceForTesting = null;
            var problemsListed = new List<string>();
            MainWindow.Spyro2ProblemsForTesting = problemsListed.AddRange;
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
            Check(save.Handled && !File.Exists(sceneFile) && Find<TextBlock>(window, "Spyro2Status").Text!.Contains("Spyro 2 changes"), "⌘S on the Spyro 2 tab saves Spyro 2's changes, nothing of Spyro the Dragon's.");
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
            Check(view.Mobys.Count == 4 && view.Mobys.Select(m => m.Label).SequenceEqual(["Red gem", "Orb", "Rhynoc of Glimmer", "Spyro's start"]), "Its objects are markers labelled with their names, and Spyro's start.");
            Check(Get<Dictionary<string, Avalonia.Media.Imaging.Bitmap>>(view, "_authoredTerrainTextureImages").Count == 16, "Every face shows its picture.");
            Check(Find<TextBlock>(window, "Spyro2LevelTitle").Text == "Glimmer", "The bar names the open level.");
            Check(Find<Button>(window, "Spyro2NavigatorLevel_1").Background is Avalonia.Media.ISolidColorBrush { Color.A: > 0 } && Find<Button>(window, "Spyro2NavigatorLevel_0").Background is Avalonia.Media.ISolidColorBrush { Color.A: 0 },
                "The open level stands out in Your game.");
            tabs.SelectedIndex = 1; Pump();
            var list = Find<ListBox>(window, "Spyro2ObjectList");
            Check(list.ItemCount == 4, "The Objects tab lists the level's objects.");
            Check(list.Items.OfType<string>().SequenceEqual(["Spyro's start  (start)", "Red gem  (gem)", "Orb  (orb)", "Rhynoc of Glimmer  (enemy)"]), "The Objects list is sorted by kind: Spyro's start, gems, orbs, … enemies.");
            list.SelectedIndex = 2; Pump();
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
            Check(window.Spyro2LevelForTesting?.Index == 2 && view.Mobys.Count == 4 && game.Loads == 2, "Spyro 2's open level is kept while the other game is shown (not loaded again).");

            // Changing Glimmer: move, turn, a gem's value (the gem line and Create BIN keep the level's total), a copy,
            // removing and putting back, Spyro's start; kept in the project as they are made; Create BIN.
            Find<Button>(window, "Spyro2NavigatorLevel_1").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Wait(() => window.Spyro2LevelForTesting?.Index == 1);
            Moby Marker(string label) => view.Mobys.First(m => m.Label == label);
            window.MoveSpyro2Object(Marker("Red gem"), 100, 50, 0); Pump();
            var edits = window.Spyro2EditsForTesting.Find(1)!;
            Check(Marker("Red gem").Position == new Vector3f(300, 250, 520) && edits.Find(0)!.Position == new Vector3f(300, 250, 520), "Dragging moves a gem over the ground and records it.");
            window.TurnSpyro2Object(Marker("Rhynoc of Glimmer"), 192); Pump();
            Check(edits.Find(2)!.Heading == 192 && Marker("Rhynoc of Glimmer").YawByte == 192, "Turning an enemy records its heading.");
            window.SetSpyro2GemValue(window.Spyro2RowsForTesting.First(r => r.Index == 0), 5); Pump();
            Check(Find<TextBlock>(window, "Spyro2GemLine").Text!.Contains("4 over the game's 1"), "The gem line says when the level's gems no longer add up: " + Find<TextBlock>(window, "Spyro2GemLine").Text);
            Check(Find<Button>(window, "Spyro2CreateBinButton").IsEnabled, "Create BIN is offered on the Spyro 2 tab once a disc is open.");
            string games = Path.Combine(root, "made-games"); Directory.CreateDirectory(games);
            MainWindow.Spyro2OutputFolderForTesting = games;
            var stopped = window.CreateSpyro2BinAsync(); Wait(() => stopped.IsCompleted);
            Check(game.Builds == 0 && Find<TextBlock>(window, "Spyro2Status").Text!.StartsWith("Create BIN stopped: Glimmer's gems would add up to 5") && problemsListed.Count == 1,
                "Create BIN says why it stops, lists it and makes nothing: " + Find<TextBlock>(window, "Spyro2Status").Text);
            window.SetSpyro2GemValue(window.Spyro2RowsForTesting.First(r => r.Index == 0), 1); Pump();
            Check(Find<TextBlock>(window, "Spyro2GemLine").Text == "Gems: 1 of the game's 1.", "Back to the game's value, the gem line is plain again.");
            window.CopySpyro2Object(window.Spyro2RowsForTesting.First(r => r.Index == 2)); Pump();
            var copy = window.Spyro2RowsForTesting.Single(r => r.AddedId != null);
            Check(copy.Name == "Rhynoc of Glimmer (copy)" && copy.Source == 2 && edits.Added.Count == 1 && view.Mobys.Count == 5 && Find<TextBlock>(window, "Spyro2SelectedName").Text == copy.Name,
                "Add a Copy puts a copy beside the original and selects it.");
            window.RemoveSpyro2Object(window.Spyro2RowsForTesting.First(r => r.Index == 1)); Pump();
            Check(edits.Find(1)!.Removed && Marker("Orb").IsRemoved && Find<ListBox>(window, "Spyro2ObjectList").Items.OfType<string>().Last() == "Orb  (removed)",
                "Removing hides an object from the view and lists it as removed.");
            window.PutBackSpyro2Object(window.Spyro2RowsForTesting.First(r => r.Index == 1)); Pump();
            Check(edits.Find(1) == null && !Marker("Orb").IsRemoved, "Put Back returns it as the game has it.");
            window.RemoveSpyro2Object(window.Spyro2RowsForTesting.Single(r => r.AddedId != null)); Pump();
            Check(edits.Added.Count == 0 && view.Mobys.Count == 4, "A copy taken away is gone.");
            window.MoveSpyro2Object(Marker("Spyro's start"), -100, 0, 0); Pump();
            Check(edits.Start is { } start && start.Position.X == 200 && start.Heading == 32, "Spyro's start can be dragged.");
            string editsFile = Path.Combine(root, "_local", "spyro2", "spyro2-edits.json");
            var kept = Spyro.Editor.Core.Spyro2.Spyro2Edits.Read(editsFile);
            Check(kept.Find(1)?.Find(0)?.GemValue == null && kept.Find(1)?.Added.Count == 0 && kept.Find(1)?.Find(1) == null, "A change other than a drag is kept in the project at once (the last ones: the gem's value back, the copy taken away, the orb put back).");
            var made = window.CreateSpyro2BinAsync(); Wait(() => made.IsCompleted);
            Check(game.Builds == 1 && window.Spyro2LastCueForTesting is { } cue && File.Exists(cue) && Path.GetFileName(cue) == "Spyro 2 - Edited.cue" &&
                Find<TextBlock>(window, "Spyro2Status").Text!.StartsWith("Made Spyro 2 - Edited.cue with your changes to 1 level"), "Create BIN makes the Spyro 2 game: " + Find<TextBlock>(window, "Spyro2Status").Text);
            var saved = Spyro.Editor.Core.Spyro2.Spyro2Edits.Read(editsFile);
            Check(saved.Find(1)?.Find(0)?.Position == new Vector3f(300, 250, 520) && saved.Find(1)?.Find(2)?.Heading == 192 && saved.Find(1)?.Start != null,
                "Drags are kept too, at the latest when Create BIN runs.");
            if (shots != null) { tabs.SelectedIndex = 1; Pump(); Snapshot(window, Path.Combine(shots, "spyro2-tab-editing.png")); }
            window.MoveSpyro2Object(view.Mobys.First(m => m.Label == "Orb"), 0, 30, 0); Pump();
            window.Close(); Pump();
            Check(Spyro.Editor.Core.Spyro2.Spyro2Edits.Read(editsFile).Find(1)?.Find(1)?.Position == new Vector3f(500, 330, 520), "A drag just before closing the window is kept.");

            // The editor opened again shows the level with the changes.
            window = new MainWindow(); window.Show(); Pump();
            window.SelectEditorGame(EditorGame.Spyro2); Pump();
            Find<Button>(window, "Spyro2NavigatorLevel_1").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Wait(() => window.Spyro2LevelForTesting?.Index == 1);
            view = Find<EditorViewport>(window, "Spyro2Viewport");
            Check(view.Mobys.First(m => m.Label == "Red gem").Position == new Vector3f(300, 250, 520) && view.Mobys.First(m => m.Label == "Rhynoc of Glimmer").YawByte == 192,
                "Opened again, the level shows your changes.");
            tab1 = Find<Button>(window, "GameTabSpyro1"); tab2 = Find<Button>(window, "GameTabSpyro2");
            menu = Find<Button>(window, "Spyro2Menu");
            open = ((MenuFlyout)menu.Flyout!).Items.OfType<MenuItem>().Single(i => (i.Header as string) == "Open Spyro 2 Disc…");
            tabs = Find<TabControl>(window, "Spyro2WorkspaceTabs");

            // With the user's Spyro 2 disc (lab only, not in the gate): Open Spyro 2 Disc… remembers it and Your game
            // lists the game's 29 levels under its three homeworlds.
            if (spyro2Disc != null)
            {
                File.Delete(editsFile);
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
                    Check(view.Geometry.Polygons.Count > 1000 && pictured > view.Geometry.Polygons.Count / 2 && view.Mobys.Count == shown.Objects.Count + 1 && shown.Objects.Count > 5,
                        $"{window.Spyro2LevelForTesting!.Name} shows its ground with pictures and its objects.");
                    if (shots != null) { tabs.SelectedIndex = 1; Pump(); Snapshot(window, Path.Combine(shots, $"spyro2-level-{index:00}.png")); }
                    if (index != 1) continue;
                    // Glimmer changed and built with the real writer: a gem moved, a basket copied, Create BIN.
                    var gem = window.Spyro2RowsForTesting.First(r => r.Kind == "gem" && r.Gems > 0);
                    var basket = window.Spyro2RowsForTesting.First(r => r.Kind == "container" && r.Gems > 0);
                    window.MoveSpyro2Object(view.Mobys.First(m => m.Index == gem.Index), 120, 0, 0); Pump();
                    window.CopySpyro2Object(basket); Pump();
                    var shownGems = Find<TextBlock>(window, "Spyro2GemLine").Text!;
                    Check(!shownGems.StartsWith("Gems: 400 of"), "A copied basket adds its gems: " + shownGems);
                    var stop = window.CreateSpyro2BinAsync(); Wait(() => stop.IsCompleted, 120);
                    Console.WriteLine("with the copy: " + Find<TextBlock>(window, "Spyro2Status").Text);
                    Check(Find<TextBlock>(window, "Spyro2Status").Text!.StartsWith("Create BIN stopped:") && Find<TextBlock>(window, "Spyro2Status").Text!.Contains("400"), "The real check stops a level whose gems no longer add up to 400.");
                    // Balance it: the gem the basket's copy adds comes off a loose gem by removing one of the same value.
                    var copyRow = window.Spyro2RowsForTesting.Single(r => r.AddedId != null);
                    var same = window.Spyro2RowsForTesting.First(r => r.Kind == "gem" && !r.Removed && r.AddedId == null && r.Gems == copyRow.Gems && r.Index != gem.Index);
                    window.RemoveSpyro2Object(same); Pump();
                    Check(Find<TextBlock>(window, "Spyro2GemLine").Text!.StartsWith("Gems: 400 of the game's 400"), "Balanced again: " + Find<TextBlock>(window, "Spyro2GemLine").Text);
                    var build = window.CreateSpyro2BinAsync(); Wait(() => build.IsCompleted, 600);
                    Console.WriteLine("built: " + Find<TextBlock>(window, "Spyro2Status").Text);
                    Check(window.Spyro2LastCueForTesting is { } realCue && File.Exists(realCue) && new FileInfo(Path.ChangeExtension(realCue, ".bin")).Length > 500_000_000,
                        "Create BIN makes a Spyro 2 game from the disc with the changes.");
                    // The made disc, opened without the release check (its WAD table and Glimmer's entry differ from the release).
                    var madeDisc = (Spyro.Editor.Core.Spyro2.Spyro2Disc)typeof(Spyro.Editor.Core.Spyro2.Spyro2Disc)
                        .GetConstructor(BindingFlags.NonPublic | BindingFlags.Instance, [typeof(string), typeof(bool)])!
                        .Invoke([Path.ChangeExtension(window.Spyro2LastCueForTesting!, ".bin"), false]);
                    var glimmer = Spyro.Editor.Core.Spyro2.Spyro2Levels.All[1];
                    var check = Spyro.Editor.Core.Spyro2.Spyro2LevelData.Parse(glimmer, madeDisc.WadEntry(glimmer.DataEntry));
                    Check(check.Objects.Any(o => o.Index == gem.Index && Math.Abs(o.Position.X - (gem.Position.X + 120)) < 1) && check.Objects.Count(o => o.Class == basket.Class) == window.Spyro2RowsForTesting.Count(r => r.Class == basket.Class),
                        "The made game holds the moved gem and the copied basket.");
                    File.Delete(Path.ChangeExtension(window.Spyro2LastCueForTesting!, ".bin"));

                    // Look and Game: a new name (one the font can't show refused), another song and sky, Spyro's colour.
                    tabs.SelectedIndex = 2; Pump();
                    var name = Find<TextBox>(window, "Spyro2LevelName");
                    name.Text = "Glimmer & Co"; name.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter }); Pump();
                    Check(window.Spyro2EditsForTesting.Find(1)?.Look?.Name == null && Find<TextBlock>(window, "Spyro2LevelNameNote").Text!.Contains("font"), "A name the game's font can't show is refused, saying why.");
                    name.Text = "Shimmer Hollow"; name.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter }); Pump();
                    Check(window.Spyro2EditsForTesting.Find(1)?.Look?.Name == "Shimmer Hollow" && Find<TextBlock>(window, "Spyro2LevelTitle").Text == "Shimmer Hollow" &&
                        Find<Button>(window, "Spyro2NavigatorLevel_1").GetLogicalDescendants().OfType<TextBlock>().Any(t => t.Text == "(Glimmer)"), "Renaming a level shows the new name, and the game's own beside it in Your game.");
                    tabs.SelectedIndex = 2; Pump();
                    var songBox = Find<ComboBox>(window, "Spyro2Song");
                    int zephyr = Spyro.Editor.Core.Spyro2.Spyro2Look.Songs.ToList().FindIndex(x => x.Levels.Contains(13));
                    songBox.SelectedIndex = zephyr; Pump();
                    Check(window.Spyro2EditsForTesting.Find(1)?.Look?.Song == Spyro.Editor.Core.Spyro2.Spyro2Look.Songs[zephyr].Number, "Choosing Zephyr's song records it.");
                    Find<ComboBox>(window, "Spyro2Sky").SelectedIndex = 0; Pump();
                    Check(window.Spyro2EditsForTesting.Find(1)?.Look?.SkyFrom == 0, "Choosing Summer Forest's sky records it.");
                    Wait(() => Get<object?>(view, "_skyPanorama") != null, 60);
                    tabs.SelectedIndex = 4; Pump();
                    var body = Find<TextBox>(window, "Spyro2Colour_body");
                    body.Text = "#20A040"; body.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter }); Pump();
                    Check(window.Spyro2EditsForTesting.WholeGame?.SpyroColours.TryGetValue("body", out var bodyColour) == true && bodyColour == "#20A040", "Spyro's body colour is recorded for the whole game.");
                    if (shots != null) Snapshot(window, Path.Combine(shots, "spyro2-game-tab.png"));
                    tabs.SelectedIndex = 2; Pump();
                    if (shots != null) Snapshot(window, Path.Combine(shots, "spyro2-look-tab.png"));
                    var lookBuild = window.CreateSpyro2BinAsync(); Wait(() => lookBuild.IsCompleted, 900);
                    Console.WriteLine("built with look: " + Find<TextBlock>(window, "Spyro2Status").Text);
                    string lookBin = Path.ChangeExtension(window.Spyro2LastCueForTesting!, ".bin");
                    var lookDisc = (Spyro.Editor.Core.Spyro2.Spyro2Disc)typeof(Spyro.Editor.Core.Spyro2.Spyro2Disc)
                        .GetConstructor(BindingFlags.NonPublic | BindingFlags.Instance, [typeof(string), typeof(bool)])!.Invoke([lookBin, false]);
                    Check(Spyro.Editor.Core.Spyro2.Spyro2Names.Read(lookDisc.Executable())[1] == "Shimmer Hollow", "The made game calls Glimmer Shimmer Hollow.");
                    File.Delete(lookBin);

                    // Ground: a tile near Spyro's start raised, the ground brushed up, a tile painted; built and read back.
                    tabs.SelectedIndex = 0; Pump();
                    Wait(() => window.Spyro2MapForTesting != null, 120);
                    var map = window.Spyro2MapForTesting!;
                    var startRow = window.Spyro2RowsForTesting.Single(r => r.Kind == "start");
                    var shownScene = window.Spyro2ShownForTesting!.Scene;
                    var tile = view.Geometry!.Polygons.Where(p => map.Contains(shownScene.Surfaces[p.SectorIndex].Id) && map.HasGround(shownScene.Surfaces[p.SectorIndex].Id))
                        .OrderBy(p => Math.Pow(p.Points.Average(q => q.X) - startRow.Position.X, 2) + Math.Pow(p.Points.Average(q => q.Y) - startRow.Position.Y, 2)).First();
                    float before = tile.ZValues.Average();
                    window.MoveSpyro2Tile(tile, 0, 0, 48); Pump();
                    var terrain = window.Spyro2EditsForTesting.Find(1)!.Terrain!;
                    Check(terrain.Vertices.Count >= 3 && Math.Abs(tile.ZValues.Average() - (before + 48)) < 2, $"Shift-dragging a tile raises it in the view and records its corners ({terrain.Vertices.Count} points, {before:0} → {tile.ZValues.Average():0}).");
                    int raisedPoints = terrain.Vertices.Count;
                    var c = tile.Points.Aggregate((a, b) => new Spyro.Editor.Core.Primitives.Vector2f(a.X + b.X, a.Y + b.Y));
                    window.BrushSpyro2Ground(c.X / tile.Points.Count + 600, c.Y / tile.Points.Count, TerrainBrushAction.Raise, 1); Pump();
                    Check(terrain.Vertices.Count > raisedPoints, $"The Raise brush moves the ground under it ({terrain.Vertices.Count - raisedPoints} more points).");
                    var chip = window.GetLogicalDescendants().OfType<Avalonia.Controls.Primitives.ToggleButton>().First(b => b.Name?.StartsWith("Spyro2Texture_") == true);
                    chip.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
                    window.PaintSpyro2Tile(tile); Pump();
                    Check(terrain.Paints.Count == 1 && terrain.Paints[0].Texture == int.Parse(chip.Name!["Spyro2Texture_".Length..]), "Painting a tile records its new texture.");
                    if (shots != null) Snapshot(window, Path.Combine(shots, "spyro2-ground-tab.png"));
                    var groundBuild = window.CreateSpyro2BinAsync(); Wait(() => groundBuild.IsCompleted, 900);
                    Console.WriteLine("built with ground: " + Find<TextBlock>(window, "Spyro2Status").Text);
                    string groundBin = Path.ChangeExtension(window.Spyro2LastCueForTesting!, ".bin");
                    var groundDisc = (Spyro.Editor.Core.Spyro2.Spyro2Disc)typeof(Spyro.Editor.Core.Spyro2.Spyro2Disc)
                        .GetConstructor(BindingFlags.NonPublic | BindingFlags.Instance, [typeof(string), typeof(bool)])!.Invoke([groundBin, false]);
                    var madeMap = Spyro.Editor.Core.Spyro2.Spyro2TerrainMap.FromEntry(glimmer, groundDisc.WadEntry(glimmer.DataEntry));
                    var probe = terrain.Vertices[0];
                    foreach (var v in terrain.Vertices.Take(1)) Console.WriteLine($"probe s{v.Sector} v{v.Vertex}: edit {v.Position}, release {map.Position(v.Sector, v.Vertex)}, made {madeMap.Position(v.Sector, v.Vertex)}");
                    Check(Math.Abs(madeMap.Position(probe.Sector, probe.Vertex).Z - probe.Position.Z) <= 2, "The made game holds the raised ground.");
                    File.Delete(groundBin);

                    // Add Object: an animal of Summer Forest brought into Glimmer; built, Glimmer holds one more object.
                    tabs.SelectedIndex = 1; Pump();
                    var forest = Spyro.Editor.Core.Spyro2.Spyro2ObjectCatalog.ForLevel(new Spyro.Editor.Core.Spyro2.Spyro2Disc(spyro2Disc), Spyro.Editor.Core.Spyro2.Spyro2Levels.All[0]);
                    var animal = forest.First(k => k.Category == Spyro.Editor.Core.Spyro2.Spyro2ClassCategory.Fodder && k.CanTravel);
                    MainWindow.Spyro2AddObjectChoiceForTesting = () => (0, animal.Class);
                    int rowsBefore = window.Spyro2RowsForTesting.Count;
                    var addTask = window.ShowSpyro2AddObjectAsync(); Wait(() => addTask.IsCompleted, 120);
                    var brought = window.Spyro2RowsForTesting.SingleOrDefault(r => r.ImportId != null);
                    Check(brought != null && brought.Name.EndsWith("(from Summer Forest)") && window.Spyro2RowsForTesting.Count == rowsBefore + 1 && window.Spyro2EditsForTesting.Find(1)?.Imported?.Objects.Count == 1,
                        "Add Object brings an animal of Summer Forest into Glimmer: " + Find<TextBlock>(window, "Spyro2Status").Text);
                    window.MoveSpyro2Object(view.Mobys.First(m => m.Index == brought!.Index), 80, 0, 0); Pump();
                    Check(Math.Abs(window.Spyro2EditsForTesting.Find(1)!.Imported!.Objects[0].Position.X - (brought!.Position.X + 80)) <= 1, $"A brought object can be dragged ({brought.Position.X} → {window.Spyro2EditsForTesting.Find(1)!.Imported!.Objects[0].Position.X}).");
                    if (shots != null) Snapshot(window, Path.Combine(shots, "spyro2-brought-object.png"));
                    int animalsBefore = Spyro.Editor.Core.Spyro2.Spyro2LevelData.Read(new Spyro.Editor.Core.Spyro2.Spyro2Disc(spyro2Disc), glimmer).Objects.Count(o => o.Class == animal.Class);
                    var importBuild = window.CreateSpyro2BinAsync(); Wait(() => importBuild.IsCompleted, 900);
                    Console.WriteLine("built with a brought animal: " + Find<TextBlock>(window, "Spyro2Status").Text);
                    string importBin = Path.ChangeExtension(window.Spyro2LastCueForTesting!, ".bin");
                    var importDisc = (Spyro.Editor.Core.Spyro2.Spyro2Disc)typeof(Spyro.Editor.Core.Spyro2.Spyro2Disc)
                        .GetConstructor(BindingFlags.NonPublic | BindingFlags.Instance, [typeof(string), typeof(bool)])!.Invoke([importBin, false]);
                    var withAnimal = Spyro.Editor.Core.Spyro2.Spyro2LevelData.Parse(glimmer, importDisc.WadEntry(glimmer.DataEntry));
                    int animalsAfter = withAnimal.Objects.Count(o => o.Class == animal.Class);
                    Check(animalsAfter == animalsBefore + 1, $"The made game's Glimmer holds the brought animal ({animal.Name}: {animalsBefore} → {animalsAfter}).");
                    File.Delete(importBin);
                    MainWindow.Spyro2AddObjectChoiceForTesting = null;

                    // This level's colours: the brute given green, the enemies randomized, all back to their own, the brute
                    // green again; built (with Spyro's colours changed too) and the made Glimmer's brute read back green.
                    tabs.SelectedIndex = 2; Pump();
                    Wait(() => window.Spyro2ColourKindsReadyForTesting, 120); Pump();
                    void Enter(TextBox box, string text) { box.Text = text; box.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter }); Pump(); }
                    Enter(Find<TextBox>(window, "Spyro2KindColour_22B"), "#28C83C");
                    Check(window.Spyro2EditsForTesting.Find(1)?.Look?.Colours?.GetValueOrDefault(0x22B) == "#28C83C", "Glimmer's club-wielding brute is given green (for Glimmer only).");
                    MainWindow.Spyro2ColourRandomForTesting = new Random(7);
                    Find<Button>(window, "Spyro2RandomizeColours_enemies").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
                    var enemyKinds = Spyro.Editor.Core.Spyro2.Spyro2CreatureColours.Kinds(glimmer, Spyro.Editor.Core.Spyro2.Spyro2Levels.ReadEntry(new Spyro.Editor.Core.Spyro2.Spyro2Disc(spyro2Disc), glimmer))
                        .Where(k => k.Category == Spyro.Editor.Core.Spyro2.Spyro2ClassCategory.Enemy).ToList();
                    Check(enemyKinds.Count > 0 && enemyKinds.All(k => window.Spyro2EditsForTesting.Find(1)?.Look?.Colours?.ContainsKey(k.Class) == true), $"Randomize gives each of Glimmer's {enemyKinds.Count} kinds of enemy a colour.");
                    Find<Button>(window, "Spyro2AllOwnColours").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
                    Check(window.Spyro2EditsForTesting.Find(1)?.Look?.Colours == null && window.Spyro2EditsForTesting.Find(1)?.Look?.Name == "Shimmer Hollow", "All Their Own puts every colour back and keeps the rest of the look.");
                    Enter(Find<TextBox>(window, "Spyro2KindColour_22B"), "#28C83C");
                    if (shots != null) Snapshot(window, Path.Combine(shots, "spyro2-look-colours.png"));
                    MainWindow.Spyro2ColourRandomForTesting = null;
                    var colourBuild = window.CreateSpyro2BinAsync(); Wait(() => colourBuild.IsCompleted, 900);
                    Console.WriteLine("built with this level's colours: " + Find<TextBlock>(window, "Spyro2Status").Text);
                    string colourBin = Path.ChangeExtension(window.Spyro2LastCueForTesting!, ".bin");
                    var colourDisc = (Spyro.Editor.Core.Spyro2.Spyro2Disc)typeof(Spyro.Editor.Core.Spyro2.Spyro2Disc)
                        .GetConstructor(BindingFlags.NonPublic | BindingFlags.Instance, [typeof(string), typeof(bool)])!.Invoke([colourBin, false]);
                    var madeBrute = Spyro.Editor.Core.Spyro2.Spyro2CreatureColours.Kinds(glimmer, colourDisc.WadEntry(glimmer.DataEntry)).Single(k => k.Class == 0x22B);
                    double hue = Spyro.Editor.Core.Exporting.NativeSpyroColours.ToHsl(madeBrute.Colour.R / 255.0, madeBrute.Colour.G / 255.0, madeBrute.Colour.B / 255.0).H;
                    Check(hue is > 0.28 and < 0.42 && Spyro.Editor.Core.Spyro2.Spyro2Names.Read(colourDisc.Executable())[1] == "Shimmer Hollow",
                        $"The made game's Glimmer has a green brute ({Spyro.Editor.Core.Spyro2.Spyro2SpyroColours.Format(madeBrute.Colour)}) and keeps the rest of the look.");
                    File.Delete(colourBin);

                    // Create › Random Level Here: a small random valley in Glimmer's place (its objects moved onto it), shown in
                    // the view, noted on the Ground tab, built and read back; then Put Back Its Own Ground.
                    int releaseFaces = window.Spyro2ShownForTesting!.Scene.Surfaces.Count;
                    window.Spyro2GroundChoiceForTesting = () => new(new Spyro.Editor.Core.Generation.RandomLevelOptions { Seed = 1234, Style = Spyro.Editor.Core.Generation.LevelStyle.Valley, Size = Spyro.Editor.Core.Generation.LevelSize.Small, Theme = "artisans" },
                        null, Spyro.Editor.Core.Spyro2.Spyro2ObjectsOnNewGround.KeepStanding);
                    var groundTask = window.NewSpyro2GroundAsync(random: true); Wait(() => groundTask.IsCompleted, 900);
                    Wait(() => window.Spyro2ShownForTesting?.Scene.Surfaces.Count != releaseFaces, 300);
                    var fresh = window.Spyro2EditsForTesting.Find(1)?.NewGround;
                    int shownFaces = window.Spyro2ShownForTesting!.Scene.Surfaces.Count;
                    Console.WriteLine("new ground: " + Find<TextBlock>(window, "Spyro2Status").Text);
                    Check(fresh != null && fresh.Faces > 500 && shownFaces != releaseFaces && shownFaces >= fresh.Faces * 0.9, $"Random Level Here gives Glimmer a new ground, shown in the view ({releaseFaces} → {shownFaces} faces, {fresh?.Faces} compiled).");
                    // With the Spyro 2 disc the games' own trees stand on it (Summer Forest's in an Artisans look).
                    Check(Find<TextBlock>(window, "Spyro2Status").Text!.Contains("trees of Summer Forest", StringComparison.Ordinal), "The new ground's trees are Spyro 2's own (Summer Forest's).");
                    tabs.SelectedIndex = 0; Pump();
                    Check(window.GetLogicalDescendants().OfType<Button>().Any(b => b.Name == "Spyro2PutBackGround"), "The Ground tab says the level has a new ground and offers its own back.");
                    if (shots != null) { Snapshot(window, Path.Combine(shots, "spyro2-new-ground.png")); File.WriteAllText(Path.Combine(shots, "spyro2-new-ground-edits.json"), window.Spyro2EditsForTesting.ToJson()); }
                    // Random Objects on the new ground: the level's own treasure and creatures placed afresh; the build below
                    // proves the gems still add up to 400.
                    window.Spyro2ScatterChoiceForTesting = () => new Spyro.Editor.Core.Spyro2.Spyro2ScatterOptions { Seed = 11 };
                    var placesBefore = window.Spyro2EditsForTesting.Find(1)!.Objects.Where(o => o.Position != null).ToDictionary(o => o.Index, o => o.Position!.Value);
                    var scatterTask = window.Spyro2RandomObjectsAsync(); Wait(() => scatterTask.IsCompleted, 300);
                    int newPlaces = window.Spyro2EditsForTesting.Find(1)!.Objects.Count(o => o.Position is { } p && (!placesBefore.TryGetValue(o.Index, out var was) || was != p));
                    Console.WriteLine("random objects: " + Find<TextBlock>(window, "Spyro2Status").Text);
                    Check(newPlaces > 20 && Find<TextBlock>(window, "Spyro2Status").Text!.Contains("add up to 400", StringComparison.OrdinalIgnoreCase), $"Random Objects places Glimmer's own objects afresh on the new ground ({newPlaces} in new places; the level's gems still 400).");
                    window.Spyro2ScatterChoiceForTesting = null;
                    var freshBuild = window.CreateSpyro2BinAsync(); Wait(() => freshBuild.IsCompleted, 900);
                    Console.WriteLine("built with a new ground: " + Find<TextBlock>(window, "Spyro2Status").Text);
                    string freshBin = Path.ChangeExtension(window.Spyro2LastCueForTesting!, ".bin");
                    var freshDisc = (Spyro.Editor.Core.Spyro2.Spyro2Disc)typeof(Spyro.Editor.Core.Spyro2.Spyro2Disc)
                        .GetConstructor(BindingFlags.NonPublic | BindingFlags.Instance, [typeof(string), typeof(bool)])!.Invoke([freshBin, false]);
                    var freshLevel = Spyro.Editor.Core.Spyro2.Spyro2LevelData.Parse(glimmer, freshDisc.WadEntry(glimmer.DataEntry));
                    Check(freshLevel.Collision.Count == fresh!.Triangles && freshLevel.Objects.Sum(o => o.Gems) == 400, $"The made game's Glimmer has the new ground ({freshLevel.Collision.Count} collision triangles) and still 400 gems' worth.");
                    File.Delete(freshBin);
                    window.PutBackSpyro2Ground(); Wait(() => window.Spyro2ShownForTesting?.Scene.Surfaces.Count == releaseFaces, 300);
                    Check(window.Spyro2EditsForTesting.Find(1)?.NewGround == null && window.Spyro2EditsForTesting.Find(1)?.Look?.Name == "Shimmer Hollow", "Put Back Its Own Ground gives Glimmer its own ground again and keeps its look.");
                    window.Spyro2GroundChoiceForTesting = null;

                    // From Spyro the Dragon (with its disc): a sheep brought into Glimmer, Spyro the Dragon's look on one of
                    // Glimmer's animals' behaviour; a row of its own; built, the made Glimmer holds an object where it stands.
                    if (spyro1Disc != null)
                    {
                        ((TextBox)typeof(MainWindow).GetField("_discImagePathBox", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(window)!).Text = spyro1Disc;
                        tabs.SelectedIndex = 1; Pump();
                        MainWindow.Spyro2AddObjectChoiceForTesting = () => (MainWindow.Spyro2FromSpyro1Source, 0x00A);
                        var s1Task = window.ShowSpyro2AddObjectAsync(); Wait(() => s1Task.IsCompleted, 300);
                        var sheep = window.Spyro2RowsForTesting.SingleOrDefault(r => r.Spyro1Id != null);
                        Check(sheep != null && sheep.Name.StartsWith("Sheep") && window.Spyro2EditsForTesting.Find(1)?.FromSpyro1?.Objects.Count == 1,
                            "Add Object brings Spyro the Dragon's sheep into Glimmer: " + Find<TextBlock>(window, "Spyro2Status").Text);
                        var s1Build = window.CreateSpyro2BinAsync(); Wait(() => s1Build.IsCompleted, 900);
                        Console.WriteLine("built with Spyro the Dragon's sheep: " + Find<TextBlock>(window, "Spyro2Status").Text);
                        string s1Bin = Path.ChangeExtension(window.Spyro2LastCueForTesting!, ".bin");
                        var s1Disc = (Spyro.Editor.Core.Spyro2.Spyro2Disc)typeof(Spyro.Editor.Core.Spyro2.Spyro2Disc)
                            .GetConstructor(BindingFlags.NonPublic | BindingFlags.Instance, [typeof(string), typeof(bool)])!.Invoke([s1Bin, false]);
                        var withSheep = Spyro.Editor.Core.Spyro2.Spyro2LevelData.Parse(glimmer, s1Disc.WadEntry(glimmer.DataEntry));
                        Check(withSheep.Objects.Any(o => Math.Abs(o.Position.X - sheep!.Position.X) <= 1 && Math.Abs(o.Position.Y - sheep.Position.Y) <= 1),
                            $"The made game's Glimmer holds the sheep from Spyro the Dragon at ({sheep!.Position.X:0}, {sheep.Position.Y:0}).");
                        File.Delete(s1Bin);
                        MainWindow.Spyro2AddObjectChoiceForTesting = null;
                    }
                }
            }

            window.Close(); Pump();
            Console.WriteLine($"SPYRO2_TAB_UI_OK checks={checks}");
        }
        finally
        {
            MainWindow.Spyro2SourceForTesting = null;
            MainWindow.Spyro2OutputFolderForTesting = null;
            MainWindow.Spyro2ProblemsForTesting = null;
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
