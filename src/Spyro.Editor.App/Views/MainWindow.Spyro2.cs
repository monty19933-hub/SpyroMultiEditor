using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Scene;

namespace Spyro.Editor.App.Views;

/// <summary>Which game the window is showing: Spyro the Dragon (everything the editor has) or Spyro 2: Ripto's Rage!
/// (its own panel, laid out the same way).</summary>
public enum EditorGame { Spyro1, Spyro2 }

/// <summary>A Spyro 2 level as the panel lists it: its place in the game's order, name, homeworld and kind.</summary>
public sealed record Spyro2LevelRow(int Index, string Name, string Homeworld, string Kind)
{
    public override string ToString() => Name;
}

/// <summary>A Spyro 2 object as the panel shows it: its number in the level's list, class, name, kind (gem, orb, enemy
/// …), place (editor units) and heading (0-255); the gems it gives (gems, vases, baskets), whether it was removed, and
/// for an added copy its number among the copies and the object it copies.</summary>
public sealed record Spyro2ObjectRow(int Index, int Class, string Name, string Kind, Vector3f Position, int Heading,
    int Gems = 0, bool Removed = false, int? AddedId = null, int Source = -1, int? ImportId = null, int SourceLevel = -1, int? Spyro1Id = null);

/// <summary>A Spyro 2 level ready to show: its terrain as a scene (each surface's material carries its picture file),
/// its objects, its sky colour and a line about it.</summary>
public sealed record Spyro2LevelShown(SceneDocument Scene, IReadOnlyList<Spyro2ObjectRow> Objects, ColorRgba? Sky, string Summary,
    Vector3f Start = default, int StartHeading = 0, IReadOnlyDictionary<int, string>? Textures = null);

/// <summary>Where the Spyro 2 panel gets the game from (the user's Spyro 2 disc).</summary>
public interface ISpyro2Source
{
    IReadOnlyList<Spyro2LevelRow> Levels { get; }
    Task<Spyro2LevelShown> LoadAsync(Spyro2LevelRow level, string pictureFolder, CancellationToken token);
    /// <summary>Whether objects of a class give gems whose value can be chosen (gems, vases, baskets).</summary>
    bool IsGemHolder(int cls);
    /// <summary>What stops Create BIN, in words for the user (none: it can build).</summary>
    IReadOnlyList<string> Check(Spyro.Editor.Core.Spyro2.Spyro2Edits edits);
    /// <summary>The user's disc (null for a made-up game in tests): the Look and Game tabs read names, songs, skies and
    /// Spyro's colours from it.</summary>
    Spyro.Editor.Core.Spyro2.Spyro2Disc? Disc { get; }
    /// <summary>Builds the game with the changes; returns the CUE file's path.</summary>
    Task<string> BuildAsync(Spyro.Editor.Core.Spyro2.Spyro2Edits edits, string outputBin, CancellationToken token);
}

public partial class MainWindow
{
    /// <summary>Tests: the Spyro 2 game to show without a disc.</summary>
    internal static Func<ISpyro2Source?>? Spyro2SourceForTesting;
    /// <summary>The Spyro 2 game when the user's disc is open (null: none chosen yet). Set by the reader's adapter.</summary>
    private Func<ISpyro2Source?>? _openSpyro2Source;

    private EditorGame _editorGame = EditorGame.Spyro1;
    private Control? _spyro1Root, _spyro2Root;
    private Grid? _gameHost;
    private Button? _gameTabSpyro1, _gameTabSpyro2;
    private readonly EditorViewport _spyro2Viewport = new() { Name = "Spyro2Viewport" };
    private StackPanel? _spyro2NavigatorRows, _spyro2SelectedLines, _spyro2ObjectsPanel, _spyro2GroundPanel, _spyro2LookPanel, _spyro2LinksPanel, _spyro2GamePanel;
    private TextBox? _spyro2NavigatorFilter, _spyro2SearchBox;
    private readonly TextBlock _spyro2Status = new() { Name = "Spyro2Status" };
    private readonly TextBlock _spyro2LevelTitle = new() { Name = "Spyro2LevelTitle" };
    private ISpyro2Source? _spyro2Source;
    private Spyro2LevelRow? _spyro2Level;
    private Spyro2LevelShown? _spyro2Shown;
    private List<Moby> _spyro2Markers = [];
    private CancellationTokenSource? _spyro2Loading;

    internal EditorGame EditorGameForTesting => _editorGame;
    internal Spyro2LevelRow? Spyro2LevelForTesting => _spyro2Level;
    internal Spyro2LevelShown? Spyro2ShownForTesting => _spyro2Shown;

    /// <summary>The window: the two games' tabs over whichever game is shown. Both games' panels stay in the window (the
    /// hidden one keeps its state); only one is visible.</summary>
    private Control BuildGameTabsRoot(Control spyro1)
    {
        _spyro1Root = spyro1;
        _gameTabSpyro1 = GameTab("Spyro the Dragon", "GameTabSpyro1", EditorGame.Spyro1);
        _gameTabSpyro2 = GameTab("Spyro 2: Ripto's Rage!", "GameTabSpyro2", EditorGame.Spyro2);
        ToolTip.SetTip(_gameTabSpyro2, "Spyro 2's levels, from your Spyro 2 disc, laid out the same way. You can look round every level and its objects; editing comes next.");
        var strip = new Border
        {
            Name = "GameTabs",
            Background = new SolidColorBrush(Color.FromRgb(225, 231, 236)),
            BorderBrush = new SolidColorBrush(ModernLine), BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(10, 5, 10, 0),
            Child = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Children = { _gameTabSpyro1, _gameTabSpyro2 } }
        };
        _gameHost = new Grid();
        _gameHost.Children.Add(spyro1);
        var root = new Grid { RowDefinitions = { new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star) } };
        root.Children.Add(strip);
        Grid.SetRow(_gameHost, 1);
        root.Children.Add(_gameHost);
        StyleGameTabs();
        // Spyro 2's changes are never lost with the window.
        Closing += (_, _) => SaveSpyro2Edits();
        // ⌘K / Ctrl+K: the shown game's search.
        AddHandler(KeyDownEvent, (_, e) =>
        {
            if (_editorGame == EditorGame.Spyro2 && e.Key == Key.K && (e.KeyModifiers == KeyModifiers.Meta || e.KeyModifiers == KeyModifiers.Control))
            {
                _spyro2SearchBox?.Focus();
                _spyro2SearchBox?.SelectAll();
                e.Handled = true;
            }
        }, RoutingStrategies.Tunnel, handledEventsToo: false);
        return root;
    }

    private Button GameTab(string text, string name, EditorGame game)
    {
        var tab = new Button { Name = name, Content = text, Padding = new Thickness(16, 7), MinHeight = 32, FontWeight = FontWeight.SemiBold, CornerRadius = new CornerRadius(6, 6, 0, 0) };
        tab.Click += (_, _) => SelectEditorGame(game);
        return tab;
    }

    private void StyleGameTabs()
    {
        foreach (var (tab, game) in new[] { (_gameTabSpyro1, EditorGame.Spyro1), (_gameTabSpyro2, EditorGame.Spyro2) })
        {
            if (tab == null) continue;
            bool on = _editorGame == game;
            tab.Background = on ? Brushes.White : Brushes.Transparent;
            tab.Foreground = new SolidColorBrush(on ? ModernInk : ModernMutedInk);
            tab.BorderBrush = new SolidColorBrush(on ? ModernLine : Colors.Transparent);
            tab.BorderThickness = new Thickness(1, 1, 1, 0);
        }
    }

    /// <summary>Shows a game. Spyro 2's panel is built the first time it is shown.</summary>
    internal void SelectEditorGame(EditorGame game)
    {
        if (_gameHost == null || _spyro1Root == null) return;
        if (game == EditorGame.Spyro2 && _spyro2Root == null)
        {
            _spyro2Root = BuildSpyro2Layout();
            _gameHost.Children.Add(_spyro2Root);
        }
        SaveSpyro2Edits();
        _editorGame = game;
        _spyro1Root.IsVisible = game == EditorGame.Spyro1;
        if (_spyro2Root != null) _spyro2Root.IsVisible = game == EditorGame.Spyro2;
        StyleGameTabs();
        if (game == EditorGame.Spyro2) OpenSpyro2Source();
    }

    // ---------------------------------------------------------------------------------------------------------------
    // The Spyro 2 panel: top bar, Your game | the view | Selected and the five tabs, the status line.

    private Control BuildSpyro2Layout()
    {
        ConnectSpyro2Disc();
        var root = new Grid
        {
            Name = "Spyro2Layout",
            RowDefinitions = { new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star), new RowDefinition(new GridLength(38)) },
            Background = new SolidColorBrush(Color.FromRgb(238, 242, 245))
        };
        root.Children.Add(BuildSpyro2Toolbar());

        var body = new Grid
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
        Grid.SetRow(body, 1);
        body.Children.Add(BuildSpyro2Navigator());
        body.Children.Add(Splitter(1));
        Grid.SetColumn(_spyro2Viewport, 2);
        _spyro2Viewport.PlainLabels = true;
        _spyro2Viewport.ObjectHint = "Click an object to select it  ·  drag to move  ·  Delete removes  ·  ⌘C ⌘V copies";
        _spyro2Viewport.EmptyHeading = "Spyro 2: Ripto's Rage!";
        _spyro2Viewport.EmptyMessage = "Choose a level in Your game on the left.";
        _spyro2Viewport.SelectionChanged += (_, e) => Avalonia.Threading.Dispatcher.UIThread.Post(() => { if (e.Terrain != null) ShowSpyro2Tile(e.Terrain); else ShowSpyro2Selection(e.Moby); });
        // Objects: drag, turn, Delete, copy and paste. The ground is not changed in Spyro 2 yet.
        _spyro2Viewport.MobyMoveRequested += (_, e) => MoveSpyro2Object(e.Moby, e.Dx, e.Dy, e.Dz);
        _spyro2Viewport.MobyRotateRequested += (_, e) => TurnSpyro2Object(e.Moby, e.YawByte);
        _spyro2Viewport.ObjectRemoveRequested += (_, _) => { if (Spyro2Row(_spyro2Viewport.SelectedMoby) is { } row) RemoveSpyro2Object(row); };
        _spyro2Viewport.ObjectCopyRequested += (_, _) =>
        {
            if (Spyro2Row(_spyro2Viewport.SelectedMoby) is { } row && row.Index != Spyro2StartMarker) { _spyro2Clipboard = row; _spyro2Status.Text = $"Copied {row.Name}: ⌘V puts a copy beside it."; }
        };
        _spyro2Viewport.ObjectPasteRequested += (_, _) =>
        {
            if (_spyro2Clipboard is { } row && _spyro2Rows.Contains(row)) CopySpyro2Object(row);
            else if (_spyro2Clipboard != null) _spyro2Status.Text = "Copy an object of this level first (⌘C).";
        };
        // The ground (on the Ground tab): tiles, corners, brushes, painting.
        _spyro2Viewport.TerrainMoveRequested += (_, e) => MoveSpyro2Tile(e.Terrain, e.Dx, e.Dy, e.Dz);
        _spyro2Viewport.TerrainPointMoveRequested += (_, e) => MoveSpyro2Corner(e.Terrain, e.PointIndex, e.Dx, e.Dy, e.Dz);
        _spyro2Viewport.TerrainBrushRequested += (_, e) => BrushSpyro2Ground(e.BrushCenter.X, e.BrushCenter.Y, e.Action, e.StrengthScale);
        _spyro2Viewport.TerrainTexturePaintRequested += (_, e) => PaintSpyro2Tile(e.Terrain);
        _spyro2Viewport.TerrainTexturePaintCanceled += (_, _) => { _spyro2PaintTexture = null; _spyro2Viewport.TerrainTexturePaintMode = false; RefreshSpyro2Panels(); };
        _spyro2Viewport.TerrainEditRequested += (_, e) => ShowSpyro2Tile(e.Terrain);
        body.Children.Add(_spyro2Viewport);
        body.Children.Add(Splitter(3));
        var sidebar = BuildSpyro2Sidebar();
        Grid.SetColumn(sidebar, 4);
        body.Children.Add(sidebar);
        root.Children.Add(body);

        _spyro2Status.FontSize = 12;
        _spyro2Status.VerticalAlignment = VerticalAlignment.Center;
        _spyro2Status.TextTrimming = TextTrimming.CharacterEllipsis;
        _spyro2Status.Foreground = new SolidColorBrush(Color.FromRgb(59, 68, 78));
        var status = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(247, 249, 251)),
            BorderBrush = new SolidColorBrush(ModernLine), BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(12, 6),
            Child = new StackPanel
            {
                Orientation = Orientation.Horizontal, Spacing = 8,
                Children =
                {
                    new Border { Width = 8, Height = 8, CornerRadius = new CornerRadius(4), Background = new SolidColorBrush(ModernTeal), VerticalAlignment = VerticalAlignment.Center },
                    _spyro2Status,
                    (_spyro2ShowGameButton = NewButton("Show Game File", ShowSpyro2Game))
                }
            }
        };
        Grid.SetRow(status, 2);
        root.Children.Add(status);
        return root;

        static GridSplitter Splitter(int column) => new()
        {
            Width = 5, Background = new SolidColorBrush(Color.FromRgb(221, 226, 232)),
            ResizeDirection = GridResizeDirection.Columns, ResizeBehavior = GridResizeBehavior.PreviousAndNext,
            HorizontalAlignment = HorizontalAlignment.Stretch, [Grid.ColumnProperty] = column
        };
    }

    private Control BuildSpyro2Toolbar()
    {
        var shell = new Border
        {
            Background = Brushes.White, BorderBrush = new SolidColorBrush(ModernLine), BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(14, 8)
        };
        var layout = new Grid { RowDefinitions = { new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Auto) }, RowSpacing = 6 };
        var top = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(new GridLength(215)), new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) },
            ColumnSpacing = 14
        };
        top.Children.Add(BuildSpyro2BrandTitle());

        _spyro2SearchBox = new TextBox
        {
            Name = "Spyro2SearchBox", PlaceholderText = "Find a Spyro 2 level or object  (⌘K)", Width = 340, MinHeight = 34,
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center
        };
        ToolTip.SetTip(_spyro2SearchBox, "Type part of a level's name and press Enter to open it, or part of an object's name to find it in the open level.");
        _spyro2SearchBox.KeyDown += (_, e) => { if (e.Key == Key.Enter) { RunSpyro2Search(_spyro2SearchBox.Text ?? ""); e.Handled = true; } };
        Grid.SetColumn(_spyro2SearchBox, 1);
        top.Children.Add(_spyro2SearchBox);

        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right };
        var create = BuildSpyro2CreateMenu();
        var save = NewButton("Save", () => { if (SaveSpyro2Edits()) _spyro2Status.Text = "Your Spyro 2 changes are saved."; }); save.Name = "Spyro2SaveButton";
        StyleModernToolbarButton(save, 64);
        _spyro2SaveButton = save;
        var bin = NewAsyncButton("Create BIN", CreateSpyro2BinAsync); bin.Name = "Spyro2CreateBinButton";
        StyleModernPrimaryButton(bin, ModernBlue, 110);
        ToolTip.SetTip(bin, "Make a playable Spyro 2 game (BIN/CUE) from your disc with your changes. Your disc is not changed.");
        _spyro2CreateBinButton = bin;
        var menu = BuildActionMenu("☰", "Spyro2Menu",
            new ToolbarAction("Open Spyro 2 Disc…", ChooseSpyro2DiscAsync),
            new ToolbarAction("Help", ShowHelpAsync));
        menu.Content = "☰"; menu.MinWidth = 44; menu.MinHeight = 34; menu.Margin = new Thickness(0);
        ToolTip.SetTip(menu, "Choose your Spyro 2 disc, help.");
        actions.Children.Add(create); actions.Children.Add(save); actions.Children.Add(bin); actions.Children.Add(menu);
        Grid.SetColumn(actions, 2);
        top.Children.Add(actions);
        layout.Children.Add(top);

        // The view's own controls, as on Spyro the Dragon's bar: the map or the flying camera, and Fit All.
        var map = new ToggleButton { Name = "Spyro2ViewMap", Content = "Edit Map", IsChecked = true, MinHeight = 32 };
        var fly = new ToggleButton { Name = "Spyro2ViewFly", Content = "Game Camera", MinHeight = 32 };
        void View(ViewportViewMode mode)
        {
            _spyro2Viewport.SetViewMode(mode);
            map.IsChecked = mode == ViewportViewMode.Map; fly.IsChecked = mode == ViewportViewMode.Fly3D;
            StyleModernViewSegment(map, map.IsChecked == true); StyleModernViewSegment(fly, fly.IsChecked == true);
        }
        map.Click += (_, _) => View(ViewportViewMode.Map);
        fly.Click += (_, _) => View(ViewportViewMode.Fly3D);
        StyleModernViewSegment(map, true); StyleModernViewSegment(fly, false);
        var fit = NewButton("Fit All", () => _spyro2Viewport.ResetView()); fit.Name = "Spyro2FitAll";
        StyleModernToolbarButton(fit, 90);
        _spyro2LevelTitle.FontSize = 13; _spyro2LevelTitle.FontWeight = FontWeight.SemiBold; _spyro2LevelTitle.VerticalAlignment = VerticalAlignment.Center;
        _spyro2LevelTitle.Foreground = new SolidColorBrush(ModernInk);
        var bottom = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center,
            Children = { new StackPanel { Orientation = Orientation.Horizontal, Children = { map, fly } }, fit, _spyro2LevelTitle }
        };
        Grid.SetRow(bottom, 1);
        layout.Children.Add(bottom);
        shell.Child = layout;
        return shell;
    }

    private static Control BuildSpyro2BrandTitle()
    {
        var brand = new Grid { Height = 52, ColumnDefinitions = { new ColumnDefinition(new GridLength(48)), new ColumnDefinition(GridLength.Star) }, ColumnSpacing = 10 };
        try { brand.Children.Add(new Image { Source = LoadAssetBitmap("Assets/Brand/app-icon.png"), Width = 48, Height = 48, Stretch = Stretch.Uniform }); }
        catch { brand.Children.Add(new Border { Width = 44, Height = 44, CornerRadius = new CornerRadius(6), Background = new SolidColorBrush(ModernTeal) }); }
        var words = new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Center };
        words.Children.Add(new TextBlock { Text = "Spyro 2", FontSize = 18, FontWeight = FontWeight.Bold, Foreground = new SolidColorBrush(Color.FromRgb(126, 72, 196)), TextWrapping = TextWrapping.NoWrap });
        words.Children.Add(new TextBlock { Text = "RIPTO'S RAGE! · LEVEL EDITOR", FontSize = 10, FontWeight = FontWeight.Bold, Foreground = new SolidColorBrush(ModernMutedInk) });
        Grid.SetColumn(words, 1);
        brand.Children.Add(words);
        return brand;
    }

    private Control BuildSpyro2Navigator()
    {
        _spyro2NavigatorRows = new StackPanel { Name = "Spyro2NavigatorRows", Spacing = 1 };
        _spyro2NavigatorFilter = new TextBox { Name = "Spyro2NavigatorFilter", PlaceholderText = "Find a level", MinHeight = 30, FontSize = 12 };
        _spyro2NavigatorFilter.TextChanged += (_, _) => RefreshSpyro2Navigator();
        var layout = new Grid { RowDefinitions = { new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star) }, RowSpacing = 8 };
        layout.Children.Add(new TextBlock { Text = "Your game", FontSize = 13, FontWeight = FontWeight.SemiBold, Foreground = new SolidColorBrush(ModernInk) });
        Grid.SetRow(_spyro2NavigatorFilter, 1);
        layout.Children.Add(_spyro2NavigatorFilter);
        var scroll = new ScrollViewer { Content = _spyro2NavigatorRows, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        Grid.SetRow(scroll, 2);
        layout.Children.Add(scroll);
        return new Border
        {
            Name = "Spyro2Navigator", Background = new SolidColorBrush(ModernPanel), BorderBrush = new SolidColorBrush(ModernLine),
            BorderThickness = new Thickness(0, 0, 1, 0), Padding = new Thickness(10, 12, 8, 10), Child = layout
        };
    }

    /// <summary>Spyro 2's three homeworlds, each with its levels, in the game's order.</summary>
    private void RefreshSpyro2Navigator()
    {
        if (_spyro2NavigatorRows == null) return;
        _spyro2NavigatorRows.Children.Clear();
        if (_spyro2Source == null)
        {
            _spyro2NavigatorRows.Children.Add(TerrainNote().With("Open your Spyro 2 disc (☰ › Open Spyro 2 Disc…) to see its homeworlds and levels here."));
            var open = NewAsyncButton("Open Spyro 2 Disc…", ChooseSpyro2DiscAsync);
            open.Name = "Spyro2OpenDiscButton";
            _spyro2NavigatorRows.Children.Add(open);
            return;
        }
        string filter = _spyro2NavigatorFilter?.Text?.Trim() ?? "";
        foreach (var world in _spyro2Source.Levels.GroupBy(l => l.Homeworld))
        {
            var members = world.Where(l => filter.Length == 0 || l.Name.Contains(filter, StringComparison.OrdinalIgnoreCase)).ToList();
            if (members.Count == 0) continue;
            _spyro2NavigatorRows.Children.Add(new TextBlock
            {
                Text = world.Key, FontSize = 11, FontWeight = FontWeight.Bold, Margin = new Thickness(2, 8, 0, 2),
                Foreground = new SolidColorBrush(ModernMutedInk)
            });
            foreach (var level in members)
            {
                bool open = _spyro2Level?.Index == level.Index;
                var row = new Button
                {
                    Name = "Spyro2NavigatorLevel_" + level.Index,
                    HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left,
                    Padding = new Thickness(8, 4), MinHeight = 26, FontSize = 12,
                    Background = open ? new SolidColorBrush(Color.FromRgb(222, 234, 246)) : Brushes.Transparent,
                    Content = new StackPanel
                    {
                        Orientation = Orientation.Horizontal, Spacing = 6,
                        Children =
                        {
                            new TextBlock { Text = _spyro2Source.Disc != null ? Spyro2NameOf(level) : level.Name, FontWeight = open ? FontWeight.SemiBold : FontWeight.Normal },
                            new TextBlock { Text = _spyro2Source.Disc != null && Spyro2NameOf(level) != level.Name ? $"({level.Name})" : "", Foreground = new SolidColorBrush(ModernMutedInk), FontSize = 11 },
                            new TextBlock { Text = level.Kind is "Homeworld" or "Level" ? "" : level.Kind.ToLowerInvariant(), Foreground = new SolidColorBrush(ModernMutedInk), FontSize = 11 }
                        }
                    }
                };
                row.Click += async (_, _) => await OpenSpyro2LevelAsync(level);
                _spyro2NavigatorRows.Children.Add(row);
            }
        }
    }

    private Control BuildSpyro2Sidebar()
    {
        var layout = new Grid { RowDefinitions = { new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star) } };
        // Selected: what was clicked in the view, whatever tab is open.
        _spyro2SelectedLines = new StackPanel { Name = "Spyro2SelectedLines", Spacing = 3 };
        var selected = new Border
        {
            Name = "Spyro2SelectedBox", Margin = new Thickness(12, 12, 12, 4), Padding = new Thickness(12, 10),
            Background = new SolidColorBrush(ModernPanel), BorderBrush = new SolidColorBrush(ModernLine), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8),
            Child = new StackPanel { Spacing = 6, Children = { ModernSectionHeading("Selected"), _spyro2SelectedLines } }
        };
        layout.Children.Add(selected);
        ShowSpyro2Selection(null);

        _spyro2GroundPanel = new StackPanel { Name = "Spyro2GroundPanel", Spacing = 8 };
        _spyro2ObjectsPanel = new StackPanel { Name = "Spyro2ObjectsPanel", Spacing = 8 };
        _spyro2LookPanel = new StackPanel { Name = "Spyro2LookPanel", Spacing = 8 };
        _spyro2LinksPanel = new StackPanel { Name = "Spyro2LinksPanel", Spacing = 8 };
        _spyro2GamePanel = new StackPanel { Name = "Spyro2GamePanel", Spacing = 8 };
        var tabs = _spyro2Tabs = new TabControl
        {
            Name = "Spyro2WorkspaceTabs",
            ItemsSource = new[]
            {
                Tab("Ground", _spyro2GroundPanel), Tab("Objects", _spyro2ObjectsPanel), Tab("Look", _spyro2LookPanel),
                Tab("Links", _spyro2LinksPanel), Tab("Game", _spyro2GamePanel),
            },
            SelectedIndex = 1
        };
        // The Ground tab turns the view to the ground (tiles, brushes, painting); the others to objects.
        tabs.SelectionChanged += (_, _) =>
        {
            bool ground = tabs.SelectedIndex == 0;
            _spyro2Viewport.TerrainFocusMode = ground;
            if (!ground) { _spyro2Viewport.TerrainBrushAction = TerrainBrushAction.Off; _spyro2Viewport.TerrainTexturePaintMode = false; _spyro2PaintTexture = null; }
        };
        Grid.SetRow(tabs, 1);
        layout.Children.Add(tabs);
        RefreshSpyro2Panels();
        return new Border { Background = Brushes.White, BorderBrush = new SolidColorBrush(ModernLine), BorderThickness = new Thickness(1, 0, 0, 0), Child = layout };

        static TabItem Tab(string name, Control content)
        {
            var tab = NewModernWorkspaceTab(name, content);
            tab.Name = "Spyro2Tab" + name;
            return tab;
        }
    }

    private static TextBlock Spyro2Line(string text, bool muted = false) => new()
    {
        Text = text, TextWrapping = TextWrapping.Wrap, FontSize = 12,
        Foreground = new SolidColorBrush(muted ? ModernMutedInk : ModernInk)
    };


    /// <summary>The five tabs' contents for the open level.</summary>
    private void RefreshSpyro2Panels()
    {
        if (_spyro2GroundPanel == null || _spyro2ObjectsPanel == null || _spyro2LookPanel == null || _spyro2LinksPanel == null || _spyro2GamePanel == null) return;
        foreach (var p in new[] { _spyro2GroundPanel, _spyro2ObjectsPanel, _spyro2LookPanel, _spyro2LinksPanel, _spyro2GamePanel }) p.Children.Clear();
        var shown = _spyro2Shown;

        // Ground.
        _spyro2GroundPanel.Children.Add(ModernSectionHeading("This level's ground"));
        _spyro2GroundPanel.Children.Add(shown == null ? Spyro2Line("Open a level to see its ground.", true)
            : Spyro2Line($"{shown.Scene.Surfaces.Count:N0} faces in {shown.Scene.Surfaces.Where(s => s.Material != null).Select(s => s.Material).Distinct().Count():N0} textures."));
        AddSpyro2GroundControls(_spyro2GroundPanel);

        // Objects: how many of each kind, then every object (click one to find it in the view).
        _spyro2ObjectsPanel.Children.Add(ModernSectionHeading("Objects in this level"));
        if (shown == null) _spyro2ObjectsPanel.Children.Add(Spyro2Line("Open a level to see its objects.", true));
        else
        {
            var present = _spyro2Rows.Where(r => !r.Removed && r.Index != Spyro2StartMarker).ToList();
            var kinds = present.GroupBy(o => o.Kind).OrderByDescending(g => g.Count()).Select(g => $"{g.Count()} {g.Key}").ToList();
            int removed = _spyro2Rows.Count(r => r.Removed), copies = _spyro2Rows.Count(r => r.AddedId != null), brought = _spyro2Rows.Count(r => r.ImportId != null || r.Spyro1Id != null);
            _spyro2ObjectsPanel.Children.Add(Spyro2Line($"{present.Count:N0} objects: " + string.Join(", ", kinds) + "." +
                (removed + copies + brought > 0 ? $" Your changes: {copies} copied, {brought} from other levels, {removed} removed." : "")));
            var addObject = NewAsyncButton("Add Object…", ShowSpyro2AddObjectAsync);
            addObject.Name = "Spyro2AddObject"; addObject.IsEnabled = _spyro2Source?.Disc != null;
            ToolTip.SetTip(addObject, "Bring an object from any Spyro 2 level into this one: a vase, an animal, an enemy, a character… Its model, pictures, sounds and behaviour come with it.");
            StyleModernPrimaryButton(addObject, ModernBlue, 140);
            _spyro2ObjectsPanel.Children.Add(addObject);
            var scatter = NewAsyncButton("Random Objects…", Spyro2RandomObjectsAsync);
            scatter.Name = "Spyro2RandomObjects"; scatter.IsEnabled = _spyro2Source?.Disc != null;
            ToolTip.SetTip(scatter, "Place this level's own gems, vases, animals and enemies afresh, the way Spyro 2's levels place them (its gems still add up to 400).");
            StyleModernSecondaryButton(scatter);
            _spyro2ObjectsPanel.Children.Add(scatter);
            _spyro2GemLine = new TextBlock { Name = "Spyro2GemLine", TextWrapping = TextWrapping.Wrap, FontSize = 12, FontWeight = FontWeight.SemiBold };
            _spyro2ObjectsPanel.Children.Add(_spyro2GemLine);
            RefreshSpyro2GemLine();
            // By kind (gems first, then orbs, containers, animals, enemies, characters, ways out, the rest), then by name.
            string[] order = ["start", "gem", "orb", "talisman", "container", "fodder", "enemy", "character", "portal", "other"];
            int Rank(string kind) => Array.IndexOf(order, kind) is int i and >= 0 ? i : order.Length;
            var sorted = _spyro2Rows.Select((o, i) => (Row: o, Marker: _spyro2Markers[i]))
                .OrderBy(p => p.Row.Removed).ThenBy(p => Rank(p.Row.Kind)).ThenBy(p => p.Row.Name, StringComparer.OrdinalIgnoreCase).ThenBy(p => p.Row.Index).ToList();
            var list = new ListBox
            {
                Name = "Spyro2ObjectList", MaxHeight = 420,
                ItemsSource = sorted.Select(p => p.Row.Removed ? $"{p.Row.Name}  (removed)" : $"{p.Row.Name}  ({p.Row.Kind})").ToList()
            };
            list.SelectionChanged += (_, _) =>
            {
                if (list.SelectedIndex < 0 || list.SelectedIndex >= sorted.Count) return;
                var marker = sorted[list.SelectedIndex].Marker;
                if (!marker.IsRemoved) _spyro2Viewport.FocusMobys([marker]);
                ShowSpyro2Selection(marker);
            };
            _spyro2ObjectsPanel.Children.Add(list);
        }
        _spyro2ObjectsPanel.Children.Add(Spyro2Line("Click an object to change it in the Selected box. Changes are kept in your project as you make them; Create BIN makes a Spyro 2 game with them.", true));

        // Look.
        _spyro2LookPanel.Children.Add(ModernSectionHeading("This level"));
        if (_spyro2Level is { } level)
        {
            _spyro2LookPanel.Children.Add(Spyro2Line($"{level.Name} ({level.Kind.ToLowerInvariant()} of {level.Homeworld})."));
            if (shown != null) _spyro2LookPanel.Children.Add(Spyro2Line(shown.Summary, true));
        }
        else _spyro2LookPanel.Children.Add(Spyro2Line("Open a level to see how it looks.", true));
        AddSpyro2LookControls(_spyro2LookPanel);

        // Links: the level's portals and the ways out.
        _spyro2LinksPanel.Children.Add(ModernSectionHeading("Ways in and out"));
        var ways = shown?.Objects.Where(o => o.Kind is "portal" or "vortex").ToList() ?? [];
        _spyro2LinksPanel.Children.Add(shown == null ? Spyro2Line("Open a level to see its portals.", true)
            : ways.Count == 0 ? Spyro2Line("No portals or vortexes known in this level yet.", true)
            : Spyro2Line(string.Join("\n", ways.Select(w => "• " + w.Name))));

        // Game: the game as a whole.
        _spyro2GamePanel.Children.Add(ModernSectionHeading("Spyro 2"));
        _spyro2GamePanel.Children.Add(_spyro2Source == null ? Spyro2Line("Open your Spyro 2 disc to see the game.", true)
            : Spyro2Line($"{_spyro2Source.Levels.Count} levels in {_spyro2Source.Levels.Select(l => l.Homeworld).Distinct().Count()} homeworlds."));
        AddSpyro2GameControls(_spyro2GamePanel);
        _spyro2GamePanel.Children.Add(Spyro2Line("Spyro the Dragon's tab is untouched: switch back with the tab at the top.", true));
    }

    /// <summary>The Selected box: the clicked object's name, kind, class, place and heading.</summary>
    private void ShowSpyro2Selection(Moby? marker)
    {
        if (_spyro2SelectedLines == null) return;
        _spyro2SelectedLines.Children.Clear();
        var row = Spyro2Row(marker);
        if (row == null)
        {
            _spyro2SelectedLines.Children.Add(Spyro2Line("Click an object in the view (or in the Objects tab) to see what it is.", true));
            return;
        }
        _spyro2SelectedLines.Children.Add(new TextBlock { Name = "Spyro2SelectedName", Text = row.Name, FontSize = 14, FontWeight = FontWeight.SemiBold, Foreground = new SolidColorBrush(ModernInk) });
        string what = row.Index == Spyro2StartMarker ? "Where Spyro begins"
            : row.AddedId is int copy ? $"{char.ToUpperInvariant(row.Kind[0])}{row.Kind[1..]} · class 0x{row.Class:X3} · copy {copy} of object {row.Source}"
            : row.Spyro1Id != null ? $"{char.ToUpperInvariant(row.Kind[0])}{row.Kind[1..]} · Spyro the Dragon's class 0x{row.Class:X3}, on a Spyro 2 kind's behaviour"
            : row.ImportId != null ? $"{char.ToUpperInvariant(row.Kind[0])}{row.Kind[1..]} · class 0x{row.Class:X3} · object {row.Source} of {Spyro.Editor.Core.Spyro2.Spyro2Levels.All[row.SourceLevel].Name}"
            : $"{char.ToUpperInvariant(row.Kind[0])}{row.Kind[1..]} · class 0x{row.Class:X3} · object {row.Index}";
        _spyro2SelectedLines.Children.Add(Spyro2Line(what + (row.Gems > 0 ? $" · gives {row.Gems}" : "")));
        _spyro2SelectedLines.Children.Add(Spyro2Line($"At {row.Position.X:0}, {row.Position.Y:0}, {row.Position.Z:0}; faces {Moby.YawByteToDegrees(row.Heading):0.#}°."));
        AddSpyro2SelectionActions(row, marker);
    }

    // ---------------------------------------------------------------------------------------------------------------
    // The game and its levels.

    private void OpenSpyro2Source()
    {
        if (_spyro2Source == null)
        {
            try { _spyro2Source = Spyro2SourceForTesting?.Invoke() ?? _openSpyro2Source?.Invoke(); }
            catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException) { _spyro2Status.Text = "Your Spyro 2 disc could not be read: " + e.Message; }
        }
        if (_spyro2Source != null && _spyro2Level == null)
        {
            LoadSpyro2Edits();
            int changed = _spyro2Edits.Levels.Count(l => !l.IsEmpty);
            _spyro2Status.Text = $"Spyro 2: {_spyro2Source.Levels.Count} levels{(changed > 0 ? $", {changed} with your changes" : "")}. Choose one in Your game.";
        }
        else if (_spyro2Source == null)
            _spyro2Status.Text = "Choose your Spyro 2: Ripto's Rage! (USA) disc to look round its levels.";
        RefreshSpyro2Navigator();
        RefreshSpyro2Panels();
        RefreshSpyro2Actions();
    }

    private async Task ChooseSpyro2DiscAsync()
    {
        if (Spyro2DiscPickerForTesting != null) { await Spyro2DiscPickerForTesting(); CloseSpyro2Game(); OpenSpyro2Source(); return; }
        var files = await StorageProvider.OpenFilePickerAsync(new Avalonia.Platform.Storage.FilePickerOpenOptions
        { Title = "Select your Spyro 2: Ripto's Rage! (USA) disc image (.bin or .cue)", AllowMultiple = false });
        if (files.FirstOrDefault()?.Path.LocalPath is not { } picked) return;
        try { await ConfigureSpyro2DiscAsync(picked); }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException) { _spyro2Status.Text = e.Message; return; }
        CloseSpyro2Game();
        OpenSpyro2Source();
    }

    /// <summary>Another disc: nothing of the last one stays in the view, the tabs or Your game.</summary>
    private void CloseSpyro2Game()
    {
        _spyro2Loading?.Cancel();
        _spyro2Source = null; _spyro2Level = null; _spyro2Shown = null; _spyro2Markers = [];
        _spyro2ColourKinds.Clear();
        _spyro2Viewport.Geometry = null;
        _spyro2Viewport.Mobys = [];
        _spyro2Viewport.SetAuthoredTerrainTextureFiles(null);
        _spyro2Viewport.SetAuthoredSkyColor(null);
        _spyro2Viewport.SetSkyPanorama(null);
        _spyro2OriginalSpyroColours = null;
        _spyro2LevelTitle.Text = "";
        ShowSpyro2Selection(null);
    }

    /// <summary>Tests: what Open Spyro 2 Disc… does instead of the file picker.</summary>
    internal static Func<Task>? Spyro2DiscPickerForTesting;

    /// <summary>Remembers the chosen Spyro 2 disc (set by the reader's adapter; without it, a plain message).</summary>
    private Func<string, Task>? _configureSpyro2Disc;
    private Task ConfigureSpyro2DiscAsync(string path) =>
        _configureSpyro2Disc?.Invoke(path) ?? throw new InvalidDataException("Reading Spyro 2 discs is not in this build yet.");

    /// <summary>Opens a Spyro 2 level: its ground in the view, its objects as markers, the tabs filled in.</summary>
    internal async Task OpenSpyro2LevelAsync(Spyro2LevelRow level)
    {
        if (_spyro2Source == null) return;
        SaveSpyro2Edits();
        _spyro2Loading?.Cancel();
        var loading = _spyro2Loading = new CancellationTokenSource();
        _spyro2Status.Text = $"Opening {level.Name}…";
        string pictures = Path.Combine(_workspace.RootPath, "_local", "spyro2", "pictures", level.Index.ToString("00"));
        Spyro2LevelShown shown;
        try { shown = await WithSpyro2NewGroundAsync(await _spyro2Source.LoadAsync(level, pictures, loading.Token), level, pictures, loading.Token); }
        catch (OperationCanceledException) { return; }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            if (ReferenceEquals(loading, _spyro2Loading)) _spyro2Status.Text = $"{level.Name} could not be read: {e.Message}";
            return;
        }
        if (!ReferenceEquals(loading, _spyro2Loading)) return;
        ShowSpyro2Level(level, shown);
    }

    private void ShowSpyro2Level(Spyro2LevelRow level, Spyro2LevelShown shown)
    {
        _spyro2Level = level; _spyro2Shown = shown;
        var geometry = shown.Scene.ProjectGeometry();
        _spyro2Base = [.. shown.Objects];
        _spyro2Viewport.Geometry = geometry;
        RebuildSpyro2Rows();
        _spyro2Viewport.SetAuthoredSkyColor(shown.Sky);
        // Each face's picture: the file its surface's material names.
        Dictionary<string, string> faces = [];
        foreach (var face in geometry.Polygons)
            if (face.SectorIndex >= 0 && face.SectorIndex < shown.Scene.Surfaces.Count && shown.Scene.Surfaces[face.SectorIndex].Material?.Image is { Length: > 0 } image)
                faces[face.RuntimeKey] = image;
        _spyro2Viewport.SetAuthoredTerrainTextureFiles(faces);
        _spyro2Viewport.ResetView();
        ShowSpyro2Sky();
        LoadSpyro2Ground();
        _spyro2LevelTitle.Text = _spyro2Source?.Disc != null ? Spyro2NameOf(level) : level.Name;
        var changes = CurrentSpyro2Edits();
        _spyro2Status.Text = $"{level.Name}: {shown.Scene.Surfaces.Count:N0} faces, {shown.Objects.Count:N0} objects" +
            (changes == null ? "." : $", with your changes ({changes.Objects.Count(o => !o.IsEmpty) + changes.Added.Count + (changes.Start != null ? 1 : 0)}).");
        RefreshSpyro2Navigator();
        RefreshSpyro2Panels();
        ShowSpyro2Selection(null);
    }

    /// <summary>How a Spyro 2 object is drawn in the view: a marker coloured by its kind, labelled with its name.</summary>
    private static Moby Spyro2Marker(Spyro2ObjectRow o) => new()
    {
        Index = o.Index, TrueIndex = o.Index, Position = o.Position, OriginalPosition = o.Position, Type = o.Class, OriginalType = o.Class,
        YawByte = o.Heading, OriginalYawByte = o.Heading, Label = o.Name, OriginalLabel = o.Name, CandidateKind = o.Kind,
        Color = Spyro2KindColour(o.Kind), IsRemoved = o.Removed, IsAdded = o.AddedId != null || o.ImportId != null || o.Spyro1Id != null,
    };

    internal static ColorRgba Spyro2KindColour(string kind) => kind switch
    {
        "gem" => new ColorRgba(64, 200, 90, 255),
        "orb" => new ColorRgba(70, 190, 230, 255),
        "talisman" => new ColorRgba(240, 200, 40, 255),
        "chest" or "vase" or "basket" or "container" => new ColorRgba(176, 118, 60, 255),
        "fodder" => new ColorRgba(150, 210, 120, 255),
        "enemy" => new ColorRgba(220, 64, 64, 255),
        "npc" or "character" => new ColorRgba(160, 110, 230, 255),
        "portal" or "vortex" => new ColorRgba(80, 120, 240, 255),
        "start" => new ColorRgba(255, 140, 0, 255),
        _ => new ColorRgba(150, 156, 166, 255),
    };

    private void RunSpyro2Search(string text)
    {
        text = text.Trim();
        if (text.Length == 0 || _spyro2Source == null) return;
        if (_spyro2Source.Levels.FirstOrDefault(l => l.Name.Contains(text, StringComparison.OrdinalIgnoreCase)) is { } level)
        {
            _ = OpenSpyro2LevelAsync(level);
            return;
        }
        var found = _spyro2Markers.Where(m => m.Label.Contains(text, StringComparison.OrdinalIgnoreCase)).ToList();
        if (found.Count > 0) { _spyro2Viewport.FocusMobys(found); ShowSpyro2Selection(found[0]); _spyro2Status.Text = $"{found.Count} found: {found[0].Label}{(found.Count > 1 ? " and more" : "")}."; }
        else _spyro2Status.Text = $"No Spyro 2 level or object called \"{text}\".";
    }
}
