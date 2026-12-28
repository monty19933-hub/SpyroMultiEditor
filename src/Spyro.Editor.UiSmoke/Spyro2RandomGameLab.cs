using System.Reflection;
using Avalonia.Headless;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Spyro.Editor.App.Views;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Primitives;

/// <summary><c>--spyro2-random-game &lt;out folder&gt; &lt;Spyro 2 disc&gt; &lt;Spyro the Dragon disc&gt; [seed] [level indexes]</c> (lab, both
/// discs): the Spyro 2 tab's Create › Random Game… on a throwaway workspace: every level asked for (default: every ordinary
/// level) gets its new ground from the game's seed and its objects placed afresh; each must keep its gems' total (or keep
/// its own ground and say why); the record says what each got; the same seed makes the same first level again; then
/// Create BIN, the built game read back (every level's gems as the game counts them). Writes the game for the emulator.</summary>
internal static class Spyro2RandomGameLab
{
    internal static void Run(string outFolder, string spyro2Disc, string spyro1Disc, long seed, IReadOnlyList<int>? levels)
    {
        // SPYRO2_RG_WINDOW=defaults|all (lab): the game made through the Random Game window as a user makes it.
        if (Environment.GetEnvironmentVariable("SPYRO2_RG_WINDOW") is { Length: > 0 } ticks) { RunWindow(outFolder, spyro2Disc, spyro1Disc, seed, ticks); return; }
        // SPYRO2_RG_FIXIT=<project> (lab): Create BIN on a project's Random Game as it is, Fix It For Me pressed if offered.
        if (Environment.GetEnvironmentVariable("SPYRO2_RG_FIXIT") is { Length: > 0 } project) { RunFixIt(outFolder, spyro2Disc, spyro1Disc, project); return; }
        Directory.CreateDirectory(outFolder);
        string root = Directory.CreateTempSubdirectory("spyro2-random-game-").FullName;
        File.Copy(Path.Combine(Environment.CurrentDirectory, "spyro-level-catalog.json"), Path.Combine(root, "spyro-level-catalog.json"));
        var log = new List<string>();
        void Say(string line) { Console.WriteLine(line); log.Add(line); }
        Environment.CurrentDirectory = root;
        Environment.SetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE", root);
        Environment.SetEnvironmentVariable("SPYRO_EDITOR_RELEASE", "1");
        RandomSourcesLab.BonusDiscs(root);
        if (Environment.GetEnvironmentVariable("SPYRO2_RG_YOTD") is { Length: > 0 } thirdDisc)
            Spyro.Editor.Core.Music.YearOfTheDragonDiscLocator.Configure(new Spyro.Editor.Core.Workspace.EditorWorkspace(root), thirdDisc);
        var window = new MainWindow();
        window.Show(); Pump();
        ((TextBox)typeof(MainWindow).GetField("_discImagePathBox", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(window)!).Text = spyro1Disc;
        Find<Button>(window, "GameTabSpyro2").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
        MainWindow.Spyro2DiscPickerForTesting = () => { Spyro2DiscLocator.Configure(new Spyro.Editor.Core.Workspace.EditorWorkspace(root), spyro2Disc); return Task.CompletedTask; };
        var menu = Find<Button>(window, "Spyro2Menu");
        ((MenuFlyout)menu.Flyout!).Items.OfType<MenuItem>().Single(i => (i.Header as string) == "Open Game…").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)); Pump();
        Find<Button>(window, "Spyro2NavigatorLevel_1").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Wait(() => window.Spyro2LevelForTesting?.Index == 1, 300);
        Check(((MenuFlyout)Find<Button>(window, "Spyro2CreateMenu").Flyout!).Items.OfType<MenuItem>().Any(i => (i.Header as string) == "Random Game…"), "the Spyro 2 tab's Create has Random Game…");
        // The window as the user sees it (then cancelled).
        var shown = window.Spyro2RandomGameAsync();
        Wait(() => window.OwnedWindows.Any(w => w.Name == "Spyro2RandomGameDialog"), 60);
        var dialog = window.OwnedWindows.First(w => w.Name == "Spyro2RandomGameDialog"); Pump(); Pump();
        if (Environment.GetEnvironmentVariable("RANDOM_GAME_SOURCES") is { Length: > 0 })
        {
            CheckBox Option(string key) => dialog.GetLogicalDescendants().OfType<CheckBox>().Single(c => c.Name == "Spyro2RandomGame" + key);
            void Snapshot(string state)
            {
                Pump(); dialog.InvalidateVisual(); Pump();
                using var picture = dialog.CaptureRenderedFrame();
                picture?.Save(Path.Combine(outFolder, $"spyro2-random-game-{state}.png"));
            }
            Find<TextBox>(dialog, "Spyro2RandomGameSeed").Text = seed.ToString();
            Option("Sources").IsChecked = true;
            Snapshot("sources");
            foreach (string key in new[] { "GemsSpyro1", "GemsSpyro3", "ObjectsSpyro1", "ObjectsSpyro2", "EnemiesSpyro1", "EnemiesSpyro2", "MusicSpyro2" })
                if (Option("From" + key).IsEnabled) Option("From" + key).IsChecked = false;
            foreach (string key in new[] { "FromRewardsSpyro1", "DragonflyEggs", "Signs" })
                if (Option(key).IsEnabled) Option(key).IsChecked = true;
            Snapshot("custom");
            Option("Chaos").IsChecked = true;
            Pump();
            var requestedHunt = RandomSourcesLab.Select(new RandomGameOptions { Seed = seed }).Sources?.HuntSize ?? 0;
            if (requestedHunt > 0 && Option("DragonflyEggs").IsChecked == true)
            {
                var count = Find<ComboBox>(dialog, "Spyro2RandomGameEggsPerLevel");
                count.SelectedIndex = requestedHunt - 1;
                Pump();
                Check(count.IsEffectivelyVisible && count.IsEffectivelyEnabled && (int?)count.SelectedItem == requestedHunt,
                    "Chaos shows an editable hunt size with the Japanese disc");
            }
        }
        dialog.InvalidateVisual(); Pump();
        using (var image = dialog.CaptureRenderedFrame()) image?.Save(Path.Combine(outFolder, "spyro2-random-game-window.png"));
        dialog.GetLogicalDescendants().OfType<Button>().First(b => b.Name == "Spyro2RandomGameCancel").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Wait(() => shown.IsCompleted, 60);
        var options = new RandomGameOptions
        {
            // SPYRO2_RG_HOMEWORLDS=1: the three homeworlds too (Homeworlds too).
            // SPYRO2_RG_EVERYTHING=1: everything new (homeworlds too; lost tasks' rewards placed; checked to 100%).
            Seed = seed, Levels = levels ?? [.. MainWindow.Spyro2RandomGameLevels.Concat(Environment.GetEnvironmentVariable("SPYRO2_RG_HOMEWORLDS") == "1" || Everything ? MainWindow.Spyro2RandomGameHomeworlds : []).Select(l => l.Index).Order()],
            Kinds = LookGames.Spyro2, Looks = LookGames.Spyro2,
            Size = Environment.GetEnvironmentVariable("SPYRO2_RG_MEDIUM") == "1" ? LevelSize.Medium : null,
            Difficulty = LevelDifficulty.Medium,
            // SPYRO2_RG_SWIM=1/0: lakes asked for or none (unset: each level's seed).
            Swimming = Environment.GetEnvironmentVariable("SPYRO2_RG_SWIM") switch { "1" => true, "0" => false, _ => null },
        };
        options = RandomSourcesLab.Select(options);
        // SPYRO2_RG_FILL=0: the levels' objects kept where they stand (not placed afresh).
        bool fillIn = Environment.GetEnvironmentVariable("SPYRO2_RG_FILL") != "0", ownSky = Environment.GetEnvironmentVariable("SPYRO2_RG_OWNSKY") == "1", clear = Environment.GetEnvironmentVariable("SPYRO2_RG_CLEAR") == "1";
        var clock = System.Diagnostics.Stopwatch.StartNew();
        bool keepRewards = Everything || Environment.GetEnvironmentVariable("SPYRO2_RG_KEEP_REWARDS") == "1";
        window.Spyro2RandomGameChoiceForTesting = () => new(options, FillIn: fillIn, OwnSky: ownSky, ClearObjects: clear)
            { Everything = Everything, KeepRewards = keepRewards, UseLookObjects = options.Sources == null,
                Dragons = options.Sources?.Count(SceneryGame.SpyroTheDragon, null, 1) ?? 0,
                Eggs = options.Sources?.Count(SceneryGame.YearOfTheDragon, null, 1) ?? 0 };
        // SPYRO2_RG_NOSPOT_ONCE=<level index>: that level's rewards find no spot the first time (it is made again).
        int? noSpot = int.TryParse(Environment.GetEnvironmentVariable("SPYRO2_RG_NOSPOT_ONCE"), out int ns) ? ns : null;
        window.Spyro2RewardNoSpotOnceForTesting = noSpot;
        var task = window.Spyro2RandomGameAsync(); Wait(() => task.IsCompleted, 3 * 3600);
        task.GetAwaiter().GetResult();
        Say($"random game ({clock.Elapsed.TotalMinutes:0.0} min): {Status(window)}");
        var record = window.LastSpyro2RandomGameForTesting ?? throw new InvalidOperationException("No Spyro 2 random game: " + Status(window));
        foreach (var m in record.Made.OrderBy(m => m.LevelId))
            Say($"  {m.Place}: {(m.Made ? $"{m.Name} seed {m.Seed} {m.Size}, gems {m.Treasure}/{m.TreasureWanted}" : "its own ground")}{(m.Notes.Count > 0 ? " · " + string.Join(" ", m.Notes) : "")}");
        Check(record.Made.Count == options.Levels.Count, "every level asked for has its row");
        Check(clear || record.Made.Where(m => m.Made).All(m => m.Treasure == m.TreasureWanted), "every new ground keeps its level's gems");
        Check(record.Made.All(m => m.Made || m.Notes.Count > 0), "a level that kept its own ground says why");
        Check(RandomGameRecord.Read(root, "spyro2")?.Made.Count == record.Made.Count, "random-game-spyro2.json");
        Check(record.Made.Where(m => m.Made).All(m =>
        {
            long first = RandomGamePlanner.Spyro2LevelOptions(record.Options(), m.LevelId).Seed;
            bool home = Spyro2Homeworlds.Takes(Spyro2Levels.All[m.LevelId]);
            if (m.BranchRetryOf == 0) return home || m.Seed == first;
            return !home && record.FitEncounters && m.BranchRetryOf == first &&
                m.Seed == RandomGamePlanner.BranchRetrySeed(first) && m.Seed != first;
        }), "each ordinary level uses its campaign seed or the recorded deterministic Fit encounters retry");
        // The logic (Spyro2GameLogic): the plan can be finished, the levels it kept say why, the route is beside the record,
        // and Moneybags who sold a gate of the old ground is taken out of every new ground.
        var plan = window.LastSpyro2RandomGamePlanForTesting ?? throw new InvalidOperationException("No logic plan: " + Status(window));
        Say(Spyro.Editor.Core.Logic.Spyro2GameLogic.Line(plan));
        foreach (var (k, why) in plan.Kept) Say("  kept: " + why);
        Check(plan.Finishable, "the Random Game can be finished (the logic's check)");
        if (keepRewards)
        {
            Check(plan.Everything == Everything && plan.Kept.Count == 0 && record.Made.All(m => m.Made),
                "the selected levels were rebuilt and keep access to every reward");
            Check(record.Spyro2Settings?.KeepRewards == true, "the reward choice is saved for remakes");
            Check(plan.Result.Final.Count("orb") == 64 && plan.Result.Final.Count("talisman") == 14, "everything new: 64 orbs and 14 talismans can be won");
            Check(plan.Result.Goal("dragonshores")?.Met == true && plan.Result.Goal("hundred")?.Met == true, "everything new: Dragon Shores' park and 100% can be reached");
            var rewards = window.LastSpyro2RewardsForTesting ?? [];
            Say(MainWindow.Spyro2RewardsWords(rewards));
            Check(rewards.Count > 0 && File.Exists(Path.Combine(root, MainWindow.Spyro2RewardsFile)), "everything new: the placed rewards are said and saved");
            File.Copy(Path.Combine(root, MainWindow.Spyro2RewardsFile), Path.Combine(outFolder, MainWindow.Spyro2RewardsFile), overwrite: true);
            if (noSpot is int again && record.Made.FirstOrDefault(m => m.LevelId == again) is { } remade)
                Check(remade.Made && remade.Notes.Any(n => n.Contains("made again from another seed", StringComparison.Ordinal)) && record.Turns?.GetValueOrDefault(again) == 1
                    && rewards.Any(r => r.Level == again), $"{remade.Place}: its rewards found no spot, it was made again from its next seed and they are placed");
            foreach (var m in record.Made.Where(m => m.Made))
            {
                var level = Spyro2Levels.All[m.LevelId];
                var edits = window.Spyro2EditsForTesting.Find(m.LevelId);
                var native = Spyro2Rewards.NativeTasks(level, edits);
                var placed = Spyro2Rewards.Placed(level, edits);
                Check(Spyro.Editor.Core.Logic.Spyro2GameLogic.ToPlace(level, carried: native).All(placed.Contains)
                    && !native.Overlaps(placed), $"{m.Place}: original challenges and placed rewards are counted once each");
            }
        }
        Check(plan.Kept.All(k => record.Made.Any(m => m.LevelId == k.Level && !m.Made && m.Notes.Contains(k.Why))), "each level the logic kept has its own ground and says why");
        string routeFile = Path.Combine(root, Spyro.Editor.Core.Logic.Spyro2GameLogic.RouteFile);
        Check(File.Exists(routeFile) && File.ReadAllText(routeFile).Contains("Step 1:", StringComparison.Ordinal), "the route is saved beside the record");
        File.Copy(routeFile, Path.Combine(outFolder, Spyro.Editor.Core.Logic.Spyro2GameLogic.RouteFile), overwrite: true);
        Check(Spyro.Editor.Core.Logic.RandomGameRoute.Read(root, "spyro2") is { Finishable: true, Host: "spyro2" } shared && shared.Fixed.Count == plan.Kept.Count, "the shared route record (random-game-route-spyro2.json)");
        File.Copy(Spyro.Editor.Core.Logic.RandomGameRoute.PathFor(root, "spyro2"), Path.Combine(outFolder, "random-game-route-spyro2.json"), overwrite: true);
        var source = (Spyro2Disc)typeof(Spyro2Disc).GetConstructor(BindingFlags.NonPublic | BindingFlags.Instance, [typeof(string), typeof(bool)])!.Invoke([spyro2Disc, false]);
        foreach (var gate in Spyro2GroundGates.OfGround.Where(g => record.Made.Any(m => m.Made && m.LevelId == g.Level)))
        {
            var edits = window.Spyro2EditsForTesting.Find(gate.Level)!;
            byte[] entry = Spyro2Levels.ReadEntry(source, Spyro2Levels.All[gate.Level]);
            var data = Spyro2LevelData.Parse(Spyro2Levels.All[gate.Level], entry);
            var s3 = Spyro2LevelData.Subfile(entry, "x")[3];
            var seller = data.Objects.First(o => Spyro2GroundGates.PriceOf(o, entry.AsSpan(s3.Offset, s3.Size)) == gate.Price);
            Check(edits.Find(seller.Index)?.Removed == true, $"{Spyro2Levels.All[gate.Level].Name}'s new ground: Moneybags #{seller.Index} ({gate.Name}) taken out");
        }
        foreach (var m in record.Made.Where(m => m.Made && Spyro2Homeworlds.Takes(Spyro2Levels.All[m.LevelId])))
        {
            var ground = window.Spyro2EditsForTesting.Find(m.LevelId)?.NewGround;
            Check(ground?.Portals?.Count == Spyro2Homeworlds.DoorwayCount(Spyro2Levels.All[m.LevelId]) && ground.Returns is { Count: > 0 }, $"{m.Place}'s new ground has every doorway and its return places ({ground?.Portals?.Count} doorways, {ground?.Returns?.Count} places)");
        }
        // One level again the same way: the same ground.
        var first = record.Made.First(m => m.Made);
        var before = window.Spyro2EditsForTesting.Find(first.LevelId)!.NewGround!;
        window.Spyro2RandomGameChoiceForTesting = () => new(options, FillIn: fillIn, Only: first.LevelId, AnotherWay: false, OwnSky: ownSky, ClearObjects: clear);
        task = window.Spyro2RandomGameAsync(); Wait(() => task.IsCompleted, 3600);
        var after = window.Spyro2EditsForTesting.Find(first.LevelId)!.NewGround!;
        var againMade = window.LastSpyro2RandomGameForTesting?.Made.FirstOrDefault(m => m.LevelId == first.LevelId);
        if (after.Faces != before.Faces || after.Name != before.Name || !after.Sectors.AsSpan().SequenceEqual(before.Sectors))
            Say($"  before: {before.Name}, {before.Faces} faces, {before.Sectors.Length} bytes, seed {first.Seed} (retry of {first.BranchRetryOf}); again: {after.Name}, {after.Faces} faces, {after.Sectors.Length} bytes, seed {againMade?.Seed} (retry of {againMade?.BranchRetryOf}) · {Status(window)}");
        Check(after.Faces == before.Faces && after.Name == before.Name && after.Sectors.AsSpan().SequenceEqual(before.Sectors), $"{first.Place} made again the same way: the same ground");
        if (before.GlimmerHunt is { } hunt)
            Check(after.GlimmerHunt is { } againHunt && hunt.Waypoints.SequenceEqual(againHunt.Waypoints) &&
                hunt.Actors.All(a => againHunt.Actors.GetValueOrDefault(a.Key) == a.Value), "Glimmer: remaking the same ground preserves Bounsa's route");
        if (keepRewards)
            Check(window.LastSpyro2RandomGamePlanForTesting?.Result.Goal("hundred")?.Met == true,
                "remaking one level preserves its placed rewards and the route to 100%");
        string games = Path.Combine(root, "made-games"); Directory.CreateDirectory(games);
        MainWindow.Spyro2OutputFolderForTesting = games;
        var build = window.CreateSpyro2BinAsync(); Wait(() => build.IsCompleted, 3600);
        Say("Create BIN: " + Status(window));
        string bin = Path.ChangeExtension(window.Spyro2LastCueForTesting ?? throw new InvalidOperationException("No game was made: " + Status(window)), ".bin");
        string target = Path.Combine(outFolder, "spyro2-random-game.bin");
        File.Move(bin, target, overwrite: true);
        if (File.Exists(Path.ChangeExtension(bin, ".eggs.json")))
            File.Move(Path.ChangeExtension(bin, ".eggs.json"), Path.ChangeExtension(target, ".eggs.json"), overwrite: true);
        File.WriteAllText(Path.ChangeExtension(target, ".cue"), "FILE \"spyro2-random-game.bin\" BINARY\n  TRACK 01 MODE2/2352\n    INDEX 01 00:00:00\n");
        File.WriteAllText(Path.Combine(outFolder, "spyro2-random-game-edits.json"), window.Spyro2EditsForTesting.ToJson());
        File.WriteAllText(Path.Combine(outFolder, "random-game-spyro2.json"), record.ToJson());
        var made = (Spyro2Disc)typeof(Spyro2Disc).GetConstructor(BindingFlags.NonPublic | BindingFlags.Instance, [typeof(string), typeof(bool)])!.Invoke([target, false]);
        var original = (Spyro2Disc)typeof(Spyro2Disc).GetConstructor(BindingFlags.NonPublic | BindingFlags.Instance, [typeof(string), typeof(bool)])!.Invoke([spyro2Disc, false]);
        int total = 0, release = 0;
        foreach (var level in Spyro2Levels.All)
        {
            var data = Spyro2LevelData.Parse(level, made.WadEntry(level.DataEntry));
            var was = Spyro2LevelData.Parse(level, original.WadEntry(level.DataEntry));
            // Guests get fresh class numbers. Decode those through the same host-class map as the
            // overlay, but count actual live records and denomination bytes in the built disc.
            var hosts = new Dictionary<int, int>();
            if (window.Spyro2EditsForTesting.Find(level.Index) is { FromSpyro1.IsEmpty: false } edited)
            {
                var library = window.Spyro2Spyro1Library() ?? throw new InvalidOperationException("Missing guest library.");
                var report = Spyro2Spyro1Import.Preview(original, level, edited, library).Report;
                foreach (var kind in report.Kinds.Where(k => Spyro2Spyro1Catalog.HoldsGems(k.Role)))
                    hosts.Add(kind.Class, kind.HostClass);
                int guestValue = data.Objects.Where(o => hosts.ContainsKey(o.Class)).Sum(o => (o with { Class = hosts[o.Class] }).Gems);
                Check(guestValue == report.Gems, $"{level.Name}: read {guestValue} gems in imported holders from the built game");
            }
            int gems = data.Objects.Sum(o => hosts.TryGetValue(o.Class, out int host) ? (o with { Class = host }).Gems : o.Gems);
            int wanted = was.Objects.Sum(o => o.Gems);
            total += gems; release += wanted;
            if (record.Made.FirstOrDefault(m => m.LevelId == level.Index) is { Made: true } m)
            {
                Say($"  built {level.Name}: {data.Collision.Count} collision triangles, gems {gems} (the game's own {wanted}), start {data.Start.X:0},{data.Start.Y:0},{data.Start.Z:0}");
                Check(clear || gems == wanted, $"built {level.Name}: its gems add up as the game's own");
                if (m.BranchRetryOf != 0)
                {
                    var sites = window.Spyro2EditsForTesting.Find(level.Index)?.NewGround?.RewardSites;
                    var tips = Spyro2ScatterFloor.From(data).Survey(data.Start, requireReturn: true).BranchCoverage(sites);
                    Check(tips.Reached > 0 && tips.Total - tips.Reached == m.UnverifiedBranchEnds,
                        $"built {level.Name} verifies the retry's {tips.Reached} of {tips.Total} branch ends");
                }
                if (window.Spyro2EditsForTesting.Find(level.Index)?.NewGround?.CheckCompletion == true)
                    Check(Spyro2Scatter.ArrivalConflict(source, data) == null,
                        $"built {level.Name}: final enemy positions leave the arrival clear");
            }
        }
        var glimmer = Spyro2Levels.All[1];
        if (Spyro2GlimmerHunt.Active(glimmer, window.Spyro2EditsForTesting.Find(1)) is { } activeHunt)
        {
            byte[] entry = made.WadEntry(glimmer.DataEntry);
            var actors = Spyro2LevelData.Parse(glimmer, entry).Objects;
            var (at, length) = Spyro2LevelData.Subfile(entry, glimmer.Name)[3];
            byte[] logic = entry.AsSpan(at, length).ToArray();
            int Read(int offset) => System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(logic.AsSpan(offset));
            int route = Read((int)actors[Spyro2GlimmerHunt.Guide].PropertiesOffset + 0x30);
            Check((Read(route) & 0xFFFF) == 71 && activeHunt.Waypoints.Select((point, i) =>
            {
                int firstWord = route + 12 + i * 16;
                return Spyro2LevelWriter.World(point, glimmer.Name) == (Read(firstWord), Read(firstWord + 4), Read(firstWord + 8));
            }).All(v => v), "Glimmer: Create BIN writes all 71 fitted waypoints into Bounsa's native route");
            Check(activeHunt.Actors.All(pair => actors[pair.Key].WorldPosition == Spyro2LevelWriter.World(pair.Value, glimmer.Name)),
                "Glimmer: Create BIN keeps Bounsa and all six native lizards and burrows in their fitted places");
            Check(!actors.Any(o => !o.Removed && o.Class == Spyro2ObjectImport.OrbGiver && (Read((int)o.PropertiesOffset + 16) >> 16) == 0),
                "Glimmer: the native lizard hunt has no duplicate free-standing orb");
            var changed = Spyro2Edits.FromJson(window.Spyro2EditsForTesting.ToJson()).Find(1)!;
            changed.Remove(Spyro2GlimmerHunt.Guide);
            Check(Spyro2Rewards.NativeTasks(glimmer, changed).Count == 0 &&
                Spyro.Editor.Core.Logic.Spyro2GameLogic.ToPlace(glimmer, carried: Spyro2Rewards.NativeTasks(glimmer, changed)).Contains("glimmer.orb1"),
                "Glimmer: removing Bounsa invalidates the saved route and makes the hunt orb eligible for replacement");
        }
        var shady = Spyro2Levels.All[Spyro2LampChase.Level];
        if (Spyro2LampChase.Active(shady, window.Spyro2EditsForTesting.Find(shady.Index)) is { } lamps)
        {
            var entry = made.WadEntry(shady.DataEntry);
            var stock = original.WadEntry(shady.DataEntry);
            var actors = Spyro2LevelData.Parse(shady, entry).Objects;
            var stockActors = Spyro2LevelData.Parse(shady, stock).Objects;
            var (offset, _) = Spyro2LevelData.Subfile(entry, shady.Name)[3];
            var (oldOffset, _) = Spyro2LevelData.Subfile(stock, shady.Name)[3];
            int Read(int i) => System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(entry.AsSpan(offset + i));
            int Old(int i) => System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(stock.AsSpan(oldOffset + i));
            bool Present(int i, Vector3f at) => !actors[i].Removed && actors[i].Class == stockActors[i].Class &&
                actors[i].WorldPosition == Spyro2LevelWriter.World(at, shady.Name);
            Check(Present(Spyro2LampChase.Bruno, lamps.Bruno) && lamps.Thieves.All(r => Present(r.Index, r.At)),
                "Shady Oasis keeps Bruno and all three lamp thieves on their fitted ground");
            foreach (var thief in lamps.Thieves)
            {
                bool Path(int pointer, IReadOnlyList<Vector3f> fitted)
                {
                    int a = Old((int)stockActors[thief.Index].PropertiesOffset + pointer);
                    int b = Read((int)actors[thief.Index].PropertiesOffset + pointer);
                    if ((Old(a) & 65535) != fitted.Count || Old(a) != Read(b) || Old(a + 4) != Read(b + 4) || Old(a + 8) != Read(b + 8)) return false;
                    for (int k = 0; k < fitted.Count; k++)
                    {
                        int node = b + 12 + k * 16;
                        if (Spyro2LevelWriter.World(fitted[k], shady.Name) != (Read(node), Read(node + 4), Read(node + 8)) ||
                            Read(node + 12) != Old(a + 24 + k * 16)) return false;
                    }
                    return true;
                }
                Check(Path(0, thief.Run) && Path(20, thief.Return),
                    $"Shady Oasis thief {thief.Index} keeps both path headers, all movement flags and every fitted waypoint");
            }
            Check(!actors.Any(o => !o.Removed && o.Class == Spyro2ObjectImport.OrbGiver && (Read((int)o.PropertiesOffset + 16) >> 16) == 0),
                "Bruno's orb has no second copy on the ground");
            var saved = window.Spyro2EditsForTesting.ToJson();
            foreach (int id in lamps.Thieves.Select(t => t.Index).Append(Spyro2LampChase.Bruno))
            {
                var changed = Spyro2Edits.FromJson(saved).Find(shady.Index)!;
                Check(Spyro2Rewards.NativeTasks(shady, changed).Contains("shadyoasis.orb1"), "Saving keeps the lamp hunt");
                changed.Remove(id);
                Check(Spyro.Editor.Core.Logic.Spyro2GameLogic.ToPlace(shady, carried: Spyro2Rewards.NativeTasks(shady, changed))
                    .Contains("shadyoasis.orb1"), $"Removing actor {id} reopens the lamp reward");
            }
            Say($"Shady Oasis verified {lamps.Thieves.Sum(t => t.Run.Length + t.Return.Length)} lamp waypoints and movement flags in the disc.");
        }
        Say($"the built game's gems: {total:N0} (the game's own {release:N0})");
        Check(clear || total == release, "the whole game's gems add up as the game's own");
        Objectives(window, outFolder, Say, Check);
        File.WriteAllLines(Path.Combine(outFolder, "spyro2-random-game.log"), log);
        window.Close(); Pump();
        Console.WriteLine($"SPYRO2_RANDOM_GAME_LAB_OK checks={checks}");
    }

    /// <summary>The new objectives in the editor: the first made level that has some, opened; who asks and what is lost stand in the
    /// list and the view with their words; one is moved, a lost animal and a whole objective are taken out, and all is put back.</summary>
    private static void Objectives(MainWindow window, string outFolder, Action<string> say, Action<bool, string> check)
    {
        var level = Spyro2Levels.All.FirstOrDefault(l => window.Spyro2EditsForTesting.Find(l.Index)?.Tasks is { Count: > 0 });
        if (level == null) return;
        var source = Spyro2TabLabCases.Get<ISpyro2Source>(window, "_spyro2Source");
        var open = window.OpenSpyro2LevelAsync(source.Levels.First(l => l.Index == level.Index));
        Spyro2TabLabCases.Wait(() => open.IsCompleted && window.Spyro2LevelForTesting?.Index == level.Index, 600);
        Spyro2TabLabCases.Wait(() => window.Spyro2IconsPendingForTesting == 0, 300);
        var edits = window.Spyro2EditsForTesting.Find(level.Index)!;
        string before = window.Spyro2EditsForTesting.ToJson();
        var view = Spyro2TabLabCases.Get<EditorViewport>(window, "_spyro2Viewport");
        List<Spyro2ObjectRow> Rows() => [.. window.Spyro2RowsForTesting.Where(r => r.Task != null)];
        void Shot(string name, Spyro2ObjectRow row)
        {
            if (view.Mobys.FirstOrDefault(m => m.Index == row.Index) is { } marker) { view.FocusMobys([marker]); view.SelectMoby(marker, true); }
            for (int i = 0; i < 6; i++) { Spyro2TabLabCases.Pump(); System.Threading.Thread.Sleep(60); }
            using var picture = window.CaptureRenderedFrame(); picture?.Save(Path.Combine(outFolder, $"spyro2-objective-{name}.png"));
        }
        check(Rows().Count == edits.Tasks!.Sum(t => 1 + (t.Friend != null ? 1 : 0) + (t.Places?.Count ?? 0)), $"{level.Name}: everybody of the new objectives is in the list");
        check(Rows().Where(r => r.TaskPart == 0).All(r => r.Name.Contains("asks to")), $"{level.Name}: the list says what each asks for");
        foreach (var asks in Rows().Where(r => r.TaskPart == 0)) { say($"  {level.Name}: {asks.Name}"); Shot($"{level.Index}-{asks.Task!.Kind}".ToLowerInvariant(), asks); }

        var who = Rows().First(r => r.TaskPart == 0); var task = who.Task!; var at = task.Position; int heading = task.Heading;
        window.MoveSpyro2Object(view.Mobys.First(m => m.Index == who.Index), 10, 0, 0);
        check(MathF.Abs(task.Position.X - at.X - 10) < 0.01f, $"{level.Name}: who asks can be moved");
        window.TurnSpyro2Object(view.Mobys.First(m => m.Index == who.Index), heading + 32 & 0xFF);
        check(task.Heading == (heading + 32 & 0xFF), $"{level.Name}: and turned");
        if (Rows().FirstOrDefault(r => r.TaskPart >= 2) is { } lost)
        {
            int need = lost.Task!.Need, places = lost.Task.Places!.Count; Shot($"{level.Index}-lost", lost);
            window.RemoveSpyro2Object(lost);
            check(lost.Task.Places.Count == places - 1 && lost.Task.Need == Math.Min(need, places - 1), $"{level.Name}: with a lost animal taken out one fewer is asked for");
        }
        int count = edits.Tasks.Count;
        window.RemoveSpyro2Object(Rows().First(r => r.Task == task && r.TaskPart == 0));
        check((edits.Tasks?.Count ?? 0) == count - 1 && Spyro2Rewards.OrbLying(edits, task.Orb) != null, $"{level.Name}: with the person taken out the orb lies there to be picked up");
        window.Spyro2EditsForTesting.For(level).Tasks = Spyro2Edits.FromJson(before).Find(level.Index)!.Tasks;
        check(Spyro2Edits.FromJson(before).ToJson() == before, "the new objectives are saved and read back unchanged");
    }

    /// <summary>The game made through the Random Game window as a user makes it: <paramref name="ticks"/> "defaults" (the window
    /// as it opens) or "all" (fly-ins, power-ups, the extra homeworld, lakes ticked too; SPYRO2_RG_DRAGONS / SPYRO2_RG_EGGS other
    /// games' collectibles), the seed typed, Make Game; then Create BIN as the user presses it (the grounding notice answered
    /// Fix It, nothing left out). Prints RESULT BUILT or RESULT REFUSED with what stopped it. SPYRO2_RG_YOTD: the Year of the
    /// Dragon disc (its looks and songs).</summary>
    private static void RunWindow(string outFolder, string spyro2Disc, string spyro1Disc, long seed, string ticks)
    {
        Directory.CreateDirectory(outFolder);
        string root = Directory.CreateTempSubdirectory("spyro2-random-game-").FullName;
        File.Copy(Path.Combine(Environment.CurrentDirectory, "spyro-level-catalog.json"), Path.Combine(root, "spyro-level-catalog.json"));
        var log = new List<string>();
        void Say(string line) { Console.WriteLine(line); log.Add(line); }
        Say($"project {root}");
        Environment.CurrentDirectory = root;
        Environment.SetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE", root);
        Environment.SetEnvironmentVariable("SPYRO_EDITOR_RELEASE", "1");
        if (Environment.GetEnvironmentVariable("SPYRO2_RG_YOTD") is { Length: > 0 } yotd)
            Spyro.Editor.Core.Music.YearOfTheDragonDiscLocator.Configure(new Spyro.Editor.Core.Workspace.EditorWorkspace(root), yotd);
        var window = new MainWindow();
        window.Show(); Pump();
        ((TextBox)typeof(MainWindow).GetField("_discImagePathBox", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(window)!).Text = spyro1Disc;
        Find<Button>(window, "GameTabSpyro2").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
        MainWindow.Spyro2DiscPickerForTesting = () => { Spyro2DiscLocator.Configure(new Spyro.Editor.Core.Workspace.EditorWorkspace(root), spyro2Disc); return Task.CompletedTask; };
        var menu = Find<Button>(window, "Spyro2Menu");
        ((MenuFlyout)menu.Flyout!).Items.OfType<MenuItem>().Single(i => (i.Header as string) == "Open Game…").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)); Pump();
        Find<Button>(window, "Spyro2NavigatorLevel_1").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Wait(() => window.Spyro2LevelForTesting?.Index == 1, 300);
        MainWindow.Spyro2NoticeAnswerForTesting = (heading, text, _) => { Say($"notice {heading}: {text}"); return 0; };
        var clock = System.Diagnostics.Stopwatch.StartNew();
        MainWindow.OfferPlacesForTesting = Environment.GetEnvironmentVariable("RANDOM_PLACES") is { Length: > 0 };
        var task = window.Spyro2RandomGameAsync();
        Wait(() => window.OwnedWindows.Any(w => w.Name == "Spyro2RandomGameDialog"), 60);
        var dialog = window.OwnedWindows.First(w => w.Name == "Spyro2RandomGameDialog"); Pump(); Pump();
        Find<TextBox>(dialog, "Spyro2RandomGameSeed").Text = seed.ToString(); Pump();
        // RANDOM_PLACES=many|some: chosen in the window itself.
        if (Enum.TryParse<PlacesMix>(Environment.GetEnvironmentVariable("RANDOM_PLACES"), true, out var places))
        {
            var choice = Find<ComboBox>(dialog, "Spyro2RandomGamePlaces"); choice.SelectedIndex = Array.FindIndex(MainWindow.PlaceChoices, c => c.Places == places); Pump();
            Say($"places from the games: {choice.SelectedItem}");
        }
        if (ticks == "all")
        {
            foreach (var name in new[] { "Spyro2RandomGameEverything", "Spyro2RandomGameHomeworlds", "Spyro2RandomGameFill", "Spyro2RandomGameFlyIn", "Spyro2RandomGamePowers", "Spyro2RandomGameExtraHomeworld", "Spyro2RandomGameSwim" })
            {
                // SPYRO2_RG_SWIM_TICK=0: the lakes box left as it opens (the showcase's games).
                if (name == "Spyro2RandomGameSwim" && Environment.GetEnvironmentVariable("SPYRO2_RG_SWIM_TICK") == "0") continue;
                // SPYRO2_RG_UNTICK=FlyIn,Powers,...: those boxes left as the window opens (to tell which choice does what).
                if ((Environment.GetEnvironmentVariable("SPYRO2_RG_UNTICK") ?? "").Split(',').Contains(name["Spyro2RandomGame".Length..])) continue;
                Find<CheckBox>(dialog, name).IsChecked = true; Pump();
            }
            // SPYRO2_RG_SONGS=1: Brand-new songs ticked too.
            if (Environment.GetEnvironmentVariable("SPYRO2_RG_SONGS") == "1") { Find<CheckBox>(dialog, "Spyro2RandomGameNewSongs").IsChecked = true; Pump(); }
            Find<TextBox>(dialog, "Spyro2RandomGameDragons").Text = Environment.GetEnvironmentVariable("SPYRO2_RG_DRAGONS") ?? "0";
            Find<TextBox>(dialog, "Spyro2RandomGameEggs").Text = Environment.GetEnvironmentVariable("SPYRO2_RG_EGGS") ?? "0";
            Pump();
        }
        // SPYRO2_RG_TICK=Powers,...: those boxes ticked besides the ones the window opens with.
        foreach (string name in (Environment.GetEnvironmentVariable("SPYRO2_RG_TICK") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            Find<CheckBox>(dialog, "Spyro2RandomGame" + name).IsChecked = true; Pump();
        }
        Say("ticked: " + string.Join(", ", dialog.GetLogicalDescendants().OfType<CheckBox>().Where(b => b.Name?.StartsWith("Spyro2RandomGame", StringComparison.Ordinal) == true && !b.Name.StartsWith("Spyro2RandomGameLevel", StringComparison.Ordinal) && b.IsChecked != false).Select(b => b.Name![16..])));
        Find<Button>(dialog, "Spyro2RandomGameMake").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Wait(() => task.IsCompleted, 3 * 3600);
        task.GetAwaiter().GetResult();
        Say($"random game ({clock.Elapsed.TotalMinutes:0.0} min): {Status(window)}");
        if (window.LastSpyro2RandomGameForTesting is { } record)
            foreach (var m in record.Made.OrderBy(m => m.LevelId))
                Say($"  {m.Place}: {(m.Made ? $"{m.Name} seed {m.Seed} {m.Size}, gems {m.Treasure}/{m.TreasureWanted}" : "its own ground")}{(m.Notes.Count > 0 ? " · " + string.Join(" ", m.Notes) : "")}");
        string games = Path.Combine(root, "made-games"); Directory.CreateDirectory(games);
        MainWindow.Spyro2OutputFolderForTesting = games;
        List<string> problems = [];
        MainWindow.Spyro2ProblemsForTesting = p => problems.AddRange(p);
        MainWindow.GroundingAnswerForTesting = (text, _) => { Say("grounding notice: " + text.Replace('\n', ' ')); return 0; };
        MainWindow.LeaveOutAnswerForTesting = _ => false;
        clock.Restart();
        var build = window.CreateSpyro2BinAsync(); Wait(() => build.IsCompleted, 3600);
        Say($"Create BIN ({clock.Elapsed.TotalMinutes:0.0} min): {Status(window)}");
        File.WriteAllText(Path.Combine(outFolder, "spyro2-random-game-edits.json"), window.Spyro2EditsForTesting.ToJson());
        if (window.LastSpyro2RandomGameForTesting is { } made) File.WriteAllText(Path.Combine(outFolder, "random-game-spyro2.json"), made.ToJson());
        if (window.Spyro2LastCueForTesting is { } cue && File.Exists(cue) && problems.Count == 0)
        {
            Say($"RESULT seed={seed} {ticks} BUILT");
            string bin = Path.ChangeExtension(cue, ".bin");
            if (Environment.GetEnvironmentVariable("SPYRO2_RG_KEEP") == "1")
            {
                string target = Path.Combine(outFolder, "spyro2-random-game.bin");
                File.Move(bin, target, overwrite: true);
                File.WriteAllText(Path.ChangeExtension(target, ".cue"), "FILE \"spyro2-random-game.bin\" BINARY\n  TRACK 01 MODE2/2352\n    INDEX 01 00:00:00\n");
            }
            else { File.Delete(bin); File.Delete(cue); }
        }
        else Say($"RESULT seed={seed} {ticks} REFUSED: " + (problems.Count > 0 ? string.Join(" | ", problems) : Status(window)));
        File.WriteAllLines(Path.Combine(outFolder, "spyro2-random-game.log"), log);
        MainWindow.Spyro2ProblemsForTesting = null; MainWindow.GroundingAnswerForTesting = null; MainWindow.LeaveOutAnswerForTesting = null; MainWindow.Spyro2NoticeAnswerForTesting = null;
        window.Close(); Pump();
        // The project stays for Fix It labs (SPYRO2_RG_KEEP_PROJECT=1); else it goes.
        if (Environment.GetEnvironmentVariable("SPYRO2_RG_KEEP_PROJECT") != "1") try { Directory.Delete(root, true); } catch (IOException) { }
        Console.WriteLine("SPYRO2_RANDOM_GAME_WINDOW_LAB_DONE");
    }

    /// <summary>Create BIN on <paramref name="root"/> (a project holding a Spyro 2 Random Game, opened as it is): what stops it,
    /// Fix It For Me pressed when offered (SPYRO2_RG_FIXIT_ANSWER=0: not), and whether the game is then made (RESULT
    /// BUILT / REFUSED).</summary>
    private static void RunFixIt(string outFolder, string spyro2Disc, string spyro1Disc, string root)
    {
        Directory.CreateDirectory(outFolder);
        var log = new List<string>();
        void Say(string line) { Console.WriteLine(line); log.Add(line); }
        Say($"project {root}");
        Environment.CurrentDirectory = root;
        Environment.SetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE", root);
        Environment.SetEnvironmentVariable("SPYRO_EDITOR_RELEASE", "1");
        var window = new MainWindow();
        window.Show(); Pump();
        ((TextBox)typeof(MainWindow).GetField("_discImagePathBox", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(window)!).Text = spyro1Disc;
        Find<Button>(window, "GameTabSpyro2").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
        MainWindow.Spyro2DiscPickerForTesting = () => { Spyro2DiscLocator.Configure(new Spyro.Editor.Core.Workspace.EditorWorkspace(root), spyro2Disc); return Task.CompletedTask; };
        var menu = Find<Button>(window, "Spyro2Menu");
        ((MenuFlyout)menu.Flyout!).Items.OfType<MenuItem>().Single(i => (i.Header as string) == "Open Game…").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)); Pump();
        Find<Button>(window, "Spyro2NavigatorLevel_1").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Wait(() => window.Spyro2LevelForTesting?.Index == 1, 300);
        string games = Path.Combine(root, "made-games"); Directory.CreateDirectory(games);
        MainWindow.Spyro2OutputFolderForTesting = games;
        List<string> problems = [];
        int offered = 0;
        MainWindow.Spyro2NoticeAnswerForTesting = (heading, text, _) => { Say($"notice {heading}: {text}"); return 0; };
        MainWindow.Spyro2ProblemsForTesting = p => { Say("Create BIN stopped: " + string.Join(" | ", p)); problems.Clear(); problems.AddRange(p); };
        MainWindow.Spyro2FixItAnswerForTesting = p => { offered++; Say("Fix It For Me offered"); return Environment.GetEnvironmentVariable("SPYRO2_RG_FIXIT_ANSWER") != "0"; };
        MainWindow.GroundingAnswerForTesting = (text, _) => { Say("grounding notice: " + text.Replace('\n', ' ')); return 0; };
        MainWindow.LeaveOutAnswerForTesting = _ => false;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var build = window.CreateSpyro2BinAsync(); Wait(() => build.IsCompleted, 3600);
        Say($"Create BIN ({clock.Elapsed.TotalMinutes:0.0} min, Fix It offered {offered}): {Status(window)}");
        bool built = window.Spyro2LastCueForTesting is { } cue && File.Exists(cue);
        Say(built ? "RESULT fixit BUILT" : "RESULT fixit REFUSED: " + string.Join(" | ", problems));
        File.WriteAllText(Path.Combine(outFolder, "spyro2-random-game-edits.json"), window.Spyro2EditsForTesting.ToJson());
        if (built && Environment.GetEnvironmentVariable("SPYRO2_RG_KEEP") == "1")
        {
            string target = Path.Combine(outFolder, "spyro2-random-game.bin");
            File.Move(Path.ChangeExtension(window.Spyro2LastCueForTesting!, ".bin"), target, overwrite: true);
            File.WriteAllText(Path.ChangeExtension(target, ".cue"), "FILE \"spyro2-random-game.bin\" BINARY\n  TRACK 01 MODE2/2352\n    INDEX 01 00:00:00\n");
        }
        else if (built) { File.Delete(Path.ChangeExtension(window.Spyro2LastCueForTesting!, ".bin")); File.Delete(window.Spyro2LastCueForTesting!); }
        File.WriteAllLines(Path.Combine(outFolder, "spyro2-fixit.log"), log);
        MainWindow.Spyro2ProblemsForTesting = null; MainWindow.GroundingAnswerForTesting = null; MainWindow.LeaveOutAnswerForTesting = null; MainWindow.Spyro2NoticeAnswerForTesting = null; MainWindow.Spyro2FixItAnswerForTesting = null;
        window.Close(); Pump();
        Console.WriteLine("SPYRO2_RANDOM_GAME_FIXIT_LAB_DONE");
    }

    private static bool Everything => Environment.GetEnvironmentVariable("SPYRO2_RG_EVERYTHING") == "1";
    private static int checks;
    private static void Check(bool ok, string what) { if (!ok) throw new InvalidOperationException(what); checks++; Console.WriteLine("ok   " + what); }
    private static string Status(MainWindow w) => ((TextBlock)typeof(MainWindow).GetField("_spyro2Status", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(w)!).Text ?? "";
    private static void Pump() { for (int i = 0; i < 3; i++) { Dispatcher.UIThread.RunJobs(); Thread.Sleep(5); } }
    private static void Wait(Func<bool> done, int seconds)
    {
        var until = DateTime.UtcNow.AddSeconds(seconds);
        while (!done()) { Dispatcher.UIThread.RunJobs(); Thread.Sleep(10); if (DateTime.UtcNow > until) throw new TimeoutException("Spyro 2 random game lab timed out."); }
        Pump();
    }
    private static T Find<T>(Control root, string name) where T : Control => root.GetLogicalDescendants().OfType<T>().First(c => c.Name == name);
}
