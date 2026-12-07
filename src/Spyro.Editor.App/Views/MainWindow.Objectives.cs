using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Spyro.Editor.Core.Diagnostics;
using Spyro.Editor.Core.Objectives;
using Spyro.Editor.Core.Persistence;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.App.Views;

/// <summary>Objectives from the other games in Spyro the Dragon (<see cref="ObjectiveCollectibles"/>): Spyro 2's orbs and Year
/// of the Dragon's eggs in Add Object (Collectibles › Objectives), the end goal on the Game tab (what opens the doorway to
/// Gnasty's Loot: <see cref="ObjectiveEndGoal"/>), written into the game as Create BIN's last step, and Create BIN's line
/// with the game's totals.</summary>
public sealed partial class MainWindow
{
    private readonly RadioButton _endGoalEverything = new() { Name = "EndGoalEverything", GroupName = "EndGoal", Content = "Everything: every dragon, egg and orb, and 12,000 treasure (the game's own rule)" };
    private readonly RadioButton _endGoalTotal = new() { Name = "EndGoalTotal", GroupName = "EndGoal", Content = "A whole-game total of dragons, eggs and orbs found:" };
    private readonly RadioButton _endGoalPercent = new() { Name = "EndGoalPercent", GroupName = "EndGoal", Content = "A completion percentage of at least:" };
    private readonly NumericUpDown _endGoalTotalValue = new() { Name = "EndGoalTotalValue", Minimum = 1, Maximum = ObjectiveEndGoal.MaxTotal, Increment = 1, Value = 100, FormatString = "0", Width = 120, ClipValueToMinMax = true };
    private readonly NumericUpDown _endGoalPercentValue = new() { Name = "EndGoalPercentValue", Minimum = 1, Maximum = ObjectiveEndGoal.MaxPercent, Increment = 1, Value = 100, FormatString = "0", Width = 120, ClipValueToMinMax = true };
    private readonly TextBlock _endGoalSummary = new() { Name = "EndGoalSummary", TextWrapping = TextWrapping.Wrap, FontSize = 12 };
    private bool _syncingEndGoal;

    /// <summary>The Objectives kinds for Add Object, each refused where the open level can't take it (an orb in a new
    /// world's level) or without the disc it comes from.</summary>
    private IReadOnlyList<UniversalMobyCatalogEntry> ObjectiveEntries(UniversalSourceLibrary? library)
    {
        bool spyro2 = library != null && Spyro.Editor.Core.Spyro2ToSpyro1.Spyro2IntoSpyro1.DiscOf(library) != null;
        bool yotd = ResolveYearOfTheDragonDisc() != null;
        int? levelId = _freshSceneDocument?.WorldLevelId ?? _currentLevel?.LevelId;
        return [.. ObjectiveCollectibles.CatalogEntries(spyro2, yotd).Select(e =>
            e.RestrictionReason == null && levelId is int id &&
            ObjectiveCollectibles.Refusal(id, e.ClassId == ObjectiveCollectibles.OrbClass ? ObjectiveKind.Orb : ObjectiveKind.Egg) is { } why
                ? e with { RestrictionReason = why } : e)];
    }

    private Control BuildEndGoalSection()
    {
        StackPanel content = new() { Name = "EndGoalPanel", Spacing = 6, Margin = new Thickness(2, 4, 2, 2) };
        content.Children.Add(new TextBlock
        {
            Text = "What opens the doorway to Gnasty's Loot, the end of the game. Every kind of collectible the game holds counts: " +
                   "dragons, eggs (the egg thieves' and Year of the Dragon's) and Spyro 2's orbs. The inventory shows each kind level " +
                   "by level, and 100% is every one of them with 12,000 treasure.",
            TextWrapping = TextWrapping.Wrap, FontSize = 12, LineHeight = 17, Foreground = new SolidColorBrush(ModernMutedInk),
        });
        content.Children.Add(_endGoalEverything);
        content.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { _endGoalTotal, _endGoalTotalValue } });
        content.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { _endGoalPercent, _endGoalPercentValue, new TextBlock { Text = "%", VerticalAlignment = VerticalAlignment.Center } } });
        content.Children.Add(_endGoalSummary);
        foreach (var button in new[] { _endGoalEverything, _endGoalTotal, _endGoalPercent })
            button.PropertyChanged += (_, change) =>
            {
                if (_syncingEndGoal || change.Property != ToggleButton.IsCheckedProperty || button.IsChecked != true) return;
                SaveEndGoalFromCard();
            };
        _endGoalTotalValue.ValueChanged += (_, _) => { if (!_syncingEndGoal && _endGoalTotal.IsChecked == true) SaveEndGoalFromCard(); };
        _endGoalPercentValue.ValueChanged += (_, _) => { if (!_syncingEndGoal && _endGoalPercent.IsChecked == true) SaveEndGoalFromCard(); };
        RefreshEndGoalSettings();
        var section = BuildModernDisclosure("Gnasty's Loot doorway", content, false);
        section.Name = "EndGoalSection";
        return section;
    }

    private void SaveEndGoalFromCard()
    {
        var goal = _endGoalTotal.IsChecked == true ? ObjectiveEndGoal.Total((int)(_endGoalTotalValue.Value ?? 100))
            : _endGoalPercent.IsChecked == true ? ObjectiveEndGoal.Percent((int)(_endGoalPercentValue.Value ?? 100))
            : ObjectiveEndGoal.Everything;
        try
        {
            if (_createBinBusy || _workspaceTransitionBusy) throw new InvalidOperationException("Wait for the current task to finish.");
            ObjectiveEndGoal.Save(_workspace.RootPath, goal);
            EditorDiagnostics.RecordAction("End goal", goal.Kind + " " + goal.Value);
            _statusText.Text = "In the next game you create, " + goal.Describe() + ".";
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
        {
            EditorDiagnostics.RecordException("saving the end goal", error);
            _statusText.Text = "Could not save the end goal: " + error.Message;
        }
        RefreshEndGoalSettings();
    }

    /// <summary>Shows the project's saved end goal (on project and level changes, and after each choice).</summary>
    private void RefreshEndGoalSettings()
    {
        ObjectiveEndGoal? goal = null;
        string error = "";
        try { goal = ObjectiveEndGoal.Load(_workspace.RootPath); }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or System.Text.Json.JsonException or InvalidOperationException or FormatException)
        { error = e.Message; }
        _syncingEndGoal = true;
        try
        {
            _endGoalEverything.IsChecked = goal?.Kind == ObjectiveGoalKind.Everything;
            _endGoalTotal.IsChecked = goal?.Kind == ObjectiveGoalKind.Total;
            _endGoalPercent.IsChecked = goal?.Kind == ObjectiveGoalKind.Percent;
            if (goal?.Kind == ObjectiveGoalKind.Total) _endGoalTotalValue.Value = goal.Value;
            if (goal?.Kind == ObjectiveGoalKind.Percent) _endGoalPercentValue.Value = goal.Value;
            foreach (Control c in new Control[] { _endGoalEverything, _endGoalTotal, _endGoalPercent, _endGoalTotalValue, _endGoalPercentValue }) c.IsEnabled = !_createBinBusy;
        }
        finally { _syncingEndGoal = false; }
        _endGoalSummary.Text = error.Length > 0 ? "The saved choice could not be read, so Create BIN stops until you choose again: " + error
            : goal!.Kind == ObjectiveGoalKind.Everything ? "" : "In the games you create, " + goal.Describe() + ".";
        _endGoalSummary.Foreground = new SolidColorBrush(error.Length > 0 ? ModernRed : ModernMutedInk);
        _endGoalSummary.IsVisible = _endGoalSummary.Text.Length > 0;
    }

    /// <summary>Create BIN's last step: the project's end goal written into the finished game (<paramref name="bin"/>, which
    /// is replaced by the new image; its .cue stays). The game's own rule (the default) changes nothing. Then the line that
    /// says what the game holds, when it holds orbs or Year of the Dragon eggs or has an end goal of its own.</summary>
    private async Task<string> ApplyProjectEndGoalAsync(string bin)
    {
        ObjectiveEndGoal goal;
        if (IsLeftOut(ExportParts.EndGoal)) goal = ObjectiveEndGoal.Everything;
        else
            try { goal = ObjectiveEndGoal.Load(_workspace.RootPath); }
            catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or System.Text.Json.JsonException or InvalidOperationException or FormatException)
            { throw new InvalidDataException("The Gnasty's Loot doorway (Game tab) could not be read. Choose it again. (" + e.Message + ")", e); }
        return await Task.Run(() =>
        {
            if (goal.Kind != ObjectiveGoalKind.Everything)
            {
                string temp = bin + ".goal-" + Guid.NewGuid().ToString("N") + ".bin";
                try
                {
                    ObjectiveEndGoals.ApplyToImage(bin, temp, goal);
                    File.Move(temp, bin, overwrite: true);
                }
                finally
                {
                    if (File.Exists(temp)) File.Delete(temp);
                    string tempCue = Path.ChangeExtension(temp, ".cue");
                    if (File.Exists(tempCue)) File.Delete(tempCue);
                }
            }
            try
            {
                var report = ObjectiveTotals.Read(bin);
                return report.Orbs > 0 || report.YotdEggs > 0 || goal.Kind != ObjectiveGoalKind.Everything ? " " + report.Describe() : "";
            }
            catch (Exception e) when (e is IOException or InvalidDataException or ArgumentException) { return ""; }
        });
    }
}
