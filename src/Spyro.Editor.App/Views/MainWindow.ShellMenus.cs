using Avalonia.Controls;
using Spyro.Editor.Core.Diagnostics;

namespace Spyro.Editor.App.Views;

/// <summary>The words of the entries of Create ▾ and ☰, the same on the three games' tabs (Spyro the Dragon's, as the owner
/// knows them; Spyro 2's and Year of the Dragon's own entries took the name of what Spyro the Dragon calls the same thing:
/// Random Level Here… is Random Level…, Extra Homeworld… is New World…, Ground from Spyro the Dragon… is New Level from
/// Spyro the Dragon…, Put Back Its Own Ground is ☰ › Restore Before Clear…, Open Spyro 2 Disc… is Open Game…).</summary>
internal static class ShellMenuWords
{
    public const string Line = "-";
    public const string CrossoverHatchling = "Crossover Hatchling…";

    // Create ▾
    public const string NewLevel = "New Level…", RandomLevel = "Random Level…", RandomHomeworld = "Random Homeworld…", RandomGame = "Random Game…",
        RandomObjects = "Random Objects…", NewWorld = "New World…", FromSpyro1 = "New Level from Spyro the Dragon…",
        FromSpyro2 = "New Level from Spyro 2: Ripto's Rage!…", FromYotd = "New Level from Spyro: Year of the Dragon…";

    // ☰
    public const string OpenGame = "Open Game…", SaveLevel = "Save Level", UndoLastChange = "Undo Last Change", OpenCreatedLevel = "Open Created Level…",
        CopyProjectIn = MainWindow.CopyProjectInCommand, StartBlank = "Start Blank in Current Level…", FillIn = "Fill In What the Level Needs…",
        RestoreBeforeClear = "Restore Before Clear…", FreeSaveRows = "Free Deleted Objects' Save Rows…", CheckExport = "Check for Export Issues…",
        LeftOut = "Left Out of the Game…", ShowGameFile = "Show Game File", CreatedGamesFolder = "Save Created Games To…", ClearProject = MainWindow.ClearProjectCommand, ProjectData = "Project Data", DarkMode = "Dark Mode",
        CheckUpdates = "Check for Updates", Diagnostics = "Diagnostics", Help = "Help";

    /// <summary>Create ▾ on every tab, in this order.</summary>
    public static readonly string[] Create =
    [
        NewLevel, RandomLevel, RandomHomeworld, RandomGame, RandomObjects, NewWorld, Line,
        FromSpyro1, FromSpyro2, FromYotd,
    ];

    /// <summary>☰ on every tab, in this order (Copy … In… only in Spyro Multi-Editor, Diagnostics only outside a packaged
    /// editor: on every tab alike).</summary>
    public static readonly string[] Project =
    [
        OpenGame, SaveLevel, UndoLastChange, OpenCreatedLevel, CopyProjectIn, Line,
        StartBlank, FillIn, Line,
        RestoreBeforeClear, FreeSaveRows, CheckExport, LeftOut, CrossoverHatchling, ShowGameFile, CreatedGamesFolder, Line,
        ClearProject, Line,
        DarkMode, ProjectData, CheckUpdates, Diagnostics, Help,
    ];

    /// <summary>The reason an entry about another game's levels is greyed on that game's own tab.</summary>
    public static string OwnLevels(string game) => $"This is {game}'s own tab: its levels are here already. The other two games' levels come in from their entries.";
}

/// <summary>Create ▾ and ☰ of the three games' tabs: ONE list (<see cref="ShellMenuWords"/>: the same entries in the same
/// order with the same words on every tab); each game says what an entry does on its tab, or why it can't (greyed, the
/// reason shown when pointed at, and said by Find any command).</summary>
public sealed partial class MainWindow
{
    /// <summary>What an entry does on one game's tab: <see cref="Run"/>, or greyed with <see cref="Why"/>.</summary>
    private sealed record ShellEntry(Func<Task>? Run, string? Why = null)
    {
        public static implicit operator ShellEntry(Func<Task> run) => new(run);
        public static ShellEntry Greyed(string why) => new(null, why);
    }

    /// <summary>A tab's menu: the shared layout with each entry as <paramref name="game"/> has it.</summary>
    private ToolbarAction[] ShellMenu(IReadOnlyList<string> layout, Func<string, ShellEntry> game)
    {
        List<ToolbarAction> actions = [];
        foreach (string label in layout)
        {
            if (label == ShellMenuWords.Line)
            {
                if (actions.Count > 0 && !ReferenceEquals(actions[^1], MenuSeparator)) actions.Add(MenuSeparator);
                continue;
            }
            if (label == ShellMenuWords.CopyProjectIn && !OffersCopyProjectIn) continue;
            if (label == ShellMenuWords.Diagnostics && _releaseMode) continue;
            var entry = game(label);
            actions.Add(entry.Run is { } run ? new ToolbarAction(label, run) { On = label == ShellMenuWords.DarkMode ? () => Appearance.Dark : null }
                : new ToolbarAction(label, () => Task.CompletedTask) { Unavailable = entry.Why ?? "Not on this game yet." });
        }
        if (actions.Count > 0 && ReferenceEquals(actions[^1], MenuSeparator)) actions.RemoveAt(actions.Count - 1);
        return [.. actions];
    }

    /// <summary>☰ › Dark Mode on every tab: the whole editor light or dark, remembered for the next start.</summary>
    private Task SwitchDarkModeAsync()
    {
        string? why = Appearance.Set(!Appearance.Dark);
        EditorDiagnostics.RecordAction("Appearance", Appearance.Dark ? "dark" : "light");
        _statusText.Text = (Appearance.Dark ? "Dark mode is on." : "Dark mode is off.") + (why == null ? "" : $" It could not be remembered for the next start: {why}");
        return Task.CompletedTask;
    }

    /// <summary>A command of the whole project (Clear Entire Project…, Project Data…) run from Spyro 2's or Year of the
    /// Dragon's tab: what it says on Spyro the Dragon's status line (hidden there) is said on that tab's.</summary>
    private Func<Task> ProjectCommandOn(TextBlock status, Func<Task> run) => async () =>
    {
        string before = _statusText.Text ?? "";
        await run();
        if ((_statusText.Text ?? "") != before) status.Text = _statusText.Text;
    };

    /// <summary>Tests: the three tabs' Create ▾ and ☰ as the menus show them: (game, menu, label, greyed reason or null).</summary>
    internal IReadOnlyList<(string Game, string Menu, string Label, string? Why)> ShellMenusForTesting()
    {
        List<(string, string, string, string?)> rows = [];
        void Add(string game, string menu, IEnumerable<ToolbarAction> actions)
        {
            foreach (var a in actions) rows.Add((game, menu, ReferenceEquals(a, MenuSeparator) ? ShellMenuWords.Line : a.Label, a.Unavailable));
        }
        Add("Spyro the Dragon", "Create", CreateActions()); Add("Spyro the Dragon", "☰", ProjectActions());
        Add("Spyro 2", "Create", Spyro2CreateActions()); Add("Spyro 2", "☰", Spyro2ProjectActions());
        Add("Year of the Dragon", "Create", YotdCreateActions()); Add("Year of the Dragon", "☰", YotdProjectActions());
        return rows;
    }
}
