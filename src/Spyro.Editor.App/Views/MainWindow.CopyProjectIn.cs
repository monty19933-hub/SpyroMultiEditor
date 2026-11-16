using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Spyro.Editor.Core.Diagnostics;
using Spyro.Editor.Core.Persistence;

namespace Spyro.Editor.App.Views;

/// <summary>☰ › Copy a Spyro Editor Project In… (Spyro Multi-Editor only, <see cref="Spyro.Editor.Core.Product.ProductIdentity"/>):
/// the beta keeps projects of its own, apart from Spyro Editor's, so that it never changes a project Spyro Editor has
/// to read. This copies one of Spyro Editor's projects (Documents/Spyro Editor/Projects) into the beta's projects
/// folder as a new project (<see cref="ProjectCopyIn"/>: the original is only read), then offers to open it. While
/// the beta has no project with work in it, a bar at the top offers the same.</summary>
public sealed partial class MainWindow
{
    internal const string CopyProjectInCommand = "Copy a Spyro Editor Project In…";
    private const string CopyProjectInMarkerFileName = "copy-in-offer.json";

    private Border? _copyProjectInOffer;
    private bool _copyingProjectIn;

    /// <summary>Where the dialog looks for Spyro Editor's projects instead of Documents/Spyro Editor/Projects.</summary>
    internal string? CopyProjectInSourceRootOverrideForTesting { get; set; }
    internal Func<Task<string?>>? CopyProjectInFolderPickerOverrideForTesting { get; set; }
    /// <summary>Called with each file's relative path before it is copied.</summary>
    internal Action<string>? CopyProjectInFaultForTesting { get; set; }
    internal Border? CopyProjectInOfferForTesting => _copyProjectInOffer;
    internal Task CopyProjectInOfferCheckForTesting { get; private set; } = Task.CompletedTask;
    internal Task CopyProjectInWorkForTesting { get; private set; } = Task.CompletedTask;
    internal Task CopyProjectInForTestingAsync() => CopyProjectInAsync();

    private static bool OffersCopyProjectIn => AppReleaseIdentity.Product.OffersCopyFromSpyroEditor;

    /// <summary>The bar shown while the beta has no project with work in it.</summary>
    private Control BuildCopyProjectInOffer()
    {
        TextBlock message = new()
        {
            Name = "CopyProjectInOfferText",
            Text = $"{AppReleaseIdentity.Product.DisplayName} keeps its own projects, apart from Spyro Editor's. To work on a Spyro Editor project here, copy it in: the original is not changed.",
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = new SolidColorBrush(Color.FromRgb(28, 62, 112)),
            FontWeight = FontWeight.SemiBold
        };
        Button copy = NewButton(CopyProjectInCommand);
        copy.Name = "CopyProjectInOfferCopy";
        copy.Click += async (_, _) => await CopyProjectInAsync();
        Button later = NewButton("Not Now");
        later.Name = "CopyProjectInOfferNotNow";
        later.Click += async (_, _) =>
        {
            if (_copyProjectInOffer != null)
                _copyProjectInOffer.IsVisible = false;
            _statusText.Text = $"{CopyProjectInCommand} stays in the ☰ menu.";
            await RememberCopyProjectInOfferAsync("dismissed");
        };
        Grid content = new()
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Auto) },
            ColumnSpacing = 8
        };
        content.Children.Add(message);
        Grid.SetColumn(copy, 1);
        content.Children.Add(copy);
        Grid.SetColumn(later, 2);
        content.Children.Add(later);
        _copyProjectInOffer = new Border
        {
            Name = "CopyProjectInOffer",
            IsVisible = false,
            Background = new SolidColorBrush(Color.FromRgb(232, 241, 252)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(160, 192, 232)),
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(14, 8),
            Child = content
        };
        return _copyProjectInOffer;
    }

    private void BeginCopyProjectInOffer()
    {
        if (!OffersCopyProjectIn || !_releaseMode || _copyProjectInOffer == null)
            return;
        CopyProjectInOfferCheckForTesting = ShowCopyProjectInOfferIfNoProjectsAsync();
    }

    /// <summary>Shown once the beta's own projects folder holds no project with work in it (the one it made for itself
    /// at its first start is empty), until it is answered. Nothing of Spyro Editor's is looked at for this.</summary>
    private async Task ShowCopyProjectInOfferIfNoProjectsAsync()
    {
        try
        {
            EditorUserDataLayout userData = CopyProjectInUserData();
            string marker = Path.Combine(userData.SettingsPath, CopyProjectInMarkerFileName);
            bool show = await Task.Run(() => !File.Exists(marker) &&
                !ProjectCopyIn.FindProjects(userData.ProjectsPath).Any(p => ProjectClear.WhatWouldGo(p.RootPath).Count > 0));
            if (show && _copyProjectInOffer != null && IsVisible)
                _copyProjectInOffer.IsVisible = true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            EditorDiagnostics.RecordWarning("Could not look for projects to offer copying one in", exception.Message);
        }
    }

    private static EditorUserDataLayout CopyProjectInUserData() =>
        ReleaseProjectBootstrap.Current?.UserData ?? EditorUserDataLayout.CreateDefault();

    private static async Task RememberCopyProjectInOfferAsync(string how)
    {
        try
        {
            EditorUserDataLayout userData = CopyProjectInUserData();
            Directory.CreateDirectory(userData.SettingsPath);
            string marker = Path.Combine(userData.SettingsPath, CopyProjectInMarkerFileName);
            string temporary = $"{marker}.{Guid.NewGuid():N}.tmp";
            await File.WriteAllTextAsync(temporary, $"{{\n  \"version\": 1,\n  \"answered\": \"{how}\",\n  \"at\": \"{DateTimeOffset.UtcNow:O}\"\n}}\n");
            File.Move(temporary, marker, overwrite: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            EditorDiagnostics.RecordWarning("Could not remember the copy-in offer", exception.Message);
        }
    }

    private async Task CopyProjectInAsync()
    {
        if (!OffersCopyProjectIn)
        {
            _statusText.Text = "Spyro Editor's projects are already this editor's own.";
            return;
        }
        if (!_releaseMode)
        {
            _statusText.Text = "Copying a Spyro Editor project in is for the packaged editor.";
            return;
        }
        if (_copyingProjectIn || OwnedWindows.Any(w => w.Name == "CopyProjectInDialog"))
            return;
        if (TryBlockEditorMutationDuringId65BlankLabManualOperation("copying a Spyro Editor project in"))
            return;

        string app = AppReleaseIdentity.Product.DisplayName;
        EditorUserDataLayout userData = CopyProjectInUserData();
        string destinationRoot = userData.ProjectsPath;
        string sourceRoot = CopyProjectInSourceRootOverrideForTesting ?? ProjectCopyIn.SpyroEditorProjectsRoot();
        List<ProjectCopyIn.SourceProject> projects = [];
        string? copiedRoot = null, openAfter = null;

        StackPanel content = new() { Margin = new Thickness(22), Spacing = 12 };
        content.Children.Add(new TextBlock { Name = "CopyProjectInHeading", Text = $"Copy a Spyro Editor project into {app}", FontSize = 20, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap, Foreground = new SolidColorBrush(ModernInk) });
        content.Children.Add(new TextBlock
        {
            Name = "CopyProjectInExplanation",
            Text = $"{app} keeps its own projects ({destinationRoot}), apart from Spyro Editor's, so that this beta never changes a project Spyro Editor has to read. " +
                   "Copying makes a new project here from one of Spyro Editor's. The Spyro Editor project is only read: it is not changed, moved or locked, and Spyro Editor goes on using it as before.",
            TextWrapping = TextWrapping.Wrap, LineHeight = 20, Foreground = new SolidColorBrush(ModernInk)
        });
        TextBlock from = new() { Name = "CopyProjectInFrom", TextWrapping = TextWrapping.Wrap, Foreground = new SolidColorBrush(ModernMutedInk) };
        Button chooseFolder = NewButton("Choose Another Folder…");
        chooseFolder.Name = "CopyProjectInChooseFolder";
        Grid fromRow = new() { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) }, ColumnSpacing = 8 };
        fromRow.Children.Add(from);
        Grid.SetColumn(chooseFolder, 1);
        fromRow.Children.Add(chooseFolder);
        content.Children.Add(fromRow);
        ListBox list = new() { Name = "CopyProjectInList", Height = 150, SelectionMode = SelectionMode.Single };
        content.Children.Add(list);
        content.Children.Add(new TextBlock { Text = "Name of the copy", FontWeight = FontWeight.SemiBold, Foreground = new SolidColorBrush(ModernInk) });
        TextBox name = new() { Name = "CopyProjectInName", MinHeight = 30 };
        content.Children.Add(name);
        CheckBox games = new() { Name = "CopyProjectInGames", Content = "Also copy the games it made (the BIN and CUE files in its output folder; often several GB)", IsChecked = false };
        content.Children.Add(games);
        TextBlock status = new() { Name = "CopyProjectInStatus", TextWrapping = TextWrapping.Wrap, LineHeight = 20, Foreground = new SolidColorBrush(ModernMutedInk) };
        content.Children.Add(status);

        Window dialog = new()
        {
            Name = "CopyProjectInDialog", Title = CopyProjectInCommand.TrimEnd('…'), Width = 640, SizeToContent = SizeToContent.Height, CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Brushes.White, Content = content,
        };
        StackPanel actions = new() { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right };
        Button cancel = NewButton("Cancel"), copy = NewButton("Copy"), open = NewButton("Open It Now"), close = NewButton("Close");
        cancel.Name = "CopyProjectInCancel"; copy.Name = "CopyProjectInCopy"; open.Name = "CopyProjectInOpen"; close.Name = "CopyProjectInClose";
        cancel.IsCancel = true;
        StyleModernPrimaryButton(copy, ModernBlue, 100);
        StyleModernPrimaryButton(open, ModernBlue, 120);
        open.IsVisible = close.IsVisible = false;
        actions.Children.Add(cancel); actions.Children.Add(close); actions.Children.Add(copy); actions.Children.Add(open);
        content.Children.Add(actions);

        static string Describe(ProjectCopyIn.SourceProject p) =>
            p.DisplayName + (string.Equals(p.DisplayName, p.FolderName, StringComparison.Ordinal) ? "" : $"  ({p.FolderName})") +
            (p.LastOpenedAtUtc is { } opened ? $"  · last opened {opened.ToLocalTime():yyyy-MM-dd}" : "") +
            (string.IsNullOrWhiteSpace(p.LastEditorVersion) ? "" : $" by {p.LastEditorVersion}") +
            (p.Readable ? "" : "  · its project file cannot be read");
        void ShowProjects(string root, IReadOnlyList<ProjectCopyIn.SourceProject> found)
        {
            projects = [.. found];
            list.ItemsSource = projects.Select(Describe).ToList();
            from.Text = projects.Count == 0
                ? $"No Spyro Editor projects were found in {root}. Choose the folder of one with Choose Another Folder…."
                : $"Spyro Editor's projects in {root}:";
            list.IsVisible = projects.Count > 0;
            if (projects.Count > 0) list.SelectedIndex = 0;
            else { name.Text = ""; status.Text = ""; }
        }
        list.SelectionChanged += (_, _) =>
        {
            if (list.SelectedIndex < 0 || list.SelectedIndex >= projects.Count) return;
            name.Text = ProjectCopyIn.SuggestName(projects[list.SelectedIndex], destinationRoot);
        };
        name.TextChanged += (_, _) =>
        {
            if (copiedRoot != null) return;
            status.Foreground = new SolidColorBrush(ModernMutedInk);
            status.Text = string.IsNullOrWhiteSpace(name.Text) ? "" : $"The copy goes in {ProjectCopyIn.DestinationFor(name.Text, destinationRoot)}";
        };
        try
        {
            ShowProjects(sourceRoot, await Task.Run(() => ProjectCopyIn.FindProjects(sourceRoot)));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            ShowProjects(sourceRoot, []);
            from.Text = $"Spyro Editor's projects folder could not be read ({exception.Message}). Choose the folder of a project with Choose Another Folder….";
        }

        chooseFolder.Click += async (_, _) =>
        {
            string? folder;
            if (CopyProjectInFolderPickerOverrideForTesting != null) folder = await CopyProjectInFolderPickerOverrideForTesting();
            else
            {
                IReadOnlyList<IStorageFolder> picked = await dialog.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = "Choose a Spyro Editor project, or a folder of them", AllowMultiple = false });
                folder = picked.FirstOrDefault()?.Path.LocalPath;
            }
            if (string.IsNullOrWhiteSpace(folder)) return;
            try
            {
                // A project folder itself, or a folder that holds projects.
                IReadOnlyList<ProjectCopyIn.SourceProject> found = File.Exists(Path.Combine(folder, ProjectCopyIn.ManifestFileName))
                    ? ProjectCopyIn.FindProjects(Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)))!)
                        .Where(p => PathsEqual(p.RootPath, folder)).ToList()
                    : await Task.Run(() => ProjectCopyIn.FindProjects(folder));
                ShowProjects(folder, found);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                status.Text = $"That folder could not be read: {exception.Message}";
            }
        };
        cancel.Click += (_, _) => dialog.Close();
        close.Click += (_, _) => dialog.Close();
        open.Click += (_, _) => { openAfter = copiedRoot; dialog.Close(); };
        copy.Click += (_, _) =>
        {
            if (_copyingProjectIn || copiedRoot != null) return;
            if (list.SelectedIndex < 0 || list.SelectedIndex >= projects.Count)
            {
                status.Text = "Choose the project to copy.";
                return;
            }
            ProjectCopyIn.SourceProject chosen = projects[list.SelectedIndex];
            string copyName = (name.Text ?? "").Trim();
            string? refusal = ProjectCopyIn.RefusalFor(chosen.RootPath, destinationRoot, copyName);
            if (refusal != null)
            {
                status.Foreground = new SolidColorBrush(ModernRed);
                status.Text = refusal;
                return;
            }
            CopyProjectInWorkForTesting = CopyAsync(chosen, copyName);
        };
        async Task CopyAsync(ProjectCopyIn.SourceProject chosen, string copyName)
        {
            _copyingProjectIn = true;
            copy.IsEnabled = cancel.IsEnabled = chooseFolder.IsEnabled = list.IsEnabled = name.IsEnabled = games.IsEnabled = false;
            status.Foreground = new SolidColorBrush(ModernMutedInk);
            status.Text = $"Copying {chosen.DisplayName}…";
            bool includeGames = games.IsChecked == true;
            Progress<string> progress = new(text => { if (copiedRoot == null) status.Text = text; });
            Action<string>? fault = CopyProjectInFaultForTesting;
            try
            {
                ProjectCopyIn.Result result = await Task.Run(() => ProjectCopyIn.CopyAsync(
                    chosen.RootPath, destinationRoot, copyName, AppReleaseIdentity.DiagnosticVersion, includeGames, progress, fault));
                copiedRoot = result.ProjectRoot;
                EditorDiagnostics.RecordAction("Spyro Editor project copied in", $"{chosen.RootPath} -> {result.ProjectRoot}; {result.FilesCopied} files, {result.BytesCopied} bytes");
                status.Foreground = new SolidColorBrush(Color.FromRgb(31, 101, 65));
                status.Text = $"Copied {chosen.DisplayName} into {result.ProjectRoot} as \"{result.DisplayName}\": {Count(result.FilesCopied, "file")} ({result.BytesCopied / 1_048_576d:0.0} MB). " +
                              (result.LeftOut.Count == 0 ? "" : "Left out: " + string.Join("; ", result.LeftOut) + ". ") +
                              "The Spyro Editor project was not changed.";
                copy.IsVisible = cancel.IsVisible = false;
                open.IsVisible = close.IsVisible = true;
                if (_copyProjectInOffer != null) _copyProjectInOffer.IsVisible = false;
                await RememberCopyProjectInOfferAsync("copied");
                _statusText.Text = $"Copied the Spyro Editor project {chosen.DisplayName} in: {result.ProjectRoot}";
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException or InvalidDataException)
            {
                EditorDiagnostics.RecordWarning("Could not copy a Spyro Editor project in", exception.Message);
                status.Foreground = new SolidColorBrush(ModernRed);
                status.Text = $"Could not copy it: {exception.Message} Nothing was copied, and the Spyro Editor project was not changed.";
            }
            finally
            {
                _copyingProjectIn = false;
                if (copiedRoot == null)
                    copy.IsEnabled = cancel.IsEnabled = chooseFolder.IsEnabled = list.IsEnabled = name.IsEnabled = games.IsEnabled = true;
            }
        }
        dialog.Opened += (_, _) => list.Focus();
        await dialog.ShowDialog(this);
        if (openAfter != null)
            await OpenWorkspaceAsync(openAfter);
    }
}
