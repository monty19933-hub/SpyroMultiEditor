using System.Reflection;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Spyro.Editor.App.Views;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Scene;

/// <summary><c>--created-games-ui</c> (no disc): Create BIN pressed in the window a finished Random Game shows starts Create
/// BIN on Spyro the Dragon's and Spyro 2's tabs (it was turned away there until 2.0); ☰ › Save Created Games To… (project,
/// beside the editor, a folder of the player's) and where a finished game then goes, that it is shown there, and that it
/// stays in the project when the folder can't be used; Show Game File finds the last game after the editor was closed.
/// <c>--created-games-lab &lt;s1|s2&gt; &lt;folder&gt;</c> (discs; SPYRO_EDITOR_WORKSPACE = a copy of a project holding a Random Game):
/// the same window and button with the real game, which is made and saved in the folder.</summary>
internal static class CreatedGamesUiCases
{
    private const string Waiting = "Wait for Random Game to finish before creating a BIN.";

    internal static void Run()
    {
        int checks = 0;
        void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); checks++; }
        string root = Directory.CreateTempSubdirectory("created-games-ui-").FullName, previous = Environment.CurrentDirectory;
        string? workspace = Environment.GetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE"), release = Environment.GetEnvironmentVariable("SPYRO_EDITOR_RELEASE");
        MainWindow? window = null;
        try
        {
            // ---- The folder itself.
            string settings = Path.Combine(root, "settings"), output = Path.Combine(root, "output"), mine = Path.Combine(root, "My games");
            Directory.CreateDirectory(output); Directory.CreateDirectory(mine);
            Check(CreatedGamesFolder.Read(settings) == new CreatedGamesChoice(), "Nothing chosen: games stay in the project.");
            foreach (var choice in new CreatedGamesChoice[] { new(CreatedGamesPlace.BesideEditor), new(CreatedGamesPlace.Folder, mine), new() })
            {
                CreatedGamesFolder.Save(settings, choice);
                Check(CreatedGamesFolder.Read(settings) == choice && Directory.GetFiles(settings).Length == 1, $"The choice {choice.Place} is kept.");
            }
            File.WriteAllText(Path.Combine(settings, CreatedGamesFolder.SettingsFile), "{ not json");
            Check(CreatedGamesFolder.Read(settings) == new CreatedGamesChoice(), "A damaged settings file means the project.");
            string app = Path.Combine(root, "Editor", "Spyro Multi-Editor.app", "Contents", "MacOS"), beside = Path.Combine(root, "Editor", "Created Games");
            Directory.CreateDirectory(app);
            Check(CreatedGamesFolder.BesideEditor(app) == (beside, null), "On a Mac the folder is beside the app, not in it.");
            string win = Path.Combine(root, "Windows editor");
            Directory.CreateDirectory(Path.Combine(win, "support", "app"));
            foreach (string f in new[] { "spyro-level-catalog.json", "spyro-object-templates.json" }) File.WriteAllText(Path.Combine(win, "support", f), "{}");
            Check(CreatedGamesFolder.BesideEditor(Path.Combine(win, "support", "app")) == (Path.Combine(win, "Created Games"), null), "On Windows the folder is in the editor's own, beside its launcher.");
            Check(CreatedGamesFolder.BesideEditor("/private/var/folders/x/T/AppTranslocation/1/d/Spyro Multi-Editor.app/Contents/MacOS") is (null, { } moved) && moved.Contains("move the app", StringComparison.Ordinal),
                "A Mac's temporary copy of the app says to move it.");
            Check(CreatedGamesFolder.Refusal(Path.Combine(root, "unplugged"), create: false) is { } gone && gone.Contains("isn't there", StringComparison.Ordinal) && !Directory.Exists(Path.Combine(root, "unplugged")),
                "A chosen folder that is gone is said, not made again.");
            Check(CreatedGamesFolder.Refusal(mine, create: false) == null && Directory.GetFileSystemEntries(mine).Length == 0, "Looking whether a folder can be used leaves nothing in it.");

            string Game(string name, string text, bool eggs = false)
            {
                string cue = Path.Combine(output, name + ".cue");
                File.WriteAllText(cue, $"FILE \"{name}.bin\" BINARY"); File.WriteAllText(Path.ChangeExtension(cue, ".bin"), text);
                if (eggs) File.WriteAllText(Path.ChangeExtension(cue, ".eggs.json"), text);
                return cue;
            }
            string Text(string folder, string file) => File.Exists(Path.Combine(folder, file)) ? File.ReadAllText(Path.Combine(folder, file)) : "none";
            string put = CreatedGamesFolder.Put(Game("Test", "first", eggs: true), mine, [null, Path.Combine(root, "no such disc.bin")]);
            Check(put == Path.Combine(mine, "Test.cue") && Text(mine, "Test.bin") == "first" && Text(mine, "Test.eggs.json") == "first" && Directory.GetFiles(output).Length == 0,
                "The finished game moves there with its CUE and egg map.");
            File.WriteAllText(Path.Combine(mine, "Test.bin.0123.part"), "left by an editor closed in the middle"); File.WriteAllText(Path.Combine(mine, "Holiday.txt"), "the player's");
            CreatedGamesFolder.Put(Game("Test", "second"), mine, []);
            Check(Text(mine, "Test.bin") == "second" && Text(mine, "Test.eggs.json") == "none" && Text(mine, "Holiday.txt") == "the player's" && Directory.GetFiles(mine).Length == 3,
                "The next one takes its place, with no egg map of another game and no leftovers; other files stay.");
            string disc = Path.Combine(mine, "Test.bin"), refused = "";
            string third = Game("Test", "third");
            try { CreatedGamesFolder.Put(third, mine, [disc]); } catch (Exception e) when (e is InvalidOperationException or InvalidDataException or IOException) { refused = e.Message; }
            Check(refused.Length > 0 && Text(mine, "Test.bin") == "second" && Text(output, "Test.bin") == "third", "The player's own disc is never replaced: " + refused);
            Directory.CreateDirectory(Path.Combine(root, "blocked", "Test.bin")); refused = "";
            try { CreatedGamesFolder.Put(third, Path.Combine(root, "blocked"), []); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { refused = e.Message; }
            Check(refused.Length > 0 && Text(output, "Test.bin") == "third" && Text(output, "Test.cue").Contains("Test.bin", StringComparison.Ordinal) && Directory.GetFiles(Path.Combine(root, "blocked")).Length == 0,
                "When it can't be put there, the game is whole where it was.");
            Check(CreatedGamesFolder.Put(third, output, []) == third && Text(output, "Test.bin") == "third", "The output folder itself: nothing to move.");
            foreach (string f in Directory.GetFiles(output).Concat(Directory.GetFiles(mine))) File.Delete(f);

            // ---- The window: a made-up Spyro 2 game, no disc.
            File.WriteAllText(Path.Combine(root, "spyro-level-catalog.json"), "{\"levels\":[]}");
            Environment.CurrentDirectory = root; Environment.SetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE", root); Environment.SetEnvironmentVariable("SPYRO_EDITOR_RELEASE", "1");
            var game = new Spyro2TabUiCases.MadeUpGame(root);
            MainWindow.Spyro2SourceForTesting = () => game;
            MainWindow.CreatedGamesSettingsForTesting = settings; MainWindow.EditorBaseForTesting = app;
            List<string> shown = [];
            var catalog = LevelCatalog.Load(RandomGameUiCases.FindCatalogFolder());
            MainWindow Open()
            {
                var w = new MainWindow { OpenPathOverrideForTesting = shown.Add }; w.Show(); Pump();
                foreach (string field in new[] { "_retailCatalog", "_catalog" }) Field(field).SetValue(w, catalog);
                w.SelectEditorGame(EditorGame.Spyro2); Pump();
                Click(Find<Button>(w, "Spyro2NavigatorLevel_1")); Wait(() => w.Spyro2LevelForTesting?.Index == 1);
                return w;
            }
            window = Open();
            string Status1() => ((TextBlock)Field("_statusText").GetValue(window)!).Text ?? "";
            string Status2() => Find<TextBlock>(window, "Spyro2Status").Text ?? "";

            // Create BIN in the window a finished Random Game shows.
            void Finish(Task run, string button)
            {
                Wait(() => window.OwnedWindows.Count == 1);
                Click(Find<Button>(window.OwnedWindows[0], button));
                Wait(() => run.IsCompleted);
                run.GetAwaiter().GetResult();
            }
            var made2 = new RandomGameMade { LevelId = 1, Place = "Glimmer", Name = "TEST", Made = true, Seed = 7, Treasure = 400, TreasureWanted = 400 };
            Finish(window.RunSpyro2RandomGameAsync(async () =>
            {
                await window.CreateSpyro2BinAsync();
                Check(game.Builds == 0 && Status2() == Waiting, "While a Random Game is made, Spyro 2's Create BIN waits and says so: " + Status2());
                Field("_spyro2RandomGameCreateBin").SetValue(window, await window.ReviewRandomGameAsync(SceneryGame.Spyro2, "Made", "One level", [made2], ""));
            }), "Spyro2RandomGameCreateBin");
            Check(game.Builds == 1 && Status2().StartsWith("Made Spyro 2 - Edited.cue", StringComparison.Ordinal), "Spyro 2: Create BIN in the finished window makes the game: " + Status2());
            var options = new RandomGameOptions { Seed = 7 };
            var plan = RandomGamePlanner.Make(options);
            var record = RandomGameRecord.From(options, "spyro1");
            Finish(window.RunRandomGameAsync(async () =>
            {
                await (Task)Method("CreateObjectTestBinAsync").Invoke(window, null)!;
                Check(Status1() == Waiting, "While a Random Game is made, Spyro the Dragon's Create BIN waits and says so: " + Status1());
                await (Task)Method("ShowRandomGameMadeAsync").Invoke(window, [record, plan, null])!;
            }), "RandomGameCreateBin");
            Check(Status1() != Waiting && Status1().Length > 0, "Spyro the Dragon: Create BIN in the finished window starts it (here it goes on to ask for the disc): " + Status1());

            // Where the game went: in the project, shown.
            string last = Path.Combine(output, "Spyro 2 - Edited.cue");
            Check(window.Spyro2LastCueForTesting == last && shown.SequenceEqual([last]) && Status2().EndsWith($"It is in {output}.", StringComparison.Ordinal), "The finished game is shown in its folder, and the folder is named: " + Status2());

            // ☰ › Save Created Games To…
            void Choose(Action<Window> choose, bool saves = true)
            {
                var item = ((MenuFlyout)Find<Button>(window!, "Spyro2Menu").Flyout!).Items.OfType<MenuItem>().Single(i => (i.Header as string) == ShellMenuWords.CreatedGamesFolder);
                item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Wait(() => window!.OwnedWindows.Count == 1);
                var dialog = window!.OwnedWindows[0];
                choose(dialog); Pump();
                Click(Find<Button>(dialog, "CreatedGamesSave")); Pump();
                if (!saves) { Check(Find<TextBlock>(dialog, "CreatedGamesProblem") is { IsVisible: true, Text.Length: > 10 }, "What can't be used is said in the window."); Click(Find<Button>(dialog, "CreatedGamesCancel")); }
                Wait(() => window.OwnedWindows.Count == 0);
            }
            void Tick(Window d, string name) => Find<RadioButton>(d, name).IsChecked = true;
            string Make() { var run = window!.CreateSpyro2BinAsync(); Wait(() => run.IsCompleted); return window.Spyro2LastCueForTesting!; }
            Choose(d =>
            {
                Check(Find<RadioButton>(d, "CreatedGamesProject").IsChecked == true && Find<TextBlock>(d, "CreatedGamesProjectPath").Text == output, "It starts at the project's folder.");
                Tick(d, "CreatedGamesFolder");
            }, saves: false);
            Check(CreatedGamesFolder.Read(settings).Place == CreatedGamesPlace.Project, "No folder chosen: nothing changes.");
            Choose(d => Tick(d, "CreatedGamesBeside"));
            Check(Status2() == $"Create BIN saves your games in {beside}." && Make() == Path.Combine(beside, "Spyro 2 - Edited.cue") && File.Exists(Path.Combine(beside, "Spyro 2 - Edited.bin")) && !File.Exists(last) &&
                shown[^1] == Path.Combine(beside, "Spyro 2 - Edited.cue"), "Next to the editor: the game goes there and is shown there: " + Status2());
            MainWindow.CreatedGamesPickerForTesting = () => mine;
            Choose(d => { Click(Find<Button>(d, "CreatedGamesPick")); Pump(); Check(Find<RadioButton>(d, "CreatedGamesFolder").IsChecked == true && Find<TextBlock>(d, "CreatedGamesPath").Text == mine, "Choosing a folder ticks it."); });
            Check(Make() == Path.Combine(mine, "Spyro 2 - Edited.cue"), "A folder of the player's: the game goes there: " + Status2());
            Directory.Delete(mine, true);
            Check(Make() == last && File.Exists(last) && Status2().Contains($"could not go to your folder for created games, so it is in {output}. The folder {mine} isn't there.", StringComparison.Ordinal) && !Directory.Exists(mine),
                "The folder is gone: the game stays in the project, and Create BIN says so: " + Status2());

            // Opened again: Show Game File finds the newest game.
            window.Close(); Pump();
            window = Open();
            File.SetLastWriteTime(Path.ChangeExtension(last, ".bin"), new DateTime(2026, 12, 20, 9, 5, 0));
            shown.Clear();
            Method("ShowSpyro2Game").Invoke(window, null);
            Check(shown.SequenceEqual([last]) && Status2().StartsWith("This is Spyro 2 - Edited.cue, made December 20, 09:05.", StringComparison.Ordinal), "Show Game File finds the last game after the editor was closed: " + Status2());
            Method("ShowExportedGame").Invoke(window, null);
            Check(shown.Count == 1 && Status1().StartsWith("No game has been made here yet.", StringComparison.Ordinal), "With no game of this kind it says so: " + Status1());
            // (One made before Spyro Multi-Editor 1.0.1 had Spyro Editor's name.)
            string older = Game(CreatedGameFiles.OlderBaseName(CreatedGameFiles.Kind.AuthoredLevel), "older");
            Method("ShowExportedGame").Invoke(window, null);
            Check(shown[^1] == older && Status1().StartsWith("This is " + Path.GetFileName(older), StringComparison.Ordinal), "Spyro the Dragon's last game is found by either name: " + Status1());
            Console.WriteLine($"CREATED_GAMES_UI_OK checks={checks}");
        }
        finally
        {
            MainWindow.Spyro2SourceForTesting = null; MainWindow.CreatedGamesSettingsForTesting = null; MainWindow.EditorBaseForTesting = null; MainWindow.CreatedGamesPickerForTesting = null;
            window?.Close();
            Environment.CurrentDirectory = previous;
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE", workspace); Environment.SetEnvironmentVariable("SPYRO_EDITOR_RELEASE", release);
            try { Directory.Delete(root, true); } catch (IOException) { }
        }
    }

    internal static void Lab(string tab, string folder)
    {
        string project = Environment.GetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE")!, settings = Path.Combine(folder, "settings"), games = Path.Combine(folder, "games");
        Environment.CurrentDirectory = project; Environment.SetEnvironmentVariable("SPYRO_EDITOR_RELEASE", "1");
        Directory.CreateDirectory(games);
        CreatedGamesFolder.Save(settings, new(CreatedGamesPlace.Folder, games)); MainWindow.CreatedGamesSettingsForTesting = settings;
        var clock = System.Diagnostics.Stopwatch.StartNew(); string told = "";
        void Say(string line) => Console.WriteLine($"{clock.Elapsed.TotalSeconds,7:0.0} s  {line}");
        var window = new MainWindow { OpenPathOverrideForTesting = p => Say("shown: " + p) };
        void Until(Func<bool> done, int seconds)
        {
            double end = clock.Elapsed.TotalSeconds + seconds;
            while (!done())
            {
                Pump(); Thread.Sleep(5);
                string now = ((TextBlock)Field(tab == "s1" ? "_statusText" : "_spyro2Status").GetValue(window)!).Text ?? "";
                if (now != told) { told = now; Say(now[..Math.Min(900, now.Length)]); }
                if (clock.Elapsed.TotalSeconds > end) throw new TimeoutException(told);
            }
        }
        MainWindow.GroundingAnswerForTesting = (text, _) => { Say("grounding notice: " + text.ReplaceLineEndings(" ")); return 0; };
        MainWindow.Spyro2ProblemsForTesting = p => Say("PROBLEMS " + string.Join(" | ", p));
        window.Show(); double rest = clock.Elapsed.TotalSeconds + 3; Until(() => clock.Elapsed.TotalSeconds > rest, 60);
        Until(() => (bool)Field("_loadingLevel").GetValue(window)! == false, 300);
        Task run;
        if (tab == "s2")
        {
            window.SelectEditorGame(EditorGame.Spyro2); Pump(); Click(Find<Button>(window, "Spyro2NavigatorLevel_0")); Until(() => window.Spyro2LevelForTesting?.Index == 0, 300);
            var record = RandomGameRecord.Read(project, "spyro2")!;
            Say($"seed {record.Seed}, {record.Made.Count} levels");
            run = window.RunSpyro2RandomGameAsync(async () => Field("_spyro2RandomGameCreateBin").SetValue(window, await window.ReviewRandomGameAsync(SceneryGame.Spyro2, "Your random Spyro 2 game is made", "", record.Made, "")));
        }
        else
        {
            var record = RandomGameRecord.Read(project)!;
            Say($"seed {record.Seed}, {record.Made.Count} levels");
            run = window.RunRandomGameAsync(() => (Task)Method("ShowRandomGameMadeAsync").Invoke(window, [record, RandomGamePlanner.Make(record.Options()), null])!);
        }
        Until(() => window.OwnedWindows.Count == 1, 60);
        Say("Create BIN pressed in: " + window.OwnedWindows[0].Title);
        Click(window.OwnedWindows[0].GetLogicalDescendants().OfType<Button>().Single(b => b.Name?.EndsWith("RandomGameCreateBin", StringComparison.Ordinal) == true));
        var seen = new HashSet<Window>();
        Until(() =>
        {
            foreach (var w in window.OwnedWindows.Where(seen.Add).ToList())
                Say("WINDOW " + w.Title + ": " + string.Join(" / ", w.GetLogicalDescendants().OfType<TextBlock>().Select(t => t.Text).Where(t => t?.Length > 0).Take(12)));
            if (window.OwnedWindows.FirstOrDefault(w => w.Name == "ProjectExportScope") is { } ask) Click(Find<Button>(ask, "ExportCreate"));
            return run.IsCompleted;
        }, 1500);
        run.GetAwaiter().GetResult(); Until(() => true, 5); Pump();
        Say(((TextBlock)Field(tab == "s1" ? "_statusText" : "_spyro2Status").GetValue(window)!).Text ?? "");
        foreach (var f in new DirectoryInfo(games).GetFiles()) Say($"RESULT {f.Name} {f.Length:N0}");
        window.Close(); Pump();
        Console.WriteLine("CREATED_GAMES_LAB_DONE");
    }

    private static FieldInfo Field(string name) => typeof(MainWindow).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!;
    private static MethodInfo Method(string name) => typeof(MainWindow).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance)!;
    private static void Click(Button b) => b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    private static T Find<T>(Control root, string name) where T : Control => root.GetLogicalDescendants().OfType<T>().Distinct().Single(c => c.Name == name);
    private static void Pump() => Dispatcher.UIThread.RunJobs();
    private static void Wait(Func<bool> done, int seconds = 30) { var until = DateTime.UtcNow.AddSeconds(seconds); while (!done()) { Pump(); if (DateTime.UtcNow > until) throw new TimeoutException(); Thread.Sleep(5); } Pump(); }
}
