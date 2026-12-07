using System.Reflection;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Spyro.Editor.App;
using Spyro.Editor.App.Views;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Spyro2;

/// <summary><c>--objects-everywhere-lab &lt;out&gt; &lt;Spyro 2 disc&gt; &lt;Spyro the Dragon disc&gt; &lt;Year of the Dragon disc&gt; [levels]</c>
/// (lab, scratch copies of the discs): the owner's crash path of 2026-11-24 in the editor itself. A Spyro 2 Random Game (the
/// owner's seed, Year of the Dragon's looks; OE_RG_LEVELS, default Scorch) whose record must keep each look's whole name; then
/// on every Spyro 2 level asked for (default all 29) Add Object's window opened and its "Spyro the Dragon" list read (it
/// overflowed the stack and closed the editor in 11 levels before the fix), then its Year of the Dragon list; and once a
/// list made to fail, which must be said in the window and in a notice with the editor still open.</summary>
internal static class ObjectsEverywhereLab
{
    internal static void Run(string outFolder, string spyro2Disc, string spyro1Disc, string yotdDisc, IReadOnlyList<int>? levels)
    {
        Directory.CreateDirectory(outFolder);
        string root = Directory.CreateTempSubdirectory("objects-everywhere-lab-").FullName;
        File.Copy(Path.Combine(Environment.CurrentDirectory, "spyro-level-catalog.json"), Path.Combine(root, "spyro-level-catalog.json"));
        var log = new List<string>();
        void Say(string line) { Console.WriteLine(line); log.Add(line); }
        Environment.CurrentDirectory = root;
        Environment.SetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE", root);
        Environment.SetEnvironmentVariable("SPYRO_EDITOR_RELEASE", "1");
        YearOfTheDragonDiscLocator.Configure(new Spyro.Editor.Core.Workspace.EditorWorkspace(root), yotdDisc);
        var window = new MainWindow();
        window.Show(); Pump();
        BackgroundWork.Register();
        BackgroundWork.OwnerForTesting = window; BackgroundWork.QuietForTesting = true;
        ((TextBox)typeof(MainWindow).GetField("_discImagePathBox", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(window)!).Text = spyro1Disc;
        Find<Button>(window, "GameTabSpyro2").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
        MainWindow.Spyro2DiscPickerForTesting = () => { Spyro2DiscLocator.Configure(new Spyro.Editor.Core.Workspace.EditorWorkspace(root), spyro2Disc); return Task.CompletedTask; };
        ((MenuFlyout)Find<Button>(window, "Spyro2Menu").Flyout!).Items.OfType<MenuItem>().Single(i => (i.Header as string) == "Open Game…").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)); Pump();
        Open(window, 1);

        // A Spyro 2 Random Game as the owner made one (their seed, Year of the Dragon's looks).
        int[] rg = Environment.GetEnvironmentVariable("OE_RG_LEVELS") is { Length: > 0 } l ? [.. l.Split(',').Select(int.Parse)] : [15];
        var options = new RandomGameOptions { Seed = 939332909, Levels = rg, Kinds = LookGames.YearOfTheDragon, Looks = LookGames.YearOfTheDragon, Difficulty = LevelDifficulty.Medium };
        window.Spyro2RandomGameChoiceForTesting = () => new(options, FillIn: true, OwnSky: false, ClearObjects: false);
        var task = window.Spyro2RandomGameAsync(); Wait(() => task.IsCompleted, 3600);
        task.GetAwaiter().GetResult();
        var record = window.LastSpyro2RandomGameForTesting ?? throw new InvalidOperationException("No Spyro 2 random game.");
        foreach (var m in record.Made)
        {
            Say($"random game: {m.Place}: {(m.Made ? $"{m.Name} ({m.Look}, seed {m.Seed}), gems {m.Treasure}/{m.TreasureWanted}" : "its own ground")}");
            Check(!m.Made || m.Look == "Spyro the Dragon's" || m.Look.StartsWith("Year of the Dragon's ", StringComparison.Ordinal) && !m.Look.EndsWith("Sgt", StringComparison.Ordinal),
                $"{m.Place}: the look's whole name is kept ({m.Look})");
        }

        // Add Object on every level asked for: Spyro the Dragon's list, then Year of the Dragon's.
        int s1Source = 0, yotdSource = Spyro2Levels.Count + 1;
        bool faultShown = false;
        foreach (int index in levels ?? [.. Enumerable.Range(0, Spyro2Levels.Count)])
        {
            Open(window, index);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var shown = window.ShowSpyro2AddObjectAsync();
            Wait(() => window.Spyro2AddObjectWindowForTesting != null, 60);
            var (source, list, note) = window.Spyro2AddObjectWindowForTesting!.Value;
            List<string> Items() => list.ItemsSource is System.Collections.IEnumerable e ? [.. e.Cast<object>().Select(o => o.ToString() ?? "")] : [];
            source.SelectedIndex = s1Source;
            Wait(() => Items().Count == Spyro2Spyro1Catalog.Kinds.Count || (note.Text ?? "").StartsWith("This list could not", StringComparison.Ordinal), 300);
            var s1 = Items();
            int s1Ok = s1.Count(t => !t.EndsWith("can't come in", StringComparison.Ordinal));
            Check(s1.Count == Spyro2Spyro1Catalog.Kinds.Count, $"{Spyro2Levels.All[index].Name}: Spyro the Dragon's list read ({s1.Count} kinds, {s1Ok} can come in; {clock.Elapsed.TotalSeconds:0.0}s)");
            source.SelectedIndex = yotdSource;
            Wait(() => Items().Count == YotdIntoSpyro1Count || (note.Text ?? "").StartsWith("This list could not", StringComparison.Ordinal), 300);
            var y = Items();
            int yOk = y.Count(t => !t.EndsWith("can't come in", StringComparison.Ordinal));
            Check(y.Count == YotdIntoSpyro1Count, $"{Spyro2Levels.All[index].Name}: Year of the Dragon's list read ({y.Count} kinds, {yOk} can come in)");
            Say($"{index,2} {Spyro2Levels.All[index].Name,-18} Spyro the Dragon {s1Ok,2}/{s1.Count}  Year of the Dragon {yOk,2}/{y.Count}  ({clock.Elapsed.TotalSeconds:0.0}s)");
            if (!faultShown)
            {
                // A list that fails: said in the window and a notice, the editor still open.
                int before = BackgroundWork.ProblemsForTesting.Count;
                MainWindow.Spyro2AddObjectFillFaultForTesting = at => { if (at == s1Source) throw new NullReferenceException("a made-up fault in the lab"); };
                source.SelectedIndex = s1Source;
                Wait(() => (note.Text ?? "").StartsWith("This list could not be read", StringComparison.Ordinal), 60);
                Check(BackgroundWork.ProblemsForTesting.Count == before + 1 && BackgroundWork.ProblemsForTesting[^1].StartsWith("Listing what Add Object can bring did not finish: a made-up fault in the lab", StringComparison.Ordinal) && window.IsVisible,
                    "a list made to fail is said in the window and a notice; the editor stays open: " + note.Text);
                MainWindow.Spyro2AddObjectFillFaultForTesting = null;
                faultShown = true;
            }
            window.OwnedWindows.First(w => w.Name == "Spyro2AddObjectDialog").Close();
            Wait(() => shown.IsCompleted, 60);
        }
        Check(BackgroundWork.ProblemsForTesting.Count == 1, "nothing else failed in the background: " + string.Join(" | ", BackgroundWork.ProblemsForTesting));
        File.WriteAllLines(Path.Combine(outFolder, "objects-everywhere-lab.log"), log);
        window.Close(); Pump();
        Console.WriteLine($"OBJECTS_EVERYWHERE_LAB_OK checks={checks}");
    }

    private static int YotdIntoSpyro1Count => Spyro.Editor.Core.Spyro2ToSpyro1.YotdIntoSpyro1.Spyro2Kinds.Count();

    private static void Open(MainWindow window, int index)
    {
        var opening = (Task<bool>)typeof(MainWindow).GetMethod("OpenSpyro2LevelByIndexAsync", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(window, [index])!;
        Wait(() => opening.IsCompleted, 600);
        if (!opening.Result) throw new InvalidOperationException($"Level {index} did not open.");
    }

    private static int checks;
    private static void Check(bool ok, string what) { if (!ok) throw new InvalidOperationException(what); checks++; Console.WriteLine("ok   " + what); }
    private static T Find<T>(Control root, string name) where T : Control => root.GetLogicalDescendants().OfType<T>().Distinct().Single(c => c.Name == name);
    private static void Pump() { for (int i = 0; i < 3; i++) { Dispatcher.UIThread.RunJobs(); Thread.Sleep(5); } }
    private static void Wait(Func<bool> done, int seconds) { var until = DateTime.UtcNow.AddSeconds(seconds); while (!done()) { Pump(); if (DateTime.UtcNow > until) throw new TimeoutException(); } Pump(); }
}
