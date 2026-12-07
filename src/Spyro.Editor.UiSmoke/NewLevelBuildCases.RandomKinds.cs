using Avalonia.Controls;
using Spyro.Editor.App.Views;
using Spyro.Editor.Core.Generation;

/// <summary><c>kinds-dialog</c>: the real Random Level window with a level open: Kind of level lists Spyro the Dragon's kinds
/// and Spyro 2's under a heading each (the headings can't be chosen), and each of Spyro 2's kinds makes its preview: a
/// picture of the window with each chosen, then Cancel.</summary>
internal static partial class NewLevelBuildCases
{
    private static void KindsDialogStep(MainWindow window, string outDir)
    {
        var task = (Task)Invoke(window, "RandomLevelAsync")!;
        Wait(() => window.OwnedWindows.Any(w => w.Name == "RandomLevelDialog"), "Random Level dialog", 60);
        var dialog = window.OwnedWindows.First(w => w.Name == "RandomLevelDialog");
        bool Ready() => Find<TextBlock>(dialog, "RandomLevelSummary").Text is { } t && !t.StartsWith("Making", StringComparison.Ordinal) && !t.StartsWith("Measuring", StringComparison.Ordinal) && !t.StartsWith("Reading", StringComparison.Ordinal);
        Wait(Ready, "first preview", 180); Pump(10);
        var kind = Find<ComboBox>(dialog, "RandomLevelKind");
        var items = kind.ItemsSource!.Cast<ComboBoxItem>().ToList();
        foreach (var item in items) Console.WriteLine($"kind item: {(item.IsEnabled ? "  " : "# ")}{item.Content}");
        int s1 = items.FindIndex(i => !i.IsEnabled && i.Content as string == "Spyro the Dragon"), s2 = items.FindIndex(i => !i.IsEnabled && (i.Content as string ?? "").StartsWith("Spyro 2", StringComparison.Ordinal));
        if (s1 < 0 || s2 < s1) throw new InvalidOperationException("Kind of level is not grouped by game.");
        for (int k = 0; k < MainWindow.RandomLevelKinds.Length; k++)
            if (MainWindow.RandomLevelKinds[k].Style is { } style && LevelKinds.IsSpyro2(style) != k > s2) throw new InvalidOperationException($"{style} is listed under the wrong game.");
        foreach (var style in LevelKinds.Spyro2)
        {
            string before = Find<TextBlock>(dialog, "RandomLevelSummary").Text ?? "";
            kind.SelectedIndex = Array.FindIndex(MainWindow.RandomLevelKinds, k => k.Style == style);
            Click(Find<Button>(dialog, "RandomLevelRebuild")); Pump(5);
            Wait(() => Ready() && Find<TextBlock>(dialog, "RandomLevelSummary").Text != before, $"preview of {style}", 240); Pump(10);
            string summary = Find<TextBlock>(dialog, "RandomLevelSummary").Text ?? "";
            if (!summary.Contains(style switch { LevelStyle.Lagoon => "a lagoon", LevelStyle.Coast => "a coast", LevelStyle.TempleTown => "a temple town", _ => "badlands" }, StringComparison.Ordinal)) throw new InvalidOperationException($"The preview is not {style}: {summary}");
            Console.WriteLine($"{style}: {summary}");
            Snapshot(dialog, Path.Combine(outDir, $"window-kind-{style.ToString().ToLowerInvariant()}.png"));
        }
        Click(Find<Button>(dialog, "RandomLevelCancel"));
        Wait(() => task.IsCompleted, "the window closes", 60);
        Console.WriteLine("NEW_LEVEL_KINDS_DIALOG_OK");
    }
}
