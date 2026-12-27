using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Spyro.Editor.Core.Diagnostics;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Persistence;

namespace Spyro.Editor.App.Views;

/// <summary>Game Settings › Sparx: he points to treasure in the games Create BIN makes (<see cref="NativeSparxFinder"/>), one
/// switch for the whole game, saved with the project (<see cref="SpyroMovesSettings"/>) as soon as it is ticked.</summary>
public sealed partial class MainWindow
{
    private readonly CheckBox _sparxTreasure = new() { Name = "SparxTreasure", Content = "Sparx points to treasure" };
    private readonly TextBlock _sparxTreasureSummary = new() { Name = "SparxTreasureSummary", TextWrapping = TextWrapping.Wrap, FontSize = 12 };
    private bool _syncingSparxTreasure;

    private Control BuildSparxTreasureSection()
    {
        StackPanel content = new() { Name = "SparxTreasurePanel", Spacing = 6, Margin = new Avalonia.Thickness(2, 4, 2, 2) };
        ToolTip.SetTip(_sparxTreasure, "Hold L2 and R2 together (or click the left stick) and Sparx points to the nearest treasure you haven't found.");
        content.Children.Add(_sparxTreasure);
        content.Children.Add(new TextBlock
        {
            Text = "Hold L2 and R2 together, or click the left stick, and Sparx flies out and darts toward the nearest treasure you " +
                   "haven't found: a gem on the ground, or a chest or enemy that still holds one. When there is none left, he faces " +
                   "you and shakes his head. As in Year of the Dragon and the Reignited Trilogy. Spyro needs Sparx with him, so " +
                   "find a butterfly first if he's gone.",
            TextWrapping = TextWrapping.Wrap, FontSize = 12, LineHeight = 17, Foreground = new SolidColorBrush(ModernMutedInk),
            Margin = new Avalonia.Thickness(26, 0, 0, 4)
        });
        content.Children.Add(_sparxTreasureSummary);
        _sparxTreasure.PropertyChanged += (_, change) =>
        {
            if (_syncingSparxTreasure || change.Property != ToggleButton.IsCheckedProperty) return;
            try { SaveSparxTreasure(_sparxTreasure.IsChecked == true); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException)
            {
                EditorDiagnostics.RecordException("saving the Sparx choice", error);
                _statusText.Text = "Could not save the Sparx choice: " + error.Message;
            }
            RefreshSparxTreasureSettings();
        };
        RefreshSparxTreasureSettings();
        var section = BuildModernDisclosure("Sparx", content, false);
        section.Name = "SparxTreasureSection";
        return section;
    }

    private void SaveSparxTreasure(bool on)
    {
        if (_createBinBusy || _workspaceTransitionBusy) throw new InvalidOperationException("Wait for the current task to finish.");
        SpyroMovesSettings.SaveSparxTreasure(_workspace.RootPath, on);
        EditorDiagnostics.RecordAction("Sparx choice", on ? "on" : "off");
        _statusText.Text = on
            ? "In the next game you create, hold L2 and R2 together (or click the left stick) and Sparx points to the nearest treasure."
            : "Sparx no longer points to treasure in the games you create, as in the original game.";
    }

    /// <summary>The project's choice for the Random Game window (one that can't be read counts as off there).</summary>
    private bool SparxTreasureChosen()
    {
        try { return SpyroMovesSettings.LoadSparxTreasure(_workspace.RootPath); }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or System.Text.Json.JsonException) { return false; }
    }

    /// <summary>The Random Game window's choice, saved like the Game tab's (nothing is written when it is the same).</summary>
    private void ChooseSparxTreasure(bool on)
    {
        if (on == SparxTreasureChosen()) return;
        try { SaveSparxTreasure(on); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException)
        { EditorDiagnostics.RecordException("saving the Sparx choice", error); }
        RefreshSparxTreasureSettings();
    }

    /// <summary>Shows the project's saved choice (on project and level changes, and after each choice).</summary>
    private void RefreshSparxTreasureSettings()
    {
        bool on = false;
        string error = "";
        try { on = SpyroMovesSettings.LoadSparxTreasure(_workspace.RootPath); }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or System.Text.Json.JsonException)
        { error = e.Message; }
        _syncingSparxTreasure = true;
        try
        {
            _sparxTreasure.IsChecked = error.Length == 0 && on;
            _sparxTreasure.IsEnabled = !_createBinBusy;
        }
        finally { _syncingSparxTreasure = false; }
        _sparxTreasureSummary.Text = error.Length > 0 ? "The saved choice could not be read, so Create BIN stops until you tick or untick it again: " + error
            : on ? "On: Sparx points to treasure in the games you create." : "";
        _sparxTreasureSummary.IsVisible = _sparxTreasureSummary.Text.Length > 0;
    }

    /// <summary>Create BIN's scope for Sparx's help.</summary>
    private NativeSparxFinder.Scope UseProjectSparxTreasure()
    {
        bool on;
        try { on = SpyroMovesSettings.LoadSparxTreasure(_workspace.RootPath); }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or System.Text.Json.JsonException)
        { throw new InvalidDataException("The Sparx setting (Game tab) could not be read. Tick or untick it again. (" + e.Message + ")", e); }
        return NativeSparxFinder.Use(on && !IsLeftOut(ExportParts.SparxTreasure));
    }
}
