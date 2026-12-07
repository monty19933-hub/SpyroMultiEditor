using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Spyro.Editor.App.Views;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Scene;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Spyro the Dragon's dragons and Spyro 2's orbs as Year of the Dragon collectibles on its tab
/// (<c>--yotd-objectives-ui</c>, the gate; no disc: a made-up game whose choices stand in for the disc's): Add Object brings a
/// dragon and an orb (rows named after their game, the collectible kind, no gems on the gem line), the status line says what the
/// game holds, a sub-area refuses them in words, Undo, the edits file's "foreign" list, and the edits read back when the window
/// opens again.</summary>
internal static class YotdObjectivesUiCases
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
            await TerrainTexturePngWriter.WriteRgbaAsync(picture, 64, 64, [.. Enumerable.Repeat(new Rgba32(120, 200, 90, 255), 64 * 64)]);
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
        public string? Refusal(int level, IEnumerable<YotdAreaEdits> edits) => null;
        public (int Now, int Release)? LevelGems(int level, IEnumerable<YotdAreaEdits> edits) =>
            (7 + edits.Sum(e => e.Foreign.Sum(YearOfTheDragonForeign.Gems)), 7);
        public IReadOnlyList<YotdForeignChoice> ObjectiveChoices(YotdAreaRow host) =>
            [.. YearOfTheDragonObjectives.Kinds.Select(k => new YotdForeignChoice(k, 0, "", host.Area != 0 ? "Sub-area 1 is a sub-area: dragons and orbs come into a level's main area for now." : null))];
    }

    internal static void Run()
    {
        int checks = 0;
        void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); checks++; }
        string root = Directory.CreateTempSubdirectory("yotd-objectives-ui-").FullName;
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
            var status = Find<TextBlock>(window, "YotdStatus");

            // A dragon.
            MainWindow.YotdForeignChoiceForTesting = () => "spyro1:dragon";
            addButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
            var dragon = window.YotdRowsForTesting.SingleOrDefault(r => r.ForeignId != null);
            Check(dragon is { Name: "Dragon (Spyro the Dragon, to free) (from Spyro the Dragon)", Kind: "collectible", Gems: 0, ForeignKind: "spyro1:dragon" } && view.Mobys.Any(m => m.Label == dragon.Name),
                "Add Object brings Spyro the Dragon's dragon (a row and a marker, a collectible)");
            Check(window.YotdEditsForTesting.Find(29, 0)!.Foreign.Single() is { Kind: "spyro1:dragon" } && YotdEdits.Read(editsFile).Find(29, 0)!.Foreign.Count == 1,
                "it is kept in the edits file's \"foreign\" list at once");
            Check(status.Text!.StartsWith("Added the Dragon (Spyro the Dragon, to free) from Spyro the Dragon") && status.Text.Contains("The game holds 1 dragon: the Atlas counts them"),
                "the status line says what the game holds: " + status.Text);
            Check(gemLine.Text == "Placed gems in Desert Ruins: 7 of 7.", "a dragon gives no gems: " + gemLine.Text);

            // An orb.
            MainWindow.YotdForeignChoiceForTesting = () => "spyro2:orb";
            addButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
            var orb = window.YotdRowsForTesting.SingleOrDefault(r => r.ForeignKind == "spyro2:orb");
            Check(orb is { Name: "Orb (Spyro 2) (from Spyro 2)", Kind: "collectible", Gems: 0 } && view.Mobys.Any(m => m.Label == orb.Name), "Add Object brings Spyro 2's orb");
            Check(status.Text!.Contains("The game holds 1 dragon and 1 orb"), "the status line counts both kinds: " + status.Text);
            Check(YearOfTheDragonObjectives.In(window.YotdEditsForTesting) == (1, 1), "the game's edits hold 1 dragon and 1 orb");

            // Drag and turn an orb as any object.
            var marker = view.Mobys.Single(m => m.Label == "Orb (Spyro 2) (from Spyro 2)");
            var from = marker.Position;
            window.MoveYotdObject(marker, 30, 10, 0); Pump();
            // (Its height: as its class stands over the floor, 500 here: ObjectGrounding.Follow.)
            Check(window.YotdEditsForTesting.Find(29, 0)!.Foreign.Single(o => o.Kind == "spyro2:orb").Position is var dragged && dragged.X == from.X + 30 && dragged.Y == from.Y + 10 && dragged.Z >= 500, "dragging moves it");

            // Undo.
            Find<Button>(window, "YotdUndoButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
            Find<Button>(window, "YotdUndoButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
            Check(window.YotdEditsForTesting.Find(29, 0)!.Foreign.Select(o => o.Kind).SequenceEqual(["spyro1:dragon"]), "Undo takes back the orb");
            MainWindow.YotdForeignChoiceForTesting = () => "spyro2:orb";
            addButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();

            // A sub-area: refused in a window.
            Find<Button>(window, "YotdNavigatorArea_29_1").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Wait(() => window.YotdAreaForTesting?.Key == "29.1");
            MainWindow.YotdForeignChoiceForTesting = () => "spyro1:dragon";
            addButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
            Check(notices.Count == 1 && notices[0].StartsWith("That can't go in|") && notices[0].Contains("main area") && window.YotdEditsForTesting.Find(29, 1) == null,
                "a sub-area refuses a dragon in words; nothing changes");
            notices.Clear();

            // Closing keeps everything; opening again reads it back.
            Check(window.SaveYotdEdits(), "saved");
            window.Close(); Pump();
            MainWindow.YotdForeignChoiceForTesting = null;
            window = Open();
            view = Find<EditorViewport>(window, "YotdViewport");
            Check(window.YotdEditsForTesting.Find(29, 0)!.Foreign.Select(o => o.Kind).SequenceEqual(["spyro1:dragon", "spyro2:orb"]) &&
                view.Mobys.Any(m => m.Label == "Dragon (Spyro the Dragon, to free) (from Spyro the Dragon)") && view.Mobys.Any(m => m.Label == "Orb (Spyro 2) (from Spyro 2)"),
                "the dragon and the orb are read back and shown when the editor opens again");
            Check(window.YotdObjectiveTotalsWords().StartsWith("The game holds 1 dragon and 1 orb"), "the game's totals in words");
            window.Close(); Pump();
            Console.WriteLine($"YOTD_OBJECTIVES_UI_OK checks={checks}");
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

    private static T Find<T>(Control root, string name) where T : Control => root.GetLogicalDescendants().OfType<T>().Distinct().Single(c => c.Name == name);
    private static void Pump() { Dispatcher.UIThread.RunJobs(); }
    private static void Wait(Func<bool> predicate, int seconds = 20) { var until = DateTime.UtcNow.AddSeconds(seconds); while (!predicate()) { Pump(); if (DateTime.UtcNow > until) throw new TimeoutException(); Thread.Sleep(5); } Pump(); }
}
