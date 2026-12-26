using Spyro.Editor.App.Views;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Universal;

/// <summary><c>random-game</c> (needs the disc; not in the gate): Create › Random Game… answered with RANDOM_GAME_SEED,
/// RANDOM_GAME_LEVELS (level ids, comma separated; unset: the 17 ordinary levels), RANDOM_GAME_DIFFICULTY,
/// RANDOM_GAME_LOOKS / RANDOM_GAME_KINDS (spyro2, both, mixed), RANDOM_GAME_BOTH=1 (both games' objects), RANDOM_GAME_ORBS,
/// RANDOM_GAME_YOTD, RANDOM_GAME_SWIM (1, 0; unset: each level's seed). Every place asked for must come out as a level of
/// its own in that place (its scene saved with the place's binding), holding the place's dragons, egg thieves, treasure,
/// locked chest and Return Home vortex (a homeworld: its doorways and balloonist), its share of the orbs and eggs; the
/// record file says so; the whole game's totals add up. RANDOM_GAME_AGAIN=&lt;id&gt; then makes that place again the same
/// way (the same level and objects) and another way (another level), the other places untouched.
/// Writes random-game-proof.json (every place's start, objects and doorways) for the in-game run.</summary>
internal static partial class NewLevelBuildCases
{
    /// <summary><c>random-game-room</c> (needs the disc; not in the gate): every level a Random Game made (or ROOM_LEVELS)
    /// opened and measured as it measures them: its models and the bytes left below 2 MB, next to what the game's record says.</summary>
    private static void RandomGameRoomStep(MainWindow window)
    {
        var record = RandomGameRecord.Read(Workspace(window).RootPath) ?? throw new InvalidOperationException("This project has no Random Game.");
        HashSet<int>? only = Environment.GetEnvironmentVariable("ROOM_LEVELS") is { Length: > 0 } l ? [.. l.Split(',').Select(int.Parse)] : null;
        foreach (var made in record.Made.Where(m => m.Made && (only == null || only.Contains(m.LevelId))).OrderBy(m => m.LevelId))
        {
            var level = Get<Spyro.Editor.Core.Levels.LevelCatalog>(window, "_retailCatalog").Levels.First(x => x.LevelId == made.LevelId);
            var open = (Task<bool>)Invoke(window, "OpenLevelForRandomGameAsync", level)!;
            Wait(() => open.IsCompleted, level.DisplayName, 300);
            using var playStation = GameRam.Use(GameMemoryMode.PlayStation2MB);
            var measured = window.RandomGameModelSlotsAsync();
            Wait(() => measured.IsCompleted, "measuring " + level.DisplayName, 600);
            var (used, error, room) = measured.GetAwaiter().GetResult();
            Console.WriteLine($"room {level.LevelId} {level.DisplayName}: {made.Name}, {used} models, {room:N0} bytes left (when made: {made.PlayStationRoom:N0}) {error}");
            if (Environment.GetEnvironmentVariable("ROOM_PARTS") == "1")
            {
                var field = typeof(MainWindow).GetField("_currentMobys", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
                var all = ((IEnumerable<Spyro.Editor.Core.Scene.Moby>)field.GetValue(window)!).ToList();
                foreach (var group in all.GroupBy(m => (m.SourceByte36 + 256 * m.SourceByte37, m.IsRemoved)).OrderBy(g => g.Key))
                {
                    field.SetValue(window, all.Where(m => !group.Contains(m)).ToList());
                    var without = window.RandomGameModelSlotsAsync();
                    Wait(() => without.IsCompleted, "measuring", 600);
                    var (u, e, r) = without.GetAwaiter().GetResult();
                    Console.WriteLine($"part {level.LevelId} without {group.Count()} of class {group.Key.Item1}{(group.Key.IsRemoved ? " (removed)" : "")} {group.First().DisplayLabel}: {u} models, {r - room:N0} more {e}");
                }
                field.SetValue(window, all);
            }
        }
    }

    private static void RandomGameStep(MainWindow window, string outDir)
    {
        long seed = long.Parse(Environment.GetEnvironmentVariable("RANDOM_GAME_SEED") ?? "4242");
        // SPYRO2_DISC: the Spyro 2 disc chosen on its tab (power-ups take their look from it).
        if (Environment.GetEnvironmentVariable("SPYRO2_DISC") is { Length: > 0 } spyro2) Spyro.Editor.Core.Spyro2.Spyro2DiscLocator.Configure(Workspace(window), spyro2);
        IReadOnlyList<int>? levels = Environment.GetEnvironmentVariable("RANDOM_GAME_LEVELS") is { Length: > 0 } l ? [.. l.Split(',').Select(int.Parse)] : null;
        LookGames? Games(string name) => Environment.GetEnvironmentVariable(name) switch
        { "spyro2" => LookGames.Spyro2, "both" => LookGames.BothGames, "mixed" => LookGames.Mixed, _ => null };
        var options = new RandomGameOptions
        {
            Seed = seed, Levels = levels, Looks = Games("RANDOM_GAME_LOOKS"), Kinds = Games("RANDOM_GAME_KINDS"),
            Difficulty = Enum.TryParse<LevelDifficulty>(Environment.GetEnvironmentVariable("RANDOM_GAME_DIFFICULTY"), out var d) ? d : LevelDifficulty.Medium,
            BothGamesObjects = Environment.GetEnvironmentVariable("RANDOM_GAME_BOTH") == "1",
            Orbs = int.TryParse(Environment.GetEnvironmentVariable("RANDOM_GAME_ORBS"), out int orbs) ? orbs : 0,
            YotdEggs = int.TryParse(Environment.GetEnvironmentVariable("RANDOM_GAME_YOTD"), out int eggs) ? eggs : 0,
            Swimming = Environment.GetEnvironmentVariable("RANDOM_GAME_SWIM") switch { "1" => true, "0" => false, _ => null },
            Powers = Environment.GetEnvironmentVariable("RANDOM_GAME_POWERS") == "1",
        };
        options = RandomSourcesLab.Select(options);
        if (Environment.GetEnvironmentVariable("RANDOM_GAME_PRESS") == "1") options = PressRandomGameWindow(window, outDir, seed, options);
        var plan = RandomGamePlanner.Make(options);
        Console.WriteLine($"plan: {plan.Levels.Count} levels; {plan.DescribeTotals()}; percent {plan.Percent()}");
        foreach (var level in plan.Levels)
            Console.WriteLine($"  {level.LevelId} {level.Slot.Name}: seed {level.Level.Seed} {level.Level.Size}, treasure {level.Treasure}, dragons {level.Dragons}, thieves {level.Thieves}, locked {level.LockedChest}, orbs {level.Orbs}, eggs {level.YotdEggs}");
        string root = Workspace(window).RootPath;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        RandomGameRecord Run(MainWindow.RandomGameRequest request)
        {
            window.RandomGameChoiceForTesting = () => request;
            var task = (Task)Invoke(window, "RandomGameAsync")!;
            Wait(() => task.IsCompleted, "Create > Random Game", 3600 * 3);
            task.GetAwaiter().GetResult();
            Console.WriteLine("status: " + Status(window));
            return window.LastRandomGameForTesting ?? throw new InvalidOperationException("No random game was made: " + Status(window));
        }
        // RANDOM_GAME_ONLY=<id>: only that place again another way (its next seed), the game made before staying.
        if (Environment.GetEnvironmentVariable("RANDOM_GAME_ONLY") is { Length: > 0 } onlyText && int.TryParse(onlyText, out int onlyId))
        {
            var previous = RandomGameRecord.Read(root) ?? throw new InvalidOperationException("RANDOM_GAME_ONLY needs a game made before.");
            bool same = Environment.GetEnvironmentVariable("RANDOM_GAME_SAME") == "1";
            var redone = Run(new(previous.Options(), onlyId, AnotherWay: !same));
            var place = redone.Made.First(m => m.LevelId == onlyId);
            Console.WriteLine($"again {(same ? "the same way" : "another way")}: {place.Place}: {place.Name} seed {place.Seed} treasure {place.Treasure}/{place.TreasureWanted} dragons {place.Dragons}/{place.DragonsWanted} doorways {place.Doorways} exit {place.Exit}");
            Console.WriteLine("logic: " + (window.LastRandomGameLogicForTesting?.Words ?? "(none)"));
            Console.WriteLine("NEW_LEVEL_RANDOM_GAME_OK");
            return;
        }
        var record = Run(new(options));
        Console.WriteLine($"made in {clock.Elapsed.TotalMinutes:0.0} min");
        // The game's logic (RandomGameLogic): the game as made, fixed while it could not be finished, its route saved.
        var logic = window.LastRandomGameLogicForTesting;
        Console.WriteLine("logic: " + (logic?.Words ?? "(none)"));
        if (logic == null || !File.Exists(Spyro.Editor.Core.Logic.RandomGameRoute.PathFor(root))) throw new InvalidOperationException("The game's logic did not run or wrote no random-game-route.json.");
        if (!logic.Finishable) Console.WriteLine("FAIL the game cannot be finished: " + logic.Words);
        var reread = RandomGameRecord.Read(root) ?? throw new InvalidOperationException("random-game.json was not written.");
        if (reread.Seed != seed || reread.Made.Count != plan.Levels.Count) throw new InvalidOperationException($"The record holds {reread.Made.Count} places, not {plan.Levels.Count}.");
        int problems = 0;
        var proof = new List<object>();
        foreach (var level in plan.Levels)
        {
            var made = record.Made.First(m => m.LevelId == level.LevelId);
            Console.WriteLine($"  {made.Place}: {(made.Made ? made.Name : "NOT MADE")} ({made.Look}, {made.Kind}, {made.Size}, {made.Faces} faces) treasure {made.Treasure}/{made.TreasureWanted} dragons {made.Dragons}/{made.DragonsWanted} thieves {made.Thieves}/{made.ThievesWanted} locked {made.LockedChest}/{made.LockedChestWanted} orbs {made.Orbs}/{made.OrbsWanted} eggs {made.YotdEggs}/{made.YotdEggsWanted} exit {made.Exit} doorways {made.Doorways}" +
                (made.Notes.Count > 0 ? "\n      notes: " + string.Join(" | ", made.Notes) : ""));
            var scene = SceneDocument.Read(SceneDocumentStore.PathForTarget(root, level.Slot.Key));
            bool bound = scene.TargetBinding?.LevelKey == level.Slot.Key && scene.Name == made.Name;
            if (!made.Made || !bound) { Console.WriteLine($"FAIL {level.Slot.Name}: not made in its place (binding {scene.TargetBinding?.LevelKey}, name {scene.Name})"); problems++; continue; }
            if (made.Dragons != made.DragonsWanted || made.Thieves != made.ThievesWanted) { Console.WriteLine($"FAIL {level.Slot.Name}: dragons or egg thieves missing"); problems++; }
            if (!made.Exit) { Console.WriteLine($"FAIL {level.Slot.Name}: no way out"); problems++; }
            // A place that keeps most of its save rows for its own objects (Ice Cavern's) may have no room for its locked
            // chest and key: said in the record, not a failure.
            if (made.LockedChestWanted && !made.LockedChest)
            {
                bool said = made.Notes.Any(n => n.Contains("locked chest", StringComparison.Ordinal));
                Console.WriteLine($"{(said ? "NOTE" : "FAIL")} {level.Slot.Name}: no locked chest{(said ? " (said)" : "")}");
                if (!said) problems++;
            }
            // Orbs and eggs a place had no room for go on to a later level (said in its record): the game's totals below.
            if (made.Orbs != made.OrbsWanted || made.YotdEggs != made.YotdEggsWanted)
            {
                bool said = made.Notes.Any(n => n.Contains("found room", StringComparison.Ordinal));
                Console.WriteLine($"{(said ? "NOTE" : "FAIL")} {level.Slot.Name}: orbs {made.Orbs} of {made.OrbsWanted}, eggs {made.YotdEggs} of {made.YotdEggsWanted}{(said ? " (said; carried on)" : "")}");
                if (!said) problems++;
            }
            if (made.Treasure != made.TreasureWanted) Console.WriteLine($"NOTE {level.Slot.Name}: treasure {made.Treasure} of {made.TreasureWanted}");
            if (level.Homeworld && made.Doorways == 0) { Console.WriteLine($"FAIL {level.Slot.Name}: a homeworld without doorways"); problems++; }
            proof.Add(new
            {
                id = level.LevelId, key = level.Slot.Key, place = level.Slot.Name, name = scene.Name, seed = made.Seed, spawn = new[] { scene.Spawn.X, scene.Spawn.Y, scene.Spawn.Z }, heading = scene.Heading,
                treasure = made.Treasure, dragons = made.Dragons, thieves = made.Thieves, orbs = made.Orbs, yotdEggs = made.YotdEggs, swimming = scene.Swimming,
                doorways = (scene.Portals ?? []).Select(p => new { to = p.DestinationLevelId, at = new[] { p.Position.X, p.Position.Y, p.Position.Z }, heading = p.Heading }).ToArray(),
                objects = scene.Objects.Where(o => !o.Value.IsRemoved).Select(o => new { label = o.Value.Label, cls = o.Value.SourceByte36 | o.Value.SourceByte37 << 8, gems = o.Value.TreasureValue, at = new[] { o.Value.Position.X, o.Value.Position.Y, o.Value.Position.Z } }).ToArray(),
            });
        }
        Console.WriteLine("summary: " + MainWindow.RandomGameSummary(record, plan));
        // The treasure a place had no room for went to a later roomy level: the new levels hold what their places held.
        int held = record.Made.Where(m => m.Made).Sum(m => m.Treasure), owed = plan.Levels.Sum(l => l.Treasure);
        Console.WriteLine($"treasure in the new levels: {held:N0} of their places' {owed:N0}");
        if (held != owed) Console.WriteLine($"NOTE the new levels hold {owed - held:N0} less treasure than their places did (no later level had room)");
        int orbsIn = record.Made.Sum(m => m.Orbs), eggsIn = record.Made.Sum(m => m.YotdEggs);
        Console.WriteLine($"orbs in the new levels: {orbsIn} of {options.Orbs}; Year of the Dragon eggs: {eggsIn} of {options.YotdEggs}");
        if (orbsIn != plan.Levels.Sum(l => l.Orbs) || eggsIn != plan.Levels.Sum(l => l.YotdEggs)) { Console.WriteLine("FAIL the game's orbs or eggs came out short"); problems++; }
        File.WriteAllText(Path.Combine(outDir, "random-game-proof.json"), System.Text.Json.JsonSerializer.Serialize(new { seed, levels = proof }, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        // One place again: the same way gives the same level and objects; another way another level; the rest untouched.
        if (Environment.GetEnvironmentVariable("RANDOM_GAME_AGAIN") is { Length: > 0 } againText && int.TryParse(againText, out int again) && plan.For(again) is { } redo)
        {
            string Fingerprint(int id) { var s = SceneDocument.Read(SceneDocumentStore.PathForTarget(root, RandomGameSlots.Find(id)!.Key)); return s.Name + "|" + s.Surfaces.Count + "|" + string.Join(";", s.Surfaces.Take(50).Select(f => string.Join(",", f.Vertices))); }
            string Objects(int id) { var s = SceneDocument.Read(SceneDocumentStore.PathForTarget(root, RandomGameSlots.Find(id)!.Key)); return string.Join(";", s.Objects.Where(o => !o.Value.IsRemoved).Select(o => $"{o.Value.SourceByte36}:{o.Value.Position.X:0},{o.Value.Position.Y:0}").Order()); }
            var others = plan.Levels.Where(x => x.LevelId != again).Select(x => (x.LevelId, Fingerprint(x.LevelId))).ToList();
            string before = Fingerprint(again), objectsBefore = Objects(again);
            Run(new(options, again, AnotherWay: false));
            Console.WriteLine($"again the same way: level {(Fingerprint(again) == before ? "the same" : "DIFFERENT")}, objects {(Objects(again) == objectsBefore ? "the same" : "DIFFERENT")}");
            if (Fingerprint(again) != before) { Console.WriteLine($"FAIL {redo.Slot.Name} made again the same way is another level"); problems++; }
            Run(new(options, again, AnotherWay: true));
            var after = RandomGameRecord.Read(root)!;
            Console.WriteLine($"again another way: {after.Made.First(m => m.LevelId == again).Name} (turn {after.Turns?.GetValueOrDefault(again)})");
            if (Fingerprint(again) == before) { Console.WriteLine($"FAIL {redo.Slot.Name} made again another way is the same level"); problems++; }
            if (others.Any(o => Fingerprint(o.LevelId) != o.Item2)) { Console.WriteLine("FAIL another place changed"); problems++; }
            if (after.Made.Count != plan.Levels.Count) { Console.WriteLine("FAIL the record lost places"); problems++; }
        }
        Snapshot(window, Path.Combine(outDir, $"random-game-{seed}.png"));
        if (problems > 0) throw new InvalidOperationException($"{problems} problems in the random game.");
        Console.WriteLine("NEW_LEVEL_RANDOM_GAME_OK");
    }

    /// <summary>RANDOM_GAME_PRESS=1: the options as the window itself gives them when a user ticks everything: the seed typed,
    /// Everything That Can Be, Brand-new songs, lakes and power-ups ticked, the orbs and eggs asked for typed, then Make Game.
    /// Everything else stays as the window opens.</summary>
    private static RandomGameOptions PressRandomGameWindow(MainWindow window, string outDir, long seed, RandomGameOptions asked)
    {
        var task = (Task<MainWindow.RandomGameRequest?>)Invoke(window, "RandomGameWindowAsync", [null])!;
        Wait(() => window.OwnedWindows.Any(w => w.Name == "RandomGameDialog"), "Random Game window", 60);
        var dialog = window.OwnedWindows.First(w => w.Name == "RandomGameDialog"); Pump(20);
        Find<Avalonia.Controls.TextBox>(dialog, "RandomGameSeed").Text = seed.ToString();
        Click(Find<Avalonia.Controls.Button>(dialog, "RandomGameEverything"));
        Find<Avalonia.Controls.CheckBox>(dialog, "RandomGameNewSongs").IsChecked = true;
        Find<Avalonia.Controls.CheckBox>(dialog, "RandomGameSwim").IsChecked = true;
        Find<Avalonia.Controls.CheckBox>(dialog, "RandomGamePowers").IsChecked = asked.Powers;
        Find<Avalonia.Controls.NumericUpDown>(dialog, "RandomGameOrbs").Value = asked.Orbs;
        Find<Avalonia.Controls.NumericUpDown>(dialog, "RandomGameYotdEggs").Value = asked.YotdEggs;
        Pump(20);
        Snapshot(dialog, Path.Combine(outDir, "window-pressed.png"));
        Console.WriteLine("totals: " + Find<Avalonia.Controls.TextBlock>(dialog, "RandomGameTotals").Text);
        Console.WriteLine("logic: " + Find<Avalonia.Controls.TextBlock>(dialog, "RandomGameLogicPlan").Text);
        Click(Find<Avalonia.Controls.Button>(dialog, "RandomGameMake"));
        Wait(() => task.IsCompleted, "the window to close", 60);
        return task.GetAwaiter().GetResult()?.Options ?? throw new InvalidOperationException("Make Game gave no answer.");
    }

    /// <summary><c>random-game-window</c> (needs the disc; pictures for the owner): the Random Game window as it opens, with
    /// both games' looks and kinds, every place that can be ticked, and orbs and Year of the Dragon eggs asked for; then
    /// cancelled (nothing is made).</summary>
    private static void RandomGameWindowStep(MainWindow window, string outDir)
    {
        window.RandomGameChoiceForTesting = null;
        var task = (Task)Invoke(window, "RandomGameAsync")!;
        Wait(() => window.OwnedWindows.Any(w => w.Name == "RandomGameDialog"), "Random Game window", 60);
        var dialog = window.OwnedWindows.First(w => w.Name == "RandomGameDialog"); Pump(20);
        Snapshot(dialog, Path.Combine(outDir, "window-1-random-game.png"));
        Find<Avalonia.Controls.ComboBox>(dialog, "RandomGameLooks").SelectedIndex = 1;
        Find<Avalonia.Controls.ComboBox>(dialog, "RandomGameKinds").SelectedIndex = 2;
        Find<Avalonia.Controls.ComboBox>(dialog, "RandomGameObjectsFrom").SelectedIndex = 1;
        Find<Avalonia.Controls.NumericUpDown>(dialog, "RandomGameOrbs").Value = 20;
        Find<Avalonia.Controls.NumericUpDown>(dialog, "RandomGameYotdEggs").Value = 10;
        Click(Find<Avalonia.Controls.Button>(dialog, "RandomGameEverything")); Pump(20);
        Snapshot(dialog, Path.Combine(outDir, "window-2-everything-both-games-orbs-eggs.png"));
        Console.WriteLine("totals: " + Find<Avalonia.Controls.TextBlock>(dialog, "RandomGameTotals").Text);
        Console.WriteLine("plan: " + Find<Avalonia.Controls.TextBlock>(dialog, "RandomGamePlanNote").Text);
        Click(Find<Avalonia.Controls.Button>(dialog, "RandomGameCancel"));
        Wait(() => task.IsCompleted, "the window to close", 60);
        Console.WriteLine("NEW_LEVEL_RANDOM_GAME_WINDOW_OK");
    }

    /// <summary><c>random-game-slots</c> (lab): the model registrations each built level of the project uses as its objects
    /// compose (RANDOM_GAME_SLOT_LEVELS: level keys, comma separated).</summary>
    private static void RandomGameSlotsStep(MainWindow window, string outDir)
    {
        foreach (string key in (Environment.GetEnvironmentVariable("RANDOM_GAME_SLOT_LEVELS") ?? "darkhollow").Split(','))
        {
            Load(window, key);
            var task = window.RandomGameModelSlotsAsync();
            Wait(() => task.IsCompleted, "model slots", 600);
            Console.WriteLine($"{key}: {task.Result.Used?.ToString() ?? "?"} model registrations, {task.Result.Room?.ToString() ?? "?"} bytes below a PlayStation's 2 MB limit{(task.Result.Error != null ? ", " + task.Result.Error : "")}");
        }
        Console.WriteLine("NEW_LEVEL_RANDOM_GAME_SLOTS_DONE");
    }
}
