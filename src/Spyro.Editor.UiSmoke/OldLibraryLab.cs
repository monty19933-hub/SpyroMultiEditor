using System.Diagnostics;
using System.Reflection;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Spyro.Editor.App.Views;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary><c>--old-library-lab &lt;s1|s2|y3&gt; &lt;level|game&gt; [cancel|quit|kill]</c> (lab, discs needed; the project is SPYRO_EDITOR_WORKSPACE, with its
/// discs chosen): what a player sees when the libraries of buildings and looks in editor-cache are of an older version, or missing, and Random Level
/// or Random Game is used: every line the window shows with its time, the longest the window did not answer, what was written and how long it took.
/// game + "window" = through the Random Game window as it opens, ended once the first level is begun and the libraries are written;
/// "stop" = its Stop pressed 2 seconds after Make, then Make again.
/// Half way through the reading: cancel = the window's Cancel, then opened again; quit = the app closed; kill = the program ended at once.</summary>
internal static class OldLibraryLab
{
    internal static void Run(string tab, string what, string? half)
    {
        string project = Environment.GetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE")!, cache = Path.Combine(project, "editor-cache"); Environment.CurrentDirectory = project;
        Environment.SetEnvironmentVariable("SPYRO_EDITOR_RELEASE", "1");
        string[] libraries = ["scenery-library/scenery-library.json", "spyro2-looks/spyro2-looks.json", "yotd-looks/yotd-looks.json"];
        string Versions() => string.Join(", ", libraries.Select(l => { string f = Path.Combine(cache, l); if (!File.Exists(f)) return Path.GetFileNameWithoutExtension(l) + " none"; using var r = new StreamReader(f); var head = new char[24]; int n = r.Read(head, 0, 24); return Path.GetFileNameWithoutExtension(l) + " " + new string(head, 0, n).Split(',')[0].Replace("{\"version\":", "version "); }));
        var clock = Stopwatch.StartNew(); void Say(string line) => Console.WriteLine($"{clock.Elapsed.TotalSeconds,7:0.0} s  {line}");
        Say("before: " + Versions());
        double longest = 0; string at = ""; int slow = 0; var told = new Dictionary<string, string>(); var writes = new Dictionary<string, DateTime>();
        var window = new MainWindow { Width = 1440, Height = 900 };
        string Text(string field) => (typeof(MainWindow).GetField(field, BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(window) as TextBlock)?.Text ?? "";
        void Tick()
        {
            double t0 = clock.Elapsed.TotalMilliseconds; Dispatcher.UIThread.RunJobs(); double took = clock.Elapsed.TotalMilliseconds - t0;
            void Tell(string where, string text) { if (text.Length > 0 && told.GetValueOrDefault(where) != text) { told[where] = text; Say($"[{where}] {text.ReplaceLineEndings(" / ")[..Math.Min(230, text.ReplaceLineEndings(" / ").Length)]}"); } }
            Tell("status", Text(tab == "s1" ? "_statusText" : tab == "s2" ? "_spyro2Status" : "_yotdStatus"));
            foreach (var owned in window.OwnedWindows.ToList())
                foreach (var block in owned.GetLogicalDescendants().OfType<TextBlock>().Where(b => b.Name?.EndsWith("Summary", StringComparison.Ordinal) == true || b.Name?.EndsWith("Progress", StringComparison.Ordinal) == true || b.Name?.EndsWith("Status", StringComparison.Ordinal) == true || owned.Name?.EndsWith("Progress", StringComparison.Ordinal) == true && b.Name?.EndsWith("ProgressTime", StringComparison.Ordinal) == false))
                    Tell(owned.Name + "." + block.Name, block.Text ?? "");
            if (took > longest) { longest = took; at = told.Values.LastOrDefault() ?? ""; } if (took > 200) { slow++; Say($"(the window did not answer for {took:0} ms)"); }
            foreach (string l in libraries) { string f = Path.Combine(cache, l); if (File.Exists(f) && writes.GetValueOrDefault(l) is var was && File.GetLastWriteTimeUtc(f) is var now && now != was) { if (was != default) Say("written: " + l); writes[l] = now; } }
        }
        void Wait(Func<bool> done, int seconds) { double until = clock.Elapsed.TotalSeconds + seconds; while (!done()) { Tick(); Thread.Sleep(5); if (clock.Elapsed.TotalSeconds > until) throw new TimeoutException("Waited too long."); } Tick(); }
        void Rest(double seconds) { double until = clock.Elapsed.TotalSeconds + seconds; while (clock.Elapsed.TotalSeconds < until) { Tick(); Thread.Sleep(5); } }
        T Find<T>(Control root, string name) where T : Control => root.GetLogicalDescendants().OfType<T>().First(c => c.Name == name);
        void Click(Button b) => b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        object? Call(string method, params object?[] with) => typeof(MainWindow).GetMethods(BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance).First(m => m.Name == method && m.GetParameters().Length == with.Length).Invoke(window, with);

        MainWindow.YotdNoticeAnswerForTesting = (h, t, b) => { Say("NOTICE " + h + ": " + t); return 0; };
        window.Show(); Rest(3);
        if (tab == "s2") { window.SelectEditorGame(EditorGame.Spyro2); Rest(1); Click(Find<Button>(window, "Spyro2NavigatorLevel_1")); Wait(() => window.Spyro2LevelForTesting?.Index == 1, 300); }
        if (tab == "y3") { window.SelectEditorGame(EditorGame.YearOfTheDragon); Rest(1); Click(Find<Button>(window, "YotdNavigatorArea_1_0")); Wait(() => window.YotdAreaForTesting?.Key == "01.0", 300); }
        if (tab == "s1") Wait(() => (typeof(MainWindow).GetField("_loadingLevel", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(window) as bool?) != true, 300);
        Rest(2); longest = 0; slow = 0; double begun = clock.Elapsed.TotalSeconds; Say($"--- {what} on {tab}");
        bool Reading() => told.Any(t => t.Value.Contains("Reading the games' own", StringComparison.Ordinal) || t.Value.Contains("from your disc", StringComparison.Ordinal));
        if (what == "level")
        {
            Task Open()
            {
                if (tab == "s1") return (Task)Call("ShowRandomLevelDialogAsync", false)!;
                Find<Button>(window, tab == "s2" ? "Spyro2CreateMenu" : "YotdCreateMenu").Flyout!.ToString();
                ((MenuFlyout)Find<Button>(window, tab == "s2" ? "Spyro2CreateMenu" : "YotdCreateMenu").Flyout!).Items.OfType<MenuItem>().Single(i => (i.Header as string) == "Random Level…").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                return Task.CompletedTask;
            }
            Window Dialog() { Wait(() => window.OwnedWindows.Any(w => w.Name?.EndsWith("Dialog", StringComparison.Ordinal) == true), 60); return window.OwnedWindows.First(w => w.Name?.EndsWith("Dialog", StringComparison.Ordinal) == true); }
            Open(); var dialog = Dialog(); Say("the window is open: " + dialog.Name);
            Button Named(string end) => dialog.GetLogicalDescendants().OfType<Button>().First(b => b.Name?.EndsWith(end, StringComparison.Ordinal) == true);
            if (half != null)
            {
                Wait(Reading, 60); Rest(4); Say("half way: " + half);
                if (half == "kill") Process.GetCurrentProcess().Kill();
                if (half == "quit") { dialog.Close(); window.Close(); Tick(); Say("closed; " + Versions()); return; }
                Click(Named("Cancel")); Wait(() => window.OwnedWindows.Count == 0, 60); Say("cancelled: the window is closed"); Open(); dialog = Dialog(); Say("opened again");
            }
            else if (Reading() || dialog != null) { Rest(1); var seed = dialog.GetLogicalDescendants().OfType<TextBox>().First(b => b.Name?.EndsWith("Seed", StringComparison.Ordinal) == true); double t = clock.Elapsed.TotalMilliseconds; seed.Text = "4242"; Tick(); Say($"typed a seed while it reads: taken after {clock.Elapsed.TotalMilliseconds - t:0} ms"); }
            Wait(() => Named("Make").IsEnabled, 1200); Say("the level is shown and Make can be pressed");
            Click(Named("Cancel")); Wait(() => window.OwnedWindows.Count == 0, 60);
        }
        else if (half is "window" or "stop")
        {
            var task = tab == "s1" ? (Task)Call("RandomGameAsync")! : tab == "s2" ? window.Spyro2RandomGameAsync() : window.YotdRandomGameAsync();
            Wait(() => window.OwnedWindows.Any(w => w.Name?.EndsWith("RandomGameDialog", StringComparison.Ordinal) == true), 60);
            var dialog = window.OwnedWindows.First(w => w.Name?.EndsWith("RandomGameDialog", StringComparison.Ordinal) == true); Say("the window is open: " + dialog.Name); Rest(1);
            Button Named(string end) => dialog.GetLogicalDescendants().OfType<Button>().First(b => b.Name?.EndsWith(end, StringComparison.Ordinal) == true);
            Click(Named("RandomGameMake")); double pressed = clock.Elapsed.TotalSeconds; Tick(); Say($"Make pressed; windows open: {string.Join(", ", window.OwnedWindows.Select(w => w.Name))}");
            Wait(() => window.OwnedWindows.Any(w => w.Name?.EndsWith("Progress", StringComparison.Ordinal) == true) || task.IsCompleted, 600);
            Say($"the progress window came {clock.Elapsed.TotalSeconds - pressed:0.0} s after Make");
            if (half == "stop")
            {
                Rest(2); Click(window.OwnedWindows.First(w => w.Name?.EndsWith("Progress", StringComparison.Ordinal) == true).GetLogicalDescendants().OfType<Button>().First(b => b.Name?.EndsWith("RandomGameStop", StringComparison.Ordinal) == true));
                double stop = clock.Elapsed.TotalSeconds; Say("Stop pressed"); Wait(() => task.IsCompleted, 300);
                Say($"stopped {clock.Elapsed.TotalSeconds - stop:0.0} s later ({task.Status}); windows open: {window.OwnedWindows.Count}; files: {string.Join(", ", Directory.EnumerateFiles(project, "random-game*").Select(f => Path.GetFileName(f) + " " + File.GetLastWriteTime(f).ToString("HH:mm:ss")))}");
                task = tab == "s1" ? (Task)Call("RandomGameAsync")! : tab == "s2" ? window.Spyro2RandomGameAsync() : window.YotdRandomGameAsync();
                Wait(() => window.OwnedWindows.Any(w => w.Name?.EndsWith("RandomGameDialog", StringComparison.Ordinal) == true), 60);
                dialog = window.OwnedWindows.First(w => w.Name?.EndsWith("RandomGameDialog", StringComparison.Ordinal) == true); Say("asked for again: the window opens"); Click(Named("RandomGameMake"));
            }
            Wait(() => writes.Count == 3 && File.GetLastWriteTimeUtc(Path.Combine(cache, libraries[0])) > DateTime.UtcNow.AddMinutes(-3) && told.Values.Any(v => v.Contains("1 of", StringComparison.Ordinal)) && Versions().Contains("scenery-library version 6", StringComparison.Ordinal), 900); Rest(3);
            Say("after: " + Versions()); Process.GetCurrentProcess().Kill();
        }
        else
        {
            var game = new RandomGameOptions { Seed = 777, Kinds = LookGames.AllGames, Looks = LookGames.AllGames, Size = LevelSize.Small, Difficulty = LevelDifficulty.Medium, Levels = tab == "s1" ? [11, 12] : [1] }; Task task;
            if (tab == "s1") { window.RandomGameChoiceForTesting = () => new(game); task = (Task)Call("RandomGameAsync")!; }
            else if (tab == "s2") { window.Spyro2RandomGameChoiceForTesting = () => new(game, FillIn: true, OwnSky: false, ClearObjects: false) { KeepRewards = true, Everything = true }; task = window.Spyro2RandomGameAsync(); }
            else { window.YotdRandomGameChoiceForTesting = () => new(new YotdRandomGameOptions { Game = game }); task = window.YotdRandomGameAsync(); }
            // twice = asked for again while the looks are measured, before anything is shown.
            if (half == "twice")
            {
                Rest(3); bool first = task.IsCompleted; Say("asked for again; the first is " + (first ? "done" : "still going"));
                var second = tab == "s1" ? (Task)Call("RandomGameAsync")! : tab == "s2" ? window.Spyro2RandomGameAsync() : window.YotdRandomGameAsync();
                Rest(0.5); Say("the second was " + (second.IsCompleted ? "turned away" : "TAKEN, two run at once")); Wait(() => task.IsCompleted && second.IsCompleted, 1800);
                Say($"first: {task.Status} {task.Exception?.InnerException?.Message}; second: {second.Status} {second.Exception?.InnerException?.Message}"); half = null;
            }
            if (half != null) { Wait(Reading, 600); Rest(3); Say("half way: " + half); if (half == "kill") Process.GetCurrentProcess().Kill(); window.Close(); Tick(); Say("closed; " + Versions()); return; }
            Wait(() => task.IsCompleted, 3600); task.GetAwaiter().GetResult();
        }
        Say($"took {clock.Elapsed.TotalSeconds - begun:0.0} s; the window did not answer for at most {longest:0} ms, {slow} times over 200 ms (longest while: {at})");
        Say("after: " + Versions());
    }
}
