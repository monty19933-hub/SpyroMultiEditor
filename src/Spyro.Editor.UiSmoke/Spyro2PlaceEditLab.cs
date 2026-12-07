using System.Reflection;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Spyro.Editor.App.Views;
using Spyro.Editor.Core.Spyro2;

/// <summary><c>--spyro2-place-edit &lt;out folder&gt; &lt;Spyro 2 disc&gt; &lt;Spyro the Dragon disc&gt; &lt;spyro2-edits.json&gt; [place]</c> (lab,
/// both discs): a game with an extra homeworld opened on the Spyro 2 tab as the user opens it; the place (default 30) chosen
/// in Your game, its first gem holder moved in front of Spyro's start with the tab's own move, the edits saved, a picture
/// of the view, then Create BIN. Says the object's number and new place (world units) for the emulator.</summary>
internal static class Spyro2PlaceEditLab
{
    internal static void Run(string outFolder, string spyro2Disc, string spyro1Disc, string editsFile, int place)
    {
        Directory.CreateDirectory(outFolder);
        string root = Directory.CreateTempSubdirectory("spyro2-place-edit-").FullName;
        File.Copy(Path.Combine(Environment.CurrentDirectory, "spyro-level-catalog.json"), Path.Combine(root, "spyro-level-catalog.json"));
        Directory.CreateDirectory(Path.Combine(root, "_local", "spyro2"));
        // "-" for the edits: a game with no changes; the extra homeworld then made by Create > Extra Homeworld… (its
        // default plan, its places' new grounds from seed 2026).
        bool create = editsFile == "-";
        if (!create) File.Copy(editsFile, Spyro2Edits.WorkspacePath(root));
        Environment.CurrentDirectory = root;
        Environment.SetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE", root);
        Environment.SetEnvironmentVariable("SPYRO_EDITOR_RELEASE", "1");
        // SPYRO2_RG_YOTD: the Year of the Dragon disc (a game holding its looks, objects or songs).
        if (Environment.GetEnvironmentVariable("SPYRO2_RG_YOTD") is { Length: > 0 } yotd)
            Spyro.Editor.Core.Music.YearOfTheDragonDiscLocator.Configure(new Spyro.Editor.Core.Workspace.EditorWorkspace(root), yotd);
        var window = new MainWindow();
        window.Show(); Pump();
        ((TextBox)typeof(MainWindow).GetField("_discImagePathBox", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(window)!).Text = spyro1Disc;
        Find<Button>(window, "GameTabSpyro2").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
        MainWindow.Spyro2DiscPickerForTesting = () => { Spyro2DiscLocator.Configure(new Spyro.Editor.Core.Workspace.EditorWorkspace(root), spyro2Disc); return Task.CompletedTask; };
        ((MenuFlyout)Find<Button>(window, "Spyro2Menu").Flyout!).Items.OfType<MenuItem>().Single(i => (i.Header as string) == "Open Game…").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)); Pump();
        if (create)
        {
            Find<Button>(window, "Spyro2NavigatorLevel_1").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Wait(() => window.Spyro2LevelForTesting?.Index == 1, 300);
            window.ExtraHomeworldChoiceForTesting = () => [new MainWindow.ExtraHomeworldChoice(Spyro2NewWorld.DefaultName, 21, 27, 25, [(22, "Glass Grotto"), (23, "Prism Peaks")])];
            window.Spyro2ExtraHomeworldSeedForTesting = 2026;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var made = (Task)typeof(MainWindow).GetMethod("Spyro2ExtraHomeworldAsync", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(window, [])!;
            Wait(() => made.IsCompleted, 1200);
            made.GetAwaiter().GetResult();
            Console.WriteLine($"CREATE EXTRA HOMEWORLD ({clock.Elapsed.TotalMinutes:0.0} min): {Status(window)}");
            foreach (int p in new[] { 29, 30, 31 })
                Console.WriteLine($"  place {p}: {window.Spyro2EditsForTesting.Find(p)?.NewGround?.Name ?? "no new ground"}, imported {window.Spyro2EditsForTesting.Find(p)?.Imported?.Objects.Count ?? 0}");
        }
        var rows = window.GetLogicalDescendants().OfType<Button>().Where(b => b.Name?.StartsWith("Spyro2NavigatorLevel_", StringComparison.Ordinal) == true).Select(b => b.Name!).ToList();
        Console.WriteLine($"Your game lists {rows.Count} levels; the extra homeworld's: {string.Join(", ", rows.Where(r => int.Parse(r[21..]) >= 29))}");
        Find<Button>(window, "Spyro2NavigatorLevel_" + place).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Wait(() => window.Spyro2LevelForTesting?.Index == place, 300);
        var view = Find<EditorViewport>(window, "Spyro2Viewport");
        Console.WriteLine($"opened {Find<TextBlock>(window, "Spyro2LevelTitle").Text} (place {place}): {view.Mobys.Count} markers; status: {Status(window)}");
        var start = view.Mobys.First(m => m.Label == "Spyro's start");
        var holder = view.Mobys.First(m => m.CandidateKind is "basket" or "vase" or "chest" or "container");
        double a = start.YawByte / 256.0 * Math.PI * 2;
        float tx = start.Position.X + (float)Math.Cos(a) * 180, ty = start.Position.Y + (float)Math.Sin(a) * 180, tz = start.Position.Z - 22;
        var before = holder.Position;
        window.MoveSpyro2Object(holder, tx - before.X, ty - before.Y, tz - before.Z); Pump();
        window.SaveSpyro2Edits();
        var change = window.Spyro2EditsForTesting.Find(place)?.Find(holder.TrueIndex);
        Console.WriteLine($"MOVED object {holder.TrueIndex} ({holder.Label}, {holder.CandidateKind}) from {before} to {change?.Position} (in front of Spyro's start {start.Position}, heading {start.YawByte}); edits saved under level {window.Spyro2EditsForTesting.Find(place)?.Level}");
        view.ResetView(); Pump(); window.InvalidateVisual(); Pump();
        using (var image = window.CaptureRenderedFrame()) image?.Save(Path.Combine(outFolder, $"editor-place{place}-moved.png"));
        string games = Path.Combine(root, "made-games"); Directory.CreateDirectory(games);
        MainWindow.Spyro2OutputFolderForTesting = games;
        List<string> problems = [];
        MainWindow.Spyro2ProblemsForTesting = p => problems.AddRange(p);
        MainWindow.GroundingAnswerForTesting = (text, _) => { Console.WriteLine("grounding notice: " + text.Replace('\n', ' ')); return 0; };
        MainWindow.LeaveOutAnswerForTesting = _ => false;
        var build = window.CreateSpyro2BinAsync(); Wait(() => build.IsCompleted, 1200);
        Console.WriteLine("Create BIN: " + Status(window) + (problems.Count > 0 ? " | " + string.Join(" | ", problems) : ""));
        var final = window.Spyro2EditsForTesting.Find(place)?.Find(holder.TrueIndex)?.Position;
        Console.WriteLine($"FINAL object {holder.TrueIndex} at {final} (editor units; world x16: {(final is { } f ? $"{f.X * 16:0} {f.Y * 16:0} {f.Z * 16:0}" : "-")})");
        if (window.Spyro2LastCueForTesting is { } cue && File.Exists(cue) && problems.Count == 0)
        {
            string target = Path.Combine(outFolder, "spyro2-place-edit.bin");
            File.Move(Path.ChangeExtension(cue, ".bin"), target, overwrite: true);
            File.WriteAllText(Path.ChangeExtension(target, ".cue"), "FILE \"spyro2-place-edit.bin\" BINARY\n  TRACK 01 MODE2/2352\n    INDEX 01 00:00:00\n");
            File.Copy(Spyro2Edits.WorkspacePath(root), Path.Combine(outFolder, "spyro2-edits.json"), overwrite: true);
            Console.WriteLine("RESULT BUILT " + target);
        }
        else Console.WriteLine("RESULT REFUSED " + string.Join(" | ", problems));
        MainWindow.Spyro2ProblemsForTesting = null; MainWindow.GroundingAnswerForTesting = null; MainWindow.LeaveOutAnswerForTesting = null;
        window.Close(); Pump();
        try { Directory.Delete(root, true); } catch (IOException) { }
    }

    private static string Status(MainWindow w) => ((TextBlock)typeof(MainWindow).GetField("_spyro2Status", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(w)!).Text ?? "";
    private static void Pump() { for (int i = 0; i < 3; i++) { Dispatcher.UIThread.RunJobs(); Thread.Sleep(5); } }
    private static void Wait(Func<bool> done, int seconds)
    {
        var until = DateTime.UtcNow.AddSeconds(seconds);
        while (!done()) { Dispatcher.UIThread.RunJobs(); Thread.Sleep(10); if (DateTime.UtcNow > until) throw new TimeoutException("The place-edit lab timed out."); }
        Pump();
    }
    private static T Find<T>(Control root, string name) where T : Control => root.GetLogicalDescendants().OfType<T>().First(c => c.Name == name);
}
