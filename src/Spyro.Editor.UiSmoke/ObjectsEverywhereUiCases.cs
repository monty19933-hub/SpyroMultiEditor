using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Spyro.Editor.App;
using Spyro.Editor.App.Views;
using Spyro.Editor.Core.Diagnostics;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Scene;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Spyro2ToSpyro1;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary><c>--objects-everywhere-ui</c> (the gate; no disc: a made-up Year of the Dragon game): the owner's crash of
/// 2026-11-24 and what came with its fix. Background work that fails is logged and said in one plain-words window and the
/// editor keeps running (a task nobody waits for, a second one while the window is open, a cancelled one saying nothing, a
/// step on the window's thread, a button's async handler, a guarded step; only an error nothing can carry on after is left to
/// close it); a level's name with a title's full stop ("Sgt. Byrd's Base") is not cut; every tab offers the other two games'
/// objects (Spyro the Dragon's: Spyro 2's and Year of the Dragon's; Spyro 2's: Spyro the Dragon's and Year of the Dragon's;
/// Year of the Dragon's: Spyro the Dragon's and Spyro 2's, its Add Object window listing them), and a list that fails to read
/// says so instead of staying on "Reading…" for ever.</summary>
internal static class ObjectsEverywhereUiCases
{
    private sealed class MadeUpGame : IYotdSource
    {
        public bool Fault { get; set; }
        public IReadOnlyList<YotdAreaRow> Areas { get; } = [new(29, 0, "Desert Ruins", "Midnight Mountain", "level")];

        public async Task<YotdAreaShown> LoadAsync(YotdAreaRow area, string pictureFolder, CancellationToken token)
        {
            Directory.CreateDirectory(pictureFolder);
            string picture = Path.Combine(pictureFolder, "ground.png");
            await TerrainTexturePngWriter.WriteRgbaAsync(picture, 8, 8, [.. Enumerable.Repeat(new Rgba32(200, 170, 90, 255), 64)]);
            var material = new AuthoredMaterial(-1, 0) { Image = picture };
            var surfaces = new List<AuthoredSurface>
            {
                new(Guid.NewGuid().ToString("N"), [new(0, 0, 500), new(1024, 0, 500), new(1024, 1024, 500), new(0, 1024, 500)], new ColorRgba(128, 128, 128), material),
            };
            var scene = SceneDocument.New("MADE UP") with { Surfaces = surfaces, ViewOnlyGame = YearOfTheDragonScene.GameName };
            return new YotdAreaShown(scene, [new(0, 0x001, "Gem (5)", "gem", new Vector3f(200, 200, 520), 0, 5)], null, "made up", new Vector3f(300, 300, 520), 64);
        }

        public YearOfTheDragonDisc? Disc => null;
        public IReadOnlyList<string> Check(YotdEdits edits) => [];
        public Task<string> BuildAsync(YotdEdits edits, string output, CancellationToken token) => throw new InvalidOperationException();
        public string? Refusal(int level, IEnumerable<YotdAreaEdits> edits) => null;
        public (int Now, int Release)? LevelGems(int level, IEnumerable<YotdAreaEdits> edits) => (5, 5);
        public IReadOnlyList<YotdForeignChoice> ForeignChoices(YotdAreaRow host) =>
            // (Fault: an error none of the list's own refusals expect, as a stack of a game's data gone wrong would be.)
            Fault ? throw new NullReferenceException("a made-up fault while reading the level")
                : [.. YearOfTheDragonForeign.Kinds.Select(k => new YotdForeignChoice(k, k.Role == YotdForeignRole.Prop ? 0 : 0x001, k.Role == YotdForeignRole.Prop ? "" : "Gem", null))];
    }

    internal static void Run()
    {
        int checks = 0;
        void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); checks++; }
        string root = Directory.CreateTempSubdirectory("objects-everywhere-ui-").FullName;
        string previous = Environment.CurrentDirectory;
        string? workspace = Environment.GetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE"), release = Environment.GetEnvironmentVariable("SPYRO_EDITOR_RELEASE");
        File.WriteAllText(Path.Combine(root, "spyro-level-catalog.json"), "{\"levels\":[]}");
        MainWindow? window = null;
        var problems = BackgroundWork.ProblemsForTesting;
        try
        {
            Environment.CurrentDirectory = root;
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE", root);
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_RELEASE", "1");
            EditorDiagnostics.Initialize("objects-everywhere-ui");
            var game = new MadeUpGame();
            MainWindow.YotdSourceForTesting = () => game;
            window = new MainWindow();
            window.Show(); Pump();
            BackgroundWork.Register();
            BackgroundWork.OwnerForTesting = window;
            lock (problems) problems.Clear();

            // 1. Background work that fails: logged, said in plain words, the editor still open.
            Task.Run(() => throw new InvalidOperationException("a made-up fault")).Forget("making the test pictures");
            Wait(() => Count(problems) == 1);
            Check(problems[0] == "Making the test pictures did not finish: a made-up fault (InvalidOperationException). The editor kept running and nothing you saved was changed: carry on, or try again. The details are in the editor's session log.",
                "a failed task nobody waits for is said in plain words: " + problems[0]);
            Check(BackgroundWork.OpenForTesting is { Name: "BackgroundProblem", Title: "Something did not finish" } notice && notice.IsVisible && window.IsVisible,
                "in a small window over the editor, which keeps running");
            Check(File.ReadAllText(EditorDiagnostics.Current.SessionLogPath).Contains("making the test pictures", StringComparison.Ordinal), "and in the session log with its details");
            Task.FromException(new InvalidDataException("The level's data is not as expected.")).Forget("reading the level");
            Wait(() => Count(problems) == 2);
            var lines = BackgroundWork.OpenForTesting!.GetLogicalDescendants().OfType<TextBlock>().Where(t => t.FontSize == 15).Select(t => t.Text).ToList();
            Check(lines.SequenceEqual(["Making the test pictures did not finish", "Reading the level did not finish"]) && problems[1].Contains(": The level's data is not as expected. The editor kept running", StringComparison.Ordinal),
                "a second one while the window is open joins it (a refusal's own words without the error's name)");
            Task.FromCanceled(new CancellationToken(true)).Forget("something cancelled");
            Task.Run(() => throw new OperationCanceledException()).Forget("something stopped");
            Pump(); Thread.Sleep(100); Pump();
            Check(Count(problems) == 2, "cancelled work says nothing");

            // 2. The window's thread: a step that fails, and a button whose async handler fails (the async handlers of lists
            // and buttons used to close the editor).
            Dispatcher.UIThread.Post(() => throw new InvalidOperationException("a step that fails"));
            Wait(() => Count(problems) == 3);
            Check(problems[2].StartsWith("A step in the editor's window did not finish: a step that fails", StringComparison.Ordinal) && window.IsVisible, "a failed step on the window's thread is said, and the editor keeps running");
            var button = new Button();
            button.Click += async (_, _) => { await Task.Yield(); throw new ArgumentOutOfRangeException("index", "an async handler that fails"); };
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Wait(() => Count(problems) == 4);
            Check(problems[3].Contains("an async handler that fails", StringComparison.Ordinal) && window.IsVisible, "so is a button's async handler that fails");
            var guarded = BackgroundWork.Guard("listing the kinds", () => throw new IndexOutOfRangeException("a guarded fault"));
            Wait(() => guarded.IsCompleted);
            Check(guarded.Status == TaskStatus.RanToCompletion && Count(problems) == 5 && problems[4].StartsWith("Listing the kinds did not finish", StringComparison.Ordinal), $"a guarded step says its failure and finishes ({guarded.Status}; said: {string.Join(" | ", problems.Skip(3).Select(p => p[..Math.Min(80, p.Length)]))})");
            Check(!BackgroundWork.HandleWindowException(new OutOfMemoryException()) && BackgroundWork.IsFatal(new InvalidProgramException()) && !BackgroundWork.IsFatal(new NullReferenceException()),
                "only an error nothing can carry on after (out of memory, a broken program) still closes the editor");
            BackgroundWork.OpenForTesting!.GetLogicalDescendants().OfType<Button>().Single(b => b.Name == "BackgroundProblemOk").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Pump();
            Check(BackgroundWork.OpenForTesting == null, "OK closes the window");

            // 3. A title's full stop does not end a sentence (the Spyro 2 Random Game's "Year of the Dragon's Sgt").
            Check(PlainSentences.First("Year of the Dragon's Sgt. Byrd's Base. It plays Sunny Villa's song.") == "Year of the Dragon's Sgt. Byrd's Base"
                && PlainSentences.First("Dr. Shemp: 2 things to fix", ':') == "Dr. Shemp" && PlainSentences.First("Ready to play.") == "Ready to play"
                && PlainSentences.First("Saved as Spyro - Edited.bin. Open the CUE.") == "Saved as Spyro - Edited.bin",
                "a level's name with a title's stop (Sgt. Byrd's Base, Dr. Shemp) or a file's name is kept whole; a sentence's own stop ends it");
            string exported = "Created Spyro - Edited.bin. New Game starts in Sgt. Byrd's Base. Open the CUE in your emulator.";
            int at = exported.IndexOf(". New Game starts in ", StringComparison.Ordinal) + 2;
            Check(exported[at..(PlainSentences.End(exported, at) + 1)] == "New Game starts in Sgt. Byrd's Base.", "the export line keeps the start level's whole name");

            // 4. Every tab offers the other two games' objects.
            var s1FromS2 = Spyro2IntoSpyro1Catalog.Entries(false);
            var s1FromYotd = YotdIntoSpyro1.Entries(false);
            Check(s1FromS2.Count == 21 && s1FromYotd.Count == 25 && s1FromS2.All(e => e.SubCategory == Spyro2IntoSpyro1Catalog.SubCategory) && s1FromYotd.All(e => e.SubCategory == YotdIntoSpyro1.SubCategory),
                $"Spyro the Dragon's tab: 21 of Spyro 2's kinds and 25 of Year of the Dragon's ({s1FromS2.Count}, {s1FromYotd.Count})");
            Check(new[] { "crab", "cat-witch", "sword-rhynoc", "moneybags", "sheila", "sgt-byrd", "bentley", "agent-9" }.All(id => s1FromYotd.Any(e => e.Id == YotdIntoSpyro1.KeyPrefix + id)),
                "with Year of the Dragon's crab, cat witch, sword rhynoc and its friends and Moneybags (decoration)");
            var s2FromYotd = YotdIntoSpyro1.Spyro2Kinds.ToList();
            // 84 since 2026-12-22: the locked chest and its key came along.
            Check(Spyro2Spyro1Catalog.Kinds.Count == 84 && new[] { 0x0AE, 0x0AD }.All(c => Spyro2Spyro1Catalog.Kinds.Any(k => k.Class == c)) && s2FromYotd.Count == 20 && s2FromYotd.Count(k => k.Category == Spyro2IntoSpyro1Category.Enemy) == 5,
                $"Spyro 2's tab: Spyro the Dragon's 84 kinds (its locked chest and key among them) and 20 of Year of the Dragon's (its gems are Spyro 2's own cut), five of them creatures ({Spyro2Spyro1Catalog.Kinds.Count}, {s2FromYotd.Count})");
            int yS1 = YearOfTheDragonForeign.Kinds.Count(k => k.Game == YotdForeignGame.SpyroTheDragon), yS2 = YearOfTheDragonForeign.Kinds.Count(k => k.Game == YotdForeignGame.Spyro2);
            Check(yS1 == 71 && new[] { "locked-chest", "chest-key" }.All(c => YearOfTheDragonForeign.Kinds.Any(k => k.Game == YotdForeignGame.SpyroTheDragon && k.Key.EndsWith(c, StringComparison.Ordinal))) && yS2 == 16,
                $"Year of the Dragon's tab: 71 of Spyro the Dragon's kinds (its locked chest and key among them) and 16 of Spyro 2's ({yS1}, {yS2})");

            // 5. Year of the Dragon's Add Object window lists them, game by game.
            window.SelectEditorGame(EditorGame.YearOfTheDragon); Pump();
            Find<Button>(window, "YotdNavigatorArea_29_0").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Wait(() => window.YotdAreaForTesting?.Key == "29.0");
            var shown = window.ShowYotdAddObjectAsync();
            Wait(() => window.OwnedWindows.Any(w => w.Name == "YotdAddObjectDialog"));
            var dialog = window.OwnedWindows.First(w => w.Name == "YotdAddObjectDialog");
            var source = dialog.GetLogicalDescendants().OfType<ComboBox>().Single(c => c.Name == "YotdAddObjectArea");
            var list = dialog.GetLogicalDescendants().OfType<ListBox>().Single(c => c.Name == "YotdAddObjectList");
            int Items() => list.ItemsSource is System.Collections.IEnumerable e ? e.Cast<object>().Count() : 0;
            source.SelectedIndex = 0;
            try { Wait(() => Items() == yS1); } catch (TimeoutException) { Console.WriteLine($"list shows {Items()} (want {yS1}); note: " + string.Join(" / ", dialog.GetLogicalDescendants().OfType<TextBlock>().Select(t => t.Text))); throw; }
            source.SelectedIndex = 1;
            Wait(() => Items() == yS2);
            Check(true, $"its window lists {yS1} of Spyro the Dragon's kinds, then {yS2} of Spyro 2's");
            // A list that can't be read says so (before, it stayed on "Reading what this level can take…" for ever).
            game.Fault = true;
            source.SelectedIndex = 0;
            Wait(() => Count(problems) == 6);
            Check(problems[5].StartsWith("Listing the other games' objects for Year of the Dragon did not finish: a made-up fault while reading the level", StringComparison.Ordinal) && dialog.IsVisible && window.IsVisible,
                "a list that fails to read is said in a window; Add Object and the editor stay open");
            dialog.GetLogicalDescendants().OfType<Button>().First(b => b.Content as string == "Cancel").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Wait(() => shown.IsCompleted);
            Check(window.YotdEditsForTesting.Find(29, 0)?.Foreign is not { Count: > 0 }, "nothing was added");
            Console.WriteLine($"OBJECTS_EVERYWHERE_UI_OK checks={checks}");
        }
        catch (TimeoutException)
        {
            Console.WriteLine($"timed out after {checks} checks; said: " + string.Join(" | ", problems));
            throw;
        }
        finally
        {
            MainWindow.YotdSourceForTesting = null;
            BackgroundWork.OwnerForTesting = null;
            BackgroundWork.OpenForTesting?.Close();
            window?.Close();
            Environment.CurrentDirectory = previous;
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE", workspace);
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_RELEASE", release);
            try { Directory.Delete(root, true); } catch (IOException) { }
        }
    }

    private static int Count(List<string> problems) { lock (problems) return problems.Count; }
    private static T Find<T>(Control root, string name) where T : Control => root.GetLogicalDescendants().OfType<T>().Distinct().Single(c => c.Name == name);
    private static void Pump() { Dispatcher.UIThread.RunJobs(); }
    private static void Wait(Func<bool> predicate, int seconds = 20) { var until = DateTime.UtcNow.AddSeconds(seconds); while (!predicate()) { Pump(); if (DateTime.UtcNow > until) throw new TimeoutException(); Thread.Sleep(5); } Pump(); }
}
