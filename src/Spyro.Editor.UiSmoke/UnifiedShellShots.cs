using System.Diagnostics;
using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Spyro.Editor.App.Views;
using Spyro.Editor.Core.Levels;

/// <summary>Lab only (needs the user's three discs, never in the gate): <c>--unified-shots &lt;out&gt; &lt;Spyro the Dragon disc&gt;
/// &lt;Spyro 2 disc&gt; &lt;Year of the Dragon disc&gt; [prefix]</c> takes the same pictures of the three game tabs: a level open
/// with an object selected, then each of the five task tabs, and puts each set side by side (Spyro the Dragon, Spyro 2, Year
/// of the Dragon) for the owner's README. It finds the tabs by what is on screen, so it pictures an older layout too
/// (before/after). Run from the repository root.</summary>
internal static class UnifiedShellShots
{
    internal static void Run(string outDir, string usaDisc, string spyro2Disc, string yotdDisc, string prefix)
    {
        outDir = Path.GetFullPath(outDir);
        Directory.CreateDirectory(outDir);
        var window = Spyro2TabLabCases.OpenWindow(outDir, usaDisc);
        string[] tabs = ["ground", "objects", "look", "links", "game"];
        var shots = new Dictionary<string, List<string>>();
        void Add(string set, string file) { if (!shots.TryGetValue(set, out var list)) shots[set] = list = []; list.Add(file); }
        try
        {
            // 1. Spyro the Dragon: Stone Hill open, a gem selected.
            LevelDefinition level = Spyro2TabLabCases.Get<LevelCatalog>(window, "_retailCatalog").FindByKey("stonehill")!;
            var load = (Task)Spyro2TabLabCases.Invoke(window, "SelectLevelAsync", level, null)!;
            Spyro2TabLabCases.Wait(() => load.IsCompleted, 600);
            Spyro2TabLabCases.WaitIdle(window);
            Settle(8);
            var view1 = Spyro2TabLabCases.Get<EditorViewport>(window, "_viewport");
            if ((view1.Mobys.FirstOrDefault(m => m.TreasureValue > 0) ?? view1.Mobys.FirstOrDefault()) is { } gem1) { view1.SelectMoby(gem1, true); Settle(1); }
            Shoot(window, "spyro1", tabs, outDir, prefix, Add);

            // 2. Spyro 2: its disc, Glimmer open, a gem selected.
            window.SelectEditorGame(EditorGame.Spyro2); Spyro2TabLabCases.Pump();
            MainWindow.Spyro2DiscPickerForTesting = () =>
            {
                Spyro.Editor.Core.Spyro2.Spyro2DiscLocator.Configure(new Spyro.Editor.Core.Workspace.EditorWorkspace(Environment.GetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE")!), spyro2Disc);
                return Task.CompletedTask;
            };
            var choose2 = (Task)Spyro2TabLabCases.Invoke(window, "ChooseSpyro2DiscAsync")!;
            Spyro2TabLabCases.Wait(() => choose2.IsCompleted, 600);
            var source2 = Spyro2TabLabCases.Get<ISpyro2Source>(window, "_spyro2Source");
            var glimmer = source2.Levels.First(l => l.Name == "Glimmer");
            var open2 = window.OpenSpyro2LevelAsync(glimmer);
            Spyro2TabLabCases.Wait(() => open2.IsCompleted && window.Spyro2LevelForTesting?.Index == glimmer.Index, 600);
            Spyro2TabLabCases.Wait(() => window.Spyro2IconsPendingForTesting == 0, 300);
            Settle(3);
            var view2 = Spyro2TabLabCases.Get<EditorViewport>(window, "_spyro2Viewport");
            if ((view2.Mobys.FirstOrDefault(m => m.CandidateKind == "gem") ?? view2.Mobys.FirstOrDefault()) is { } gem2) { view2.SelectMoby(gem2, true); Settle(1); }
            Shoot(window, "spyro2", tabs, outDir, prefix, Add);

            // 3. Year of the Dragon: its disc, Sunny Villa open, a gem selected.
            window.SelectEditorGame(EditorGame.YearOfTheDragon); Spyro2TabLabCases.Pump();
            MainWindow.YotdDiscPickerForTesting = () =>
            {
                Spyro.Editor.Core.Music.YearOfTheDragonDiscLocator.Configure(new Spyro.Editor.Core.Workspace.EditorWorkspace(Environment.GetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE")!), yotdDisc);
                return Task.CompletedTask;
            };
            MainWindow.YotdNoticeAnswerForTesting = (_, _, _) => 0;
            var choose3 = (Task)Spyro2TabLabCases.Invoke(window, "ChooseYotdDiscAsync")!;
            Spyro2TabLabCases.Wait(() => choose3.IsCompleted, 600);
            var source3 = Spyro2TabLabCases.Get<IYotdSource>(window, "_yotdSource");
            var villa = source3.Areas.First(a => a.Main && a.Name == "Sunny Villa");
            var open3 = window.OpenYotdAreaAsync(villa);
            Spyro2TabLabCases.Wait(() => open3.IsCompleted && window.YotdAreaForTesting?.Key == villa.Key, 600);
            Spyro2TabLabCases.Wait(() => window.YotdIconsPendingForTesting == 0, 300);
            Settle(4);
            var view3 = Spyro2TabLabCases.Get<EditorViewport>(window, "_yotdViewport");
            if ((view3.Mobys.FirstOrDefault(m => m.CandidateKind == "gem") ?? view3.Mobys.FirstOrDefault()) is { } gem3) { view3.SelectMoby(gem3, true); Settle(1); }
            Shoot(window, "yotd", tabs, outDir, prefix, Add);
        }
        finally
        {
            MainWindow.Spyro2DiscPickerForTesting = null;
            MainWindow.YotdDiscPickerForTesting = null;
            MainWindow.YotdNoticeAnswerForTesting = null;
            try { window.Close(); Spyro2TabLabCases.Pump(); } catch { }
        }
        // Side by side: Spyro the Dragon | Spyro 2 | Year of the Dragon, for the window as opened and each task tab.
        foreach (string set in new[] { "window" }.Concat(tabs))
        {
            var files = new[] { "spyro1", "spyro2", "yotd" }.Select(g => Path.Combine(outDir, $"{prefix}-{g}-{set}.png")).Where(File.Exists).ToList();
            if (files.Count == 3) SideBySide(files, Path.Combine(outDir, $"{prefix}-side-by-side-{set}.png"));
        }
        Console.WriteLine("UNIFIED_SHOTS_OK " + outDir);
    }

    /// <summary>The game shown now: the whole window, then each task tab (found as the visible tab strip with five tabs).</summary>
    private static void Shoot(MainWindow window, string game, string[] tabs, string outDir, string prefix, Action<string, string> add)
    {
        Shot(window, Path.Combine(outDir, $"{prefix}-{game}-window.png"));
        var strip = window.GetVisualDescendants().OfType<TabControl>()
            .Where(t => t.IsEffectivelyVisible && t.ItemCount >= 5 && t.Bounds.Width > 100)
            .OrderByDescending(t => t.Bounds.Height).FirstOrDefault();
        if (strip == null) { Console.WriteLine($"{game}: no task tabs found"); return; }
        int was = strip.SelectedIndex;
        for (int i = 0; i < tabs.Length && i < strip.ItemCount; i++)
        {
            strip.SelectedIndex = i; Settle(1);
            Shot(window, Path.Combine(outDir, $"{prefix}-{game}-{tabs[i]}.png"));
        }
        strip.SelectedIndex = was; Settle(1);
    }

    private static void Settle(double seconds)
    {
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed < TimeSpan.FromSeconds(seconds)) { Spyro2TabLabCases.Pump(); Thread.Sleep(15); }
    }

    private static void Shot(Window window, string path)
    {
        window.InvalidateVisual(); Spyro2TabLabCases.Pump(); Thread.Sleep(30); Spyro2TabLabCases.Pump();
        using var image = window.CaptureRenderedFrame();
        image?.Save(path);
        // (SHOTS_DARK=1: the same picture in dark mode beside it, switched while the window is open.)
        if (Environment.GetEnvironmentVariable("SHOTS_DARK") != "1") return;
        Appearance.FolderForTesting = Path.Combine(Path.GetTempPath(), "spyro-shots-appearance");
        Appearance.Set(true); Spyro2TabLabCases.Pump(); window.InvalidateVisual(); Spyro2TabLabCases.Pump(); Thread.Sleep(30); Spyro2TabLabCases.Pump();
        using (var dark = window.CaptureRenderedFrame()) dark?.Save(Path.ChangeExtension(path, null) + "-dark.png");
        Appearance.Set(false); Spyro2TabLabCases.Pump();
    }

    /// <summary>Three pictures at half size in a row, with a thin gap.</summary>
    private static void SideBySide(IReadOnlyList<string> files, string path)
    {
        var images = files.Select(f => new Bitmap(f)).ToList();
        try
        {
            int w = images.Max(i => i.PixelSize.Width) / 2, h = images.Max(i => i.PixelSize.Height) / 2, gap = 12;
            using var target = new RenderTargetBitmap(new PixelSize(w * images.Count + gap * (images.Count - 1), h), new Vector(96, 96));
            using (var context = target.CreateDrawingContext())
            {
                context.FillRectangle(Brushes.White, new Rect(0, 0, target.PixelSize.Width, h));
                for (int i = 0; i < images.Count; i++)
                    context.DrawImage(images[i], new Rect(0, 0, images[i].PixelSize.Width, images[i].PixelSize.Height), new Rect(i * (w + gap), 0, w, h));
            }
            target.Save(path);
        }
        finally { foreach (var i in images) i.Dispose(); }
    }
}
