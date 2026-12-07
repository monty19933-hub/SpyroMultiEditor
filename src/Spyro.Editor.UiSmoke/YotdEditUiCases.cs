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

/// <summary>Editing on the Year of the Dragon tab. <see cref="Run"/> (the gate; no disc: a made-up game whose checks and
/// building stand in for the disc's): drag (saved to _local/yotd/yotd-edits.json a moment after), turn, Delete and Put
/// Back, ⌘C ⌘V and Add a Copy, a gem's value and the level's gem line, Spyro's start (main area only), Add Object (a kind
/// from another area, and one refused in a window), Undo (button and ⌘Z), edits kept per area and read back when the window
/// opens again, Create BIN stopped by an unbalanced gem sum (the window lists why) and made when balanced. <see cref="RunLab"/>
/// (needs the disc, never in the gate): the same on the user's Sunny Villa with the real writer, Create BIN to a scratch
/// folder and the built level read back.</summary>
internal static class YotdEditUiCases
{
    /// <summary>A made-up game: two areas of Sunny Villa; Check refuses an unbalanced gem sum (as the disc's would); Build
    /// writes a small file; Add Object offers this area's kinds and a sub-area's (one refused).</summary>
    private sealed class MadeUpGame : IYotdSource
    {
        public IReadOnlyList<YotdAreaRow> Areas { get; } =
        [
            new(1, 0, "Sunny Villa", "Sunrise Spring", "level"),
            new(1, 1, "Sub-area 1", "Sunrise Spring", "level") { LevelName = "Sunny Villa" },
        ];
        public List<YotdEdits> Built { get; } = [];

        static readonly IReadOnlyList<YotdObjectRow> Main =
        [
            new(0, 0x001, "Gem (5)", "gem", new Vector3f(200, 200, 520), 0, 5),
            new(1, 0x0C8, "Gem basket (2)", "container", new Vector3f(400, 200, 520), 0, 2),
            new(2, 0x0FD, "Rhynoc", "enemy", new Vector3f(800, 700, 520), 128),
        ];
        static readonly IReadOnlyList<YotdObjectRow> Sub = [new(0, 0x0F1, "Frog", "fodder", new Vector3f(100, 100, 520), 0), new(1, 0x0C9, "Gem vase (10)", "container", new Vector3f(150, 100, 520), 0, 10)];

        public async Task<YotdAreaShown> LoadAsync(YotdAreaRow area, string pictureFolder, CancellationToken token)
        {
            Directory.CreateDirectory(pictureFolder);
            string picture = Path.Combine(pictureFolder, "ground.png");
            await TerrainTexturePngWriter.WriteRgbaAsync(picture, 64, 64, [.. Enumerable.Repeat(new Rgba32(120, 160, 90, 255), 64 * 64)]);
            var material = new AuthoredMaterial(-1, 0) { Image = picture };
            var surfaces = new List<AuthoredSurface>();
            for (int y = 0; y < 4; y++)
                for (int x = 0; x < 4; x++)
                {
                    float x0 = x * 256, y0 = y * 256;
                    surfaces.Add(new AuthoredSurface(Guid.NewGuid().ToString("N"), [new(x0, y0, 500), new(x0 + 256, y0, 500), new(x0 + 256, y0 + 256, 500), new(x0, y0 + 256, 500)], new ColorRgba(128, 128, 128), material));
                }
            var scene = SceneDocument.New("MADE UP") with { Surfaces = surfaces, ViewOnlyGame = YearOfTheDragonScene.GameName };
            return new YotdAreaShown(scene, area.Area == 0 ? Main : Sub, null, "made up", new Vector3f(300, 300, 520), 64);
        }

        public YearOfTheDragonDisc? Disc => null;

        static int Gems(YotdEdits edits)
        {
            int sum = 0;
            foreach (var (area, objects) in new[] { (0, Main), (1, Sub) })
            {
                var e = edits.Find(1, area);
                foreach (var o in objects) { var c = e?.Find(o.Index); sum += c?.Removed == true ? 0 : c?.GemValue ?? o.Gems; }
                foreach (var a in e?.Added ?? []) sum += a.GemValue ?? ((a.FromArea ?? area) == 0 ? Main : Sub)[a.Source].Gems;
            }
            return sum;
        }

        public IReadOnlyList<string> Check(YotdEdits edits) => Gems(edits) == 17 ? [] : [$"Sunny Villa's placed gems would add up to {Gems(edits)}, not 17."];
        public Task<string> BuildAsync(YotdEdits edits, string output, CancellationToken token)
        {
            Built.Add(edits);
            File.WriteAllText(output, "made up");
            string cue = Path.ChangeExtension(output, ".cue");
            File.WriteAllText(cue, "FILE");
            return Task.FromResult(cue);
        }
        public string? Refusal(int level, IEnumerable<YotdAreaEdits> edits) => edits.Sum(e => e.Added.Count) > 6 ? "Sunny Villa has no memory left for these additions." : null;
        public (int Now, int Release)? LevelGems(int level, IEnumerable<YotdAreaEdits> edits) { var all = new YotdEdits { Areas = [.. edits] }; return (Gems(all), 17); }
        public IReadOnlyList<YotdAddChoice> AddChoices(YotdAreaRow host, int fromLevel, int fromArea) => fromArea == host.Area
            ? [.. (host.Area == 0 ? Main : Sub).Select(o => new YotdAddChoice(o.Class, o.Name, o.Kind, o.Index, 1, null))]
            : fromArea == 1 ? [new(0x0F1, "Frog", "fodder", 0, 1, null), new(0x0C9, "Gem vase", "container", 1, 1, "Sunny Villa doesn't hold the Gem vase's model in memory, so the game couldn't draw it there.")] : [];
        public YotdObjectRow? SourceObject(int level, int area, int index) => (area == 0 ? Main : Sub).ElementAtOrDefault(index);
    }

    internal static void Run()
    {
        int checks = 0;
        void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); checks++; if (Environment.GetEnvironmentVariable("YOTD_TAB_UI_TRACE") == "1") Console.WriteLine($"  {checks}: {message}"); }
        string root = Directory.CreateTempSubdirectory("yotd-edit-ui-").FullName;
        string previous = Environment.CurrentDirectory;
        string? workspace = Environment.GetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE"), release = Environment.GetEnvironmentVariable("SPYRO_EDITOR_RELEASE");
        File.WriteAllText(Path.Combine(root, "spyro-level-catalog.json"), "{\"levels\":[]}");
        string output = Path.Combine(root, "built");
        var notices = new List<string>();
        MainWindow? window = null;
        try
        {
            Environment.CurrentDirectory = root;
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE", root);
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_RELEASE", "1");
            var game = new MadeUpGame();
            MainWindow.YotdSourceForTesting = () => game;
            MainWindow.YotdOutputFolderForTesting = output;
            MainWindow.YotdNoticeAnswerForTesting = (h, t, b) => { notices.Add(h + "|" + t); return 0; };
            window = Open();
            string editsFile = YotdEdits.WorkspacePath(root);
            var view = Find<EditorViewport>(window, "YotdViewport");
            var status = Find<TextBlock>(window, "YotdStatus");
            Check(Find<Button>(window, "YotdSaveButton").IsEnabled && Find<Button>(window, "YotdCreateBinButton").IsEnabled && Find<Button>(window, "YotdAddObjectButton").IsEnabled && !Find<Button>(window, "YotdUndoButton").IsEnabled,
                "With a game open: Save, Add Object… and Create BIN are ready; Undo waits for a change.");
            Check(view.Mobys.Select(m => m.Label).SequenceEqual(["Gem (5)", "Gem basket (2)", "Rhynoc", "Spyro's start"]), "The area's objects and Spyro's start are in the view.");
            var gemLine = Find<TextBlock>(window, "YotdGemLine");
            Check(gemLine.Text == "Placed gems in Sunny Villa: 17 of 17.", "The gem line counts the whole level's placed gems (every area): " + gemLine.Text);

            // Drag: kept a moment after; Undo takes it back.
            var gem = view.Mobys[0];
            view.FocusMobys([gem]); Pump();
            window.MoveYotdObject(gem, 30, 40, 0); window.MoveYotdObject(gem, 10, 0, 0); Pump();
            Check(gem.Position == new Vector3f(240, 240, 520) && window.YotdRowsForTesting[0].Position == gem.Position, "Dragging moves the marker over the ground (its height above it kept).");
            // A drag is kept a moment after it stops (a timer), or at once with ⌘S.
            var saveKey = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.S, KeyModifiers = KeyModifiers.Meta };
            window.RaiseEvent(saveKey); Pump();
            var saved = YotdEdits.Read(editsFile);
            Check(saveKey.Handled && saved.Find(1, 0)?.Find(0)?.Position == new Vector3f(240, 240, 520) && status.Text == "Your Year of the Dragon changes are saved.",
                "⌘S saves the drag in the project's _local/yotd/yotd-edits.json.");
            Check(Find<Button>(window, "YotdUndoButton").IsEnabled, "Undo is ready after a change.");
            Find<Button>(window, "YotdUndoButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
            Check(view.Mobys[0].Position == new Vector3f(200, 200, 520) && YotdEdits.Read(editsFile).Find(1, 0) == null, "Undo takes the whole drag back (one step) and saves.");

            // Turn, gem value, gem line.
            window.TurnYotdObject(view.Mobys[2], 64); Pump();
            Check(window.YotdEditsForTesting.Find(1, 0)?.Find(2)?.Heading == 64, "Turning keeps the new heading.");
            var basketRow = window.YotdRowsForTesting[1];
            Invoke(window, "SetYotdGemValue", basketRow, 5); Pump();
            Check(window.YotdEditsForTesting.Find(1, 0)?.Find(1)?.GemValue == 5 && Find<TextBlock>(window, "YotdGemLine").Text!.Contains("20, 3 over the game's 17"), "A basket's new value moves the gem line, which says what Create BIN needs.");

            // Create BIN refused while the gems don't add up; the window lists why.
            Find<Button>(window, "YotdCreateBinButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Wait(() => !window.YotdBuildingForTesting && notices.Count == 1);
            Check(notices[0].StartsWith("Create BIN needs a few changes first|Sunny Villa's placed gems would add up to 20, not 17.") && game.Built.Count == 0 && status.Text!.Contains("add up to 20"),
                "Create BIN stops on an unbalanced level and the window says why: " + notices[0]);
            notices.Clear();

            // Delete and Put Back; copies (⌘C ⌘V, Add a Copy).
            view.FocusMobys([view.Mobys[2]]); Pump();
            view.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Delete }); Pump();
            Check(view.Mobys[2].IsRemoved && window.YotdEditsForTesting.Find(1, 0)!.Find(2)!.Removed && status.Text!.StartsWith("Removed Rhynoc"), "Delete removes the selected object (its marker shows it removed).");
            window.PutBackYotdObject(window.YotdRowsForTesting[2]); Pump();
            Check(!view.Mobys[2].IsRemoved && window.YotdEditsForTesting.Find(1, 0)?.Find(2) == null, "Put Back brings it back as the game has it (its turn too).");
            view.FocusMobys([view.Mobys[0]]); Pump();
            view.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.C, KeyModifiers = KeyModifiers.Meta }); Pump();
            view.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.V, KeyModifiers = KeyModifiers.Meta }); Pump();
            var copy = window.YotdRowsForTesting.FirstOrDefault(r => r.AddedId != null);
            Check(copy is { Class: 0x001, Gems: 5, Source: 0 } && copy.Name == "Gem (5) (copy)" && view.Mobys.Any(m => m.IsAdded) && window.YotdEditsForTesting.Find(1, 0)!.Added.Single().Position == new Vector3f(264, 264, 520),
                "⌘C ⌘V puts a copy beside the object (an added marker), kept as an added object.");
            Check(Find<TextBlock>(window, "YotdGemLine").Text!.Contains("25, 8 over"), "The copied gem counts in the gem line.");
            // Balance: the copy is worth 2, the basket back to 2 → 17 + 2.
            Invoke(window, "SetYotdGemValue", window.YotdRowsForTesting.First(r => r.AddedId != null), 2); Pump();
            Invoke(window, "SetYotdGemValue", window.YotdRowsForTesting[1], 2); Pump();
            window.RemoveYotdObject(window.YotdRowsForTesting[0]); Pump();
            Check(Find<TextBlock>(window, "YotdGemLine").Text!.StartsWith("Placed gems in Sunny Villa: 14, 3 short of the game's 17."), "Removing a gem takes it off the count: " + Find<TextBlock>(window, "YotdGemLine").Text);
            window.PutBackYotdObject(window.YotdRowsForTesting[0]); Pump();
            window.RemoveYotdObject(window.YotdRowsForTesting.First(r => r.AddedId != null)); Pump();
            Check(Find<TextBlock>(window, "YotdGemLine").Text == "Placed gems in Sunny Villa: 17 of 17." && (window.YotdEditsForTesting.Find(1, 0)?.Added.Count ?? 0) == 0, "Taking away an added copy drops it from the edits.");

            // Spyro's start: moved in the main area.
            var start = view.Mobys.Single(m => m.Label == "Spyro's start");
            window.MoveYotdObject(start, 100, 0, 0); Pump();
            Check(window.YotdEditsForTesting.Find(1, 0)!.Start?.Position == new Vector3f(400, 300, 520), "Spyro's start moves in the main area (the object file's header).");

            // Add Object: a frog from the sub-area comes in; the vase can't (a window says why, nothing changes).
            MainWindow.YotdAddObjectChoiceForTesting = () => (1, 1, 0x0F1);
            Find<Button>(window, "YotdAddObjectButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
            var frog = window.YotdRowsForTesting.FirstOrDefault(r => r.Class == 0x0F1);
            Check(frog is { FromArea: 1, Source: 0, Kind: "fodder" } && frog.Name == "Frog (from sub-area 1)" && window.YotdEditsForTesting.Find(1, 0)!.Added.Single() is { FromArea: 1, Source: 0 },
                "Add Object brings a kind from the level's sub-area (named after where it comes from).");
            MainWindow.YotdAddObjectChoiceForTesting = () => (1, 1, 0x0C9);
            int before = window.YotdRowsForTesting.Count;
            Find<Button>(window, "YotdAddObjectButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
            Check(notices.Count == 1 && notices[0].StartsWith("That can't go in|Sunny Villa doesn't hold the Gem vase's model") && window.YotdRowsForTesting.Count == before,
                "A kind this area can't draw is refused in a window; nothing changes.");
            notices.Clear();
            // Too much for the level's memory: taken back at once, the window says why.
            for (int i = 0; i < 6; i++) window.CopyYotdObject(window.YotdRowsForTesting.First(r => r.Class == 0x0F1)); Pump();
            Check(notices.Count == 1 && notices[0].Contains("no memory left") && window.YotdEditsForTesting.Find(1, 0)!.Added.Count == 6, "A copy past the level's memory is taken back at once and the window says why.");
            notices.Clear();
            while (window.YotdEditsForTesting.Find(1, 0)!.Added.Count > 1) window.RemoveYotdObject(window.YotdRowsForTesting.Last(r => r.AddedId != null));
            Pump();

            // ⌘Z in the view takes back the last change.
            view.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Z, KeyModifiers = KeyModifiers.Meta }); Pump();
            Check(window.YotdEditsForTesting.Find(1, 0)!.Added.Count == 2, "⌘Z takes back the last change (a removal comes back).");
            window.RemoveYotdObject(window.YotdRowsForTesting.Last(r => r.AddedId != null)); Pump();

            // The eggs an "everything new" ground lays to pick up: listed and shown with the area's objects, but not moved,
            // copied or removed (they come and go with the new ground).
            var villa = window.YotdEditsForTesting.For(new YearOfTheDragonArea(YearOfTheDragonLevels.All[1], 0));
            villa.NewGround = new YotdNewGround { TaskEggs = [[0, 250 * 16, 260 * 16, 520 * 16, 32]] };
            Invoke(window, "RebuildYotdRows"); Pump();
            var laid = window.YotdRowsForTesting.FirstOrDefault(r => r.TaskEgg);
            var laidMarker = view.Mobys.FirstOrDefault(m => laid != null && m.Label == laid.Name);
            Check(laid is { Class: 0x084, Kind: "egg", Heading: 32 } && laid.Name == "Egg to pick up: " + YearOfTheDragonEverythingNew.EggName(YearOfTheDragonLevels.All[1], 0) && laid.Position == new Vector3f(250, 260, 520) && laidMarker != null,
                "An egg the new ground lays to pick up is in the object list and the view, named as the Atlas names it: " + laid?.Name);
            int addedBefore = villa.Added.Count;
            window.MoveYotdObject(laidMarker!, 40, 0, 0); window.RemoveYotdObject(laid!); window.CopyYotdObject(laid!); Pump();
            Check(laidMarker!.Position == new Vector3f(250, 260, 520) && !laidMarker.IsRemoved && villa.Added.Count == addedBefore && villa.Objects.All(c => c.Index != laid!.Index)
                && status.Text == MainWindow.YotdTaskEggWords, "It is not moved, removed or copied (it goes with the new ground), and the status line says why.");
            villa.NewGround = null;
            Invoke(window, "RebuildYotdRows"); Pump();
            Check(!window.YotdRowsForTesting.Any(r => r.TaskEgg) && view.Mobys.All(m => !m.Label.StartsWith("Egg to pick up", StringComparison.Ordinal)), "Without the new ground the egg is gone from the list.");

            // A sub-area: its own edits; no start to move.
            Find<Button>(window, "YotdNavigatorArea_1_1").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Wait(() => window.YotdAreaForTesting?.Key == "01.1");
            Check(view.Mobys.All(m => m.Label != "Spyro's start") && Find<TextBlock>(window, "YotdGemLine").Text == "Placed gems in Sunny Villa: 17 of 17.", "A sub-area has no start marker; the gem line still counts the whole level.");
            window.MoveYotdObject(view.Mobys[0], 0, 50, 0); Pump();
            Check(window.YotdEditsForTesting.Find(1, 1)?.Find(0)?.Position == new Vector3f(100, 150, 520), "A sub-area keeps its own edits.");
            Check(window.SaveYotdEdits() && YotdEdits.Read(editsFile).Areas.Select(a => a.Area).SequenceEqual([0, 1]), "Save writes every area's edits.");

            // Create BIN with the level balanced.
            Find<Button>(window, "YotdCreateBinButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Wait(() => !window.YotdBuildingForTesting && game.Built.Count == 1);
            Pump();
            Check(window.YotdLastCueForTesting == Path.Combine(output, "Spyro - Year of the Dragon - Edited.cue") && File.Exists(window.YotdLastCueForTesting) && status.Text!.Contains("with your changes to 2 areas") &&
                Find<Button>(window, "YotdShowGameButton").IsVisible, "Create BIN makes the game in the output folder and offers to show it: " + status.Text);
            Check(game.Built[0].Find(1, 0)!.Start != null && game.Built[0].Find(1, 1)!.Find(0) != null, "Create BIN builds from every area's edits.");

            // Closing keeps everything; opening again reads it back.
            window.Close(); Pump();
            window = Open();
            view = Find<EditorViewport>(window, "YotdViewport");
            Check(window.YotdEditsForTesting.Find(1, 0)!.Added.Single().FromArea == 1 && view.Mobys.Any(m => m.Label == "Frog (from sub-area 1)") && view.Mobys.Single(m => m.Label == "Spyro's start").Position == new Vector3f(400, 300, 520),
                "The edits are read back when the editor opens again (copies and the start shown).");
            window.Close(); Pump();
            Console.WriteLine($"YOTD_EDIT_UI_OK checks={checks}");
        }
        finally
        {
            MainWindow.YotdSourceForTesting = null;
            MainWindow.YotdOutputFolderForTesting = null;
            MainWindow.YotdNoticeAnswerForTesting = null;
            MainWindow.YotdAddObjectChoiceForTesting = null;
            Environment.CurrentDirectory = previous;
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE", workspace);
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_RELEASE", release);
            try { Directory.Delete(root, true); } catch (IOException) { }
        }
    }

    /// <summary>A window on the Year of the Dragon tab with the made-up game's Sunny Villa open.</summary>
    private static MainWindow Open()
    {
        var window = new MainWindow();
        window.Show(); Pump();
        window.SelectEditorGame(EditorGame.YearOfTheDragon); Pump();
        Find<Button>(window, "YotdNavigatorArea_1_0").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Wait(() => window.YotdAreaForTesting?.Key == "01.0");
        return window;
    }

    /// <summary>Lab (needs the disc): --yotd-edit-lab &lt;disc&gt; &lt;out folder&gt;: the user's Sunny Villa opened, a gem moved, a
    /// gem copied and the level balanced, a kind from a sub-area refused, Create BIN into the out folder, the built level read
    /// back (moved and copied gems where they were put), the image deleted after.</summary>
    internal static void RunLab(string disc, string outDir)
    {
        outDir = Path.GetFullPath(outDir);
        Directory.CreateDirectory(outDir);
        var window = Spyro2TabLabCases.OpenWindow(outDir, null);
        var notices = new List<string>();
        try
        {
            window.SelectEditorGame(EditorGame.YearOfTheDragon); Pump();
            YearOfTheDragonDiscLocator.Configure(new Spyro.Editor.Core.Workspace.EditorWorkspace(Environment.GetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE")!), disc);
            MainWindow.YotdDiscPickerForTesting = () => Task.CompletedTask;
            MainWindow.YotdNoticeAnswerForTesting = (h, t, b) => { notices.Add(h + ": " + t); Console.WriteLine("NOTICE " + h + ": " + t); return 0; };
            MainWindow.YotdOutputFolderForTesting = outDir;
            ((MenuFlyout)Find<Button>(window, "YotdMenu").Flyout!).Items.OfType<MenuItem>().Single(i => (i.Header as string) == "Open Game…").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Pump();
            Find<Button>(window, "YotdNavigatorArea_1_0").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Spyro2TabLabCases.Wait(() => window.YotdAreaForTesting?.Key == "01.0", 120);
            var view = Find<EditorViewport>(window, "YotdViewport");
            var rows = window.YotdRowsForTesting;
            var gem = view.Mobys.First(m => m.Index == 1);
            window.MoveYotdObject(gem, 0, -3296, -100); Pump();
            Console.WriteLine($"moved gem 1 to {gem.Position.X},{gem.Position.Y},{gem.Position.Z}");
            window.CopyYotdObject(rows.First(r => r.Index == 0), new Vector3f(3978, 1560, 760)); Pump();
            Invoke(window, "SetYotdGemValue", window.YotdRowsForTesting.First(r => r.Index == 1), 1); Pump();
            Console.WriteLine("gem line: " + Find<TextBlock>(window, "YotdGemLine").Text);
            MainWindow.YotdAddObjectChoiceForTesting = () => (1, 1, 0x0C9);
            Find<Button>(window, "YotdAddObjectButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
            Console.WriteLine($"add a vase from sub-area 1: {(notices.Count == 1 ? "refused" : "added")}");
            Find<Button>(window, "YotdCreateBinButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Spyro2TabLabCases.Wait(() => !window.YotdBuildingForTesting && window.YotdLastCueForTesting != null, 300);
            string bin = Path.ChangeExtension(window.YotdLastCueForTesting!, ".bin");
            Console.WriteLine("status: " + Find<TextBlock>(window, "YotdStatus").Text);
            var level = YearOfTheDragonLevels.All[1];
            var back = YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(level, 0), YearOfTheDragonExport.ReadBuiltEntry(bin, level.WadEntry)).Objects;
            Console.WriteLine($"built: {back.Count} objects; gem 1 at {back[1].Position} worth {back[1].Byte50}; copy at {back[^1].Position} worth {back[^1].Byte50}");
            bool ok = back.Count == 150 && back[1].Byte50 == 1 && back[^1].Class == 1 && back[^1].Position == new Vector3f(3978, 1560, 760) && notices.Count == 1;
            File.Delete(bin);
            Console.WriteLine(ok ? "YOTD_EDIT_LAB_OK" : "YOTD_EDIT_LAB_FAILED");
        }
        finally
        {
            MainWindow.YotdDiscPickerForTesting = null;
            MainWindow.YotdNoticeAnswerForTesting = null;
            MainWindow.YotdOutputFolderForTesting = null;
            MainWindow.YotdAddObjectChoiceForTesting = null;
            try { window.Close(); Pump(); } catch { }
        }
    }

    private static object? Invoke(object target, string name, params object[] args) => target.GetType().GetMethod(name, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(target, args);
    private static T Find<T>(Control root, string name) where T : Control => root.GetLogicalDescendants().OfType<T>().Distinct().Single(c => c.Name == name);
    private static void Pump() { Dispatcher.UIThread.RunJobs(); }
    private static void Wait(Func<bool> predicate, int seconds = 20) { var until = DateTime.UtcNow.AddSeconds(seconds); while (!predicate()) { Pump(); if (DateTime.UtcNow > until) throw new TimeoutException(); Thread.Sleep(5); } Pump(); }
}
