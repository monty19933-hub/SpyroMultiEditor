using System.Reflection;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Spyro.Editor.App.Views;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Spyro2;

/// <summary><c>--spyro2-crossgame &lt;out folder&gt; &lt;Spyro 2 disc&gt; &lt;Spyro the Dragon disc&gt; [level] [look] [seed]</c> (lab, both
/// discs): the Spyro 2 tab as the user drives it, on a throwaway workspace: open the disc, open the level (default
/// Glimmer), Create › Random Level Here in another Spyro 2 level's look (default Crystal Glacier), Random Objects from both
/// games, Create BIN. Writes into the out folder the built game (for the emulator), the edits, the level's objects as the
/// made game holds them (placed.txt: index, class, x y z, heading, gems or -, its own data's first word) and the status
/// lines.</summary>
internal static class Spyro2CrossGameLab
{
    internal static void Run(string outFolder, string spyro2Disc, string spyro1Disc, string levelName, string look, long seed)
    {
        Directory.CreateDirectory(outFolder);
        string root = Directory.CreateTempSubdirectory("spyro2-crossgame-").FullName;
        string previous = Environment.CurrentDirectory;
        string realCatalog = Path.Combine(Environment.CurrentDirectory, "spyro-level-catalog.json");
        File.Copy(realCatalog, Path.Combine(root, "spyro-level-catalog.json"));
        var log = new List<string>();
        void Say(string line) { Console.WriteLine(line); log.Add(line); }
        try
        {
            Environment.CurrentDirectory = root;
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE", root);
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_RELEASE", "1");
            var window = new MainWindow();
            window.Show(); Pump();
            ((TextBox)typeof(MainWindow).GetField("_discImagePathBox", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(window)!).Text = spyro1Disc;
            Find<Button>(window, "GameTabSpyro2").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
            MainWindow.Spyro2DiscPickerForTesting = () => { Spyro2DiscLocator.Configure(new Spyro.Editor.Core.Workspace.EditorWorkspace(root), spyro2Disc); return Task.CompletedTask; };
            // SPYRO2_CROSSGAME_YOTD=<Year of the Dragon disc>: its looks (and their skies) can be chosen too.
            if (Environment.GetEnvironmentVariable("SPYRO2_CROSSGAME_YOTD") is { Length: > 0 } yotdDisc)
                Spyro.Editor.Core.Music.YearOfTheDragonDiscLocator.Configure(new Spyro.Editor.Core.Workspace.EditorWorkspace(root), yotdDisc);
            var menu = Find<Button>(window, "Spyro2Menu");
            var open = ((MenuFlyout)menu.Flyout!).Items.OfType<MenuItem>().Single(i => (i.Header as string) == "Open Game…");
            open.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)); Pump();
            var level = Spyro2Levels.Find(levelName);
            Find<Button>(window, "Spyro2NavigatorLevel_" + level.Index).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Wait(() => window.Spyro2LevelForTesting?.Index == level.Index, 300);
            Say($"opened {level.Name}: {window.Spyro2ShownForTesting!.Scene.Surfaces.Count} faces, {window.Spyro2ShownForTesting.Objects.Count} objects");

            // The two windows as the user sees them (with both discs: Spyro 2's looks to choose).
            // SPYRO2_CROSSGAME_SHOTS=1: the two windows' pictures too; =only: those pictures and nothing else.
            if (Environment.GetEnvironmentVariable("SPYRO2_CROSSGAME_SHOTS") is "1" or "only")
            {
                var groundDialog = (Task)typeof(MainWindow).GetMethod("ShowSpyro2GroundDialogAsync", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(window, [true, level])!;
                Wait(() => window.OwnedWindows.Any(w => w.Name == "Spyro2GroundDialog"), 60);
                var gd = window.OwnedWindows.First(w => w.Name == "Spyro2GroundDialog"); Pump();
                var lookBox = gd.GetLogicalDescendants().OfType<ComboBox>().Single(c => c.Name == "Spyro2GroundLook");
                lookBox.SelectedIndex = window.RandomLevelLookChoices(level.Name).FindIndex(c => c.Theme == look); Pump();
                // The window's map and summary of the new ground in that look (Rebuild makes it with the look chosen).
                var map = gd.GetLogicalDescendants().OfType<Image>().Single(i => i.Name == "Spyro2GroundMap");
                var mapBefore = map.Source;
                gd.GetLogicalDescendants().OfType<Button>().Single(b => b.Name == "Spyro2GroundRebuild").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var summary = gd.GetLogicalDescendants().OfType<TextBlock>().Single(t => t.Name == "Spyro2GroundSummary");
                Wait(() => map.Source != null && map.Source != mapBefore || summary.Text?.StartsWith("This one", StringComparison.Ordinal) == true, 300);
                Say("window preview: " + summary.Text);
                Shot(gd, Path.Combine(outFolder, "spyro2-random-level-here-window.png"));
                gd.Close(); Wait(() => groundDialog.IsCompleted, 60);
                var scatterDialog = (Task)typeof(MainWindow).GetMethod("ShowSpyro2ScatterDialogAsync", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(window, [level])!;
                Wait(() => window.OwnedWindows.Any(w => w.Name == "Spyro2ScatterDialog"), 60);
                var sd = window.OwnedWindows.First(w => w.Name == "Spyro2ScatterDialog"); Pump();
                sd.GetLogicalDescendants().OfType<ComboBox>().Single(c => c.Name == "Spyro2ScatterFrom").SelectedIndex = 1; Pump();
                Shot(sd, Path.Combine(outFolder, "spyro2-random-objects-window.png"));
                sd.Close(); Wait(() => scatterDialog.IsCompleted, 60);
                if (Environment.GetEnvironmentVariable("SPYRO2_CROSSGAME_SHOTS") == "only") { File.WriteAllLines(Path.Combine(outFolder, "spyro2-crossgame.log"), log); return; }
            }
            // SPYRO2_CROSSGAME_SWIM=1: the random level with swimming (lakes Spyro swims in: the level must have Spyro 2's
            // swimming water, Idol Springs, Aquaria Towers, Sunny Beach or Mystic Marsh).
            bool swim = Environment.GetEnvironmentVariable("SPYRO2_CROSSGAME_SWIM") == "1";
            // (SPYRO2_CROSSGAME_SUPERCHARGE=1: supercharge tracks down to metal boxes; supercharge.json says where, for the emulator.)
            bool charge = Environment.GetEnvironmentVariable("SPYRO2_CROSSGAME_SUPERCHARGE") == "1";
            window.Spyro2GroundChoiceForTesting = () => new(new RandomLevelOptions { Seed = seed, Style = LevelStyle.Valley, Size = LevelSize.Small, Theme = look == "-" ? null : look, Swimming = swim,
                SuperchargeTracks = charge ? true : false },
                null, Spyro2ObjectsOnNewGround.KeepStanding) { FlyIn = Environment.GetEnvironmentVariable("SPYRO2_CROSSGAME_FLYIN") == "1" };
            // SPYRO2_CROSSGAME_LEAVE=1: another level opened while its objects are arranged. The level keeps its previous layout (none
            // of it half made: Create BIN takes the project) and says so; then nothing more.
            if (Environment.GetEnvironmentVariable("SPYRO2_CROSSGAME_LEAVE") == "1")
            {
                var choose = window.Spyro2GroundChoiceForTesting;
                window.Spyro2GroundChoiceForTesting = () => choose!()! with { FillIn = true };
                var left = window.NewSpyro2GroundAsync(random: true);
                Wait(() => left.IsCompleted || Status(window).StartsWith("Arranging", StringComparison.Ordinal), 1800);
                int elsewhere = level.Index == 2 ? 3 : 2;
                Find<Button>(window, "Spyro2NavigatorLevel_" + elsewhere).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Wait(() => left.IsCompleted, 1800);
                Say($"left while arranging: made {left.Result}; new ground kept {window.Spyro2EditsForTesting.Find(level.Index)?.NewGround != null}; Create BIN: {window.Spyro2RandomGameRefusal(window.Spyro2EditsForTesting) ?? "takes it"}; {Status(window)}");
                if (left.Result || window.Spyro2EditsForTesting.Find(level.Index)?.NewGround != null) throw new InvalidOperationException("A half-made new ground was kept.");
                return;
            }
            // (SPYRO2_CROSSGAME_FLYIN=1: the random level's fly-in ticked, as the Random Level window's box gives it.)
            var ground = window.NewSpyro2GroundAsync(random: true); Wait(() => ground.IsCompleted, 1800);
            Say("new ground: " + Status(window));
            var edits = window.Spyro2EditsForTesting.Find(level.Index);
            if (edits?.NewGround == null) throw new InvalidOperationException("No new ground was made: " + Status(window));
            Say($"new ground {edits.NewGround.Faces} faces, {edits.NewGround.Pictures?.Count ?? 0} picture patches, sky from {(edits.Look?.SkyFrom is int s ? Spyro2Levels.All[s].Name : edits.Look?.OtherSky is { } other ? other.Name + $" ({other.Bytes().Length:N0} bytes)" : "its own")}");
            window.Spyro2GroundChoiceForTesting = null;
            // SPYRO2_CROSSGAME_OBJECTS=own: the level's own objects only.
            bool ownOnly = Environment.GetEnvironmentVariable("SPYRO2_CROSSGAME_OBJECTS") == "own";
            window.Spyro2ScatterChoiceForTesting = () => new Spyro2ScatterOptions { Seed = seed ^ 77, Spyro1 = ownOnly ? null : [] };
            var scatter = window.Spyro2RandomObjectsAsync(); Wait(() => scatter.IsCompleted, 1800);
            Say("random objects: " + Status(window));
            var result = window.LastSpyro2ScatterForTesting ?? throw new InvalidOperationException("No arrangement: " + Status(window));
            foreach (var w in result.Words) Say("  " + w);
            if (result.Brought.Count == 0 && !ownOnly) throw new InvalidOperationException("Nothing came from Spyro the Dragon.");
            string games = Path.Combine(root, "made-games"); Directory.CreateDirectory(games);
            MainWindow.Spyro2OutputFolderForTesting = games;
            var build = window.CreateSpyro2BinAsync(); Wait(() => build.IsCompleted, 1800);
            Say("Create BIN: " + Status(window));
            string bin = Path.ChangeExtension(window.Spyro2LastCueForTesting ?? throw new InvalidOperationException("No game was made: " + Status(window)), ".bin");
            string target = Path.Combine(outFolder, "spyro2-crossgame.bin");
            File.Move(bin, target, overwrite: true);
            File.WriteAllText(Path.ChangeExtension(target, ".cue"), "FILE \"spyro2-crossgame.bin\" BINARY\n  TRACK 01 MODE2/2352\n    INDEX 01 00:00:00\n");
            File.WriteAllText(Path.Combine(outFolder, "spyro2-crossgame-edits.json"), window.Spyro2EditsForTesting.ToJson());
            // The made game's level as it reads: its objects (with the ones from Spyro the Dragon after the level's own).
            var made = (Spyro2Disc)typeof(Spyro2Disc).GetConstructor(BindingFlags.NonPublic | BindingFlags.Instance, [typeof(string), typeof(bool)])!.Invoke([target, false]);
            var data = Spyro2LevelData.Parse(level, made.WadEntry(level.DataEntry));
            int first = data.Objects.Count - (edits.FromSpyro1?.Objects.Count ?? 0);
            using (var w = new StreamWriter(Path.Combine(outFolder, "placed.txt")))
                foreach (var o in data.Objects.Where(o => !o.Removed))
                {
                    var brought = o.Index >= first ? result.Brought.FirstOrDefault(b => Math.Abs(b.Position.X - o.Position.X) <= 2 && Math.Abs(b.Position.Y - o.Position.Y) <= 2) : null;
                    int gems = o.Gems > 0 ? o.Gems : brought?.GemValue is int v && o.Byte50 == v ? v : 0;
                    w.WriteLine($"{o.Index} {o.Class} {o.Position.X:0} {o.Position.Y:0} {o.Position.Z:0} {o.Heading} {(gems > 0 ? gems.ToString() : "-")} {(o.Index >= first ? "spyro1:" + (brought != null ? $"0x{brought.Spyro1Class:X3}" : "?") : "own")}");
                }
            // With swimming: the made level's swimming water and the gems under it (for the emulator run).
            if (swim)
            {
                var water = data.Collision.Where(t => t.Water).ToList();
                float? Over(float x, float y)
                {
                    foreach (var t in water)
                    {
                        var (a, b, c) = (t.A, t.B, t.C);
                        float den = (b.Y - c.Y) * (a.X - c.X) + (c.X - b.X) * (a.Y - c.Y);
                        if (Math.Abs(den) < 1e-6) continue;
                        float l1 = ((b.Y - c.Y) * (x - c.X) + (c.X - b.X) * (y - c.Y)) / den, l2 = ((c.Y - a.Y) * (x - c.X) + (a.X - c.X) * (y - c.Y)) / den, l3 = 1 - l1 - l2;
                        if (l1 >= 0 && l2 >= 0 && l3 >= 0) return l1 * a.Z + l2 * b.Z + l3 * c.Z;
                    }
                    return null;
                }
                var under = data.Objects.Where(o => !o.Removed && o.Gems > 0 && Over(o.Position.X, o.Position.Y) is float w && o.Position.Z < w - 20)
                    .Select(o => new { index = o.Index, cls = o.Class, x = o.Position.X, y = o.Position.Y, z = o.Position.Z, gems = o.Gems, water = Over(o.Position.X, o.Position.Y) }).ToList();
                Say($"swimming water: {water.Count} triangles; gems under it: {string.Join(", ", under.Select(u => $"{u.gems} at {u.x:0},{u.y:0},{u.z:0} (water {u.water:0})"))}");
                File.WriteAllText(Path.Combine(outFolder, "swim-places.json"), System.Text.Json.JsonSerializer.Serialize(new
                {
                    level = level.Name, start = new[] { data.Start.X, data.Start.Y, data.Start.Z }, gems = under,
                    water = water.Select(t => new[] { (t.A.X + t.B.X + t.C.X) / 3, (t.A.Y + t.B.Y + t.C.Y) / 3, (t.A.Z + t.B.Z + t.C.Z) / 3 }).ToList(),
                }, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
                if (water.Count == 0 || under.Count == 0) throw new InvalidOperationException("The made level has no swimming water or no gem under it.");
            }
            if (charge)
            {
                var runs = SuperchargeGround.Runs(Spyro2Supercharge.Tracks(edits.NewGround, null, level.Name));
                var boxes = data.Objects.Where(o => !o.Removed && o.Class == Spyro.Editor.Core.Powers.Spyro2Powers.MetalBoxClass).ToList();
                Say($"supercharge: {runs.Count} track(s); metal boxes {string.Join(", ", boxes.Select(b => $"#{b.Index} at {b.Position.X:0},{b.Position.Y:0},{b.Position.Z:0}"))}; {window.LastMetalChestWordsForTesting}");
                File.WriteAllText(Path.Combine(outFolder, "supercharge.json"), System.Text.Json.JsonSerializer.Serialize(new
                {
                    level = level.Name, start = new[] { data.Start.X, data.Start.Y, data.Start.Z },
                    runs = runs.Select(r => new { top = new[] { r.Top.X, r.Top.Y, r.Top.Z }, foot = new[] { r.Foot.X, r.Foot.Y, r.Foot.Z }, chest = new[] { r.Chest.X, r.Chest.Y, r.Chest.Z }, runin = new[] { r.RunIn().X, r.RunIn().Y, r.RunIn().Z } }),
                    boxes = boxes.Select(b => new { index = b.Index, at = new[] { b.Position.X, b.Position.Y, b.Position.Z } }),
                }, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
                if (runs.Count == 0 || boxes.Count == 0) throw new InvalidOperationException("The made level has no supercharge track or no metal box.");
            }
            int own = data.Objects.Sum(o => o.Gems), theirs = Spyro2TabUiCases.BroughtGems(data, edits.FromSpyro1);
            Say($"made game: {level.Name} holds {own + theirs} gems' worth ({own} in its own gems and holders, {theirs} in Spyro the Dragon's); {data.Objects.Count} objects ({edits.FromSpyro1?.Objects.Count ?? 0} from Spyro the Dragon)");
            if (own + theirs != 400) throw new InvalidOperationException($"The made level holds {own + theirs}, not 400.");
            window.Close(); Pump();
            Console.WriteLine("SPYRO2_CROSSGAME_LAB_OK");
        }
        finally
        {
            File.WriteAllLines(Path.Combine(outFolder, "spyro2-crossgame.log"), log);
            MainWindow.Spyro2DiscPickerForTesting = null;
            MainWindow.Spyro2OutputFolderForTesting = null;
            Environment.CurrentDirectory = previous;
            try { Directory.Delete(root, true); } catch (IOException) { }
        }
    }

    private static void Shot(Window window, string path) { window.InvalidateVisual(); Pump(); using var image = window.CaptureRenderedFrame(); image?.Save(path); }
    private static string Status(MainWindow w) => Find<TextBlock>(w, "Spyro2Status").Text ?? "";
    private static T Find<T>(Control root, string name) where T : Control => root.GetLogicalDescendants().OfType<T>().Distinct().Single(c => c.Name == name);
    private static void Pump() { Dispatcher.UIThread.RunJobs(); }
    private static void Wait(Func<bool> predicate, int seconds = 20) { var until = DateTime.UtcNow.AddSeconds(seconds); while (!predicate()) { Pump(); if (DateTime.UtcNow > until) throw new TimeoutException(); Thread.Sleep(5); } Pump(); }
}
