using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Spyro.Editor.App.Views;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Lab only (needs the three discs, never in the gate): <c>--menus-unified-lab &lt;out&gt; &lt;project&gt; [steps]</c>, run
/// from the repository root, on a copy of <c>project</c> (a project whose three discs are chosen and whose Spyro the Dragon
/// levels are read). Steps (comma separated, default all): <c>shots</c> (the three tabs' Create ▾ and ☰, as pictures and
/// text), <c>s2</c> (Spyro 2: Start Blank in Glimmer, Create BIN kept for the emulator; then Glimmer left out and the game's
/// Glimmer read back from the BIN made), <c>yotd</c> (Year of the Dragon: Start Blank in Sunny Villa, New Level from Spyro the
/// Dragon in Cloud Spires (YOTD_FROM_SPYRO1, default darkhollow), Fill In in Seashell Shore, Create BIN kept; then Sunny Villa
/// left out and read back). Prints MENUS_UNIFIED_LAB_OK at the end when every step held.</summary>
internal static class MenusUnifiedLab
{
    internal static void Run(string outDir, string template, string steps)
    {
        outDir = Path.GetFullPath(outDir);
        Directory.CreateDirectory(outDir);
        bool All(string step) => steps == "all" || steps.Split(',').Contains(step);
        string project = Path.Combine(outDir, "project");
        if (!Directory.Exists(project)) CopyTree(Path.GetFullPath(template), project);
        Environment.SetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE", project);
        Environment.SetEnvironmentVariable("SPYRO_EDITOR_RELEASE", "1");
        string repo = Environment.CurrentDirectory;
        Environment.CurrentDirectory = project;
        var window = new MainWindow { Width = 1440, Height = 900 };
        window.Show(); Pump();
        var notices = new List<string>();
        int failures = 0;
        void Say(string line) { Console.WriteLine(line); File.AppendAllText(Path.Combine(outDir, "lab.log"), line + Environment.NewLine); }
        void Expect(bool ok, string what) { Say((ok ? "OK   " : "FAIL ") + what); if (!ok) failures++; }
        MainWindow.Spyro2NoticeAnswerForTesting = (h, t, b) => { notices.Add(h + ": " + t); Say("  notice (Spyro 2) " + h + ": " + t + " [" + string.Join("/", b) + "]"); return 0; };
        MainWindow.YotdNoticeAnswerForTesting = (h, t, b) => { notices.Add(h + ": " + t); Say("  notice (YOTD) " + h + ": " + t + " [" + string.Join("/", b) + "]"); return 0; };
        MainWindow.Spyro2ProblemsForTesting = p => Say("  Spyro 2 Create BIN stopped: " + string.Join(" | ", p));
        MainWindow.Spyro2OutputFolderForTesting = Path.Combine(outDir, "built");
        MainWindow.YotdOutputFolderForTesting = Path.Combine(outDir, "built");
        try
        {
            var settings = Path.Combine(project, "_local", "settings");
            string Disc(string file) => System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(settings, file))).RootElement.GetProperty("imagePath").GetString()!;
            string usa = Disc("source-disc.json"), s2 = Disc("spyro2-disc.json"), yotd = Disc("year-of-the-dragon-disc.json");
            Get<TextBox>(window, "_discImagePathBox").Text = usa; Pump();

            if (All("shots"))
            {
                // ---- The three tabs' menus, side by side as the editor draws their entries (each entry a menu item, greyed
                // ones greyed, with the reason beside it), and as text.
                string pictures = Path.Combine(outDir, "pictures"); Directory.CreateDirectory(pictures);
                List<string> text = [];
                var tabs = new[] { (EditorGame.Spyro1, "Spyro the Dragon", "EditorCreateMenu", "EditorFileMenu"), (EditorGame.Spyro2, "Spyro 2: Ripto's Rage!", "Spyro2CreateMenu", "Spyro2Menu"), (EditorGame.YearOfTheDragon, "Spyro: Year of the Dragon", "YotdCreateMenu", "YotdMenu") };
                foreach (var (which, title) in new[] { (0, "Create ▾"), (1, "☰") })
                {
                    var row = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 18, Margin = new Thickness(18) };
                    foreach (var (game, name, create, menu) in tabs)
                    {
                        window.SelectEditorGame(game); Pump();
                        var flyout = (MenuFlyout)Find<Button>(window, which == 0 ? create : menu).Flyout!;
                        text.Add($"== {name} {title}");
                        text.AddRange(flyout.Items.Select(i => i is MenuItem m ? "  " + m.Header + (m.IsEnabled ? "" : "  (greyed: " + ToolTip.GetTip(m) + ")") : "  ----"));
                        var items = new StackPanel { Spacing = 0 };
                        foreach (var i in flyout.Items)
                        {
                            if (i is not MenuItem m) { items.Children.Add(new Border { Height = 1, Background = new SolidColorBrush(Color.FromRgb(220, 222, 228)), Margin = new Thickness(8, 4) }); continue; }
                            var line = new Grid { ColumnDefinitions = new ColumnDefinitions("*"), Margin = new Thickness(10, 4) };
                            var words = new StackPanel();
                            words.Children.Add(new TextBlock { Text = (string)m.Header!, FontSize = 13, Foreground = new SolidColorBrush(m.IsEnabled ? Color.FromRgb(28, 32, 40) : Color.FromRgb(160, 164, 172)) });
                            if (!m.IsEnabled) words.Children.Add(new TextBlock { Text = "greyed: " + ToolTip.GetTip(m), FontSize = 10.5, TextWrapping = Avalonia.Media.TextWrapping.Wrap, Foreground = new SolidColorBrush(Color.FromRgb(150, 110, 60)) });
                            line.Children.Add(words);
                            items.Children.Add(line);
                        }
                        var column = new StackPanel { Width = 330, Spacing = 6 };
                        column.Children.Add(new TextBlock { Text = name + " · " + title, FontSize = 15, FontWeight = FontWeight.SemiBold, Foreground = new SolidColorBrush(Color.FromRgb(28, 32, 40)) });
                        column.Children.Add(new Border { Background = Brushes.White, BorderBrush = new SolidColorBrush(Color.FromRgb(205, 208, 216)), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Padding = new Thickness(2, 6), Child = items });
                        row.Children.Add(column);
                    }
                    window.SelectEditorGame(EditorGame.Spyro1); Pump();
                    var picture = new Window { Width = 1100, SizeToContent = SizeToContent.Height, Background = new SolidColorBrush(Color.FromRgb(244, 245, 248)), Content = row };
                    picture.Show(); Settle(6);
                    using (var frame = picture.CaptureRenderedFrame()) frame?.Save(Path.Combine(pictures, which == 0 ? "menus-create.png" : "menus-hamburger.png"));
                    picture.Close(); Pump();
                }
                File.WriteAllLines(Path.Combine(outDir, "menus.txt"), text);
                Expect(Directory.GetFiles(pictures, "menus-*.png").Length == 2, "the three tabs' Create ▾ and ☰ pictured side by side");
            }

            if (steps.Split(',').Contains("places"))
            {
                // How many doorway places each of Spyro the Dragon's levels has on floor Spyro walks to (New Level from Spyro
                // the Dragon on Year of the Dragon needs one per sub-area).
                var catalog = Get<LevelCatalog>(window, "_retailCatalog");
                foreach (var level in catalog.Levels.Where(l => l.LevelId is >= 10 and <= 64))
                {
                    string? path = (string?)Invoke(window, "FindCachedTerrainOverlayPath", level.Key);
                    if (path == null || !File.Exists(path)) continue;
                    // (its water, ooze and lava as the app reads them: no floor for a doorway)
                    var scene = Spyro.Editor.Core.Spyro2.Spyro2CrossoverScenes.FromSpyro1(Spyro.Editor.Core.Scene.GeometryOverlayLoader.LoadFirstCandidate(path), level.DisplayName, level.SourceWadEntry,
                        liquids: Spyro1Liquids.FromDisc(usa, level.SourceWadEntry, level.DisplayName), levelKey: level.Key);
                    var made = Spyro.Editor.Core.Generation.BlankGround.WithPlaces(scene, 3);
                    Say($"  places {level.Key}: {made.Doorways.Count} of 3 ({scene.Surfaces.Count} faces, {made.Doorways.Count} doorways)");
                }
            }

            if (All("s2"))
            {
                // ---- Spyro 2: Start Blank in Glimmer, Create BIN; then Glimmer left out.
                window.SelectEditorGame(EditorGame.Spyro2); Pump();
                MainWindow.Spyro2DiscPickerForTesting = () => { Spyro2DiscLocator.Configure(new Spyro.Editor.Core.Workspace.EditorWorkspace(project), s2); return Task.CompletedTask; };
                Item(window, "Spyro2Menu", ShellMenuWords.OpenGame).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Wait(() => Get<ISpyro2Source?>(window, "_spyro2Source")?.Disc != null, 600);
                var source = Get<ISpyro2Source>(window, "_spyro2Source");
                var glimmer = source.Levels.First(l => l.Name == "Glimmer");
                var open = window.OpenSpyro2LevelAsync(glimmer);
                Wait(() => open.IsCompleted && window.Spyro2LevelForTesting?.Index == glimmer.Index, 600);
                notices.Clear();
                var blank = (Task)Invoke(window, "Spyro2StartBlankAsync")!;
                Wait(() => blank.IsCompleted, 900); Settle(4);
                string status = Find<TextBlock>(window, "Spyro2Status").Text ?? "";
                Say("  status: " + status);
                var edits = window.Spyro2EditsForTesting.Find(glimmer.Index);
                Expect(edits?.NewGround is { IsEmpty: false } g && status.Contains("a blank ground", StringComparison.Ordinal) && status.Contains("Its objects:", StringComparison.Ordinal),
                    $"Spyro 2: Start Blank gives Glimmer a blank ground ({edits?.NewGround?.Name}), its objects placed afresh over it");
                var made = (Task)Invoke(window, "CreateSpyro2BinAsync")!;
                Wait(() => made.IsCompleted, 1200);
                string? cue = window.Spyro2LastCueForTesting;
                Say("  status: " + Find<TextBlock>(window, "Spyro2Status").Text);
                Expect(cue != null && File.Exists(cue), "Spyro 2: Create BIN makes the game with the blank Glimmer");
                if (cue != null)
                {
                    string keep = Path.Combine(outDir, "emu", "s2-blank"); Directory.CreateDirectory(keep);
                    foreach (var f in new[] { cue, Path.ChangeExtension(cue, ".bin") }) File.Move(f, Path.Combine(keep, Path.GetFileName(f)), true);
                    var built = new Spyro2Disc(Path.Combine(keep, Path.GetFileName(Path.ChangeExtension(cue, ".bin"))), false);
                    var original = new Spyro2Disc(s2, false);
                    Expect(!built.WadEntry(Spyro2Levels.All[glimmer.Index].DataEntry).AsSpan().SequenceEqual(original.WadEntry(Spyro2Levels.All[glimmer.Index].DataEntry)),
                        "Spyro 2: the game made holds Glimmer's new ground");
                }
                // Left out: Create BIN makes Glimmer as the game has it.
                window.LeaveOtherGameLevelsOut("spyro2", [new(glimmer.Index, "Glimmer", "left out by the lab")]);
                made = (Task)Invoke(window, "CreateSpyro2BinAsync")!;
                Wait(() => made.IsCompleted, 1200);
                string leftStatus = Find<TextBlock>(window, "Spyro2Status").Text ?? "";
                Say("  status: " + leftStatus);
                if (window.Spyro2LastCueForTesting is { } leftCue && File.Exists(leftCue))
                {
                    string bin = Path.ChangeExtension(leftCue, ".bin");
                    var built = new Spyro2Disc(bin, false);
                    var original = new Spyro2Disc(s2, false);
                    Expect(built.WadEntry(Spyro2Levels.All[glimmer.Index].DataEntry).AsSpan().SequenceEqual(original.WadEntry(Spyro2Levels.All[glimmer.Index].DataEntry))
                            && leftStatus.Contains("left out", StringComparison.Ordinal), "Spyro 2: with Glimmer left out, the game made has the game's own Glimmer (and says so)");
                    File.Delete(bin); File.Delete(leftCue);
                }
                else Expect(false, "Spyro 2: Create BIN with Glimmer left out");
                window.PutBackOtherGameLevel("spyro2", glimmer.Index);
            }

            if (steps.Split(',').Contains("s2spyro1"))
            {
                // ---- Spyro 2: New Level from Spyro the Dragon (S2_FROM_SPYRO1, default darkhollow) in S2_FROM_SPYRO1_LEVEL
                // (default Glimmer), its objects kept; Create BIN kept in emu/s2-spyro1 (hurt water: its deadly water).
                window.SelectEditorGame(EditorGame.Spyro2); Pump();
                MainWindow.Spyro2DiscPickerForTesting = () => { Spyro2DiscLocator.Configure(new Spyro.Editor.Core.Workspace.EditorWorkspace(project), s2); return Task.CompletedTask; };
                Item(window, "Spyro2Menu", ShellMenuWords.OpenGame).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Wait(() => Get<ISpyro2Source?>(window, "_spyro2Source")?.Disc != null, 600);
                var source = Get<ISpyro2Source>(window, "_spyro2Source");
                string where = Environment.GetEnvironmentVariable("S2_FROM_SPYRO1_LEVEL") ?? "Glimmer", from = Environment.GetEnvironmentVariable("S2_FROM_SPYRO1") ?? "darkhollow";
                var host = source.Levels.First(l => l.Name == where);
                var open = window.OpenSpyro2LevelAsync(host);
                Wait(() => open.IsCompleted && window.Spyro2LevelForTesting?.Index == host.Index, 600);
                window.Spyro2GroundChoiceForTesting = () => new(null, from, Spyro2ObjectsOnNewGround.KeepStanding);
                var put = (Task)Invoke(window, "NewSpyro2GroundAsync", false, null, false)!;
                Wait(() => put.IsCompleted, 900); Settle(3);
                window.Spyro2GroundChoiceForTesting = null;
                string status = Find<TextBlock>(window, "Spyro2Status").Text ?? "";
                Say("  status: " + status);
                var ground = window.Spyro2EditsForTesting.Find(host.Index)?.NewGround;
                Say($"  new ground: {ground?.Name}; kinds {(ground?.Kinds is { } k ? string.Join(" ", k.Select(r => string.Join(",", r))) : "own")}; fall height {(ground?.FallHeight is int fh ? (fh / 16f).ToString("0.#") : "own")}");
                Expect(ground is { IsEmpty: false } && (ground.FallHeight is not null || ground.Kinds is not null || host.Name == "Mystic Marsh"),
                    $"Spyro 2: {from} in {where}'s place keeps its deadly water deadly (a fall height under it, or deadly sinking ground)");
                var made = (Task)Invoke(window, "CreateSpyro2BinAsync")!;
                Wait(() => made.IsCompleted, 1200);
                Say("  status: " + Find<TextBlock>(window, "Spyro2Status").Text);
                if (window.Spyro2LastCueForTesting is { } cue && File.Exists(cue))
                {
                    string keep = Path.Combine(outDir, "emu", "s2-spyro1"); Directory.CreateDirectory(keep);
                    foreach (var f in new[] { cue, Path.ChangeExtension(cue, ".bin") }) File.Move(f, Path.Combine(keep, Path.GetFileName(f)), true);
                    var exe = new Spyro2Disc(Path.Combine(keep, Path.GetFileName(Path.ChangeExtension(cue, ".bin"))), false).Executable();
                    Expect(ground?.FallHeight is not int want || Spyro2FallHeights.Read(exe, host.Index) == Math.Max(0, want), $"Spyro 2: the game made has {where}'s fall height under the deadly water ({Spyro2FallHeights.Read(exe, host.Index) / 16f:0.#})");
                }
                else Expect(false, "Spyro 2: Create BIN with the Spyro the Dragon level");
            }

            if (All("yotd"))
            {
                // ---- Year of the Dragon: Start Blank in Sunny Villa; Spyro the Dragon's level in Cloud Spires; Fill In in Seashell Shore.
                window.SelectEditorGame(EditorGame.YearOfTheDragon); Pump();
                MainWindow.YotdDiscPickerForTesting = () => Task.CompletedTask;
                Spyro.Editor.Core.Music.YearOfTheDragonDiscLocator.Configure(new Spyro.Editor.Core.Workspace.EditorWorkspace(project), yotd);
                Item(window, "YotdMenu", ShellMenuWords.OpenGame).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Wait(() => Get<IYotdSource?>(window, "_yotdSource")?.Disc != null, 600);
                void OpenArea(int level)
                {
                    Find<Button>(window, $"YotdNavigatorArea_{level}_0").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Wait(() => window.YotdAreaForTesting?.Key == $"{level:00}.0", 300);
                }
                string Status() => Find<TextBlock>(window, "YotdStatus").Text ?? "";
                OpenArea(1);
                var blank = (Task)Invoke(window, "YotdStartBlankAsync")!;
                Wait(() => blank.IsCompleted, 900); Settle(3);
                Say("  status: " + Status());
                Expect(window.YotdEditsForTesting.Find(1, 0)?.NewGround != null && Status().Contains("a blank ground", StringComparison.Ordinal), "Year of the Dragon: Start Blank gives Sunny Villa a blank ground, with its sub-area doorways");
                string from = Environment.GetEnvironmentVariable("YOTD_FROM_SPYRO1") ?? "darkhollow";
                int fromLevel = int.TryParse(Environment.GetEnvironmentVariable("YOTD_FROM_SPYRO1_LEVEL"), out int l2) ? l2 : 2;
                OpenArea(fromLevel);
                window.YotdFromSpyro1ChoiceForTesting = () => from;
                var spyro1 = (Task)Invoke(window, "YotdFromSpyro1Async")!;
                Wait(() => spyro1.IsCompleted, 900); Settle(3);
                Say("  status: " + Status());
                Expect(window.YotdEditsForTesting.Find(fromLevel, 0)?.NewGround != null && Status().Contains("Spyro the Dragon's", StringComparison.Ordinal),
                    $"Year of the Dragon: New Level from Spyro the Dragon puts {from} in {YearOfTheDragonLevels.All[fromLevel].Name}'s place");
                var fromGround = window.YotdEditsForTesting.Find(fromLevel, 0)?.NewGround;
                Say($"  {from} in {YearOfTheDragonLevels.All[fromLevel].Name}: fall height {(fromGround?.FallHeight is int fh ? (fh / 16f).ToString("0.#") : "own")}");
                int fillLevel = int.TryParse(Environment.GetEnvironmentVariable("YOTD_FILL_LEVEL"), out int l3) ? l3 : 4;
                OpenArea(fillLevel);
                var fill = (Task)Invoke(window, "YotdFillInAsync")!;
                Wait(() => fill.IsCompleted, 600); Settle(2);
                Say("  status: " + Status());
                Expect(Status().StartsWith("Fill In:", StringComparison.Ordinal) && window.YotdEditsForTesting.Find(fillLevel, 0)?.Objects.Count > 0,
                    $"Year of the Dragon: Fill In places {YearOfTheDragonLevels.All[fillLevel].Name}'s own objects afresh");
                var made = (Task)Invoke(window, "CreateYotdBinAsync")!;
                Wait(() => made.IsCompleted, 1200);
                Say("  status: " + Status());
                string? cue = window.YotdLastCueForTesting;
                Expect(cue != null && File.Exists(cue) && Status().StartsWith("Made", StringComparison.Ordinal), "Year of the Dragon: Create BIN makes the game with the three levels");
                if (cue != null && File.Exists(cue))
                {
                    string keep = Path.Combine(outDir, "emu", "yotd-menus"); Directory.CreateDirectory(keep);
                    foreach (var f in new[] { cue, Path.ChangeExtension(cue, ".bin") }) File.Move(f, Path.Combine(keep, Path.GetFileName(f)), true);
                    string bin = Path.Combine(keep, Path.GetFileName(Path.ChangeExtension(cue, ".bin")));
                    var villa = YearOfTheDragonLevels.All[1];
                    var back = YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(villa, 0), YearOfTheDragonExport.ReadBuiltEntry(bin, villa.WadEntry));
                    if (fromGround?.FallHeight is int want)
                    {
                        float got = YearOfTheDragonTerrainCompiler.FallHeight(new Spyro.Editor.Core.Music.YearOfTheDragonDisc(bin).Executable(), YearOfTheDragonLevels.All[fromLevel]);
                        Expect(MathF.Abs(got - Math.Max(0, want) / 16f) < 0.1f, $"Year of the Dragon: the game made has {YearOfTheDragonLevels.All[fromLevel].Name}'s fall height under the deadly water ({got:0.#})");
                    }
                    Expect(back.Sectors.Sum(s => s.NearFaces.Count) == window.YotdEditsForTesting.Find(1, 0)!.NewGround!.Faces, $"Year of the Dragon: the game made holds Sunny Villa's blank ground ({back.Sectors.Sum(s => s.NearFaces.Count)} faces)");
                }
                window.LeaveOtherGameLevelsOut("yotd", [new(1, "Sunny Villa", "left out by the lab")]);
                made = (Task)Invoke(window, "CreateYotdBinAsync")!;
                Wait(() => made.IsCompleted, 1200);
                Say("  status: " + Status());
                if (window.YotdLastCueForTesting is { } leftCue && File.Exists(leftCue))
                {
                    string bin = Path.ChangeExtension(leftCue, ".bin");
                    var villa = YearOfTheDragonLevels.All[1];
                    var disc = new Spyro.Editor.Core.Music.YearOfTheDragonDisc(yotd);
                    Expect(YearOfTheDragonExport.ReadBuiltEntry(bin, villa.WadEntry).AsSpan().SequenceEqual(YearOfTheDragonLevels.ReadEntry(disc, villa)) && Status().Contains("left out", StringComparison.Ordinal),
                        "Year of the Dragon: with Sunny Villa left out, the game made has the game's own Sunny Villa (and says so)");
                    File.Delete(bin); File.Delete(leftCue);
                }
                else Expect(false, "Year of the Dragon: Create BIN with Sunny Villa left out");
                window.PutBackOtherGameLevel("yotd", 1);
            }
        }
        finally
        {
            MainWindow.Spyro2NoticeAnswerForTesting = null;
            MainWindow.YotdNoticeAnswerForTesting = null;
            MainWindow.Spyro2ProblemsForTesting = null;
            MainWindow.Spyro2OutputFolderForTesting = null;
            MainWindow.YotdOutputFolderForTesting = null;
            MainWindow.Spyro2DiscPickerForTesting = null;
            MainWindow.YotdDiscPickerForTesting = null;
            try { window.Close(); Pump(); } catch { }
            Environment.CurrentDirectory = repo;
        }
        Say(failures == 0 ? "MENUS_UNIFIED_LAB_OK" : $"MENUS_UNIFIED_LAB_FAILED {failures}");
    }

    private static void CopyTree(string from, string to)
    {
        // An APFS clone where it can (instant, no room taken), else a copy.
        var copy = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cp", ["-Rc", from, to]) { UseShellExecute = false })!;
        copy.WaitForExit();
        if (copy.ExitCode != 0) throw new IOException($"Could not copy {from} to {to}.");
    }

    private static MenuItem Item(Window window, string menu, string label) => ((MenuFlyout)Find<Button>(window, menu).Flyout!).Items.OfType<MenuItem>().Single(i => (i.Header as string) == label);
    private static T Get<T>(object target, string name) => Spyro2TabLabCases.Get<T>(target, name);
    private static object? Invoke(object target, string name, params object?[] args) => Spyro2TabLabCases.Invoke(target, name, args);
    private static T Find<T>(Control root, string name) where T : Control => root.GetLogicalDescendants().OfType<T>().Distinct().Single(c => c.Name == name);
    private static void Pump() => Dispatcher.UIThread.RunJobs();
    private static void Settle(int frames) { for (int i = 0; i < frames; i++) { Pump(); Thread.Sleep(40); AvaloniaHeadlessPlatform.ForceRenderTimerTick(); } Pump(); }
    private static void Wait(Func<bool> predicate, int seconds = 20) { var until = DateTime.UtcNow.AddSeconds(seconds); while (!predicate()) { Pump(); if (DateTime.UtcNow > until) throw new TimeoutException(); Thread.Sleep(10); } Pump(); }
}
