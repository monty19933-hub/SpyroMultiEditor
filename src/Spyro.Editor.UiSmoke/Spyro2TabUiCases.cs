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
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Rendering;
using Spyro.Editor.Core.Scene;
using Spyro.Editor.Core.Spyro2;

/// <summary>The Spyro 2 tab (no disc needed: a made-up Spyro 2 game stands in for the reader): the two game tabs, the
/// Spyro 2 panel's layout (Your game, the view, Selected, the five tabs), opening a level, objects as markers, the
/// Objects list and Selected box, search, the shortcuts keeping to the shown game, and switching back untouched.</summary>
internal static class Spyro2TabUiCases
{
    internal sealed class MadeUpGame(string folder) : ISpyro2Source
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

    /// <summary>A row of a Random Level window's Music list as the lab writes it: a heading, a song, or a greyed song and why.</summary>
    private static string MusicRowLine(MainWindow.RandomMusicRow r) => r.Heading ? "== " + r.Text : r.Unavailable == null ? "   " + r.Text : $"   (greyed) {r.Text}: {r.Unavailable}";

    internal static void Run(string? shots, string? spyro2Disc = null, string? spyro1Disc = null)
    {
        int checks = 0;
        bool trace = Environment.GetEnvironmentVariable("SPYRO2_TAB_UI_TRACE") == "1";
        void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); checks++; if (trace) Console.WriteLine($"  {checks}: {message}"); }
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

            // Spyro the Dragon's Look › Music lists every game's songs under its heading; Spyro 2's are greyed, saying
            // why, until its disc is chosen.
            var music = Get<ComboBox>(window, "_levelMusicTrackBox");
            music.ItemsSource = (System.Collections.IEnumerable)Invoke(window, "MusicChoices", false, "stonehill", null!)!; Pump();
            var musicEntries = music.Items.OfType<Spyro.Editor.Core.Music.MusicTrackEntry>().ToList();
            Check(musicEntries.Where(e => e.IsHeading).Select(e => e.DisplayName).SequenceEqual(["Spyro the Dragon", "Spyro 2: Ripto's Rage!", "Spyro: Year of the Dragon", "Other games"]) &&
                musicEntries.Count(e => Spyro.Editor.Core.Music.MusicTrackCatalog.IsSpyro2(e.TrackId)) == 38 && musicEntries.Count(e => !e.IsHeading && e.CustomSlot == null) == 46
                && musicEntries.Count(e => Spyro.Editor.Core.Music.MusicTrackCatalog.IsYearOfTheDragon(e.TrackId)) == 34,
                "Spyro the Dragon's music lists its 46 tracks, Spyro 2's 38 songs, Year of the Dragon's 34 and the other games' under a heading each.");
            Check(Enumerable.Range(200, 38).All(t => window.MusicUnavailableForTesting.TryGetValue(t, out var why) && why.Contains("Spyro 2: Ripto's Rage! disc")) &&
                !window.MusicUnavailableForTesting.ContainsKey(100),
                "Without the Spyro 2 disc its songs are greyed, saying the disc is needed.");
            // Year of the Dragon's songs (Lost Fleet's too) likewise without its disc.
            bool yotdChosen = window.GetType().GetMethod("RandomLevelYearOfTheDragonDisc", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(window, null) is string { Length: > 0 };
            Check(yotdChosen || Spyro.Editor.Core.Music.YearOfTheDragonDisc.LevelSongs.All(y => window.MusicUnavailableForTesting.TryGetValue(y.TrackId, out var why) && why.Contains("Year of the Dragon disc")),
                "Without the Year of the Dragon disc its songs are greyed, saying where to choose it.");
            string? Problem(Spyro.Editor.Core.Music.MusicTrackEntry t) => (string?)Invoke(window, "MusicChoiceProblem", t);
            Check(Problem(musicEntries[0]) != null && Problem(musicEntries[1]) == null && Problem(musicEntries.First(e => e.TrackId == 201)) is { } greyedWhy && greyedWhy.Contains("disc"),
                "In the list a heading can't be chosen, Spyro's own tracks can, and a greyed song says why (the list greys what can't be chosen).");

            // Spyro 2 without a disc: the panel, laid out as Spyro the Dragon's, asks for the disc.
            tab2.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
            Check(window.EditorGameForTesting == EditorGame.Spyro2 && !Get<Control>(window, "_spyro1Root").IsVisible && Get<Control>(window, "_spyro2Root").IsVisible,
                "The Spyro 2 tab shows Spyro 2's panel and hides Spyro the Dragon's.");
            // The shared shell's parts (MainWindow.GameShell.cs): the same as Spyro the Dragon's, under Spyro 2's names.
            foreach (string name in new[] { "Spyro2Navigator", "Spyro2Viewport", "Spyro2SelectedBox", "Spyro2WorkspaceTabs", "Spyro2SearchBox", "Spyro2CreateMenu", "Spyro2SaveButton", "Spyro2CreateBinButton", "Spyro2Menu",
                "Spyro2CheckBadge", "Spyro2SelectedBoxFold", "Spyro2ViewMap", "Spyro2ViewFly", "Spyro2FitAll", "Spyro2NavigatorFilter" })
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
            var open = ((MenuFlyout)menu.Flyout!).Items.OfType<MenuItem>().Single(i => (i.Header as string) == "Open Game…");
            open.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)); Pump();
            Check(Enumerable.Range(0, 3).All(i => window.GetLogicalDescendants().OfType<Button>().Any(b => b.Name == "Spyro2NavigatorLevel_" + i)), "Your game lists every Spyro 2 level.");
            var headings = ShellRows.Worlds(Find<StackPanel>(window, "Spyro2NavigatorRows"));
            Check(headings.SequenceEqual(["Summer Forest", "Autumn Plains"]), "Levels are grouped under their homeworlds (headings that fold, as Spyro the Dragon's worlds): " + string.Join(", ", headings));

            // A picture of Glimmer's red gem already in the project's cache (as the editor makes them from the disc's own models):
            // the made-up game has no disc, so only that kind gets one.
            string iconFolder = Path.Combine(root, "editor-cache", "spyro2-icons", $"v{Spyro.Editor.Core.Spyro2.Spyro2ModelPictures.Version}",
                $"01-{Spyro.Editor.Core.Spyro2.Spyro2Levels.All[1].DataSha256[..16]}");
            var key = Spyro.Editor.Core.Spyro2.Spyro2ModelPictures.KeyFor(0x0A0, 1, 0, gem: true);
            Task.Run(() => Spyro.Editor.Core.Editing.TerrainTexturePngWriter.WriteRgbaAsync(Path.Combine(iconFolder, Spyro.Editor.Core.Spyro2.Spyro2ModelPictures.FileName(key) + ".png"), 96, 96,
                [.. Enumerable.Range(0, 96 * 96).Select(i => i % 96 is >= 10 and < 86 && i / 96 is >= 10 and < 86 ? new Rgba32(250, 0, 250, 255) : new Rgba32(0, 0, 0, 0))])).GetAwaiter().GetResult();
            // The orb's kind is marked as having no model anywhere on the disc (as the levels' controllers are): a symbol.
            File.WriteAllText(Path.Combine(iconFolder, Spyro.Editor.Core.Spyro2.Spyro2ModelPictures.FileName(Spyro.Editor.Core.Spyro2.Spyro2ModelPictures.KeyFor(0x0C1, 0, 0, gem: false)) + ".none"), "no model");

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
            Check(list.Items.Select(i => i?.ToString()).SequenceEqual(["Spyro's start  (start)", "Red gem  (gem)", "Orb  (orb)", "Rhynoc of Glimmer  (enemy)"]), "The Objects list is sorted by kind: Spyro's start, gems, orbs, … enemies.");
            // The game's pictures: the red gem's stands in for its marker in the view, beside its row and in the Selected box;
            // the kinds without one keep their markers.
            Wait(() => window.Spyro2IconsPendingForTesting == 0 && window.Spyro2IconsReadyForTesting == 2);
            Check(window.Spyro2IconForTesting(view.Mobys.First(m => m.Label == "Red gem")) != null && view.Mobys.Where(m => m.Label is not "Red gem" and not "Orb").All(m => window.Spyro2IconForTesting(m) == null),
                "The red gem's picture (from the project's cache) is its marker's; the kinds whose picture isn't made keep their coloured markers.");
            Check(window.Spyro2IconForTesting(view.Mobys.First(m => m.Label == "Orb")) is { } symbol && symbol.PixelSize.Width == 96,
                "A kind with no model anywhere on the disc gets a symbol instead of a dot.");
            int drawnPicture = PixelsOf(view, 250, 0, 250);
            Check(drawnPicture > 40, $"The view draws the red gem as its picture ({drawnPicture} of its pixels on screen).");
            var batched = view.TerrainBatchStatsForTesting;
            Check(view.BatchAuthoredTerrain && batched.BatchedFaces == 16 && batched.Batches == 1 && batched.SeparateFaces == 0 && PixelsOf(view, 40, 150, 50, 60) > 1000,
                $"Spyro 2's ground is drawn in one batch with its pictures ({batched.BatchedFaces} faces in {batched.Batches} batch, {batched.SeparateFaces} one by one).");
            // Ground that reaches behind the camera is cut there, not left out: the lowest part of the view shows ground, no sky.
            {
                var mode = Get<Spyro.Editor.App.Views.ViewportViewMode>(view, "_viewMode");
                var ground = view.Geometry!.Polygons;
                double gx = ground.Average(p => p.Points.Average(q => q.X)), gy = ground.Average(p => p.Points.Average(q => q.Y)), gz = ground.Average(p => p.ZValues.Average());
                view.SetFlyGameCameraForTesting(gx + 7, gy + 5, gz + 60, 0.4, -0.3);
                int near = PixelsOf(view, 40, 150, 50, 60);
                Check(view.NearGroundFacesForTesting > 0 && near > 0.3 * view.Bounds.Width * view.Bounds.Height,
                    $"The ground under a low camera is drawn, cut at the camera ({view.NearGroundFacesForTesting} faces, {near} pixels of ground in a view of {view.Bounds.Width:0} x {view.Bounds.Height:0}).");
                view.SetViewMode(mode); view.RefreshFlyCameraForLoadedLevel();
            }
            Pump();
            // The list is under the Add and Random cards (as Spyro the Dragon's): scrolled into sight, its rows are drawn.
            var panelScroller = list.GetVisualAncestors().OfType<ScrollViewer>().First();
            panelScroller.Offset = new Avalonia.Vector(0, panelScroller.Extent.Height);
            int Pictures() { window.UpdateLayout(); Pump(); return list.GetVisualDescendants().OfType<Avalonia.Controls.Image>().Count(i => i.IsVisible && i.Source != null); }
            try { Wait(() => Pictures() == 2, 5); } catch (TimeoutException) { }
            int listPictures = Pictures();
            Check(listPictures == 2, $"The Objects list shows the red gem's picture and the orb's symbol beside their names ({listPictures}).");
            list.SelectedIndex = 1; Pump();
            Check(Find<Avalonia.Controls.Image>(window, "Spyro2SelectedPicture") is { IsVisible: true, Source: not null } && Find<TextBlock>(window, "Spyro2SelectedName").Text == "Red gem",
                "The Selected box shows the red gem's picture beside its name.");
            list.SelectedIndex = 2; Pump();
            Check(Find<TextBlock>(window, "Spyro2SelectedName").Text == "Orb", "Choosing an object in the list shows it in the Selected box.");
            Check(Find<StackPanel>(window, "Spyro2SelectedLines").Children.OfType<TextBlock>().Any(t => t.Text!.Contains("class 0x0C1")), "Selected names the object's class.");
            Check(Find<StackPanel>(window, "Spyro2LinksPanel").Children.Count >= 2 && Find<StackPanel>(window, "Spyro2GamePanel").Children.OfType<TextBlock>().Any(t => t.Text!.Contains("3 levels in 2 homeworlds")),
                "Links and Game describe the level and the game.");
            if (shots != null) { Directory.CreateDirectory(shots); Snapshot(window, Path.Combine(shots, "spyro2-tab-level.png")); }

            // Look › Music lists Spyro 2's songs and Spyro the Dragon's under a heading each; Spyro the Dragon's are greyed,
            // saying why, until its disc is open.
            var songRows = window.Spyro2SongChoices(Spyro.Editor.Core.Spyro2.Spyro2Levels.All[1]);
            Check(songRows.Count == 3 + 38 + 48 + 34 && songRows[0].Text == "Spyro 2: Ripto's Rage!" && songRows[39].Text == "Spyro the Dragon" &&
                songRows.Skip(1).Take(38).All(r => r.Song != null && r.Unavailable == null) && songRows.Skip(40).Take(48).Select(r => r.Spyro1Track).SequenceEqual(Enumerable.Range(0, 48).Select(t => (int?)t))
                && songRows[88].Text == "Spyro: Year of the Dragon" && songRows.Skip(89).Select(r => r.Spyro1Track).SequenceEqual(Spyro.Editor.Core.Music.YearOfTheDragonDisc.LevelSongs.Select(y => (int?)y.TrackId)),
                "Spyro 2's song list has its 38 songs, Spyro the Dragon's 48 and Year of the Dragon's 34 under a heading each.");
            Check(songRows.Skip(40).Take(48).All(r => r.Unavailable?.Contains("Spyro the Dragon (USA) disc", StringComparison.Ordinal) == true) && songRows[42].Text.StartsWith("Stone Hill (Spyro the Dragon)  (2:10)", StringComparison.Ordinal),
                "Without Spyro the Dragon's disc its songs are greyed, saying the disc is needed (each with its length).");
            bool yotdDiscHere = window.GetType().GetMethod("RandomLevelYearOfTheDragonDisc", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(window, null) is string { Length: > 0 };
            Check(yotdDiscHere || songRows.Skip(89).All(r => r.Unavailable?.Contains("Year of the Dragon disc", StringComparison.Ordinal) == true) && songRows[90].Text.StartsWith("Sunrise Spring (Year of the Dragon)  (", StringComparison.Ordinal),
                "Without the Year of the Dragon disc its songs are greyed, saying where to choose it (each with its length).");
            var songPanel = new StackPanel();
            Invoke(window, "AddSpyro2SongControls", songPanel, Spyro.Editor.Core.Spyro2.Spyro2Levels.All[1]);
            var songList = songPanel.Children.OfType<ComboBox>().Single();
            var songItems = songList.Items.OfType<ComboBoxItem>().ToList();
            Check(songItems.Count == 88 + 1 + 34 && !songItems[88].IsEnabled && !songItems[0].IsEnabled && songItems[2].IsEnabled && !songItems[39].IsEnabled && !songItems[42].IsEnabled && songList.SelectedIndex == 2,
                "In the list the headings and the greyed songs can't be chosen; Glimmer's own song is chosen.");

            // Search: a level's name opens it; an object's name finds it.
            var search = Find<TextBox>(window, "Spyro2SearchBox");
            search.Text = "autumn";
            search.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });
            Wait(() => window.Spyro2LevelForTesting?.Index == 2);
            Check(view.Mobys.Any(m => m.Label == "Rhynoc of Autumn Plains"), "Searching a level's name opens it.");
            search.Text = "orb";
            search.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter }); Pump();
            Check(Find<TextBlock>(window, "Spyro2SelectedName").Text == "Orb" && window.Spyro2LevelForTesting?.Index == 2, "Searching an object's name finds it in the open level.");

            // The random buttons never look dead: Create › Random Level Here… on a homeworld goes on (a homeworld takes a random
            // level with all its doorways), here to the disc this made-up game lacks; Ground from Spyro the Dragon… on a
            // homeworld says why in a window and offers the nearest level that can take one (Cancel stays; taking it opens
            // that level and goes on, here to the disc).
            var notices = new List<string>();
            int answer = 1;
            MainWindow.Spyro2NoticeAnswerForTesting = (heading, text, buttons) => { notices.Add($"{heading}|{text}|{string.Join("/", buttons)}"); return answer; };
            Find<Button>(window, "Spyro2NavigatorLevel_0").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Wait(() => window.Spyro2LevelForTesting?.Index == 0);
            var createItems = ((MenuFlyout)Find<Button>(window, "Spyro2CreateMenu").Flyout!).Items.OfType<MenuItem>().ToList();
            var randomHere = createItems.Single(i => (i.Header as string) == "Random Level…");
            randomHere.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)); Pump();
            Check(notices.Count == 1 && notices[0].Contains("Open your Spyro 2: Ripto's Rage! disc first", StringComparison.Ordinal) && window.Spyro2LevelForTesting?.Index == 0,
                "Random Level Here on a homeworld goes on in Summer Forest (a random level keeps its doorways), here to the disc: " + string.Join(" ; ", notices));
            var groundFromSpyro1 = createItems.Single(i => (i.Header as string) == "New Level from Spyro the Dragon…");
            groundFromSpyro1.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)); Pump();
            Check(notices.Count == 2 && notices[1].StartsWith("Summer Forest can't take a new ground|Summer Forest is a homeworld") && notices[1].EndsWith("|Open Glimmer/Cancel") && window.Spyro2LevelForTesting?.Index == 0,
                "Ground from Spyro the Dragon on a homeworld says why in a window and offers its nearest level (Glimmer); Cancel keeps Summer Forest: " + string.Join(" ; ", notices));
            answer = 0;
            groundFromSpyro1.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Wait(() => notices.Count == 4);
            Check(window.Spyro2LevelForTesting?.Index == 1 && notices[3].Contains("Open your Spyro 2: Ripto's Rage! disc first", StringComparison.Ordinal),
                "Taking the offer opens Glimmer and goes on (this made-up game has no disc, which the next window says): " + notices[^1]);
            MainWindow.Spyro2NoticeAnswerForTesting = null;
            // Spyro the Dragon's object library is not read before its disc is chosen, and nothing fails unseen.
            bool unobserved = false;
            EventHandler<UnobservedTaskExceptionEventArgs> watch = (_, e) => { if (e.Exception.ToString().Contains("disc image first", StringComparison.Ordinal)) unobserved = true; };
            TaskScheduler.UnobservedTaskException += watch;
            var library = (Task)Invoke(window, "EnsureUniversalCatalogAsync")!;
            Check(library.IsFaulted && library.Exception!.GetBaseException() is FileNotFoundException && Get<object?>(window, "_universalCatalogLoad") == null,
                "Without Spyro the Dragon's disc its object library is not read (nothing is started; the caller hears why).");
            library = null!;
            GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
            TaskScheduler.UnobservedTaskException -= watch;
            Check(!unobserved, "No unobserved background failure is left behind.");
            Find<Button>(window, "Spyro2NavigatorLevel_2").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Wait(() => window.Spyro2LevelForTesting?.Index == 2);
            int loadsBeforeSwitch = game.Loads;

            // Back to Spyro the Dragon: its level untouched, its shortcuts its own again.
            tab1.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
            Check(window.EditorGameForTesting == EditorGame.Spyro1 && Get<Control>(window, "_spyro1Root").IsVisible && !Get<Control>(window, "_spyro2Root").IsVisible,
                "Spyro the Dragon's tab brings its panel back.");
            Check(window.FreshSceneForTesting?.Name == "Spyro One Level", "Spyro the Dragon's open level is as it was.");
            var findAgain = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.K, KeyModifiers = KeyModifiers.Meta };
            window.RaiseEvent(findAgain); Pump();
            Check(findAgain.Handled && Get<TextBox>(window, "_commandSearchBox").IsFocused, "⌘K on Spyro the Dragon's tab goes to its own search.");
            tab2.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
            Check(window.Spyro2LevelForTesting?.Index == 2 && view.Mobys.Count == 4 && game.Loads == loadsBeforeSwitch, "Spyro 2's open level is kept while the other game is shown (not loaded again).");

            // Changing Glimmer: move, turn, a gem's value (the gem line and Create BIN keep the level's total), a copy,
            // removing and putting back, Spyro's start; kept in the project as they are made; Create BIN.
            Find<Button>(window, "Spyro2NavigatorLevel_1").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Wait(() => window.Spyro2LevelForTesting?.Index == 1);
            Moby Marker(string label) => view.Mobys.First(m => m.Label == label);
            window.MoveSpyro2Object(Marker("Red gem"), 100, 50, 0); Pump();
            var edits = window.Spyro2EditsForTesting.Find(1)!;
            // (Its height: as its class stands over the floor, 528 here: ObjectGrounding.Follow.)
            Check(Marker("Red gem").Position is { X: 300, Y: 250, Z: >= 528 } at && edits.Find(0)!.Position == at, "Dragging moves a gem over the ground and records it.");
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
            Check(edits.Find(1)!.Removed && Marker("Orb").IsRemoved && Find<ListBox>(window, "Spyro2ObjectList").Items.Last()?.ToString() == "Orb  (removed)",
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
            Check(saved.Find(1)?.Find(0)?.Position is { X: 300, Y: 250, Z: >= 528 } && saved.Find(1)?.Find(2)?.Heading == 192 && saved.Find(1)?.Start != null,
                "Drags are kept too, at the latest when Create BIN runs.");
            if (shots != null) { tabs.SelectedIndex = 1; Pump(); Snapshot(window, Path.Combine(shots, "spyro2-tab-editing.png")); }
            window.MoveSpyro2Object(view.Mobys.First(m => m.Label == "Orb"), 0, 30, 0); Pump();
            window.Close(); Pump();
            Check(Spyro.Editor.Core.Spyro2.Spyro2Edits.Read(editsFile).Find(1)?.Find(1)?.Position is { X: 500, Y: 330, Z: >= 520 }, "A drag just before closing the window is kept.");

            // The editor opened again shows the level with the changes.
            window = new MainWindow(); window.Show(); Pump();
            window.SelectEditorGame(EditorGame.Spyro2); Pump();
            Find<Button>(window, "Spyro2NavigatorLevel_1").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Wait(() => window.Spyro2LevelForTesting?.Index == 1);
            view = Find<EditorViewport>(window, "Spyro2Viewport");
            Check(view.Mobys.First(m => m.Label == "Red gem").Position is { X: 300, Y: 250, Z: >= 528 } && view.Mobys.First(m => m.Label == "Rhynoc of Glimmer").YawByte == 192,
                "Opened again, the level shows your changes.");
            tab1 = Find<Button>(window, "GameTabSpyro1"); tab2 = Find<Button>(window, "GameTabSpyro2");
            menu = Find<Button>(window, "Spyro2Menu");
            open = ((MenuFlyout)menu.Flyout!).Items.OfType<MenuItem>().Single(i => (i.Header as string) == "Open Game…");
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
                var worlds = ShellRows.Worlds(rows);
                int levels = ShellRows.Levels(rows).Count(b => b.Name?.StartsWith("Spyro2NavigatorLevel_") == true);
                Check(window.Spyro2LevelForTesting == null && view.Geometry == null && view.Mobys.Count == 0 && Find<TextBlock>(window, "Spyro2LevelTitle").Text == "",
                    "Another disc leaves nothing of the last one in the view.");
                Check(worlds.SequenceEqual(["Summer Forest", "Autumn Plains", "Winter Tundra"]) && levels == 29, $"Your disc's 29 levels under its three homeworlds ({levels}: {string.Join(", ", worlds)}).");
                Console.WriteLine("disc levels: " + string.Join(", ", ShellRows.Levels(rows).Select(b => b.Name![21..])));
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
                    var renamedLevel = Find<Button>(window, "Spyro2NavigatorLevel_1");
                    Check(window.Spyro2EditsForTesting.Find(1)?.Look?.Name == "Shimmer Hollow" && Find<TextBlock>(window, "Spyro2LevelTitle").Text == "Shimmer Hollow" &&
                        renamedLevel.GetLogicalDescendants().OfType<TextBlock>().Any(t => t.Text == "Shimmer Hollow") &&
                        ToolTip.GetTip(renamedLevel) is string originalName && originalName.Contains("The game calls it Glimmer."),
                        "Renaming a level shows the new name in Your game and keeps the original name in its tooltip.");
                    tabs.SelectedIndex = 2; Pump();
                    var songBox = Find<ComboBox>(window, "Spyro2Song");
                    int zephyr = Spyro.Editor.Core.Spyro2.Spyro2Look.Songs.ToList().FindIndex(x => x.Levels.Contains(13));
                    songBox.SelectedIndex = zephyr + 1; Pump();   // after the "Spyro 2: Ripto's Rage!" heading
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
                    // Then filled with random objects, and playing another of Spyro 2's songs, as the window asks.
                    int otherSong = Spyro.Editor.Core.Spyro2.Spyro2Look.Songs.First(t => t.Number != Spyro.Editor.Core.Spyro2.Spyro2Music.ReleaseLevelSongs[1]).Number;
                    window.Spyro2GroundChoiceForTesting = () => new(new Spyro.Editor.Core.Generation.RandomLevelOptions { Seed = 1234, Style = Spyro.Editor.Core.Generation.LevelStyle.Valley, Size = Spyro.Editor.Core.Generation.LevelSize.Small, Theme = "artisans" },
                        null, Spyro.Editor.Core.Spyro2.Spyro2ObjectsOnNewGround.KeepStanding, FillIn: true, Song: otherSong);
                    var groundTask = window.NewSpyro2GroundAsync(random: true); Wait(() => groundTask.IsCompleted, 900);
                    Wait(() => window.Spyro2ShownForTesting?.Scene.Surfaces.Count != releaseFaces, 300);
                    var fresh = window.Spyro2EditsForTesting.Find(1)?.NewGround;
                    int shownFaces = window.Spyro2ShownForTesting!.Scene.Surfaces.Count;
                    Console.WriteLine("new ground: " + Find<TextBlock>(window, "Spyro2Status").Text);
                    Check(fresh != null && fresh.Faces > 500 && shownFaces != releaseFaces && shownFaces >= fresh.Faces * 0.9, $"Random Level Here gives Glimmer a new ground, shown in the view ({releaseFaces} → {shownFaces} faces, {fresh?.Faces} compiled).");
                    // With the Spyro 2 disc the games' own trees stand on it (Summer Forest's in an Artisans look).
                    Check(Find<TextBlock>(window, "Spyro2Status").Text!.Contains("trees of Summer Forest", StringComparison.Ordinal), "The new ground's trees are Spyro 2's own (Summer Forest's).");
                    string filledStatus = Find<TextBlock>(window, "Spyro2Status").Text ?? "";
                    Check(filledStatus.Contains(" Random objects: ", StringComparison.Ordinal) && filledStatus.Contains("add up to 400", StringComparison.OrdinalIgnoreCase)
                        && Spyro.Editor.Core.Spyro2.Spyro2LookEditing.SongOf(window.Spyro2EditsForTesting, Spyro.Editor.Core.Spyro2.Spyro2Levels.All[1]) == otherSong,
                        "Then filled with random objects (its gems still 400), playing the song asked for.");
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

                        // Both games (with both discs): a random ground in Glimmer's place in Crystal Glacier's look (its
                        // textures brought in, its sky where Glimmer has the memory for it), then Random Objects with
                        // Spyro the Dragon's kinds in Glimmer's groups; built, the made Glimmer still holds 400.
                        tabs.SelectedIndex = 1; Pump();
                        foreach (var row in window.Spyro2RowsForTesting.Where(r => r.Spyro1Id != null).ToList()) window.Spyro2EditsForTesting.Find(1)?.FromSpyro1?.Remove(row.Spyro1Id!.Value);
                        window.Spyro2GroundChoiceForTesting = () => new(new Spyro.Editor.Core.Generation.RandomLevelOptions { Seed = 4321, Style = Spyro.Editor.Core.Generation.LevelStyle.Valley, Size = Spyro.Editor.Core.Generation.LevelSize.Small, Theme = "spyro2:crystalglacier" },
                            null, Spyro.Editor.Core.Spyro2.Spyro2ObjectsOnNewGround.KeepStanding);
                        var lookTask = window.NewSpyro2GroundAsync(random: true); Wait(() => lookTask.IsCompleted, 1200);
                        string lookStatus = Find<TextBlock>(window, "Spyro2Status").Text ?? "";
                        Console.WriteLine("new ground in Crystal Glacier's look: " + lookStatus);
                        var crystal = window.Spyro2EditsForTesting.Find(1)?.NewGround;
                        Check(crystal is { Pictures.Count: > 0 } && lookStatus.Contains("In the style of Spyro 2's Crystal Glacier", StringComparison.Ordinal),
                            "Random Level Here in Crystal Glacier's look gives Glimmer a new ground with Crystal Glacier's textures brought in.");
                        Check(window.Spyro2EditsForTesting.Find(1)?.Look?.SkyFrom == Spyro.Editor.Core.Spyro2.Spyro2Levels.Find("Crystal Glacier").Index || lookStatus.Contains("keeps its own sky", StringComparison.Ordinal),
                            "It takes Crystal Glacier's sky, or says why it keeps its own.");
                        window.Spyro2GroundChoiceForTesting = null;
                        window.Spyro2ScatterChoiceForTesting = () => new Spyro.Editor.Core.Spyro2.Spyro2ScatterOptions { Seed = 12, Spyro1 = [] };
                        var bothTask = window.Spyro2RandomObjectsAsync(); Wait(() => bothTask.IsCompleted, 1200);
                        string bothStatus = Find<TextBlock>(window, "Spyro2Status").Text ?? "";
                        Console.WriteLine("random objects from both games: " + bothStatus);
                        var bothResult = window.LastSpyro2ScatterForTesting;
                        int fromSpyro1 = window.Spyro2EditsForTesting.Find(1)?.FromSpyro1?.Objects.Count(o => o.Random == true) ?? 0;
                        Check(bothResult is { Brought.Count: > 0 } && fromSpyro1 == bothResult.Brought.Count && bothStatus.Contains("From Spyro the Dragon", StringComparison.Ordinal),
                            $"Random Objects from both games brings Spyro the Dragon's objects into Glimmer's groups ({fromSpyro1}).");
                        window.Spyro2ScatterChoiceForTesting = null;
                        var bothBuild = window.CreateSpyro2BinAsync(); Wait(() => bothBuild.IsCompleted, 900);
                        Console.WriteLine("built with both games' objects: " + Find<TextBlock>(window, "Spyro2Status").Text);
                        string bothBin = Path.ChangeExtension(window.Spyro2LastCueForTesting!, ".bin");
                        var bothDisc = (Spyro.Editor.Core.Spyro2.Spyro2Disc)typeof(Spyro.Editor.Core.Spyro2.Spyro2Disc)
                            .GetConstructor(BindingFlags.NonPublic | BindingFlags.Instance, [typeof(string), typeof(bool)])!.Invoke([bothBin, false]);
                        var bothLevel = Spyro.Editor.Core.Spyro2.Spyro2LevelData.Parse(glimmer, bothDisc.WadEntry(glimmer.DataEntry));
                        // Spyro the Dragon's gems and chests are classes of their own after the level's: each holds its gems in +0x50.
                        var exportedObjects = window.Spyro2EditsForTesting.Find(1)?.FromSpyro1;
                        int ownGems = bothLevel.Objects.Sum(o => o.Gems), theirGems = BroughtGems(bothLevel, exportedObjects);
                        Check(ownGems + theirGems == 400, $"The made game's Glimmer still holds 400 gems' worth: {ownGems} in its own, {theirGems} in Spyro the Dragon's gems and chests.");
                        if (shots != null) File.WriteAllText(Path.Combine(shots, "spyro2-both-games-edits.json"), window.Spyro2EditsForTesting.ToJson());
                        File.Delete(bothBin);

                        // Look › Music with Spyro the Dragon's disc open: its Stone Hill song for Glimmer; built, Glimmer's
                        // song-table entry plays it from after the release image's end, copied there.
                        Invoke(window, "RefreshSpyro2Panels"); tabs.SelectedIndex = 2; Pump();
                        Find<ComboBox>(window, "Spyro2Song").SelectedIndex = 1 + 38 + 1 + 2; Pump();   // Spyro the Dragon's heading, then its track 2
                        Check(window.Spyro2EditsForTesting.Find(1)?.Look?.Spyro1Song == 2 && Spyro.Editor.Core.Spyro2.Spyro2Edits.Read(Path.Combine(root, "_local", "spyro2", "spyro2-edits.json")).Find(1)?.Look?.Spyro1Song == 2,
                            "Choosing Spyro the Dragon's Stone Hill song for Glimmer records it in the project: " + Find<TextBlock>(window, "Spyro2Status").Text);
                        if (shots != null) Snapshot(window, Path.Combine(shots, "spyro2-look-spyro1-song.png"));
                        var songBuild = window.CreateSpyro2BinAsync(); Wait(() => songBuild.IsCompleted, 900);
                        Console.WriteLine("built with Spyro the Dragon's song: " + Find<TextBlock>(window, "Spyro2Status").Text);
                        string songBin = Path.ChangeExtension(window.Spyro2LastCueForTesting!, ".bin");
                        var songDisc = (Spyro.Editor.Core.Spyro2.Spyro2Disc)typeof(Spyro.Editor.Core.Spyro2.Spyro2Disc)
                            .GetConstructor(BindingFlags.NonPublic | BindingFlags.Instance, [typeof(string), typeof(bool)])!.Invoke([songBin, false]);
                        byte[] songExe = songDisc.Executable();
                        int entry = Spyro.Editor.Core.Spyro2.Spyro2Music.LevelSongs(songExe)[1];
                        int songStart = System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(songExe.AsSpan(Spyro.Editor.Core.Spyro2.Spyro2Names.Offset(Spyro.Editor.Core.Spyro2.Spyro2Music.SongTableAddress) + 8 * entry));
                        Check(new FileInfo(songBin).Length > 240379L * 2352 && songStart + 90000 >= 240379 && songStart + 90000 < new FileInfo(songBin).Length / 2352,
                            $"The made game plays Glimmer's song from entry {entry}, after the release image's end (sector {songStart + 90000:N0}), and the image grew to {new FileInfo(songBin).Length / 2352:N0} sectors.");
                        File.Delete(songBin);
                    }
                }
            }

            // Both games in the random windows (no disc needed): Spyro the Dragon's Random Level and Random objects, the
            // Spyro 2 tab's Random Level Here and Random Objects all offer both games, by name, with a line saying what
            // that draws on.
            {
                bool spyro2Here = spyro2Disc != null;
                var randomLevel = (Task)Invoke(window, "ShowRandomLevelDialogAsync", false)!;
                Wait(() => window.OwnedWindows.Any(w => w.Name == "RandomLevelDialog"), 60);
                var levelDialog = window.OwnedWindows.First(w => w.Name == "RandomLevelDialog"); Pump();
                var lookItems = Find<ComboBox>(levelDialog, "RandomLevelLook").ItemsSource!.Cast<ComboBoxItem>().ToList();
                string Label(ComboBoxItem i) => i.Content?.ToString()?.Trim() ?? "";
                Check(lookItems.Any(i => Label(i) == "Surprise me from both games") && lookItems.Any(i => Label(i).StartsWith("Mix both games", StringComparison.Ordinal))
                    && lookItems.Any(i => !i.IsEnabled && Label(i).StartsWith("Spyro 2: Ripto's Rage!", StringComparison.Ordinal)) && lookItems.Any(i => !i.IsEnabled && Label(i) == "Spyro the Dragon"),
                    "Random Level's \"In the style of\" offers both games, grouped by game, and Mix both games.");
                var spyro2Looks = lookItems.SkipWhile(i => !Label(i).StartsWith("Spyro 2: Ripto's Rage!", StringComparison.Ordinal)).Skip(2)
                    .TakeWhile(i => !Label(i).StartsWith("Spyro: Year of the Dragon", StringComparison.Ordinal)).ToList();
                Check(spyro2Looks.Count == 22 && spyro2Looks.Any(i => Label(i) == "Glimmer (Spyro 2)") && spyro2Looks.All(i => i.IsEnabled == spyro2Here),
                    $"It lists Spyro 2's 22 levels ({(spyro2Here ? "to choose" : "greyed out until the Spyro 2 disc is chosen")}).");
                Check(Find<TextBlock>(levelDialog, "RandomLevelLookNote").Text!.StartsWith(MainWindow.BothGamesLookNote + " " + MainWindow.AllGamesLookNote, StringComparison.Ordinal),
                    "A line under it says what both games and all three games draw on.");
                // All three games: Year of the Dragon's levels under their own heading (greyed out, with where to choose the
                // disc, until it is chosen), "Surprise me from all three games" and "Mix all three games".
                bool yotdHere = window.GetType().GetMethod("RandomLevelYearOfTheDragonDisc", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(window, null) is string { Length: > 0 };
                var yotdLooks = lookItems.SkipWhile(i => !Label(i).StartsWith("Spyro: Year of the Dragon", StringComparison.Ordinal)).Skip(2).ToList();
                Check(lookItems.Any(i => Label(i) == "Surprise me from all three games") && lookItems.Any(i => Label(i).StartsWith("Mix all three games", StringComparison.Ordinal))
                    && lookItems.Any(i => Label(i) == "Surprise me from Year of the Dragon" && i.IsEnabled == yotdHere)
                    && yotdLooks.Count == 28 && yotdLooks.Any(i => Label(i) == "Sunny Villa (Year of the Dragon)") && yotdLooks.All(i => i.IsEnabled == yotdHere)
                    && (yotdHere || Find<TextBlock>(levelDialog, "RandomLevelLookNote").Text!.EndsWith(MainWindow.NoYearOfTheDragonLookNote, StringComparison.Ordinal)),
                    $"It lists Year of the Dragon's 28 levels and all three games' choices ({(yotdHere ? "to choose" : "greyed out, saying where to choose the Year of the Dragon disc")}).");
                // Kind of level: Year of the Dragon's kinds under their own heading, and all three games' kinds first; the
                // look all three games' where another game's looks can be had.
                var kindBox = Find<ComboBox>(levelDialog, "RandomLevelKind");
                var kindItems = kindBox.ItemsSource!.Cast<ComboBoxItem>().ToList();
                var yotdKinds = kindItems.SkipWhile(i => Label(i) != "Spyro: Year of the Dragon").Skip(1).Select(Label).ToList();
                var lookBox = Find<ComboBox>(levelDialog, "RandomLevelLook");
                Check(kindItems.Any(i => !i.IsEnabled && Label(i) == "Spyro: Year of the Dragon") && yotdKinds.Count == 3 && yotdKinds.All(k => k.Contains("(like ", StringComparison.Ordinal))
                    && Label(kindItems[kindBox.SelectedIndex]) == "Surprise me from all three games' kinds" && kindItems.Any(i => Label(i) == "Surprise me from Year of the Dragon's kinds")
                    && Label(lookItems[lookBox.SelectedIndex]) == (spyro2Here || yotdHere ? "Surprise me from all three games" : "Surprise me (Spyro the Dragon's looks)")
                    && ToolTip.GetTip(lookBox)?.ToString()?.Contains("Year of the Dragon's", StringComparison.Ordinal) == true,
                    $"Kind of level lists Year of the Dragon's kinds under its own heading ({string.Join("; ", yotdKinds)}); a new level is left to all three games' kinds and looks.");
                // Its Music: Spyro the Dragon's own tracks, Spyro 2's 38 songs and the other games' under a heading each; one
                // that can't come in (its disc not chosen, both free song places taken, a level of your own) greyed with why.
                var levelMusic = window.LastRandomLevelMusicRowsForTesting ?? [];
                Check(levelMusic.Count(r => r.Heading) == 4 && levelMusic.Count(r => Spyro.Editor.Core.Music.MusicTrackCatalog.IsSpyro2(r.Track ?? -1)) == 38
                    && levelMusic.Count(r => Spyro.Editor.Core.Music.MusicTrackCatalog.IsYearOfTheDragon(r.Track ?? -1)) == 34
                    && levelMusic.Where(r => Spyro.Editor.Core.Music.MusicTrackCatalog.IsSpyro2(r.Track ?? -1)).All(r => r.Unavailable == null || r.Unavailable.Length > 10)
                    && Find<ComboBox>(levelDialog, "RandomLevelMusic").Items.OfType<ComboBoxItem>().All(i => i.Tag is MainWindow.RandomMusicRow r && i.IsEnabled == (!r.Heading && r.Unavailable == null)),
                    $"Random Level's Music has Spyro the Dragon's tracks, Spyro 2's 38 songs, Year of the Dragon's 34 and the other games' under a heading each ({levelMusic.Count(r => r.Unavailable != null)} greyed: {levelMusic.FirstOrDefault(r => r.Unavailable != null)?.Unavailable}).");
                if (shots != null) File.WriteAllLines(Path.Combine(shots, "random-level-music-list.txt"), levelMusic.Select(MusicRowLine));
                if (shots != null) Snapshot(levelDialog, Path.Combine(shots, "random-level-both-games.png"));
                levelDialog.Close(); Wait(() => randomLevel.IsCompleted, 60);
                var from = Get<ComboBox>(window, "_randomObjectsFrom");
                Check(from.ItemsSource!.Cast<string>().SequenceEqual(["This game: Spyro the Dragon's objects", "Both games: Spyro the Dragon's and Spyro 2's", "All three games: Year of the Dragon's too"]) && from.SelectedIndex == 0,
                    "Random objects has \"Objects from: this game / both games\" (this game unless asked).");
                Check(window.GetLogicalDescendants().OfType<TextBlock>().Any(t => t.Name == "RandomObjectsFromNote" && t.Text == MainWindow.BothGamesObjectsNote + " " + MainWindow.AllGamesObjectsNote)
                    && Get<NumericUpDown>(window, "_randomObjectsOrbs").Value == 0 && Get<NumericUpDown>(window, "_randomObjectsYotdEggs").Value == 0,
                    "With a line on what both games draws on, and Spyro 2 orbs and Year of the Dragon eggs to ask for (none unless asked).");
                var glimmerLevel = Spyro.Editor.Core.Spyro2.Spyro2Levels.Find("Glimmer");
                var groundDialogTask = (Task)Invoke(window, "ShowSpyro2GroundDialogAsync", true, glimmerLevel)!;
                Wait(() => window.OwnedWindows.Any(w => w.Name == "Spyro2GroundDialog"), 60);
                var groundDialog = window.OwnedWindows.First(w => w.Name == "Spyro2GroundDialog"); Pump();
                var groundItems = Find<ComboBox>(groundDialog, "Spyro2GroundLook").ItemsSource!.Cast<ComboBoxItem>().ToList();
                Check(groundItems.Any(i => Label(i).StartsWith("Mix both games", StringComparison.Ordinal)) && groundItems.Any(i => Label(i).StartsWith("Like Glimmer (this level", StringComparison.Ordinal))
                    && groundItems.Any(i => Label(i) == "Like Crystal Glacier (Spyro 2)")
                    && groundItems.Any(i => Label(i) == "Like Artisans") && Find<TextBlock>(groundDialog, "Spyro2GroundLookNote").Text!.StartsWith("Both games:", StringComparison.Ordinal),
                    "The Spyro 2 tab's Random Level Here offers both games' looks (Glimmer's own marked), Mix both games, and the line on what it draws on.");
                // It is Spyro the Dragon's Random Level window, in Glimmer's place: the same choices by the same names,
                // what Spyro 2 can't do yet greyed out (with why in its tip), its objects kept or taken out, then filled.
                string[] same = ["Makes", "Kind", "Layout", "Look", "Size", "Difficulty", "Caves", "Charge", "Glides", "Hazards", "Bridges", "Secrets", "Rivers", "Houses", "Walls", "Cuts",
                    "Liquid", "GameTextures", "Painted", "OwnPictures", "Scenery", "GameSky", "PaintedSky", "Music", "Map", "Summary", "Name", "Seed", "Generate", "Rebuild", "Place", "FillIn", "Make"];
                var named = groundDialog.GetLogicalDescendants().OfType<Control>().Where(c => c.Name?.StartsWith("Spyro2Ground", StringComparison.Ordinal) == true).Select(c => c.Name!["Spyro2Ground".Length..]).ToHashSet();
                var missing = same.Where(x => !named.Contains(x)).ToList();
                var makes = Find<ComboBox>(groundDialog, "Spyro2GroundMakes").ItemsSource!.Cast<ComboBoxItem>().ToList();
                var sizes = Find<ComboBox>(groundDialog, "Spyro2GroundSize").ItemsSource!.Cast<ComboBoxItem>().ToList();
                bool greyed = makes.Count == 2 && !makes[1].IsEnabled && ToolTip.GetTip(makes[1]) is string why1 && why1.StartsWith("Spyro 2: open a homeworld", StringComparison.Ordinal)
                    && sizes.Count == 3 && !sizes[2].IsEnabled && !Find<RadioButton>(groundDialog, "Spyro2GroundPainted").IsEnabled && !Find<RadioButton>(groundDialog, "Spyro2GroundPaintedSky").IsEnabled
                    && !Find<Button>(groundDialog, "Spyro2GroundOwnPictures").IsEnabled && Find<RadioButton>(groundDialog, "Spyro2GroundOwnSky").IsVisible;
                Check(missing.Count == 0 && greyed && Find<CheckBox>(groundDialog, "Spyro2GroundCaves").IsThreeState
                    && Find<ComboBox>(groundDialog, "Spyro2GroundMusic").ItemCount == 2 + 3 + Spyro.Editor.Core.Spyro2.Spyro2Look.Songs.Count + 48 + 34,
                    "The Spyro 2 tab's Random Level Here is Spyro the Dragon's Random Level window in Glimmer's place: every choice by the same name, Spyro 2's songs, what Spyro 2 can't do yet greyed out with why" +
                    (missing.Count > 0 ? " (missing: " + string.Join(", ", missing) + ")" : greyed ? "." : " (not greyed out as it should be)."));
                // Its Music lists Spyro 2's songs and Spyro the Dragon's 48 tracks under a heading each, Spyro the Dragon's
                // greyed with why when they can't come in (here: its disc not open).
                var groundMusic = window.LastRandomLevelMusicRowsForTesting ?? [];
                Check(groundMusic.Count(r => r.Spyro2Song != null) == 38 && groundMusic.Count(r => r.Track != null) == 48 + 34 && groundMusic.Count(r => r.Heading) == 3
                    && groundMusic.Where(r => r.Track != null).All(r => r.Unavailable == null || r.Unavailable.Length > 10)
                    && Find<ComboBox>(groundDialog, "Spyro2GroundMusic").Items.OfType<ComboBoxItem>().All(i => i.Tag is MainWindow.RandomMusicRow r && i.IsEnabled == (!r.Heading && r.Unavailable == null)),
                    $"Random Level Here's Music has Spyro 2's 38 songs, Spyro the Dragon's 48 and Year of the Dragon's 34 under a heading each ({groundMusic.Count(r => r.Track != null && r.Unavailable != null)} greyed: {groundMusic.FirstOrDefault(r => r.Unavailable != null)?.Unavailable}).");
                if (shots != null) File.WriteAllLines(Path.Combine(shots, "spyro2-random-level-here-music-list.txt"), groundMusic.Select(MusicRowLine));
                var groundObjects = Find<ComboBox>(groundDialog, "Spyro2GroundObjects");
                var groundFill = Find<CheckBox>(groundDialog, "Spyro2GroundFillIn");
                groundFill.IsChecked = true; groundObjects.SelectedIndex = 1; Pump();
                bool fillOff = groundFill.IsEnabled == false && groundFill.IsChecked == false;
                groundObjects.SelectedIndex = 0; Pump();
                Check(fillOff && groundFill.IsEnabled && groundObjects.ItemsSource!.Cast<string>().Count() == 2,
                    "Its objects are kept (moved onto the new ground) or taken out; \"then fill it with random objects\" is there unless they are all taken out.");
                // Its map and summary, made as the new ground will be.
                Wait(() => Find<Image>(groundDialog, "Spyro2GroundMap").Source != null || Find<TextBlock>(groundDialog, "Spyro2GroundSummary").Text!.StartsWith("This one could not", StringComparison.Ordinal), 180);
                string groundSummary = Find<TextBlock>(groundDialog, "Spyro2GroundSummary").Text ?? "";
                Console.WriteLine("Random Level Here preview: " + groundSummary);
                Check(Find<Image>(groundDialog, "Spyro2GroundMap").Source != null && groundSummary.Length > 20 && !groundSummary.StartsWith("This one could not", StringComparison.Ordinal),
                    "It shows a map and a summary of the new ground before it is made.");
                if (shots != null) Snapshot(groundDialog, Path.Combine(shots, "spyro2-random-level-both-games.png"));
                groundDialog.Close(); Wait(() => groundDialogTask.IsCompleted, 60);
                var scatterDialogTask = (Task)Invoke(window, "ShowSpyro2ScatterDialogAsync", glimmerLevel)!;
                Wait(() => window.OwnedWindows.Any(w => w.Name == "Spyro2ScatterDialog"), 60);
                var scatterDialog = window.OwnedWindows.First(w => w.Name == "Spyro2ScatterDialog"); Pump();
                Check(Find<ComboBox>(scatterDialog, "Spyro2ScatterFrom").ItemsSource!.Cast<string>().Count() == 3 && Find<TextBlock>(scatterDialog, "Spyro2ScatterFromNote").Text == MainWindow.Spyro2BothGamesObjectsNote + " " + MainWindow.Spyro2AllGamesObjectsNote,
                    "The Spyro 2 tab's Random Objects has \"Objects from: this game / both games\" with its line.");
                if (shots != null) Snapshot(scatterDialog, Path.Combine(shots, "spyro2-random-objects-both-games.png"));
                scatterDialog.Close(); Wait(() => scatterDialogTask.IsCompleted, 60);
            }

            // Create › Random Game…'s window: "Everything new" ticked by default (every ordinary level and the three
            // homeworlds, none keeping its own ground); unticked, the game is made as before.
            {
                async Task<MainWindow.Spyro2RandomGameRequest?> Ask(bool everythingNew)
                {
                    var asking = window.Spyro2RandomGameWindowForTestingAsync();
                    Wait(() => window.OwnedWindows.Any(w => w.Name == "Spyro2RandomGameDialog"), 60);
                    var rg = window.OwnedWindows.First(w => w.Name == "Spyro2RandomGameDialog"); Pump();
                    var box = Find<CheckBox>(rg, "Spyro2RandomGameEverything");
                    Check(Find<ComboBox>(rg, "Spyro2RandomGameSize").ItemsSource!.Cast<object>().ElementAtOrDefault(2)?.ToString() == RandomGamePlanner.FitLabel, "Fit encounters is available in Spyro2RandomGameSize");
                    Check(Find<ComboBox>(rg, "Spyro2RandomGameSize").SelectedIndex == 1,
                        "A new campaign tries Medium before falling back to Small");
                    if (everythingNew)
                    {
                        var levelBoxes = MainWindow.Spyro2RandomGameLevels.Concat(MainWindow.Spyro2RandomGameHomeworlds).Select(l => Find<CheckBox>(rg, $"Spyro2RandomGameLevel{l.Index}")).ToList();
                        Check(box.IsChecked == true && Find<CheckBox>(rg, "Spyro2RandomGameHomeworlds").IsChecked == true && levelBoxes.All(b => b.IsChecked == true && b.IsEnabled),
                            "The Spyro 2 Random Game window ticks Everything new by default: every ordinary level and the three homeworlds.");
                        var seed = Find<TextBox>(rg, "Spyro2RandomGameSeed");
                        seed.Text = "-3"; Pump();
                        bool blocked = Find<TextBlock>(rg, "Spyro2RandomGameSeedError").IsVisible && !Find<Button>(rg, "Spyro2RandomGameMake").IsEnabled;
                        seed.Text = "404"; Pump();
                        Check(blocked && Find<Button>(rg, "Spyro2RandomGameMake").IsEnabled, "An invalid seed blocks generation until corrected.");
                        Find<Button>(rg, "Spyro2RandomGameNewSeed").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
                        var campaignRoll = seed.Text;
                        Find<Button>(rg, "Spyro2RandomGameSeedUndo").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
                        var redoSeed = Find<Button>(rg, "Spyro2RandomGameSeedRedo");
                        Check(seed.Text == "404" && redoSeed.IsEnabled && redoSeed.Bounds.Width > 0 && seed.Bounds.Width >= 100, "The last seed can be restored and both history buttons fit");
                        redoSeed.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
                        Check(seed.Text == campaignRoll && !redoSeed.IsEnabled, "Redo brings back the same roll");
                        Find<Button>(rg, "Spyro2RandomGameSeedUndo").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
                        if (Environment.GetEnvironmentVariable("SPYRO_CAPTURE_PREVIEWS") is { Length: > 0 } captureFolder)
                        {
                            Directory.CreateDirectory(captureFolder);
                            var sizeBox = Find<ComboBox>(rg, "Spyro2RandomGameSize");
                            int previousSize = sizeBox.SelectedIndex;
                            sizeBox.SelectedIndex = 2; Pump();
                            using var campaignShot = rg.CaptureRenderedFrame();
                            campaignShot?.Save(Path.Combine(captureFolder, "Spyro2RandomGame.png"));
                            sizeBox.SelectedIndex = previousSize; Pump();
                        }
                        var objects = Find<ComboBox>(rg, "Spyro2RandomGameObjectsFrom");
                        var fill = Find<CheckBox>(rg, "Spyro2RandomGameFill");
                        fill.IsChecked = false; Pump();
                        bool disabled = !objects.IsEnabled;
                        fill.IsChecked = true; Pump();
                        Check(disabled && objects.IsEnabled && objects.ItemCount == 4, "Objects from is offered when Random Game fills in objects.");
                        var campaignKinds = Find<ComboBox>(rg, "Spyro2RandomGameKinds");
                        campaignKinds.SelectedIndex = Array.FindIndex(MainWindow.RandomLevelKinds, k => k.Style == LevelStyle.TempleTown);
                        Find<ComboBox>(rg, "Spyro2RandomGameLayout").SelectedIndex = 3;
                        Find<ComboBox>(rg, "Spyro2RandomGamePaths").SelectedIndex = 1;
                        Pump();
                        if (shots != null) Snapshot(rg, Path.Combine(shots, "spyro2-random-game-everything-new.png"));
                    }
                    else { box.IsChecked = false; Pump(); }
                    Find<Button>(rg, "Spyro2RandomGameMake").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Wait(() => asking.IsCompleted, 60);
                    return await asking;
                }
                var all = Ask(true); Wait(() => all.IsCompleted, 60);
                Check(all.Result is { Everything: true } a && a.Options.Levels is { } l && l.Contains(0) && l.Contains(9) && l.Contains(21) && l.Count == MainWindow.Spyro2RandomGameLevels.Count + 3,
                    "Make Game asks for everything new over all 21 levels and homeworlds.");
                Check(all.Result?.Options.Terrain == new RandomGameTerrain(LevelStyle.TempleTown, "terraces", LevelPaths.Always),
                    "Make Game applies the chosen Spyro 2 terrain, layout and path policy.");
                var some = Ask(false); Wait(() => some.IsCompleted, 60);
                Check(some.Result is { Everything: false, KeepRewards: true },
                    "A custom selection can keep every orb and talisman reachable.");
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

    /// <summary>Reads the exported treasure at the final positions from the edits. Newly scattered gems can be
    /// repositioned before Create BIN writes them.</summary>
    internal static int BroughtGems(Spyro2LevelData made, Spyro2Spyro1Edits? edits)
    {
        int total = 0;
        var used = new HashSet<int>();
        foreach (var imported in edits?.Objects ?? [])
        {
            int value = Spyro2Spyro1Catalog.Gems(imported);
            if (value == 0) continue;
            if (made.Objects.FirstOrDefault(o => !used.Contains(o.Index) && !o.Removed && !Spyro2Classes.IsGemHolder(o.Class)
                && Math.Abs(o.Position.X - imported.Position.X) <= 0.0625f
                && Math.Abs(o.Position.Y - imported.Position.Y) <= 0.0625f
                && Math.Abs(o.Position.Z - imported.Position.Z) <= 0.0625f && o.Byte50 == value) is { } hit)
            {
                used.Add(hit.Index);
                total += hit.Byte50;
            }
        }
        return total;
    }

    /// <summary>How many of the view's pixels have this colour (within a few levels), drawn as on screen.</summary>
    private static int PixelsOf(EditorViewport view, byte r, byte g, byte b, int tolerance = 8)
    {
        int w = (int)view.Bounds.Width, h = (int)view.Bounds.Height;
        using var target = new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize(w, h));
        using (var context = target.CreateDrawingContext()) view.Render(context);
        string file = Path.Combine(Path.GetTempPath(), $"spyro2-view-{Guid.NewGuid():N}.png");
        try
        {
            target.Save(file);
            var pixels = Spyro.Editor.Core.Editing.PngRgbaImage.ReadRgba(file, out _, out _);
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
