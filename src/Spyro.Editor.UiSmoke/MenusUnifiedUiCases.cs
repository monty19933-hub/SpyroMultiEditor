using System.Reflection;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Spyro.Editor.App.Views;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary><c>--menus-unified-ui</c> (no disc: made-up Spyro 2 and Year of the Dragon games): Create ▾ and ☰ are the same
/// list on the three tabs (the same entries, in the same order, with the same words: <see cref="ShellMenuWords"/>), each game
/// greying only what it can't do, saying why; Random Game… in the same place on all three (and a Random Game card on
/// Spyro the Dragon's Game tab, as on the others'); the entries Spyro 2 and Year of the Dragon gained (Random Homeworld…,
/// Start Blank in Current Level…, Fill In What the Level Needs…, Restore Before Clear…, Left Out of the Game…, Year of the
/// Dragon's New Level from Spyro the Dragon…) run and say what they need; Find any command finds them; the blank ground
/// (<see cref="BlankGround"/>) and the levels left out of Create BIN.</summary>
internal static class MenusUnifiedUiCases
{
    internal static void Run()
    {
        int checks = 0;
        bool trace = Environment.GetEnvironmentVariable("MENUS_UNIFIED_UI_TRACE") == "1";
        void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); checks++; if (trace) Console.WriteLine($"  {checks}: {message}"); }
        string root = Directory.CreateTempSubdirectory("menus-unified-ui-").FullName;
        string previous = Environment.CurrentDirectory;
        string? workspace = Environment.GetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE"), release = Environment.GetEnvironmentVariable("SPYRO_EDITOR_RELEASE");
        File.WriteAllText(Path.Combine(root, "spyro-level-catalog.json"), "{\"levels\":[]}");
        MainWindow? window = null;
        try
        {
            Environment.CurrentDirectory = root;
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE", root);
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_RELEASE", "1");
            var spyro2 = new Spyro2TabUiCases.MadeUpGame(Path.Combine(root, "made-up-pictures"));
            var yotd = new YotdTabUiCases.MadeUpGame();
            MainWindow.Spyro2SourceForTesting = () => spyro2;
            MainWindow.YotdSourceForTesting = () => yotd;
            var notices = new List<string>();
            MainWindow.Spyro2NoticeAnswerForTesting = (heading, text, _) => { notices.Add(heading + "|" + text); return 0; };
            MainWindow.YotdNoticeAnswerForTesting = (heading, text, _) => { notices.Add(heading + "|" + text); return 0; };
            window = new MainWindow { Width = 1440, Height = 900 };
            Invoke(window, "ApplyFreshScene", SceneDocument.New("Spyro One Level"));
            window.Show(); Pump();
            window.SelectEditorGame(EditorGame.Spyro2); Pump();
            Find<Button>(window, "Spyro2NavigatorLevel_1").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Wait(() => window.Spyro2LevelForTesting?.Index == 1);
            window.SelectEditorGame(EditorGame.YearOfTheDragon); Pump();
            Find<Button>(window, "YotdNavigatorArea_1_0").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Wait(() => window.YotdAreaForTesting?.Key == "01.0");
            window.SelectEditorGame(EditorGame.Spyro1); Pump();

            // ---- The same list on every tab, as the menus show it.
            string[] games = ["Spyro the Dragon", "Spyro 2", "Year of the Dragon"];
            string[][] createNames = [["EditorCreateMenu"], ["Spyro2CreateMenu"], ["YotdCreateMenu"]];
            string[] projectNames = ["EditorFileMenu", "Spyro2Menu", "YotdMenu"];
            List<string> Shown(string name) => [.. ((MenuFlyout)Find<Button>(window, name).Flyout!).Items.Select(i => i is Separator ? "-" : (i as MenuItem)?.Header as string ?? "?")];
            MenuItem Item(string menu, string label) => ((MenuFlyout)Find<Button>(window, menu).Flyout!).Items.OfType<MenuItem>().Single(i => (i.Header as string) == label);
            var creates = createNames.Select(n => Shown(n[0])).ToList();
            var projects = projectNames.Select(Shown).ToList();
            for (int g = 1; g < 3; g++)
            {
                Check(creates[g].SequenceEqual(creates[0]), $"{games[g]}'s Create ▾ is Spyro the Dragon's list, entry for entry: {string.Join(" | ", creates[g])}");
                Check(projects[g].SequenceEqual(projects[0]), $"{games[g]}'s ☰ is Spyro the Dragon's list, entry for entry: {string.Join(" | ", projects[g])}");
            }
            // (Copy … In… only in Spyro Multi-Editor and Diagnostics only outside a packaged editor: on every tab alike.)
            var expectedProject = ShellMenuWords.Project.Where(l => l != ShellMenuWords.Diagnostics && (l != ShellMenuWords.CopyProjectIn || projects[0].Contains(l))).ToList();
            Check(creates[0].SequenceEqual(ShellMenuWords.Create), "Create ▾ is the shared list: " + string.Join(" | ", creates[0]));
            Check(projects[0].SequenceEqual(expectedProject), "☰ is the shared list: " + string.Join(" | ", projects[0]));
            Check(creates[0].IndexOf(ShellMenuWords.RandomGame) == 3 && creates.All(c => c.IndexOf(ShellMenuWords.RandomGame) == 3)
                && createNames.All(n => Item(n[0], ShellMenuWords.RandomGame).IsEnabled),
                "Create ▾ › Random Game… is fourth on all three tabs (after Random Homeworld…), and enabled on each.");
            Check(Find<Expander>(window, "GameCardRandomGame").GetLogicalDescendants().OfType<Button>().Any(b => b.Name == "GameRandomGame")
                && Find<Expander>(window, "Spyro2CardRandomGame") != null && Find<Expander>(window, "YotdCardRandomGame") != null,
                "Spyro the Dragon's Game tab has a Random Game card too, as Spyro 2's and Year of the Dragon's have.");

            // ---- Greyed only what a game can't do, each saying why (and the rest enabled).
            var greyedExpected = new Dictionary<string, string[]>
            {
                ["EditorCreateMenu"] = [ShellMenuWords.FromSpyro1],
                ["EditorFileMenu"] = [],
                ["Spyro2CreateMenu"] = [ShellMenuWords.NewLevel, ShellMenuWords.FromSpyro2, ShellMenuWords.FromYotd],
                ["Spyro2Menu"] = [ShellMenuWords.UndoLastChange, ShellMenuWords.OpenCreatedLevel, ShellMenuWords.FreeSaveRows],
                ["YotdCreateMenu"] = [ShellMenuWords.NewLevel, ShellMenuWords.FromSpyro2, ShellMenuWords.FromYotd],
                ["YotdMenu"] = [ShellMenuWords.OpenCreatedLevel, ShellMenuWords.FreeSaveRows, ShellMenuWords.CrossoverHatchling],
            };
            foreach (var (menu, expected) in greyedExpected)
            {
                var items = ((MenuFlyout)Find<Button>(window, menu).Flyout!).Items.OfType<MenuItem>().ToList();
                var greyed = items.Where(i => !i.IsEnabled).Select(i => (string)i.Header!).ToList();
                Check(greyed.Order().SequenceEqual(expected.Order()), $"{menu}: greyed exactly {string.Join(", ", expected)} (found {string.Join(", ", greyed)}).");
                Check(items.Where(i => !i.IsEnabled).All(i => ToolTip.GetTip(i) is string { Length: > 20 } && ToolTip.GetShowOnDisabled(i)), $"{menu}: each greyed entry says why when pointed at.");
            }
            var rows = window.ShellMenusForTesting();
            Check(rows.Where(r => r.Why != null).All(r => !r.Why!.Contains("Spyro the Dragon only for now", StringComparison.Ordinal)), "No entry is greyed as \"Spyro the Dragon only for now\" any more.");
            Check(rows.Where(r => r.Label is ShellMenuWords.FromSpyro1 or ShellMenuWords.FromSpyro2 or ShellMenuWords.FromYotd && r.Why != null && r.Why.StartsWith("This is", StringComparison.Ordinal)).Select(r => r.Game).Order()
                    .SequenceEqual(games.Order()), "Each tab greys only the entry about its own game's levels as \"its own tab\".");

            // ---- Find any command finds the new entries (as commands, not "not yet").
            window.SelectEditorGame(EditorGame.Spyro2); Pump();
            var search2 = Find<TextBox>(window, "Spyro2SearchBox"); var results2 = Find<ListBox>(window, "Spyro2SearchResults");
            search2.Focus(); search2.Text = "start blank"; Pump();
            Check(results2.Items.OfType<object>().Select(i => i.ToString()).FirstOrDefault() == ShellMenuWords.StartBlank, "Spyro 2: typing 'start blank' finds ☰'s Start Blank in Current Level….");
            search2.Text = "";
            window.SelectEditorGame(EditorGame.YearOfTheDragon); Pump();
            var search3 = Find<TextBox>(window, "YotdSearchBox"); var results3 = Find<ListBox>(window, "YotdSearchResults");
            search3.Focus(); search3.Text = "fill in"; Pump();
            Check(results3.Items.OfType<object>().Select(i => i.ToString()).FirstOrDefault() == ShellMenuWords.FillIn, "Year of the Dragon: typing 'fill in' finds ☰'s Fill In What the Level Needs….");
            search3.Text = "";
            Check(window.FindEditorCommandsForTesting("new level from spyro the dragon").Any(c => c.Contains("not yet", StringComparison.Ordinal)),
                "Spyro the Dragon: its own-levels entry is found and says why it is greyed.");

            // ---- Spyro 2's new entries, run from the menus (the made-up game has no disc: each says what it needs).
            window.SelectEditorGame(EditorGame.Spyro2); Pump();
            void Click(string menu, string label, int expect)
            {
                Item(menu, label).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Wait(() => notices.Count >= expect);
            }
            notices.Clear();
            Click("Spyro2CreateMenu", ShellMenuWords.RandomHomeworld, 1);
            Check(notices[0].StartsWith("Random Homeworld|Open your Spyro 2: Ripto's Rage! disc first (☰ › Open Game…)", StringComparison.Ordinal), "Spyro 2: Random Homeworld… says to open the disc first: " + notices[0]);
            Click("Spyro2Menu", ShellMenuWords.StartBlank, 2);
            Check(notices[1].StartsWith("Start Blank|Open your Spyro 2: Ripto's Rage! disc first", StringComparison.Ordinal) && window.Spyro2EditsForTesting.Find(1)?.NewGround == null,
                "Spyro 2: Start Blank in Glimmer goes on to the disc it needs (nothing changes without it): " + notices[1]);
            Click("Spyro2Menu", ShellMenuWords.FillIn, 3);
            Check(notices[2].StartsWith("Fill In What the Level Needs|Open your Spyro 2: Ripto's Rage! disc first", StringComparison.Ordinal), "Spyro 2: Fill In says to open the disc first: " + notices[2]);
            Click("Spyro2Menu", ShellMenuWords.RestoreBeforeClear, 4);
            Check(notices[3].StartsWith("Restore Before Clear|Glimmer has its own ground: there is nothing to restore.", StringComparison.Ordinal), "Spyro 2: Restore Before Clear with nothing to put back says so: " + notices[3]);
            // Start Blank's question: the blank ground in Glimmer's place, with its objects kept (moved onto it).
            var blankChoice = ((Task<MainWindow.Spyro2GroundChoice?>)Invoke(window, "Spyro2StartBlankChoiceAsync", Spyro2Levels.All[1])!).GetAwaiter().GetResult();
            Check(notices.Count == 5 && notices[4].StartsWith("Start Blank in Glimmer|Glimmer starts over on a blank ground", StringComparison.Ordinal)
                && blankChoice is { Random: not null, Objects: Spyro2ObjectsOnNewGround.KeepStanding, Preview: { } preview } && preview.Scene.Name == BlankGround.Name && preview.Doorways.Count == 0,
                "Spyro 2: Start Blank asks first, then gives the new-ground way a blank ground with the level's objects kept.");
            var homeChoice = ((Task<MainWindow.Spyro2GroundChoice?>)Invoke(window, "Spyro2StartBlankChoiceAsync", Spyro2Levels.All[0])!).GetAwaiter().GetResult();
            Check(homeChoice?.Preview?.Doorways.Count == Spyro2Homeworlds.Places(Spyro2Levels.All[0]), $"Spyro 2: Start Blank in Summer Forest keeps a place for each doorway and the boss's door ({homeChoice?.Preview?.Doorways.Count}).");

            // ---- Year of the Dragon's.
            window.SelectEditorGame(EditorGame.YearOfTheDragon); Pump();
            notices.Clear();
            Click("YotdCreateMenu", ShellMenuWords.RandomHomeworld, 1);
            Check(notices[0].StartsWith("Random Homeworld|Open your Spyro: Year of the Dragon disc first (☰ › Open Game…)", StringComparison.Ordinal), "Year of the Dragon: Random Homeworld… says to open the disc first: " + notices[0]);
            Click("YotdMenu", ShellMenuWords.StartBlank, 2);
            Check(notices[1].StartsWith("Start Blank|Open your Spyro: Year of the Dragon disc first", StringComparison.Ordinal), "Year of the Dragon: Start Blank says to open the disc first: " + notices[1]);
            Click("YotdMenu", ShellMenuWords.FillIn, 3);
            Check(notices[2].StartsWith("Fill In What the Level Needs|Open your Spyro: Year of the Dragon disc first", StringComparison.Ordinal), "Year of the Dragon: Fill In says to open the disc first: " + notices[2]);
            Click("YotdMenu", ShellMenuWords.RestoreBeforeClear, 4);
            Check(notices[3].StartsWith("Restore Before Clear|Sunny Villa has its own ground: there is nothing to restore.", StringComparison.Ordinal), "Year of the Dragon: Restore Before Clear with nothing to put back says so: " + notices[3]);
            Click("YotdCreateMenu", ShellMenuWords.FromSpyro1, 5);
            Check(notices[4].StartsWith("New Level from Spyro the Dragon|Open your Spyro: Year of the Dragon disc first", StringComparison.Ordinal), "Year of the Dragon: New Level from Spyro the Dragon… says to open the disc first: " + notices[4]);
            Check(Find<Border>(window, "YotdCardNewGround").GetLogicalDescendants().OfType<Button>().Any(b => b.Name == "YotdNewGroundSpyro1"),
                "Year of the Dragon's Ground › New ground card has Ground from Spyro the Dragon…, as Spyro 2's has.");

            // ---- Left Out of the Game…: the window, leaving out by hand, Put Back, and Create BIN's edits without the level.
            foreach (var (game, menu, dialogName, folder) in new[] { (EditorGame.Spyro2, "Spyro2Menu", "Spyro2LeftOutDialog", "spyro2"), (EditorGame.YearOfTheDragon, "YotdMenu", "YotdLeftOutDialog", "yotd") })
            {
                window.SelectEditorGame(game); Pump();
                Item(menu, ShellMenuWords.LeftOut).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Wait(() => window.OwnedWindows.Any(w => w.Name == dialogName));
                var dialog = window.OwnedWindows.Single(w => w.Name == dialogName);
                Check(dialog.GetLogicalDescendants().OfType<TextBlock>().Any(t => t.Text?.StartsWith("Nothing is left out", StringComparison.Ordinal) == true),
                    $"{folder}: Left Out of the Game… says nothing is left out yet.");
                Find<Button>(dialog, "OtherGameLeftOutClose").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Wait(() => !window.OwnedWindows.Any(w => w.Name == dialogName));
                window.LeaveOtherGameLevelsOut(folder, [new(1, "Glimmer", "left out by the test")]);
                Check(window.ReadOtherGameLeftOut(folder) is [{ Level: 1 }] && File.Exists(Path.Combine(root, "_local", folder, "left-out.json")), $"{folder}: a level left out is kept in the project.");
                Item(menu, ShellMenuWords.LeftOut).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Wait(() => window.OwnedWindows.Any(w => w.Name == dialogName));
                dialog = window.OwnedWindows.Single(w => w.Name == dialogName);
                Find<Button>(dialog, "OtherGameLeftOutPutBack_1").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
                Check(window.ReadOtherGameLeftOut(folder).Count == 0 && !File.Exists(Path.Combine(root, "_local", folder, "left-out.json")), $"{folder}: Put Back takes the level back into the game.");
                Find<Button>(dialog, "OtherGameLeftOutClose").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Wait(() => !window.OwnedWindows.Any(w => w.Name == dialogName));
            }
            var s2edits = new Spyro2Edits();
            s2edits.For(Spyro2Levels.All[1]).Start = new Spyro2StartChange { Position = new(1, 2, 3) };
            s2edits.For(Spyro2Levels.All[2]).Start = new Spyro2StartChange { Position = new(4, 5, 6) };
            window.LeaveOtherGameLevelsOut("spyro2", [new(1, "Glimmer", "test")]);
            int removed = (int)Invoke(window, "WithoutSpyro2LeftOut", s2edits)!;
            Check(removed == 1 && s2edits.Find(1) == null && s2edits.Find(2) != null, "Spyro 2: Create BIN's copy of the edits leaves out only the level left out.");
            window.PutBackOtherGameLevel("spyro2", 1);
            var yedits = new YotdEdits();
            yedits.For(new YearOfTheDragonArea(YearOfTheDragonLevels.All[1], 0)).Start = new YotdStartChange { Position = new(1, 2, 3) };
            yedits.For(new YearOfTheDragonArea(YearOfTheDragonLevels.All[2], 0)).Start = new YotdStartChange { Position = new(1, 2, 3) };
            window.LeaveOtherGameLevelsOut("yotd", [new(1, "Sunny Villa", "test")]);
            removed = (int)Invoke(window, "WithoutYotdLeftOut", yedits)!;
            Check(removed == 1 && yedits.Find(1, 0) == null && yedits.Find(2, 0) != null, "Year of the Dragon: Create BIN's copy of the edits leaves out only the level left out.");
            window.PutBackOtherGameLevel("yotd", 1);

            // ---- The blank ground.
            var catalog = new LevelCatalog([]);
            var blank = BlankGround.Make(catalog, 8);
            var start = blank.Scene.Spawn;
            Check(blank.Scene.Surfaces.Count == BlankGround.Tiles * BlankGround.Tiles && blank.Scene.Surfaces.All(s => s.Vertices.All(v => v.Z == BlankGround.Floor)),
                $"The blank ground is a flat field of {BlankGround.Tiles}×{BlankGround.Tiles} tiles.");
            static float D(Vector3fLike a, Vector3fLike b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
            var spots = blank.Doorways.Select(d => new Vector3fLike(d.Position.X, d.Position.Y)).ToList();
            Check(blank.Doorways.Count == 8 && spots.All(p => D(p, new(start.X, start.Y)) >= Spyro2Homeworlds.FromStart)
                && spots.SelectMany((p, i) => spots.Skip(i + 1).Select(q => D(p, q))).All(d => d >= Spyro2Homeworlds.PlacesApart),
                "It keeps a place for each doorway asked for, away from Spyro's start and from each other.");
            Check(BlankGround.Make(catalog).Doorways.Count == 0, "Without doorways it keeps no places.");
            // An imported level has no seed to change: a refusal's advice says what can be done instead, the rest stays.
            Check(MainWindow.YotdImportRefusal("Sunny Villa needs open ground for the chicken chase. Try another seed.") is var advice && advice.StartsWith("Sunny Villa needs open ground for the chicken chase. Choose another", StringComparison.Ordinal)
                && !advice.Contains("seed", StringComparison.Ordinal) && MainWindow.YotdImportRefusal("Sunny Villa has no memory for this ground.") == "Sunny Villa has no memory for this ground.",
                "An imported level's refusal does not speak of seeds.");
        }
        finally
        {
            MainWindow.Spyro2SourceForTesting = null;
            MainWindow.YotdSourceForTesting = null;
            MainWindow.Spyro2NoticeAnswerForTesting = null;
            MainWindow.YotdNoticeAnswerForTesting = null;
            try { window?.Close(); Pump(); } catch { }
            Environment.CurrentDirectory = previous;
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE", workspace);
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_RELEASE", release);
            try { Directory.Delete(root, recursive: true); } catch (IOException) { }
        }
        Console.WriteLine($"MENUS_UNIFIED_UI_OK checks={checks}");
    }

    private readonly record struct Vector3fLike(float X, float Y);

    private static object? Invoke(object target, string name, params object[] args) => target.GetType().GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(target, args);
    private static T Find<T>(Control root, string name) where T : Control => root.GetLogicalDescendants().OfType<T>().Distinct().Single(c => c.Name == name);
    private static void Pump() { Dispatcher.UIThread.RunJobs(); }
    private static void Wait(Func<bool> predicate, int seconds = 20) { var until = DateTime.UtcNow.AddSeconds(seconds); while (!predicate()) { Pump(); if (DateTime.UtcNow > until) throw new TimeoutException(); Thread.Sleep(5); } Pump(); }
}
