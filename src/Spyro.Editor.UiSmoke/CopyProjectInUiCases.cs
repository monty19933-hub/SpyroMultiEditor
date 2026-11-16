using System.Diagnostics;
using System.Reflection;
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Spyro.Editor.App.Views;
using Spyro.Editor.Core.Persistence;
using Spyro.Editor.Core.Product;

/// <summary>☰ › Copy a Spyro Editor Project In… (Spyro Multi-Editor), through the editor, with temporary folders only.
/// <c>--copy-project-in-ui-only</c> needs no disc. Spyro Editor (the default build) has neither the command nor the bar.
/// As the Multi-Editor, with nothing but its own empty project: the bar offers the copy; Not Now is remembered. The
/// dialog lists the Spyro Editor projects of a stand-in Documents/Spyro Editor/Projects, suggests a free name, refuses
/// a name whose project exists, and a copy that fails leaves nothing; then the copy is made (the work, the chosen game,
/// what was read from the disc; not the app's files, the compiled stages or the games), Open It Now opens it, and the
/// Spyro Editor project is exactly as it was throughout. With a project of its own the bar is no longer offered.</summary>
internal static class CopyProjectInUiCases
{
    private static int _checks;
    private const string Command = "Copy a Spyro Editor Project In…";

    internal static void Run()
    {
        _checks = 0;
        string home = Directory.CreateTempSubdirectory("spyro-copy-in-ui-").FullName;
        var (workspace, _, _, _, _, before, directoryBefore) = ClearProjectUiCases.PrepareProject(home, null);
        // The Multi-Editor's projects folder is the one its project is in; its settings and logs are the isolated ones.
        string projects = Path.GetDirectoryName(workspace)!;
        Environment.SetEnvironmentVariable("SPYRO_EDITOR_PROJECTS_ROOT", projects);
        string settings = Path.Combine(Environment.GetEnvironmentVariable("SPYRO_EDITOR_DATA_ROOT")!, "Settings");
        string marker = Path.Combine(settings, "copy-in-offer.json");

        // A stand-in for Documents/Spyro Editor/Projects: two projects and a folder that is not one.
        string sourceProjects = Path.Combine(home, "Spyro Editor", "Projects");
        string source = MakeProject(sourceProjects, "default-project", "Default Project", DateTimeOffset.UtcNow);
        MakeProject(sourceProjects, "lost-fleet", "Lost Fleet", DateTimeOffset.UtcNow.AddDays(-2));
        Write(Path.Combine(sourceProjects, "notes"), "readme.txt", "not a project");
        Write(source, "stonehill-level-text-edit-plan.json", "{\"name\":\"ROCKY HILL\"}");
        Write(source, "spyro-moves.json", "{\"hover\":true}");
        Write(source, "_local/settings/source-disc.json", "{\"imagePath\":\"/games/Spyro the Dragon (USA).bin\"}");
        Write(source, "_local/.app/support-ownership.json", "{}");
        Write(source, "_local/authored-native/stage.dat", new string('n', 2048));
        Write(source, "support/spyro-level-catalog.json", "{}");
        Write(source, "output/Spyro Editor - All Saved Edits.bin", new string('b', 4096));
        Write(source, "editor-cache/index.json", "read from the disc");
        string[] sourceBefore = Listing(sourceProjects);

        var windows = new List<MainWindow>();
        MainWindow OpenWindow()
        {
            MainWindow window = new() { Width = 1440, Height = 900 };
            windows.Add(window);
            window.OpenPathOverrideForTesting = _ => { };
            window.Show();
            WaitIdle(window);
            Run(window.CopyProjectInOfferCheckForTesting, "the check for the copy-in offer");
            Pump(10);
            return window;
        }
        void CloseWindow(MainWindow window)
        {
            foreach (Window other in window.OwnedWindows.ToArray()) other.Close();
            if (window.IsVisible) window.Close();
            Pump(10);
        }
        try
        {
            // ---- Spyro Editor (the default build): no command, no bar ----
            MainWindow editor = OpenWindow();
            if (!SamePath(Get<Spyro.Editor.Core.Workspace.EditorWorkspace>(editor, "_workspace").RootPath, workspace))
                throw new InvalidOperationException("The editor opened another folder than the test project; stopping before any change.");
            Check(ReferenceEquals(ProductIdentity.Current, ProductIdentity.SpyroEditor) && MenuItem(editor) == null && !editor.CopyProjectInOfferForTesting!.IsVisible,
                "Spyro Editor has no copy-in command and no bar");
            CloseWindow(editor);

            using IDisposable asMultiEditor = ProductIdentity.UseForTesting(ProductIdentity.MultiEditor);

            // ---- the Multi-Editor with only its own empty project: the bar; Not Now is remembered ----
            MainWindow first = OpenWindow();
            Check(MenuItem(first) != null, "the Multi-Editor's ☰ menu has " + Command);
            Border offer = first.CopyProjectInOfferForTesting!;
            Check(offer.IsVisible && Find<TextBlock>(offer, "CopyProjectInOfferText").Text!.Contains("keeps its own projects, apart from Spyro Editor's", StringComparison.Ordinal),
                "with no project of its own it offers to copy one in");
            Click(Find<Button>(offer, "CopyProjectInOfferNotNow"));
            Pump(20);
            Check(!offer.IsVisible && File.Exists(marker) && File.ReadAllText(marker).Contains("dismissed", StringComparison.Ordinal) &&
                  Status(first).Contains("stays in the ☰ menu", StringComparison.Ordinal), "Not Now hides it, says where the command is and is remembered");
            CloseWindow(first);
            MainWindow second = OpenWindow();
            Check(!second.CopyProjectInOfferForTesting!.IsVisible, "once answered, the bar is not offered again");
            CloseWindow(second);
            File.Delete(marker);

            // ---- the dialog ----
            MainWindow window = OpenWindow();
            window.CopyProjectInSourceRootOverrideForTesting = sourceProjects;
            Check(window.CopyProjectInOfferForTesting!.IsVisible, "(the answer forgotten, the bar is offered again)");
            string[] projectsBefore = Listing(projects);
            Click(Find<Button>(window.CopyProjectInOfferForTesting!, "CopyProjectInOfferCopy"));
            Window dialog = WaitForDialog(window);
            ListBox list = Find<ListBox>(dialog, "CopyProjectInList");
            TextBox name = Find<TextBox>(dialog, "CopyProjectInName");
            TextBlock status = Find<TextBlock>(dialog, "CopyProjectInStatus");
            string[] items = [.. list.ItemsSource!.Cast<object>().Select(i => i.ToString()!)];
            Console.WriteLine("     " + string.Join(" | ", items));
            Check(items.Length == 2 && items[0].StartsWith("Default Project  (default-project)", StringComparison.Ordinal) && items[1].StartsWith("Lost Fleet  (lost-fleet)", StringComparison.Ordinal) &&
                  Find<TextBlock>(dialog, "CopyProjectInFrom").Text!.Contains(sourceProjects, StringComparison.Ordinal),
                "it lists Spyro Editor's two projects, most recent first, and not the folder that is not one");
            Check(Find<TextBlock>(dialog, "CopyProjectInExplanation").Text!.Contains("only read: it is not changed, moved or locked", StringComparison.Ordinal),
                "it says the Spyro Editor project is only read");
            Check(list.SelectedIndex == 0 && name.Text == "Default Project (from Spyro Editor)", "beside its own default project it suggests \"Default Project (from Spyro Editor)\"");
            Check(Find<CheckBox>(dialog, "CopyProjectInGames").IsChecked == false, "the games it made are not copied unless asked");

            name.Text = "Default Project"; Pump(5);
            Click(Find<Button>(dialog, "CopyProjectInCopy"));
            Pump(10);
            Check((status.Text ?? "").Contains("is already in", StringComparison.Ordinal) && (status.Text ?? "").Contains("never replaces a project", StringComparison.Ordinal) &&
                  Listing(projects).SequenceEqual(projectsBefore), "the name of a project it has is refused, and nothing changes: " + status.Text);
            name.Text = "DEFAULT-project!"; Pump(5);
            Click(Find<Button>(dialog, "CopyProjectInCopy"));
            Pump(10);
            Check((status.Text ?? "").Contains("is already in", StringComparison.Ordinal) && Listing(projects).SequenceEqual(projectsBefore), "so is the same name in other letters");

            window.CopyProjectInFaultForTesting = path => { if (path.StartsWith("editor-cache", StringComparison.Ordinal)) throw new IOException("The disk refused."); };
            name.Text = "From Spyro Editor"; Pump(5);
            Click(Find<Button>(dialog, "CopyProjectInCopy"));
            Run(window.CopyProjectInWorkForTesting, "the failing copy"); Pump(20);
            Check((status.Text ?? "").StartsWith("Could not copy it: The disk refused.", StringComparison.Ordinal) && (status.Text ?? "").Contains("Nothing was copied", StringComparison.Ordinal) &&
                  Listing(projects).SequenceEqual(projectsBefore) && Listing(sourceProjects).SequenceEqual(sourceBefore) && Find<Button>(dialog, "CopyProjectInCopy").IsEnabled,
                "a copy that fails says so, leaves nothing, changes nothing and can be tried again");
            window.CopyProjectInFaultForTesting = null;

            Click(Find<Button>(dialog, "CopyProjectInCopy"));
            Run(window.CopyProjectInWorkForTesting, "the copy"); Pump(20);
            string copy = Path.Combine(projects, "from-spyro-editor");
            Console.WriteLine("     " + status.Text);
            Check((status.Text ?? "").StartsWith("Copied Default Project into " + copy, StringComparison.Ordinal) && (status.Text ?? "").Contains("The Spyro Editor project was not changed", StringComparison.Ordinal) &&
                  (status.Text ?? "").Contains("Left out: the games it made (1 file", StringComparison.Ordinal), "it says what it copied, where, and what it left out");
            Check(File.Exists(Path.Combine(copy, "stonehill-level-text-edit-plan.json")) && File.Exists(Path.Combine(copy, "spyro-moves.json")) &&
                  File.Exists(Path.Combine(copy, "_local", "settings", "source-disc.json")) && File.Exists(Path.Combine(copy, "editor-cache", "index.json")) &&
                  !Directory.Exists(Path.Combine(copy, "support")) && !Directory.Exists(Path.Combine(copy, "_local", ".app")) && !Directory.Exists(Path.Combine(copy, "_local", "authored-native")) &&
                  Directory.Exists(Path.Combine(copy, "output")) && !Directory.EnumerateFileSystemEntries(Path.Combine(copy, "output")).Any(),
                "the copy has the work, the chosen game and what was read from the disc; not Spyro Editor's own files, the compiled stages or the games");
            var manifest = JsonSerializer.Deserialize<EditorProjectManifest>(File.ReadAllText(Path.Combine(copy, "spyro-project.json")), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
            Check(manifest.ProjectId == "from-spyro-editor" && manifest.DisplayName == "From Spyro Editor" && manifest.MigratedFrom.Contains(source, StringComparison.Ordinal),
                "its manifest is its own and says where it came from");
            Check(Listing(sourceProjects).SequenceEqual(sourceBefore), "the Spyro Editor project is exactly as it was (every file, size and date; nothing added)");
            Check(!Directory.EnumerateDirectories(projects).Any(d => Path.GetFileName(d).StartsWith(".copying-", StringComparison.Ordinal)), "no half-made copy is left");
            Check(Find<Button>(dialog, "CopyProjectInOpen").IsVisible && !Find<Button>(dialog, "CopyProjectInCopy").IsVisible && !window.CopyProjectInOfferForTesting!.IsVisible &&
                  File.ReadAllText(marker).Contains("copied", StringComparison.Ordinal), "it offers to open the copy, and the bar goes");

            Click(Find<Button>(dialog, "CopyProjectInOpen"));
            var clock = Stopwatch.StartNew();
            while ((!SamePath(Get<Spyro.Editor.Core.Workspace.EditorWorkspace>(window, "_workspace").RootPath, copy) || Get<bool>(window, "_workspaceTransitionBusy")) &&
                   clock.Elapsed < TimeSpan.FromSeconds(60)) Pump();
            WaitIdle(window);
            Check(SamePath(Get<Spyro.Editor.Core.Workspace.EditorWorkspace>(window, "_workspace").RootPath, copy) && !window.OwnedWindows.Any(w => w.Name == "CopyProjectInDialog"),
                "Open It Now opens the copy: " + Status(window));

            // ---- again from the menu: the copy's name is now taken ----
            MenuItem(window)!.RaiseEvent(new RoutedEventArgs(Avalonia.Controls.MenuItem.ClickEvent));
            dialog = WaitForDialog(window);
            name = Find<TextBox>(dialog, "CopyProjectInName");
            status = Find<TextBlock>(dialog, "CopyProjectInStatus");
            string[] afterCopy = Listing(projects);
            name.Text = "from spyro editor"; Pump(5);
            Click(Find<Button>(dialog, "CopyProjectInCopy")); Pump(10);
            Check((status.Text ?? "").Contains("is already in", StringComparison.Ordinal) && Listing(projects).SequenceEqual(afterCopy), "a second copy under the same name is refused");
            Click(Find<Button>(dialog, "CopyProjectInCancel")); Pump(20);
            Check(!window.OwnedWindows.Any(w => w.Name == "CopyProjectInDialog") && Listing(projects).SequenceEqual(afterCopy), "Cancel closes it and copies nothing");
            CloseWindow(window);

            // ---- with a project of its own, the bar is no longer offered ----
            File.Delete(marker);
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE", workspace);
            MainWindow last = OpenWindow();
            Check(!last.CopyProjectInOfferForTesting!.IsVisible && MenuItem(last) != null, "with a project that holds work the bar is not offered; the command stays in ☰");
            CloseWindow(last);
            Check(Listing(sourceProjects).SequenceEqual(sourceBefore), "and the Spyro Editor projects were never touched");
            Console.WriteLine($"COPY_PROJECT_IN_UI_OK checks={_checks}");
        }
        finally
        {
            foreach (MainWindow open in windows) CloseWindow(open);
            Environment.CurrentDirectory = directoryBefore;
            foreach (var (variable, value) in before) Environment.SetEnvironmentVariable(variable, value);
            try { Directory.Delete(home, recursive: true); } catch (IOException) { }
        }
    }

    private static MenuItem? MenuItem(MainWindow window) =>
        ((MenuFlyout)Find<Button>(window, "EditorFileMenu").Flyout!).Items.OfType<MenuItem>().SingleOrDefault(i => i.Header?.ToString() == Command);

    private static Window WaitForDialog(MainWindow owner)
    {
        var clock = Stopwatch.StartNew();
        while (!owner.OwnedWindows.Any(w => w.Name == "CopyProjectInDialog") && clock.Elapsed < TimeSpan.FromSeconds(30)) Pump();
        Window dialog = owner.OwnedWindows.Single(w => w.Name == "CopyProjectInDialog");
        Pump(20);
        return dialog;
    }

    private static string MakeProject(string root, string folder, string displayName, DateTimeOffset lastOpened)
    {
        string path = Path.Combine(root, folder);
        Directory.CreateDirectory(path);
        var manifest = new EditorProjectManifest(1, folder, displayName, DateTimeOffset.UtcNow.AddDays(-30), lastOpened, "Spyro Editor 2.6 (2.6.0)", "");
        File.WriteAllText(Path.Combine(path, "spyro-project.json"), JsonSerializer.Serialize(manifest, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true }));
        return path;
    }

    private static void Write(string root, string relative, string text)
    {
        string path = Path.Combine(root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    /// <summary>Every file and folder under <paramref name="root"/> with its size and date, sorted.</summary>
    private static string[] Listing(string root) =>
        [.. new DirectoryInfo(root).EnumerateFileSystemInfos("*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = 0 })
            .Select(e => e is FileInfo f ? $"{Path.GetRelativePath(root, f.FullName)} {f.Length} {f.LastWriteTimeUtc:O}" : Path.GetRelativePath(root, e.FullName) + "/")
            .OrderBy(s => s, StringComparer.Ordinal)];

    /// <summary>Until the window has settled on its first screen.</summary>
    private static void WaitIdle(MainWindow window)
    {
        var quiet = Stopwatch.StartNew(); var total = Stopwatch.StartNew();
        while (total.Elapsed < TimeSpan.FromSeconds(300))
        {
            Dispatcher.UIThread.RunJobs(); Thread.Sleep(10);
            bool busy = Get<bool>(window, "_loadingLevel") || Get<bool>(window, "_handlingLevelSelection") || Get<int>(window, "_levelSelectionAsyncInFlight") > 0;
            if (busy) quiet.Restart();
            else if (quiet.Elapsed > TimeSpan.FromSeconds(1.5)) return;
        }
        throw new TimeoutException("The editor did not become idle.");
    }

    private static void Run(Task task, string what)
    {
        var clock = Stopwatch.StartNew();
        while (!task.IsCompleted && clock.Elapsed < TimeSpan.FromMinutes(5)) { Dispatcher.UIThread.RunJobs(); Thread.Sleep(15); }
        if (!task.IsCompleted) throw new TimeoutException(what + " did not finish.");
        task.GetAwaiter().GetResult();
    }

    private static bool SamePath(string a, string b) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(a)) == Path.TrimEndingDirectorySeparator(Path.GetFullPath(b));
    private static string Status(MainWindow window) => Get<TextBlock>(window, "_statusText").Text ?? "";
    private static void Click(Button button) { button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, button)); Pump(5); }
    private static T Get<T>(MainWindow w, string name) => (T)typeof(MainWindow).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(w)!;
    private static T Find<T>(Control root, string name) where T : Control =>
        root.GetLogicalDescendants().OfType<T>().FirstOrDefault(c => c.Name == name) ?? throw new InvalidOperationException("Missing control " + name);
    private static void Pump(int times = 1) { for (int i = 0; i < times; i++) { Dispatcher.UIThread.RunJobs(); Thread.Sleep(5); } }
    private static void Check(bool condition, string label) { _checks++; if (!condition) throw new InvalidOperationException("Copy project in UI: " + label); Console.WriteLine("ok   " + label); }
}
