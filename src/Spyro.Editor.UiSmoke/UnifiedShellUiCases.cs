using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Spyro.Editor.App.Views;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Scene;

/// <summary><c>--unified-shell-ui</c> (no disc: made-up Spyro 2 and Year of the Dragon games): the three game tabs are one
/// shell (MainWindow.GameShell.cs). Each has the same parts in the same places, looking the same: the top bar (the game's
/// name over LEVEL EDITOR, Find any command with its ⌘K, Create ▾, Save, Create BIN, the export check's badge, ☰), Edit Map |
/// Game Camera in one frame with the view's button and the disc on the right, Your game (worlds that fold, tagged rows), the
/// side panel (the level's name in large type, the Selected box that folds, the five tabs Ground / Objects / Look / Links /
/// Game) and the status line with Details; the same column widths. Spyro 2's and Year of the Dragon's tabs hold their
/// features in Spyro the Dragon's cards, show what they can't do yet greyed with the reason, find their commands, levels and
/// objects by name, and check the game for Create BIN from the badge.</summary>
internal static class UnifiedShellUiCases
{
    /// <summary>One game's shell parts by name (Spyro the Dragon's by its own names; its Create BIN by its field).</summary>
    private sealed record Parts(string Game, string Search, string Create, string Save, string Badge, string Menu, string Map, string Fly, string Action,
        string Navigator, string Filter, string Rows, string Selected, string Fold, string Tabs, string Title);

    private static readonly Parts[] Games =
    [
        new("Spyro the Dragon", "CommandSearchBox", "EditorCreateMenu", "SaveLevelButton", "ExportCheckBadge", "EditorFileMenu", "EditMapViewButton", "GameCameraViewButton", "ViewportActionButton",
            "GameNavigator", "GameNavigatorFilter", "GameNavigatorRows", "SelectedBox", "SelectedBoxFold", "EditorWorkspaceToolTabs", "_levelTitle"),
        new("Spyro 2", "Spyro2SearchBox", "Spyro2CreateMenu", "Spyro2SaveButton", "Spyro2CheckBadge", "Spyro2Menu", "Spyro2ViewMap", "Spyro2ViewFly", "Spyro2FitAll",
            "Spyro2Navigator", "Spyro2NavigatorFilter", "Spyro2NavigatorRows", "Spyro2SelectedBox", "Spyro2SelectedBoxFold", "Spyro2WorkspaceTabs", "Spyro2LevelTitle"),
        new("Year of the Dragon", "YotdSearchBox", "YotdCreateMenu", "YotdSaveButton", "YotdCheckBadge", "YotdMenu", "YotdViewMap", "YotdViewFly", "YotdFitAll",
            "YotdNavigator", "YotdNavigatorFilter", "YotdNavigatorRows", "YotdSelectedBox", "YotdSelectedBoxFold", "YotdWorkspaceTabs", "YotdLevelTitle"),
    ];

    internal static void Run()
    {
        int checks = 0;
        bool trace = Environment.GetEnvironmentVariable("UNIFIED_SHELL_UI_TRACE") == "1";
        void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); checks++; if (trace) Console.WriteLine($"  {checks}: {message}"); }
        string root = Directory.CreateTempSubdirectory("unified-shell-ui-").FullName;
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

            // Open every game's panel, with a level open on the other two.
            window.SelectEditorGame(EditorGame.Spyro2); Pump();
            var glimmer = window.GetLogicalDescendants().OfType<Button>().Single(b => b.Name == "Spyro2NavigatorLevel_1");
            glimmer.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Wait(() => window.Spyro2LevelForTesting?.Index == 1);
            window.SelectEditorGame(EditorGame.YearOfTheDragon); Pump();
            Find<Button>(window, "YotdNavigatorArea_1_0").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Wait(() => window.YotdAreaForTesting?.Key == "01.0");
            window.SelectEditorGame(EditorGame.Spyro1); Pump();

            Control RootOf(int game) => game == 0 ? Get<Control>(window, "_spyro1Root") : game == 1 ? Get<Control>(window, "_spyro2Root") : Get<Control>(window, "_yotdRoot");
            T Part<T>(int game, string name) where T : Control => name.StartsWith('_') ? Get<T>(window, name) : Find<T>(RootOf(game), name);
            string Words(object? content) => content as string ?? (content as TextBlock)?.Text ?? "";

            // The same parts in every game, laid out alike.
            for (int g = 0; g < Games.Length; g++)
            {
                var p = Games[g];
                var shell = RootOf(g);
                foreach (string name in new[] { p.Search, p.Create, p.Save, p.Badge, p.Menu, p.Map, p.Fly, p.Action, p.Navigator, p.Filter, p.Rows, p.Selected, p.Fold, p.Tabs })
                    Check(shell.GetLogicalDescendants().OfType<Control>().Count(c => c.Name == name) == 1, $"{p.Game}: the shell has {name}.");
                // The top bar: the game's name over LEVEL EDITOR; Create ▾, Save, Create BIN, the badge, ☰ in that order.
                var actions = (StackPanel)Part<Button>(g, p.Create).Parent!;
                Check(string.Join(",", actions.Children.OfType<Button>().Where(b => b.IsVisible).Select(b => b == Part<Button>(g, p.Badge) ? "badge" : Words(b.Content))) == "Create ▾,Save,Create BIN,badge,☰",
                    $"{p.Game}: the top bar's buttons are Create ▾, Save, Create BIN, the export check and ☰, in that order.");
                var bar = actions.FindAncestorOfType<Border>()!;
                var brandWords = bar.GetLogicalDescendants().OfType<TextBlock>().Take(2).Select(t => t.Text).ToList();
                Check(brandWords.Count == 2 && brandWords[1]!.EndsWith("LEVEL EDITOR", StringComparison.Ordinal) && brandWords[0]!.Length > 0,
                    $"{p.Game}: the top bar starts with the game's name over LEVEL EDITOR ({string.Join(" / ", brandWords)}).");
                var search = Part<TextBox>(g, p.Search);
                var spyro1Search = Part<TextBox>(0, Games[0].Search);
                Check(search.PlaceholderText == spyro1Search.PlaceholderText && search.PlaceholderText!.StartsWith("Find any command", StringComparison.Ordinal)
                    && search.MinWidth == spyro1Search.MinWidth && search.MaxWidth == spyro1Search.MaxWidth && search.FontSize == spyro1Search.FontSize,
                    $"{p.Game}: Find any command looks as Spyro the Dragon's ({search.PlaceholderText}).");
                // Edit Map | Game Camera in one frame, the view's button beside it, the disc on the right.
                var map = Part<ToggleButton>(g, p.Map); var fly = Part<ToggleButton>(g, p.Fly);
                Check(map.Parent == fly.Parent && map.Parent?.Parent is Border { CornerRadius.TopLeft: 5 } && Words(map.Content) == "Edit Map" && Words(fly.Content) == "Game Camera" && map.MinHeight == 34,
                    $"{p.Game}: Edit Map | Game Camera sit in one frame.");
                Check(Words(Part<Button>(g, p.Action).Content) is "Fit All" or "Frame Selection" or "Return to Entry", $"{p.Game}: the view's button says Fit All (or frames the selection).");
                // Your game: the same frame (heading, filter, rows); worlds that fold.
                var navigator = Part<Border>(g, p.Navigator);
                var navigator1 = Part<Border>(0, Games[0].Navigator);
                Check(navigator.Padding == navigator1.Padding && (navigator.Background as ISolidColorBrush)?.Color == (navigator1.Background as ISolidColorBrush)?.Color
                    && navigator.GetLogicalDescendants().OfType<TextBlock>().First().Text == "Your game" && Part<TextBox>(g, p.Filter).PlaceholderText == "Find a level",
                    $"{p.Game}: Your game has the same frame, heading and filter.");
                // The side panel: the level's name in large type, the Selected box (folding), the five tabs.
                var title = Part<TextBlock>(g, p.Title);
                Check(title.FontSize == 18 && title.FontWeight == FontWeight.SemiBold, $"{p.Game}: the side panel names the open level in large type.");
                var selected = Part<Border>(g, p.Selected); var selected1 = Part<Border>(0, Games[0].Selected);
                Check(selected.Padding == selected1.Padding && (selected.Background as ISolidColorBrush)?.Color == (selected1.Background as ISolidColorBrush)?.Color
                    && Words(Part<Button>(g, p.Fold).Content).StartsWith("▾  Selected", StringComparison.Ordinal), $"{p.Game}: the Selected box looks as Spyro the Dragon's and folds from its heading.");
                var tabs = Part<TabControl>(g, p.Tabs);
                Check(string.Join(",", tabs.Items.OfType<TabItem>().Select(t => (t.Header as TextBlock)?.Text)) == "Ground,Objects,Look,Links,Game", $"{p.Game}: the five tabs Ground, Objects, Look, Links, Game.");
                // The same columns: Your game 210 | the view | the side panel 384.
                var body = navigator.Parent as Grid;
                string widths = body == null ? "none" : string.Join(",", body.ColumnDefinitions.Select(c => c.Width.IsStar ? "*" : c.Width.Value.ToString("0")));
                Check(widths == "210,5,*,5,384", $"{p.Game}: Your game, the view and the side panel take the same widths ({widths}).");
                // The status line has Details.
                Check(shell.GetLogicalDescendants().OfType<Button>().Any(b => Words(b.Content) == "Details"), $"{p.Game}: the status line has Details.");
            }

            // ⌘K goes to the shown game's Find any command.
            for (int g = 0; g < Games.Length; g++)
            {
                window.SelectEditorGame(g == 0 ? EditorGame.Spyro1 : g == 1 ? EditorGame.Spyro2 : EditorGame.YearOfTheDragon); Pump();
                var key = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.K, KeyModifiers = KeyModifiers.Meta };
                window.RaiseEvent(key); Pump();
                Check(key.Handled && Part<TextBox>(g, Games[g].Search).IsFocused, $"{Games[g].Game}: ⌘K goes to its Find any command.");
            }

            // Find any command finds each game's menus, cards, levels and objects.
            window.SelectEditorGame(EditorGame.Spyro2); Pump();
            var search2 = Find<TextBox>(window, "Spyro2SearchBox");
            var results2 = Find<ListBox>(window, "Spyro2SearchResults");
            search2.Focus(); search2.Text = "random game"; Pump();
            Check(results2.Items.OfType<object>().Select(i => i.ToString()).FirstOrDefault() == "Random Game…", "Spyro 2: typing 'random game' finds Create's Random Game….");
            search2.Text = "music"; Pump();
            Check(results2.Items.OfType<object>().Any(i => i.ToString() == "Music"), "Spyro 2: typing 'music' finds the Look tab's Music card.");
            search2.Text = "autumn"; Pump();
            search2.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });
            Wait(() => window.Spyro2LevelForTesting?.Index == 2);
            Check(search2.Text == "" , "Spyro 2: Enter on a level opens it (Open Autumn Plains) and empties the search.");
            search2.Text = "glimmer"; Pump();
            search2.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });
            Wait(() => window.Spyro2LevelForTesting?.Index == 1);
            window.SelectEditorGame(EditorGame.YearOfTheDragon); Pump();
            var search3 = Find<TextBox>(window, "YotdSearchBox");
            var results3 = Find<ListBox>(window, "YotdSearchResults");
            search3.Focus(); search3.Text = "sub-area 2"; Pump();
            Check(results3.Items.OfType<object>().Any(i => i.ToString() == "Open Sunny Villa – sub-area 2"), "Year of the Dragon: Find any command opens a sub-area by name.");
            search3.Text = "dragon egg"; Pump();
            Check(results3.Items.OfType<object>().FirstOrDefault()?.ToString() == "Dragon egg", "Year of the Dragon: it finds the open area's objects by name.");
            search3.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter }); Pump();
            Check(Find<TextBlock>(window, "YotdSelectedName").Text == "Dragon egg", "Year of the Dragon: Enter on an object selects it.");
            Check(window.FindEditorCommandsForTesting("random game").Any(c => c.StartsWith("Random Game… | Create", StringComparison.Ordinal)), "Spyro the Dragon's Find any command still finds Create › Random Game….");

            // What a game can't do yet: greyed in its menus and tabs, saying why.
            foreach (var (game, create, menu) in new[] { ("Spyro 2", "Spyro2CreateMenu", "Spyro2Menu"), ("Year of the Dragon", "YotdCreateMenu", "YotdMenu") })
            {
                var greyed = new[] { create, menu }.SelectMany(n => ((MenuFlyout)Find<Button>(window, n).Flyout!).Items.OfType<MenuItem>()).Where(i => !i.IsEnabled).ToList();
                Check(greyed.Count >= 3 && greyed.All(i => ToolTip.GetTip(i) is string { Length: > 10 } && ToolTip.GetShowOnDisabled(i)),
                    $"{game}: what it can't do yet is greyed in Create and ☰, each saying why ({string.Join(", ", greyed.Select(i => i.Header))}).");
            }
            foreach (var name in new[] { "Spyro2NotYetFly", "Spyro2NotYetCrash", "YotdNotYetFly", "YotdNotYetName", "YotdNotYetTiles" })
            {
                var card = Find<Expander>(window, name);
                Check(!card.IsEnabled && ToolTip.GetTip(card) is string { Length: > 10 } && ToolTip.GetShowOnDisabled(card), $"{name}: greyed on its tab, saying why.");
            }
            Check(!Find<Button>(window, "Spyro2LinksLevelLinks").IsEnabled && !Find<Button>(window, "YotdLinksLevelLinks").IsEnabled, "Level Links… is greyed on the Links tab of Spyro 2 and Year of the Dragon, saying why.");

            // Each tab holds its game's features in Spyro the Dragon's cards.
            Check(Find<Border>(window, "Spyro2CardAdd").GetLogicalDescendants().OfType<Button>().Any(b => b.Name == "Spyro2AddObject")
                && Find<Border>(window, "Spyro2CardRandom").GetLogicalDescendants().OfType<Button>().Any(b => b.Name == "Spyro2RandomObjects"),
                "Spyro 2's Objects tab: Add to this level (Add Object…) and Random objects (Random Objects…) cards.");
            Check(Find<Border>(window, "YotdCardAdd").GetLogicalDescendants().OfType<Button>().Any(b => b.Name == "YotdAddObjectButton")
                && Find<Border>(window, "YotdCardChanges").GetLogicalDescendants().OfType<Button>().Any(b => b.Name == "YotdUndoButton"),
                "Year of the Dragon's Objects tab: Add Object… and Undo in their cards (no longer in the top bar).");
            Check(Find<Border>(window, "Spyro2CardNewGround").GetLogicalDescendants().OfType<Button>().Any(b => b.Name == "Spyro2NewGroundRandom")
                && Find<Border>(window, "YotdCardNewGround").GetLogicalDescendants().OfType<Button>().Any(b => b.Name == "YotdNewGroundRandom"),
                "Both Ground tabs offer Random Level Here… in a New ground card.");
            Check(Find<StackPanel>(window, "Spyro2LookPanel").Children.OfType<Expander>().Any(e => e.Name == "Spyro2CardFly-in")
                && Find<StackPanel>(window, "YotdLookPanel").Children.OfType<Expander>().Any(e => e.Name == "YotdCardMusic"),
                "The Look tabs hold their sections as folding cards (Spyro 2's Fly-in, Year of the Dragon's Music).");
            Check(Find<Expander>(window, "Spyro2CardRandomGame").GetLogicalDescendants().OfType<Button>().Any(b => b.Name == "Spyro2GameRandomGame")
                && Find<Expander>(window, "YotdCardRandomGame").GetLogicalDescendants().OfType<Button>().Any(b => b.Name == "YotdGameRandomGame"),
                "Both Game tabs have a Random Game card.");
            Check(Find<Border>(window, "Spyro2CardWhole").GetLogicalDescendants().OfType<Button>().Any(b => b.Name == "Spyro2LinksExtraHomeworld")
                && Find<Border>(window, "YotdCardWhole").GetLogicalDescendants().OfType<Button>().Any(b => b.Name == "YotdLinksExtraHomeworld"),
                "Both Links tabs have Extra Homeworld… under The whole game.");

            // The export check: the badge checks the game as Create BIN would and says so; Game › Before you play too.
            Check(Find<TextBlock>(window, "Spyro2CheckBadgeText").Text == "Not checked yet" && Find<TextBlock>(window, "YotdCheckBadgeText").Text == "Not checked yet",
                "Before a check, both badges say Not checked yet.");
            window.SelectEditorGame(EditorGame.Spyro2); Pump();
            Find<Button>(window, "Spyro2CheckBadge").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Wait(() => Find<TextBlock>(window, "Spyro2CheckBadgeText").Text != "Not checked yet");
            Check(Find<TextBlock>(window, "Spyro2CheckBadgeText").Text == "Ready to play" && Find<Expander>(window, "Spyro2ExportCheck").Header is TextBlock { Text: "Export check · Ready to play" },
                "Spyro 2: the badge checks the game (nothing stops Create BIN) and Game › Before you play says the same.");
            window.MoveSpyro2Object(Find<EditorViewport>(window, "Spyro2Viewport").Mobys.First(m => m.Label == "Red gem"), 10, 0, 0); Pump();
            Check(Find<TextBlock>(window, "Spyro2CheckBadgeText").Text == "Not checked yet", "Spyro 2: a change makes the badge ask for a check again.");
            window.SelectEditorGame(EditorGame.YearOfTheDragon); Pump();
            Find<Button>(window, "YotdCheckBadge").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Wait(() => Find<TextBlock>(window, "YotdCheckBadgeText").Text != "Not checked yet");
            Check(Find<TextBlock>(window, "YotdCheckBadgeText").Text == "Ready to play", "Year of the Dragon: the badge checks the game too.");

            // Your game: a world folds away and back from its heading, as Spyro the Dragon's.
            var rows = Find<StackPanel>(window, "YotdNavigatorRows");
            var world = rows.Children.OfType<Button>().First();
            world.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
            rows = Find<StackPanel>(window, "YotdNavigatorRows");
            Check(Words(rows.Children.OfType<Button>().First().Content).StartsWith("▸  ", StringComparison.Ordinal) && !rows.Children.OfType<StackPanel>().First().IsVisible,
                "Year of the Dragon: a world's heading folds its levels away.");
            rows.Children.OfType<Button>().First().RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
            rows = Find<StackPanel>(window, "YotdNavigatorRows");
            Check(rows.Children.OfType<StackPanel>().First().IsVisible && ShellRows.Words(Find<Button>(window, "YotdNavigatorArea_1_0")).StartsWith("Sunny Villa", StringComparison.Ordinal),
                "…and back; the open level stands out.");

            // Game › Who you play as: Spyro until Hunter is chosen; the choice is one of the game's changes, and can be taken back.
            foreach (var (game, name, chosen, empty) in new (EditorGame, string, Func<bool>, Func<bool>)[]
            {
                (EditorGame.Spyro2, "Spyro2", () => Get<Spyro.Editor.Core.Spyro2.Spyro2Edits>(window, "_spyro2Edits").WholeGame?.PlayAsHunter == true, () => Get<Spyro.Editor.Core.Spyro2.Spyro2Edits>(window, "_spyro2Edits").WholeGame is null),
                (EditorGame.YearOfTheDragon, "Yotd", () => Get<Spyro.Editor.Core.YearOfTheDragon.YotdEdits>(window, "_yotdEdits").PlayAsHunter, () => Get<Spyro.Editor.Core.YearOfTheDragon.YotdEdits>(window, "_yotdEdits").PlayAs == Spyro.Editor.Core.Hunter.PlayAs.Spyro)
            })
            {
                window.SelectEditorGame(game); Pump();
                var card = Find<Expander>(window, name + "CardPlayAs"); card.IsExpanded = true; Pump();
                RadioButton Pick(string who) => card.GetLogicalDescendants().OfType<RadioButton>().Single(b => b.Name == name + "PlayAs" + who);
                TextBlock State() => card.GetLogicalDescendants().OfType<TextBlock>().Single(t => t.Name == name + "PlayAsState");
                Check((card.Header as TextBlock)?.Text == MainWindow.PlayAsTitle && Pick("Spyro").IsChecked == true && Pick("Hunter").IsChecked == false && !State().IsVisible && !chosen(), $"{name}: Game has Who you play as, on Spyro.");
                Pick("Hunter").IsChecked = true; Pump();
                Check(chosen() && Pick("Spyro").IsChecked == false && State().IsVisible && State().Text!.Contains("Hunter"), $"{name}: Hunter is kept with the game's changes, and the card says what that means.");
                if (Environment.GetEnvironmentVariable("UNIFIED_SHELL_UI_PICTURES") is { Length: > 0 } pictures)
                {
                    Get<TabControl>(window, name == "Yotd" ? "_yotdTabs" : "_spyro2Tabs").SelectedIndex = 4; Pump(); card.BringIntoView(); Pump(); Directory.CreateDirectory(pictures);
                    if (window.CaptureRenderedFrame() is { } frame) frame.Save(Path.Combine(pictures, $"play-as-{name}.png"));
                }
                // Ripto in his place: one of the three at a time.
                Pick("Ripto").IsChecked = true; Pump();
                Check(!chosen() && !empty() && Pick("Hunter").IsChecked == false && Pick("Spyro").IsChecked == false && State().IsVisible
                    && (State().Text!.StartsWith("You play as Ripto", StringComparison.Ordinal) || State().Text!.StartsWith("Ripto is read from your Spyro 2", StringComparison.Ordinal)),
                    $"{name}: Ripto takes Hunter's place among the game's changes, and the card says what that means: {State().Text}");
                if (Environment.GetEnvironmentVariable("UNIFIED_SHELL_UI_PICTURES") is { Length: > 0 } more && window.CaptureRenderedFrame() is { } second) second.Save(Path.Combine(more, $"play-as-ripto-{name}.png"));
                Pick("Spyro").IsChecked = true; Pump();
                Check(!chosen() && empty() && !State().IsVisible, $"{name}: choosing Spyro again leaves no change behind.");
            }
            Console.WriteLine($"UNIFIED_SHELL_UI_OK checks={checks}");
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
    }

    private static T Get<T>(object target, string name) => (T)target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(target)!;
    private static object? Invoke(object target, string name, params object[] args) => target.GetType().GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(target, args);
    private static T Find<T>(Control root, string name) where T : Control => root.GetLogicalDescendants().OfType<T>().Distinct().Single(c => c.Name == name);
    private static void Pump() { Dispatcher.UIThread.RunJobs(); }
    private static void Wait(Func<bool> predicate, int seconds = 20) { var limit = new WaitLimit(seconds); while (!predicate()) { Pump(); if (limit.Over) throw new TimeoutException(limit.ToString()); Thread.Sleep(5); } Pump(); }
}
