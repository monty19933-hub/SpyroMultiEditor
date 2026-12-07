using System.Reflection;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Spyro.Editor.App.Views;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Create › Extra Homeworld… on the Spyro 2 and Year of the Dragon tabs (no disc): the window with the game's
/// homeworlds, doorways and levels, a refusal in words greying OK, OK saving the plan in the game's edits file, the
/// status words, and turning it off again.</summary>
internal static class ExtraHomeworldUiCases
{
    internal static void Run()
    {
        int checks = 0;
        void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); checks++; }
        string root = Directory.CreateTempSubdirectory("extra-homeworld-ui-").FullName;
        string previous = Environment.CurrentDirectory;
        string? workspace = Environment.GetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE"), release = Environment.GetEnvironmentVariable("SPYRO_EDITOR_RELEASE");
        File.WriteAllText(Path.Combine(root, "spyro-level-catalog.json"), "{\"levels\":[]}");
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
            var create = (MenuFlyout)Find<Button>(window, "Spyro2CreateMenu").Flyout!;
            Check(create.Items.OfType<MenuItem>().Any(i => (i.Header as string) == "New World…" && i.IsEnabled), "Spyro 2's Create menu offers New World… (its Extra Homeworld…)");

            // The window itself: Winter Tundra's doorways and levels, the default plan, a refusal greying OK, then OK.
            var task = (Task)Invoke(window, "Spyro2ExtraHomeworldAsync")!;
            Wait(() => window.OwnedWindows.Any(w => w.Name == "ExtraHomeworldDialog"));
            var dialog = window.OwnedWindows.Single(w => w.Name == "ExtraHomeworldDialog");
            var home = Find<ComboBox>(dialog, "ExtraHomeworldHome");
            Check(home.ItemsSource!.Cast<object>().Select(o => o.ToString()).SequenceEqual(["Summer Forest", "Autumn Plains", "Winter Tundra"]) && home.SelectedIndex == 2, "the three homeworlds, Winter Tundra chosen");
            var entrance = Find<ComboBox>(dialog, "ExtraHomeworldEntrance");
            Check(entrance.ItemsSource!.Cast<object>().Count() == 6 && entrance.SelectedItem?.ToString() == "Dragon Shores", "the entrance: one of Winter Tundra's six doorways, Dragon Shores");
            Check(Find<ComboBox>(dialog, "ExtraHomeworldLevel0").SelectedItem?.ToString() == "Mystic Marsh" && Find<ComboBox>(dialog, "ExtraHomeworldLevel1").SelectedItem?.ToString() == "Cloud Temples", "the levels: Mystic Marsh and Cloud Temples");
            var ok = Find<Button>(dialog, "ExtraHomeworldOk");
            var on = Find<CheckBox>(dialog, "ExtraHomeworldOn");
            Check(on.IsChecked != true && ok.IsEnabled, "off at first (no extra homeworld yet); OK leaves it off");
            on.IsChecked = true; Pump();
            Check(ok.IsEnabled && string.IsNullOrEmpty(Find<TextBlock>(dialog, "ExtraHomeworldNote").Text), "on with the default plan: OK");
            Find<ComboBox>(dialog, "ExtraHomeworldLevel1").SelectedIndex = 0; Pump();
            Check(!ok.IsEnabled && (Find<TextBlock>(dialog, "ExtraHomeworldNote").Text ?? "").Contains("two different", StringComparison.Ordinal), "the same level twice: refused in words, OK greyed");
            Find<ComboBox>(dialog, "ExtraHomeworldLevel1").SelectedIndex = 1; Pump();
            Find<TextBox>(dialog, "ExtraHomeworldName").Text = "Frost Isles"; Pump();
            Check(ok.IsEnabled, "back to two levels: OK");
            home.SelectedIndex = 0; Pump();
            Check(Find<ComboBox>(dialog, "ExtraHomeworldLevel0").ItemsSource!.Cast<object>().First().ToString() == "Glimmer", "Summer Forest's levels when Summer Forest is chosen");
            home.SelectedIndex = 2; Pump();
            Find<ComboBox>(dialog, "ExtraHomeworldLevel0").SelectedIndex = 0; Find<ComboBox>(dialog, "ExtraHomeworldLevel1").SelectedIndex = 1;
            Find<ComboBox>(dialog, "ExtraHomeworldEntrance").SelectedIndex = 5; Find<ComboBox>(dialog, "ExtraHomeworldWayBack").SelectedIndex = 2; Pump();
            ok.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Wait(() => task.IsCompleted);
            var edits = window.Spyro2EditsForTesting;
            Check(edits.NewWorld is { Name: "Frost Isles", Home: 21, Entrance: 27, WayBack: 25 } p && p.Levels.Select(l => l.Source).SequenceEqual([22, 23]), "the plan kept in the Spyro 2 edits");
            string file = Path.Combine(root, "_local", "spyro2", Spyro2Edits.FileName);
            Check(File.Exists(file) && Spyro2Edits.Read(file).NewWorld?.Name == "Frost Isles", "saved in spyro2-edits.json");
            Check((Find<TextBlock>(window, "Spyro2Status").Text ?? "").Contains("Extra homeworld Frost Isles", StringComparison.Ordinal), "the status says what Create BIN will build");

            // Off again (the test hook answers "none").
            window.ExtraHomeworldChoiceForTesting = () => [null];
            ((Task)Invoke(window, "Spyro2ExtraHomeworldAsync")!).Wait(TimeSpan.FromSeconds(5)); Pump();
            Check(window.Spyro2EditsForTesting.NewWorld == null && Spyro2Edits.Read(file).NewWorld == null, "turned off: gone from the edits file");

            // Random Game's Extra homeworld box: on gives the default plan, once.
            typeof(MainWindow).GetField("_spyro2ExtraHomeworldAsked", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(window, (bool?)true);
            string said = window.ApplySpyro2ExtraHomeworldAsked();
            Check(window.Spyro2EditsForTesting.NewWorld is { Home: 21, Entrance: 27 } && said.Contains("Extra homeworld Crystal Isles", StringComparison.Ordinal) && window.ApplySpyro2ExtraHomeworldAsked() == "", "Random Game's Extra homeworld: the default plan, said once");
            typeof(MainWindow).GetField("_spyro2ExtraHomeworldAsked", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(window, (bool?)false);
            Check(window.ApplySpyro2ExtraHomeworldAsked() == " No extra homeworld." && window.Spyro2EditsForTesting.NewWorld == null, "unticked: no extra homeworld");

            // Its places are levels of the tab (a made-up game: no disc, so no new grounds are made): listed in Your game
            // under the new homeworld, opened, edited and saved under their own numbers; gone with the extra homeworld.
            var game = new Spyro2TabUiCases.MadeUpGame(Path.Combine(root, "made-up-pictures"));
            MainWindow.Spyro2SourceForTesting = () => game;
            MainWindow.Spyro2DiscPickerForTesting = () => Task.CompletedTask;
            ((MenuFlyout)Find<Button>(window, "Spyro2Menu").Flyout!).Items.OfType<MenuItem>().Single(i => (i.Header as string) == "Open Game…").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)); Pump();
            bool Listed(int index) => window.GetLogicalDescendants().OfType<Button>().Any(b => b.Name == "Spyro2NavigatorLevel_" + index);
            Check(!Listed(29) && !Listed(30), "no extra homeworld: none of its places in Your game");
            window.ExtraHomeworldChoiceForTesting = () => [new MainWindow.ExtraHomeworldChoice("Frost Isles", 21, 27, 25, [(22, "Glass Grotto"), (23, "Prism Peaks")])];
            ((Task)Invoke(window, "Spyro2ExtraHomeworldAsync")!).Wait(TimeSpan.FromSeconds(5)); Pump();
            Check(Listed(29) && Listed(30) && Listed(31), "the extra homeworld and its two levels are listed in Your game");
            Check(ShellRows.Worlds(Find<StackPanel>(window, "Spyro2NavigatorRows")).Last() == "Frost Isles", "under the new homeworld's name");
            Find<Button>(window, "Spyro2NavigatorLevel_30").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Wait(() => window.Spyro2LevelForTesting?.Index == 30);
            Check(Find<TextBlock>(window, "Spyro2LevelTitle").Text == "Glass Grotto" && game.Loads > 0, "Glass Grotto opens like any other level");
            var marker = Find<EditorViewport>(window, "Spyro2Viewport").Mobys.First(m => m.Label.StartsWith("Rhynoc", StringComparison.Ordinal));
            window.MoveSpyro2Object(marker, 64, 0, 0);
            window.SaveSpyro2Edits();
            var saved = Spyro2Edits.Read(file);
            Check(saved.Find(30) is { LevelName: "Glass Grotto" } g30 && g30.Find(2)?.Position is { } moved && Math.Abs(moved.X - 864) < 1 && saved.Find(22) == null, "an object moved in Glass Grotto is saved under Glass Grotto (place 30), not Mystic Marsh");
            window.ExtraHomeworldChoiceForTesting = () => [null];
            ((Task)Invoke(window, "Spyro2ExtraHomeworldAsync")!).Wait(TimeSpan.FromSeconds(5)); Pump();
            Check(!Listed(30) && Spyro2Edits.Read(file).Find(30) == null && window.Spyro2LevelForTesting?.Index != 30, "turned off: its places leave Your game and their edits go with them");
            MainWindow.Spyro2SourceForTesting = null; MainWindow.Spyro2DiscPickerForTesting = null;

            // Year of the Dragon: the same window over its homeworlds.
            Find<Button>(window, "GameTabYotd").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
            var yotdCreate = (MenuFlyout)Find<Button>(window, "YotdCreateMenu").Flyout!;
            Check(yotdCreate.Items.OfType<MenuItem>().Any(i => (i.Header as string) == "New World…" && i.IsEnabled), "Year of the Dragon's Create menu offers New World… (its Extra Homeworld…)");
            window.ExtraHomeworldChoiceForTesting = null;
            task = (Task)Invoke(window, "YotdExtraHomeworldAsync")!;
            Wait(() => window.OwnedWindows.Any(w => w.Name == "ExtraHomeworldDialog"));
            dialog = window.OwnedWindows.Single(w => w.Name == "ExtraHomeworldDialog");
            Check(Find<ComboBox>(dialog, "ExtraHomeworldHome").ItemsSource!.Cast<object>().Count() == 4 && Find<ComboBox>(dialog, "ExtraHomeworldEntrance").SelectedItem?.ToString() == "Mushroom Speedway", "four homeworlds; Sunrise Spring's Mushroom Speedway doorway the entrance");
            Check(!dialog.GetLogicalDescendants().OfType<TextBlock>().Any(t => t.Name == "ExtraHomeworldNotYet"), "Year of the Dragon's window no longer says it is not finished (its doorways reach its own levels)");
            Find<CheckBox>(dialog, "ExtraHomeworldOn").IsChecked = true; Pump();
            Find<Button>(dialog, "ExtraHomeworldOk").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Wait(() => task.IsCompleted);
            string yotdFile = Path.Combine(root, "_local", "yotd", YotdEdits.FileName);
            Check(File.Exists(yotdFile) && YotdEdits.Read(yotdFile).NewWorld is { Home: 0 } y && y.Levels.Select(l => l.Source).SequenceEqual([1, 2]), "saved in yotd-edits.json");
            Console.WriteLine($"EXTRA_HOMEWORLD_UI_OK checks={checks}");
        }
        finally
        {
            if (window != null) window.ExtraHomeworldChoiceForTesting = null;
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
