using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Spyro.Editor.Core.Diagnostics;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.App.Views;

/// <summary>☰ › Left Out of the Game… on the Spyro 2 and Year of the Dragon tabs, as on Spyro the Dragon's: when Create BIN
/// stops on a level's changes, the window that says so offers to leave that level out (Create BIN then makes it as the game
/// has it, and goes on); the levels left out are kept in the project (<c>_local/spyro2/left-out.json</c>,
/// <c>_local/yotd/left-out.json</c>) and listed here, each with Put Back. The changes themselves stay in the project.</summary>
public sealed partial class MainWindow
{
    /// <summary>A level of Spyro 2 or Year of the Dragon left out of Create BIN: its index in its game, name and why.</summary>
    internal sealed record OtherGameLeftOut(int Level, string Name, string Why);

    private const string Spyro2Folder = "spyro2", YotdFolder = "yotd";
    private static readonly JsonSerializerOptions LeftOutJson = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    /// <summary>Tests: answers the offer to leave levels out when Create BIN stops (the names offered → true: leave them out).</summary>
    internal static Func<string, bool>? LeaveOutAnswerForTesting;

    private string OtherGameLeftOutPath(string game) => Path.Combine(_workspace.RootPath, "_local", game, "left-out.json");

    internal List<OtherGameLeftOut> ReadOtherGameLeftOut(string game)
    {
        try
        {
            string path = OtherGameLeftOutPath(game);
            return File.Exists(path) ? JsonSerializer.Deserialize<List<OtherGameLeftOut>>(File.ReadAllText(path), LeftOutJson) ?? [] : [];
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return []; }
    }

    private void WriteOtherGameLeftOut(string game, List<OtherGameLeftOut> list)
    {
        string path = OtherGameLeftOutPath(game);
        if (list.Count == 0) { if (File.Exists(path)) File.Delete(path); return; }
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, JsonSerializer.Serialize(list.OrderBy(l => l.Level).ToList(), LeftOutJson));
    }

    /// <summary>Leaves levels out of the game's Create BIN (kept in the project; Put Back takes them back in).</summary>
    internal void LeaveOtherGameLevelsOut(string game, IEnumerable<OtherGameLeftOut> levels)
    {
        var list = ReadOtherGameLeftOut(game);
        foreach (var l in levels) { list.RemoveAll(x => x.Level == l.Level); list.Add(l); }
        WriteOtherGameLeftOut(game, list);
        EditorDiagnostics.RecordAction($"{(game == Spyro2Folder ? "Spyro 2" : "Year of the Dragon")}: left out of the game", string.Join("; ", levels.Select(l => $"{l.Name}: {l.Why}")));
    }

    internal void PutBackOtherGameLevel(string game, int level)
    {
        var list = ReadOtherGameLeftOut(game);
        if (list.RemoveAll(l => l.Level == level) > 0) WriteOtherGameLeftOut(game, list);
    }

    /// <summary>Spyro 2's edits as Create BIN takes them: the levels left out removed (the number removed).</summary>
    private int WithoutSpyro2LeftOut(Spyro2Edits edits)
    {
        var levels = ReadOtherGameLeftOut(Spyro2Folder).Select(l => l.Level).ToHashSet();
        return levels.Count == 0 ? 0 : edits.Levels.RemoveAll(l => levels.Contains(l.Level) && !l.IsEmpty);
    }

    /// <summary>Year of the Dragon's edits as Create BIN takes them: the levels left out removed (the number of levels removed).</summary>
    private int WithoutYotdLeftOut(YotdEdits edits)
    {
        var levels = ReadOtherGameLeftOut(YotdFolder).Select(l => l.Level).ToHashSet();
        if (levels.Count == 0) return 0;
        int n = edits.Areas.Where(a => levels.Contains(a.Level) && !a.IsEmpty).Select(a => a.Level).Concat(edits.Looks.Where(l => levels.Contains(l.Level) && !l.IsEmpty).Select(l => l.Level)).Distinct().Count();
        edits.Areas.RemoveAll(a => levels.Contains(a.Level));
        edits.Looks.RemoveAll(l => levels.Contains(l.Level));
        return n;
    }

    /// <summary>The changed Spyro 2 levels whose changes stop Create BIN: those its <paramref name="problems"/> are about
    /// (a level's own edits, or its memory for the code every level carries); when none is about a level, each changed level
    /// checked alone beside what stops it with no level's changes at all.</summary>
    private static List<OtherGameLeftOut> Spyro2Blame(ISpyro2Source source, Spyro2Edits edits, IReadOnlyList<Spyro2ExportProblem>? problems = null)
    {
        List<OtherGameLeftOut> named = [];
        foreach (var p in problems ?? [])
            if (p.Level is int i && edits.Find(i) is { IsEmpty: false } && named.All(b => b.Level != i)) named.Add(new(i, edits.LevelOf(i).Name, p.Message));
        // (Problems of the whole game's only: each level's own changes tried alone. A later Create BIN finds the rest.)
        return named.Count > 0 ? named : Spyro2BlameAlone(source, edits);
    }

    private static List<OtherGameLeftOut> Spyro2BlameAlone(ISpyro2Source source, Spyro2Edits edits)
    {
        Spyro2Edits Only(int? level)
        {
            var copy = Spyro2Edits.FromJson(edits.ToJson());
            copy.Levels.RemoveAll(l => l.Level != level);
            return copy;
        }
        var baseline = source.Check(Only(null)).ToHashSet();
        List<OtherGameLeftOut> blame = [];
        foreach (var l in edits.Levels.Where(l => !l.IsEmpty))
        {
            var own = source.Check(Only(l.Level)).Where(p => !baseline.Contains(p)).ToList();
            if (own.Count > 0) blame.Add(new(l.Level, edits.LevelOf(l.Level).Name, own[0]));
        }
        return blame;
    }

    /// <summary>The changed Year of the Dragon levels whose own changes the game can't take.</summary>
    private List<OtherGameLeftOut> YotdBlame(YotdEdits edits)
    {
        List<OtherGameLeftOut> blame = [];
        foreach (int index in edits.Areas.Where(a => !a.IsEmpty).Select(a => a.Level).Distinct().Order())
            if (YotdLevelRefusal(YearOfTheDragonLevels.All[index], edits) is { } why)
                blame.Add(new(index, YearOfTheDragonLevels.All[index].Name, why));
        return blame;
    }

    /// <summary>The words offering to leave <paramref name="blame"/> out.</summary>
    private static string LeaveOutWords(IReadOnlyList<OtherGameLeftOut> blame) =>
        (blame.Count == 1 ? blame[0].Name : string.Join(", ", blame.Take(blame.Count - 1).Select(b => b.Name)) + " and " + blame[^1].Name);

    /// <summary>Asks whether to leave <paramref name="blame"/> out (a window, or the test's answer); true: yes.</summary>
    private async Task<bool> OfferLeaveOutAsync(IReadOnlyList<OtherGameLeftOut> blame, Func<string, string, string[], Task<int>> notice)
    {
        if (blame.Count == 0) return false;
        string names = LeaveOutWords(blame);
        if (LeaveOutAnswerForTesting is { } answer) return answer(names);
        return await notice("Leave it out of this game?",
            $"Create BIN can make the game without your changes to {names}: {(blame.Count == 1 ? "that level is" : "those levels are")} then as the game has {(blame.Count == 1 ? "it" : "them")}. " +
            "Your changes stay in your project; ☰ › Left Out of the Game… puts them back in.", ["Leave Out and Create BIN", "Cancel"]) == 0;
    }

    // ------------------------------------------------------------------------------------------------- the window

    internal Task ShowSpyro2LeftOutAsync() => ShowOtherGameLeftOutAsync(Spyro2Folder, "Spyro 2",
        CurrentSpyro2Level() is { } l && CurrentSpyro2Edits() is { IsEmpty: false } ? (l.Index, l.Name) : null, _spyro2Status);

    internal Task ShowYotdLeftOutAsync() => ShowOtherGameLeftOutAsync(YotdFolder, "Year of the Dragon",
        _yotdArea is { } a && (_yotdEdits.OfLevel(a.Level).Count > 0 || _yotdEdits.LookOf(a.Level) != null) ? (a.Level, YearOfTheDragonLevels.All[a.Level].Name) : null, _yotdStatus);

    /// <summary>The levels left out of the game's Create BIN, each with Put Back, and (when the open level has changes)
    /// a button to leave it out by hand.</summary>
    private async Task ShowOtherGameLeftOutAsync(string game, string gameName, (int Level, string Name)? open, TextBlock status)
    {
        var content = new StackPanel { Margin = new Thickness(22), Spacing = 10, Width = 540 };
        content.Children.Add(new TextBlock { Text = "Left out of the game", FontSize = 18, FontWeight = FontWeight.SemiBold });
        var rows = new StackPanel { Name = "OtherGameLeftOutRows", Spacing = 6 };
        content.Children.Add(rows);
        var dialog = new Window
        {
            Name = game == Spyro2Folder ? "Spyro2LeftOutDialog" : "YotdLeftOutDialog", Title = gameName + ": Left Out of the Game", SizeToContent = SizeToContent.Height,
            Width = 590, CanResize = false, WindowStartupLocation = WindowStartupLocation.CenterOwner, Content = content,
        };
        void Fill()
        {
            rows.Children.Clear();
            var list = ReadOtherGameLeftOut(game);
            rows.Children.Add(new TextBlock
            {
                TextWrapping = TextWrapping.Wrap, FontSize = 12.5, Foreground = new SolidColorBrush(ModernMutedInk),
                Text = list.Count == 0
                    ? $"Nothing is left out: Create BIN puts all your {gameName} changes in the game. When Create BIN stops on a level's changes, it offers to leave that level out."
                    : $"Create BIN makes these levels as the game has them. Your changes to them stay in your project: Put Back takes a level back into the game.",
            });
            foreach (var l in list)
            {
                var put = NewButton("Put Back"); put.Name = $"OtherGameLeftOutPutBack_{l.Level}";
                int level = l.Level;
                put.Click += (_, _) => { PutBackOtherGameLevel(game, level); status.Text = $"{l.Name} is back in the game: Create BIN puts your changes to it in."; Fill(); };
                var line = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 10 };
                line.Children.Add(new TextBlock { Text = $"{l.Name}: {l.Why}", TextWrapping = TextWrapping.Wrap, FontSize = 12.5 });
                Grid.SetColumn(put, 1); line.Children.Add(put);
                rows.Children.Add(line);
            }
        }
        Fill();
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right };
        if (open is { } o)
        {
            var leave = NewButton($"Leave {o.Name} Out"); leave.Name = "OtherGameLeaveOutOpen";
            ToolTip.SetTip(leave, $"Create BIN makes {o.Name} as the game has it (your changes stay in your project).");
            leave.Click += (_, _) => { LeaveOtherGameLevelsOut(game, [new(o.Level, o.Name, "left out by hand")]); status.Text = $"{o.Name} is left out of the game: Create BIN makes it as the game has it."; Fill(); };
            buttons.Children.Add(leave);
        }
        var close = NewButton("Close"); close.Name = "OtherGameLeftOutClose";
        StyleModernPrimaryButton(close, ModernBlue, 90);
        close.Click += (_, _) => dialog.Close();
        buttons.Children.Add(close);
        content.Children.Add(buttons);
        await dialog.ShowDialog(this);
    }
}
