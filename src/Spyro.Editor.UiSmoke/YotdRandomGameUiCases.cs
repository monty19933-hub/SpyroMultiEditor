using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Spyro.Editor.App.Views;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Create › Random Objects… and Create › Random Game… on the Year of the Dragon tab. <see cref="Run"/> (the gate; no
/// disc: a made-up game): the Create menu, both refusing in a window without the disc, the Random Game window (the same
/// choices as the other hosts' by name, every ordinary level ticked and saying what it gets, the others greyed with why,
/// what isn't randomized, the other games' objects/songs/skies needing their discs, what it asks for, one level again),
/// the Random Objects window, and the Random Level window's objects line with all three games'. <see cref="RunLab"/> (discs
/// needed, never in the gate): a whole Year of the Dragon Random Game made in a project through the tab, its record and each
/// level's gems checked, one level made again the same way, Create BIN.</summary>
internal static class YotdRandomGameUiCases
{
    private sealed class MadeUpGame : IYotdSource
    {
        public IReadOnlyList<YotdAreaRow> Areas { get; } = [new(1, 0, "Sunny Villa", "Sunrise Spring", "level")];
        public YearOfTheDragonDisc? Disc { get; set; }
        public Task<YotdAreaShown> LoadAsync(YotdAreaRow area, string pictureFolder, CancellationToken token)
        {
            var faces = new List<AuthoredSurface> { new(Guid.NewGuid().ToString("N"), [new(0, 0, 500), new(512, 0, 500), new(512, 512, 500), new(0, 512, 500)], new ColorRgba(128, 128, 128), null) };
            var scene = SceneDocument.New("MADE UP") with { Surfaces = faces, ViewOnlyGame = YearOfTheDragonScene.GameName };
            return Task.FromResult(new YotdAreaShown(scene, [new(0, 0x001, "Gem (5)", "gem", new Vector3f(200, 200, 520), 0, 5)], null, "made up", new Vector3f(300, 300, 520), 64));
        }
    }

    internal static void Run()
    {
        int checks = 0;
        void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); checks++; if (Environment.GetEnvironmentVariable("YOTD_TAB_UI_TRACE") == "1") Console.WriteLine($"  {checks}: {message}"); }
        string root = Directory.CreateTempSubdirectory("yotd-random-game-ui-").FullName;
        string? workspace = Environment.GetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE"), release = Environment.GetEnvironmentVariable("SPYRO_EDITOR_RELEASE");
        var notices = new List<string>();
        MainWindow? window = null;
        try
        {
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE", root);
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_RELEASE", "1");
            MainWindow.YotdSourceForTesting = () => new MadeUpGame();
            MainWindow.YotdNoticeAnswerForTesting = (h, t, b) => { notices.Add(h + "|" + t); return 0; };
            MainWindow.YotdOtherDiscsForTesting = () => new(null, null);
            window = new MainWindow();
            window.Show(); Pump();
            window.SelectEditorGame(EditorGame.YearOfTheDragon); Pump();
            Find<Button>(window, "YotdNavigatorArea_1_0").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Wait(() => window.YotdAreaForTesting?.Key == "01.0");

            // The Create menu: Random Objects… and Random Game…, each refusing without the disc.
            var items = ((MenuFlyout)Find<Button>(window, "YotdCreateMenu").Flyout!).Items.OfType<MenuItem>().ToList();
            Check(items.Select(i => i.Header as string).SequenceEqual(["New Level…", "Random Level…", "Random Homeworld…", "Random Game…", "Random Objects…", "New World…", "New Level from Spyro the Dragon…", "New Level from Spyro 2: Ripto's Rage!…", "New Level from Spyro: Year of the Dragon…"])
                && items.Skip(1).Take(6).All(i => i.IsEnabled) && new[] { items[0], items[7], items[8] }.All(i => !i.IsEnabled && ToolTip.GetTip(i) is string { Length: > 0 }),
                "Create (the three tabs' list) has Random Game… and Random Objects…; what Year of the Dragon can't make is greyed, saying why.");
            items[4].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Wait(() => notices.Count == 1);
            Check(notices[0].StartsWith("Random Objects|Open your Spyro: Year of the Dragon disc first", StringComparison.Ordinal), "Random Objects without the disc says to open it: " + notices[0]);
            items[3].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Wait(() => notices.Count == 2);
            Check(notices[1].StartsWith("Random Game|Open your Spyro: Year of the Dragon disc first", StringComparison.Ordinal), "Random Game without the disc says to open it: " + notices[1]);

            // The Random Game window.
            var task = (Task<MainWindow.YotdRandomGameRequest?>)Invoke(window, "YotdRandomGameWindowAsync", [null])!;
            var dialog = Dialog(window, "YotdRandomGameDialog");
            Check(Find<ComboBox>(dialog, "YotdRandomGameSize").ItemsSource!.Cast<object>().ElementAtOrDefault(2)?.ToString() == RandomGamePlanner.FitLabel, "Fit encounters is available in YotdRandomGameSize");
            Check(Find<ComboBox>(dialog, "YotdRandomGameSize").SelectedIndex == 1,
                "A new campaign tries Medium before falling back to Small");
            Check(!dialog.GetLogicalDescendants().OfType<Control>().Any(c => c.Name == "YotdRandomGamePlaces") && MainWindow.UsualPlaces == PlacesMix.None
                && !Enum.GetValues<SceneryGame>().Any(MainWindow.PlacesOffered), "No tab offers places from the games yet, and new levels are all new land");
            string[] names = ["Seed", "NewSeed", "Difficulty", "Kinds", "Looks", "Scenery", "ObjectsFrom", "Grounds", "Size", "Swim", "Songs", "Skies", "Levels", "PlanNote", "Note", "Cancel", "Make"];
            var named = dialog.GetLogicalDescendants().OfType<Control>().Where(c => c.Name?.StartsWith("YotdRandomGame", StringComparison.Ordinal) == true).Select(c => c.Name!["YotdRandomGame".Length..]).ToHashSet();
            var missing = names.Where(x => !named.Contains(x)).ToList();
            Check(missing.Count == 0 && dialog.Title == "Year of the Dragon: Random Game", "The Random Game window has the hosts' choices by name" + (missing.Count > 0 ? " (missing: " + string.Join(", ", missing) + ")" : "."));
            var boxes = dialog.GetLogicalDescendants().OfType<CheckBox>().Where(b => b.Name?.StartsWith("YotdRandomGameLevel", StringComparison.Ordinal) == true).ToList();
            var ticked = boxes.Where(b => b.IsEnabled && b.IsChecked == true).Select(b => int.Parse(b.Name!["YotdRandomGameLevel".Length..])).Order().ToList();
            // A new game is "everything new": every level and the four homeworlds a new ground, task eggs to pick up.
            var grounds = Find<ComboBox>(dialog, "YotdRandomGameGrounds");
            Check(grounds.SelectedIndex == 0 && grounds.ItemCount == 3 && grounds.ItemsSource!.Cast<object>().First().ToString()!.StartsWith("Everything new", StringComparison.Ordinal) && (ToolTip.GetTip(grounds) as string)!.Contains("to pick up"),
                "A new game is \"Everything new\" (first of three choices), saying what becomes of tasks that need their old ground.");
            Check(boxes.Count == 37 && ticked.SequenceEqual(YotdRandomGame.Randomized.Select(l => l.Index).Concat([0, 9, 18, 27]).Order()) && Find<CheckBox>(dialog, "YotdRandomGameHomeworlds").IsChecked == true,
                "All 37 levels are listed; the 19 levels and the four homeworlds are ticked (homeworlds too, with everything new).");
            Check(Find<TextBlock>(dialog, "YotdRandomGamePlanNote").Text!.StartsWith("23 levels made anew: 23 new grounds. ", StringComparison.Ordinal)
                && Find<TextBlock>(dialog, "YotdRandomGamePlanNote").Text!.Contains("eggs to pick up"), "The plan line counts 23 and says tasks become eggs to pick up: " + Find<TextBlock>(dialog, "YotdRandomGamePlanNote").Text);
            Find<CheckBox>(dialog, "YotdRandomGameHomeworlds").IsChecked = false; Pump();
            ticked = boxes.Where(b => b.IsEnabled && b.IsChecked == true).Select(b => int.Parse(b.Name!["YotdRandomGameLevel".Length..])).Order().ToList();
            Check(ticked.SequenceEqual(YotdRandomGame.Randomized.Select(l => l.Index)), "Without homeworlds: the 19 a game makes anew (the levels and friends' levels but Agent 9's) are ticked.");
            var homeworld = Find<CheckBox>(dialog, "YotdRandomGameLevel0");
            Check(!homeworld.IsEnabled && (ToolTip.GetTip(homeworld) as string)!.Contains("homeworld") && !Find<CheckBox>(dialog, "YotdRandomGameLevel5").IsEnabled && !Find<CheckBox>(dialog, "YotdRandomGameLevel36").IsEnabled
                && !Find<CheckBox>(dialog, "YotdRandomGameLevel33").IsEnabled && Find<CheckBox>(dialog, "YotdRandomGameLevel6").IsEnabled,
                "Homeworlds, speedways, Agent 9's Lab and the bonus level are greyed out, saying why; Sheila's Alp can be made anew.");
            Check((Find<CheckBox>(dialog, "YotdRandomGameLevel1").Content as string) == "Sunny Villa (new ground)" && (Find<CheckBox>(dialog, "YotdRandomGameLevel4").Content as string) == "Seashell Shore (new ground)" && (Find<CheckBox>(dialog, "YotdRandomGameLevel10").Content as string) == "Icy Peak (new ground)",
                "Each ticked level says what it gets: a new ground or its objects re-laid.");
            Check(Find<TextBlock>(dialog, "YotdRandomGamePlanNote").Text!.StartsWith("19 levels made anew: 19 new grounds. ", StringComparison.Ordinal),
                "The plan line counts them: " + Find<TextBlock>(dialog, "YotdRandomGamePlanNote").Text);
            Check(Find<TextBlock>(dialog, "YotdRandomGameNote").Text == YotdRandomGame.NotRandomized, "What isn't randomized is said in the window.");
            var objectsFrom = Find<ComboBox>(dialog, "YotdRandomGameObjectsFrom").ItemsSource!.Cast<ComboBoxItem>().ToList();
            var songItems = Find<ComboBox>(dialog, "YotdRandomGameSongs").ItemsSource!.Cast<object>().Select(o => o.ToString()).ToList();
            Check(objectsFrom.Count == 2 && !objectsFrom[1].IsEnabled && songItems.Count == 3 && songItems[2]!.Contains("open the other games' discs first")
                && Find<ComboBox>(dialog, "YotdRandomGameSkies").ItemCount == 3, "Without the other games' discs their objects and songs say to open them first.");
            var yotdKinds = Find<ComboBox>(dialog, "YotdRandomGameKinds");
            Check(yotdKinds.ItemCount == MainWindow.RandomLevelKinds.Length && yotdKinds.SelectedIndex == 4 && Find<ComboBox>(dialog, "YotdRandomGameLayout").SelectedIndex == 0
                && Find<ComboBox>(dialog, "YotdRandomGamePaths").SelectedIndex == 0 && Find<ComboBox>(dialog, "YotdRandomGameSongs").SelectedIndex == 0 && Find<ComboBox>(dialog, "YotdRandomGameObjectsFrom").SelectedIndex == 0,
                "A new game's kinds are all three games' (Year of the Dragon's among them); without the other discs its objects and songs are its own.");
            // "Homeworlds too": the four homeworlds open, ticked, each a new ground with all its doorways; closed again without it.
            var homeworlds = Find<CheckBox>(dialog, "YotdRandomGameHomeworlds");
            Check(homeworlds.IsChecked == false && (ToolTip.GetTip(homeworlds) as string)!.Contains("Exit Level brings Spyro back out in front of that doorway"), "\"Homeworlds too\" is offered (here off), saying what it does.");
            homeworlds.IsChecked = true; Pump();
            Check(new[] { 0, 9, 18, 27 }.All(i => Find<CheckBox>(dialog, $"YotdRandomGameLevel{i}") is { IsEnabled: true, IsChecked: true }) && (homeworld.Content as string) == "Sunrise Spring Home (new ground)"
                && Find<TextBlock>(dialog, "YotdRandomGamePlanNote").Text!.StartsWith("23 levels made anew: 23 new grounds. ", StringComparison.Ordinal),
                "With it the homeworlds open, ticked, each a new ground: " + Find<TextBlock>(dialog, "YotdRandomGamePlanNote").Text);
            homeworlds.IsChecked = false; Pump();
            Check(!homeworld.IsEnabled && homeworld.IsChecked == false && Find<TextBlock>(dialog, "YotdRandomGamePlanNote").Text!.StartsWith("19 levels made anew", StringComparison.Ordinal), "Without it they close again.");
            Find<ComboBox>(dialog, "YotdRandomGameGrounds").SelectedIndex = 2; Pump();
            Check((Find<CheckBox>(dialog, "YotdRandomGameLevel1").Content as string) == "Sunny Villa (objects re-laid)", "Every ground kept: Sunny Villa's objects re-laid instead.");
            Find<ComboBox>(dialog, "YotdRandomGameGrounds").SelectedIndex = 1; Pump();
            Check(homeworlds.IsChecked == false && (Find<CheckBox>(dialog, "YotdRandomGameLevel1").Content as string) == "Sunny Villa (new ground)" && !Find<TextBlock>(dialog, "YotdRandomGamePlanNote").Text!.Contains("eggs to pick up"),
                "A new ground where tasks allow: new grounds, no eggs to pick up promised, homeworlds left as chosen.");
            Find<ComboBox>(dialog, "YotdRandomGameGrounds").SelectedIndex = 0; Pump();
            Check(homeworlds.IsChecked == true, "Choosing everything new again ticks \"homeworlds too\".");
            homeworlds.IsChecked = false; Pump();
            var seed = Find<TextBox>(dialog, "YotdRandomGameSeed");
            seed.Text = "0"; Pump();
            Check(Find<TextBlock>(dialog, "YotdRandomGameSeedError").IsVisible && !Find<Button>(dialog, "YotdRandomGameMake").IsEnabled,
                "A zero seed disables Make Game and explains how to fix the seed.");
            seed.Text = "4242";
            Find<Button>(dialog, "YotdRandomGameNewSeed").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
            var campaignRoll = seed.Text;
            Find<Button>(dialog, "YotdRandomGameSeedUndo").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
            var redoSeed = Find<Button>(dialog, "YotdRandomGameSeedRedo");
            Check(seed.Text == "4242" && redoSeed.IsEnabled && redoSeed.Bounds.Width > 0 && seed.Bounds.Width >= 100, "The last seed can be restored and both history buttons fit");
            redoSeed.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
            Check(seed.Text == campaignRoll && !redoSeed.IsEnabled, "Redo brings back the same roll");
            Find<Button>(dialog, "YotdRandomGameSeedUndo").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
            if (Environment.GetEnvironmentVariable("SPYRO_CAPTURE_PREVIEWS") is { Length: > 0 } captureFolder)
            {
                Directory.CreateDirectory(captureFolder);
                var sizeBox = Find<ComboBox>(dialog, "YotdRandomGameSize");
                int previousSize = sizeBox.SelectedIndex;
                sizeBox.SelectedIndex = 2; Pump();
                using var campaignShot = dialog.CaptureRenderedFrame();
                campaignShot?.Save(Path.Combine(captureFolder, "YotdRandomGame.png"));
                sizeBox.SelectedIndex = previousSize; Pump();
            }
            Find<CheckBox>(dialog, "YotdRandomGameLevel1").IsChecked = false;
            Find<ComboBox>(dialog, "YotdRandomGameSize").SelectedIndex = 1;
            yotdKinds.SelectedIndex = Array.FindIndex(MainWindow.RandomLevelKinds, k => k.Style == LevelStyle.Ruins);
            Find<ComboBox>(dialog, "YotdRandomGameLayout").SelectedIndex = 4;
            Find<ComboBox>(dialog, "YotdRandomGamePaths").SelectedIndex = 2;
            Find<ComboBox>(dialog, "YotdRandomGameSkies").SelectedIndex = 1;
            Find<ComboBox>(dialog, "YotdRandomGameSongs").SelectedIndex = 1;
            Pump();
            Find<Button>(dialog, "YotdRandomGameMake").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Wait(() => task.IsCompleted);
            var asked = task.Result!.Options;
            Check(asked.Game.Seed == 4242 && asked.Game.Levels!.Count == 18 && !asked.Game.Levels.Contains(1) && asked.NewGrounds && asked.EverythingNew && !asked.Homeworlds && asked.Game.Size == LevelSize.Medium
                && asked.Songs == YotdSongShuffle.Shuffle && asked.Skies == YotdSkyShuffle.Shuffle && !asked.Game.AllGamesObjects && task.Result.Only == null,
                "Make Game asks for the seed, levels, size, songs and skies chosen.");
            Check(asked.Game.Terrain == new RandomGameTerrain(LevelStyle.Ruins, "courts", LevelPaths.Never),
                "Make Game applies the chosen Year of the Dragon terrain, layout and path policy.");

            // With the other games' discs: their objects and songs can be asked for.
            MainWindow.YotdOtherDiscsForTesting = () => new("spyro1.bin", "spyro2.bin");
            task = (Task<MainWindow.YotdRandomGameRequest?>)Invoke(window, "YotdRandomGameWindowAsync", [null])!;
            dialog = Dialog(window, "YotdRandomGameDialog");
            Check(Find<ComboBox>(dialog, "YotdRandomGameObjectsFrom").SelectedIndex == 1 && Find<ComboBox>(dialog, "YotdRandomGameSongs").SelectedIndex == 2,
                "With the other games' discs a new game takes all three games' objects and songs.");
            Find<ComboBox>(dialog, "YotdRandomGameObjectsFrom").SelectedIndex = 1;
            Find<ComboBox>(dialog, "YotdRandomGameSongs").SelectedIndex = 2;
            Find<ComboBox>(dialog, "YotdRandomGameSkies").SelectedIndex = 2;
            Pump();
            Check(Find<TextBlock>(dialog, "YotdRandomGamePlanNote").Text!.Contains("Spyro the Dragon's and Spyro 2's kinds doing their jobs"), "With all three games' objects the plan line says what they do.");
            Find<Button>(dialog, "YotdRandomGameMake").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Wait(() => task.IsCompleted);
            asked = task.Result!.Options;
            Check(asked.Game.AllGamesObjects && asked.Songs == YotdSongShuffle.AllGames && asked.Skies == YotdSkyShuffle.AllGames, "All three games' objects, songs and skies are asked for.");

            // A game made before: one level again.
            var previous = YotdRandomGameRecord.From(asked, [new RandomGameMade { LevelId = 4, Place = "Seashell Shore", Name = "Seashell Shore", Kind = "objects re-laid", Made = true, Treasure = 400, TreasureWanted = 400 },
                new RandomGameMade { LevelId = 13, Place = "Bamboo Terrace", Name = "QUIET FOLD", Kind = "a new ground", Made = true, Treasure = 400, TreasureWanted = 400 }]);
            task = (Task<MainWindow.YotdRandomGameRequest?>)Invoke(window, "YotdRandomGameWindowAsync", [previous])!;
            dialog = Dialog(window, "YotdRandomGameDialog");
            Check(Find<TextBox>(dialog, "YotdRandomGameSeed").Text == asked.Game.Seed.ToString() && Find<ComboBox>(dialog, "YotdRandomGameAgainLevel").ItemCount == 2
                && Find<ComboBox>(dialog, "YotdRandomGameSongs").SelectedIndex == 2, "A game made before: its seed and choices, and its levels to make again.");
            Find<ComboBox>(dialog, "YotdRandomGameAgainLevel").SelectedIndex = 1;
            Find<Button>(dialog, "YotdRandomGameAgain").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Wait(() => task.IsCompleted);
            Check(task.Result is { Only: 13, AnotherWay: true }, "Make It Again asks for that level alone, another way.");

            // The Random Objects window.
            var objectsTask = (Task<(long Seed, bool AllGames)?>)Invoke(window, "YotdRandomObjectsWindowAsync", [YearOfTheDragonLevels.All[4]])!;
            dialog = Dialog(window, "YotdRandomObjectsDialog");
            Check(Find<TextBlock>(dialog, "YotdRandomObjectsNote").Text!.Contains("Its eggs, people, keys and everything else stay") && Find<ComboBox>(dialog, "YotdRandomObjectsFrom").ItemCount == 2,
                "Random Objects says what moves on a level's own ground and offers all three games' kinds.");
            Find<TextBox>(dialog, "YotdRandomObjectsSeed").Text = "abc"; Pump();
            Check(!Find<Button>(dialog, "YotdRandomObjectsMake").IsEnabled &&
                Find<TextBlock>(dialog, "YotdRandomObjectsSeedError").IsVisible, "Invalid object seeds are rejected");
            Find<TextBox>(dialog, "YotdRandomObjectsSeed").Text = "99";
            Find<ComboBox>(dialog, "YotdRandomObjectsFrom").SelectedIndex = 1;
            Find<Button>(dialog, "YotdRandomObjectsMake").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Wait(() => objectsTask.IsCompleted);
            Check(objectsTask.Result == (99L, true), "Place Objects asks for the seed and all three games' kinds.");

            // The Random Level window's objects line: this game's or all three games'.
            var host = new YotdRandomHost(YearOfTheDragonLevels.All[1], null);
            var levelTask = (Task)Invoke(window, "RandomLevelWindowAsync", false, null!, host)!;
            dialog = Dialog(window, "YotdGroundDialog");
            var objects = Find<ComboBox>(dialog, "YotdGroundObjects");
            Check(objects.ItemCount == 2 && Find<TextBlock>(dialog, "YotdGroundObjectsNote").Text == MainWindow.YotdObjectsNote, "Random Level Here offers this game's objects or all three games'.");
            objects.SelectedIndex = 1; Pump();
            // The user can only accept the current, completed preview.
            Wait(() => Find<Button>(dialog, "YotdGroundMake").IsEnabled, 60);
            Find<Button>(dialog, "YotdGroundMake").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Wait(() => levelTask.IsCompleted, 60);
            var (choice, _) = ((Task<(MainWindow.RandomLevelChoice? Choice, RandomLevelResult? Preview)>)levelTask).Result;
            Check(choice is { YotdAllGames: true, Place: MainWindow.RandomLevelPlace.YotdGround }, "Choosing all three games' asks for the other games' kinds to be swapped in.");

            // From Make until the first level: the other games' looks are measured (the first time only). It is said at once, a
            // second game is turned away, Stop changes nothing, and a failure leaves the tab free. (A disc nothing reads.)
            var madeUp = (MadeUpGame)window.GetType().GetField("_yotdSource", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(window)!;
            madeUp.Disc = (YearOfTheDragonDisc)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(YearOfTheDragonDisc));
            string Line() => Find<TextBlock>(window!, "YotdStatus").Text ?? "";
            bool Free() => Find<Button>(window!, "YotdCreateBinButton").IsEnabled && Find<Button>(window!, "YotdSaveButton").IsEnabled;
            string recordFile = YotdRandomGameRecord.PathFor(root), before = window.YotdEditsForTesting.ToJson();
            (Task Game, TaskCompletionSource<RandomLevelLooks> Looks) Make()
            {
                var looks = new TaskCompletionSource<RandomLevelLooks>();
                window!.RandomLevelLooksMeasuringForTesting = told => { told?.Report("Measuring the look of Glimmer…"); return looks.Task; };
                // (The window's answer, given once: what follows is as the user has it.)
                window.YotdRandomGameChoiceForTesting = () => { window.YotdRandomGameChoiceForTesting = null; return new(new() { Game = new RandomGameOptions { Seed = 7, Levels = [1], Looks = LookGames.AllGames } }); };
                var game = window.YotdRandomGameAsync(); Pump(); Pump();
                return (game, looks);
            }
            var (game, looks) = Make();
            var shown = Dialog(window, "YotdRandomGameProgress");
            var second = window.YotdRandomGameAsync(); Pump();
            Check(!game.IsCompleted && Line() == MainWindow.MeasuringLooksWords && Find<TextBlock>(shown, "YotdRandomGameProgressText").Text == MainWindow.MeasuringLooksWords
                && second.IsCompletedSuccessfully && window.OwnedWindows.Count == 1 && !Free(), "Make says at once that the looks are measured, and a second game is turned away meanwhile: " + Line());
            Find<Button>(shown, "YotdRandomGameStop").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
            looks.SetResult(RandomLevelLooks.Spyro1Only);
            Wait(() => game.IsCompleted);
            Check(game.IsCompletedSuccessfully && Line() == "Random Game stopped. Nothing was changed." && window.OwnedWindows.Count == 0 && Free() && !File.Exists(recordFile)
                && window.YotdEditsForTesting.ToJson() == before, "Stop while the looks are measured: nothing changed, the tab free again: " + Line());
            (game, looks) = Make();
            looks.SetException(new InvalidOperationException("The looks could not be read."));
            Wait(() => game.IsCompleted);
            Check(game.IsFaulted && window.OwnedWindows.Count == 0 && Free() && !File.Exists(recordFile) && window.YotdEditsForTesting.ToJson() == before,
                "Looks that can't be measured: nothing changed, the tab free again.");
            (game, looks) = Make();
            Check(!game.IsCompleted && Line() == MainWindow.MeasuringLooksWords, "and Make is taken again.");
            Find<Button>(Dialog(window, "YotdRandomGameProgress"), "YotdRandomGameStop").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            looks.SetResult(RandomLevelLooks.Spyro1Only);
            Wait(() => game.IsCompleted);
            window.RandomLevelLooksMeasuringForTesting = null; madeUp.Disc = null;
            Console.WriteLine($"YOTD_RANDOM_GAME_UI_OK checks={checks}");
        }
        finally
        {
            MainWindow.YotdSourceForTesting = null;
            MainWindow.YotdNoticeAnswerForTesting = null;
            MainWindow.YotdOtherDiscsForTesting = null;
            try { window?.Close(); Pump(); } catch { }
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE", workspace);
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_RELEASE", release);
            try { Directory.Delete(root, true); } catch (IOException) { }
        }
    }

    /// <summary>The new objectives in the editor: the first made level that has some, opened; who asks and what is lost stand in the list and
    /// the view with their words, and what they stand for doesn't; one is moved and turned, a lost animal and a whole objective are taken
    /// out, and all is put back.</summary>
    private static void ObjectivesInEditor(MainWindow window, string outDir, Action<string> say, Action<bool, string> check)
    {
        var level = YearOfTheDragonLevels.All.FirstOrDefault(l => window.YotdEditsForTesting.Find(l.Index, 0)?.NewGround?.Tasks is { Count: > 0 });
        if (level == null) return;
        Find<Button>(window, $"YotdNavigatorArea_{level.Index}_0").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Wait(() => window.YotdAreaForTesting?.Key == $"{level.Index:00}.0", 300); Pump();
        string all = window.YotdEditsForTesting.ToJson();
        var edits = window.YotdEditsForTesting.Find(level.Index, 0)!;
        var view = (EditorViewport)typeof(MainWindow).GetField("_yotdViewport", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(window)!;
        List<YotdObjectRow> Rows() => [.. window.YotdRowsForTesting.Where(r => r.Task != null)];
        Spyro.Editor.Core.Scene.Moby Marker(YotdObjectRow row) => view.Mobys.First(m => m.Index == row.Index);
        void Shot(string name, YotdObjectRow row)
        {
            view.FocusMobys([Marker(row)]); view.SelectMoby(Marker(row), true);
            for (int i = 0; i < 6; i++) { Pump(); System.Threading.Thread.Sleep(60); }
            using var picture = window.CaptureRenderedFrame(); picture?.Save(Path.Combine(outDir, $"yotd-objective-{name}.png"));
        }
        var tasks = edits.NewGround!.Tasks!;
        check(Rows().Count == tasks.Sum(t => 1 + (t.Friend != null ? 1 : 0) + (t.Places?.Count ?? 0)), $"{level.Name}: everybody of the new objectives is in the list");
        check(Rows().Where(r => r.TaskPart == 0).All(r => r.Name.Contains("asks to")), $"{level.Name}: the list says what each asks for");
        var names = tasks.Select(t => YearOfTheDragonEverythingNew.EggName(level, t.Orb)).ToList();
        check(!window.YotdRowsForTesting.Any(r => r.TaskEgg && names.Any(n => r.Name.EndsWith(": " + n, StringComparison.Ordinal))), $"{level.Name}: an egg somebody gives doesn't lie there too");
        foreach (var asks in Rows().Where(r => r.TaskPart == 0)) { say($"  {level.Name}: {asks.Name}"); Shot($"{level.Index}-{asks.Task!.Kind}".ToLowerInvariant(), asks); }

        var who = Rows().First(r => r.TaskPart == 0); var task = who.Task!; var at = task.Position; int heading = task.Heading;
        window.MoveYotdObject(Marker(who), 10, 0, 0);
        check(MathF.Abs(task.Position.X - at.X - 10) < 0.01f, $"{level.Name}: who asks can be moved");
        window.TurnYotdObject(Marker(who), heading + 32 & 0xFF);
        check(task.Heading == (heading + 32 & 0xFF), $"{level.Name}: and turned");
        if (Rows().FirstOrDefault(r => r.TaskPart >= 2) is { } lost)
        {
            int need = lost.Task!.Need, places = lost.Task.Places!.Count; Shot($"{level.Index}-lost", lost);
            window.RemoveYotdObject(lost);
            check(lost.Task.Places.Count == places - 1 && lost.Task.Need == Math.Min(need, places - 1), $"{level.Name}: with a lost animal taken out one fewer is asked for");
        }
        int count = tasks.Count, objects = window.YotdRowsForTesting.Count(r => r.Task == null);
        window.RemoveYotdObject(Rows().First(r => r.Task == task && r.TaskPart == 0));
        check((edits.NewGround!.Tasks?.Count ?? 0) == count - 1 && window.YotdRowsForTesting.Count(r => r.Task == null) > objects, $"{level.Name}: with the person taken out the egg lies there to be picked up");
        for (int i = 0; i < 6 && window.YotdEditsForTesting.ToJson() != all; i++) window.UndoYotdChange();
        check(window.YotdEditsForTesting.ToJson() == all && Rows().Count > 0, $"{level.Name}: Undo puts it all back");
    }

    /// <summary>Lab (discs needed; run with the project as SPYRO_EDITOR_WORKSPACE and from the repository root):
    /// --yotd-random-game-lab &lt;out folder&gt; [seed] [levels, comma separated]: the project's Year of the Dragon disc opened on
    /// the tab, Random Game made (all three games' objects, songs and skies; YOTD_RG_GROUNDS=0 keeps every ground,
    /// YOTD_RG_HOMEWORLDS=1 makes the homeworlds too), every level
    /// asked for checked (made, gems adding up, the record), one level made again the same way (the same edits), Create BIN
    /// into the out folder (the BIN kept for the emulator), each built level read back (its gems as placed).</summary>
    internal static void RunLab(string outDir, long seed, IReadOnlyList<int>? levels)
    {
        outDir = Path.GetFullPath(outDir);
        Directory.CreateDirectory(outDir);
        string project = Environment.GetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE") ?? throw new InvalidOperationException("Set SPYRO_EDITOR_WORKSPACE to the project.");
        Environment.CurrentDirectory = project;
        RandomSourcesLab.BonusDiscs(project);
        Environment.SetEnvironmentVariable("SPYRO_EDITOR_RELEASE", "1");
        var log = new List<string>();
        void Say(string line) { Console.WriteLine(line); log.Add(line); }
        bool failed = false;
        void Check(bool ok, string what) { Say((ok ? "ok: " : "FAILED: ") + what); failed |= !ok; }
        var window = new MainWindow { Width = 1440, Height = 900 };
        window.Show(); Pump();
        try
        {
            window.SelectEditorGame(EditorGame.YearOfTheDragon); Pump();
            // (YOTD_RG_DISC=<Year of the Dragon disc>, YOTD_RG_S1=<Spyro the Dragon disc>: the discs, for a throwaway project.)
            if (Environment.GetEnvironmentVariable("YOTD_RG_DISC") is { Length: > 0 } yotdDisc)
                YearOfTheDragonDiscLocator.Configure(new Spyro.Editor.Core.Workspace.EditorWorkspace(project), yotdDisc);
            if (Environment.GetEnvironmentVariable("YOTD_RG_S1") is { Length: > 0 } s1Disc)
                ((TextBox)typeof(MainWindow).GetField("_discImagePathBox", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(window)!).Text = s1Disc;
            // (YOTD_RG_S2=<Spyro 2 disc>: power-ups take their look from it.)
            if (Environment.GetEnvironmentVariable("YOTD_RG_S2") is { Length: > 0 } s2Disc)
                Spyro.Editor.Core.Spyro2.Spyro2DiscLocator.Configure(new Spyro.Editor.Core.Workspace.EditorWorkspace(project), s2Disc);
            MainWindow.YotdDiscPickerForTesting = () => Task.CompletedTask;
            MainWindow.YotdNoticeAnswerForTesting = (h, t, b) => { Say("NOTICE " + h + ": " + t); return 0; };
            MainWindow.YotdOutputFolderForTesting = outDir;
            ((MenuFlyout)Find<Button>(window, "YotdMenu").Flyout!).Items.OfType<MenuItem>().Single(i => (i.Header as string) == "Open Game…").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            // (A new project reads the disc first; its levels come a moment later.)
            try { Wait(() => window.GetLogicalDescendants().OfType<Button>().Any(b => b.Name == "YotdNavigatorArea_1_0"), 300); }
            catch (TimeoutException) { Say("No levels: " + Find<TextBlock>(window, "YotdStatus").Text + " | " + string.Join(", ", window.GetLogicalDescendants().OfType<Button>().Select(b => b.Name).Where(n => n?.StartsWith("Yotd", StringComparison.Ordinal) == true).Take(40))); throw; }
            Find<Button>(window, "YotdNavigatorArea_1_0").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            try { Wait(() => window.YotdAreaForTesting?.Key == "01.0", 300); } catch (TimeoutException) { Say("Not opened: " + Find<TextBlock>(window, "YotdStatus").Text + " | area " + window.YotdAreaForTesting?.Key); throw; }
            // YOTD_RG_OPEN=1: nothing made; Create BIN for the project as it is, Fix It pressed when the editor offers it.
            if (Environment.GetEnvironmentVariable("YOTD_RG_OPEN") == "1")
            {
                MainWindow.GroundingAnswerForTesting = (text, _) => { Say("FIX IT: " + text); return 0; };
                try { var made = window.CreateYotdBinAsync(); Wait(() => made.IsCompleted, 3600); made.GetAwaiter().GetResult(); }
                finally { MainWindow.GroundingAnswerForTesting = null; }
                Say("Create BIN: " + Find<TextBlock>(window, "YotdStatus").Text);
                return;
            }
            // The windows as the user sees them (then cancelled).
            void Picture(Window w, string file) { Pump(); Pump(); w.InvalidateVisual(); Pump(); using var image = w.CaptureRenderedFrame(); image?.Save(Path.Combine(outDir, file)); }
            var shownGame = window.YotdRandomGameAsync();
            var gameDialog = Dialog(window, "YotdRandomGameDialog");
            Picture(gameDialog, "yotd-random-game-window.png");
            Find<Button>(gameDialog, "YotdRandomGameCancel").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Wait(() => shownGame.IsCompleted, 60);
            var shownObjects = window.YotdRandomObjectsAsync();
            var objectsDialog = Dialog(window, "YotdRandomObjectsDialog");
            Picture(objectsDialog, "yotd-random-objects-window.png");
            Find<Button>(objectsDialog, "YotdRandomObjectsCancel").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Wait(() => shownObjects.IsCompleted, 60);
            // YOTD_RG_POWERS=1: power-ups and Midnight Mountain's shrines. YOTD_RG_PLAIN=1: the levels' own songs and skies and only Year of the Dragon's objects (the new grounds alone).
            bool plain = Environment.GetEnvironmentVariable("YOTD_RG_PLAIN") == "1";
            var options = new YotdRandomGameOptions
            {
                Game = new RandomGameOptions
                {
                    Seed = seed, Levels = levels ?? [.. YotdRandomGame.Randomized.Select(l => l.Index)], Kinds = LookGames.BothGames, Looks = LookGames.AllGames,
                    AllGamesObjects = !plain, BothGamesObjects = !plain,
                    Size = Environment.GetEnvironmentVariable("YOTD_RG_MEDIUM") == "1" ? LevelSize.Medium : LevelSize.Small,
                    Difficulty = LevelDifficulty.Medium, Powers = Environment.GetEnvironmentVariable("YOTD_RG_POWERS") == "1",
                },
                NewGrounds = Environment.GetEnvironmentVariable("YOTD_RG_GROUNDS") != "0", Songs = plain ? YotdSongShuffle.Own : YotdSongShuffle.AllGames, Skies = plain ? YotdSkyShuffle.Own : YotdSkyShuffle.AllGames,
                Homeworlds = Environment.GetEnvironmentVariable("YOTD_RG_HOMEWORLDS") == "1",
                EverythingNew = Environment.GetEnvironmentVariable("YOTD_RG_ALLNEW") == "1",
                FlyIn = Environment.GetEnvironmentVariable("YOTD_RG_FLYIN") == "1",
            };
            var clock = System.Diagnostics.Stopwatch.StartNew();
            options = options with { Game = RandomSourcesLab.Select(options.Game) };
            window.YotdRandomGameChoiceForTesting = () => new(options);
            // YOTD_RG_EXTRA=1: the window's Extra homeworld box ticked.
            if (Environment.GetEnvironmentVariable("YOTD_RG_EXTRA") == "1")
                typeof(MainWindow).GetField("_yotdExtraHomeworldAsked", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.SetValue(window, (bool?)true);
            // YOTD_RG_DRAGONS / YOTD_RG_ORBS: the window's "Collectibles over the whole game" counts.
            if (int.TryParse(Environment.GetEnvironmentVariable("YOTD_RG_DRAGONS"), out int dragons) | int.TryParse(Environment.GetEnvironmentVariable("YOTD_RG_ORBS"), out int orbs))
                window.YotdObjectivesCountForTesting = () => (dragons, orbs);
            var task = window.YotdRandomGameAsync(); Wait(() => task.IsCompleted, 4 * 3600);
            task.GetAwaiter().GetResult();
            Say($"random game ({clock.Elapsed.TotalMinutes:0.0} min): {Find<TextBlock>(window, "YotdStatus").Text}");
            Picture(window, "yotd-tab-after-random-game.png");
            var record = window.LastYotdRandomGameForTesting ?? throw new InvalidOperationException("No random game was made.");
            foreach (var m in record.Made)
                Say($"  {m.Place}: {(!m.Made ? "not made" : m.Kind == "a new ground" ? $"{m.Kind}: {m.Name} ({m.Look}, seed {m.Seed}, {m.Size}, {m.Faces} faces), gems {m.Treasure}/{m.TreasureWanted}" : $"{m.Kind} (seed {m.Seed}), gems {m.Treasure}/{m.TreasureWanted}")}{(m.Notes.Count > 0 ? " · " + string.Join(" ", m.Notes) : "")}");
            foreach (var s in record.SongsAndSkies) Say("  " + s);
            // Supercharge tracks, metal chests and fly-ins in the levels made.
            foreach (var m in record.Made.Where(m => m.Made))
            {
                var mainEdits = window.YotdEditsForTesting.Find(m.LevelId, 0);
                int tracks = YearOfTheDragonSupercharge.Runs(mainEdits?.NewGround, m.Place).Count, chests = mainEdits?.Foreign.Count(f => f.Kind == YearOfTheDragonSupercharge.MetalChestKind) ?? 0;
                if (tracks > 0 || chests > 0 || mainEdits?.FlyIn == true) Say($"  {m.Place}: {tracks} supercharge track(s), {chests} metal chest(s){(mainEdits?.FlyIn == true ? ", a fly-in" : "")}");
            }
            foreach (var s in record.TaskEggs ?? []) Say("  task: " + s);
            Say("  logic: " + record.Logic);
            Check(record.Made.Count == options.Game.Levels!.Count && record.Made.All(m => m.Made), "every level asked for is made");
            Check(record.Made.All(m => m.Treasure == m.TreasureWanted && m.TreasureWanted > 0), "every level's gems add up to its total");
            Check(record.Made.Where(m => YotdRandomGame.NewGroundLevels.Contains(m.LevelId) && options.NewGrounds).All(m => m.Kind == "a new ground") || record.Made.Any(m => m.Notes.Any(n => n.Contains("keeps its own ground"))),
                "the levels that can take a new ground got one (or say why not)");
            Check(record.Made.Where(m => m.Kind == "a new ground").All(m =>
                    m.Notes.All(note => !note.StartsWith($"{m.Place} can't take that ground:", StringComparison.Ordinal))),
                "accepted layouts omit errors from discarded attempts");
            Check(YotdRandomGameRecord.Read(project)?.Made.Count == record.Made.Count, "random-game-yotd.json");
            var stopped = record.Made.Select(m => (string?)Invoke(window, "YotdLevelRefusal", [YearOfTheDragonLevels.All[m.LevelId], null, null])).OfType<string>().ToList();
            Check(stopped.Count == 0, $"Create BIN takes every level the game says it made ({record.Made.Count - stopped.Count} of {record.Made.Count})" + string.Concat(stopped.Select(s => " · " + s)));
            File.WriteAllText(Path.Combine(outDir, "random-game-yotd.json"), record.ToJson());
            File.Copy(YotdEdits.WorkspacePath(project), Path.Combine(outDir, "yotd-edits.json"), true);
            ObjectivesInEditor(window, outDir, Say, Check);
            // One level again the same way: the same edits.
            var first = record.Made.FirstOrDefault(m => m.Kind == "a new ground" && m.Dragons + m.Orbs > 0)
                ?? record.Made.FirstOrDefault(m => m.Kind == "a new ground") ?? record.Made[0];
            string? before = window.YotdEditsForTesting.Find(first.LevelId, 0)?.NewGround?.Name;
            string Asked() => System.Text.Json.JsonSerializer.Serialize(window.YotdEditsForTesting.Find(first.LevelId, 0)?.NewGround?.Tasks);
            string askedBefore = Asked();
            string editsBefore = window.YotdEditsForTesting.ToJson();
            string recordPath = YotdRandomGameRecord.PathFor(project);
            string routePath = Spyro.Editor.Core.Logic.RandomGameRoute.PathFor(project, "yotd");
            string recordBefore = File.ReadAllText(recordPath), routeBefore = File.ReadAllText(routePath);
            window.YotdRandomGameChoiceForTesting = () => new(options, first.LevelId, false);
            task = window.YotdRandomGameAsync(); Wait(() => task.IsCompleted, 3600);
            task.GetAwaiter().GetResult();
            string? again = window.YotdEditsForTesting.Find(first.LevelId, 0)?.NewGround?.Name;
            Check(again == before, $"{first.Place} made again the same way: the same ground ({before})" + (again == before ? "" : $", not {again}"));
            Check(Asked() == askedBefore, $"{first.Place} made again the same way: the same new objectives" + (Asked() == askedBefore ? "" : $", not {Asked()} for {askedBefore}"));
            if (first.Dragons + first.Orbs > 0)
            {
                var area = window.YotdEditsForTesting.Find(first.LevelId, 0)!;
                var remade = YotdRandomGameRecord.Read(project)!.Made.Single(m => m.LevelId == first.LevelId);
                Check(Find<TextBlock>(window, "YotdStatus").Text!.StartsWith("Random Game made:", StringComparison.Ordinal)
                    && YearOfTheDragonObjectives.RandomIn(area) == (first.Dragons, first.Orbs)
                    && remade.Dragons == first.Dragons && remade.Orbs == first.Orbs,
                    "Making a level again keeps its campaign dragons and orbs in the level and in the saved report.");
            }
            window.UndoYotdChange();
            Check(window.YotdEditsForTesting.ToJson() == editsBefore && File.ReadAllText(recordPath) == recordBefore && File.ReadAllText(routePath) == routeBefore,
                "Undo restored the edits, Random Game record and progression route together.");
            // Every level with a metal chest at a supercharge track, or a power-up's metal chest: made again, made again from
            // what 1.0.4 left behind when it could not, and given its own ground back. Its gems add up each time.
            // (YOTD_RG_CHESTS=0: left out, for a quicker run; =12,22: only those levels.)
            var chestLevels = Environment.GetEnvironmentVariable("YOTD_RG_CHESTS") is { Length: > 0 } only ? only.Split(',').Select(int.Parse).Where(n => n > 0).ToHashSet() : null;
            foreach (var m in record.Made.Where(m => m.Kind == "a new ground" && chestLevels?.Contains(m.LevelId) != false))
            {
                var level = YearOfTheDragonLevels.All[m.LevelId];
                int Chests(string kind) => window.YotdEditsForTesting.Find(m.LevelId, 0)?.Foreign.Count(f => f.Kind == kind) ?? 0;
                int chests = Chests(YearOfTheDragonSupercharge.MetalChestKind), boxes = Chests(Spyro.Editor.Core.Powers.YotdPowers.Box.Key);
                if (chests + boxes == 0) continue;
                string? Refusal() => (string?)Invoke(window, "YotdLevelRefusal", [level, null, null]);
                string? ground = window.YotdEditsForTesting.Find(m.LevelId, 0)!.NewGround!.Name;
                void Again(string what, string? name)
                {
                    window.YotdRandomGameChoiceForTesting = () => new(options, m.LevelId, false);
                    task = window.YotdRandomGameAsync(); Wait(() => task.IsCompleted, 3600);
                    task.GetAwaiter().GetResult();
                    var remade = YotdRandomGameRecord.Read(project)!.Made.Single(x => x.LevelId == m.LevelId);
                    var now = window.YotdEditsForTesting.Find(m.LevelId, 0);
                    Check(remade.Made && remade.Treasure == remade.TreasureWanted && now?.NewGround?.Name == name && Chests(YearOfTheDragonSupercharge.MetalChestKind) == chests && Chests(Spyro.Editor.Core.Powers.YotdPowers.Box.Key) == boxes && Refusal() is null,
                        $"{m.Place} (metal chests {chests}, power chests {boxes}) {what}: {now?.NewGround?.Name ?? "no new ground"}, gems {remade.Treasure}/{remade.TreasureWanted}, metal chests {Chests(YearOfTheDragonSupercharge.MetalChestKind)}, power chests {Chests(Spyro.Editor.Core.Powers.YotdPowers.Box.Key)}"
                        + (remade.Made ? "" : " · " + string.Join(" ", remade.Notes)));
                }
                Again("made again", ground);
                window.UndoYotdChange();
                var left = window.YotdEditsForTesting.Find(m.LevelId, 0)!;
                left.NewGround = null; left.Objects.Clear(); left.Start = null;
                Again("made again after 1.0.4 left its chest behind", ground);
                window.UndoYotdChange();
                if (chests > 0)
                {
                    left = window.YotdEditsForTesting.Find(m.LevelId, 0)!;
                    left.NewGround = null; left.Objects.Clear(); left.Start = null;
                    var relaid = window.RelayYotdLevelAsync(level, 5, allGames: false); Wait(() => relaid.IsCompleted, 600);
                    Check(relaid.Result != null && Chests(YearOfTheDragonSupercharge.MetalChestKind) == 0 && Refusal() is null, $"{m.Place}: Random Objects on its own ground takes a chest left behind out" + (relaid.Result == null ? ": " + Find<TextBlock>(window, "YotdStatus").Text : ""));
                    if (relaid.Result != null) window.UndoYotdChange();
                }
                // Another way: another ground, the power-up at its start.
                window.YotdRandomGameChoiceForTesting = () => new(options, m.LevelId, true);
                task = window.YotdRandomGameAsync(); Wait(() => task.IsCompleted, 3600);
                task.GetAwaiter().GetResult();
                Check(Refusal() is null && window.YotdEditsForTesting.Find(m.LevelId, 0)?.NewGround?.Name is { } another && another != ground,
                    $"{m.Place} made again another way: {window.YotdEditsForTesting.Find(m.LevelId, 0)?.NewGround?.Name ?? "no new ground"}, metal chests {Chests(YearOfTheDragonSupercharge.MetalChestKind)}, power chests {Chests(Spyro.Editor.Core.Powers.YotdPowers.Box.Key)}: {Refusal() ?? "Create BIN takes it"}");
                window.UndoYotdChange();
                // (The edits as the game made them.)
                Again("made again once more", ground);
                var back = window.PutBackYotdGroundAsync(); Wait(() => back.IsCompleted, 600);
                Check(window.YotdEditsForTesting.Find(m.LevelId, 0) is not { NewGround: not null } && Chests(YearOfTheDragonSupercharge.MetalChestKind) == 0 && Refusal() is null,
                    $"{m.Place}'s own ground back: {Refusal() ?? "Create BIN takes it"}");
                window.UndoYotdChange();
            }
            if (Environment.GetEnvironmentVariable("RANDOM_GAME_SIGN_TEST") is { Length: > 0 } hint)
            {
                var signs = window.YotdEditsForTesting.Areas.SelectMany(a => a.Foreign)
                    .Where(o => o.Kind == "spyro1:bonus:sign").ToArray();
                foreach (var sign in signs) sign.SignText = hint;
                Check(signs.Length != 0, "Chaos produced an editable Japanese sign");
                File.WriteAllText(Path.Combine(outDir, "authored-sign.json"), window.YotdEditsForTesting.ToJson());
            }
            var build = window.CreateYotdBinAsync(); Wait(() => build.IsCompleted, 3600);
            Say("Create BIN: " + Find<TextBlock>(window, "YotdStatus").Text);
            string cue = window.YotdLastCueForTesting ?? throw new InvalidOperationException("No game was made.");
            string bin = Path.ChangeExtension(cue, ".bin");
            foreach (var m in record.Made)
            {
                var level = YearOfTheDragonLevels.All[m.LevelId];
                var entry = YearOfTheDragonExport.ReadBuiltEntry(bin, level.WadEntry);
                var back = YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(level, 0), entry);
                var ground = window.YotdEditsForTesting.Find(m.LevelId, 0)?.NewGround;
                foreach (var chase in ground?.ThiefChases ?? [])
                {
                    var logic = YearOfTheDragonAreaData.Subfiles(entry, level.Name)[3];
                    int verified = 0;
                    var bytes = entry.AsSpan(logic.Offset, logic.Size).ToArray();
                    YearOfTheDragonThiefChase.Verify(bytes, level.Name, chase, _ => verified++);
                    if (level.Index == 13)
                    {
                        var file = YearOfTheDragonLogicFile.Parse(bytes, level.Name);
                        int state = file.Block(YearOfTheDragonLogicFile.ObjectBlock).Item1 + 8 + chase.Thief * YotdAreaObject.RecordBytes + 0x48;
                        Check(chase.TwoCircuits && chase.EggNumber == 5 && bytes[state] == 0 &&
                            back.Objects.Where(o => o.Class == 0x233).All(o =>
                                YearOfTheDragonNewGroundObjects.SafeForHatch(o.Position, o.Class, ground!.ThiefChases)),
                            "Bamboo Terrace starts the thief above ground and keeps ranged guards away from his reward");
                        bytes[state] = 50;
                        bool rejected = false;
                        try { YearOfTheDragonThiefChase.Verify(bytes, level.Name, chase, _ => { }); }
                        catch (InvalidDataException) { rejected = true; }
                        Check(rejected, "A hidden Bamboo Terrace thief fails the exported route check");
                    }
                    Check(verified == 1 + chase.Run.Count + chase.Alternate.Count &&
                        ground!.Eggs?.Contains(chase.EggNumber) != true,
                        $"{level.Name} keeps egg {chase.EggNumber} with the thief and both runs ({verified - 1} points) in the exported BIN");
                }
                Say($"  built {level.Name}: {back.Sectors.Sum(s => s.NearFaces.Count)} faces, {back.Objects.Count} objects, start {back.Start}");
            }
            Say("BIN: " + bin);
        }
        finally
        {
            MainWindow.YotdDiscPickerForTesting = null;
            MainWindow.YotdNoticeAnswerForTesting = null;
            MainWindow.YotdOutputFolderForTesting = null;
            File.WriteAllLines(Path.Combine(outDir, "random-game-lab.log"), log);
            try { window.Close(); Pump(); } catch { }
        }
        Console.WriteLine(failed ? "YOTD_RANDOM_GAME_LAB_FAILED" : "YOTD_RANDOM_GAME_LAB_OK");
    }

    private static Window Dialog(MainWindow window, string name)
    {
        Wait(() => window.OwnedWindows.Any(w => w.Name == name), 60);
        var dialog = window.OwnedWindows.First(w => w.Name == name); Pump();
        return dialog;
    }

    private static object? Invoke(object target, string name, params object?[] args) => target.GetType().GetMethod(name, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(target, args);
    private static T Find<T>(Control root, string name) where T : Control => root.GetLogicalDescendants().OfType<T>().Distinct().Single(c => c.Name == name);
    private static void Pump() { Dispatcher.UIThread.RunJobs(); }
    private static void Wait(Func<bool> predicate, int seconds = 20) { var until = DateTime.UtcNow.AddSeconds(seconds); while (!predicate()) { Pump(); if (DateTime.UtcNow > until) throw new TimeoutException(); Thread.Sleep(5); } Pump(); }
}
