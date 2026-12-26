using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Headless;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Spyro.Editor.App.Views;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Create › Random Level Here on the Year of the Dragon tab. <see cref="Run"/> (the gate; no disc: a made-up game):
/// the Create menu, its refusals in a window (no disc; nothing to put back), the shared Random Level window in a Year of the
/// Dragon level's place (the same choices by the same names, what Year of the Dragon can't do yet greyed out with why,
/// swimming only where the level swims, its objects always placed afresh), the options it makes (liquids the level has, the
/// compiler's way with pictures) and Put Back Its Own Ground. <see cref="RunLab"/> (needs the disc, never in the gate): a
/// random level made in the user's Sunny Villa through the tab, shown, built with Create BIN and read back.</summary>
internal static class YotdRandomUiCases
{
    private sealed class MadeUpGame : IYotdSource
    {
        public IReadOnlyList<YotdAreaRow> Areas { get; } = [new(1, 0, "Sunny Villa", "Sunrise Spring", "level"), new(1, 1, "Sub-area 1", "Sunrise Spring", "level") { LevelName = "Sunny Villa" }];
        public YearOfTheDragonDisc? Disc => null;
        public async Task<YotdAreaShown> LoadAsync(YotdAreaRow area, string pictureFolder, CancellationToken token)
        {
            Directory.CreateDirectory(pictureFolder);
            string picture = Path.Combine(pictureFolder, "ground.png");
            await TerrainTexturePngWriter.WriteRgbaAsync(picture, 64, 64, [.. Enumerable.Repeat(new Rgba32(120, 160, 90, 255), 64 * 64)]);
            var material = new AuthoredMaterial(-1, 0) { Image = picture };
            var faces = new List<AuthoredSurface> { new(Guid.NewGuid().ToString("N"), [new(0, 0, 500), new(512, 0, 500), new(512, 512, 500), new(0, 512, 500)], new ColorRgba(128, 128, 128), material) };
            var scene = SceneDocument.New("MADE UP") with { Surfaces = faces, ViewOnlyGame = YearOfTheDragonScene.GameName };
            return new YotdAreaShown(scene, [new(0, 0x001, "Gem (5)", "gem", new Vector3f(200, 200, 520), 0, 5)], null, "made up", new Vector3f(300, 300, 520), 64);
        }
    }

    internal static void Run()
    {
        int checks = 0;
        void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); checks++; if (Environment.GetEnvironmentVariable("YOTD_TAB_UI_TRACE") == "1") Console.WriteLine($"  {checks}: {message}"); }
        string root = Directory.CreateTempSubdirectory("yotd-random-ui-").FullName;
        string? workspace = Environment.GetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE"), release = Environment.GetEnvironmentVariable("SPYRO_EDITOR_RELEASE");
        var notices = new List<string>();
        MainWindow? window = null;
        try
        {
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE", root);
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_RELEASE", "1");
            MainWindow.YotdSourceForTesting = () => new MadeUpGame();
            MainWindow.YotdNoticeAnswerForTesting = (h, t, b) => { notices.Add(h + "|" + t); return 0; };
            window = new MainWindow();
            window.Show(); Pump();
            window.SelectEditorGame(EditorGame.YearOfTheDragon); Pump();
            Find<Button>(window, "YotdNavigatorArea_1_0").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Wait(() => window.YotdAreaForTesting?.Key == "01.0");

            // The Create menu.
            var create = Find<Button>(window, "YotdCreateMenu");
            var items = ((MenuFlyout)create.Flyout!).Items.OfType<MenuItem>().ToList();
            var back = ((MenuFlyout)Find<Button>(window, "YotdMenu").Flyout!).Items.OfType<MenuItem>().Single(i => (i.Header as string) == "Restore Before Clear…");
            Check(items.Select(i => i.Header as string).Skip(1).First() == "Random Level…" && back.IsEnabled,
                "The Year of the Dragon tab has Create › Random Level… (Random Level Here) and ☰ › Restore Before Clear… (Put Back Its Own Ground).");
            items[1].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Wait(() => notices.Count == 1);
            Check(notices[0].StartsWith("Random Level Here|Open your Spyro: Year of the Dragon disc first", StringComparison.Ordinal), "Without a disc, Random Level Here says to open the disc first: " + notices[0]);
            back.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Wait(() => notices.Count == 2);
            Check(notices[1].StartsWith("Restore Before Clear|Sunny Villa has its own ground: there is nothing to restore.", StringComparison.Ordinal), "Restore Before Clear with nothing to put back says so: " + notices[1]);

            // The options the window's choices make for a Year of the Dragon level.
            var villa = YearOfTheDragonLevels.All[1];
            var asked = new RandomLevelOptions { Seed = 5, Liquid = SurfaceRole.Lava, Swimming = true };
            var (none, noneNote) = MainWindow.YotdGroundOptions(asked, villa, [Spyro2Ground.Solid]);
            Check(none.Hazards == false && none.Rivers == false && none.Swimming == false && noneNote!.Contains("no water, mud or lava") && none.ForGame == SceneryGame.Spyro2 && none.HostLevel == null,
                "A level with no liquids gets no rivers or pools (and says so); the ground is made for the compiler's colours.");
            var (hot, _) = MainWindow.YotdGroundOptions(asked with { Liquid = SurfaceRole.Water }, YearOfTheDragonLevels.All[2], [Spyro2Ground.Solid, Spyro2Ground.Hot]);
            Check(hot.Liquid == SurfaceRole.Lava && hot.Swimming == false, "A level with only burning ground gets lava, and no swimming.");
            var (swim, _) = MainWindow.YotdGroundOptions(asked, villa, [Spyro2Ground.Solid, Spyro2Ground.Water]);
            Check(swim.Liquid == SurfaceRole.Water && swim.Swimming == true, "A level where Spyro swims gets water and keeps swimming.");
            Check(MainWindow.YotdNoSwimming("Cloud Spires").Contains("Sunny Villa, Seashell Shore, Bamboo Terrace, Lost Fleet, Crystal Islands and Dino Mines"), "Why a level can't swim names the levels that can.");

            // The shared Random Level window in Sunny Villa's place.
            var attempts = new List<(long Seed, string Name)>();
            var host = new YotdRandomHost(villa, [Spyro2Ground.Solid, Spyro2Ground.Water], (made, seed) =>
            {
                attempts.Add((seed, made.Scene.Name));
                if (attempts.Count <= 6) throw new InvalidDataException("Sunny Villa needs room for the chicken chase.");
            });
            var task = (Task)Invoke(window, "RandomLevelWindowAsync", false, null!, host)!;
            Wait(() => window.OwnedWindows.Any(w => w.Name == "YotdGroundDialog"), 60);
            var dialog = window.OwnedWindows.First(w => w.Name == "YotdGroundDialog"); Pump();
            string[] same = ["Makes", "Kind", "Layout", "Look", "Size", "Difficulty", "Caves", "Charge", "Glides", "Hazards", "Bridges", "Secrets", "Rivers", "Houses", "Walls", "Cuts",
                "Liquid", "GameTextures", "Painted", "OwnPictures", "TextureMix", "Paths", "Scenery", "GameSky", "PaintedSky", "OwnSky", "Music", "Map", "Summary", "Name", "Seed", "Generate", "Rebuild", "Place", "Objects", "FillIn", "Make"];
            var named = dialog.GetLogicalDescendants().OfType<Control>().Where(c => c.Name?.StartsWith("YotdGround", StringComparison.Ordinal) == true).Select(c => c.Name!["YotdGround".Length..]).ToHashSet();
            var missing = same.Where(x => !named.Contains(x)).ToList();
            Check(missing.Count == 0 && dialog.Title == "Year of the Dragon: Random Level Here", "It is the same Random Level window, every choice by the same name" + (missing.Count > 0 ? " (missing: " + string.Join(", ", missing) + ")" : "."));
            Check(dialog.GetLogicalDescendants().OfType<TextBlock>().Any(t => t.Text == "A random level in Sunny Villa's place"), "Headed with the level it goes in.");
            Check(Find<ComboBox>(dialog, "YotdGroundTextureMix") is { SelectedIndex: 0, ItemCount: 2 } && Find<ComboBox>(dialog, "YotdGroundPaths") is { SelectedIndex: 0, ItemCount: 3 }
                && MainWindow.RandomLevelTextureMixes[0].Mix == TextureMix.Matching && MainWindow.RandomLevelPathChoices[0].Paths == LevelPaths.Usual
                && MainWindow.RandomLevelTextureMixes[1].Label.Contains("anything goes", StringComparison.Ordinal),
                "Textures: matching (the usual) or anything goes; Paths: as the level's kind usually has (the usual), always or never.");
            var makes = Find<ComboBox>(dialog, "YotdGroundMakes").ItemsSource!.Cast<ComboBoxItem>().ToList();
            var sizes = Find<ComboBox>(dialog, "YotdGroundSize").ItemsSource!.Cast<ComboBoxItem>().ToList();
            Check(makes.Count == 2 && !makes[1].IsEnabled && ToolTip.GetTip(makes[1]) is string why && why.StartsWith("Year of the Dragon: open a homeworld", StringComparison.Ordinal),
                "A homeworld is made where one is open (its new ground gets all its doorways): greyed here, saying so.");
            Check(sizes.Count == 3 && sizes.All(s => s.IsEnabled), "Small, Medium and Large (where it fits) can be asked for.");
            Check(!Find<RadioButton>(dialog, "YotdGroundPainted").IsEnabled && !Find<Button>(dialog, "YotdGroundOwnPictures").IsEnabled && !Find<RadioButton>(dialog, "YotdGroundPaintedSky").IsEnabled
                && Find<RadioButton>(dialog, "YotdGroundGameSky") is { IsEnabled: true, IsChecked: true } && Find<RadioButton>(dialog, "YotdGroundOwnSky") is { IsEnabled: true, IsVisible: true }
                && Find<ComboBox>(dialog, "YotdGroundMusic") is { IsEnabled: true, SelectedIndex: 0, ItemCount: 2 } song && song.Items.OfType<ComboBoxItem>().Select(i => ((MainWindow.RandomMusicRow)i.Tag!).NewSong).SequenceEqual([false, true]),
                "Painted or own pictures and a painted sky are greyed out (the level keeps its own textures); its own songs are the usual, or a brand-new one; the look's own sky (any of the three games') is the usual, or its own.");
            Check(Find<CheckBox>(dialog, "YotdGroundSwim").IsEnabled && Find<ComboBox>(dialog, "YotdGroundObjects").ItemCount == 2 && !Find<CheckBox>(dialog, "YotdGroundFillIn").IsVisible,
                "Swimming is offered where the level swims; its objects always come along, placed afresh (this game's, or all three games').");
            Check(Find<TextBlock>(dialog, "YotdGroundLookNote").Text!.Contains(MainWindow.AllGamesLookNote, StringComparison.Ordinal), "The looks note says what all three games' looks give.");
            Check(Find<TextBlock>(dialog, "YotdGroundObjectsNote").Text == MainWindow.YotdObjectsNote, "A line says whose objects go in.");
            var make = Find<Button>(dialog, "YotdGroundMake");
            var change = Find<Button>(dialog, "YotdGroundTrySeed");
            var seedBox = Find<TextBox>(dialog, "YotdGroundSeed");
            var nameBox = Find<TextBox>(dialog, "YotdGroundName");
            var objects = Find<ComboBox>(dialog, "YotdGroundObjects");
            objects.SelectedIndex = 1;
            seedBox.Text = "11";
            nameBox.Text = "GOLD COVE";
            Wait(() => make.IsEnabled, 60);
            make.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Wait(() => task.IsCompleted || change.IsVisible, 60);
            Check(!task.IsCompleted && dialog.IsVisible && !make.IsEnabled && attempts.Count == 1 &&
                Find<TextBlock>(dialog, "YotdGroundOverview").Text!.Contains("Find a Fit for Sunny Villa") &&
                Find<TextBlock>(dialog, "YotdGroundFitMessage").Text is { } err && err.Contains("Seed 11") && err.Contains("chicken chase"),
                "A refused mission shows the reason beside the actions and keeps the preview open.");
            change.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Wait(() => change.IsVisible && attempts.Count == 5, 90);
            Check(seedBox.Text == "15" && !make.IsEnabled && !task.IsCompleted && nameBox.Text == "GOLD COVE" &&
                Find<TextBlock>(dialog, "YotdGroundFitMessage").Text!.Contains("No fit in 4 tries. Seed 15 failed."),
                "After four tries the search stops, explains the last rejection and offers another search.");
            change.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Wait(() => !change.IsVisible && make.IsEnabled, 60);
            Check(seedBox.Text == "17" && objects.SelectedIndex == 1 && nameBox.Text == "GOLD COVE" &&
                !task.IsCompleted && attempts.Count == 7 &&
                Find<TextBlock>(dialog, "YotdGroundFitMessage").Text!.Contains("Seed 17 fits Sunny Villa"),
                "Find a Fit skips a failed seed, keeps the custom name and object mix and waits for review.");
            make.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Wait(() => task.IsCompleted, 60);
            Check(attempts.SequenceEqual(Enumerable.Range(11, 7).Select(i => ((long)i, "GOLD COVE"))),
                "Each attempt runs once, including the accepted preview.");
            task = (Task)Invoke(window, "RandomLevelWindowAsync", false, null!, new YotdRandomHost(YearOfTheDragonLevels.All[2], [Spyro2Ground.Solid, Spyro2Ground.Hot]))!;
            Wait(() => window.OwnedWindows.Any(w => w.Name == "YotdGroundDialog"), 60);
            dialog = window.OwnedWindows.First(w => w.Name == "YotdGroundDialog"); Pump();
            var swimBox = Find<CheckBox>(dialog, "YotdGroundSwim");
            var liquids = Find<ComboBox>(dialog, "YotdGroundLiquid").ItemsSource!.Cast<ComboBoxItem>().ToList();
            Check(!swimBox.IsEnabled && swimBox.IsChecked == false && ToolTip.GetTip(swimBox) as string == MainWindow.YotdNoSwimming("Cloud Spires")
                && (liquids[0].Content as string) == "The level's own (lava)" && !liquids[1].IsEnabled && liquids[3].IsEnabled,
                "In Cloud Spires (burning ground only) swimming is greyed out with why, and only lava is offered.");
            dialog.Close(); Wait(() => task.IsCompleted, 60);
            // A homeworld: its new ground gets all its doorways and the way back from its boss, said in the window.
            task = (Task)Invoke(window, "RandomLevelWindowAsync", false, null!, new YotdRandomHost(YearOfTheDragonLevels.All[27], [Spyro2Ground.Solid]))!;
            Wait(() => window.OwnedWindows.Any(w => w.Name == "YotdGroundDialog"), 60);
            dialog = window.OwnedWindows.First(w => w.Name == "YotdGroundDialog"); Pump();
            Check(Find<TextBlock>(dialog, "YotdGroundMakesNote") is { IsVisible: true } homeNote && homeNote.Text!.StartsWith("Midnight Mountain Home's new ground gets all 7 of its doorways", StringComparison.Ordinal),
                "In a homeworld the window says its new ground gets all its doorways (Midnight Mountain seven).");
            dialog.Close(); Wait(() => task.IsCompleted, 60);

            // Put Back Its Own Ground: the new ground, the start and the objects' places go.
            var main = window.YotdEditsForTesting.For(new YearOfTheDragonArea(villa, 0));
            main.NewGround = new YotdNewGround { Name = "made up", Level = 1, Against = "00", Sectors = [1, 2, 3, 4], Collision = [1, 2, 3, 4] };
            main.SetStart(new Vector3f(100, 100, 600), 0);
            main.Move(0, new Vector3f(150, 150, 520)); main.Change(0).PlacesFollow = true;
            var putBack = window.PutBackYotdGroundAsync(); Wait(() => putBack.IsCompleted);
            Check(window.YotdEditsForTesting.Find(1, 0) == null && Find<TextBlock>(window, "YotdStatus").Text == "Sunny Villa has its own ground again, with its objects and start where the game has them.",
                "Put Back Its Own Ground takes the new ground, the start and the objects' new places away.");
            Console.WriteLine($"YOTD_RANDOM_UI_OK checks={checks}");
        }
        finally
        {
            MainWindow.YotdSourceForTesting = null;
            MainWindow.YotdNoticeAnswerForTesting = null;
            try { window?.Close(); Pump(); } catch { }
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE", workspace);
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_RELEASE", release);
            try { Directory.Delete(root, true); } catch (IOException) { }
        }
    }

    /// <summary>Lab (needs the disc; run from the repository root): --yotd-random-lab &lt;disc&gt; &lt;out folder&gt;: Sunny Villa
    /// opened, Random Level Here (seed 11, a small valley), the new ground shown, Create BIN into the out folder, the built
    /// level read back (its ground the new one, the start and gems where they were put), the image deleted after.</summary>
    internal static void RunLab(string disc, string outDir)
    {
        outDir = Path.GetFullPath(outDir);
        Directory.CreateDirectory(outDir);
        var window = Spyro2TabLabCases.OpenWindow(outDir, null);
        var notices = new List<string>();
        try
        {
            window.SelectEditorGame(EditorGame.YearOfTheDragon); Pump();
            YearOfTheDragonDiscLocator.Configure(new Spyro.Editor.Core.Workspace.EditorWorkspace(Environment.GetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE")!), disc);
            MainWindow.YotdDiscPickerForTesting = () => Task.CompletedTask;
            MainWindow.YotdNoticeAnswerForTesting = (h, t, b) => { notices.Add(h + ": " + t); Console.WriteLine("NOTICE " + h + ": " + t); return 0; };
            MainWindow.YotdOutputFolderForTesting = outDir;
            ((MenuFlyout)Find<Button>(window, "YotdMenu").Flyout!).Items.OfType<MenuItem>().Single(i => (i.Header as string) == "Open Game…").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Pump();
            Find<Button>(window, "YotdNavigatorArea_1_0").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Spyro2TabLabCases.Wait(() => window.YotdAreaForTesting?.Key == "01.0", 120);
            // YOTD_PREVIEW_LAB=1 goes through the actual window, including a refused layout.
            var scenario = Environment.GetEnvironmentVariable("YOTD_PREVIEW_LAB");
            bool previewLab = scenario is "1" or "find";
            if (!previewLab)
                window.YotdGroundChoiceForTesting = () => new MainWindow.RandomLevelChoice(new RandomLevelOptions { Seed = 11, Style = LevelStyle.Valley, Size = LevelSize.Small }, MainWindow.RandomLevelPlace.YotdGround);
            var making = window.NewYotdGroundAsync();
            if (previewLab)
            {
                Wait(() => window.OwnedWindows.Any(w => w.Name == "YotdGroundDialog"), 60);
                var dialog = window.OwnedWindows.Single(w => w.Name == "YotdGroundDialog");
                var make = Find<Button>(dialog, "YotdGroundMake");
                var retry = Find<Button>(dialog, "YotdGroundTrySeed");
                var name = Find<TextBox>(dialog, "YotdGroundName");
                void Attempt(LevelStyle style, LevelSize size, long seed)
                {
                    Find<ComboBox>(dialog, "YotdGroundKind").SelectedIndex = Array.FindIndex(MainWindow.RandomLevelKinds, x => x.Style == style);
                    Find<ComboBox>(dialog, "YotdGroundSize").SelectedIndex = (int)size;
                    Find<CheckBox>(dialog, "YotdGroundSwim").IsChecked = true;
                    Find<TextBox>(dialog, "YotdGroundSeed").Text = seed.ToString();
                    Wait(() => make.IsEnabled && !retry.IsVisible, 120);
                    Console.WriteLine($"Checking {style} {size} seed {seed}, {name.Text}");
                    make.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Wait(() => !dialog.IsVisible || retry.IsVisible, 120);
                    if (retry.IsVisible) Console.WriteLine(Find<TextBlock>(dialog, "YotdGroundFitMessage").Text);
                }
                name.Text = "GOLD COVE";
                Attempt(LevelStyle.Islands, LevelSize.Medium, 11);
                if (!dialog.IsVisible || window.YotdEditsForTesting.Find(1, 0)?.NewGround != null)
                    throw new InvalidOperationException("A refused layout must leave the editor and project intact.");
                using (var frame = dialog.CaptureRenderedFrame()) frame?.Save(Path.Combine(outDir, "Retry.png"));
                if (scenario == "find")
                {
                    retry.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Wait(() => make.IsEnabled || retry.IsVisible || !dialog.IsVisible, 180);
                    Console.WriteLine(Find<TextBlock>(dialog, "YotdGroundFitMessage").Text);
                    if (!dialog.IsVisible || retry.IsVisible || window.YotdEditsForTesting.Find(1, 0)?.NewGround != null ||
                        !long.TryParse(Find<TextBox>(dialog, "YotdGroundSeed").Text, out long next) || next is < 12 or > 15 ||
                        Find<ComboBox>(dialog, "YotdGroundSize").SelectedIndex != (int)LevelSize.Medium ||
                        MainWindow.RandomLevelKinds[Find<ComboBox>(dialog, "YotdGroundKind").SelectedIndex].Style != LevelStyle.Islands ||
                        Find<CheckBox>(dialog, "YotdGroundSwim").IsChecked != true)
                        throw new InvalidOperationException("Find a Fit should return a checked island for review with the original choices.");
                    using (var frame = dialog.CaptureRenderedFrame()) frame?.Save(Path.Combine(outDir, "Ready.png"));
                    make.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Wait(() => !dialog.IsVisible, 60);
                }
                else Attempt(LevelStyle.Coast, LevelSize.Small, 12);
                if (dialog.IsVisible || name.Text != "GOLD COVE") throw new InvalidOperationException("The corrected preview should be accepted under the typed name.");
            }
            Spyro2TabLabCases.Wait(() => making.IsCompleted, 600);
            Spyro2TabLabCases.Wait(() => window.YotdShownForTesting?.Summary.Contains("new ground") == true, 120);
            var status = Find<TextBlock>(window, "YotdStatus").Text ?? "";
            Console.WriteLine("status: " + status);
            Console.WriteLine("shown: " + window.YotdShownForTesting!.Summary);
            var main = window.YotdEditsForTesting.Find(1, 0);
            Console.WriteLine($"edits: new ground {main?.NewGround?.Name}, {main?.NewGround?.Faces} faces; start {main?.Start?.Position}; {main?.Objects.Count} objects placed");
            Find<Button>(window, "YotdCreateBinButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Spyro2TabLabCases.Wait(() => !window.YotdBuildingForTesting && window.YotdLastCueForTesting != null, 600);
            string bin = Path.ChangeExtension(window.YotdLastCueForTesting!, ".bin");
            var level = YearOfTheDragonLevels.All[1];
            var back = YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(level, 0), YearOfTheDragonExport.ReadBuiltEntry(bin, level.WadEntry));
            int faces = back.Sectors.Sum(s => s.NearFaces.Count);
            Console.WriteLine($"built: {faces} faces, {back.Collision.Count} triangles, start {back.Start}, {back.Objects.Count} objects");
            static bool Matches(Vector3f a, Vector3f b) => Math.Abs(a.X - b.X) < 1 && Math.Abs(a.Y - b.Y) < 1 && Math.Abs(a.Z - b.Z) < 1;
            var gems = back.Objects.Where(o => YearOfTheDragonClasses.Find(o.Class).Kind == "gem").ToList();
            bool ok = main?.NewGround is { } g && faces == g.Faces && status.Contains("has a new ground") && Matches(back.Start, main.Start!.Position) && notices.Count == 0
                && gems.Count > 0 && gems.All(o => main.Find(o.Index)?.Position is { } p && Matches(p, o.Position));
            Console.WriteLine($"Start and {gems.Count} gem positions checked in all three coordinates.");
            File.Delete(bin);
            Console.WriteLine(ok ? "YOTD_RANDOM_LAB_OK" : "YOTD_RANDOM_LAB_FAILED");
        }
        finally
        {
            MainWindow.YotdDiscPickerForTesting = null;
            MainWindow.YotdNoticeAnswerForTesting = null;
            MainWindow.YotdOutputFolderForTesting = null;
            window.YotdGroundChoiceForTesting = null;
            try { window.Close(); Pump(); } catch { }
        }
    }

    private static object? Invoke(object target, string name, params object[] args) => target.GetType().GetMethod(name, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(target, args);
    private static T Find<T>(Control root, string name) where T : Control => root.GetLogicalDescendants().OfType<T>().Distinct().Single(c => c.Name == name);
    private static void Pump() { Dispatcher.UIThread.RunJobs(); }
    private static void Wait(Func<bool> predicate, int seconds = 20) { var until = DateTime.UtcNow.AddSeconds(seconds); while (!predicate()) { Pump(); if (DateTime.UtcNow > until) throw new TimeoutException(); Thread.Sleep(5); } Pump(); }
}
