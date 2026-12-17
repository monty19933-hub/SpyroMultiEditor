using System.Reflection;
using Avalonia.Headless;
using Spyro.Editor.Core.Universal;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Spyro.Editor.App.Views;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Logic;
using Spyro.Editor.Core.Levels;

/// <summary><c>--random-game-ui-only</c>: Create › Random Game… on a throwaway project with no disc (the game's level list
/// only). The real window: its choices, the places (the 17 ordinary levels ticked; homeworlds, bosses' levels and Gnasty's
/// Loot offered; flights and Gnasty's World greyed with why), each kind's whole-game total as the plan has it (80 dragons,
/// 12 eggs, 12,000 treasure, 100% and 120% with Gnasty's Loot), the same seed making the same plan as the planner's,
/// another seed another, the totals following the ticks and the other games' collectibles, Make refused without the disc
/// (and said), a game made before offering one of its levels again. Nothing is made and no disc is opened.</summary>
internal static class RandomGameUiCases
{
    internal static void Run()
    {
        int checks = 0;
        void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); checks++; }
        string root = Directory.CreateTempSubdirectory("spyro-random-game-ui-").FullName;
        string previousDir = Environment.CurrentDirectory;
        string? workspace = Environment.GetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE"), release = Environment.GetEnvironmentVariable("SPYRO_EDITOR_RELEASE");
        var catalog = LevelCatalog.Load(FindCatalogFolder());
        if (catalog.Levels.Count != 35) throw new InvalidOperationException("The game's level list was not found next to the test.");
        File.WriteAllText(Path.Combine(root, "spyro-level-catalog.json"), "{\"levels\":[]}");
        MainWindow? window = null;
        try
        {
            Environment.CurrentDirectory = root; Environment.SetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE", root); Environment.SetEnvironmentVariable("SPYRO_EDITOR_RELEASE", "1");
            window = new MainWindow(); window.Show(); Pump();
            Set(window, "_retailCatalog", catalog); Set(window, "_catalog", catalog); Set(window, "_currentLevel", catalog.FindByKey("artisans"));

            // Create › Random Game… is a command (the Create menu and the command search).
            var create = (Array)Invoke(window, "CreateActions")!;
            var labels = create.Cast<object>().Select(a => a.GetType().GetProperty("Label")!.GetValue(a)?.ToString()).ToList();
            Check(labels.Contains("Random Game…") && labels.IndexOf("Random Game…") == labels.IndexOf("Random Homeworld…") + 1, "Create has Random Game… after Random Homeworld…");

            // Exercise the same source picker used by all six dialogs, with all three donors enabled.
            foreach (var host in Enum.GetValues<SceneryGame>())
            {
                var panel = new StackPanel();
                var preset = new ComboBox();
                var picker = Invoke(window, "AddSourcePicker", panel, "Test", host, null, true, true, true, new Control[] { preset })!;
                RandomSources? Read() => (RandomSources?)picker.GetType().GetProperty("Value")!.GetValue(picker);
                CheckBox Field(string name) => Find<CheckBox>(panel, "Test" + name);
                Check(Read() == null, "simple mode by default");
                Field("Sources").IsChecked = true;
                Field("FromGemsSpyro1").IsChecked = false;
                Field("FromGemsSpyro3").IsChecked = false;
                Field("FromMusicSpyro2").IsChecked = false;
                Field("FromRewardsSpyro2").IsChecked = true;
                foreach (string job in new[] { "Objects", "Enemies" })
                    foreach (string game in new[] { "Spyro1", "Spyro2" }) Field("From" + job + game).IsChecked = false;
                Check(!preset.IsEnabled && Read() is { Gems: SourceGames.Spyro2, Objects: SourceGames.Spyro3, Enemies: SourceGames.Spyro3 } selected
                    && selected.Music == (SourceGames.Spyro1 | SourceGames.Spyro3)
                    && selected.Collectibles == (SourceGames.Spyro2 | RandomSources.Bit(host)), "independent donors and required objectives");
                Field("FromGemsSpyro2").IsChecked = false;
                Check(Read()!.Gems == SourceGames.Spyro2, "at least one game per row");
                var manual = Read();
                Click(Find<Button>(panel, "TestSaveMix"));
                Check(Find<Button>(panel, "TestLoadMix").IsEnabled, "saved mix is available");
                Click(Find<Button>(panel, "TestHostMix"));
                Check(Read() == new RandomSources(RandomSources.Bit(host), RandomSources.Bit(host), RandomSources.Bit(host),
                    RandomSources.Bit(host), RandomSources.Bit(host), RandomSources.Bit(host), RandomSources.Bit(host)), "host-only reset");
                Click(Find<Button>(panel, "TestLoadMix"));
                Check(Read() == manual, "source choices round-trip across a reset");
                var other = new StackPanel();
                var alt = Invoke(window, "AddSourcePicker", other, "Guest", SceneryGame.SpyroTheDragon, null, true, false, false, Array.Empty<Control>())!;
                Find<CheckBox>(other, "GuestSources").IsChecked = true;
                Click(Find<Button>(other, "GuestLoadMix"));
                Check(alt.GetType().GetProperty("Value")!.GetValue(alt) is RandomSources restored &&
                    restored.Gems == SourceGames.Spyro1 && restored.Enemies == SourceGames.Spyro1 &&
                    restored.Music == SourceGames.Spyro1 && restored.Terrain == SourceGames.All &&
                    restored.Collectibles == SourceGames.Spyro1, "another dialog adapts missing discs without losing layout styles");
                Click(Find<Button>(panel, "TestLoadMix"));
                Check(Read() == manual, "adapting a mix keeps the saved sources intact");
                Field("Chaos").IsChecked = true;
                Check(Read() is { Chaos: true, Collectibles: SourceGames.All, Music: SourceGames.All, Gems: SourceGames.All }, "Chaos uses all available games");
                var count = Find<ComboBox>(panel, "TestEggsPerLevel");
                count.SelectedIndex = 2;
                Check(Read() is { Chaos: true, EggsPerLevel: 3 }, "hunt size can be changed inside Chaos");
                Check(Read()!.ForHost(host, SourceGames.All, BonusAssets.DragonflyEggs).HuntSize == 3, "hunt survives a host change");
                Check(Read()!.ForHost(host, SourceGames.All, BonusAssets.None).HuntSize == 0, "missing disc disables hunt");
                count.SelectedIndex = 0;
                Field("Chaos").IsChecked = false;
                Check(Read() == manual, "leaving Chaos restores the hand-picked sources");
                Field("Chaos").IsChecked = true;
                Field("Sources").IsChecked = false;
                Check(Read() == null && preset.IsEnabled && Field("Chaos").IsChecked == false, "return to presets");
            }

            var opening = (Task)Invoke(window, "PocketStationAsync")!;
            Wait(() => window.OwnedWindows.Any(w => w.Name == "PocketNursery"), "the PocketStation window");
            var nursery = window.OwnedWindows.First(w => w.Name == "PocketNursery"); Pump(5);
            Check(Find<Button>(nursery, "PocketMap").IsEnabled && Find<Button>(nursery, "PocketResume").IsEnabled,
                "start a dragonfly hunt from a map or resume a previous transfer");
            Check(!Find<Button>(nursery, "PocketImport").IsEnabled && !Find<Button>(nursery, "PocketHatch").IsEffectivelyVisible,
                "no card import without a map and no hatching without a transfer");
            nursery.Close(); Wait(() => opening.IsCompleted, "PocketStation closed");
            opening.GetAwaiter().GetResult();

            // Optional lab fixture: an exported map, a synthetic US save with at least
            // two earned eggs and the Japanese program. Only temporary cards are written.
            if (Environment.GetEnvironmentVariable("SPYRO_NURSERY_TEST_DIR") is { Length: > 0 } test &&
                Environment.GetEnvironmentVariable("RANDOM_GAME_JAPAN") is { Length: > 0 } jp)
            {
                var transfer = PocketStation.Transfer(jp, Path.Combine(test, "hunt.eggs.json"), Path.Combine(test, "test.mcd"));
                Check(transfer.Pending >= 2, "at least two exported egg bits found on the fixture");
                transfer.Hatch(transfer.PendingEggs[0], 123);
                var copy = Path.Combine(root, "nursery.mcd");
                transfer.SaveNew(copy);
                var reopened = PocketStation.Resume(copy);
                var replayTask = (Task)Invoke(window, "ShowNurseryAsync", reopened)!;
                Wait(() => window.OwnedWindows.Any(w => w.Name == "PocketNursery"), "resume transfer");
                var dialogCard = window.OwnedWindows.First(w => w.Name == "PocketNursery");
                var replay = Find<Button>(dialogCard, "PocketReplay1");
                Check(replay.IsEffectivelyVisible && !Find<Button>(dialogCard, "PocketReplay2").IsEffectivelyVisible,
                    "replay appears for occupied slots only");
                int frames = 0;
                Click(replay);
                Check(!Find<Button>(dialogCard, "PocketHatch").IsEffectivelyEnabled, "no overlapping hatches");
                Wait(() =>
                {
                    if (replay.IsEffectivelyEnabled) return true;
                    dialogCard.InvalidateVisual(); Pump(3);
                    using var picture = dialogCard.CaptureRenderedFrame();
                    picture?.Save(Path.Combine(test, $"replay-{frames++:D3}.png"));
                    return false;
                }, "hatch replay");
                var comparison = Path.Combine(root, "replayed.mcd");
                reopened.SaveNew(comparison);
                Check(frames > 0 && File.ReadAllBytes(copy).SequenceEqual(File.ReadAllBytes(comparison)), "UI replay preserves card");
                Click(Find<Button>(dialogCard, "PocketBack"));
                Check(Find<Button>(dialogCard, "PocketMap").IsEffectivelyVisible, "back to transfer selection");
                dialogCard.Close(); Wait(() => replayTask.IsCompleted, "replay closed without unsaved edits");
                replayTask.GetAwaiter().GetResult();
            }

            // The window, with no disc: it shows the plan and says why it can't make the game yet.
            var task = (Task)Invoke(window, "RandomGameAsync")!;
            Wait(() => window.OwnedWindows.Any(w => w.Name == "RandomGameDialog"), "the Random Game window");
            var dialog = window.OwnedWindows.First(w => w.Name == "RandomGameDialog"); Pump(5);
            Check(dialog.Title == "Random Game" && dialog.CanResize, "the window is Random Game and can be resized");
            Check(Find<TextBlock>(dialog, "RandomGameRefusal").Text!.Contains("Open your original Spyro the Dragon disc", StringComparison.Ordinal) && !Find<Button>(dialog, "RandomGameMake").IsEnabled,
                "without the disc: said, and Make Game is greyed");
            var scroll = Find<ScrollViewer>(dialog, "RandomGameScroll");
            foreach (string pinned in new[] { "RandomGameMake", "RandomGameCancel", "RandomGameTotals" })
                Check(!Find<Control>(dialog, pinned).GetLogicalAncestors().Contains(scroll), pinned + " stays at the window's foot");
            CheckBox Box(int id) => Find<CheckBox>(dialog, "RandomGameLevel" + id);
            var all = RandomGameSlots.SpyroTheDragon;
            Check(all.All(s => dialog.GetLogicalDescendants().OfType<CheckBox>().Any(b => b.Name == "RandomGameLevel" + s.LevelId)), "every place of the game is listed");
            Check(RandomGameSlots.Ordinary.All(id => Box(id).IsChecked == true && Box(id).IsEnabled), "the 17 ordinary levels are ticked");
            Check(all.Where(s => s.Role == RandomGameRole.Flight).All(s => !Box(s.LevelId).IsEnabled && Box(s.LevelId).IsChecked == false && ToolTip.GetTip(Box(s.LevelId))?.ToString()?.Contains("flies") == true),
                "flight levels are greyed, and say why");
            Check(!Box(60).IsEnabled && ToolTip.GetTip(Box(60))?.ToString()?.Contains("end goal") == true, "Gnasty's World is greyed: its doorway's end goal");
            Check(new[] { 10, 20, 30, 40, 50, 14, 24, 34, 44, 54, 64 }.All(id => Box(id).IsEnabled && Box(id).IsChecked == false), "homeworlds, bosses' levels and Gnasty's Loot are offered, not ticked");
            Check(!Box(63).IsEnabled && ToolTip.GetTip(Box(63))?.ToString()?.Contains("ending") == true, "Gnasty Gnorc's level is greyed: the game ends there");
            Check(ToolTip.GetTip(Box(13))?.ToString() is { } town && town.Contains("4 dragons") && town.Contains("1 egg thief") && town.Contains("200 treasure"), "a place says what it holds");
            Check(ToolTip.GetTip(Box(11))?.ToString()?.Contains("a locked chest and its key") == true, "Stone Hill's locked chest is named");
            Check(ToolTip.GetTip(Box(14))?.ToString()?.Contains("has no boss") == true, "a boss's level says the boss doesn't come with it");

            string Totals() => Find<TextBlock>(dialog, "RandomGameTotals").Text ?? "";
            // The same seed: the planner's plan; another seed: another; the same again: the same.
            var seed = Find<TextBox>(dialog, "RandomGameSeed");
            seed.Text = "4242"; Pump(3);
            var shown = window.LastRandomGamePlanForTesting!;
            // (A new game's kinds: all three games', dealt over its levels; no other game's looks without their discs.)
            var expected = RandomGamePlanner.Make(new RandomGameOptions { Seed = 4242, Kinds = LookGames.AllGames });
            Check(shown.Levels.Count == 17 && shown.Levels.Count(l => l.Slot.SharesStartup) == 13 && shown.Levels.Zip(expected.Levels).All(p => p.First == p.Second), "the window's plan is the planner's for the seed (all 17 ordinary levels: 13 in short start-up places)");
            Check(shown.Levels.All(l => l.Level.Seed == RandomGamePlanner.SlotSeed(4242, l.LevelId)), "each level its place's seed");
            string Logic() => Find<TextBlock>(dialog, "RandomGameLogicPlan").Text ?? "";
            Check(Logic().StartsWith("This game can be finished: the 5 bosses and the ending (Gnasty Gnorc beaten) reached in 5 steps; every level can be reached (35 levels).", StringComparison.Ordinal) &&
                Logic().Contains("checked again with what each level really holds", StringComparison.Ordinal), "the plan is checked by the game's logic, in one line: " + Logic());
            string totals = Totals();
            int dragons = expected.Levels.Sum(l => l.Dragons), thieves = expected.Levels.Sum(l => l.Thieves), treasure = expected.Levels.Sum(l => l.Treasure), locked = expected.Levels.Count(l => l.LockedChest);
            Check(totals.Contains("17 levels made anew") && totals.Contains($"Dragons 80 ({dragons} in the new levels)") && totals.Contains($"Eggs 12 ({thieves} in the new levels)") &&
                  totals.Contains($"Treasure 12,000 ({treasure:N0} in the new levels)") && totals.Contains("100%") && totals.Contains("120% with Gnasty's Loot"), "the whole game's totals: " + totals);
            string note = Find<TextBlock>(dialog, "RandomGamePlanNote").Text!;
            Check(note.Contains($"{dragons} dragons, {thieves} egg thieves, {treasure:N0} treasure and {locked} locked chests", StringComparison.Ordinal) &&
                  !note.Contains("start-up", StringComparison.Ordinal) && note.Contains("The flight levels stay", StringComparison.Ordinal), "what the new levels hold, and why the others stay (no start-up room left out): " + note);
            seed.Text = "not a seed"; Pump(3);
            Check(Find<TextBlock>(dialog, "RandomGameSeedError").IsVisible && !Find<Button>(dialog, "RandomGameMake").IsEnabled,
                "An invalid seed is shown beside the field and disables Make Game.");
            seed.Text = "99"; Pump(3);
            Check(window.LastRandomGamePlanForTesting!.Levels.Zip(expected.Levels).All(p => p.First.LevelId == p.Second.LevelId && p.First.Level.Seed != p.Second.Level.Seed), "another seed: every level another");
            Click(Find<Button>(dialog, "RandomGameNewSeed"));
            Check(seed.Text != "99" && long.Parse(seed.Text!) is >= 1 and < 999_999_999, "New Seed rolls one");
            seed.Text = "4242"; Pump(3);
            Check(window.LastRandomGamePlanForTesting!.Levels.Zip(expected.Levels).All(p => p.First == p.Second), "back to the seed: the same plan");

            // The ticks and the choices follow into the plan and the totals.
            Box(11).IsChecked = false; Pump(3);
            Check(window.LastRandomGamePlanForTesting!.Levels.Count == 16 && Totals().Contains($"Dragons 80 ({dragons - 4} in the new levels)") && Totals().Contains("100%"), "Stone Hill not ticked: 16 levels, the game still 80 dragons and 100%");
            Click(Find<Button>(dialog, "RandomGameEverything"));
            var everything = window.LastRandomGamePlanForTesting!;
            Check(everything.Levels.Count == 28 && everything.For(10)?.Level.Doorways == 5 && everything.Levels.Count(l => l.Homeworld) == 5 && everything.Levels.Count(l => l.Slot.SharesStartup) == 19 && everything.For(63) == null && Totals().Contains("2,000 above 100%"),
                "everything that can be: 28 levels (the five homeworlds with their doorways, 19 short start-up places; Gnasty Gnorc's stays)");
            Check(Logic().StartsWith("This game can be finished:", StringComparison.Ordinal), "everything that can be: the plan can be finished: " + Logic());
            Click(Find<Button>(dialog, "RandomGameOrdinary"));
            Check(window.LastRandomGamePlanForTesting!.Levels.Zip(expected.Levels).All(p => p.First == p.Second), "Ordinary Levels: back to the seed's 17");
            Find<ComboBox>(dialog, "RandomGameDifficulty").SelectedIndex = 2; Pump(3);
            Find<ComboBox>(dialog, "RandomGameSize").SelectedIndex = 1; Pump(3);
            Find<CheckBox>(dialog, "RandomGameSwim").IsChecked = true; Pump(3);
            var styled = window.LastRandomGamePlanForTesting!;
            Check(styled.Levels.All(l => l.Level.Difficulty == LevelDifficulty.Hard && l.Level.Size == LevelSize.Small && l.Level.Swimming == true), "difficulty, size and swimming reach every level");
            var scenery = Find<ComboBox>(dialog, "RandomGameScenery");
            int allThree = scenery.ItemsSource!.Cast<object>().Select(o => o.ToString()).ToList().FindIndex(l => l!.StartsWith("All three games, always", StringComparison.Ordinal));
            Check(allThree > 0, "buildings and trees from all three games can be chosen");
            scenery.SelectedIndex = allThree; Pump(3);
            Check(window.LastRandomGamePlanForTesting!.Levels.All(l => l.Level.SceneryFrom == SceneryFrom.AllGames), "all three games' buildings and trees reach every level");
            var kinds = Find<ComboBox>(dialog, "RandomGameKinds");
            var kindItems = kinds.Items.Cast<ComboBoxItem>().Select(o => o.Content?.ToString()).ToList();
            Check(kinds.ItemCount == MainWindow.RandomLevelKinds.Length && kindItems[4]!.Contains("all three games", StringComparison.Ordinal) && kindItems[3]!.Contains("Year of the Dragon", StringComparison.Ordinal) && kinds.SelectedIndex == 4,
                "kinds: Spyro the Dragon's, Spyro 2's, both games', Year of the Dragon's, all three games' (a new game: all three games')");
            kinds.SelectedIndex = 2; Pump(3);
            Check(window.LastRandomGamePlanForTesting!.Levels.All(l => l.Level.Kinds == LookGames.BothGames), "both games' kinds reach every level");
            kinds.SelectedIndex = Array.FindIndex(MainWindow.RandomLevelKinds, k => k.Style == LevelStyle.Ruins);
            Find<ComboBox>(dialog, "RandomGameLayout").SelectedIndex = 4;
            Find<ComboBox>(dialog, "RandomGamePaths").SelectedIndex = 2;
            Pump(3);
            Check(window.LastRandomGamePlanForTesting!.Levels.All(l => l.Level.Style == LevelStyle.Ruins && l.Level.Layout == "courts" && l.Level.Paths == LevelPaths.Never),
                "an explicit terrain kind, layout and path policy reach the plan");
            Find<CheckBox>(dialog, "RandomGameEditTreasure").IsChecked = true;
            var stoneTreasure = Find<NumericUpDown>(dialog, "RandomGameTreasure11");
            stoneTreasure.Value = 250;
            Pump(3);
            Check(window.LastRandomGamePlanForTesting is { TreasureRefusal: null } target && target.For(11)?.Treasure == 250 && target.Total("gem")?.Total == 12000,
                "the dialog saves an exact treasure target and balances the rest of the world");
            var looks = Find<ComboBox>(dialog, "RandomGameLooks");
            Check(looks.ItemCount >= 3 && looks.Items.Cast<ComboBoxItem>().Skip(1).All(i => !i.IsEnabled), "looks: the seed's choices, other games' greyed without their discs");
            Check(!Find<NumericUpDown>(dialog, "RandomGameOrbs").IsEnabled && !Find<NumericUpDown>(dialog, "RandomGameYotdEggs").IsEnabled &&
                  ToolTip.GetTip(Find<NumericUpDown>(dialog, "RandomGameOrbs"))?.ToString()?.Contains("Spyro 2 disc") == true, "orbs and eggs need their discs, and say so");
            var objectsFrom = Find<ComboBox>(dialog, "RandomGameObjectsFrom").Items.Cast<ComboBoxItem>().ToList();
            Check(objectsFrom.Count == 3 && !objectsFrom[1].IsEnabled && !objectsFrom[2].IsEnabled && objectsFrom[2].Content?.ToString()?.StartsWith("All three games", StringComparison.Ordinal) == true,
                "objects from both games and all three games need their discs");
            Check(looks.Items.Cast<ComboBoxItem>().Any(i => i.Content?.ToString()?.Contains("all three games", StringComparison.Ordinal) == true), "looks from all three games are offered");
            Click(Find<Button>(dialog, "RandomGameCancel"));
            Wait(() => task.IsCompleted, "the window to close");
            Check(!File.Exists(RandomGameRecord.PathFor(root)) && !Directory.EnumerateFiles(root, "*.scene.json", SearchOption.AllDirectories).Any(), "cancelled: nothing made");

            // Asked without the disc: refused in words, nothing written.
            window.RandomGameChoiceForTesting = () => new(new RandomGameOptions { Seed = 7 });
            var refused = (Task)Invoke(window, "RandomGameAsync")!;
            Wait(() => refused.IsCompleted, "the refusal");
            Check(Status(window).Contains("Open your original Spyro the Dragon disc", StringComparison.Ordinal) && !File.Exists(RandomGameRecord.PathFor(root)), "Make without the disc: said, nothing written");
            window.RandomGameChoiceForTesting = null;

            // A game made before: the window starts from its seed and offers one of its levels again.
            var made = RandomGameRecord.From(new RandomGameOptions { Seed = 31337, Difficulty = LevelDifficulty.Easy, Levels = [11, 21] }, "spyro1",
            [
                new RandomGameMade { LevelId = 11, Place = "Stone Hill", Name = "SHADY HILLS", Made = true, Treasure = 200, TreasureWanted = 200, Dragons = 4, DragonsWanted = 4, Thieves = 1, ThievesWanted = 1, LockedChest = true, LockedChestWanted = true, Exit = true },
                new RandomGameMade { LevelId = 21, Place = "Dry Canyon", Name = "RED MESAS", Made = true, Treasure = 390, TreasureWanted = 400, Dragons = 4, DragonsWanted = 4, Thieves = 1, ThievesWanted = 1, LockedChest = true, LockedChestWanted = true, Exit = true },
            ]);
            made.Save(root);
            task = (Task)Invoke(window, "RandomGameAsync")!;
            Wait(() => window.OwnedWindows.Any(w => w.Name == "RandomGameDialog"), "the Random Game window again");
            dialog = window.OwnedWindows.First(w => w.Name == "RandomGameDialog"); Pump(5);
            Check(Find<TextBox>(dialog, "RandomGameSeed").Text == "31337" && Find<ComboBox>(dialog, "RandomGameDifficulty").SelectedIndex == 0 &&
                  Box(11).IsChecked == true && Box(12).IsChecked == false, "starts from the game made before (its seed, difficulty, levels)");
            var again = Find<ComboBox>(dialog, "RandomGameAgainLevel");
            Check(again.ItemsSource!.Cast<object>().Select(o => o.ToString()).SequenceEqual(["SHADY HILLS (in Stone Hill's place)", "RED MESAS (in Dry Canyon's place)"]) &&
                  Find<CheckBox>(dialog, "RandomGameAgainAnotherWay").IsChecked == true && !Find<Button>(dialog, "RandomGameAgain").IsEnabled, "one level again: its levels by name (greyed without the disc)");
            Click(Find<Button>(dialog, "RandomGameCancel"));
            Wait(() => task.IsCompleted, "the window to close again");
            string summary = MainWindow.RandomGameSummary(made, RandomGamePlanner.Make(made.Options()));
            Check(summary.Contains("2 levels made anew") && summary.Contains("treasure 11,990 of 12,000") && summary.Contains("dragons 80 of 80") && summary.Contains("eggs 12 of 12") &&
                  summary.Contains("Short of what their places held: Dry Canyon"), "the summary: each kind's whole-game total, and the place that came up short: " + summary);
            // The game's logic of the game made before: Dry Canyon's 10 missing treasure keep Gnasty's Loot shut, laid to it;
            // the project has no level built in the game's places, so nothing is said about the project.
            var logic = RandomGameLogic.Check(Spyro1RandomGameLogic.Build(Spyro1RandomGameLogic.FromRecord(made)), Spyro1RandomGameLogic.Rules);
            Check(!logic.Finishable && logic.Refusal.Contains("Gnasty's Loot's doorway in Gnasty's World needs 12,000 treasure found; only 11,990 can be reached before it.", StringComparison.Ordinal) && logic.Offending.SequenceEqual(["drycanyon"]),
                "the game made before cannot reach Gnasty's Loot, and says why: " + logic.Refusal);
            Check((string)Invoke(window, "ProjectLogicWarning")! == "" && Invoke(window, "ProjectLogicGame") == null, "nothing built in the game's places: the project's logic says nothing");
            Console.WriteLine($"RANDOM_GAME_UI_OK checks={checks} sourceOpened=false nativeOutputWritten=false fixtures={root}");
        }
        finally
        {
            window?.Close(); Pump(); Environment.CurrentDirectory = previousDir;
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE", workspace); Environment.SetEnvironmentVariable("SPYRO_EDITOR_RELEASE", release);
        }
    }

    private static string FindCatalogFolder()
    {
        foreach (string start in new[] { Environment.CurrentDirectory, AppContext.BaseDirectory })
            for (var dir = new DirectoryInfo(start); dir != null; dir = dir.Parent)
                if (File.Exists(Path.Combine(dir.FullName, "spyro-level-catalog.json")) && Directory.Exists(Path.Combine(dir.FullName, "src")))
                    return dir.FullName;
        throw new InvalidOperationException("spyro-level-catalog.json was not found.");
    }
    private static string Status(MainWindow w) => Get<TextBlock>(w, "_statusText").Text ?? "";
    private static void Pump(int times = 1) { for (int i = 0; i < times; i++) { Dispatcher.UIThread.RunJobs(); Thread.Sleep(5); } }
    private static void Wait(Func<bool> predicate, string what)
    {
        var until = DateTime.UtcNow.AddSeconds(30);
        while (!predicate()) { Pump(); if (DateTime.UtcNow > until) throw new TimeoutException("Random Game: " + what); }
        Pump();
    }
    private static void Click(Button button) { button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump(3); }
    private static T Find<T>(Control root, string name) where T : Control =>
        root.GetLogicalDescendants().OfType<T>().FirstOrDefault(c => c.Name == name) ?? throw new InvalidOperationException("Missing control " + name);
    private static T Get<T>(object target, string name) => (T)target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(target)!;
    private static void Set(object target, string name, object? value) => target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(target, value);
    private static object? Invoke(object target, string name, params object?[] args) => target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(target, args);
}
