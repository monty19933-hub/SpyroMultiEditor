using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Spyro.Editor.Core.Diagnostics;
using Spyro.Editor.Core.Persistence;
using Spyro.Editor.Core.SkillPoints;

namespace Spyro.Editor.App.Views;

/// <summary>Game Settings › Skill points: a small challenge in every level of the games Create BIN makes
/// (<see cref="NativeSkillPoints"/>), one switch for the whole game, saved with the project (<see cref="SpyroMovesSettings"/>)
/// as soon as it is ticked, and the list of the game's own levels' challenges for those who want to read it.</summary>
public sealed partial class MainWindow
{
    private readonly CheckBox _skillPoints = new() { Name = "SkillPoints", Content = "Skill points in every level" };
    private readonly TextBlock _skillPointsSummary = new() { Name = "SkillPointsSummary", TextWrapping = TextWrapping.Wrap, FontSize = 12 };
    private bool _syncingSkillPoints;

    private Control BuildSkillPointsSection()
    {
        StackPanel content = new() { Name = "SkillPointsPanel", Spacing = 6, Margin = new Avalonia.Thickness(2, 4, 2, 2) };
        ToolTip.SetTip(_skillPoints, "One challenge in each level, as Spyro 2 and Year of the Dragon have them.");
        content.Children.Add(_skillPoints);
        content.Children.Add(new TextBlock
        {
            Text = "Each level gets one extra challenge, as in Spyro 2 and Year of the Dragon: beat every gnorc without being hurt, toast five " +
                   "sheep in a row, glide 200 feet. Pause the game to read the level's challenge and how many you have. Earning one gives " +
                   "you an extra life, and it is saved with your game. A level you change or make anew gets a challenge made for what is in it.",
            TextWrapping = TextWrapping.Wrap, FontSize = 12, LineHeight = 17, Foreground = new SolidColorBrush(ModernMutedInk),
            Margin = new Avalonia.Thickness(26, 0, 0, 4)
        });
        content.Children.Add(_skillPointsSummary);
        var list = new StackPanel { Name = "SkillPointsList", Spacing = 5 };
        foreach (var level in _retailCatalog.Levels.Where(l => SkillPointCatalog.Original.ContainsKey(l.LevelId)).OrderBy(l => l.LevelId))
        {
            var point = SkillPointCatalog.Original[level.LevelId];
            string name = Said(point.Name), stop = name.EndsWith('!') || name.EndsWith('?') ? "" : ".";
            list.Children.Add(new TextBlock { Text = $"{level.DisplayName}: {name}{stop} {Said(point.Hint)}", TextWrapping = TextWrapping.Wrap, FontSize = 12, LineHeight = 17 });
        }
        var all = BuildModernDisclosure("Original challenges (spoilers)", list, false);
        all.Name = "SkillPointsAll";
        content.Children.Add(all);
        _skillPoints.PropertyChanged += (_, change) =>
        {
            if (_syncingSkillPoints || change.Property != ToggleButton.IsCheckedProperty) return;
            try { SaveSkillPoints(_skillPoints.IsChecked == true); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException)
            {
                EditorDiagnostics.RecordException("saving the skill points choice", error);
                _statusText.Text = "Could not save the skill points choice: " + error.Message;
            }
            RefreshSkillPointSettings();
        };
        RefreshSkillPointSettings();
        var section = BuildModernDisclosure("Skill points", content, false);
        section.Name = "SkillPointsSection";
        return section;
    }

    /// <summary>The game's capitals as a sentence: a capital first, names kept.</summary>
    private static string Said(string words)
    {
        string text = words.ToLowerInvariant();
        foreach (string name in new[] { "Toasty", "Doctor Shemp", "Blowhard", "Metalhead", "Jacques", "Gnasty Gnorc", "Gnasty" })
            text = text.Replace(name.ToLowerInvariant(), name, StringComparison.Ordinal);
        return text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];
    }

    private void SaveSkillPoints(bool on)
    {
        if (_createBinBusy || _workspaceTransitionBusy) throw new InvalidOperationException("Wait for the current task to finish.");
        SpyroMovesSettings.SaveSkillPoints(_workspace.RootPath, on);
        EditorDiagnostics.RecordAction("Skill points choice", on ? "on" : "off");
        _statusText.Text = on
            ? "The next game you create has a skill point in every level: pause the game to read its challenge."
            : "The games you create have no skill points, as the original game.";
    }

    /// <summary>The project's choice for the Random Game window (one that can't be read counts as off there).</summary>
    private bool SkillPointsChosen()
    {
        try { return SpyroMovesSettings.LoadSkillPoints(_workspace.RootPath); }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or System.Text.Json.JsonException) { return false; }
    }

    /// <summary>The Random Game window's choice, saved like the Game tab's (nothing is written when it is the same).</summary>
    private void ChooseSkillPoints(bool on)
    {
        if (on == SkillPointsChosen()) return;
        try { SaveSkillPoints(on); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException)
        { EditorDiagnostics.RecordException("saving the skill points choice", error); }
        RefreshSkillPointSettings();
    }

    /// <summary>Shows the project's saved choice (on project and level changes, and after each choice).</summary>
    private void RefreshSkillPointSettings()
    {
        bool on = false;
        string error = "";
        try { on = SpyroMovesSettings.LoadSkillPoints(_workspace.RootPath); }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or System.Text.Json.JsonException)
        { error = e.Message; }
        _syncingSkillPoints = true;
        try
        {
            _skillPoints.IsChecked = error.Length == 0 && on;
            _skillPoints.IsEnabled = !_createBinBusy;
        }
        finally { _syncingSkillPoints = false; }
        _skillPointsSummary.Text = error.Length > 0 ? "The saved choice could not be read, so Create BIN stops until you tick or untick it again: " + error
            : on ? "On: every level of the games you create has a skill point." : "";
        _skillPointsSummary.IsVisible = _skillPointsSummary.Text.Length > 0;
    }

    /// <summary>Create BIN's scope for the skill points.</summary>
    private NativeSkillPoints.Scope UseProjectSkillPoints()
    {
        bool on;
        try { on = SpyroMovesSettings.LoadSkillPoints(_workspace.RootPath); }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or System.Text.Json.JsonException)
        { throw new InvalidDataException("The skill points setting (Game tab) could not be read. Tick or untick it again. (" + e.Message + ")", e); }
        return NativeSkillPoints.Use(on && !IsLeftOut(ExportParts.SkillPoints));
    }
}
