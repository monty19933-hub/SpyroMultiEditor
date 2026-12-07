using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Spyro.Editor.Core.Diagnostics;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.App.Views;

/// <summary>The Spyro 2 tab's small message window: why a command can't run here (or what went wrong) and, where one
/// works, the nearest level it can run on. A refusal written only on the status line looked like a dead button (the
/// owner's Create › Random Level… on Summer Forest, a homeworld).</summary>
public partial class MainWindow
{
    /// <summary>Tests: answers a notice instead of the window (heading, text, button labels → the index pressed; -1 closes
    /// it). Every notice is also listed in <see cref="Spyro2NoticesForTesting"/>.</summary>
    internal static Func<string, string, IReadOnlyList<string>, int>? Spyro2NoticeAnswerForTesting;
    internal static List<string> Spyro2NoticesForTesting { get; } = [];

    /// <summary>Shows a notice; returns the index of the button pressed (-1: closed). The text goes on the status line too.</summary>
    internal async Task<int> ShowSpyro2NoticeAsync(string heading, string text, params string[] buttons)
    {
        _spyro2Status.Text = text;
        EditorDiagnostics.RecordAction("Spyro 2 notice", heading + ": " + text);
        Spyro2NoticesForTesting.Add(heading + ": " + text);
        if (buttons.Length == 0) buttons = ["OK"];
        if (Spyro2NoticeAnswerForTesting is { } answer) return answer(heading, text, buttons);

        var content = new StackPanel { Margin = new Thickness(22), Spacing = 12 };
        content.Children.Add(new TextBlock { Name = "Spyro2NoticeHeading", Text = heading, FontSize = 17, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap });
        content.Children.Add(new TextBlock { Name = "Spyro2NoticeText", Text = text, FontSize = 12.5, TextWrapping = TextWrapping.Wrap, Foreground = new SolidColorBrush(ModernMutedInk) });
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right };
        var dialog = new Window
        {
            Name = "Spyro2Notice", Title = "Spyro 2: " + heading, Width = 480, SizeToContent = SizeToContent.Height, CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Content = content, ShowInTaskbar = false,
        };
        int pressed = -1;
        for (int i = 0; i < buttons.Length; i++)
        {
            int index = i;
            var button = NewButton(buttons[i]);
            button.Name = "Spyro2NoticeButton" + i;
            if (i == 0) StyleModernPrimaryButton(button, ModernBlue, 110);
            button.Click += (_, _) => { pressed = index; dialog.Close(); };
            row.Children.Add(button);
        }
        content.Children.Add(row);
        await dialog.ShowDialog(this);
        return pressed;
    }

    /// <summary>A Spyro 2 tab button's command that says so in a notice when it fails unexpectedly (the shared button
    /// helper only writes it to the session log, which looked like a button doing nothing).</summary>
    private Func<Task> Spyro2Guarded(string what, Func<Task> run) => async () =>
    {
        try { await run(); }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            EditorDiagnostics.RecordException($"running the Spyro 2 '{what}' command", e);
            await ShowSpyro2NoticeAsync($"{what.TrimEnd('…')} could not finish", e.Message);
        }
    };

    /// <summary>The level nearest to <paramref name="level"/> in the game's order that <paramref name="works"/> on,
    /// preferring its own homeworld's (null: none).</summary>
    internal static Spyro2Level? NearestSpyro2Level(Spyro2Level level, Func<Spyro2Level, bool> works) =>
        Spyro2Levels.All.Where(works)
            .OrderBy(l => l.Homeworld == level.Homeworld ? 0 : 1)
            .ThenBy(l => Math.Abs(l.Index - level.Index))
            .ThenBy(l => l.Index)
            .FirstOrDefault();

    /// <summary>Opens a Spyro 2 level as Your game would (true when it is open afterwards).</summary>
    private async Task<bool> OpenSpyro2LevelByIndexAsync(int index)
    {
        if (Spyro2LevelRows().FirstOrDefault(l => l.Index == index) is not { } row) return false;
        await OpenSpyro2LevelAsync(row);
        return _spyro2Level?.Index == index;
    }
}
