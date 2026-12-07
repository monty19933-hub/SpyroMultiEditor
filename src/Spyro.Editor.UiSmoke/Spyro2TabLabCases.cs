using System.Diagnostics;
using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Spyro.Editor.App.Views;
using Spyro.Editor.Core.Levels;

/// <summary>Lab only (needs the user's discs, never in the gate): how fast the two game tabs' views draw while the camera
/// moves, on Release builds. Each frame is drawn twice over: recorded (the editor's own drawing code, on the UI thread)
/// and rasterized (Skia painting the recorded drawing into pixels). Spyro the Dragon's view is measured on its level of
/// about the same size for comparison.</summary>
internal static class Spyro2TabLabCases
{
    /// <summary>Per view: the ground alone (objects hidden) and the whole frame, median and 90th percentile.</summary>
    internal sealed record Timing(string Game, string Level, string View, int Frames, double GroundMedian, double GroundP90, double FrameMedian, double FrameP90, string Note = "")
    {
        public override string ToString() =>
            $"{Game,-8} {Level,-16} {View,-12} frames {Frames,3}  ground {GroundMedian,7:0.0} ms (p90 {GroundP90,7:0.0})  whole frame {FrameMedian,7:0.0} ms (p90 {FrameP90,7:0.0}) = {1000 / Math.Max(0.1, FrameMedian),5:0.0} frames/s{Note}";
    }

    /// <summary>--spyro2-view-timing &lt;Spyro 2 disc&gt; &lt;out folder&gt; [Spyro the Dragon disc] [Spyro 2 level indices, comma separated]</summary>
    internal static void RunTiming(string spyro2Disc, string outDir, string? usaDisc, string levelList)
    {
        outDir = Path.GetFullPath(outDir);
        Directory.CreateDirectory(outDir);
        var window = OpenWindow(outDir, usaDisc);
        var results = new List<Timing>();
        try
        {
            if (usaDisc != null)
            {
                foreach (string key in new[] { "stonehill", "artisans" })
                {
                    LevelDefinition level = Get<LevelCatalog>(window, "_retailCatalog").FindByKey(key)!;
                    var load = (Task)Invoke(window, "SelectLevelAsync", level, null)!;
                    Wait(() => load.IsCompleted, 600);
                    WaitIdle(window);
                    // Its pictures are read in the background after the level opens.
                    var settle = Stopwatch.StartNew();
                    while (settle.Elapsed < TimeSpan.FromSeconds(12)) { Pump(); Thread.Sleep(20); }
                    var view = Get<EditorViewport>(window, "_viewport");
                    // The level actually shown (named as the window names it).
                    string shown = window.CaptureEditorShellSessionSnapshotForTesting().CurrentLevel?.DisplayName ?? level.DisplayName;
                    Console.WriteLine($"Spyro 1 {shown}: {view.Geometry?.Polygons.Count} faces, {view.Mobys.Count} objects, view {view.Bounds.Width:0}x{view.Bounds.Height:0}");
                    results.AddRange(Measure(view, "Spyro 1", shown, outDir));
                }
            }

            window.SelectEditorGame(EditorGame.Spyro2); Pump();
            MainWindow.Spyro2DiscPickerForTesting = () =>
            {
                Spyro.Editor.Core.Spyro2.Spyro2DiscLocator.Configure(new Spyro.Editor.Core.Workspace.EditorWorkspace(Environment.GetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE")!), spyro2Disc);
                return Task.CompletedTask;
            };
            var menu = Find<Button>(window, "Spyro2Menu");
            ((MenuFlyout)menu.Flyout!).Items.OfType<MenuItem>().Single(i => (i.Header as string) == "Open Game…").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Pump();
            var s2view = Find<EditorViewport>(window, "Spyro2Viewport");
            foreach (int index in levelList.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse))
            {
                var sw = Stopwatch.StartNew();
                Find<Button>(window, "Spyro2NavigatorLevel_" + index).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Wait(() => window.Spyro2LevelForTesting?.Index == index, 300);
                Pump();
                string name = window.Spyro2LevelForTesting!.Name;
                Console.WriteLine($"Spyro 2 {name}: opened in {sw.Elapsed.TotalSeconds:0.0} s; {s2view.Geometry?.Polygons.Count} faces, {s2view.Mobys.Count} objects, view {s2view.Bounds.Width:0}x{s2view.Bounds.Height:0}");
                // The objects' pictures are made in the background after the level opens (or found in the cache).
                sw.Restart();
                Wait(() => window.Spyro2IconsPendingForTesting == 0, 300);
                int pictured = s2view.Mobys.Count(m => window.Spyro2IconForTesting(m) != null);
                Console.WriteLine($"  pictures ready after {sw.Elapsed.TotalSeconds:0.0} s: {pictured} of {s2view.Mobys.Count} objects shown with their own picture");
                // SPYRO2_TIMING_OLD=1: the view as it was before 2026-11-16 (ground face by face, coloured markers), for a
                // before/after table measured with the same moves.
                bool old = Environment.GetEnvironmentVariable("SPYRO2_TIMING_OLD") == "1";
                if (old) { s2view.BatchAuthoredTerrain = false; s2view.MobyIconSource = null; }
                results.AddRange(Measure(s2view, "Spyro 2", name + (old ? " (old)" : ""), outDir));
                if (old) { s2view.BatchAuthoredTerrain = true; s2view.MobyIconSource = window.Spyro2IconForTesting; }
                // The window: the Objects list with pictures, a gem selected (its picture in the Selected box).
                var tabs = Find<TabControl>(window, "Spyro2WorkspaceTabs");
                tabs.SelectedIndex = 1; Pump();
                var list = Find<ListBox>(window, "Spyro2ObjectList");
                list.SelectedIndex = Math.Min(list.ItemCount - 1, 3); Pump();
                Shot(window, Path.Combine(outDir, $"spyro2-{name.Replace(" ", "").Replace("'", "").ToLowerInvariant()}-window.png"));
            }
        }
        finally
        {
            MainWindow.Spyro2DiscPickerForTesting = null;
            try { window.Close(); Pump(); } catch { }
        }
        string report = string.Join("\n", results.Select(r => r.ToString()));
        Console.WriteLine(report);
        File.WriteAllText(Path.Combine(outDir, $"timings-{DateTime.Now:yyyyMMdd-HHmmss}.txt"), report + "\n");
        Console.WriteLine("SPYRO2_VIEW_TIMING_OK");
    }

    /// <summary>--spyro2-buttons-lab &lt;Spyro 2 disc&gt; &lt;out folder&gt;: the owner's way to the random buttons — the disc
    /// opened, Summer Forest (the first level shown) open, then Objects › Random Objects… and Create › Random Level
    /// Here… pressed as a click would press them. Says what each did: a window, a message, the status line, how long.</summary>
    internal static void RunButtons(string spyro2Disc, string outDir)
    {
        outDir = Path.GetFullPath(outDir);
        Directory.CreateDirectory(outDir);
        var window = OpenWindow(outDir, null);
        try
        {
            window.SelectEditorGame(EditorGame.Spyro2); Pump();
            MainWindow.Spyro2DiscPickerForTesting = () =>
            {
                Spyro.Editor.Core.Spyro2.Spyro2DiscLocator.Configure(new Spyro.Editor.Core.Workspace.EditorWorkspace(Environment.GetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE")!), spyro2Disc);
                return Task.CompletedTask;
            };
            var menu = Find<Button>(window, "Spyro2Menu");
            ((MenuFlyout)menu.Flyout!).Items.OfType<MenuItem>().Single(i => (i.Header as string) == "Open Game…").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Pump();
            foreach (int index in new[] { 0, 1 })
            {
                Find<Button>(window, "Spyro2NavigatorLevel_" + index).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Wait(() => window.Spyro2LevelForTesting?.Index == index, 120);
                string name = window.Spyro2LevelForTesting!.Name;
                var tabs = Find<TabControl>(window, "Spyro2WorkspaceTabs");
                tabs.SelectedIndex = 1; Pump();

                // Objects › Random Objects…
                var status = Find<TextBlock>(window, "Spyro2Status");
                string before = status.Text ?? "";
                var button = Find<Button>(window, "Spyro2RandomObjects");
                Console.WriteLine($"{name}: Random Objects… enabled={button.IsEnabled}");
                var sw = Stopwatch.StartNew();
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                for (int i = 0; i < 50 && window.OwnedWindows.Count == 0; i++) { Pump(); Thread.Sleep(20); }
                Console.WriteLine($"  after the click: windows {string.Join(", ", window.OwnedWindows.Select(w => w.Title))}; status \"{status.Text}\" (was \"{before}\")");
                if (window.OwnedWindows.FirstOrDefault() is Window dialog)
                {
                    Shot(dialog, Path.Combine(outDir, $"random-objects-{index:00}-window.png"));
                    var go = dialog.GetLogicalDescendants().OfType<Button>().FirstOrDefault(b => b.Content as string is "Place Them" or "Randomize" or "OK" or "Open Glimmer");
                    if (go != null)
                    {
                        sw.Restart();
                        go.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        var until = DateTime.UtcNow.AddMinutes(10);
                        while (button.IsEnabled == false || (status.Text ?? "").StartsWith("Arranging", StringComparison.Ordinal))
                        { Pump(); Thread.Sleep(20); if (DateTime.UtcNow > until) break; }
                        Console.WriteLine($"  pressed \"{go.Content}\": {sw.Elapsed.TotalSeconds:0.0} s; status \"{status.Text}\"; windows now {window.OwnedWindows.Count}");
                    }
                    else foreach (var w in window.OwnedWindows.ToList()) w.Close();
                    Pump();
                }

                // Create › Random Level Here…
                var create = Find<Button>(window, "Spyro2CreateMenu");
                var item = ((MenuFlyout)create.Flyout!).Items.OfType<MenuItem>().Single(i => (i.Header as string) == "Random Level…");
                before = status.Text ?? "";
                item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                for (int i = 0; i < 50 && window.OwnedWindows.Count == 0; i++) { Pump(); Thread.Sleep(20); }
                Console.WriteLine($"  Random Level Here…: windows {string.Join(", ", window.OwnedWindows.Select(w => w.Title))}; status \"{status.Text}\" (was \"{before}\")");
                for (int step = 0; step < 3 && window.OwnedWindows.FirstOrDefault() is Window w; step++)
                {
                    Shot(w, Path.Combine(outDir, $"random-level-{index:00}-window-{step}.png"));
                    Console.WriteLine($"  window \"{w.Title}\": " + string.Join(" | ", w.GetLogicalDescendants().OfType<TextBlock>().Select(t => t.Text).Where(t => !string.IsNullOrWhiteSpace(t))));
                    // A notice offering the nearest level that works: take it (the New Ground window should follow).
                    if (w.Name == "Spyro2Notice" && w.GetLogicalDescendants().OfType<Button>().FirstOrDefault(b => b.Name == "Spyro2NoticeButton0") is { } offer && (offer.Content as string)?.StartsWith("Open ") == true)
                    {
                        Console.WriteLine($"  pressing \"{offer.Content}\"");
                        offer.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        for (int i = 0; i < 300 && (window.OwnedWindows.Contains(w) || window.OwnedWindows.Count == 0); i++) { Pump(); Thread.Sleep(20); }
                        Console.WriteLine($"  then: level {window.Spyro2LevelForTesting?.Name}; windows {string.Join(", ", window.OwnedWindows.Select(o => o.Title))}");
                        continue;
                    }
                    w.Close();
                    Pump();
                }
                Pump();
            }
        }
        finally
        {
            MainWindow.Spyro2DiscPickerForTesting = null;
            try { window.Close(); Pump(); } catch { }
        }
        Console.WriteLine("SPYRO2_BUTTONS_LAB_OK");
    }

    /// <summary>--spyro2-icons-lab &lt;Spyro 2 disc&gt; &lt;out folder&gt; [Spyro the Dragon disc]: the pictures where Spyro the Dragon's
    /// tab has icons: the view, the Objects list, the Selected box and the Add Object window (a Spyro 2 level's kinds, then
    /// Spyro the Dragon's), shot once their pictures are made.</summary>
    internal static void RunIcons(string spyro2Disc, string outDir, string? usaDisc, string levelList)
    {
        outDir = Path.GetFullPath(outDir);
        Directory.CreateDirectory(outDir);
        var window = OpenWindow(outDir, usaDisc);
        try
        {
            window.SelectEditorGame(EditorGame.Spyro2); Pump();
            MainWindow.Spyro2DiscPickerForTesting = () =>
            {
                Spyro.Editor.Core.Spyro2.Spyro2DiscLocator.Configure(new Spyro.Editor.Core.Workspace.EditorWorkspace(Environment.GetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE")!), spyro2Disc);
                return Task.CompletedTask;
            };
            ((MenuFlyout)Find<Button>(window, "Spyro2Menu").Flyout!).Items.OfType<MenuItem>().Single(i => (i.Header as string) == "Open Game…").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Pump();
            var view = Find<EditorViewport>(window, "Spyro2Viewport");
            foreach (int index in levelList.Split(',').Select(int.Parse))
            {
                Find<Button>(window, "Spyro2NavigatorLevel_" + index).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Wait(() => window.Spyro2LevelForTesting?.Index == index, 300);
                var sw = Stopwatch.StartNew();
                Wait(() => window.Spyro2IconsPendingForTesting == 0, 300);
                string name = window.Spyro2LevelForTesting!.Name;
                int pictured = view.Mobys.Count(m => window.Spyro2IconForTesting(m) != null);
                Console.WriteLine($"{name}: pictures ready in {sw.Elapsed.TotalSeconds:0.0} s; {pictured} of {view.Mobys.Count} objects drawn with a picture or symbol");
                var tabs = Find<TabControl>(window, "Spyro2WorkspaceTabs"); tabs.SelectedIndex = 1; Pump();
                var list = Find<ListBox>(window, "Spyro2ObjectList"); list.SelectedIndex = Math.Min(list.ItemCount - 1, 2); Pump();
                Set(view, "_zoom", 2.4); Pump();
                Shot(window, Path.Combine(outDir, $"window-{index:00}.png"));
                view.SetViewMode(ViewportViewMode.Fly3D); Pump();
                Shot(window, Path.Combine(outDir, $"window-{index:00}-game-camera.png"));
                view.SetViewMode(ViewportViewMode.Map); view.ResetView(); Pump();
            }
            // The Add Object window: this level's own kinds, another level's, then Spyro the Dragon's (with its disc).
            var open = window.ShowSpyro2AddObjectAsync();
            Wait(() => window.OwnedWindows.Count > 0, 60);
            var dialog = window.OwnedWindows[0];
            var pick = dialog.GetLogicalDescendants().OfType<ComboBox>().Single(c => c.Name == "Spyro2AddObjectLevel");
            Console.WriteLine("Add Object window open");
            foreach (int source in new[] { window.Spyro2LevelForTesting!.Index }.Concat(usaDisc != null ? [-1] : []))
            {
                var sw = Stopwatch.StartNew();
                pick.SelectedIndex = source + 1; Pump();
                var addList = dialog.GetLogicalDescendants().OfType<ListBox>().Single(l => l.Name == "Spyro2AddObjectList");
                Wait(() => addList.ItemCount > 0, 900);
                Console.WriteLine($"  listed in {sw.Elapsed.TotalSeconds:0} s");
                Wait(() => window.Spyro2IconsPendingForTesting == 0, 300);
                Pump(); dialog.InvalidateVisual(); Pump();
                Console.WriteLine($"Add Object, {(source < 0 ? "Spyro the Dragon" : Spyro.Editor.Core.Spyro2.Spyro2Levels.All[source].Name)}: {addList.ItemCount} kinds, {addList.GetVisualDescendants().OfType<Image>().Count(i => i.Source != null)} rows on screen with a picture");
                Shot(dialog, Path.Combine(outDir, $"add-object-{(source < 0 ? "spyro1" : source.ToString("00"))}.png"));
            }
            dialog.Close(); Pump();
            Wait(() => open.IsCompleted, 30);
        }
        finally
        {
            MainWindow.Spyro2DiscPickerForTesting = null;
            try { window.Close(); Pump(); } catch { }
        }
        Console.WriteLine("SPYRO2_ICONS_LAB_OK");
    }

    private static void Shot(Window window, string path) { window.InvalidateVisual(); Pump(); using var image = window.CaptureRenderedFrame(); image?.Save(path); }

    /// <summary>The three ways the owner moves about a level: the whole level on the map (Fit All) panned, the map zoomed
    /// in and panned, and the Game Camera flying forward.</summary>
    internal static List<Timing> Measure(EditorViewport view, string game, string level, string outDir)
    {
        var results = new List<Timing>();
        view.SetViewMode(ViewportViewMode.Map); view.ResetView(); Pump();
        results.Add(Frames(view, game, level, "map-fit", 30, i => Set(view, "_pan", Get<Vector>(view, "_pan") + new Vector(i % 2 == 0 ? 7 : -5, 3)), outDir));
        Set(view, "_zoom", 2.6); Set(view, "_pan", new Vector(0, 0));
        results.Add(Frames(view, game, level, "map-zoomed", 30, i => Set(view, "_pan", Get<Vector>(view, "_pan") + new Vector(9, 6)), outDir));
        view.ResetView(); view.SetViewMode(ViewportViewMode.Fly3D); Pump();
        void Press(Key key)
        {
            view.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = key });
            view.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyUpEvent, Key = key });
        }
        // The camera as Game Camera first shows the level, turned about; then flown into it (forward, turning).
        results.Add(Frames(view, game, level, "game-turning", 30, i => Press(Key.Left), outDir));
        // Flying about where the camera stands: forward, turn, back, turn (so it stays among the level's faces).
        Key[] flight = [Key.W, Key.W, Key.Right, Key.S, Key.S, Key.Right];
        results.Add(Frames(view, game, level, "game-flying", 30, i => Press(flight[i % flight.Length]), outDir));
        view.SetViewMode(ViewportViewMode.Map); view.ResetView(); Pump();
        return results;
    }

    private static Timing Frames(EditorViewport view, string game, string level, string name, int count, Action<int> move, string outDir)
    {
        int w = Math.Max(1, (int)view.Bounds.Width), h = Math.Max(1, (int)view.Bounds.Height);
        var record = new List<double>(); var raster = new List<double>();
        using var target = new RenderTargetBitmap(new PixelSize(w, h));
        // One frame first so pictures, caches and the JIT are warm (as after the first frame on screen).
        Draw(view, target);
        target.Save(Path.Combine(outDir, $"{game.Replace(" ", "").ToLowerInvariant()}-{level.Replace(" ", "").Replace("'", "").ToLowerInvariant()}-{name}-first.png"));
        for (int i = 0; i < count; i++)
        {
            move(i);
            var (r, p) = Draw(view, target);
            record.Add(r); raster.Add(p);
        }
        string file = Path.Combine(outDir, $"{game.Replace(" ", "").ToLowerInvariant()}-{level.Replace(" ", "").Replace("'", "").ToLowerInvariant()}-{name}.png");
        target.Save(file);
        var stats = view.TerrainBatchStatsForTesting;
        string note = view.BatchAuthoredTerrain ? $"  [batched {stats.BatchedFaces} faces in {stats.Batches} batches, {stats.SeparateFaces} one by one, {stats.SheetPictures} pictures]" : "";
        return new Timing(game, level, name, count, Median(record), P90(record), Median(raster), P90(raster), note);
    }

    /// <summary>One frame: the whole frame drawn into pixels (the editor's drawing code and Skia's painting together, as
    /// the window does them), and the same frame without the objects (what the ground alone costs).</summary>
    private static (double Record, double Raster) Draw(EditorViewport view, RenderTargetBitmap target)
    {
        var filter = Get<Func<Spyro.Editor.Core.Scene.Moby, bool>?>(view, "_mobyFilter");
        Set(view, "_mobyFilter", (Func<Spyro.Editor.Core.Scene.Moby, bool>)(_ => false));
        var sw = Stopwatch.StartNew();
        using (var context = target.CreateDrawingContext()) view.Render(context);
        double ground = sw.Elapsed.TotalMilliseconds;
        SetNullable(view, "_mobyFilter", filter);
        sw.Restart();
        using (var context = target.CreateDrawingContext()) view.Render(context);
        return (ground, sw.Elapsed.TotalMilliseconds);
    }

    private static double Median(List<double> v) { var s = v.OrderBy(x => x).ToList(); return s.Count == 0 ? 0 : s[s.Count / 2]; }
    private static double P90(List<double> v) { var s = v.OrderBy(x => x).ToList(); return s.Count == 0 ? 0 : s[Math.Min(s.Count - 1, (int)(s.Count * 0.9))]; }

    /// <summary>A window on a project in the lab folder (made once; Spyro the Dragon's levels read from its disc the first time).</summary>
    internal static MainWindow OpenWindow(string outDir, string? usaDisc)
    {
        string workspace = Path.Combine(outDir, "project");
        bool fresh = !Directory.Exists(workspace);
        Directory.CreateDirectory(workspace);
        string catalog = Path.Combine(Environment.CurrentDirectory, "spyro-level-catalog.json");
        if (!File.Exists(catalog)) throw new FileNotFoundException("Run from the repository root (it reads ./spyro-level-catalog.json).");
        foreach (var file in Directory.GetFiles(Environment.CurrentDirectory, "*.json"))
            File.Copy(file, Path.Combine(workspace, Path.GetFileName(file)), true);
        Environment.SetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE", workspace);
        Environment.SetEnvironmentVariable("SPYRO_EDITOR_RELEASE", "1");
        Environment.SetEnvironmentVariable("SPYRO_EDITOR_DATA_ROOT", Path.Combine(outDir, "data-root"));
        Environment.SetEnvironmentVariable("SPYRO_EDITOR_PROJECTS_ROOT", Path.Combine(outDir, "projects-root"));
        Environment.SetEnvironmentVariable("SPYRO_EDITOR_DIAGNOSTICS_DIR", Path.Combine(outDir, "logs"));
        Environment.CurrentDirectory = workspace;
        var window = new MainWindow { Width = 1440, Height = 900 };
        window.Show(); Pump();
        if (usaDisc != null)
        {
            string image = Path.GetFullPath(usaDisc);
            if (fresh || !Directory.Exists(Path.Combine(workspace, "editor-cache")) || Directory.GetFiles(Path.Combine(workspace, "editor-cache"), "*-mobys.json").Length < 20)
            {
                window.SourceDiscFilePickerOverrideForTesting = () => Task.FromResult<string?>(image);
                var choose = (Task)Invoke(window, "ChooseSourceDiscImageAsync")!;
                Wait(() => choose.IsCompleted, 1800);
                window.SourceDiscFilePickerOverrideForTesting = null;
            }
            else Get<TextBox>(window, "_discImagePathBox").Text = image;
            Pump();
        }
        return window;
    }

    internal static void WaitIdle(MainWindow window)
    {
        var quiet = Stopwatch.StartNew(); var total = Stopwatch.StartNew();
        while (total.Elapsed < TimeSpan.FromSeconds(300))
        {
            Pump(); Thread.Sleep(10);
            bool busy = Get<bool>(window, "_loadingLevel") || Get<bool>(window, "_handlingLevelSelection") || Get<int>(window, "_levelSelectionAsyncInFlight") > 0;
            if (busy) quiet.Restart(); else if (quiet.Elapsed > TimeSpan.FromSeconds(1.5)) return;
        }
    }

    internal static T Get<T>(object target, string name)
    {
        for (var type = target.GetType(); type != null; type = type.BaseType)
            if (type.GetField(name, BindingFlags.NonPublic | BindingFlags.Instance) is { } field) return (T)field.GetValue(target)!;
        throw new MissingFieldException(target.GetType().Name, name);
    }

    internal static void Set(object target, string name, object value)
    {
        for (var type = target.GetType(); type != null; type = type.BaseType)
            if (type.GetField(name, BindingFlags.NonPublic | BindingFlags.Instance) is { } field) { field.SetValue(target, value); return; }
        throw new MissingFieldException(target.GetType().Name, name);
    }

    internal static void SetNullable(object target, string name, object? value)
    {
        for (var type = target.GetType(); type != null; type = type.BaseType)
            if (type.GetField(name, BindingFlags.NonPublic | BindingFlags.Instance) is { } field) { field.SetValue(target, value); return; }
        throw new MissingFieldException(target.GetType().Name, name);
    }

    internal static object? Invoke(object target, string name, params object?[] args) =>
        target.GetType().GetMethods(BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public).First(m => m.Name == name && m.GetParameters().Length == args.Length).Invoke(target, args);
    internal static T Find<T>(Control root, string name) where T : Control => root.GetLogicalDescendants().OfType<T>().Distinct().Single(c => c.Name == name);
    internal static void Pump() => Dispatcher.UIThread.RunJobs();
    internal static void Wait(Func<bool> predicate, int seconds = 20)
    {
        var until = DateTime.UtcNow.AddSeconds(seconds);
        while (!predicate()) { Pump(); if (DateTime.UtcNow > until) throw new TimeoutException(); Thread.Sleep(5); }
        Pump();
    }
}
