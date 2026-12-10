using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;

namespace Spyro.Editor.App.Views;

/// <summary>
/// The editor's shell, shared by the three games' tabs so they look and work the same (Multi-Editor 1.0): the top bar (the
/// game's name, Find any command ⌘K, Create ▾, Save, Create BIN, the export check's badge and ☰; under it Edit Map | Game
/// Camera, Fit All and the disc), Your game on the left (worlds that fold open, each level tagged), the view in the middle,
/// the side panel on the right (the open level's name and gems, the Selected box, the five task tabs Ground / Objects /
/// Look / Links / Game) and the status line. Spyro the Dragon's editor (MainWindow.UiShell.cs, MainWindow.Overhaul.cs) is
/// built from these same pieces; Spyro 2's (MainWindow.Spyro2.cs) and Year of the Dragon's (MainWindow.YearOfTheDragon.cs)
/// plug their own levels, commands, tab contents and selection into them. A change here changes all three.
/// </summary>
public sealed partial class MainWindow
{
    // ---------------------------------------------------------------- The frame

    /// <summary>A game's whole panel: the top bar, notices (Spyro the Dragon's update notices), Your game | the view | the
    /// side panel, the status line.</summary>
    private static Grid ShellRoot(string? name, Control topBar, Control? notices, Control body, Control status)
    {
        Grid root = new()
        {
            RowDefinitions =
            {
                new RowDefinition(GridLength.Auto),
                new RowDefinition(GridLength.Auto),
                new RowDefinition(GridLength.Star),
                new RowDefinition(new GridLength(38))
            },
            Background = new SolidColorBrush(Color.FromRgb(238, 242, 245))
        };
        if (name != null) root.Name = name;
        root.Children.Add(topBar);
        if (notices != null)
        {
            Grid.SetRow(notices, 1);
            root.Children.Add(notices);
        }
        Grid.SetRow(body, 2);
        root.Children.Add(body);
        Grid.SetRow(status, 3);
        root.Children.Add(status);
        return root;
    }

    /// <summary>Your game | the view (with anything drawn over it) | the side panel, with a splitter between each.</summary>
    private static Grid ShellBody(Control navigator, Control view, Control? overView, Control sidebar)
    {
        Grid body = new()
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(new GridLength(210)) { MinWidth = 150, MaxWidth = 340 },
                new ColumnDefinition(new GridLength(5)),
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(new GridLength(5)),
                new ColumnDefinition(new GridLength(384)) { MinWidth = 360, MaxWidth = 520 }
            }
        };
        body.Children.Add(navigator);
        body.Children.Add(ShellSplitter(1));
        Grid.SetColumn(view, 2);
        body.Children.Add(view);
        if (overView != null)
        {
            Grid.SetColumn(overView, 2);
            body.Children.Add(overView);
        }
        body.Children.Add(ShellSplitter(3));
        Grid.SetColumn(sidebar, 4);
        body.Children.Add(sidebar);
        return body;
    }

    private static GridSplitter ShellSplitter(int column) => new()
    {
        Width = 5,
        Background = new SolidColorBrush(Color.FromRgb(221, 226, 232)),
        ResizeDirection = GridResizeDirection.Columns,
        ResizeBehavior = GridResizeBehavior.PreviousAndNext,
        HorizontalAlignment = HorizontalAlignment.Stretch,
        [Grid.ColumnProperty] = column
    };

    /// <summary>The status line: a dot, what just happened (cut short; Details shows all of it) and the game's buttons.</summary>
    private static Border ShellStatusBar(TextBlock status, params Control[] buttons)
    {
        Grid grid = new()
        {
            ColumnDefinitions = { new ColumnDefinition(new GridLength(10)), new ColumnDefinition(GridLength.Star) },
            ColumnSpacing = 8,
            Children =
            {
                new Border
                {
                    Width = 8,
                    Height = 8,
                    CornerRadius = new CornerRadius(4),
                    Background = new SolidColorBrush(ModernTeal),
                    VerticalAlignment = VerticalAlignment.Center
                }
            }
        };
        status.Foreground = new SolidColorBrush(Color.FromRgb(59, 68, 78));
        status.FontSize = 12;
        status.VerticalAlignment = VerticalAlignment.Center;
        status.TextWrapping = TextWrapping.NoWrap;
        status.TextTrimming = TextTrimming.CharacterEllipsis;
        Grid.SetColumn(status, 1);
        grid.Children.Add(status);
        for (int i = 0; i < buttons.Length; i++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
            Grid.SetColumn(buttons[i], 2 + i);
            grid.Children.Add(buttons[i]);
        }
        return new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(247, 249, 251)),
            BorderBrush = new SolidColorBrush(ModernLine),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(12, 6),
            Child = grid
        };
    }

    // ---------------------------------------------------------------- The top bar

    /// <summary>The top bar: the game's name, Find any command and the game's buttons; under them the view's controls and,
    /// on the right, the disc.</summary>
    private static Border ShellTopBar(Control brand, double brandWidth, Control search, Control actions, Control viewCommands, Control discText)
    {
        Grid topRow = new()
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(new GridLength(brandWidth)),
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Auto)
            },
            ColumnSpacing = 14
        };
        topRow.Children.Add(brand);
        Grid.SetColumn(search, 1);
        search.HorizontalAlignment = HorizontalAlignment.Left;
        topRow.Children.Add(search);
        Grid.SetColumn(actions, 2);
        topRow.Children.Add(actions);

        Grid bottomRow = new()
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) },
            ColumnSpacing = 12
        };
        bottomRow.Children.Add(viewCommands);
        Grid.SetColumn(discText, 1);
        bottomRow.Children.Add(discText);
        Grid.SetRow(bottomRow, 1);

        return new Border
        {
            Background = Brushes.White,
            BorderBrush = new SolidColorBrush(ModernLine),
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(14, 8),
            Child = new Grid
            {
                RowDefinitions = { new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Auto) },
                RowSpacing = 6,
                Children = { topRow, bottomRow }
            }
        };
    }

    /// <summary>The row of the top bar's buttons (Create ▾, Save, Create BIN, the badge, ☰).</summary>
    private static StackPanel ShellTopBarActions() => new()
    {
        Orientation = Orientation.Horizontal,
        Spacing = 8,
        VerticalAlignment = VerticalAlignment.Center,
        HorizontalAlignment = HorizontalAlignment.Right
    };

    /// <summary>The row under it: Edit Map | Game Camera, the view's action (Fit All …).</summary>
    private static StackPanel ShellViewCommands() => new()
    {
        Orientation = Orientation.Horizontal,
        Spacing = 8,
        VerticalAlignment = VerticalAlignment.Center
    };

    /// <summary>"Disc: …" on the right of the view's row.</summary>
    private static void StyleShellDiscText(TextBlock text)
    {
        text.FontSize = 11;
        text.FontWeight = FontWeight.SemiBold;
        text.TextTrimming = TextTrimming.CharacterEllipsis;
        text.MaxWidth = 220;
        text.VerticalAlignment = VerticalAlignment.Center;
        text.HorizontalAlignment = HorizontalAlignment.Right;
    }

    private static void ShowShellDisc(TextBlock text, string? path, string none)
    {
        bool found = path != null && File.Exists(path);
        string? cue = found ? Path.ChangeExtension(path!, ".cue") : null;
        text.Text = !found ? none : $"Disc: {Path.GetFileName(cue != null && File.Exists(cue) ? cue : path!)}";
        text.Foreground = new SolidColorBrush(found ? Color.FromRgb(36, 118, 77) : Color.FromRgb(150, 83, 41));
        ToolTip.SetTip(text, found ? path : null);
    }

    /// <summary>The game's picture and name, top left.</summary>
    private static Control ShellBrandTitle(string title, string line, Color colour)
    {
        Grid brand = new()
        {
            Height = 52,
            ColumnDefinitions = { new ColumnDefinition(new GridLength(48)), new ColumnDefinition(GridLength.Star) },
            ColumnSpacing = 10,
            VerticalAlignment = VerticalAlignment.Center
        };
        try
        {
            brand.Children.Add(new Image
            {
                Source = LoadAssetBitmap("Assets/Brand/app-icon.png"),
                Width = 48,
                Height = 48,
                Stretch = Stretch.Uniform,
                VerticalAlignment = VerticalAlignment.Center
            });
        }
        catch
        {
            brand.Children.Add(new Border { Width = 44, Height = 44, CornerRadius = new CornerRadius(6), Background = new SolidColorBrush(ModernTeal) });
        }
        StackPanel words = new() { Spacing = 1, VerticalAlignment = VerticalAlignment.Center };
        words.Children.Add(new TextBlock { Text = title, FontSize = 18, FontWeight = FontWeight.Bold, Foreground = new SolidColorBrush(colour), TextWrapping = TextWrapping.NoWrap });
        words.Children.Add(new TextBlock { Text = line, FontSize = 10, FontWeight = FontWeight.Bold, Foreground = new SolidColorBrush(ModernMutedInk) });
        Grid.SetColumn(words, 1);
        brand.Children.Add(words);
        return brand;
    }

    /// <summary>Edit Map | Game Camera, as one control with a frame.</summary>
    private static Border ShellViewModeSegment(ToggleButton map, ToggleButton fly)
    {
        map.Padding = new Thickness(12, 6);
        fly.Padding = new Thickness(12, 6);
        map.MinHeight = 34;
        fly.MinHeight = 34;
        Grid segments = new() { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star) } };
        segments.Children.Add(map);
        Grid.SetColumn(fly, 1);
        segments.Children.Add(fly);
        return new Border
        {
            BorderBrush = new SolidColorBrush(Color.FromRgb(188, 197, 207)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(5),
            ClipToBounds = true,
            Child = segments
        };
    }

    /// <summary>The top bar's export check: a few words, the full check on a click.</summary>
    private static Button ShellCheckBadge(string name, string textName, out TextBlock text)
    {
        text = new TextBlock
        {
            Name = textName,
            FontSize = 12,
            FontWeight = FontWeight.SemiBold,
            VerticalAlignment = VerticalAlignment.Center,
            MaxWidth = 170,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        return new Button
        {
            Name = name,
            Content = text,
            MinHeight = 34,
            Padding = new Thickness(10, 4),
            Background = new SolidColorBrush(Color.FromRgb(240, 244, 247)),
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(5)
        };
    }

    // ---------------------------------------------------------------- Find any command

    /// <summary>One game's Find any command: its box, the list of what it finds and how to run one.</summary>
    private sealed class ShellCommandSearch
    {
        public required TextBox Box { get; init; }
        public required Popup Popup { get; init; }
        public required ListBox List { get; init; }
        public required Func<string, List<EditorCommand>> Match { get; init; }
        /// <summary>The words the list was last filled for (Enter on newer words runs their closest match).</summary>
        public string? ShownFor { get; set; }
    }

    /// <summary>The search box with its list (the closest first; Enter or a click runs one; ⌘K / Ctrl+K comes here while
    /// <paramref name="shown"/>). <paramref name="run"/> gets the command chosen (null: nothing matched) and the words typed.</summary>
    private Control BuildShellCommandSearch(string boxName, string listName, Func<string, List<EditorCommand>> match,
        Func<EditorCommand?, string, Task> run, Func<bool> shown, out ShellCommandSearch search)
    {
        TextBox box = new()
        {
            Name = boxName,
            PlaceholderText = OperatingSystem.IsMacOS() ? "Find any command  ⌘K" : "Find any command  Ctrl+K",
            MinWidth = 220, MaxWidth = 340, MinHeight = 34, FontSize = 13,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        ListBox list = new()
        {
            Name = listName,
            MaxHeight = 380, MinWidth = 340,
            ItemTemplate = new FuncDataTemplate<EditorCommand>((command, _) => new StackPanel
            {
                Spacing = 1,
                Children =
                {
                    new TextBlock { Text = command?.Title, FontSize = 13, FontWeight = FontWeight.SemiBold, Foreground = new SolidColorBrush(ModernInk) },
                    new TextBlock { Text = command?.Where, FontSize = 11, Foreground = new SolidColorBrush(ModernMutedInk) }
                }
            })
        };
        Popup popup = new()
        {
            PlacementTarget = box,
            Placement = PlacementMode.BottomEdgeAlignedLeft,
            IsLightDismissEnabled = true,
            Child = new Border
            {
                Background = Brushes.White, BorderBrush = new SolidColorBrush(ModernLine), BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6), Padding = new Thickness(4), Child = list
            }
        };
        var made = search = new ShellCommandSearch { Box = box, Popup = popup, List = list, Match = match };
        box.TextChanged += (_, _) => RefreshShellCommandResults(made);
        box.GotFocus += (_, _) => RefreshShellCommandResults(made);
        box.LostFocus += (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            if (box.IsFocused != true && list.IsKeyboardFocusWithin != true)
                popup.IsOpen = false;
        }, Avalonia.Threading.DispatcherPriority.Background);
        box.KeyDown += async (_, e) =>
        {
            switch (e.Key)
            {
                case Key.Down:
                    if (list.ItemCount > 0) list.SelectedIndex = Math.Min(list.ItemCount - 1, list.SelectedIndex + 1);
                    e.Handled = true; break;
                case Key.Up:
                    if (list.ItemCount > 0) list.SelectedIndex = Math.Max(0, list.SelectedIndex - 1);
                    e.Handled = true; break;
                case Key.Enter:
                    e.Handled = true;
                    // The one picked in the list; the closest match when the list is not yet filled for the words typed.
                    string typed = box.Text ?? "";
                    await run(made.ShownFor == typed ? list.SelectedItem as EditorCommand ?? list.Items.OfType<EditorCommand>().FirstOrDefault() : match(typed).FirstOrDefault(), typed);
                    break;
                case Key.Escape:
                    CloseShellCommandSearch(made); e.Handled = true; break;
            }
        };
        list.Tapped += async (_, _) =>
        {
            if (list.SelectedItem is EditorCommand command) await run(command, box.Text ?? "");
        };
        AddHandler(KeyDownEvent, (_, e) =>
        {
            if (shown() && e.Key == Key.K && (e.KeyModifiers == KeyModifiers.Meta || e.KeyModifiers == KeyModifiers.Control))
            {
                box.Focus();
                box.SelectAll();
                e.Handled = true;
            }
        }, RoutingStrategies.Tunnel);
        ToolTip.SetTip(box, "Type what you want to do (a doorway, the music, a random level, Stone Hill…) and press Enter.");
        return new Panel { VerticalAlignment = VerticalAlignment.Center, Children = { box, popup } };
    }

    private static void RefreshShellCommandResults(ShellCommandSearch search)
    {
        var found = search.Match(search.Box.Text ?? "");
        search.ShownFor = search.Box.Text ?? "";
        search.List.ItemsSource = found;
        search.List.SelectedIndex = found.Count > 0 ? 0 : -1;
        search.Popup.IsOpen = search.Box.IsFocused && found.Count > 0;
    }

    private static void CloseShellCommandSearch(ShellCommandSearch search)
    {
        search.Popup.IsOpen = false;
        search.Box.Text = "";
    }

    /// <summary>The commands whose name or place holds every word typed, the closest first (14 at most).</summary>
    private static List<EditorCommand> MatchShellCommands(List<EditorCommand> all, string text)
    {
        string[] words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (words.Length == 0)
            return [.. all.Take(14)];
        static string Fold(string s) => s.Replace("…", "").Replace("'", "").Replace("’", "");
        return [.. all
            .Where(c => words.All(w => Fold(c.Title + " " + c.Where).Contains(Fold(w), StringComparison.OrdinalIgnoreCase)))
            .OrderBy(c => c.Title.StartsWith(words[0], StringComparison.OrdinalIgnoreCase) ? 0 : c.Title.Contains(words[0], StringComparison.OrdinalIgnoreCase) ? 1 : 2)
            .ThenBy(c => c.Title.Length)
            .Take(14)];
    }

    /// <summary>A command for every entry of a menu (greyed entries say why instead of running).</summary>
    private static IEnumerable<EditorCommand> ShellMenuCommands(IEnumerable<ToolbarAction> actions, string where, Func<string, string, Task> refuse) =>
        actions.Where(a => !ReferenceEquals(a, MenuSeparator)).Select(a => a.Unavailable is { } why
            ? new EditorCommand(a.Label, where + " · not yet", () => refuse(a.Label.TrimEnd('…'), why))
            : new EditorCommand(a.Label, where, a.Execute));

    /// <summary>A card of a game's tab the search takes the user to (the tab chosen, the card scrolled into sight).</summary>
    private static EditorCommand ShellPlace(string title, string tabName, TabControl? tabs, int tab, Func<Control?> card, string keywords = "") =>
        new(title, tabName + " tab" + (keywords.Length > 0 ? " · " + keywords : ""), () =>
        {
            if (tabs != null) tabs.SelectedIndex = tab;
            Avalonia.Threading.Dispatcher.UIThread.Post(() => card()?.BringIntoView(), Avalonia.Threading.DispatcherPriority.Background);
            return Task.CompletedTask;
        });

    // ---------------------------------------------------------------- Your game

    /// <summary>Your game: its heading, a filter and the worlds with their levels (rows made by the game).</summary>
    private static Border ShellNavigatorFrame(string name, TextBox filter, StackPanel rows)
    {
        Grid layout = new()
        {
            RowDefinitions = { new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star) },
            RowSpacing = 8
        };
        layout.Children.Add(new TextBlock { Text = "Your game", FontSize = 13, FontWeight = FontWeight.SemiBold, Foreground = new SolidColorBrush(ModernInk) });
        Grid.SetRow(filter, 1);
        layout.Children.Add(filter);
        var scroll = new ScrollViewer { Content = rows, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        Grid.SetRow(scroll, 2);
        layout.Children.Add(scroll);
        return new Border
        {
            Name = name,
            Background = new SolidColorBrush(ModernPanel),
            BorderBrush = new SolidColorBrush(ModernLine),
            BorderThickness = new Thickness(0, 0, 1, 0),
            Padding = new Thickness(10, 12, 8, 10),
            Child = layout
        };
    }

    private static TextBox ShellNavigatorFilter(string name) => new() { Name = name, PlaceholderText = "Find a level", MinHeight = 30, FontSize = 12 };

    /// <summary>A world's heading in Your game: it folds its levels away and back (▾ open, ▸ folded).</summary>
    private static Button ShellNavigatorWorld(string name, string title, bool open, bool accent) => new()
    {
        Name = name,
        Content = new TextBlock
        {
            Text = (open ? "▾  " : "▸  ") + title,
            FontSize = 12, FontWeight = FontWeight.SemiBold,
            Foreground = new SolidColorBrush(accent ? ModernTeal : ModernInk)
        },
        HorizontalAlignment = HorizontalAlignment.Stretch,
        HorizontalContentAlignment = HorizontalAlignment.Left,
        Padding = new Thickness(4, 4), MinHeight = 26,
        Background = Brushes.Transparent, BorderThickness = new Thickness(0)
    };

    /// <summary>The levels under a world's heading.</summary>
    private static StackPanel ShellNavigatorWorldRows() => new() { Spacing = 1, Margin = new Thickness(10, 2, 0, 4) };

    /// <summary>A level in Your game: its name, its tags on the right (homeworld, built, edited …); the open one stands out.</summary>
    private static Button ShellNavigatorRow(string name, string text, string tag, bool current, string tip, bool sub = false)
    {
        var label = new TextBlock { Text = text, FontSize = sub ? 11.5 : 12, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
        var tags = new TextBlock
        {
            Text = tag, FontSize = 10,
            Foreground = new SolidColorBrush(current ? ModernBlue : ModernMutedInk), VerticalAlignment = VerticalAlignment.Center
        };
        var row = new ShellNavigatorRowPanel();
        row.Children.Add(label);
        row.Children.Add(tags);
        var button = new Button
        {
            Name = name,
            Content = row,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Padding = new Thickness(6, 3),
            MinHeight = 24,
            Background = current ? new SolidColorBrush(Color.FromRgb(222, 234, 248)) : Brushes.Transparent,
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(4),
            Foreground = new SolidColorBrush(current ? ModernBlue : ModernInk),
            FontWeight = current ? FontWeight.SemiBold : FontWeight.Normal
        };
        if (sub)
        {
            button.Margin = new Thickness(12, 0, 0, 0);
            button.MinHeight = 22;
        }
        ToolTip.SetTip(button, tip);
        return button;
    }

    /// <summary>A row of Your game: the name on the left and its tags on the right, as two columns 6 apart; when both do
    /// not fit (a long name with "built · your world's homeworld"), the tags go on a line of their own under the name so
    /// the name is never squeezed out.</summary>
    internal sealed class ShellNavigatorRowPanel : Panel
    {
        private const double Spacing = 6;

        /// <summary>True when the tags stand under the name.</summary>
        internal bool Stacked { get; private set; }

        private Control? Label => Children.Count > 0 ? Children[0] : null;
        private Control? Tags => Children.Count > 1 ? Children[1] : null;

        protected override Size MeasureOverride(Size availableSize)
        {
            if (Label is not { } label || Tags is not { } tags) return default;
            var free = new Size(double.PositiveInfinity, availableSize.Height);
            tags.Measure(free);
            label.Measure(free);
            double nameWidth = label.DesiredSize.Width, tagWidth = tags.DesiredSize.Width;
            Stacked = tagWidth > 0 && !double.IsInfinity(availableSize.Width) && nameWidth + Spacing + tagWidth > availableSize.Width + 0.5;
            if (Stacked)
            {
                label.Measure(new Size(availableSize.Width, double.PositiveInfinity));
                return new Size(Math.Max(label.DesiredSize.Width, Math.Min(tagWidth, availableSize.Width)), label.DesiredSize.Height + tags.DesiredSize.Height);
            }
            double room = double.IsInfinity(availableSize.Width) ? double.PositiveInfinity : Math.Max(0, availableSize.Width - tagWidth - Spacing);
            label.Measure(new Size(room, availableSize.Height));
            return new Size(label.DesiredSize.Width + Spacing + tagWidth, Math.Max(label.DesiredSize.Height, tags.DesiredSize.Height));
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            if (Label is not { } label || Tags is not { } tags) return finalSize;
            double tagWidth = Math.Min(tags.DesiredSize.Width, finalSize.Width);
            if (Stacked)
            {
                double nameHeight = label.DesiredSize.Height;
                label.Arrange(new Rect(0, 0, finalSize.Width, nameHeight));
                tags.Arrange(new Rect(finalSize.Width - tagWidth, nameHeight, tagWidth, Math.Max(0, finalSize.Height - nameHeight)));
                return finalSize;
            }
            label.Arrange(new Rect(0, 0, Math.Max(0, finalSize.Width - tagWidth - Spacing), finalSize.Height));
            tags.Arrange(new Rect(finalSize.Width - tagWidth, 0, tagWidth, finalSize.Height));
            return finalSize;
        }
    }

    /// <summary>One world of Your game for Spyro 2 and Year of the Dragon: its key, title and levels.</summary>
    private sealed record ShellWorld(string Key, string Title, IReadOnlyList<ShellLevelRow> Rows);

    /// <summary>A level (or a sub-area under it) in Your game, and how to open it.</summary>
    private sealed record ShellLevelRow(string Name, string Text, string Tag, bool Current, string Tip, Func<Task> Open, bool Sub = false, string Match = "");

    /// <summary>Fills Your game's rows with the worlds (open or folded as the user left them in <paramref name="opened"/>;
    /// otherwise the world of the open level, every world while none is open, and every match of the filter open).</summary>
    private static void FillShellNavigator(StackPanel rows, string prefix, IReadOnlyList<ShellWorld> worlds, string filter, Dictionary<string, bool> opened, Action refresh)
    {
        rows.Children.Clear();
        bool anyOpen = worlds.Any(w => w.Rows.Any(r => r.Current));
        foreach (var world in worlds)
        {
            bool Match(ShellLevelRow r) => filter.Length == 0 || (r.Match.Length > 0 ? r.Match : r.Text).Contains(filter, StringComparison.OrdinalIgnoreCase);
            var shown = world.Rows.Where(Match).ToList();
            if (shown.Count == 0 && !(filter.Length > 0 && world.Title.Contains(filter, StringComparison.OrdinalIgnoreCase)))
                continue;
            if (shown.Count == 0) shown = [.. world.Rows];
            bool holdsCurrent = world.Rows.Any(r => r.Current);
            bool open = filter.Length > 0 || (opened.TryGetValue(world.Key, out bool o) ? o : holdsCurrent || !anyOpen);
            var levels = ShellNavigatorWorldRows();
            foreach (var level in shown)
            {
                var row = ShellNavigatorRow(level.Name, level.Text, level.Tag, level.Current, level.Tip, level.Sub);
                var open1 = level.Open;
                row.Click += async (_, _) => await open1();
                levels.Children.Add(row);
            }
            levels.IsVisible = open;
            var header = ShellNavigatorWorld(prefix + "NavigatorWorld_" + world.Key, world.Title, open, accent: false);
            string key = world.Key;
            header.Click += (_, _) =>
            {
                opened[key] = !levels.IsVisible;
                refresh();
            };
            rows.Children.Add(header);
            rows.Children.Add(levels);
        }
    }

    // ---------------------------------------------------------------- The side panel

    /// <summary>The side panel: the open level's name and lines, the Selected box, the task tabs.</summary>
    private static Border ShellSidebar(Control header, Control? selected, TabControl tabs)
    {
        Grid layout = new()
        {
            RowDefinitions = { new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star) }
        };
        layout.Children.Add(header);
        if (selected != null)
        {
            Grid.SetRow(selected, 1);
            layout.Children.Add(selected);
        }
        Grid.SetRow(tabs, 2);
        layout.Children.Add(tabs);
        return new Border
        {
            Background = Brushes.White,
            BorderBrush = new SolidColorBrush(ModernLine),
            BorderThickness = new Thickness(1, 0, 0, 0),
            Child = layout
        };
    }

    /// <summary>The open level's name (large) with its lines under it: its treasure or gems, what is left to do.</summary>
    private static Border ShellLevelHeader(TextBlock title, params TextBlock[] lines)
    {
        title.FontSize = 18;
        title.FontWeight = FontWeight.SemiBold;
        title.Foreground = new SolidColorBrush(ModernInk);
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        StackPanel text = new() { Spacing = 3 };
        text.Children.Add(title);
        foreach (var line in lines) text.Children.Add(line);
        return new Border
        {
            Background = new SolidColorBrush(ModernSurface),
            BorderBrush = new SolidColorBrush(ModernLine),
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(16, 12),
            Child = text
        };
    }

    /// <summary>The header's treasure/gems line (blue) or a plain line.</summary>
    private static void StyleShellHeaderLine(TextBlock line, bool treasure)
    {
        line.FontSize = 12;
        line.TextWrapping = TextWrapping.Wrap;
        if (!treasure) return;
        line.FontWeight = FontWeight.SemiBold;
        line.Foreground = new SolidColorBrush(Color.FromRgb(36, 94, 130));
    }

    private static readonly Color ShellTreasureInk = Color.FromRgb(36, 94, 130);

    /// <summary>The Selected box above the tabs, whatever tab is open: its heading folds it away (to give the tabs the room)
    /// and back, saying what is selected while folded.</summary>
    private static Border ShellSelectedFrame(string boxName, string foldName, Control body, Func<string> title, out Action refreshFolded)
    {
        var label = new Button
        {
            Name = foldName,
            Content = new TextBlock { Text = "▾  Selected", FontSize = 11, FontWeight = FontWeight.SemiBold, Foreground = new SolidColorBrush(ModernMutedInk) },
            Background = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(0), MinHeight = 18
        };
        ToolTip.SetTip(label, "Fold what is selected away, or show it again.");
        void Refresh() => ((TextBlock)label.Content!).Text = (body.IsVisible ? "▾  " : "▸  ") + "Selected" + (body.IsVisible ? "" : ": " + title());
        label.Click += (_, _) =>
        {
            body.IsVisible = !body.IsVisible;
            Refresh();
        };
        refreshFolded = () => { if (!body.IsVisible) Refresh(); };
        var content = new StackPanel { Spacing = 6, Children = { label, body } };
        return new Border
        {
            Name = boxName,
            Background = new SolidColorBrush(Color.FromRgb(246, 249, 252)),
            BorderBrush = new SolidColorBrush(ModernLine),
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(14, 10),
            Child = new ScrollViewer
            {
                Content = content, MaxHeight = 300,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Auto
            }
        };
    }

    /// <summary>The task tabs' strip (Ground, Objects, Look, Links, Game), each tab made by <see cref="NewModernWorkspaceTab"/>.</summary>
    private static TabControl ShellTabControl(string name) => new()
    {
        Name = name,
        MinHeight = 0,
        HorizontalContentAlignment = HorizontalAlignment.Stretch,
        VerticalContentAlignment = VerticalAlignment.Stretch
    };

    // ---------------------------------------------------------------- Cards in the tabs

    /// <summary>Splits a column of controls at its section headings (<see cref="ModernSectionHeading"/>) into the tabs'
    /// cards: what comes before the first heading goes in a card called <paramref name="firstTitle"/> (none when null: it
    /// stays as plain lines on top); <paramref name="disclosures"/> makes them folding cards (Look, Game) instead of
    /// boxes (Ground, Objects, Links). <paramref name="rename"/> gives a heading another card title.</summary>
    private static List<Control> ShellCards(StackPanel flat, string? firstTitle, bool disclosures, ICollection<string>? expanded = null,
        IReadOnlyDictionary<string, string>? rename = null)
    {
        List<(string? Title, StackPanel Content)> sections = [(firstTitle, new StackPanel { Spacing = 8 })];
        foreach (var child in flat.Children.ToList())
        {
            flat.Children.Remove(child);
            if (child is TextBlock heading && heading.Classes.Contains(SectionHeadingClass))
            {
                string title = heading.Text ?? "";
                sections.Add((rename != null && rename.TryGetValue(title, out var other) ? other : title, new StackPanel { Spacing = 8 }));
                continue;
            }
            sections[^1].Content.Children.Add(child);
        }
        List<Control> cards = [];
        foreach (var (title, content) in sections)
        {
            if (content.Children.Count == 0) continue;
            if (title == null) { cards.AddRange(content.Children.ToList().Select(c => { content.Children.Remove(c); return c; })); continue; }
            cards.Add(disclosures ? ShellDisclosure(title, content, expanded?.Contains(title) == true) : TerrainCard(title, content));
        }
        return cards;
    }

    /// <summary>A card's title as part of a control's name (letters, digits and dashes).</summary>
    private static string ShellTitleKey(string title) => new([.. title.Where(c => char.IsLetterOrDigit(c) || c == '-')]);

    /// <summary>The title of a card made by <see cref="ShellCards"/>, as part of its name.</summary>
    private static string ShellCardKey(Control card)
    {
        string title = "";
        if (card is Expander { Header: TextBlock header }) title = header.Text ?? "";
        else if (card is Border { Child: StackPanel stack } && stack.Children.Count > 0 && stack.Children[0] is TextBlock first) title = first.Text ?? "";
        return ShellTitleKey(title);
    }

    /// <summary>A folding card (as Spyro the Dragon's Look and Game cards), named after its title.</summary>
    private static Expander ShellDisclosure(string title, Control content, bool expanded, string? name = null)
    {
        var card = (Expander)BuildModernDisclosure(title, content, expanded);
        if (name != null) card.Name = name;
        return card;
    }

    /// <summary>Something Spyro the Dragon's editor has that this game can't do yet: its card, greyed, saying why.</summary>
    private static Control ShellNotYet(string title, string why, string? name = null)
    {
        var card = new Expander
        {
            Header = new TextBlock { Text = title, FontSize = 13, FontWeight = FontWeight.SemiBold, Foreground = new SolidColorBrush(Color.FromRgb(150, 156, 166)) },
            IsExpanded = false,
            IsEnabled = false,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Content = new TextBlock { Text = why, TextWrapping = TextWrapping.Wrap, FontSize = 12 }
        };
        if (name != null) card.Name = name;
        ToolTip.SetTip(card, "Not yet for this game: " + why);
        ToolTip.SetShowOnDisabled(card, true);
        var note = new TextBlock { Text = why, TextWrapping = TextWrapping.Wrap, FontSize = 11, Foreground = new SolidColorBrush(ModernMutedInk), Margin = new Thickness(4, 0, 4, 4) };
        return new StackPanel { Spacing = 2, Children = { card, note } };
    }

    /// <summary>A button of a card, as wide as the card (Spyro the Dragon's Links buttons).</summary>
    private static Button ShellCardButton(Button button, string name, string tip)
    {
        button.Name = name;
        StyleModernSecondaryButton(button);
        button.HorizontalAlignment = HorizontalAlignment.Stretch;
        ToolTip.SetTip(button, tip);
        return button;
    }

    /// <summary>The Selected box's buttons side by side in equal widths (as Spyro the Dragon's Copy, Paste, Undo, Remove).</summary>
    private static Grid ShellActionGrid(Panel buttons)
    {
        var all = buttons.Children.OfType<Button>().ToList();
        buttons.Children.Clear();
        Grid grid = NewEqualButtonGrid(Math.Max(1, all.Count));
        for (int i = 0; i < all.Count; i++) AddModernGridButton(grid, all[i], i);
        return grid;
    }

    /// <summary>A greyed button saying why (its tip shows while it is greyed).</summary>
    private static Button ShellGreyedButton(string text, string name, string why)
    {
        var button = NewButton(text);
        ShellCardButton(button, name, why);
        button.IsEnabled = false;
        ToolTip.SetShowOnDisabled(button, true);
        return button;
    }

    /// <summary>The tab's opening words, under its heading (as Spyro the Dragon's Look and Game tabs).</summary>
    private static TextBlock ShellTabNote(string text) => new()
    {
        Text = text, TextWrapping = TextWrapping.Wrap, FontSize = 12, Foreground = new SolidColorBrush(ModernMutedInk)
    };

    /// <summary>Spyro the Dragon's list of the level's objects, for another game: rows with a colour bar, a picture, the name
    /// and a second line; picking one never scrolls the side panel away.</summary>
    private static void StyleShellObjectList(ListBox list)
    {
        list.MinHeight = 320;
        list.MaxHeight = 520;
        list.Background = Brushes.White;
        list.BorderThickness = new Thickness(0);
        ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);
        list.AddHandler(RequestBringIntoViewEvent, (_, e) => e.Handled = true);
    }

    private static Border ShellListFrame(ListBox list) => new()
    {
        BorderBrush = new SolidColorBrush(ModernLine),
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(6),
        ClipToBounds = true,
        Child = list
    };

    /// <summary>A row of another game's Objects list in Spyro the Dragon's look: the kind's colour on the left, its picture,
    /// its name (bold) and kind.</summary>
    private static Control ShellObjectRow(Control picture, string name, string detail, Spyro.Editor.Core.Primitives.ColorRgba colour, bool removed)
    {
        var words = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        words.Children.Add(new TextBlock { Text = name, FontSize = 12, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap, Foreground = new SolidColorBrush(removed ? ModernMutedInk : ModernInk) });
        words.Children.Add(new TextBlock { Text = detail, FontSize = 11, TextWrapping = TextWrapping.Wrap, LineHeight = 16, Foreground = new SolidColorBrush(Color.FromRgb(78, 88, 99)) });
        var row = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star) }, ColumnSpacing = 8 };
        row.Children.Add(picture);
        Grid.SetColumn(words, 1);
        row.Children.Add(words);
        return new Border
        {
            BorderBrush = new SolidColorBrush(Color.FromRgb(colour.R, colour.G, colour.B)),
            BorderThickness = new Thickness(4, 0, 0, 0),
            Padding = new Thickness(8, 5),
            Margin = new Thickness(2, 3),
            Child = row
        };
    }

    /// <summary>Details on the status line of another game's tab: the whole message in a window (as Spyro the Dragon's).</summary>
    private async Task ShowShellStatusDetailsAsync(string? text)
    {
        Window dialog = new()
        {
            Title = "Status Details", Width = 720, Height = 320,
            MinWidth = 400, MinHeight = 220, CanResize = true,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new TextBox
            {
                Name = "StatusDetailsMessage", Text = text ?? "",
                IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(16), HorizontalAlignment = HorizontalAlignment.Stretch
            }
        };
        await dialog.ShowDialog(this);
    }

    /// <summary>The badge's words for a game's own check (null: not checked since the last change).</summary>
    private static void ShowShellCheck(TextBlock badge, Button button, IReadOnlyList<string>? problems)
    {
        badge.Text = problems == null ? "Not checked yet" : problems.Count == 0 ? "Ready to play" : problems.Count == 1 ? "1 thing to fix" : $"{problems.Count} things to fix";
        badge.Foreground = new SolidColorBrush(problems == null ? ModernInk : problems.Count == 0 ? ModernGreen : Color.FromRgb(176, 96, 0));
        ToolTip.SetTip(button, problems == null ? "Check the game for anything that would stop Create BIN."
            : problems.Count == 0 ? "Nothing stops Create BIN.\nClick to check again."
            : string.Join("\n", problems.Take(6).Select(p => "• " + p)) + (problems.Count > 6 ? $"\n…and {problems.Count - 6} more." : "") + "\nClick for the full check.");
    }

    /// <summary>The card of Game › Before you play for a game's own check: its summary as the header, what stops Create BIN
    /// listed, and Check Now.</summary>
    private static (Expander Card, StackPanel Lines) ShellExportCheckCard(string name, IReadOnlyList<string>? problems, Func<Task> check)
    {
        var lines = new StackPanel { Spacing = 6 };
        if (problems == null) lines.Children.Add(ShellTabNote("Not checked since your last change. Check Now (or the badge in the top bar) looks for anything that would stop Create BIN."));
        else if (problems.Count == 0) lines.Children.Add(ShellTabNote("Nothing stops Create BIN."));
        else foreach (var p in problems) lines.Children.Add(new TextBlock { Text = "• " + p, TextWrapping = TextWrapping.Wrap, FontSize = 12, Foreground = new SolidColorBrush(Color.FromRgb(176, 96, 0)) });
        var now = NewAsyncButton("Check Now", check);
        ShellCardButton(now, name + "Now", "Look for anything that would stop Create BIN, and list it here.");
        lines.Children.Add(now);
        var header = new TextBlock
        {
            Text = "Export check · " + (problems == null ? "Not checked yet" : problems.Count == 0 ? "Ready to play" : $"{problems.Count} to fix"),
            TextWrapping = TextWrapping.Wrap, FontSize = 12,
            Foreground = new SolidColorBrush(problems == null ? ModernInk : problems.Count == 0 ? ModernGreen : Color.FromRgb(176, 96, 0))
        };
        var card = new Expander
        {
            Name = name, Header = header, IsExpanded = problems is { Count: > 0 },
            HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Content = new Border { Padding = new Thickness(0, 8, 0, 4), Child = lines }
        };
        return (card, lines);
    }

    /// <summary>The contextual view button: Fit All on the map; on the Game Camera, Frame Selection with something selected,
    /// else Return to Entry.</summary>
    private static void RefreshShellViewAction(Button button, EditorViewport view)
    {
        if (view.ViewMode == ViewportViewMode.Map)
        {
            button.Content = "Fit All";
            ToolTip.SetTip(button, "Fit the whole level in the top-down view.");
            return;
        }
        bool frame = view.SelectedMoby is { IsRemoved: false };
        button.Content = frame ? "Frame Selection" : "Return to Entry";
        ToolTip.SetTip(button, frame ? "Move the Game Camera to the selected object." : "Return the Game Camera to where Spyro starts.");
    }

    private static void RunShellViewAction(EditorViewport view)
    {
        if (view.ViewMode == ViewportViewMode.Map) { view.ResetView(); return; }
        if (view.SelectedMoby is { IsRemoved: false } selected) { view.SelectMoby(selected, focus: true); return; }
        view.RefreshFlyCameraForLoadedLevel();
    }

    /// <summary>The view's row for another game: Edit Map | Game Camera and the contextual button, kept up to date.</summary>
    private static Control ShellViewControls(EditorViewport view, string prefix, out ToggleButton map, out ToggleButton fly, out Button action)
    {
        var mapButton = map = new ToggleButton { Name = prefix + "ViewMap", Content = "Edit Map", MinWidth = 92 };
        var flyButton = fly = new ToggleButton { Name = prefix + "ViewFly", Content = "Game Camera", MinWidth = 108 };
        var actionButton = action = NewButton("Fit All", () => RunShellViewAction(view));
        actionButton.Name = prefix + "FitAll";
        StyleModernToolbarButton(actionButton, 118);
        void Show(ViewportViewMode mode)
        {
            StyleModernViewSegment(mapButton, mode == ViewportViewMode.Map);
            StyleModernViewSegment(flyButton, mode == ViewportViewMode.Fly3D);
            RefreshShellViewAction(actionButton, view);
        }
        mapButton.Click += (_, _) => { view.SetViewMode(ViewportViewMode.Map); Show(ViewportViewMode.Map); };
        flyButton.Click += (_, _) => { view.SetViewMode(ViewportViewMode.Fly3D); Show(ViewportViewMode.Fly3D); };
        view.SelectionChanged += (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(() => RefreshShellViewAction(actionButton, view));
        Show(view.ViewMode);
        var row = ShellViewCommands();
        row.Children.Add(ShellViewModeSegment(mapButton, flyButton));
        row.Children.Add(actionButton);
        return row;
    }
}
