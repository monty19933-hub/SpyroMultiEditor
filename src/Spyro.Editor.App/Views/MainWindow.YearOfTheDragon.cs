using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Spyro.Editor.Core.Diagnostics;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Scene;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.App.Views;

/// <summary>The Spyro: Year of the Dragon tab: the user's Year of the Dragon disc (the one Look › Music already uses), every
/// level grouped by homeworld with its sub-areas under it, the ground drawn with the level's own pictures, colours and sky (in
/// the same batches as the Spyro 2 tab, so flying stays smooth), its objects drawn with pictures from their own models, and
/// the Selected box saying what a clicked object is. Laid out as the Spyro 2 tab. Objects are changed, added and taken out
/// here and Create BIN makes a playable game (MainWindow.YearOfTheDragonEdit.cs); the ground is looked at only. A level that
/// can't be shown says so in a window, in plain words.</summary>
public partial class MainWindow
{
    /// <summary>Tests: the Year of the Dragon game to show without a disc.</summary>
    internal static Func<IYotdSource?>? YotdSourceForTesting;
    /// <summary>Tests: what Open Year of the Dragon Disc… does instead of the file picker.</summary>
    internal static Func<Task>? YotdDiscPickerForTesting;
    /// <summary>Tests: answers a notice instead of the window (heading, text, buttons → the index pressed); every notice is
    /// also listed in <see cref="YotdNoticesForTesting"/>.</summary>
    internal static Func<string, string, IReadOnlyList<string>, int>? YotdNoticeAnswerForTesting;
    internal static List<string> YotdNoticesForTesting { get; } = [];

    private Control? _yotdRoot;
    private Button? _gameTabYotd;
    private readonly EditorViewport _yotdViewport = new() { Name = "YotdViewport" };
    private StackPanel? _yotdNavigatorRows, _yotdSelectedLines, _yotdGroundPanel, _yotdObjectsPanel, _yotdLookPanel, _yotdLinksPanel, _yotdGamePanel;
    private TextBox? _yotdNavigatorFilter, _yotdSearchBox;
    private readonly TextBlock _yotdStatus = new() { Name = "YotdStatus" };
    private readonly TextBlock _yotdLevelTitle = new() { Name = "YotdLevelTitle" };
    private IYotdSource? _yotdSource;
    private YotdAreaRow? _yotdArea;
    private YotdAreaShown? _yotdShown;
    private List<Moby> _yotdMarkers = [];
    private ListBox? _yotdObjectList;
    private CancellationTokenSource? _yotdLoading, _yotdSkyLoading;
    private TabControl? _yotdTabs;
    private ToggleButton? _yotdViewFly;

    internal YotdAreaRow? YotdAreaForTesting => _yotdArea;
    internal YotdAreaShown? YotdShownForTesting => _yotdShown;

    /// <summary>The window's third game tab.</summary>
    private Button YotdGameTab()
    {
        _gameTabYotd = GameTab("Spyro: Year of the Dragon", "GameTabYotd", EditorGame.YearOfTheDragon);
        ToolTip.SetTip(_gameTabYotd, "Year of the Dragon's levels and their sub-areas, from your Year of the Dragon disc, laid out the same way. Move, add and take out objects, then Create BIN makes a playable game.");
        return _gameTabYotd;
    }

    /// <summary>Shows or hides the Year of the Dragon panel (built the first time it is shown).</summary>
    private void ShowYotdPanel(bool show)
    {
        if (show && _yotdRoot == null && _gameHost != null)
        {
            _yotdRoot = BuildYotdLayout();
            _gameHost.Children.Add(_yotdRoot);
        }
        if (_yotdRoot != null) _yotdRoot.IsVisible = show;
        if (show) OpenYotdSource();
    }

    // ---------------------------------------------------------------------------------------------------------------
    // The panel: Spyro the Dragon's shell (MainWindow.GameShell.cs) with Year of the Dragon's levels, commands and tabs.

    private ShellCommandSearch? _yotdSearch;
    private readonly Dictionary<string, bool> _yotdNavigatorOpen = [];
    private Button? _yotdViewAction, _yotdCheckBadge;
    private TextBlock? _yotdCheckBadgeText;
    private readonly TextBlock _yotdDiscText = new() { Name = "YotdDiscText" };
    private readonly TextBlock _yotdLevelLine = new() { Name = "YotdLevelLine" };
    private Action? _yotdSelectedFolded;
    /// <summary>What stops Create BIN, as last checked (null: not checked since the last change).</summary>
    private IReadOnlyList<string>? _yotdCheckProblems;

    private Control BuildYotdLayout()
    {
        ConnectYotdDisc();
        _yotdViewport.PlainLabels = true;
        // The ground in a few large batches, as the Spyro 2 tab draws Spyro 2's (EditorViewport.TerrainBatch.cs).
        _yotdViewport.BatchAuthoredTerrain = true;
        _yotdViewport.ObjectHint = "Click an object to select it  ·  drag to move  ·  Delete removes  ·  ⌘C ⌘V copies  ·  ⌘Z undoes";
        _yotdViewport.EmptyHeading = "Spyro: Year of the Dragon";
        _yotdViewport.EmptyMessage = "Choose a level in Your game on the left.";
        _yotdViewport.SelectionChanged += (_, e) => Avalonia.Threading.Dispatcher.UIThread.Post(() => { if (e.Terrain != null) ShowYotdTile(e.Terrain); else ShowYotdSelection(e.Moby); });
        // Objects: drag, turn, Delete, copy and paste, undo (MainWindow.YearOfTheDragonEdit.cs). The ground is looked at only.
        _yotdViewport.MobyMoveRequested += (_, e) => MoveYotdObject(e.Moby, e.Dx, e.Dy, e.Dz);
        _yotdViewport.MobyRotateRequested += (_, e) => TurnYotdObject(e.Moby, e.YawByte);
        _yotdViewport.ObjectRemoveRequested += (_, _) => { if (YotdRow(_yotdViewport.SelectedMoby) is { } row) RemoveYotdObject(row); };
        _yotdViewport.ObjectCopyRequested += (_, _) =>
        {
            if (YotdRow(_yotdViewport.SelectedMoby) is { } row && row.Index != YotdStartMarker) { _yotdClipboard = row; _yotdStatus.Text = $"Copied {row.Name}: ⌘V puts a copy beside it."; }
        };
        _yotdViewport.ObjectPasteRequested += (_, _) =>
        {
            if (_yotdClipboard is { } row && _yotdRows.Contains(row)) CopyYotdObject(row);
            else if (_yotdClipboard != null) _yotdStatus.Text = "Copy an object of this area first (⌘C).";
        };
        _yotdViewport.UndoRequested += (_, _) => UndoYotdChange();

        // Add Object… and Undo live on the Objects tab (as Spyro the Dragon's), made once and kept as the tab is redrawn.
        var addObject = _yotdAddObjectButton = NewAsyncButton("Add Object…", ShowYotdAddObjectAsync); addObject.Name = "YotdAddObjectButton";
        StyleModernPrimaryButton(addObject, ModernGreen);
        addObject.HorizontalAlignment = HorizontalAlignment.Stretch;
        ToolTip.SetTip(addObject, "Add an object: a copy of one of this area's, a kind from the level's other areas or other levels that this area can show, or one of Spyro the Dragon's or Spyro 2's.");
        var undo = _yotdUndoButton = NewButton("Undo", UndoYotdChange); undo.Name = "YotdUndoButton";
        StyleModernSecondaryButton(undo);
        undo.HorizontalAlignment = HorizontalAlignment.Stretch;
        ToolTip.SetTip(undo, "Take back the last change (⌘Z).");

        Control toolbar = BuildYotdToolbar();
        Control navigator = BuildYotdNavigator();
        Control sidebar = BuildYotdSidebar();
        RefreshYotdActions();
        var details = NewAsyncButton("Details", () => ShowShellStatusDetailsAsync(StatusDetailsText(_yotdStatus)));
        details.Name = "YotdStatusDetails";
        return ShellRoot("YotdLayout", toolbar, null, ShellBody(navigator, _yotdViewport, null, sidebar), ShellStatusBar(_yotdStatus, MakeYotdShowGameButton(), details));
    }

    /// <summary>Create ▾ on the Year of the Dragon tab: the three tabs' shared list (<see cref="ShellMenuWords.Create"/>); what
    /// Year of the Dragon can't make greyed, saying why.</summary>
    private ToolbarAction[] YotdCreateActions() => ShellMenu(ShellMenuWords.Create, label => label switch
    {
        ShellMenuWords.NewLevel => ShellEntry.Greyed("Year of the Dragon's list of levels is fixed: a new level goes in one of its levels' places (Start Blank in Current Level…, Random Level…, New Level from Spyro the Dragon…) or comes with a homeworld of its own (New World…)."),
        ShellMenuWords.RandomLevel => (Func<Task>)NewYotdGroundAsync,
        ShellMenuWords.RandomHomeworld => (Func<Task>)YotdRandomHomeworldAsync,
        ShellMenuWords.RandomGame => (Func<Task>)YotdRandomGameAsync,
        ShellMenuWords.RandomObjects => (Func<Task>)YotdRandomObjectsAsync,
        ShellMenuWords.NewWorld => (Func<Task>)YotdExtraHomeworldAsync,
        ShellMenuWords.FromSpyro1 => (Func<Task>)YotdGuarded("New Level from Spyro the Dragon", YotdFromSpyro1Async),
        ShellMenuWords.FromSpyro2 => ShellEntry.Greyed("Not on Year of the Dragon yet: a Spyro 2 level's ground can't come across yet (its textures don't). Random Level… in one of Spyro 2's looks comes closest."),
        ShellMenuWords.FromYotd => ShellEntry.Greyed(ShellMenuWords.OwnLevels("Year of the Dragon")),
        _ => throw new InvalidOperationException("Year of the Dragon's Create has no entry " + label),
    });

    /// <summary>☰ on the Year of the Dragon tab: the three tabs' shared list (<see cref="ShellMenuWords.Project"/>).</summary>
    private ToolbarAction[] YotdProjectActions() => ShellMenu(ShellMenuWords.Project, label => label switch
    {
        ShellMenuWords.OpenGame => (Func<Task>)ChooseYotdDiscAsync,
        ShellMenuWords.SaveLevel => (Func<Task>)(() => { if (SaveYotdEdits()) _yotdStatus.Text = "Your Year of the Dragon changes are saved."; return Task.CompletedTask; }),
        ShellMenuWords.UndoLastChange => (Func<Task>)(() => { UndoYotdChange(); return Task.CompletedTask; }),
        ShellMenuWords.OpenCreatedLevel => ShellEntry.Greyed("Year of the Dragon has no created levels: every level you make stands in one of the game's own places, so open it in Your game."),
        ShellMenuWords.CopyProjectIn => (Func<Task>)ProjectCommandOn(_yotdStatus, CopyProjectInAsync),
        ShellMenuWords.StartBlank => (Func<Task>)YotdGuarded("Start Blank", YotdStartBlankAsync),
        ShellMenuWords.FillIn => (Func<Task>)YotdGuarded("Fill In", YotdFillInAsync),
        ShellMenuWords.RestoreBeforeClear => (Func<Task>)YotdRestoreBeforeClearAsync,
        ShellMenuWords.FreeSaveRows => ShellEntry.Greyed("Not needed on Year of the Dragon: an object you delete keeps its own record (the game marks it gone), so there are no save rows to give back."),
        ShellMenuWords.CheckExport => (Func<Task>)YotdGuarded("Check for Export Issues…", () => CheckYotdAsync(show: true)),
        ShellMenuWords.LeftOut => (Func<Task>)ShowYotdLeftOutAsync,
        ShellMenuWords.CrossoverHatchling => ShellEntry.Greyed("Year of the Dragon uses the hatchling already assigned to each of its eggs."),
        ShellMenuWords.ShowGameFile => (Func<Task>)(() => { ShowYotdGame(); return Task.CompletedTask; }),
        ShellMenuWords.CreatedGamesFolder => (Func<Task>)ProjectCommandOn(_yotdStatus, ChooseCreatedGamesFolderAsync),
        ShellMenuWords.ClearProject => (Func<Task>)ProjectCommandOn(_yotdStatus, ClearEntireProjectAsync),
        ShellMenuWords.DarkMode => (Func<Task>)ProjectCommandOn(_yotdStatus, SwitchDarkModeAsync),
        ShellMenuWords.ProjectData => (Func<Task>)ProjectCommandOn(_yotdStatus, ShowProjectDataAsync),
        ShellMenuWords.CheckUpdates => (Func<Task>)ShowUpdatesAsync,
        ShellMenuWords.Diagnostics => (Func<Task>)ShowDiagnosticsAsync,
        ShellMenuWords.Help => (Func<Task>)ShowHelpAsync,
        _ => throw new InvalidOperationException("Year of the Dragon's ☰ has no entry " + label),
    });

    /// <summary>A command of this tab that says what went wrong in a window instead of failing unseen.</summary>
    private Func<Task> YotdGuarded(string what, Func<Task> run) => async () =>
    {
        try { await run(); }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            EditorDiagnostics.RecordException($"running the Year of the Dragon '{what}' command", e);
            await ShowYotdNoticeAsync($"{what.TrimEnd('…')} could not finish", e.Message);
        }
    };

    private Control BuildYotdToolbar()
    {
        Control search = BuildShellCommandSearch("YotdSearchBox", "YotdSearchResults", YotdCommands, RunYotdCommandAsync,
            () => _editorGame == EditorGame.YearOfTheDragon, out var parts);
        _yotdSearch = parts;
        ToolTip.SetTip(parts.Box, "Type what you want to do, a level's name or an object's (a random level, Sunny Villa, Gem…) and press Enter.");

        var actions = ShellTopBarActions();
        var create = BuildYotdCreateMenu();
        var save = _yotdSaveButton = NewButton("Save", () => { if (SaveYotdEdits()) _yotdStatus.Text = "Your Year of the Dragon changes are saved."; }); save.Name = "YotdSaveButton";
        StyleModernToolbarButton(save, 64);
        var bin = _yotdCreateBinButton = NewAsyncButton("Create BIN", CreateYotdBinAsync); bin.Name = "YotdCreateBinButton";
        StyleModernPrimaryButton(bin, ModernBlue, 110);
        ToolTip.SetTip(bin, "Make a playable Year of the Dragon game (BIN/CUE) from your disc with your changes. Your disc is not changed.");
        var badge = _yotdCheckBadge = ShellCheckBadge("YotdCheckBadge", "YotdCheckBadgeText", out var badgeText);
        _yotdCheckBadgeText = badgeText;
        badge.Click += async (_, _) => await YotdGuarded("Check for Export Issues…", () => CheckYotdAsync(show: true))();
        ShowShellCheck(badgeText, badge, _yotdCheckProblems);
        var menu = BuildActionMenu("☰", "YotdMenu", YotdProjectActions());
        menu.Content = "☰"; menu.MinWidth = 44; menu.MinHeight = 34; menu.Margin = new Thickness(0);
        ToolTip.SetTip(menu, "Your Year of the Dragon disc, saving, undo, the export check, the game you made, updates and help.");
        actions.Children.Add(create); actions.Children.Add(save); actions.Children.Add(bin); actions.Children.Add(badge); actions.Children.Add(menu);

        Control view = ShellViewControls(_yotdViewport, "Yotd", out _, out var fly, out var viewAction);
        _yotdViewFly = fly; _yotdViewAction = viewAction;
        StyleShellDiscText(_yotdDiscText);
        ShowShellDisc(_yotdDiscText, null, "No Year of the Dragon disc opened yet");
        return ShellTopBar(ShellBrandTitle("Year of the Dragon", "SPYRO 3 · LEVEL EDITOR", Color.FromRgb(196, 96, 40)), 232, search, actions, view, _yotdDiscText);
    }

    /// <summary>What Find any command finds on this tab: Create's and ☰'s entries, the tabs' cards, every level and sub-area,
    /// and the open area's objects.</summary>
    private List<EditorCommand> YotdCommands(string text)
    {
        List<EditorCommand> all = [];
        async Task Refuse(string what, string why) => await ShowYotdNoticeAsync(what, why);
        all.AddRange(ShellMenuCommands(YotdCreateActions(), "Create", Refuse));
        all.AddRange(ShellMenuCommands(YotdProjectActions(), "☰ menu", Refuse));
        all.Add(new("Create BIN", "Top bar · play the game you made", CreateYotdBinAsync));
        all.Add(new("Add Object…", "Objects tab · gems eggs enemies, other games' objects", YotdGuarded("Add Object…", ShowYotdAddObjectAsync)));
        Control? In(StackPanel? panel, string name) => panel?.Children.OfType<Control>().FirstOrDefault(c => c.Name == name) ?? panel;
        all.Add(ShellPlace("Music", "Look", _yotdTabs, 2, () => In(_yotdLookPanel, "YotdCard" + ShellTitleKey("Music")), "song track"));
        all.Add(ShellPlace("Sky", "Look", _yotdTabs, 2, () => In(_yotdLookPanel, "YotdCard" + ShellTitleKey("Sky")), "skybox"));
        all.Add(ShellPlace("This level's areas", "Links", _yotdTabs, 3, () => In(_yotdLinksPanel, "YotdCardAreas"), "sub-areas challenge race"));
        all.Add(ShellPlace(PlayAsTitle, "Game", _yotdTabs, 4, () => In(_yotdGamePanel, "YotdCardPlayAs"), "hunter ripto spyro character bow cheetah scepter lightning"));
        all.Add(ShellPlace("Export check", "Game", _yotdTabs, 4, () => In(_yotdGamePanel, "YotdExportCheck"), "problems fix"));
        if (_yotdSource != null)
            foreach (var area in _yotdSource.Areas)
            {
                var a = area;
                all.Add(new("Open " + area.FullName, "Your game · " + area.Homeworld, () => OpenYotdAreaAsync(a)));
            }
        foreach (var group in _yotdMarkers.Where(m => !string.IsNullOrEmpty(m.Label)).GroupBy(m => m.Label))
        {
            var found = group.ToList();
            all.Add(new(group.Key, $"In {_yotdArea?.FullName} · {(found.Count == 1 ? "1 object" : $"{found.Count} objects")}", () =>
            {
                _yotdViewport.FocusMobys(found); ShowYotdSelection(found[0]);
                _yotdStatus.Text = $"{found.Count} found: {found[0].Label}{(found.Count > 1 ? " and more" : "")}.";
                return Task.CompletedTask;
            }));
        }
        return MatchShellCommands(all, text);
    }

    private async Task RunYotdCommandAsync(EditorCommand? command, string text)
    {
        if (command == null) { RunYotdSearch(text); return; }
        if (_yotdSearch != null) CloseShellCommandSearch(_yotdSearch);
        _yotdViewport.Focus();
        try { await command.Run(); }
        catch (Exception ex)
        {
            EditorDiagnostics.RecordException(command.Title, ex);
            _yotdStatus.Text = $"Could not complete {command.Title}: {ex.Message}";
        }
    }

    private Control BuildYotdNavigator()
    {
        _yotdNavigatorRows = new StackPanel { Name = "YotdNavigatorRows", Spacing = 1 };
        _yotdNavigatorFilter = ShellNavigatorFilter("YotdNavigatorFilter");
        _yotdNavigatorFilter.TextChanged += (_, _) => RefreshYotdNavigator();
        return ShellNavigatorFrame("YotdNavigator", _yotdNavigatorFilter, _yotdNavigatorRows);
    }

    /// <summary>The four homeworlds, each with its levels in the game's order, each level's sub-areas under it (folding as
    /// Spyro the Dragon's worlds; each tagged with its kind and whether it has your changes or a new ground).</summary>
    private void RefreshYotdNavigator()
    {
        if (_yotdNavigatorRows == null) return;
        if (_yotdSource == null)
        {
            _yotdNavigatorRows.Children.Clear();
            _yotdNavigatorRows.Children.Add(TerrainNote().With("Open your Spyro: Year of the Dragon disc (☰ › Open Game…) to see its homeworlds and levels here."));
            var open = NewAsyncButton("Open Year of the Dragon Disc…", ChooseYotdDiscAsync);
            open.Name = "YotdOpenDiscButton";
            StyleModernSecondaryButton(open);
            _yotdNavigatorRows.Children.Add(open);
            return;
        }
        var gameNames = YearOfTheDragonNewWorld.GameNames(_yotdEdits);
        var worlds = _yotdSource.Areas.GroupBy(a => a.Homeworld).Select((world, i) => new ShellWorld(i.ToString(), world.Key, [.. world.Select(area =>
        {
            bool current = _yotdArea?.Key == area.Key;
            var edits = _yotdEdits.Find(area.Level, area.Area);
            bool look = area.Main && _yotdEdits.LookOf(area.Level) is { IsEmpty: false };
            string tag = string.Join(" · ", new[]
            {
                edits is { NewGround: not null } ? NewGroundTag(area.Main ? gameNames[area.Level] : area.Name, area.Name) : edits != null || look ? "edited" : null,
                area.Main && area.Kind != "level" ? area.Kind : null,
            }.Where(t => t != null));
            string tip = area.Main ? $"{area.Name}: {area.Kind} of {area.Homeworld}, played as {area.Player}."
                : $"{area.LevelName}'s {area.Name.ToLowerInvariant()}: a part of the level the game loads in its place (a character's challenge, a skateboard park, a race…).";
            // A sub-area shows with its level when the level's name matches the filter.
            return new ShellLevelRow($"YotdNavigatorArea_{area.Level}_{area.Area}", area.Main ? area.Name : "↳ " + area.Name, tag, current, tip,
                () => OpenYotdAreaAsync(area), Sub: !area.Main, Match: area.LevelName);
        })])).ToList();
        FillShellNavigator(_yotdNavigatorRows, "Yotd", worlds, _yotdNavigatorFilter?.Text?.Trim() ?? "", _yotdNavigatorOpen, RefreshYotdNavigator);
    }

    private Control BuildYotdSidebar()
    {
        _yotdGemLine = new TextBlock { Name = "YotdGemLine", IsVisible = false };
        StyleShellHeaderLine(_yotdGemLine, treasure: true);
        StyleShellHeaderLine(_yotdLevelLine, treasure: false);
        _yotdLevelLine.Foreground = new SolidColorBrush(ModernMutedInk);
        _yotdLevelTitle.PropertyChanged += (_, e) => { if (e.Property == TextBlock.TextProperty) _yotdLevelTitle.IsVisible = !string.IsNullOrEmpty(_yotdLevelTitle.Text); };
        _yotdLevelTitle.IsVisible = false;
        var header = ShellLevelHeader(_yotdLevelTitle, _yotdGemLine, _yotdLevelLine);

        _yotdSelectedLines = new StackPanel { Name = "YotdSelectedLines", Spacing = 6 };
        var selected = ShellSelectedFrame("YotdSelectedBox", "YotdSelectedBoxFold", _yotdSelectedLines,
            () => YotdRow(_yotdViewport.SelectedMoby)?.Name ?? "nothing", out var folded);
        _yotdSelectedFolded = folded;
        ShowYotdSelection(null);

        _yotdGroundPanel = new StackPanel { Name = "YotdGroundPanel", Spacing = 12, Margin = new Thickness(0, 10, 0, 0) };
        _yotdObjectsPanel = new StackPanel { Name = "YotdObjectsPanel", Spacing = 12, Margin = new Thickness(0, 10, 0, 0) };
        _yotdLookPanel = new StackPanel { Name = "YotdLookPanel", Spacing = 8 };
        _yotdLinksPanel = new StackPanel { Name = "YotdLinksPanel", Spacing = 12, Margin = new Thickness(0, 10, 0, 0) };
        _yotdGamePanel = new StackPanel { Name = "YotdGamePanel", Spacing = 8 };
        var tabs = _yotdTabs = ShellTabControl("YotdWorkspaceTabs");
        tabs.ItemsSource = new[]
        {
            Tab("Ground", _yotdGroundPanel), Tab("Objects", _yotdObjectsPanel), Tab("Look", _yotdLookPanel),
            Tab("Links", _yotdLinksPanel), Tab("Game", _yotdGamePanel),
        };
        tabs.SelectedIndex = 1;
        // The Ground tab turns the view to the ground (click a face to see it); the others to objects.
        tabs.SelectionChanged += (_, _) => _yotdViewport.TerrainFocusMode = tabs.SelectedIndex == 0;
        RefreshYotdPanels();
        return ShellSidebar(header, selected, tabs);

        static TabItem Tab(string name, Control content)
        {
            var tab = NewModernWorkspaceTab(name, content);
            tab.Name = "YotdTab" + name;
            return tab;
        }
    }

    /// <summary>The side panel's header: the open area's name (YotdLevelTitle), the level's gems (YotdGemLine), what it is.</summary>
    private void RefreshYotdHeader()
    {
        if (_yotdArea is not { } area || _yotdShown is not { } shown)
        {
            _yotdLevelLine.Text = _yotdSource == null ? "Open your Year of the Dragon disc to see its levels." : "Choose a level in Your game on the left.";
            return;
        }
        _yotdLevelLine.Text = (area.Main ? $"{char.ToUpperInvariant(area.Kind[0])}{area.Kind[1..]} of {area.Homeworld}, played as {area.Player}" : $"Sub-area of {area.LevelName}") +
            $" · {shown.Scene.Surfaces.Count:N0} faces · {_yotdRows.Count(r => !r.Removed && r.Index != YotdStartMarker):N0} objects" +
            (CurrentYotdEdits() is { } edits ? edits.NewGround != null ? " · new ground" : " · your changes" : "");
    }

    /// <summary>The five tabs' contents for the open area, in Spyro the Dragon's cards (what this game can't do yet greyed,
    /// saying why).</summary>
    private void RefreshYotdPanels()
    {
        if (_yotdGroundPanel == null || _yotdObjectsPanel == null || _yotdLookPanel == null || _yotdLinksPanel == null || _yotdGamePanel == null) return;
        foreach (var p in new[] { _yotdGroundPanel, _yotdObjectsPanel, _yotdLookPanel, _yotdLinksPanel, _yotdGamePanel }) p.Children.Clear();
        var shown = _yotdShown;
        var area = _yotdArea;
        RefreshYotdHeader();
        static T Named<T>(T card, string name) where T : Control { card.Name = name; return card; }
        const string GroundNotYet = "Year of the Dragon's ground can't be reshaped or painted here yet: give a level's main area a whole new ground with Random Level Here… instead.";

        // Ground.
        var about = new StackPanel();
        if (shown == null) about.Children.Add(Spyro2Line("Open a level in Your game to see its ground.", true));
        else
        {
            about.Children.Add(Spyro2Line($"{shown.Scene.Surfaces.Count:N0} faces in {shown.Scene.Surfaces.Where(s => s.Material != null).Select(s => s.Material!.TextureId).Distinct().Count():N0} textures, " +
                $"{shown.Scene.FarMeshes?.Count ?? 0:N0} distant meshes."));
            var kinds = shown.Scene.Surfaces.Where(s => s.Kind != null).GroupBy(s => YotdGroundWords(s.Kind!)).Select(g => $"{g.Count():N0} {g.Key}").ToList();
            about.Children.Add(Spyro2Line(kinds.Count == 0 ? "No water, lava or sinking ground." : "Shown as: " + string.Join(", ", kinds) + ".", true));
            about.Children.Add(Spyro2Line("Click a face of the ground to see it in the Selected box.", true));
        }
        _yotdGroundPanel.Children.Add(Named(TerrainCard("This level's ground", about), "YotdCardGround"));
        var fresh = new StackPanel();
        fresh.Children.Add(TerrainNote().With("Make a level's main area anew: a random level's ground or one of Spyro the Dragon's levels', made in its place with its doorways; its own objects are placed again over it. Put Back Its Own Ground undoes it."));
        fresh.Children.Add(ShellCardButton(NewAsyncButton("Random Level Here…", YotdGuarded("Random Level Here…", NewYotdGroundAsync)), "YotdNewGroundRandom",
            "A random level made in the open level's place (the same window as Spyro the Dragon's Random Level…)."));
        fresh.Children.Add(ShellCardButton(NewAsyncButton("Ground from Spyro the Dragon…", YotdGuarded("New Level from Spyro the Dragon", YotdFromSpyro1Async)), "YotdNewGroundSpyro1",
            "One of Spyro the Dragon's levels as this level's ground, with a doorway into each sub-area (needs your Spyro the Dragon disc)."));
        var back = ShellCardButton(NewAsyncButton("Put Back Its Own Ground", YotdGuarded("Put Back Its Own Ground", PutBackYotdGroundAsync)), "YotdNewGroundPutBack", "The level's own ground again, as the game has it.");
        back.IsEnabled = area != null && _yotdEdits.Find(area.Level, 0)?.NewGround != null;
        fresh.Children.Add(back);
        _yotdGroundPanel.Children.Add(Named(TerrainCard("New ground", fresh), "YotdCardNewGround"));
        foreach (var (title, key) in new[] { ("Tiles", "Tiles"), ("Brush", "Brush"), ("Paint", "Paint") })
            _yotdGroundPanel.Children.Add(ShellNotYet(title, GroundNotYet, "YotdNotYet" + key));

        // Objects.
        var add = new StackPanel();
        if (_yotdAddObjectButton != null) add.Children.Add(Detach(_yotdAddObjectButton));
        add.Children.Add(TerrainNote().With(_yotdSource == null ? "Open your Year of the Dragon disc to add objects."
            : "A copy of one of this area's, a kind from the level's other areas or other levels, or one of Spyro the Dragon's or Spyro 2's objects; collectibles too."));
        _yotdObjectsPanel.Children.Add(Named(TerrainCard("Add to this level", add), "YotdCardAdd"));
        var random = new StackPanel();
        random.Children.Add(TerrainNote().With("Place the level's own gems, baskets, vases, eggs, creatures and people afresh, the way Year of the Dragon's levels place them. Objects from this game or all three."));
        var scatter = ShellCardButton(NewAsyncButton("Random Objects…", YotdGuarded("Random Objects…", YotdRandomObjectsAsync)), "YotdRandomObjects", "Place this level's objects afresh.");
        scatter.IsEnabled = _yotdSource != null && shown != null;
        random.Children.Add(scatter);
        _yotdObjectsPanel.Children.Add(Named(TerrainCard("Random objects", random), "YotdCardRandom"));
        var changes = new StackPanel();
        changes.Children.Add(TerrainNote().With("Every change can be taken back, one at a time (⌘Z in the view)."));
        if (_yotdUndoButton != null) changes.Children.Add(Detach(_yotdUndoButton));
        _yotdObjectsPanel.Children.Add(Named(TerrainCard("Your changes", changes), "YotdCardChanges"));
        RefreshYotdGemLine();
        AddYotdObjectBrowser(_yotdObjectsPanel, shown);

        // Look.
        _yotdLookPanel.Children.Add(ModernSectionHeading("This level"));
        _yotdLookPanel.Children.Add(ShellTabNote("How this level looks and sounds. Kept in your project as soon as you change it; Create BIN puts it in the game."));
        if (area != null)
        {
            var look = new StackPanel();
            // Look › Music and Look › Sky (MainWindow.YearOfTheDragonLook.cs).
            AddYotdLookControls(look, area);
            foreach (var card in ShellCards(look, null, disclosures: true, expanded: ["Music"]))
                _yotdLookPanel.Children.Add(Named(card, "YotdCard" + ShellCardKey(card)));
            _yotdLookPanel.Children.Add(ShellNotYet("Level name", "Not on Year of the Dragon yet: the names are kept as the game has them.", "YotdNotYetName"));
            _yotdLookPanel.Children.Add(ShellNotYet("This level's colours", "Not on Year of the Dragon yet: its creatures keep the game's colours.", "YotdNotYetColours"));
            _yotdLookPanel.Children.Add(ShellNotYet("Fly-in", "Spyro the Dragon's and Spyro 2's tabs only for now.", "YotdNotYetFlyIn"));
            var detail = new StackPanel { Spacing = 4 };
            detail.Children.Add(Spyro2Line(area.Main ? $"{area.Name}: {area.Kind} of {area.Homeworld}, played as {area.Player}."
                : $"{area.Name} of {area.LevelName} ({area.Homeworld}): a part of the level the game loads in its place. It uses {area.LevelName}'s pictures, ground kinds and sky."));
            if (shown != null)
            {
                detail.Children.Add(Spyro2Line(shown.Summary, true));
                detail.Children.Add(Spyro2Line(shown.Sky is { } sky ? $"Sky colour #{sky.R:X2}{sky.G:X2}{sky.B:X2}; the sky itself shows behind the level in the Game Camera view." : "No sky found.", true));
            }
            _yotdLookPanel.Children.Add(ShellDisclosure("Level details", detail, false, "YotdCardDetails"));
        }
        else _yotdLookPanel.Children.Add(Spyro2Line("Open a level to see how it looks.", true));

        // Links: the level's areas (the main area and the sub-areas the game loads in its place), then the whole game.
        var areasCard = new StackPanel();
        if (area == null || _yotdSource == null) areasCard.Children.Add(TerrainNote().With("Open a level to see its areas."));
        else
        {
            var areas = _yotdSource.Areas.Where(a => a.Level == area.Level).ToList();
            areasCard.Children.Add(TerrainNote().With(areas.Count == 1 ? $"{area.LevelName} has no sub-areas: everything happens in its one area."
                : $"{area.LevelName} has {areas.Count - 1} sub-area{(areas.Count == 2 ? "" : "s")}, each loaded in place of the main area when Spyro (or a friend) goes there."));
            foreach (var a in areas)
            {
                var go = ShellCardButton(NewAsyncButton(a.Main ? $"{a.LevelName} (main area)" : a.Name, () => OpenYotdAreaAsync(a)), $"YotdLinksArea_{a.Area}", a.Key == area.Key ? "Open now." : $"Open {a.FullName}.");
                go.IsEnabled = a.Key != area.Key;
                areasCard.Children.Add(go);
            }
        }
        _yotdLinksPanel.Children.Add(Named(TerrainCard("This level's areas", areasCard), "YotdCardAreas"));
        var whole = new StackPanel();
        whole.Children.Add(TerrainNote().With("Year of the Dragon's homeworlds lead to their levels as the game has them; a homeworld of your own joins them."));
        whole.Children.Add(ShellCardButton(NewAsyncButton("Extra Homeworld…", YotdGuarded("Extra Homeworld…", YotdExtraHomeworldAsync)), "YotdLinksExtraHomeworld", "A homeworld of your own (not finished: its doorways still load the levels it was copied from)."));
        whole.Children.Add(ShellGreyedButton("Level Links…", "YotdLinksLevelLinks", "Spyro the Dragon only for now: Year of the Dragon's doorways keep the links the game has (a random homeworld keeps a doorway for each of its levels)."));
        _yotdLinksPanel.Children.Add(Named(TerrainCard("The whole game", whole), "YotdCardWhole"));

        // Game.
        _yotdGamePanel.Children.Add(ModernSectionHeading("The whole game"));
        _yotdGamePanel.Children.Add(ShellTabNote("For every level of the Year of the Dragon game you create. Create BIN makes a playable copy of your disc with your changes (the game's code, which it checks for changes, is kept exactly)."));
        if (_yotdSource == null) _yotdGamePanel.Children.Add(Spyro2Line("Open your Year of the Dragon disc to see the game.", true));
        else
        {
            var mains = _yotdSource.Areas.Where(a => a.Main).ToList();
            _yotdGamePanel.Children.Add(Spyro2Line($"{mains.Count} levels in {mains.Select(a => a.Homeworld).Distinct().Count()} homeworlds, with {_yotdSource.Areas.Count - mains.Count} sub-areas."));
            _yotdGamePanel.Children.Add(Spyro2Line(_yotdSource.Disc is { } disc ? "Disc: " + disc.ImagePath : "A made-up game (tests).", true));
        }
        if (_yotdSource != null) _yotdGamePanel.Children.Add(BuildYotdPlayAsCard());
        var game = new StackPanel { Spacing = 8 };
        game.Children.Add(TerrainNote().With("Levels made anew from one seed (new grounds where proven, objects re-laid elsewhere), checked so the game can still be finished; its window also brings in Spyro the Dragon's dragons and Spyro 2's orbs."));
        game.Children.Add(ShellCardButton(NewAsyncButton("Random Game…", YotdGuarded("Random Game…", YotdRandomGameAsync)), "YotdGameRandomGame", "Make Year of the Dragon's levels anew from one seed."));
        game.Children.Add(ShellCardButton(NewAsyncButton("PocketStation…", PocketStationAsync), "YotdGamePocketStation", "Transfer saved dragonfly eggs and hatch them in the nursery."));
        _yotdGamePanel.Children.Add(ShellDisclosure("Random Game", game, false, "YotdCardRandomGame"));
        _yotdGamePanel.Children.Add(ShellNotYet("Spyro's colours", "Not on Year of the Dragon yet (Spyro the Dragon's and Spyro 2's tabs have it).", "YotdNotYetSpyroColours"));
        _yotdGamePanel.Children.Add(ShellNotYet("Spyro's moves", "Year of the Dragon has its own moves; these options change Spyro the Dragon's.", "YotdNotYetMoves"));
        _yotdGamePanel.Children.Add(ShellNotYet("Fly Anywhere", "Spyro the Dragon only for now.", "YotdNotYetFly"));
        _yotdGamePanel.Children.Add(ShellNotYet("Play as Crash", "Spyro the Dragon only for now.", "YotdNotYetCrash"));
        _yotdGamePanel.Children.Add(ShellNotYet("Memory (2 MB or 8 MB)", "Spyro the Dragon only for now: Create BIN checks that each Year of the Dragon level fits the PlayStation's own 2 MB.", "YotdNotYetMemory"));
        var before = ModernSectionHeading("Before you play");
        before.Margin = new Thickness(0, 12, 0, 0);
        _yotdGamePanel.Children.Add(before);
        _yotdGamePanel.Children.Add(ShellExportCheckCard("YotdExportCheck", _yotdCheckProblems, YotdGuarded("Check Now", () => CheckYotdAsync(show: false))).Card);
        _yotdGamePanel.Children.Add(Spyro2Line("Spyro the Dragon's and Spyro 2's tabs are untouched: switch with the tabs at the top.", true));
    }

    /// <summary>Objects in this area: by kind and name, with a filter (as Spyro the Dragon's list), each row with its picture.</summary>
    private void AddYotdObjectBrowser(StackPanel panel, YotdAreaShown? shown)
    {
        var browser = new StackPanel { Spacing = 8 };
        browser.Children.Add(ModernSectionHeading("Objects in this level"));
        if (shown == null)
        {
            browser.Children.Add(Spyro2Line("Open a level to see its objects.", true));
            panel.Children.Add(browser);
            return;
        }
        var live = _yotdRows.Where(r => !r.Removed && r.Index != YotdStartMarker).ToList();
        var kinds = live.GroupBy(o => o.Kind).OrderByDescending(g => g.Count()).Select(g => $"{g.Count()} {g.Key}").ToList();
        int removed = _yotdRows.Count(r => r.Removed), added = _yotdRows.Count(r => r.AddedId != null);
        browser.Children.Add(Spyro2Line($"{live.Count:N0} objects: " + string.Join(", ", kinds) + "." +
            (added > 0 ? $" {added} added." : "") + (removed > 0 ? $" {removed} removed." : ""), true));
        string[] order = ["start", "gem", "egg", "container", "fodder", "enemy", "character", "portal", "other", "controller"];
        int Rank(string kind) => Array.IndexOf(order, kind) is int i and >= 0 ? i : order.Length;
        var items = _yotdRows.Select((o, i) => (Row: o, Marker: _yotdMarkers[i]))
            .OrderBy(p => Rank(p.Row.Kind)).ThenBy(p => p.Row.Name, StringComparer.OrdinalIgnoreCase).ThenBy(p => p.Row.Index)
            .Select(p => new YotdObjectListItem($"{p.Row.Name}  ({p.Row.Kind}){(p.Row.Removed ? "  — removed" : "")}", p.Row, p.Marker)).ToList();
        string[] kindNames = ["All objects", .. items.Select(i => i.Row.Kind).Distinct().OrderBy(Rank).Select(k => char.ToUpperInvariant(k[0]) + k[1..])];
        var kind = new ComboBox { Name = "YotdObjectKind", ItemsSource = kindNames, SelectedIndex = 0, MinHeight = 34, HorizontalAlignment = HorizontalAlignment.Stretch };
        var find = new TextBox { Name = "YotdObjectFind", PlaceholderText = "Find placed objects…", MinHeight = 34 };
        var filters = new Grid { ColumnDefinitions = { new ColumnDefinition(new GridLength(142)), new ColumnDefinition(GridLength.Star) }, ColumnSpacing = 8 };
        filters.Children.Add(kind);
        Grid.SetColumn(find, 1);
        filters.Children.Add(find);
        browser.Children.Add(filters);
        var list = _yotdObjectList = new ListBox
        {
            Name = "YotdObjectList",
            ItemsSource = items,
            ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<YotdObjectListItem>((item, _) => item == null ? new TextBlock() :
                ShellObjectRow(Spyro2PictureImage(YotdIcon(item.Marker), 22, keepPlace: true), item.Row.Name + (item.Row.Removed ? " · removed" : item.Row.AddedId != null ? " · added" : item.Row.TaskEgg || item.Row.Task != null ? " · new ground" : ""),
                    item.Row.Index == YotdStartMarker ? "Where Spyro begins" : $"{char.ToUpperInvariant(item.Row.Kind[0])}{item.Row.Kind[1..]} · class 0x{item.Row.Class:X3}" + (item.Row.Gems > 0 ? $" · {(item.Row.Kind == "gem" ? "worth" : "gives")} {item.Row.Gems}" : ""),
                    item.Marker.Color, item.Row.Removed)),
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
            if (list.SelectedItem is not YotdObjectListItem item) return;
            _yotdViewport.FocusMobys([item.Marker]);
            ShowYotdSelection(item.Marker);
        };
        browser.Children.Add(TerrainNote().With("Click an object (here or in the view) to select it; drag it in the view to move it. Each is drawn from its own model on your disc; a few unseen helpers (triggers, cameras) have a symbol."));
        browser.Children.Add(ShellListFrame(list));
        panel.Children.Add(browser);
    }

    /// <summary>Checks the game as Create BIN would (the badge and Game › Before you play say what it found); with
    /// <paramref name="show"/> the problems are listed in a window.</summary>
    internal async Task CheckYotdAsync(bool show)
    {
        if (_yotdSource == null)
        {
            await ShowYotdNoticeAsync("Check for Export Issues", "Open your Spyro: Year of the Dragon disc first (☰ › Open Game…).");
            return;
        }
        SaveYotdEdits();
        var source = _yotdSource;
        var edits = YotdEdits.FromJson(_yotdEdits.ToJson());
        edits.Discs = YotdOtherDiscs();
        _yotdStatus.Text = "Checking your Year of the Dragon changes…";
        var problems = await Task.Run(() => source.Check(edits));
        SetYotdCheck(problems);
        _yotdStatus.Text = problems.Count == 0 ? "Nothing stops Create BIN: your Year of the Dragon game is ready to make."
            : "Create BIN would stop: " + problems[0] + (problems.Count > 1 ? $" (and {problems.Count - 1} more)" : "");
        if (show && problems.Count > 0)
            await ShowYotdNoticeAsync("Create BIN needs a few changes first", string.Join("\n\n", problems.Take(8)) + (problems.Count > 8 ? $"\n\n…and {problems.Count - 8} more." : ""));
    }

    /// <summary>The check's result on the badge and in Game › Before you play (null: changed since).</summary>
    private void SetYotdCheck(IReadOnlyList<string>? problems)
    {
        if (problems == null && _yotdCheckProblems == null) return;
        _yotdCheckProblems = problems;
        if (_yotdCheckBadge != null && _yotdCheckBadgeText != null) ShowShellCheck(_yotdCheckBadgeText, _yotdCheckBadge, problems);
        if (_yotdGamePanel?.Children.OfType<Expander>().FirstOrDefault(c => c.Name == "YotdExportCheck") is { } old)
        {
            int at = _yotdGamePanel.Children.IndexOf(old);
            _yotdGamePanel.Children[at] = ShellExportCheckCard("YotdExportCheck", problems, YotdGuarded("Check Now", () => CheckYotdAsync(show: false))).Card;
        }
    }

    private static string YotdGroundWords(AuthoredSurfaceKind kind) =>
        kind == AuthoredSurfaceKind.Water || kind == AuthoredSurfaceKind.DeadlyWater ? "water" :
        kind == AuthoredSurfaceKind.Lava || kind == AuthoredSurfaceKind.DeadlyLava ? "lava" :
        kind == AuthoredSurfaceKind.Ooze || kind == AuthoredSurfaceKind.DeadlyOoze ? "ooze" :
        kind == AuthoredSurfaceKind.Supercharge ? "supercharge" : "special ground";

    /// <summary>The Selected box: the clicked object's picture, name, kind, class, place and heading.</summary>
    private void ShowYotdSelection(Moby? marker)
    {
        if (_yotdSelectedLines == null) return;
        _yotdSelectedLines.Children.Clear();
        _yotdSelectedFolded?.Invoke();
        if (_yotdViewAction != null) RefreshShellViewAction(_yotdViewAction, _yotdViewport);
        int at = marker == null ? -1 : _yotdMarkers.IndexOf(marker);
        if (at < 0 || _yotdShown == null || at >= _yotdRows.Count)
        {
            _yotdSelectedPicture = null; _yotdSelectedMarker = null;
            _yotdSelectedLines.Children.Add(new TextBlock { Text = "Nothing selected", FontSize = 15, FontWeight = FontWeight.SemiBold, Foreground = new SolidColorBrush(ModernInk) });
            _yotdSelectedLines.Children.Add(Spyro2Line("Click an object in the view (or in the Objects tab) to see what it is.", true));
            return;
        }
        var row = _yotdRows[at];
        _yotdSelectedMarker = marker;
        _yotdSelectedPicture = Spyro2PictureImage(YotdIcon(marker!), 48, "YotdSelectedPicture");
        _yotdSelectedLines.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 8,
            Children =
            {
                _yotdSelectedPicture,
                new TextBlock { Name = "YotdSelectedName", Text = row.Name, FontSize = 15, FontWeight = FontWeight.SemiBold, Foreground = new SolidColorBrush(ModernInk), VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap },
            }
        });
        string kind = char.ToUpperInvariant(row.Kind[0]) + row.Kind[1..];
        _yotdSelectedLines.Children.Add(Spyro2Line(row.Index == YotdStartMarker ? "Start" : $"{kind} · class 0x{row.Class:X3} · " + (row.TaskEgg ? "comes with the new ground" : row.Task != null ? "part of a new objective" : row.AddedId is int id ? $"added ({id})" : $"object {row.Index}") + (row.Gems > 0 ? $" · {(row.Kind == "gem" ? "worth" : "gives")} {row.Gems}" : ""), true));
        _yotdSelectedLines.Children.Add(Spyro2Line($"At {row.Position.X:0}, {row.Position.Y:0}, {row.Position.Z:0}; faces {Moby.YawByteToDegrees(row.Heading):0.#}°.", true));
        if (!row.Named) _yotdSelectedLines.Children.Add(Spyro2Line("The editor has no name for this kind yet: its picture is drawn from its own model on your disc.", true));
        AddYotdSelectionActions(row);
    }

    private void ShowYotdTile(TerrainPolygon tile)
    {
        if (_yotdSelectedLines == null || _yotdShown == null) return;
        _yotdSelectedLines.Children.Clear();
        _yotdSelectedPicture = null; _yotdSelectedMarker = null;
        _yotdSelectedLines.Children.Add(new TextBlock { Name = "YotdSelectedName", Text = "A face of the ground", FontSize = 15, FontWeight = FontWeight.SemiBold, Foreground = new SolidColorBrush(ModernInk) });
        if (tile.SectorIndex >= 0 && tile.SectorIndex < _yotdShown.Scene.Surfaces.Count)
        {
            var surface = _yotdShown.Scene.Surfaces[tile.SectorIndex];
            _yotdSelectedLines.Children.Add(Spyro2Line($"Piece {surface.Sector} of the level · texture {surface.Material?.TextureId} · {surface.Vertices.Length} corners" +
                (surface.Kind is { } k ? " · " + YotdGroundWords(k) : "") + (surface.TwoSided ? " · seen from both sides" : "") + ".", true));
        }
        _yotdSelectedLines.Children.Add(Spyro2Line("The ground is kept as the game has it: only objects change on this tab for now (a whole new ground: Create › Random Level…).", true));
    }

    // ---------------------------------------------------------------------------------------------------------------
    // The game and its areas.

    /// <summary>The Year of the Dragon game when the user's disc is open (null: none chosen yet).</summary>
    private Func<IYotdSource?>? _openYotdSource;

    private void ConnectYotdDisc()
    {
        _openYotdSource ??= () =>
        {
            string path = YearOfTheDragonDiscLocator.Find(_workspace);
            return path.Length > 0 && YearOfTheDragonDiscLocator.IsUsable(path) ? new YotdDiscSource(new YearOfTheDragonDisc(path)) { ForeignSource = YotdForeignSourcesNow } : null;
        };
    }

    private void OpenYotdSource()
    {
        ReadYotdEdits();
        NoteYotdForeignDiscs();
        if (_yotdSource == null)
        {
            try { _yotdSource = YotdSourceForTesting?.Invoke() ?? _openYotdSource?.Invoke(); }
            catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException) { _yotdStatus.Text = "Your Year of the Dragon disc could not be read: " + e.Message; }
        }
        if (_yotdSource != null && _yotdArea == null)
            _yotdStatus.Text = $"Spyro: Year of the Dragon: {_yotdSource.Areas.Count(a => a.Main)} levels, {_yotdSource.Areas.Count(a => !a.Main)} sub-areas. Choose one in Your game.";
        else if (_yotdSource == null)
            _yotdStatus.Text = "Choose your Spyro: Year of the Dragon (USA, Rev 1) disc to look round its levels.";
        ShowShellDisc(_yotdDiscText, _yotdSource?.Disc?.ImagePath, _yotdSource == null ? "No Year of the Dragon disc opened yet" : "A made-up Year of the Dragon game");
        RefreshYotdNavigator();
        RefreshYotdPanels();
        RefreshYotdActions();
    }

    private async Task ChooseYotdDiscAsync()
    {
        if (YotdDiscPickerForTesting != null) { await YotdDiscPickerForTesting(); CloseYotdGame(); OpenYotdSource(); return; }
        var files = await StorageProvider.OpenFilePickerAsync(new Avalonia.Platform.Storage.FilePickerOpenOptions
        { Title = "Select your Spyro: Year of the Dragon (USA, Rev 1) disc image (.bin or .cue)", AllowMultiple = false });
        if (files.FirstOrDefault()?.Path.LocalPath is not { } picked) return;
        try { await Task.Run(() => YearOfTheDragonDiscLocator.Configure(_workspace, DiscImageLocator.ResolveImagePath(picked))); }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            await ShowYotdNoticeAsync("That disc can't be used", e.Message + " Choose the Spyro: Year of the Dragon (USA, Rev 1) disc image (.bin or .cue).");
            return;
        }
        _yearOfTheDragon = null; // Look › Music reads the same disc
        CloseYotdGame();
        OpenYotdSource();
    }

    /// <summary>Another disc: nothing of the last one stays in the view, the tabs or Your game.</summary>
    private void CloseYotdGame()
    {
        _yotdLoading?.Cancel();
        _yotdSkyLoading?.Cancel();
        _yotdSource = null; _yotdArea = null; _yotdShown = null; _yotdMarkers = []; _yotdRows = []; _yotdClipboard = null; _yotdOtherGems = null;
        _yotdIcons.Clear();
        _yotdViewport.Geometry = null;
        _yotdViewport.Mobys = [];
        _yotdViewport.SetAuthoredTerrainTextureFiles(null);
        _yotdViewport.SetAuthoredSkyColor(null);
        _yotdViewport.SetSkyPanorama(null);
        _yotdViewport.SetLevelEntryPose(null);
        _yotdLevelTitle.Text = "";
        ShowYotdSelection(null);
    }

    /// <summary>Opens an area: its ground in the view, its objects as markers with their pictures, the tabs filled in. An
    /// area that can't be read says why in a window (and the one shown before stays).</summary>
    internal async Task OpenYotdAreaAsync(YotdAreaRow area)
    {
        if (_yotdSource == null) return;
        SaveYotdEdits();
        _yotdLoading?.Cancel();
        var loading = _yotdLoading = new CancellationTokenSource();
        _yotdStatus.Text = $"Opening {area.FullName}…";
        EditorDiagnostics.RecordAction("Year of the Dragon: open", area.FullName);
        // The level's pictures are shared by its areas.
        string pictures = Path.Combine(_workspace.RootPath, "_local", "yotd", "pictures", area.Level.ToString("00"));
        var watch = System.Diagnostics.Stopwatch.StartNew();
        YotdAreaShown shown;
        // A main area with a new ground (Create › Random Level Here) shows that ground, its start where the edits put it.
        var ground = area.Main ? _yotdEdits.Find(area.Level, 0) : null;
        try
        {
            shown = ground is { NewGround: { } newGround } && _yotdSource.LoadWithGroundAsync(area, newGround, pictures, loading.Token) is { } withGround
                ? await withGround : await _yotdSource.LoadAsync(area, pictures, loading.Token);
            if (ground is { NewGround: not null, Start: { } start }) shown = shown with { Start = start.Position, StartHeading = start.Heading };
        }
        catch (OperationCanceledException) { return; }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            if (!ReferenceEquals(loading, _yotdLoading)) return;
            EditorDiagnostics.RecordException($"opening Year of the Dragon's {area.FullName}", e);
            string why = e is InvalidDataException or IOException or UnauthorizedAccessException ? e.Message : "The editor could not read it (" + e.Message + ").";
            await ShowYotdNoticeAsync($"{area.FullName} can't be shown",
                $"{area.FullName} could not be read from your Year of the Dragon disc: {why} The other levels are not affected." +
                (_yotdArea != null ? $" {_yotdArea.FullName} stays open." : ""));
            return;
        }
        if (!ReferenceEquals(loading, _yotdLoading)) return;
        try { ShowYotdArea(area, shown); }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            // Never a crash: the window says what happened and the tab stays usable.
            EditorDiagnostics.RecordException($"showing Year of the Dragon's {area.FullName}", e);
            _yotdArea = null; _yotdShown = null; _yotdMarkers = []; _yotdRows = []; _yotdViewport.Geometry = null; _yotdViewport.Mobys = [];
            RefreshYotdNavigator(); RefreshYotdPanels(); ShowYotdSelection(null);
            await ShowYotdNoticeAsync($"{area.FullName} can't be shown", $"{area.FullName} was read from your disc but the editor could not draw it ({e.Message}). The other levels are not affected.");
            return;
        }
        _yotdStatus.Text = $"{area.FullName}: {shown.Scene.Surfaces.Count:N0} faces, {shown.Objects.Count:N0} objects (opened in {watch.Elapsed.TotalSeconds:0.0} s).";
    }

    private void ShowYotdArea(YotdAreaRow area, YotdAreaShown shown)
    {
        _yotdArea = area; _yotdShown = shown;
        var geometry = shown.Scene.ProjectGeometry();
        _yotdViewport.Geometry = geometry;
        _yotdClipboard = null;
        RebuildYotdRows();
        CountYotdOtherGems();
        _yotdViewport.SetAuthoredSkyColor(shown.Sky);
        Dictionary<string, string> faces = [];
        foreach (var face in geometry.Polygons)
            if (face.SectorIndex >= 0 && face.SectorIndex < shown.Scene.Surfaces.Count && shown.Scene.Surfaces[face.SectorIndex].Material?.Image is { Length: > 0 } image)
                faces[face.RuntimeKey] = image;
        _yotdViewport.SetAuthoredTerrainTextureFiles(faces);
        // The Game Camera starts where the game starts Spyro (behind him, looking his way), as Spyro the Dragon's tab does.
        _yotdViewport.SetLevelEntryPose(new Spyro.Editor.Core.Cache.PortableLevelEntryPose("yotd-" + area.Key, area.FullName, -1, -1, 0,
            (int)Math.Round(shown.Start.X * 16), (int)Math.Round(shown.Start.Y * 16), (int)Math.Round(shown.Start.Z * 16), shown.StartHeading & 0xFF, 0));
        _yotdViewport.ResetView();
        if (_yotdViewFly?.IsChecked == true) _yotdViewport.RefreshFlyCameraForLoadedLevel();
        ShowYotdSky(YotdShownSkyBlock(area, shown));
        _yotdLevelTitle.Text = area.FullName;
        RefreshYotdNavigator();
        RefreshYotdPanels();
        RefreshYotdActions();
        ShowYotdSelection(null);
    }

    /// <summary>The sky behind the level (decoded as Spyro 2's: the same layout), drawn off the window's thread.</summary>
    private void ShowYotdSky(byte[]? block)
    {
        _yotdSkyLoading?.Cancel();
        if (block == null) { _yotdViewport.SetSkyPanorama(null); return; }
        var loading = _yotdSkyLoading = new CancellationTokenSource();
        Task.Run(() => Spyro2Sky.Render(Spyro2Sky.Decode(block), 1024)).ContinueWith(t =>
        {
            if (loading.IsCancellationRequested) return;
            if (t.IsFaulted) { EditorDiagnostics.RecordAction("Year of the Dragon sky not drawn", t.Exception?.GetBaseException().Message ?? ""); return; }
            Avalonia.Threading.Dispatcher.UIThread.Post(() => { if (!loading.IsCancellationRequested) _yotdViewport.SetSkyPanorama(t.Result); });
        }, TaskScheduler.Default).Forget("drawing the Year of the Dragon sky");
    }

    /// <summary>How an object is drawn in the view: a marker coloured by its kind, labelled with its name.</summary>
    private static Moby YotdMarker(YotdObjectRow o) => new()
    {
        Index = o.Index, TrueIndex = o.Index, Position = o.Position, OriginalPosition = o.Position, Type = o.Class, OriginalType = o.Class,
        YawByte = o.Heading, OriginalYawByte = o.Heading, Label = o.Name, OriginalLabel = o.Name, CandidateKind = o.Kind,
        Color = o.Kind == "egg" ? new ColorRgba(240, 170, 220, 255) : o.Kind == "controller" ? new ColorRgba(120, 126, 136, 255) : Spyro2KindColour(o.Kind),
        IsRemoved = o.Removed, IsAdded = o.AddedId != null,
    };

    private void RunYotdSearch(string text)
    {
        text = text.Trim();
        if (text.Length == 0 || _yotdSource == null) return;
        if (_yotdSource.Areas.FirstOrDefault(a => a.Main && a.Name.Contains(text, StringComparison.OrdinalIgnoreCase)) is { } area)
        {
            _ = OpenYotdAreaAsync(area);
            return;
        }
        var found = _yotdMarkers.Where(m => m.Label.Contains(text, StringComparison.OrdinalIgnoreCase)).ToList();
        if (found.Count > 0) { _yotdViewport.FocusMobys(found); ShowYotdSelection(found[0]); _yotdStatus.Text = $"{found.Count} found: {found[0].Label}{(found.Count > 1 ? " and more" : "")}."; }
        else _yotdStatus.Text = $"No Year of the Dragon level or object called \"{text}\".";
    }

    /// <summary>The tab's small message window (as the Spyro 2 tab's): what can't be done or went wrong, in plain words. The
    /// text goes on the status line too.</summary>
    internal async Task<int> ShowYotdNoticeAsync(string heading, string text, params string[] buttons)
    {
        _yotdStatus.Text = text;
        EditorDiagnostics.RecordAction("Year of the Dragon notice", heading + ": " + text);
        YotdNoticesForTesting.Add(heading + ": " + text);
        if (buttons.Length == 0) buttons = ["OK"];
        if (YotdNoticeAnswerForTesting is { } answer) return answer(heading, text, buttons);
        var content = new StackPanel { Margin = new Thickness(22), Spacing = 12 };
        content.Children.Add(new TextBlock { Name = "YotdNoticeHeading", Text = heading, FontSize = 17, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap });
        content.Children.Add(new TextBlock { Name = "YotdNoticeText", Text = text, FontSize = 12.5, TextWrapping = TextWrapping.Wrap, Foreground = new SolidColorBrush(ModernMutedInk) });
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right };
        var dialog = new Window
        {
            Name = "YotdNotice", Title = "Year of the Dragon: " + heading, Width = 480, SizeToContent = SizeToContent.Height, CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Content = content, ShowInTaskbar = false,
        };
        int pressed = -1;
        for (int i = 0; i < buttons.Length; i++)
        {
            int index = i;
            var button = NewButton(buttons[i]);
            button.Name = "YotdNoticeButton" + i;
            if (i == 0) StyleModernPrimaryButton(button, ModernBlue, 110);
            button.Click += (_, _) => { pressed = index; dialog.Close(); };
            row.Children.Add(button);
        }
        content.Children.Add(row);
        await dialog.ShowDialog(this);
        return pressed;
    }
}

/// <summary>A row of the Year of the Dragon Objects list: its words, its object and its marker in the view.</summary>
internal sealed record YotdObjectListItem(string Text, YotdObjectRow Row, Moby Marker)
{
    public override string ToString() => Text;
}
