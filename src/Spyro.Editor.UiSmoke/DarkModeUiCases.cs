using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Diagnostics;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Spyro.Editor.App.Views;
using Spyro.Editor.Core.Editing;

/// <summary><c>--dark-mode-ui</c>: ☰ › Dark Mode on the three tabs (made-up games, no disc): it turns the open window dark and back to
/// exactly the brushes it had, every text on every tab reads well on what it stands on, colour samples stay as they are, a window opened
/// or a card put away meanwhile follows, and the choice is there at the next start.</summary>
internal static class DarkModeUiCases
{
    private static readonly StyledProperty<IBrush?>[] Painted = [Border.BackgroundProperty, TextElement.ForegroundProperty, Border.BorderBrushProperty, Avalonia.Controls.Shapes.Shape.FillProperty, Avalonia.Controls.Shapes.Shape.StrokeProperty];

    internal static void Run()
    {
        int checks = 0;
        void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); checks++; }
        string root = Directory.CreateTempSubdirectory("dark-mode-ui-").FullName, previous = Environment.CurrentDirectory, settings = Path.Combine(root, "settings");
        string? workspace = Environment.GetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE"), release = Environment.GetEnvironmentVariable("SPYRO_EDITOR_RELEASE");
        File.WriteAllText(Path.Combine(root, "spyro-level-catalog.json"), "{\"levels\":[]}");
        MainWindow? window = null;
        try
        {
            Environment.CurrentDirectory = root;
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE", root);
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_RELEASE", "1");
            Appearance.FolderForTesting = settings;
            Appearance.Install();
            Check(!Appearance.Dark && Application.Current!.RequestedThemeVariant == ThemeVariant.Light, "With nothing chosen yet the editor is light.");

            var spyro2 = new Spyro2TabUiCases.MadeUpGame(Path.Combine(root, "made-up-pictures"));
            var yotd = new YotdTabUiCases.MadeUpGame();
            MainWindow.Spyro2SourceForTesting = () => spyro2;
            MainWindow.YotdSourceForTesting = () => yotd;
            window = new MainWindow { Width = 1440, Height = 900 };
            typeof(MainWindow).GetMethod("ApplyFreshScene", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(window, [SceneDocument.New("Spyro One Level")]);
            window.Show(); Pump();
            window.SelectEditorGame(EditorGame.Spyro2); Pump();
            Find<Button>(window, "Spyro2NavigatorLevel_1").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Wait(() => window.Spyro2LevelForTesting?.Index == 1);
            window.SelectEditorGame(EditorGame.YearOfTheDragon); Pump();
            Find<Button>(window, "YotdNavigatorArea_1_0").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Wait(() => window.YotdAreaForTesting?.Key == "01.0");
            Visit(window, _ => { });
            EditorGame[] games = [EditorGame.Spyro1, EditorGame.Spyro2, EditorGame.YearOfTheDragon];

            // ---- The entry, on every tab, not ticked yet.
            string[] menus = ["EditorFileMenu", "Spyro2Menu", "YotdMenu"];
            MenuItem Entry(string menu)
            {
                var flyout = (MenuFlyout)Find<Button>(window, menu).Flyout!;
                return flyout.Items.OfType<MenuItem>().Single(i => (i.Header as string) == ShellMenuWords.DarkMode);
            }
            foreach (string menu in menus) Check(Entry(menu) is { IsEnabled: true, ToggleType: MenuItemToggleType.CheckBox, IsChecked: false }, $"{menu} has Dark Mode, off.");

            // ---- On: from Spyro 2's tab.
            // (Each game's own controls stand in the window only while it is shown.)
            var before = games.Select(g => { window.SelectEditorGame(g); Pump(); return Brushes(window); }).ToList();
            Check(before.All(b => b.Count > 200), $"The window's brushes are seen ({string.Join(", ", before.Select(b => b.Count))}).");
            window.SelectEditorGame(EditorGame.Spyro2); Pump();
            Entry("Spyro2Menu").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)); Pump();
            Check(Appearance.Dark && Application.Current.RequestedThemeVariant == ThemeVariant.Dark && window.ActualThemeVariant == ThemeVariant.Dark, "Dark Mode turns the open window dark.");
            Check(File.ReadAllText(Path.Combine(settings, "appearance.json")).Contains("true", StringComparison.Ordinal), "The choice is kept in the editor's settings.");
            foreach (string menu in menus)
            {
                var flyout = (MenuFlyout)Find<Button>(window, menu).Flyout!;
                window.SelectEditorGame(menu[0] switch { 'E' => EditorGame.Spyro1, 'S' => EditorGame.Spyro2, _ => EditorGame.YearOfTheDragon }); Pump();
                flyout.ShowAt(Find<Button>(window, menu)); Pump();
                Check(Entry(menu).IsChecked, $"{menu} ticks Dark Mode when it is on.");
                flyout.Hide(); Pump();
            }

            // ---- Every text on every tab can be read; no light card is left.
            List<string> hard = [], bright = [];
            int texts = 0;
            Visit(window, where =>
            {
                foreach (var text in window.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible && t.IsEffectivelyEnabled && !string.IsNullOrWhiteSpace(t.Text)))
                {
                    if (text.Foreground is not ISolidColorBrush { Color: { A: > 200 } ink }) continue;
                    texts++;
                    double contrast = Appearance.Contrast(ink, Appearance.Under(text) ?? Appearance.DarkPage);
                    if (contrast < 3) hard.Add($"{where}: \"{text.Text}\" {ink} on {Appearance.Under(text)} ({contrast:0.0})");
                }
                foreach (var box in window.GetVisualDescendants().OfType<Control>().Where(c => c.IsEffectivelyVisible && c.Bounds is { Width: > 90, Height: > 26 }))
                    if (box.IsSet(Border.BackgroundProperty) && box.GetValue(Border.BackgroundProperty) is ISolidColorBrush { Color: { A: > 200 } fill } && fill.ToHsl().L > 0.72)
                        bright.Add($"{where}: {box.GetType().Name} {box.Name} {fill}");
            });
            Check(texts > 250, $"The texts of the three games' tabs are looked at ({texts}).");
            Check(hard.Count == 0, "Every text reads well in the dark: " + string.Join(" | ", hard.Distinct().Take(12)));
            Check(bright.Count == 0, "No light card is left in the dark: " + string.Join(" | ", bright.Distinct().Take(12)));

            // ---- What is set, opened or put away meanwhile.
            var sample = new Border { Background = Appearance.Real(Colors.White) };
            var card = new Border { Background = new SolidColorBrush(Color.FromRgb(250, 251, 252)), Child = new TextBlock { Text = "A card", Foreground = new SolidColorBrush(Color.FromRgb(31, 38, 45)) } };
            var own = card.Background; // (its dark brush: set before it stands anywhere)
            Check(((ISolidColorBrush)own!).Color.ToHsl().L < 0.2, "A card made in dark mode is dark at once.");
            Check(((ISolidColorBrush)sample.Background!).Color == Colors.White, "A colour sample keeps its colour.");
            var onSample = new TextBlock { Text = "On white", Foreground = new SolidColorBrush(Color.FromRgb(31, 38, 45)) };
            var yellow = new Button { Content = "Go", Background = new SolidColorBrush(Color.FromRgb(31, 105, 191)), Foreground = Avalonia.Media.Brushes.White };
            sample.Child = onSample;
            var stack = new StackPanel { Children = { sample, card, yellow } };
            var other = new Window { Width = 300, Height = 200, Content = stack };
            other.Show(window); Pump();
            Check(((ISolidColorBrush)onSample.Foreground!).Color == Color.FromRgb(31, 38, 45), "Dark text on a light sample stays dark.");
            Check(((ISolidColorBrush)yellow.Background!).Color == Color.FromRgb(31, 105, 191) && ((ISolidColorBrush)yellow.Foreground!).Color == Colors.White, "A strong button keeps its colour and its white text.");
            Check(other.ActualThemeVariant == ThemeVariant.Dark, "A window opened in dark mode is dark.");
            stack.Children.Remove(card); Pump();

            // ---- And off again: exactly the brushes of before, also on what was put away.
            window.SelectEditorGame(EditorGame.Spyro1); Pump();
            Entry("EditorFileMenu").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)); Pump();
            Check(!Appearance.Dark && window.ActualThemeVariant == ThemeVariant.Light, "Dark Mode again turns the editor light.");
            stack.Children.Add(card); Pump();
            Check(((ISolidColorBrush)card.Background!).Color == Color.FromRgb(250, 251, 252) && ((ISolidColorBrush)((TextBlock)card.Child!).Foreground!).Color == Color.FromRgb(31, 38, 45), "A card put away in the dark is light again when it comes back.");
            other.Close(); Pump();
            foreach (var (game, was) in games.Zip(before))
            {
                window.SelectEditorGame(game); Pump();
                // (A tab makes some of its rows anew when it is shown: those of before are looked at where they still stand.)
                var now = Brushes(window);
                var kept = was.Where(b => now.ContainsKey(b.Key)).ToList();
                var changed = kept.Where(b => (now[b.Key] as ISolidColorBrush)?.Color != (b.Value as ISolidColorBrush)?.Color).ToList();
                Check(kept.Count > 60 && changed.Count == 0, $"{game} is as it was ({changed.Count} of {kept.Count} brushes are not): " + string.Join(" | ", changed.Take(8).Select(c => $"{c.Key.Element.GetType().Name} {c.Key.Element.Name} {c.Key.Property.Name} {c.Value} -> {now[c.Key]}")));
                Check(now.Values.All(b => !Appearance.IsDark(b)), $"{game}: no brush of dark mode is left.");
            }
            Check(File.ReadAllText(Path.Combine(settings, "appearance.json")).Contains("false", StringComparison.Ordinal), "Light is remembered too.");

            // ---- The next start.
            File.WriteAllText(Path.Combine(settings, "appearance.json"), "{\"dark\":true}"); Appearance.Install();
            Check(Appearance.Dark, "The next start is dark when the last one was.");
            File.WriteAllText(Path.Combine(settings, "appearance.json"), "not json"); Appearance.Install();
            Check(!Appearance.Dark, "A damaged choice means light, not a failed start.");
            Console.WriteLine($"DARK_MODE_UI_OK checks={checks}");
        }
        finally
        {
            Appearance.FolderForTesting = null;
            MainWindow.Spyro2SourceForTesting = null; MainWindow.YotdSourceForTesting = null;
            try { window?.Close(); Pump(); } catch (InvalidOperationException) { }
            Environment.CurrentDirectory = previous;
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE", workspace); Environment.SetEnvironmentVariable("SPYRO_EDITOR_RELEASE", release);
            try { Directory.Delete(root, recursive: true); } catch (IOException) { }
        }
    }

    /// <summary>Goes through the five task tabs of each game, every card open.</summary>
    private static void Visit(MainWindow window, Action<string> look)
    {
        foreach (var game in (EditorGame[])[EditorGame.Spyro1, EditorGame.Spyro2, EditorGame.YearOfTheDragon])
        {
            window.SelectEditorGame(game); Pump();
            var strip = window.GetVisualDescendants().OfType<TabControl>().Where(t => t.IsEffectivelyVisible && t.ItemCount >= 5 && t.Bounds.Width > 100).OrderByDescending(t => t.Bounds.Height).First();
            for (int tab = 0; tab < strip.ItemCount; tab++)
            {
                strip.SelectedIndex = tab; Pump();
                foreach (var expander in window.GetVisualDescendants().OfType<Expander>().Where(e => e.IsEffectivelyVisible).ToList()) expander.IsExpanded = true;
                Pump(); look($"{game} tab {tab}");
            }
            strip.SelectedIndex = 0; Pump();
        }
    }

    private static Dictionary<(StyledElement Element, StyledProperty<IBrush?> Property), IBrush?> Brushes(Window window) =>
        window.GetSelfAndLogicalDescendants().OfType<StyledElement>().Distinct().SelectMany(e => Painted.Where(p => e.IsSet(p) && e.GetDiagnostic(p).Priority == Avalonia.Data.BindingPriority.LocalValue).Select(p => (e, p)))
            .ToDictionary(k => (k.e, k.p), k => k.e.GetValue(k.p));

    private static T Find<T>(Window w, string name) where T : Control => w.GetLogicalDescendants().OfType<T>().First(c => c.Name == name);
    private static void Pump() { for (int i = 0; i < 6; i++) { Dispatcher.UIThread.RunJobs(); Thread.Sleep(4); } }
    private static void Wait(Func<bool> done) { var t = System.Diagnostics.Stopwatch.StartNew(); while (!done()) { if (t.Elapsed > TimeSpan.FromSeconds(60)) throw new TimeoutException(); Pump(); } Pump(); }
}
