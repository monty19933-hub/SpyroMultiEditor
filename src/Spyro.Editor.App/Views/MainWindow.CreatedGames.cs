using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Spyro.Editor.Core.Diagnostics;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Persistence;

namespace Spyro.Editor.App.Views;

/// <summary>Where Create BIN's games go on all three tabs (☰ › Save Created Games To…), and showing them there: every
/// finished game is shown in its folder with its CUE selected, and Show Game File finds the last one again, also after the
/// editor was closed.</summary>
public sealed partial class MainWindow
{
    /// <summary>Tests: the folder the choice is kept in (instead of the editor's settings).</summary>
    internal static string? CreatedGamesSettingsForTesting { get; set; }

    /// <summary>Tests: the folder the editor is said to run from.</summary>
    internal static string? EditorBaseForTesting { get; set; }

    private string CreatedGamesSettings => CreatedGamesSettingsForTesting ?? ReleaseProjectBootstrap.Current?.UserData.SettingsPath ??
        Path.Combine(_workspace.RootPath, "_local");

    private static string EditorBase => EditorBaseForTesting ?? AppContext.BaseDirectory;

    /// <summary>The folder chosen for created games (null: the project's output folder), or why it can't be used now.</summary>
    private (string? Folder, string? Why) CreatedGamesTarget()
    {
        var choice = CreatedGamesFolder.Read(CreatedGamesSettings);
        if (choice.Place == CreatedGamesPlace.Project) return (null, null);
        var (folder, why) = choice.Place == CreatedGamesPlace.BesideEditor ? CreatedGamesFolder.BesideEditor(EditorBase) : (choice.Folder, null);
        if (folder != null) why = CreatedGamesFolder.Refusal(folder, create: choice.Place == CreatedGamesPlace.BesideEditor);
        return why == null ? (folder, null) : (null, why);
    }

    /// <summary>A finished game moved to the player's folder for created games: its CUE's place and what to say about it. When
    /// it can't go there it stays in the project's output folder, and the words say so.</summary>
    private async Task<(string Cue, string Words)> PutCreatedGameAwayAsync(string cue)
    {
        var (folder, why) = CreatedGamesTarget();
        if (folder != null)
        {
            string?[] discs = [_discImagePathBox.Text, _skyboxDiscImagePathBox.Text, _spyro2Source?.Disc?.ImagePath, _yotdSource?.Disc?.ImagePath];
            try { cue = await Task.Run(() => CreatedGamesFolder.Put(cue, folder, discs)); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException or InvalidDataException or ArgumentException) { why = e.Message; }
        }
        string at = Path.GetDirectoryName(cue) ?? "";
        EditorDiagnostics.RecordAction("Game created", cue);
        if (why == null) return (cue, $" It is in {at}.");
        EditorDiagnostics.RecordWarning("The created game stayed in the project's output folder", why);
        return (cue, $" It could not go to your folder for created games, so it is in {at}. {why}");
    }

    /// <summary>Shows a created game in its folder, the CUE selected (Finder, Explorer).</summary>
    private bool RevealCreatedGame(string cue)
    {
        if (OpenPathOverrideForTesting is { } opened) { opened(cue); return true; }
        // (Nothing opens on the desktop from a test's window.)
        if (Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime) return false;
        try
        {
            System.Diagnostics.ProcessStartInfo start;
            if (OperatingSystem.IsMacOS()) start = new("open") { UseShellExecute = false, ArgumentList = { "-R", cue } };
            else if (OperatingSystem.IsWindows()) start = new("explorer.exe") { UseShellExecute = false, Arguments = "/select,\"" + cue + "\"" };
            else start = new("xdg-open") { UseShellExecute = false, ArgumentList = { Path.GetDirectoryName(cue)! } };
            System.Diagnostics.Process.Start(start);
            return true;
        }
        catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception or IOException)
        {
            EditorDiagnostics.RecordWarning("The created game's folder could not be shown", e.Message);
            return false;
        }
    }

    /// <summary>☰ › Show Game File on any tab: the game made last (<paramref name="last"/>, or the newest of
    /// <paramref name="names"/> in the folders games go to), shown in its folder; what to say.</summary>
    private string ShowCreatedGame(string? last, params string[] names)
    {
        string? cue = last != null && File.Exists(last) ? last
            : CreatedGamesFolder.Newest([CreatedGamesTarget().Folder, Path.Combine(_workspace.RootPath, "output")], names);
        if (cue == null) return "No game has been made here yet. Press Create BIN, and it is shown to you when it is done.";
        string made = File.GetLastWriteTime(Path.ChangeExtension(cue, ".bin")).ToString("MMMM d, HH:mm", System.Globalization.CultureInfo.InvariantCulture);
        return (RevealCreatedGame(cue) ? $"This is {Path.GetFileName(cue)}, made {made}. Open it in your emulator." : $"{Path.GetFileName(cue)}, made {made}.") + $" It is in {Path.GetDirectoryName(cue)}.";
    }

    /// <summary>☰ › Save Created Games To…</summary>
    private async Task ChooseCreatedGamesFolderAsync()
    {
        string settings = CreatedGamesSettings, project = Path.Combine(_workspace.RootPath, "output");
        var now = CreatedGamesFolder.Read(settings);
        var (beside, besideWhy) = CreatedGamesFolder.BesideEditor(EditorBase);
        string? chosen = now.Folder;
        var dialog = new Window
        {
            Name = "CreatedGamesDialog", Title = "Save created games to", Width = 620, SizeToContent = SizeToContent.Height, CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
        };
        static TextBlock Small(string name, string text) => new() { Name = name, Text = text, TextWrapping = TextWrapping.Wrap, FontSize = 12, Margin = new Thickness(28, -6, 0, 4), Foreground = new SolidColorBrush(ModernMutedInk) };
        RadioButton Option(string name, string text, bool ticked) => new() { Name = name, Content = text, IsChecked = ticked, GroupName = "created-games" };
        var inProject = Option("CreatedGamesProject", "In the project", now.Place == CreatedGamesPlace.Project);
        var besideEditor = Option("CreatedGamesBeside", "Next to the editor", now.Place == CreatedGamesPlace.BesideEditor);
        besideEditor.IsEnabled = beside != null;
        var folder = Option("CreatedGamesFolder", "In a folder I choose", now.Place == CreatedGamesPlace.Folder);
        var path = Small("CreatedGamesPath", chosen ?? "No folder chosen yet.");
        var problem = new TextBlock { Name = "CreatedGamesProblem", TextWrapping = TextWrapping.Wrap, IsVisible = false, Foreground = new SolidColorBrush(ModernRed) };
        var pick = NewAsyncButton("Choose Folder…", async () =>
        {
            if (await PickCreatedGamesFolderAsync(dialog, chosen) is not { } picked) return;
            chosen = picked; path.Text = picked; folder.IsChecked = true; problem.IsVisible = false;
        });
        pick.Name = "CreatedGamesPick"; pick.Margin = new Thickness(28, 0, 0, 0); pick.HorizontalAlignment = HorizontalAlignment.Left;
        StyleModernSecondaryButton(pick);
        var save = NewButton("Save"); save.Name = "CreatedGamesSave"; StyleModernPrimaryButton(save, ModernBlue, 100);
        var cancel = NewButton("Cancel"); cancel.Name = "CreatedGamesCancel";
        cancel.Click += (_, _) => dialog.Close();
        string? done = null;
        save.Click += (_, _) =>
        {
            var choice = besideEditor.IsChecked == true ? new CreatedGamesChoice(CreatedGamesPlace.BesideEditor)
                : folder.IsChecked == true ? new(CreatedGamesPlace.Folder, chosen) : new CreatedGamesChoice();
            string? to = choice.Place == CreatedGamesPlace.BesideEditor ? beside : choice.Place == CreatedGamesPlace.Folder ? chosen : project;
            string? why = to == null ? "Choose a folder first."
                : choice.Place == CreatedGamesPlace.Project ? null : CreatedGamesFolder.Refusal(to, create: choice.Place == CreatedGamesPlace.BesideEditor);
            if (why == null)
                try { CreatedGamesFolder.Save(settings, choice); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { why = "The choice could not be saved: " + e.Message; }
            if (why != null) { problem.Text = why; problem.IsVisible = true; return; }
            done = $"Create BIN saves your games in {to}.";
            EditorDiagnostics.RecordAction("Save Created Games To", to);
            dialog.Close();
        };
        dialog.Content = new StackPanel
        {
            Margin = new Thickness(22), Spacing = 10,
            Children =
            {
                new TextBlock { Text = "Where should Create BIN save your games?", FontSize = 18, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap },
                new TextBlock { Text = "This is for all three games. A new game replaces the last one you made for the same Spyro game in that folder, so copy the ones you want to keep. Games you already made stay where they are.", TextWrapping = TextWrapping.Wrap, Foreground = new SolidColorBrush(ModernMutedInk) },
                inProject, Small("CreatedGamesProjectPath", project),
                besideEditor, Small("CreatedGamesBesidePath", beside == null ? besideWhy! : beside + "\nA newer version of the editor comes in its own folder, so your games stay with this one."),
                folder, path, pick, problem,
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right, Children = { cancel, save } },
            },
        };
        await dialog.ShowDialog(this);
        if (done != null) _statusText.Text = done;
    }

    /// <summary>Tests: answers the folder picker.</summary>
    internal static Func<string?>? CreatedGamesPickerForTesting { get; set; }

    private static async Task<string?> PickCreatedGamesFolderAsync(Window over, string? from)
    {
        if (CreatedGamesPickerForTesting is { } answer) return answer();
        var start = from != null && Directory.Exists(from) ? await over.StorageProvider.TryGetFolderFromPathAsync(from) : null;
        var picked = await over.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = "Save created games to", AllowMultiple = false, SuggestedStartLocation = start });
        return picked.FirstOrDefault()?.TryGetLocalPath();
    }
}
