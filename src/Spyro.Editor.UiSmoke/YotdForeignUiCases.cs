using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Spyro.Editor.App.Views;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Scene;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Objects of Spyro the Dragon and Spyro 2 on the Year of the Dragon tab (<c>--yotd-foreign-ui</c>, the gate; no disc: a
/// made-up game whose choices stand in for the disc's): Add Object brings a Spyro the Dragon gem and a Spyro 2 pot (rows named
/// after their game, gem line counting them), drag, turn, a gem value, Add a Copy, Take Away, a kind the level can't take
/// refused in a window (nothing changes), a sub-area refusing them, Undo, the edits file's "foreign" list, and the edits read
/// back when the window opens again.</summary>
internal static class YotdForeignUiCases
{
    private sealed class MadeUpGame : IYotdSource
    {
        public IReadOnlyList<YotdAreaRow> Areas { get; } =
        [
            new(29, 0, "Desert Ruins", "Midnight Mountain", "level"),
            new(29, 1, "Sub-area 1", "Midnight Mountain", "level") { LevelName = "Desert Ruins" },
        ];
        static readonly IReadOnlyList<YotdObjectRow> Main = [new(0, 0x001, "Gem (5)", "gem", new Vector3f(200, 200, 520), 0, 5), new(1, 0x0C8, "Gem basket (2)", "container", new Vector3f(400, 200, 520), 0, 2)];

        public async Task<YotdAreaShown> LoadAsync(YotdAreaRow area, string pictureFolder, CancellationToken token)
        {
            Directory.CreateDirectory(pictureFolder);
            string picture = Path.Combine(pictureFolder, "ground.png");
            await TerrainTexturePngWriter.WriteRgbaAsync(picture, 64, 64, [.. Enumerable.Repeat(new Rgba32(200, 170, 90, 255), 64 * 64)]);
            var material = new AuthoredMaterial(-1, 0) { Image = picture };
            var surfaces = new List<AuthoredSurface>();
            for (int y = 0; y < 4; y++)
                for (int x = 0; x < 4; x++)
                {
                    float x0 = x * 256, y0 = y * 256;
                    surfaces.Add(new AuthoredSurface(Guid.NewGuid().ToString("N"), [new(x0, y0, 500), new(x0 + 256, y0, 500), new(x0 + 256, y0 + 256, 500), new(x0, y0 + 256, 500)], new ColorRgba(128, 128, 128), material));
                }
            var scene = SceneDocument.New("MADE UP") with { Surfaces = surfaces, ViewOnlyGame = YearOfTheDragonScene.GameName };
            return new YotdAreaShown(scene, area.Area == 0 ? Main : [], null, "made up", new Vector3f(300, 300, 520), 64);
        }

        public YearOfTheDragonDisc? Disc => null;
        public IReadOnlyList<string> Check(YotdEdits edits) => [];
        public Task<string> BuildAsync(YotdEdits edits, string output, CancellationToken token) => throw new InvalidOperationException();
        /// <summary>The level's memory takes four objects of other games.</summary>
        public string? Refusal(int level, IEnumerable<YotdAreaEdits> edits) => edits.Sum(e => e.Foreign.Count) > 4 ? "Desert Ruins has no memory left for the objects from other games." : null;
        public (int Now, int Release)? LevelGems(int level, IEnumerable<YotdAreaEdits> edits) =>
            (7 + edits.Sum(e => e.Foreign.Sum(YearOfTheDragonForeign.Gems)), 7);
        public IReadOnlyList<YotdForeignChoice> ForeignChoices(YotdAreaRow host) =>
        [
            .. YearOfTheDragonForeign.Kinds.Select(k => new YotdForeignChoice(k, k.Role == YotdForeignRole.Prop ? 0 : 0x001, k.Role == YotdForeignRole.Prop ? "" : "Gem",
                host.Area != 0 ? "Sub-area 1 is a sub-area: objects from other games come into a level's main area for now."
                : k.Role == YotdForeignRole.Enemy ? "Desert Ruins has no creatures that attack Spyro of its own, and the Gnorc needs one to copy." : null)),
        ];
    }

    internal static void Run()
    {
        int checks = 0;
        void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); checks++; }
        string root = Directory.CreateTempSubdirectory("yotd-foreign-ui-").FullName;
        string previous = Environment.CurrentDirectory;
        string? workspace = Environment.GetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE"), release = Environment.GetEnvironmentVariable("SPYRO_EDITOR_RELEASE");
        File.WriteAllText(Path.Combine(root, "spyro-level-catalog.json"), "{\"levels\":[]}");
        var notices = new List<string>();
        MainWindow? window = null;
        try
        {
            Environment.CurrentDirectory = root;
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE", root);
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_RELEASE", "1");
            var game = new MadeUpGame();
            MainWindow.YotdSourceForTesting = () => game;
            MainWindow.YotdNoticeAnswerForTesting = (h, t, b) => { notices.Add(h + "|" + t); return 0; };
            window = Open();
            string editsFile = YotdEdits.WorkspacePath(root);
            var view = Find<EditorViewport>(window, "YotdViewport");
            var addButton = Find<Button>(window, "YotdAddObjectButton");
            var gemLine = Find<TextBlock>(window, "YotdGemLine");
            Check(gemLine.Text == "Placed gems in Desert Ruins: 7 of 7.", "the gem line before: " + gemLine.Text);

            // Add Object: Spyro the Dragon's gold gem.
            MainWindow.YotdForeignChoiceForTesting = () => "spyro1:gold-gem";
            addButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
            var gem = window.YotdRowsForTesting.SingleOrDefault(r => r.ForeignId != null);
            Check(gem is { Name: "Gold gem (10) (from Spyro the Dragon)", Kind: "gem", Gems: 10, ForeignKind: "spyro1:gold-gem" } && view.Mobys.Any(m => m.Label == gem.Name),
                "Add Object brings Spyro the Dragon's gold gem (a row and a marker named after its game)");
            Check(window.YotdEditsForTesting.Find(29, 0)!.Foreign.Single() is { Kind: "spyro1:gold-gem", Id: 1 } && YotdEdits.Read(editsFile).Find(29, 0)!.Foreign.Count == 1,
                "it is kept in the edits file's \"foreign\" list at once");
            Check(gemLine.Text!.StartsWith("Placed gems in Desert Ruins: 17, 10 over the game's 7."), "the gem line counts it: " + gemLine.Text);
            Check(Find<TextBlock>(window, "YotdStatus").Text == "Added the Gold gem (10) from Spyro the Dragon: drag it where you want it.", "the status line says what came in");

            // A Spyro 2 pot, then its value; drag and turn.
            MainWindow.YotdForeignChoiceForTesting = () => "spyro2:pot";
            addButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
            var pot = window.YotdRowsForTesting.Single(r => r.ForeignKind == "spyro2:pot");
            Check(pot is { Name: "Pot (Glimmer) (from Spyro 2)", Kind: "container", Gems: 5 }, "a Spyro 2 pot comes in holding 5 gems");
            Invoke(window, "SetYotdGemValue", pot, 2); Pump();
            Check(window.YotdEditsForTesting.Find(29, 0)!.Foreign.Single(o => o.Kind == "spyro2:pot").GemValue == 2, "its gems can be chosen");
            var marker = view.Mobys.Single(m => m.Index == window.YotdRowsForTesting.Single(r => r.ForeignKind == "spyro2:pot").Index);
            var from = marker.Position;
            window.MoveYotdObject(marker, 40, 0, 0); Pump();
            window.TurnYotdObject(marker, 64); Pump();
            var potEdit = window.YotdEditsForTesting.Find(29, 0)!.Foreign.Single(o => o.Kind == "spyro2:pot");
            Check(potEdit.Position == new Vector3f(from.X + 40, from.Y, from.Z) && potEdit.Heading == 64, "dragging and turning move and turn it");

            // Add a Copy; Take Away.
            window.CopyYotdObject(window.YotdRowsForTesting.Single(r => r.ForeignKind == "spyro1:gold-gem")); Pump();
            Check(window.YotdEditsForTesting.Find(29, 0)!.Foreign.Count(o => o.Kind == "spyro1:gold-gem") == 2, "Add a Copy adds another of the same kind");
            window.RemoveYotdObject(window.YotdRowsForTesting.Last(r => r.ForeignKind == "spyro1:gold-gem")); Pump();
            Check(window.YotdEditsForTesting.Find(29, 0)!.Foreign.Count == 2 && Find<TextBlock>(window, "YotdStatus").Text!.StartsWith("Removed Gold gem (10) (from Spyro the Dragon).") , "Take Away drops it from the edits");

            // A kind the level can't take: refused in a window, nothing changes.
            int before = window.YotdRowsForTesting.Count;
            MainWindow.YotdForeignChoiceForTesting = () => "spyro1:gnorc";
            addButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
            Check(notices.Count == 1 && notices[0].StartsWith("That can't go in|Desert Ruins has no creatures that attack Spyro") && window.YotdRowsForTesting.Count == before,
                "a kind the level has no donor for is refused in a window; nothing changes");
            notices.Clear();
            // Past the level's memory: taken back at once.
            MainWindow.YotdForeignChoiceForTesting = () => "spyro2:torch";
            for (int i = 0; i < 3; i++) { addButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump(); }
            Check(notices.Count == 1 && notices[0].Contains("no memory left") && window.YotdEditsForTesting.Find(29, 0)!.Foreign.Count == 4,
                "an object past the level's memory is taken back at once and the window says why");
            notices.Clear();

            // Undo.
            Find<Button>(window, "YotdUndoButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
            Check(window.YotdEditsForTesting.Find(29, 0)!.Foreign.Count == 3, "Undo takes back the last one");

            // A sub-area: refused there.
            Find<Button>(window, "YotdNavigatorArea_29_1").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Wait(() => window.YotdAreaForTesting?.Key == "29.1");
            MainWindow.YotdForeignChoiceForTesting = () => "spyro1:red-gem";
            addButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
            Check(notices.Count == 1 && notices[0].Contains("main area") && window.YotdEditsForTesting.Find(29, 1) == null, "a sub-area refuses them in words");
            notices.Clear();

            // Closing keeps everything; opening again reads it back.
            Check(window.SaveYotdEdits(), "saved");
            window.Close(); Pump();
            MainWindow.YotdForeignChoiceForTesting = null;
            window = Open();
            view = Find<EditorViewport>(window, "YotdViewport");
            Check(window.YotdEditsForTesting.Find(29, 0)!.Foreign.Select(o => o.Kind).SequenceEqual(["spyro1:gold-gem", "spyro2:pot", "spyro2:torch"]) &&
                view.Mobys.Any(m => m.Label == "Pot (Glimmer) (from Spyro 2)") && view.Mobys.Any(m => m.Label == "Torch (Glimmer) (from Spyro 2)"),
                "the objects of other games are read back and shown when the editor opens again");
            window.Close(); Pump();
            Console.WriteLine($"YOTD_FOREIGN_UI_OK checks={checks}");
        }
        finally
        {
            MainWindow.YotdSourceForTesting = null;
            MainWindow.YotdNoticeAnswerForTesting = null;
            MainWindow.YotdForeignChoiceForTesting = null;
            Environment.CurrentDirectory = previous;
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE", workspace);
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_RELEASE", release);
            try { Directory.Delete(root, true); } catch (IOException) { }
        }
    }

    private static MainWindow Open()
    {
        var window = new MainWindow();
        window.Show(); Pump();
        window.SelectEditorGame(EditorGame.YearOfTheDragon); Pump();
        Find<Button>(window, "YotdNavigatorArea_29_0").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Wait(() => window.YotdAreaForTesting?.Key == "29.0");
        return window;
    }

    private static object? Invoke(object target, string name, params object[] args) => target.GetType().GetMethod(name, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(target, args);
    private static T Find<T>(Control root, string name) where T : Control => root.GetLogicalDescendants().OfType<T>().Distinct().Single(c => c.Name == name);
    private static void Pump() { Dispatcher.UIThread.RunJobs(); }
    private static void Wait(Func<bool> predicate, int seconds = 20) { var until = DateTime.UtcNow.AddSeconds(seconds); while (!predicate()) { Pump(); if (DateTime.UtcNow > until) throw new TimeoutException(); Thread.Sleep(5); } Pump(); }
}
