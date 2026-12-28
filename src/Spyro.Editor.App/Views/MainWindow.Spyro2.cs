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

/// <summary>Which game the window is showing: Spyro the Dragon (everything the editor has), Spyro 2: Ripto's Rage! (its own
/// panel, laid out the same way) or Spyro: Year of the Dragon (its own panel, for looking round: MainWindow.YearOfTheDragon.cs).</summary>
public enum EditorGame { Spyro1, Spyro2, YearOfTheDragon }

/// <summary>A Spyro 2 level as the panel lists it: its place in the game's order, name, homeworld and kind.</summary>
public sealed record Spyro2LevelRow(int Index, string Name, string Homeworld, string Kind)
{
    public override string ToString() => Name;
}

/// <summary>A Spyro 2 object as the panel shows it: its number in the level's list, class, name, kind (gem, orb, enemy
/// …), place (editor units) and heading (0-255); the gems it gives (gems, vases, baskets), whether it was removed, and
/// for an added copy its number among the copies and the object it copies; <paramref name="Part"/> is its animation byte
/// (+0x3C: the part of a static model the game draws), which its picture follows.</summary>
public sealed record Spyro2ObjectRow(int Index, int Class, string Name, string Kind, Vector3f Position, int Heading,
    int Gems = 0, bool Removed = false, int? AddedId = null, int Source = -1, int? ImportId = null, int SourceLevel = -1, int? Spyro1Id = null,
    int Part = 0, Spyro.Editor.Core.Spyro2.Spyro2LevelTask? Task = null, int TaskPart = 0);

/// <summary>A Spyro 2 level ready to show: its terrain as a scene (each surface's material carries its picture file),
/// its objects, its sky colour and a line about it.</summary>
public sealed record Spyro2LevelShown(SceneDocument Scene, IReadOnlyList<Spyro2ObjectRow> Objects, ColorRgba? Sky, string Summary,
    Vector3f Start = default, int StartHeading = 0, IReadOnlyDictionary<int, string>? Textures = null)
{
    internal (int Index, Vector3f Saved, Vector3f Resolved)? TerrainExit { get; init; }
}

/// <summary>Where the Spyro 2 panel gets the game from (the user's Spyro 2 disc).</summary>
public interface ISpyro2Source
{
    IReadOnlyList<Spyro2LevelRow> Levels { get; }
    Task<Spyro2LevelShown> LoadAsync(Spyro2LevelRow level, string pictureFolder, CancellationToken token);
    /// <summary>Whether objects of a class give gems whose value can be chosen (gems, vases, baskets).</summary>
    bool IsGemHolder(int cls);
    /// <summary>What stops Create BIN, in words for the user (none: it can build).</summary>
    IReadOnlyList<string> Check(Spyro.Editor.Core.Spyro2.Spyro2Edits edits);
    /// <summary>What stops Create BIN, each with the level it is about when it is about one (<see cref="Spyro.Editor.Core.Spyro2.Spyro2Export.Problems"/>).</summary>
    IReadOnlyList<Spyro.Editor.Core.Spyro2.Spyro2ExportProblem> Problems(Spyro.Editor.Core.Spyro2.Spyro2Edits edits) =>
        [.. Check(edits).Select(m => new Spyro.Editor.Core.Spyro2.Spyro2ExportProblem(null, m))];
    /// <summary>The user's disc (null for a made-up game in tests): the Look and Game tabs read names, songs, skies and
    /// Spyro's colours from it.</summary>
    Spyro.Editor.Core.Spyro2.Spyro2Disc? Disc { get; }
    /// <summary>Builds the game with the changes; returns the CUE file's path.</summary>
    Task<string> BuildAsync(Spyro.Editor.Core.Spyro2.Spyro2Edits edits, string outputBin, CancellationToken token);
    /// <summary>What the player should know of the game made last (" " before each sentence; "": nothing).</summary>
    string BuildNotes => "";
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
    private ListBox? _spyro2ObjectList;
    private CancellationTokenSource? _spyro2Loading;

    internal EditorGame EditorGameForTesting => _editorGame;
    internal Spyro2LevelRow? Spyro2LevelForTesting => _spyro2Level;
    internal Spyro2LevelShown? Spyro2ShownForTesting => _spyro2Shown;

    /// <summary>The window: the three games' tabs over whichever game is shown. Every game's panel stays in the window (a
    /// hidden one keeps its state); only one is visible. Each is the same shell (MainWindow.GameShell.cs).</summary>
    private Control BuildGameTabsRoot(Control spyro1)
    {
        _spyro1Root = spyro1;
        _gameTabSpyro1 = GameTab("Spyro the Dragon", "GameTabSpyro1", EditorGame.Spyro1);
        _gameTabSpyro2 = GameTab("Spyro 2: Ripto's Rage!", "GameTabSpyro2", EditorGame.Spyro2);
        ToolTip.SetTip(_gameTabSpyro1, "Spyro the Dragon's levels, from your Spyro the Dragon disc.");
        ToolTip.SetTip(_gameTabSpyro2, "Spyro 2's levels, from your Spyro 2 disc, in the same editor: change objects, grounds, looks and the whole game, then Create BIN makes a playable game.");
        var strip = new Border
        {
            Name = "GameTabs",
            Background = new SolidColorBrush(Color.FromRgb(225, 231, 236)),
            BorderBrush = new SolidColorBrush(ModernLine), BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(10, 5, 10, 0),
            Child = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Children = { _gameTabSpyro1, _gameTabSpyro2, YotdGameTab() } }
        };
        _gameHost = new Grid();
        _gameHost.Children.Add(spyro1);
        var root = new Grid { RowDefinitions = { new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star) } };
        root.Children.Add(strip);
        Grid.SetRow(_gameHost, 1);
        root.Children.Add(_gameHost);
        StyleGameTabs();
        // Spyro 2's changes are never lost with the window.
        Closing += (_, _) => { SaveSpyro2Edits(); SaveYotdEdits(); };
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
        foreach (var (tab, game) in new[] { (_gameTabSpyro1, EditorGame.Spyro1), (_gameTabSpyro2, EditorGame.Spyro2), (_gameTabYotd, EditorGame.YearOfTheDragon) })
        {
            if (tab == null) continue;
            bool on = _editorGame == game;
            tab.Background = on ? Brushes.White : Brushes.Transparent;
            tab.Foreground = new SolidColorBrush(on ? ModernInk : ModernMutedInk);
            tab.BorderBrush = new SolidColorBrush(on ? ModernLine : Colors.Transparent);
            tab.BorderThickness = new Thickness(1, 1, 1, 0);
        }
    }

    /// <summary>Shows a game. Spyro 2's (and Year of the Dragon's) panel is built the first time it is shown.</summary>
    internal void SelectEditorGame(EditorGame game)
    {
        if (_gameHost == null || _spyro1Root == null) return;
        if (game == EditorGame.Spyro2 && _spyro2Root == null)
        {
            _spyro2Root = BuildSpyro2Layout();
            _gameHost.Children.Add(_spyro2Root);
        }
        SaveSpyro2Edits();
        SaveYotdEdits();
        _editorGame = game;
        _spyro1Root.IsVisible = game == EditorGame.Spyro1;
        if (_spyro2Root != null) _spyro2Root.IsVisible = game == EditorGame.Spyro2;
        ShowYotdPanel(game == EditorGame.YearOfTheDragon);
        StyleGameTabs();
        if (game == EditorGame.Spyro2) OpenSpyro2Source();
    }

    // ---------------------------------------------------------------------------------------------------------------
    // The Spyro 2 panel: Spyro the Dragon's shell (MainWindow.GameShell.cs) with Spyro 2's levels, commands and tabs.

    private ShellCommandSearch? _spyro2Search;
    private readonly Dictionary<string, bool> _spyro2NavigatorOpen = [];
    private Button? _spyro2ViewAction, _spyro2CheckBadge;
    private TextBlock? _spyro2CheckBadgeText;
    private readonly TextBlock _spyro2DiscText = new() { Name = "Spyro2DiscText" };
    private readonly TextBlock _spyro2LevelLine = new() { Name = "Spyro2LevelLine" };
    private Action? _spyro2SelectedFolded;
    /// <summary>What stops Create BIN, as last checked (null: not checked since the last change).</summary>
    private IReadOnlyList<string>? _spyro2CheckProblems;

    private Control BuildSpyro2Layout()
    {
        ConnectSpyro2Disc();
        _spyro2Viewport.PlainLabels = true;
        // Spyro 2's ground is drawn in a few large batches (see EditorViewport.TerrainBatch.cs): moving about a level of
        // 6,000-7,000 faces stays smooth.
        _spyro2Viewport.BatchAuthoredTerrain = true;
        _spyro2Viewport.ObjectHint = "Click an object to select it  ·  drag to move  ·  Delete removes  ·  ⌘C ⌘V copies";
        _spyro2Viewport.EmptyHeading = "Spyro 2: Ripto's Rage!";
        _spyro2Viewport.EmptyMessage = "Choose a level in Your game on the left.";
        _spyro2Viewport.SelectionChanged += (_, e) => Avalonia.Threading.Dispatcher.UIThread.Post(() => { if (e.Terrain != null) ShowSpyro2Tile(e.Terrain); else ShowSpyro2Selection(e.Moby); });
        // Objects: drag, turn, Delete, copy and paste.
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

        Control toolbar = BuildSpyro2Toolbar();
        Control navigator = BuildSpyro2Navigator();
        Control sidebar = BuildSpyro2Sidebar();
        var showGame = _spyro2ShowGameButton = NewButton("Show Game File", ShowSpyro2Game);
        showGame.Name = "Spyro2ShowGameButton"; showGame.IsVisible = false;
        ToolTip.SetTip(showGame, "Show the Spyro 2 game you last created in its folder. Open the CUE file in your emulator.");
        var details = NewAsyncButton("Details", () => ShowShellStatusDetailsAsync(StatusDetailsText(_spyro2Status)));
        details.Name = "Spyro2StatusDetails";
        return ShellRoot("Spyro2Layout", toolbar, null, ShellBody(navigator, _spyro2Viewport, null, sidebar), ShellStatusBar(_spyro2Status, showGame, details));
    }

    /// <summary>Create ▾ on the Spyro 2 tab: the three tabs' shared list (<see cref="ShellMenuWords.Create"/>); what Spyro 2
    /// can't make greyed, saying why.</summary>
    private ToolbarAction[] Spyro2CreateActions() => ShellMenu(ShellMenuWords.Create, label => label switch
    {
        ShellMenuWords.NewLevel => ShellEntry.Greyed("Spyro 2's list of levels is fixed: a new level goes in one of its levels' places (Start Blank in Current Level…, Random Level…, New Level from Spyro the Dragon…) or comes with a homeworld of its own (New World…)."),
        ShellMenuWords.RandomLevel => (Func<Task>)(() => NewSpyro2GroundAsync(random: true)),
        ShellMenuWords.RandomHomeworld => (Func<Task>)Spyro2RandomHomeworldAsync,
        ShellMenuWords.RandomGame => (Func<Task>)Spyro2RandomGameAsync,
        ShellMenuWords.RandomObjects => (Func<Task>)Spyro2RandomObjectsAsync,
        ShellMenuWords.NewWorld => (Func<Task>)Spyro2ExtraHomeworldAsync,
        ShellMenuWords.FromSpyro1 => (Func<Task>)(() => NewSpyro2GroundAsync(random: false)),
        ShellMenuWords.FromSpyro2 => ShellEntry.Greyed(ShellMenuWords.OwnLevels("Spyro 2")),
        ShellMenuWords.FromYotd => ShellEntry.Greyed("Not on Spyro 2 yet: a Year of the Dragon level's ground can't come across yet (its textures don't). Random Level… in one of Year of the Dragon's looks comes closest."),
        _ => throw new InvalidOperationException("Spyro 2's Create has no entry " + label),
    });

    /// <summary>☰ on the Spyro 2 tab: the three tabs' shared list (<see cref="ShellMenuWords.Project"/>).</summary>
    private ToolbarAction[] Spyro2ProjectActions() => ShellMenu(ShellMenuWords.Project, label => label switch
    {
        ShellMenuWords.OpenGame => (Func<Task>)ChooseSpyro2DiscAsync,
        ShellMenuWords.SaveLevel => (Func<Task>)(() => { if (SaveSpyro2Edits()) _spyro2Status.Text = "Your Spyro 2 changes are saved."; return Task.CompletedTask; }),
        ShellMenuWords.UndoLastChange => ShellEntry.Greyed("Not on Spyro 2 yet: Put Back in the Selected box puts an object back as the game has it, and Restore Before Clear… puts a level's own ground back."),
        ShellMenuWords.OpenCreatedLevel => ShellEntry.Greyed("Spyro 2 has no created levels: every level you make stands in one of the game's own places, so open it in Your game."),
        ShellMenuWords.CopyProjectIn => (Func<Task>)ProjectCommandOn(_spyro2Status, CopyProjectInAsync),
        ShellMenuWords.StartBlank => (Func<Task>)Spyro2Guarded("Start Blank", Spyro2StartBlankAsync),
        ShellMenuWords.FillIn => (Func<Task>)Spyro2Guarded("Fill In", Spyro2FillInAsync),
        ShellMenuWords.RestoreBeforeClear => (Func<Task>)Spyro2RestoreBeforeClearAsync,
        ShellMenuWords.FreeSaveRows => ShellEntry.Greyed("Not needed on Spyro 2: an object you delete keeps its own record (the game marks it gone), so there are no save rows to give back."),
        ShellMenuWords.CheckExport => (Func<Task>)Spyro2Guarded("Check for Export Issues…", () => CheckSpyro2Async(show: true)),
        ShellMenuWords.LeftOut => (Func<Task>)ShowSpyro2LeftOutAsync,
        ShellMenuWords.CrossoverHatchling => (Func<Task>)ProjectCommandOn(_spyro2Status, ChooseCrossoverHatchlingAsync),
        ShellMenuWords.ShowGameFile => (Func<Task>)(() => { ShowSpyro2Game(); return Task.CompletedTask; }),
        ShellMenuWords.CreatedGamesFolder => (Func<Task>)ProjectCommandOn(_spyro2Status, ChooseCreatedGamesFolderAsync),
        ShellMenuWords.ClearProject => (Func<Task>)ProjectCommandOn(_spyro2Status, ClearEntireProjectAsync),
        ShellMenuWords.DarkMode => (Func<Task>)ProjectCommandOn(_spyro2Status, SwitchDarkModeAsync),
        ShellMenuWords.ProjectData => (Func<Task>)ProjectCommandOn(_spyro2Status, ShowProjectDataAsync),
        ShellMenuWords.CheckUpdates => (Func<Task>)ShowUpdatesAsync,
        ShellMenuWords.Diagnostics => (Func<Task>)ShowDiagnosticsAsync,
        ShellMenuWords.Help => (Func<Task>)ShowHelpAsync,
        _ => throw new InvalidOperationException("Spyro 2's ☰ has no entry " + label),
    });

    private Control BuildSpyro2Toolbar()
    {
        Control search = BuildShellCommandSearch("Spyro2SearchBox", "Spyro2SearchResults", Spyro2Commands, RunSpyro2CommandAsync,
            () => _editorGame == EditorGame.Spyro2, out var parts);
        _spyro2Search = parts;
        ToolTip.SetTip(parts.Box, "Type what you want to do, a level's name or an object's (a random level, Glimmer, Red gem…) and press Enter.");

        var actions = ShellTopBarActions();
        var create = BuildSpyro2CreateMenu();
        var save = NewButton("Save", () => { if (SaveSpyro2Edits()) _spyro2Status.Text = "Your Spyro 2 changes are saved."; }); save.Name = "Spyro2SaveButton";
        StyleModernToolbarButton(save, 64);
        _spyro2SaveButton = save;
        var bin = NewAsyncButton("Create BIN", Spyro2Guarded("Create BIN", CreateSpyro2BinAsync)); bin.Name = "Spyro2CreateBinButton";
        StyleModernPrimaryButton(bin, ModernBlue, 110);
        ToolTip.SetTip(bin, "Make a playable Spyro 2 game (BIN/CUE) from your disc with your changes. Your disc is not changed.");
        _spyro2CreateBinButton = bin;
        var badge = _spyro2CheckBadge = ShellCheckBadge("Spyro2CheckBadge", "Spyro2CheckBadgeText", out var badgeText);
        _spyro2CheckBadgeText = badgeText;
        badge.Click += async (_, _) => await Spyro2Guarded("Check for Export Issues…", () => CheckSpyro2Async(show: true))();
        ShowShellCheck(badgeText, badge, _spyro2CheckProblems);
        var menu = BuildActionMenu("☰", "Spyro2Menu", Spyro2ProjectActions());
        menu.Content = "☰"; menu.MinWidth = 44; menu.MinHeight = 34; menu.Margin = new Thickness(0);
        ToolTip.SetTip(menu, "Your Spyro 2 disc, saving, the export check, the game you made, updates and help.");
        actions.Children.Add(create); actions.Children.Add(save); actions.Children.Add(bin); actions.Children.Add(badge); actions.Children.Add(menu);

        Control view = ShellViewControls(_spyro2Viewport, "Spyro2", out _, out _, out var viewAction);
        _spyro2ViewAction = viewAction;
        StyleShellDiscText(_spyro2DiscText);
        ShowShellDisc(_spyro2DiscText, null, "No Spyro 2 disc opened yet");
        return ShellTopBar(ShellBrandTitle("Spyro 2", "RIPTO'S RAGE! · LEVEL EDITOR", Color.FromRgb(126, 72, 196)), 215, search, actions, view, _spyro2DiscText);
    }

    /// <summary>What Find any command finds on the Spyro 2 tab: Create's and ☰'s entries, the tabs' cards, every level and
    /// the open level's objects.</summary>
    private List<EditorCommand> Spyro2Commands(string text)
    {
        List<EditorCommand> all = [];
        Task Refuse(string what, string why) => ShowSpyro2NoticeAsync(what, why);
        all.AddRange(ShellMenuCommands(Spyro2CreateActions(), "Create", Refuse));
        all.AddRange(ShellMenuCommands(Spyro2ProjectActions(), "☰ menu", Refuse));
        all.Add(new("Create BIN", "Top bar · play the game you made", Spyro2Guarded("Create BIN", CreateSpyro2BinAsync)));
        all.Add(new("Add Object…", "Objects tab · gems vases enemies orbs eggs power-ups from any game", Spyro2Guarded("Add Object…", ShowSpyro2AddObjectAsync)));
        all.Add(new("Random Objects…", "Objects tab · randomize gems enemies", Spyro2Guarded("Random Objects…", Spyro2RandomObjectsAsync)));
        Control? In(StackPanel? panel, string name) => panel?.Children.OfType<Control>().FirstOrDefault(c => c.Name == name) ?? panel;
        all.Add(ShellPlace("Brush", "Ground", _spyro2Tabs, 0, () => In(_spyro2GroundPanel, "Spyro2CardBrush"), "raise lower smooth level hills"));
        all.Add(ShellPlace("Paint the ground", "Ground", _spyro2Tabs, 0, () => In(_spyro2GroundPanel, "Spyro2CardPaint"), "texture picture tiles"));
        all.Add(ShellPlace("Level name", "Look", _spyro2Tabs, 2, () => In(_spyro2LookPanel, "Spyro2Card" + ShellTitleKey("Level name")), "rename title"));
        all.Add(ShellPlace("Music", "Look", _spyro2Tabs, 2, () => In(_spyro2LookPanel, "Spyro2CardMusic"), "song track"));
        all.Add(ShellPlace("Sky", "Look", _spyro2Tabs, 2, () => In(_spyro2LookPanel, "Spyro2CardSky"), "skybox"));
        all.Add(ShellPlace("This level's colours", "Look", _spyro2Tabs, 2, () => In(_spyro2LookPanel, "Spyro2Card" + ShellTitleKey("This level's colours")), "enemies creatures randomize"));
        all.Add(ShellPlace("Fly-in", "Look", _spyro2Tabs, 2, () => In(_spyro2LookPanel, "Spyro2Card" + ShellTitleKey("Fly-in")), "entering glide gems chest"));
        all.Add(ShellPlace("Portals", "Links", _spyro2Tabs, 3, () => In(_spyro2LinksPanel, "Spyro2CardWays"), "ways in out vortex exit"));
        all.Add(ShellPlace(PlayAsTitle, "Game", _spyro2Tabs, 4, () => In(_spyro2GamePanel, "Spyro2CardPlayAs"), "hunter ripto spyro character bow cheetah scepter lightning"));
        all.Add(ShellPlace("Spyro's colours", "Game", _spyro2Tabs, 4, () => In(_spyro2GamePanel, "Spyro2Card" + ShellTitleKey("Spyro's colours")), "spyro colour skin"));
        all.Add(ShellPlace("Export check", "Game", _spyro2Tabs, 4, () => In(_spyro2GamePanel, "Spyro2ExportCheck"), "problems fix"));
        if (_spyro2Source != null)
            foreach (var level in Spyro2LevelRows())
            {
                var l = level;
                string name = _spyro2Source.Disc != null ? Spyro2NameOf(level) : level.Name;
                all.Add(new("Open " + name, "Your game · " + level.Homeworld + (name != level.Name ? " · " + level.Name : ""), () => OpenSpyro2LevelAsync(l)));
            }
        // The open level's objects by name: Enter shows them in the view.
        foreach (var group in _spyro2Markers.Where(m => !string.IsNullOrEmpty(m.Label)).GroupBy(m => m.Label))
        {
            var found = group.ToList();
            all.Add(new(group.Key, $"In {_spyro2Level?.Name} · {(found.Count == 1 ? "1 object" : $"{found.Count} objects")}", () =>
            {
                _spyro2Viewport.FocusMobys(found); ShowSpyro2Selection(found[0]);
                _spyro2Status.Text = $"{found.Count} found: {found[0].Label}{(found.Count > 1 ? " and more" : "")}.";
                return Task.CompletedTask;
            }));
        }
        return MatchShellCommands(all, text);
    }

    private async Task RunSpyro2CommandAsync(EditorCommand? command, string text)
    {
        // Nothing matched: the status line says so.
        if (command == null) { RunSpyro2Search(text); return; }
        if (_spyro2Search != null) CloseShellCommandSearch(_spyro2Search);
        _spyro2Viewport.Focus();
        try { await command.Run(); }
        catch (Exception ex)
        {
            Spyro.Editor.Core.Diagnostics.EditorDiagnostics.RecordException(command.Title, ex);
            _spyro2Status.Text = $"Could not complete {command.Title}: {ex.Message}";
        }
    }

    private Control BuildSpyro2Navigator()
    {
        _spyro2NavigatorRows = new StackPanel { Name = "Spyro2NavigatorRows", Spacing = 1 };
        _spyro2NavigatorFilter = ShellNavigatorFilter("Spyro2NavigatorFilter");
        _spyro2NavigatorFilter.TextChanged += (_, _) => RefreshSpyro2Navigator();
        return ShellNavigatorFrame("Spyro2Navigator", _spyro2NavigatorFilter, _spyro2NavigatorRows);
    }

    /// <summary>Spyro 2's three homeworlds, each with its levels in the game's order (as Spyro the Dragon's worlds: they
    /// fold open; each level tagged with its kind and whether it has your changes or a new ground).</summary>
    private void RefreshSpyro2Navigator()
    {
        if (_spyro2NavigatorRows == null) return;
        if (_spyro2Source == null)
        {
            _spyro2NavigatorRows.Children.Clear();
            _spyro2NavigatorRows.Children.Add(TerrainNote().With("Open your Spyro 2 disc (☰ › Open Game…) to see its homeworlds and levels here."));
            var open = NewAsyncButton("Open Spyro 2 Disc…", ChooseSpyro2DiscAsync);
            open.Name = "Spyro2OpenDiscButton";
            StyleModernSecondaryButton(open);
            _spyro2NavigatorRows.Children.Add(open);
            return;
        }
        var source = _spyro2Source;
        var worlds = Spyro2LevelRows().GroupBy(l => l.Homeworld).Select((world, i) => new ShellWorld(i.ToString(), world.Key, [.. world.Select(level =>
        {
            string name = source.Disc != null ? Spyro2NameOf(level) : level.Name;
            bool current = _spyro2Level?.Index == level.Index;
            var edits = _spyro2Edits.Find(level.Index);
            string tag = string.Join(" · ", new[]
            {
                edits is { IsEmpty: false } ? edits.NewGround != null ? NewGroundTag(source.Disc != null ? Spyro2GameNameOf(level) : name, name) : "edited" : null,
                level.Kind is "Level" ? null : level.Kind.ToLowerInvariant(),
            }.Where(t => t != null));
            string tip = (current ? $"{name} is open." : $"Open {name}.") + (name != level.Name ? $" The game calls it {level.Name}." : "");
            return new ShellLevelRow("Spyro2NavigatorLevel_" + level.Index, name, tag, current, tip, () => OpenSpyro2LevelAsync(level), Match: name + " " + level.Name);
        })])).ToList();
        FillShellNavigator(_spyro2NavigatorRows, "Spyro2", worlds, _spyro2NavigatorFilter?.Text?.Trim() ?? "", _spyro2NavigatorOpen, RefreshSpyro2Navigator);
    }

    private Control BuildSpyro2Sidebar()
    {
        // The open level: its name, its gems against the game's, what it is.
        _spyro2GemLine = new TextBlock { Name = "Spyro2GemLine", IsVisible = false };
        StyleShellHeaderLine(_spyro2GemLine, treasure: true);
        StyleShellHeaderLine(_spyro2LevelLine, treasure: false);
        _spyro2LevelLine.Foreground = new SolidColorBrush(ModernMutedInk);
        _spyro2LevelTitle.PropertyChanged += (_, e) => { if (e.Property == TextBlock.TextProperty) _spyro2LevelTitle.IsVisible = !string.IsNullOrEmpty(_spyro2LevelTitle.Text); };
        _spyro2LevelTitle.IsVisible = false;
        var header = ShellLevelHeader(_spyro2LevelTitle, _spyro2GemLine, _spyro2LevelLine);

        // Selected: what was clicked in the view, whatever tab is open.
        _spyro2SelectedLines = new StackPanel { Name = "Spyro2SelectedLines", Spacing = 6 };
        var selected = ShellSelectedFrame("Spyro2SelectedBox", "Spyro2SelectedBoxFold", _spyro2SelectedLines,
            () => Spyro2Row(_spyro2Viewport.SelectedMoby)?.Name ?? "nothing", out var folded);
        _spyro2SelectedFolded = folded;
        ShowSpyro2Selection(null);

        // The five tabs: Ground, Objects and Links hold cards; Look and Game folding cards under a heading.
        _spyro2GroundPanel = new StackPanel { Name = "Spyro2GroundPanel", Spacing = 12, Margin = new Thickness(0, 10, 0, 0) };
        _spyro2ObjectsPanel = new StackPanel { Name = "Spyro2ObjectsPanel", Spacing = 12, Margin = new Thickness(0, 10, 0, 0) };
        _spyro2LookPanel = new StackPanel { Name = "Spyro2LookPanel", Spacing = 8 };
        _spyro2LinksPanel = new StackPanel { Name = "Spyro2LinksPanel", Spacing = 12, Margin = new Thickness(0, 10, 0, 0) };
        _spyro2GamePanel = new StackPanel { Name = "Spyro2GamePanel", Spacing = 8 };
        var tabs = _spyro2Tabs = ShellTabControl("Spyro2WorkspaceTabs");
        tabs.ItemsSource = new[]
        {
            Tab("Ground", _spyro2GroundPanel), Tab("Objects", _spyro2ObjectsPanel), Tab("Look", _spyro2LookPanel),
            Tab("Links", _spyro2LinksPanel), Tab("Game", _spyro2GamePanel),
        };
        tabs.SelectedIndex = 1;
        // The Ground tab turns the view to the ground (tiles, brushes, painting); the others to objects.
        tabs.SelectionChanged += (_, _) =>
        {
            bool ground = tabs.SelectedIndex == 0;
            _spyro2Viewport.TerrainFocusMode = ground;
            if (!ground) { _spyro2Viewport.TerrainBrushAction = TerrainBrushAction.Off; _spyro2Viewport.TerrainTexturePaintMode = false; _spyro2PaintTexture = null; }
        };
        RefreshSpyro2Panels();
        return ShellSidebar(header, selected, tabs);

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

    /// <summary>The side panel's header: the open level's name (Spyro2LevelTitle), its gems (Spyro2GemLine) and what it is.</summary>
    private void RefreshSpyro2Header()
    {
        if (_spyro2Level is not { } level || _spyro2Shown is not { } shown)
        {
            _spyro2LevelLine.Text = _spyro2Source == null ? "Open your Spyro 2 disc to see its levels." : "Choose a level in Your game on the left.";
            return;
        }
        _spyro2LevelLine.Text = (level.Kind is "Homeworld" ? "Homeworld" : $"{level.Kind} of {level.Homeworld}") +
            $" · {shown.Scene.Surfaces.Count:N0} faces · {_spyro2Rows.Count(r => !r.Removed && r.Index != Spyro2StartMarker):N0} objects" +
            (CurrentSpyro2Edits() is { IsEmpty: false } edits ? edits.NewGround != null ? " · new ground" : " · your changes" : "");
    }

    /// <summary>The five tabs' contents for the open level, in Spyro the Dragon's cards.</summary>
    private void RefreshSpyro2Panels()
    {
        if (_spyro2GroundPanel == null || _spyro2ObjectsPanel == null || _spyro2LookPanel == null || _spyro2LinksPanel == null || _spyro2GamePanel == null) return;
        foreach (var p in new[] { _spyro2GroundPanel, _spyro2ObjectsPanel, _spyro2LookPanel, _spyro2LinksPanel, _spyro2GamePanel }) p.Children.Clear();
        var shown = _spyro2Shown;
        bool disc = _spyro2Source?.Disc != null;
        RefreshSpyro2Header();
        static T Named<T>(T card, string name) where T : Control { card.Name = name; return card; }

        // Ground: the level's ground, a new one, then the tiles, brush and paint.
        var about = new StackPanel();
        about.Children.Add(shown == null ? Spyro2Line("Open a level in Your game to see its ground.", true)
            : Spyro2Line($"{shown.Scene.Surfaces.Count:N0} faces in {shown.Scene.Surfaces.Where(s => s.Material != null).Select(s => s.Material).Distinct().Count():N0} textures."));
        _spyro2GroundPanel.Children.Add(Named(TerrainCard("This level's ground", about), "Spyro2CardGround"));
        var fresh = new StackPanel();
        fresh.Children.Add(TerrainNote().With("Make the level anew: a random level's ground, or one of Spyro the Dragon's levels'. Its objects are placed again over it, and Put Back Its Own Ground undoes it."));
        fresh.Children.Add(ShellCardButton(NewAsyncButton("Random Level Here…", Spyro2Guarded("Random Level Here…", () => NewSpyro2GroundAsync(random: true))), "Spyro2NewGroundRandom",
            "A random level made in the open level's place, with its doorways, liquids and swimming as the level allows (the same window as Spyro the Dragon's Random Level…)."));
        fresh.Children.Add(ShellCardButton(NewAsyncButton("Ground from Spyro the Dragon…", Spyro2Guarded("Ground from Spyro the Dragon…", () => NewSpyro2GroundAsync(random: false))), "Spyro2NewGroundSpyro1",
            "One of Spyro the Dragon's levels as this level's ground (needs your Spyro the Dragon disc)."));
        _spyro2GroundPanel.Children.Add(Named(TerrainCard("New ground", fresh), "Spyro2CardNewGround"));
        var tools = new StackPanel();
        AddSpyro2GroundControls(tools);
        foreach (var card in ShellCards(tools, "Tiles", disclosures: false))
            _spyro2GroundPanel.Children.Add(Named(card, "Spyro2Card" + ShellCardKey(card)));

        // Objects: add, random, then every object (click one to find it in the view).
        var add = new StackPanel();
        var addObject = NewAsyncButton("Add Object…", Spyro2Guarded("Add Object…", ShowSpyro2AddObjectAsync));
        addObject.Name = "Spyro2AddObject"; addObject.IsEnabled = disc && shown != null;
        ToolTip.SetTip(addObject, "Bring an object from any Spyro 2 level into this one: a vase, an animal, an enemy, a character… Its model, pictures, sounds and behaviour come with it. Spyro the Dragon's and Year of the Dragon's objects, orbs, talismans, dragons, eggs and power-ups too.");
        StyleModernPrimaryButton(addObject, ModernGreen);
        addObject.HorizontalAlignment = HorizontalAlignment.Stretch;
        add.Children.Add(addObject);
        add.Children.Add(TerrainNote().With(disc ? "From any Spyro 2 level, or from the other two games; collectibles and power-ups." : "Open your Spyro 2 disc to add objects."));
        _spyro2ObjectsPanel.Children.Add(Named(TerrainCard("Add to this level", add), "Spyro2CardAdd"));
        var random = new StackPanel();
        random.Children.Add(TerrainNote().With("Place this level's own gems, vases, animals and enemies afresh, the way Spyro 2's levels place them (its gems still add up to the game's count). Objects from this game or all three."));
        var scatter = NewAsyncButton("Random Objects…", Spyro2Guarded("Random Objects…", Spyro2RandomObjectsAsync));
        scatter.Name = "Spyro2RandomObjects"; scatter.IsEnabled = disc && shown != null;
        ToolTip.SetTip(scatter, "Place this level's own gems, vases, animals and enemies afresh, the way Spyro 2's levels place them (its gems still add up to 400).");
        StyleModernSecondaryButton(scatter);
        scatter.HorizontalAlignment = HorizontalAlignment.Stretch;
        random.Children.Add(scatter);
        _spyro2ObjectsPanel.Children.Add(Named(TerrainCard("Random objects", random), "Spyro2CardRandom"));
        RefreshSpyro2GemLine();
        AddSpyro2ObjectBrowser(_spyro2ObjectsPanel, shown);

        // Look: this level's name, music, sky, colours, fly-in.
        _spyro2LookPanel.Children.Add(ModernSectionHeading("This level"));
        _spyro2LookPanel.Children.Add(ShellTabNote("How this level looks and sounds. Kept in your project as soon as you change it; Create BIN puts it in the game."));
        if (_spyro2Level is { } level)
        {
            var look = new StackPanel();
            AddSpyro2LookControls(look);
            // Fly-in like Spyro the Dragon's (MainWindow.Spyro2FlyIn.cs; chosen without the disc open too).
            if (CurrentSpyro2Level() is { } flyInLevel) AddSpyro2FlyInControls(look, flyInLevel);
            foreach (var card in ShellCards(look, null, disclosures: true, expanded: ["Level name"]))
                _spyro2LookPanel.Children.Add(Named(card, "Spyro2Card" + ShellCardKey(card)));
            if (!disc) _spyro2LookPanel.Children.Add(TerrainNote().With("Open your Spyro 2 disc to change the level's name, music, sky and colours."));
            var detail = new StackPanel { Spacing = 4 };
            detail.Children.Add(Spyro2Line($"{level.Name} ({level.Kind.ToLowerInvariant()} of {level.Homeworld})."));
            if (shown != null) detail.Children.Add(Spyro2Line(shown.Summary, true));
            _spyro2LookPanel.Children.Add(ShellDisclosure("Level details", detail, false, "Spyro2CardDetails"));
        }
        else _spyro2LookPanel.Children.Add(Spyro2Line("Open a level to see how it looks.", true));

        // Links: the whole game's links, then the level's portals and the ways out.
        var whole = new StackPanel();
        whole.Children.Add(TerrainNote().With("Spyro 2's homeworlds lead to their levels through portals, as the game has them; a fourth homeworld of your own joins them."));
        whole.Children.Add(ShellCardButton(NewAsyncButton("Extra Homeworld…", Spyro2Guarded("Extra Homeworld…", Spyro2ExtraHomeworldAsync)), "Spyro2LinksExtraHomeworld",
            "A fourth homeworld with two levels of its own, reached through Winter Tundra's Dragon Shores doorway."));
        whole.Children.Add(ShellGreyedButton("Level Links…", "Spyro2LinksLevelLinks", "Spyro the Dragon only for now: Spyro 2's portals keep the links the game has (a random homeworld keeps a doorway for each of its levels)."));
        _spyro2LinksPanel.Children.Add(Named(TerrainCard("The whole game", whole), "Spyro2CardWhole"));
        var waysCard = new StackPanel();
        var ways = _spyro2Markers.Where(m => !m.IsRemoved && m.CandidateKind is "portal" or "vortex").ToList();
        if (shown == null) waysCard.Children.Add(TerrainNote().With("Open a level to see its portals."));
        else if (ways.Count == 0) waysCard.Children.Add(TerrainNote().With("No portals or vortexes known in this level yet."));
        else
        {
            waysCard.Children.Add(TerrainNote().With("Click one to see it in the view."));
            for (int i = 0; i < ways.Count; i++)
            {
                var way = ways[i];
                waysCard.Children.Add(ShellCardButton(NewButton(way.Label, () => { _spyro2Viewport.FocusMobys([way]); ShowSpyro2Selection(way); }), "Spyro2LinksWay_" + i, $"Show {way.Label} in the view."));
            }
        }
        _spyro2LinksPanel.Children.Add(Named(TerrainCard("Ways in and out", waysCard), "Spyro2CardWays"));

        // Game: the game as a whole.
        _spyro2GamePanel.Children.Add(ModernSectionHeading("The whole game"));
        _spyro2GamePanel.Children.Add(ShellTabNote("For every level of the Spyro 2 game you create. Saved as soon as you choose; Create BIN puts it in the game."));
        _spyro2GamePanel.Children.Add(_spyro2Source == null ? Spyro2Line("Open your Spyro 2 disc to see the game.", true)
            : Spyro2Line($"{_spyro2Source.Levels.Count} levels in {_spyro2Source.Levels.Select(l => l.Homeworld).Distinct().Count()} homeworlds."));
        if (_spyro2Source != null) _spyro2GamePanel.Children.Add(BuildSpyro2PlayAsCard());
        var colours = new StackPanel();
        AddSpyro2GameControls(colours);
        foreach (var card in ShellCards(colours, null, disclosures: true, expanded: ["Spyro's colours"]))
            _spyro2GamePanel.Children.Add(Named(card, "Spyro2Card" + ShellCardKey(card)));
        var game = new StackPanel { Spacing = 8 };
        game.Children.Add(TerrainNote().With("Every level of the game made anew from one seed: new grounds, objects, looks and music, checked so the game can still be finished. Its window also adds orbs, Spyro the Dragon's dragons, Year of the Dragon's eggs, power-ups, the fly-in and an extra homeworld."));
        game.Children.Add(ShellCardButton(NewAsyncButton("Random Game…", Spyro2Guarded("Random Game…", Spyro2RandomGameAsync)), "Spyro2GameRandomGame", "Make every level of Spyro 2 anew from one seed."));
        game.Children.Add(ShellCardButton(NewAsyncButton("PocketStation…", PocketStationAsync), "Spyro2GamePocketStation", "Transfer saved dragonfly eggs and hatch them in the nursery."));
        _spyro2GamePanel.Children.Add(ShellDisclosure("Random Game", game, false, "Spyro2CardRandomGame"));
        _spyro2GamePanel.Children.Add(ShellNotYet("Egg thieves' colour", "Spyro the Dragon only: Spyro 2 has no egg thieves.", "Spyro2NotYetThieves"));
        _spyro2GamePanel.Children.Add(ShellNotYet("Spyro's moves", "Spyro 2 has its own hover, swimming and climbing; these options change Spyro the Dragon's moves.", "Spyro2NotYetMoves"));
        _spyro2GamePanel.Children.Add(ShellNotYet("Fly Anywhere", "Spyro the Dragon only for now.", "Spyro2NotYetFly"));
        _spyro2GamePanel.Children.Add(ShellNotYet("Play as Crash", "Spyro the Dragon only for now.", "Spyro2NotYetCrash"));
        _spyro2GamePanel.Children.Add(ShellNotYet("Memory (2 MB or 8 MB)", "Spyro the Dragon only for now: Create BIN checks that each Spyro 2 level fits the PlayStation's own 2 MB.", "Spyro2NotYetMemory"));
        var before = ModernSectionHeading("Before you play");
        before.Margin = new Thickness(0, 12, 0, 0);
        _spyro2GamePanel.Children.Add(before);
        _spyro2GamePanel.Children.Add(ShellExportCheckCard("Spyro2ExportCheck", _spyro2CheckProblems, Spyro2Guarded("Check Now", () => CheckSpyro2Async(show: false))).Card);
        _spyro2GamePanel.Children.Add(Spyro2Line("Spyro the Dragon's and Year of the Dragon's tabs are untouched: switch with the tabs at the top.", true));
    }

    /// <summary>Objects in this level: by kind and name, with a filter (as Spyro the Dragon's list): each row with its
    /// picture from the game (MainWindow.Spyro2Icons.cs).</summary>
    private void AddSpyro2ObjectBrowser(StackPanel panel, Spyro2LevelShown? shown)
    {
        var browser = new StackPanel { Spacing = 8 };
        browser.Children.Add(ModernSectionHeading("Objects in this level"));
        if (shown == null)
        {
            browser.Children.Add(Spyro2Line("Open a level to see its objects.", true));
            panel.Children.Add(browser);
            return;
        }
        var present = _spyro2Rows.Where(r => !r.Removed && r.Index != Spyro2StartMarker).ToList();
        var kinds = present.GroupBy(o => o.Kind).OrderByDescending(g => g.Count()).Select(g => $"{g.Count()} {g.Key}").ToList();
        int removed = _spyro2Rows.Count(r => r.Removed), copies = _spyro2Rows.Count(r => r.AddedId != null), brought = _spyro2Rows.Count(r => r.ImportId != null || r.Spyro1Id != null), asked = CurrentSpyro2Edits()?.Tasks?.Count ?? 0;
        browser.Children.Add(Spyro2Line($"{present.Count:N0} objects: " + string.Join(", ", kinds) + "." +
            (removed + copies + brought > 0 ? $" Your changes: {copies} copied, {brought} from other levels, {removed} removed." : "") +
            (asked > 0 ? $" {Count(asked, "new objective")} for its orbs." : ""), true));
        // By kind (gems first, then orbs, containers, animals, enemies, characters, ways out, the rest), then by name.
        string[] order = ["start", "gem", "orb", "talisman", "container", "fodder", "enemy", "character", "portal", "other"];
        int Rank(string kind) => Array.IndexOf(order, kind) is int i and >= 0 ? i : order.Length;
        var items = _spyro2Rows.Select((o, i) => (Row: o, Marker: _spyro2Markers[i]))
            .OrderBy(p => p.Row.Removed).ThenBy(p => Rank(p.Row.Kind)).ThenBy(p => p.Row.Name, StringComparer.OrdinalIgnoreCase).ThenBy(p => p.Row.Index)
            .Select(p => new Spyro2ObjectListItem(p.Row.Removed ? $"{p.Row.Name}  (removed)" : $"{p.Row.Name}  ({p.Row.Kind})", p.Row, p.Marker)).ToList();
        string[] kindNames = ["All objects", .. items.Select(i => i.Row.Kind).Distinct().OrderBy(Rank).Select(k => char.ToUpperInvariant(k[0]) + k[1..])];
        var kind = new ComboBox { Name = "Spyro2ObjectKind", ItemsSource = kindNames, SelectedIndex = 0, MinHeight = 34, HorizontalAlignment = HorizontalAlignment.Stretch };
        var find = new TextBox { Name = "Spyro2ObjectFind", PlaceholderText = "Find placed objects…", MinHeight = 34 };
        var filters = new Grid { ColumnDefinitions = { new ColumnDefinition(new GridLength(142)), new ColumnDefinition(GridLength.Star) }, ColumnSpacing = 8 };
        filters.Children.Add(kind);
        Grid.SetColumn(find, 1);
        filters.Children.Add(find);
        browser.Children.Add(filters);
        var list = _spyro2ObjectList = new ListBox
        {
            Name = "Spyro2ObjectList",
            ItemsSource = items,
            ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<Spyro2ObjectListItem>((item, _) => item == null ? new TextBlock() :
                ShellObjectRow(Spyro2PictureImage(Spyro2Icon(item.Row), 22, keepPlace: true), item.Row.Name + (item.Row.Removed ? " · removed" : item.Row.AddedId != null || item.Row.ImportId != null || item.Row.Spyro1Id != null || item.Row.Task != null ? " · added" : ""),
                    item.Row.Index == Spyro2StartMarker ? "Where Spyro begins" : $"{char.ToUpperInvariant(item.Row.Kind[0])}{item.Row.Kind[1..]} · class 0x{item.Row.Class:X3}" + (item.Row.Gems > 0 ? $" · gives {item.Row.Gems}" : ""),
                    Spyro2KindColour(item.Row.Kind), item.Row.Removed)),
        };
        StyleShellObjectList(list);
        void Filter()
        {
            string text = find.Text?.Trim() ?? "";
            string? only = kind.SelectedIndex > 0 ? kindNames[kind.SelectedIndex].ToLowerInvariant() : null;
            list.ItemsSource = items.Where(i => (only == null || i.Row.Kind == only) && (text.Length == 0 || i.Row.Name.Contains(text, StringComparison.OrdinalIgnoreCase))).ToList();
        }
        kind.SelectionChanged += (_, _) => Filter();
        find.TextChanged += (_, _) => Filter();
        list.SelectionChanged += (_, _) =>
        {
            if (list.SelectedItem is not Spyro2ObjectListItem item) return;
            if (!item.Marker.IsRemoved) _spyro2Viewport.FocusMobys([item.Marker]);
            ShowSpyro2Selection(item.Marker);
        };
        browser.Children.Add(TerrainNote().With("Click an object to change it in the Selected box. Changes are kept in your project as you make them; Create BIN makes a Spyro 2 game with them."));
        browser.Children.Add(ShellListFrame(list));
        panel.Children.Add(browser);
    }

    /// <summary>Checks the game as Create BIN would (the badge and Game › Before you play say what it found); with
    /// <paramref name="show"/> the problems are listed in a window.</summary>
    internal async Task CheckSpyro2Async(bool show)
    {
        if (_spyro2Source == null)
        {
            await ShowSpyro2NoticeAsync("Check for Export Issues", "Open your Spyro 2: Ripto's Rage! disc first (☰ › Open Game…).");
            return;
        }
        SaveSpyro2Edits();
        var source = _spyro2Source;
        var edits = Spyro.Editor.Core.Spyro2.Spyro2Edits.FromJson(_spyro2Edits.ToJson());
        using var hatchling = UseProjectCrossoverHatchling();
        _spyro2Status.Text = "Checking your Spyro 2 changes…";
        var problems = await Task.Run(() => source.Check(edits));
        if (await Task.Run(() => Spyro2RandomGameRefusal(edits)) is { } unfinishable) problems = [.. problems, unfinishable];
        SetSpyro2Check(problems);
        _spyro2Status.Text = problems.Count == 0 ? "Nothing stops Create BIN: your Spyro 2 game is ready to make."
            : "Create BIN would stop: " + problems[0] + (problems.Count > 1 ? $" (and {problems.Count - 1} more)" : "");
        if (show && problems.Count > 0) await ShowSpyro2ProblemsAsync(problems);
    }

    /// <summary>The check's result on the badge and in Game › Before you play (null: changed since).</summary>
    private void SetSpyro2Check(IReadOnlyList<string>? problems)
    {
        if (problems == null && _spyro2CheckProblems == null) return;
        _spyro2CheckProblems = problems;
        if (_spyro2CheckBadge != null && _spyro2CheckBadgeText != null) ShowShellCheck(_spyro2CheckBadgeText, _spyro2CheckBadge, problems);
        if (_spyro2GamePanel?.Children.OfType<Expander>().FirstOrDefault(c => c.Name == "Spyro2ExportCheck") is { } old)
        {
            int at = _spyro2GamePanel.Children.IndexOf(old);
            _spyro2GamePanel.Children[at] = ShellExportCheckCard("Spyro2ExportCheck", problems, Spyro2Guarded("Check Now", () => CheckSpyro2Async(show: false))).Card;
        }
    }

    /// <summary>The Selected box: the clicked object's picture, name, kind, class, place and heading, and what acts on it.</summary>
    private void ShowSpyro2Selection(Moby? marker)
    {
        if (_spyro2SelectedLines == null) return;
        _spyro2SelectedLines.Children.Clear();
        _spyro2SelectedFolded?.Invoke();
        if (_spyro2ViewAction != null) RefreshShellViewAction(_spyro2ViewAction, _spyro2Viewport);
        var row = Spyro2Row(marker);
        if (row == null)
        {
            _spyro2SelectedPicture = null; _spyro2SelectedPictureKey = null;
            _spyro2SelectedLines.Children.Add(new TextBlock { Text = "Nothing selected", FontSize = 15, FontWeight = FontWeight.SemiBold, Foreground = new SolidColorBrush(ModernInk) });
            _spyro2SelectedLines.Children.Add(Spyro2Line("Click an object in the view (or in the Objects tab) to see what it is.", true));
            return;
        }
        // The object's picture from the game beside its name (when made; it appears when ready).
        _spyro2SelectedPictureKey = Spyro2IconKey(row);
        _spyro2SelectedPicture = Spyro2PictureImage(Spyro2Icon(row), 48, "Spyro2SelectedPicture");
        _spyro2SelectedLines.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 8,
            Children =
            {
                _spyro2SelectedPicture,
                new TextBlock { Name = "Spyro2SelectedName", Text = row.Name, FontSize = 15, FontWeight = FontWeight.SemiBold, Foreground = new SolidColorBrush(ModernInk), VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap },
            }
        });
        string what = row.Index == Spyro2StartMarker ? "Where Spyro begins"
            : row.AddedId is int copy ? $"{char.ToUpperInvariant(row.Kind[0])}{row.Kind[1..]} · class 0x{row.Class:X3} · copy {copy} of object {row.Source}"
            : row.Spyro1Id != null ? $"{char.ToUpperInvariant(row.Kind[0])}{row.Kind[1..]} · Spyro the Dragon's class 0x{row.Class:X3}, on a Spyro 2 kind's behaviour"
            : row.Task != null ? $"{char.ToUpperInvariant(row.Kind[0])}{row.Kind[1..]} · class 0x{row.Class:X3} · part of a new objective"
            : row.ImportId != null ? $"{char.ToUpperInvariant(row.Kind[0])}{row.Kind[1..]} · class 0x{row.Class:X3} · object {row.Source} of {Spyro.Editor.Core.Spyro2.Spyro2Levels.All[row.SourceLevel].Name}"
            : $"{char.ToUpperInvariant(row.Kind[0])}{row.Kind[1..]} · class 0x{row.Class:X3} · object {row.Index}";
        _spyro2SelectedLines.Children.Add(Spyro2Line(what + (row.Gems > 0 ? $" · gives {row.Gems}" : ""), true));
        _spyro2SelectedLines.Children.Add(Spyro2Line($"At {row.Position.X:0}, {row.Position.Y:0}, {row.Position.Z:0}; faces {Moby.YawByteToDegrees(row.Heading):0.#}°.", true));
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
        ShowShellDisc(_spyro2DiscText, _spyro2Source?.Disc?.ImagePath, _spyro2Source == null ? "No Spyro 2 disc opened yet" : "A made-up Spyro 2 game");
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
        _spyro2Icons.Clear(); // made again from the cache or the new disc
        _spyro2ColourKinds.Clear();
        _spyro2Viewport.Geometry = null;
        _spyro2Viewport.Mobys = [];
        _spyro2Viewport.SetAuthoredTerrainTextureFiles(null);
        _spyro2Viewport.SetAuthoredSkyColor(null);
        _spyro2Viewport.SetSkyPanorama(null);
        _spyro2Viewport.SetLevelEntryPose(null);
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
        // Return to Entry and a level opened in the Game Camera: behind Spyro at his start, looking his way, as on the
        // other two tabs (without his start the view fell back to a far look at the middle of the objects).
        _spyro2Viewport.RefreshFlyCameraForLoadedLevel();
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
        Color = Spyro2KindColour(o.Kind), IsRemoved = o.Removed, IsAdded = o.AddedId != null || o.ImportId != null || o.Spyro1Id != null || o.Task != null,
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
        if (Spyro2LevelRows().FirstOrDefault(l => l.Name.Contains(text, StringComparison.OrdinalIgnoreCase)) is { } level)
        {
            _ = OpenSpyro2LevelAsync(level);
            return;
        }
        var found = _spyro2Markers.Where(m => m.Label.Contains(text, StringComparison.OrdinalIgnoreCase)).ToList();
        if (found.Count > 0) { _spyro2Viewport.FocusMobys(found); ShowSpyro2Selection(found[0]); _spyro2Status.Text = $"{found.Count} found: {found[0].Label}{(found.Count > 1 ? " and more" : "")}."; }
        else _spyro2Status.Text = $"No Spyro 2 level or object called \"{text}\".";
    }
}
