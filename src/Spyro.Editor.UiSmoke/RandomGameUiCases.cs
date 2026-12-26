using System.Reflection;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;
using Avalonia.Headless;
using Avalonia.Input.Platform;
using Spyro.Editor.Core.Universal;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Spyro.Editor.App.Views;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Logic;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Scene;

/// <summary><c>--random-game-ui-only</c>: Create › Random Game… on a throwaway project with no disc (the game's level list
/// only). The real window: its choices, the places (the 17 ordinary levels ticked; homeworlds, bosses' levels and Gnasty's
/// Loot offered; flights and Gnasty's World greyed with why), each kind's whole-game total as the plan has it (80 dragons,
/// 12 eggs, 12,000 treasure, 100% and 120% with Gnasty's Loot), the same seed making the same plan as the planner's,
/// another seed another, the totals following the ticks and the other games' collectibles, Make refused without the disc
/// (and said), a game made before offering one of its levels again. Nothing is made and no disc is opened.</summary>
internal static class RandomGameUiCases
{
    internal static void Run()
    {
        int checks = 0;
        void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); checks++; }
        string root = Directory.CreateTempSubdirectory("spyro-random-game-ui-").FullName;
        string previousDir = Environment.CurrentDirectory;
        string? workspace = Environment.GetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE"), release = Environment.GetEnvironmentVariable("SPYRO_EDITOR_RELEASE");
        var catalog = LevelCatalog.Load(FindCatalogFolder());
        if (catalog.Levels.Count != 35) throw new InvalidOperationException("The game's level list was not found next to the test.");
        File.WriteAllText(Path.Combine(root, "spyro-level-catalog.json"), "{\"levels\":[]}");
        MainWindow? window = null;
        try
        {
            Environment.CurrentDirectory = root; Environment.SetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE", root); Environment.SetEnvironmentVariable("SPYRO_EDITOR_RELEASE", "1");
            window = new MainWindow(); window.Show(); Pump();
            Set(window, "_retailCatalog", catalog); Set(window, "_catalog", catalog); Set(window, "_currentLevel", catalog.FindByKey("artisans"));

            var fleet = new RandomGameMade { Made = true, Place = "Lost Fleet", DragonsWanted = 1, OrbsWanted = 1 };
            var ice = new RandomGameMade { Made = true, Place = "Icy Peak", DragonsWanted = 1, Dragons = 2 };
            var splitReview = MainWindow.ReviewDistribution([fleet, ice]);
            Check(!splitReview[0].Complete && splitReview[0].OrbsWanted == 1 && splitReview[0].DragonsWanted == 0 &&
                splitReview[0].Notes.Any(n => n.Contains("Icy Peak")) && splitReview[1].Complete &&
                fleet.DragonsWanted == 1 && fleet.Notes.Count == 0, "A redistributed dragon preserves the initial split and a real orb warning");
            Check(!WaitLimit.IsOver(30, WaitLimit.Longest, 31, 5) && !WaitLimit.IsOver(30, WaitLimit.Longest, 29, 40) &&
                WaitLimit.IsOver(30, WaitLimit.Longest, 31, 31) && WaitLimit.IsOver(30, WaitLimit.Longest, 301, 5),
                "a wait lasts longer only while the test gets little processor time, and never past five minutes");
            Check(MainWindow.ReviewDistribution([fleet with { Orbs = 1 }, ice]).All(m => m.Complete) &&
                !MainWindow.ReviewDistribution([fleet with { Orbs = 1 }, ice with { Made = false }])[0].Complete,
                "Only successful levels can take the campaign's extra collectibles");

            var huntOrb = new MainWindow.Spyro2RewardRow(0, "Summer Forest", "summerforest.orb1", "Hunter’s challenge",
                "Glide lesson", false, "raised ledge", 0, 0, 0);
            var homes = window.ReviewRandomGameAsync(SceneryGame.Spyro2, "Random Game", "Summer Forest",
                [new() { LevelId = 0, Place = "Summer Forest", Made = true }], "", replacements: [huntOrb, huntOrb]);
            Pump(4);
            var homeReview = window.OwnedWindows.Single();
            Find<ComboBox>(homeReview, "ReviewActivityFilter").SelectedIndex = 2; Pump(3);
            Check(Find<TextBlock>(homeReview, "ReviewActivity0").Text == "Task pickups · 1 orb" &&
                Find<TextBlock>(homeReview, "ReviewCount").Text == "1 of 1 levels", "Homeworld missions count once by reward ID");
            homeReview.Close(); Pump(3);
            Check(homes.IsCompletedSuccessfully && !homes.Result, "Reviewing homeworld tasks leaves the campaign unchanged");

            var paths = window.ReviewRandomGameAsync(SceneryGame.Spyro2, "Random Game", "Two stages",
                [new() { LevelId = 4, Place = "Hurricos", Made = true, Treasure = 400, TreasureWanted = 400,
                    UnverifiedBranchEnds = 2, Notes = ["Check the remaining paths in game."] },
                 new() { LevelId = 6, Place = "Aquaria Towers", Made = true }], "");
            Pump(4);
            var pathReview = window.OwnedWindows.Single();
            var pathFilter = Find<CheckBox>(pathReview, "ReviewProblems");
            Check(pathFilter.IsVisible && Find<TextBlock>(pathReview, "ReviewNote4").IsVisible &&
                Find<Button>(pathReview, "Spyro2RandomGameCreateBin").IsEnabled,
                "unverified side paths stay visible beside balanced treasure without blocking export");
            pathFilter.IsChecked = true; Pump(3);
            Check(Find<TextBlock>(pathReview, "ReviewCount").Text == "1 of 2 levels" &&
                pathReview.GetLogicalDescendants().OfType<TextBlock>().Any(t => t.Text?.Contains("Check 2 side paths") == true),
                "Check levels isolates the stage with unverified paths");
            pathReview.Close(); Pump(3);
            Check(paths.IsCompletedSuccessfully && !paths.Result, "checking paths leaves the game unchanged");

            // A long campaign should still have searchable details and an accessible export button.
            foreach (var host in Enum.GetValues<SceneryGame>())
            {
                bool allowed = host != SceneryGame.Spyro2;
                var chosen = new RandomSources(SourceGames.Spyro2, SourceGames.Spyro3, SourceGames.Spyro3,
                    SourceGames.Spyro1 | SourceGames.Spyro3, SourceGames.All, SourceGames.All, SourceGames.All,
                    BonusAssets.DragonflyEggs | BonusAssets.Signs) { EggsPerLevel = 3 };
                var review = window.ReviewRandomGameAsync(host, "Random Game", "Two stages, 600 gems",
                    [new() { LevelId = 16, Place = "Shady Oasis", Name = "RED CANYON", Seed = 777, Size = LevelSize.Medium, Made = true,
                        Treasure = 400, TreasureWanted = 400, Thieves = 2, Notes = ["Recover the three brass lamps for Bruno."] },
                     new() { LevelId = 1, Place = "Glimmer", Name = "MOSSY CAVES", Made = true, Treasure = 195, TreasureWanted = 200, Notes = ["Check the last basket."] }],
                    "Use Random Game to remake one level.", canBuild: allowed, music: ["Glimmer plays its own music."],
                    tasks: ["Bamboo Terrace keeps the thief's egg on the ground."], campaignSeed: 4242,
                    settings: new(LevelDifficulty.Medium, null, true, false, chosen));
                Pump(4);
                var reportWindow = window.OwnedWindows.Single();
                var query = Find<TextBox>(reportWindow, "ReviewSearch");
                var results = Find<TextBlock>(reportWindow, "ReviewCount");
                var export = reportWindow.GetLogicalDescendants().OfType<Button>().Single(b => b.Name?.EndsWith("RandomGameCreateBin") == true);
                Check(export.IsEnabled == allowed && results.Text == "2 levels", $"{host} opens every stage and respects export checks");
                var levelNote = Find<TextBlock>(reportWindow, "ReviewNote16");
                var detail = Find<CheckBox>(reportWindow, "ReviewDetails");
                var attention = Find<CheckBox>(reportWindow, "ReviewProblems");
                Check(Find<Button>(reportWindow, "ReviewCopySeed").Content?.ToString()?.Contains("4242") == true &&
                    Find<TextBlock>(reportWindow, "ReviewNote1").IsVisible && levelNote.IsVisible == !allowed,
                    $"{host} separates the whole game's seed from level seeds and keeps warnings visible");
                var choices = Find<Expander>(reportWindow, "ReviewSettings");
                choices.IsExpanded = true; Pump(3);
                string? description = Find<TextBlock>(reportWindow, "ReviewChoices").Text;
                Check(description != null && description.Contains("Loose gems · Spyro 2") &&
                    description.Contains("Objects & scenery, Enemies · Spyro 3") && description.Contains("Music · Spyro 1 + Spyro 3") &&
                    description.Contains("3 dragonfly eggs per level, Japanese signs") && description.Contains("Fit encounters") &&
                    description.Contains("Swimming · Off") && !description.Contains("Chaos") && export.IsEnabled == allowed,
                    $"{host} reviews each selected source and requested hunt without changing export readiness");
                if (host == SceneryGame.SpyroTheDragon && Environment.GetEnvironmentVariable("SPYRO_CAPTURE_PREVIEWS") is { Length: > 0 } settingsFolder)
                {
                    Directory.CreateDirectory(settingsFolder);
                    using var shot = reportWindow.CaptureRenderedFrame();
                    shot?.Save(Path.Combine(settingsFolder, "Settings.png"));
                }
                choices.IsExpanded = false; Pump(2);
                var stageCopy = Find<Button>(reportWindow, "ReviewLevelSeed16");
                Check(stageCopy.Content?.ToString()?.Contains("777") == true && stageCopy.Bounds.Width > 0 &&
                    !reportWindow.GetLogicalDescendants().OfType<Button>().Any(b => b.Name == "ReviewLevelSeed1"),
                    $"{host} offers a copy button only for a real stage seed");
                query.Text = "medium 777"; Pump(3);
                Check(results.Text == "1 of 2 levels", $"{host} can find the actual built size and stage seed");
                var copyAll = Find<Button>(reportWindow, "ReviewCopyReport");
                Click(copyAll); Pump(4);
                string? copied;
                if (reportWindow.OwnedWindows.FirstOrDefault() is { } fallback)
                {
                    copied = Find<TextBox>(fallback, "ReviewReportText").Text;
                    fallback.Close(); Pump(3);
                }
                else copied = reportWindow.Clipboard?.TryGetTextAsync().GetAwaiter().GetResult();
                Check(copied != null && copied.Contains("Game seed 4242") && copied.Contains(description!) && copied.Contains("Level seed 777") &&
                    copied.Contains("Check · Glimmer") && copied.Contains("195/200") && copied.Contains("brass lamps") &&
                    copied.Contains("Glimmer plays its own music.") && copied.Contains("Bamboo Terrace") &&
                    copied.Contains("Export blocked") == !allowed && export.IsEnabled == allowed && results.Text == "1 of 2 levels",
                    $"{host} copies the whole review, including hidden levels, notes and export warnings, preserving the filter");
                Click(Find<Button>(reportWindow, "ReviewClear")); Pump(3);
                if (host == SceneryGame.SpyroTheDragon && Environment.GetEnvironmentVariable("SPYRO_CAPTURE_PREVIEWS") is { Length: > 0 } reviewFolder)
                {
                    Directory.CreateDirectory(reviewFolder);
                    using var shot = reportWindow.CaptureRenderedFrame();
                    shot?.Save(Path.Combine(reviewFolder, "Review.png"));
                }
                Click(stageCopy); Pump(3);
                Check(stageCopy.Content?.ToString()?.Contains("Copied level seed") == true ||
                    stageCopy.Content is SelectableTextBlock { Text: "777" },
                    $"{host} copies the level seed or exposes the number for manual copying");
                var activity = Find<ComboBox>(reportWindow, "ReviewActivityFilter");
                if (host == SceneryGame.SpyroTheDragon)
                {
                    activity.SelectedIndex = 1; Pump(3);
                    Check(activity.IsVisible && results.Text == "1 of 2 levels" && Find<TextBlock>(reportWindow, "ReviewActivity16").Text == "2 egg thieves",
                        "Challenge filter shows the two thieves on one level");
                    query.Text = "Glimmer"; Pump(3);
                    Check(Find<TextBlock>(reportWindow, "ReviewEmpty").IsVisible, "Activity filter intersects with search");
                    Click(Find<Button>(reportWindow, "ReviewClear"));
                    Check(activity.SelectedIndex == 0 && results.Text == "2 levels", "Clear resets activity and search");
                }
                else Check(!activity.IsVisible, $"{host} hides an empty activity filter");
                detail.IsChecked = true; Pump(3);
                Check(levelNote.IsVisible, $"{host} can expand the placement notes");
                detail.IsChecked = false; attention.IsChecked = true; Pump(3);
                Check(results.Text == "1 of 2 levels" && export.IsEnabled == allowed, $"{host} filters only levels with missing totals");
                query.Text = "Bruno"; Pump(3);
                Check(Find<TextBlock>(reportWindow, "ReviewEmpty").IsVisible, $"{host} combines the two filters");
                Click(Find<Button>(reportWindow, "ReviewClear"));
                Check(attention.IsChecked == false && results.Text == "2 levels", $"{host} clears both filters together");
                query.Text = "brUNO  777 canyon"; Pump(3);
                Check(levelNote.IsVisible, $"{host} reveals matches in collapsed notes");
                Check(results.Text == "1 of 2 levels" && !Find<StackPanel>(reportWindow, "YotdRandomGameTaskEggs").IsVisible, $"{host} matches tasks, names and seeds together");
                query.Text = "Bamboo"; Pump(3);
                Check(results.Text == "0 of 2 levels   ·   1 note" && Find<StackPanel>(reportWindow, "YotdRandomGameTaskEggs").IsVisible, $"{host} searches converted tasks");
                query.Text = "unknown-place"; Pump(3);
                Check(Find<TextBlock>(reportWindow, "ReviewEmpty").IsVisible, $"{host} explains an empty search");
                Click(Find<Button>(reportWindow, "ReviewClear"));
                Check(results.Text == "2 levels" && !Find<TextBlock>(reportWindow, "ReviewEmpty").IsVisible, $"{host} restores all details");
                if (allowed) Click(export); else { reportWindow.Close(); Pump(3); }
                Check(review.IsCompletedSuccessfully && review.Result == allowed, $"{host} closes with the correct build choice");
            }
            // Create › Random Game… is a command (the Create menu and the command search).
            var create = (Array)Invoke(window, "CreateActions")!;
            var labels = create.Cast<object>().Select(a => a.GetType().GetProperty("Label")!.GetValue(a)?.ToString()).ToList();
            Check(labels.Contains("Random Game…") && labels.IndexOf("Random Game…") == labels.IndexOf("Random Homeworld…") + 1, "Create has Random Game… after Random Homeworld…");

            // Exercise the same source picker used by all six dialogs, with all three donors enabled.
            foreach (var host in Enum.GetValues<SceneryGame>())
            {
                var panel = new StackPanel();
                var preset = new ComboBox();
                var picker = Invoke(window, "AddSourcePicker", panel, "Test", host, null, true, true, true, new Control[] { preset })!;
                RandomSources? Read() => (RandomSources?)picker.GetType().GetProperty("Value")!.GetValue(picker);
                CheckBox Field(string name) => Find<CheckBox>(panel, "Test" + name);
                Check(Read() == null, "simple mode by default");
                bool NewSongs() => (bool)picker.GetType().GetProperty("NewSongs")!.GetValue(picker)!;
                Check(!NewSongs() && Field("NewSongs").Content as string == "Brand-new songs", "brand-new songs are there to tick, without choosing sources");
                Field("Sources").IsChecked = true;
                Field("FromGemsSpyro1").IsChecked = false;
                Field("FromGemsSpyro3").IsChecked = false;
                Field("FromMusicSpyro2").IsChecked = false;
                Field("FromRewardsSpyro2").IsChecked = true;
                foreach (string job in new[] { "Objects", "Enemies" })
                    foreach (string game in new[] { "Spyro1", "Spyro2" }) Field("From" + job + game).IsChecked = false;
                Check(!preset.IsEnabled && Read() is { Gems: SourceGames.Spyro2, Objects: SourceGames.Spyro3, Enemies: SourceGames.Spyro3 } selected
                    && selected.Music == (SourceGames.Spyro1 | SourceGames.Spyro3)
                    && selected.Collectibles == (SourceGames.Spyro2 | RandomSources.Bit(host)), "independent donors and required objectives");
                Field("FromGemsSpyro2").IsChecked = false;
                Check(Read()!.Gems == SourceGames.Spyro2, "at least one game per row");
                var manual = Read();
                Click(Find<Button>(panel, "TestSaveMix"));
                Check(Find<Button>(panel, "TestLoadMix").IsEnabled, "saved mix is available");
                Click(Find<Button>(panel, "TestHostMix"));
                Check(Read() == new RandomSources(RandomSources.Bit(host), RandomSources.Bit(host), RandomSources.Bit(host),
                    RandomSources.Bit(host), RandomSources.Bit(host), RandomSources.Bit(host), RandomSources.Bit(host)), "host-only reset");
                Click(Find<Button>(panel, "TestLoadMix"));
                Check(Read() == manual, "source choices round-trip across a reset");
                var other = new StackPanel();
                var alt = Invoke(window, "AddSourcePicker", other, "Guest", SceneryGame.SpyroTheDragon, null, true, false, false, Array.Empty<Control>())!;
                Find<CheckBox>(other, "GuestSources").IsChecked = true;
                Click(Find<Button>(other, "GuestLoadMix"));
                Check(alt.GetType().GetProperty("Value")!.GetValue(alt) is RandomSources restored &&
                    restored.Gems == SourceGames.Spyro1 && restored.Enemies == SourceGames.Spyro1 &&
                    restored.Music == SourceGames.Spyro1 && restored.Terrain == SourceGames.All &&
                    restored.Collectibles == SourceGames.Spyro1, "another dialog adapts missing discs without losing layout styles");
                Click(Find<Button>(panel, "TestLoadMix"));
                Check(Read() == manual, "adapting a mix keeps the saved sources intact");
                Field("Chaos").IsChecked = true;
                Check(Read() is { Chaos: true, Collectibles: SourceGames.All, Music: SourceGames.All, Gems: SourceGames.All }, "Chaos uses all available games");
                Check(NewSongs() && Read()!.NewSongs, "Chaos brings brand-new songs");
                var count = Find<ComboBox>(panel, "TestEggsPerLevel");
                count.SelectedIndex = 2;
                Check(Read() is { Chaos: true, EggsPerLevel: 3 }, "hunt size can be changed inside Chaos");
                Check(Read()!.ForHost(host, SourceGames.All, BonusAssets.DragonflyEggs).HuntSize == 3, "hunt survives a host change");
                Check(Read()!.ForHost(host, SourceGames.All, BonusAssets.None).HuntSize == 0, "missing disc disables hunt");
                count.SelectedIndex = 0;
                Field("Chaos").IsChecked = false;
                Check(Read() == manual && !NewSongs(), "leaving Chaos restores the hand-picked sources");
                Field("NewSongs").IsChecked = true;
                Check(Read() == manual! with { NewSongs = true }, "brand-new songs go with any mix");
                Field("NewSongs").IsChecked = false;
                Field("Chaos").IsChecked = true;
                Field("Sources").IsChecked = false;
                Check(Read() == null && preset.IsEnabled && Field("Chaos").IsChecked == false, "return to presets");
            }

            var opening = (Task)Invoke(window, "PocketStationAsync")!;
            Wait(() => window.OwnedWindows.Any(w => w.Name == "PocketNursery"), "the PocketStation window");
            var nursery = window.OwnedWindows.First(w => w.Name == "PocketNursery"); Pump(5);
            Check(Find<Button>(nursery, "PocketMap").IsEnabled && Find<Button>(nursery, "PocketResume").IsEnabled,
                "start a dragonfly hunt from a map or resume a previous transfer");
            Check(!Find<Button>(nursery, "PocketImport").IsEnabled && !Find<Button>(nursery, "PocketHatch").IsEffectivelyVisible,
                "no card import without a map and no hatching without a transfer");
            nursery.Close(); Wait(() => opening.IsCompleted, "PocketStation closed");
            opening.GetAwaiter().GetResult();

            // Optional lab fixture: an exported map, a synthetic US save with at least
            // two earned eggs and the Japanese program. Only temporary cards are written.
            if (Environment.GetEnvironmentVariable("SPYRO_NURSERY_TEST_DIR") is { Length: > 0 } test &&
                Environment.GetEnvironmentVariable("RANDOM_GAME_JAPAN") is { Length: > 0 } jp)
            {
                var transfer = PocketStation.Transfer(jp, Path.Combine(test, "hunt.eggs.json"), Path.Combine(test, "test.mcd"));
                Check(transfer.Pending >= 2, "at least two exported egg bits found on the fixture");
                transfer.Hatch(transfer.PendingEggs[0], 123);
                var copy = Path.Combine(root, "nursery.mcd");
                transfer.SaveNew(copy);
                var reopened = PocketStation.Resume(copy);
                var replayTask = (Task)Invoke(window, "ShowNurseryAsync", reopened)!;
                Wait(() => window.OwnedWindows.Any(w => w.Name == "PocketNursery"), "resume transfer");
                var dialogCard = window.OwnedWindows.First(w => w.Name == "PocketNursery");
                var replay = Find<Button>(dialogCard, "PocketReplay1");
                Check(replay.IsEffectivelyVisible && !Find<Button>(dialogCard, "PocketReplay2").IsEffectivelyVisible,
                    "replay appears for occupied slots only");
                int frames = 0;
                Click(replay);
                Check(!Find<Button>(dialogCard, "PocketHatch").IsEffectivelyEnabled, "no overlapping hatches");
                Wait(() =>
                {
                    if (replay.IsEffectivelyEnabled) return true;
                    dialogCard.InvalidateVisual(); Pump(3);
                    using var picture = dialogCard.CaptureRenderedFrame();
                    picture?.Save(Path.Combine(test, $"replay-{frames++:D3}.png"));
                    return false;
                }, "hatch replay");
                var comparison = Path.Combine(root, "replayed.mcd");
                reopened.SaveNew(comparison);
                Check(frames > 0 && File.ReadAllBytes(copy).SequenceEqual(File.ReadAllBytes(comparison)), "UI replay preserves card");
                Click(Find<Button>(dialogCard, "PocketBack"));
                Check(Find<Button>(dialogCard, "PocketMap").IsEffectivelyVisible, "back to transfer selection");
                dialogCard.Close(); Wait(() => replayTask.IsCompleted, "replay closed without unsaved edits");
                replayTask.GetAwaiter().GetResult();
            }

            Check(MainWindow.CampaignProgress.Estimate(TimeSpan.FromMinutes(2), 1, 10) == null &&
                MainWindow.CampaignProgress.Estimate(TimeSpan.FromMinutes(3), 2, 10) == TimeSpan.FromMinutes(15) &&
                MainWindow.CampaignProgress.Estimate(TimeSpan.FromMinutes(7), 10, 10) == null, "The time estimate waits for two levels and excludes final checks");
            foreach (string host in new[] { "", "Spyro2", "Yotd" })
            {
                string control = host + "RandomGame";
                bool hideOnly = host == "Spyro2";
                int stops = 0;
                using var progress = new MainWindow.CampaignProgress(window, host, "Random Game", 6, "Testing progress",
                    true, hideOnly ? null : () => stops++, hideOnly ? () => "Placing rewards" : null);
                var screen = window.OwnedWindows.Single(w => w.Name == control + "Progress");
                progress.Begin(3, "Misty Hollow"); Pump();
                Check(Find<ProgressBar>(screen, control + "ProgressBar").Value == 2 &&
                    Find<TextBlock>(screen, control + "ProgressHeading").Text!.Contains("3 of 6") &&
                    Find<TextBlock>(screen, control + "ProgressTime").Text!.StartsWith("Elapsed"),
                    control + " counts only completed levels");
                if (host == "Yotd")
                {
                    progress.CheckCampaign();
                    Check(Find<ProgressBar>(screen, control + "ProgressBar").IsIndeterminate &&
                        !Find<Button>(screen, control + "Stop").IsVisible, "Final campaign checks keep running after the level pass");
                }
                else
                {
                    var button = Find<Button>(screen, control + (hideOnly ? "Hide" : "Stop"));
                    Click(button);
                    Check(hideOnly ? !screen.IsVisible && stops == 0 && progress.Text.Text == "Placing rewards" :
                        stops == 1 && !button.IsEnabled, control + " respects its stop or hide action");
                }
                progress.Dispose(); Pump();
                Check(!window.OwnedWindows.Any(w => w.Name == control + "Progress"), control + " leaves no progress window");
            }

            foreach (string prefix in new[] { "RandomLevel", "Spyro2Ground", "YotdGround" })
            {
                var previewTask = (Task)Invoke(window, "RandomLevelWindowAsync", false,
                    prefix == "Spyro2Ground" ? Spyro2Levels.All.First(l => l.Kind == Spyro2LevelKind.Level) : null!,
                    prefix == "YotdGround" ? new YotdRandomHost(YearOfTheDragonLevels.All[1], [Spyro2Ground.Solid]) : null!)!;
                Wait(() => window.OwnedWindows.Any(w => w.Name == prefix + "Dialog"), prefix);
                var level = window.OwnedWindows.First(w => w.Name == prefix + "Dialog");
                var seedBox = Find<TextBox>(level, prefix + "Seed");
                var nameBox = Find<TextBox>(level, prefix + "Name");
                var makeLevel = Find<Button>(level, prefix + "Make");
                var picture = Find<Image>(level, prefix + "Map");
                var text = Find<TextBlock>(level, prefix + "Summary");
                seedBox.Text = "abc"; Pump();
                Check(!makeLevel.IsEnabled && picture.Source == null && text.Text!.Contains("whole number"), prefix + " rejects an invalid seed");
                if (prefix == "RandomLevel")
                {
                    // The preview held back for good: a new seed before every look, so none is ever finished.
                    int heldLooks = 0;
                    bool ranOut = false;
                    try { Wait(() => { seedBox.Text = $"{9000 + ++heldLooks}"; return makeLevel.IsEnabled && picture.Source != null; }, "a preview held back", 0.5, longest: 3); }
                    catch (TimeoutException) { ranOut = true; }
                    Check(ranOut && heldLooks > 1 && !makeLevel.IsEnabled && picture.Source == null, "a preview that never comes fails its wait");
                }
                seedBox.Text = "125"; seedBox.Text = "1207"; nameBox.Text = "CLIFF WALK";
                try { Wait(() => makeLevel.IsEnabled && picture.Source != null, prefix + " preview"); }
                catch (TimeoutException e) { throw new TimeoutException($"{e.Message}: the window says \"{text.Text}\" (seed {seedBox.Text}, Make {makeLevel.IsEnabled}, map {picture.Source != null})"); }
                var original = text.Text;
                Check(nameBox.Text == "CLIFF WALK" && original!.Contains("CLIFF WALK"), prefix + " keeps a typed name");
                var oldPicture = picture.Source;
                Find<CheckBox>(level, prefix + "Routes").IsChecked = false;
                Check(picture.Source != oldPicture && makeLevel.IsEnabled && text.Text == original, prefix + " map toggle leaves terrain unchanged");
                var heights = Find<CheckBox>(level, prefix + "Elevation");
                var key = Find<TextBlock>(level, prefix + "Key");
                var climbLayer = Find<CheckBox>(level, prefix + "Climbs");
                var withClimbs = key.Text;
                var climbMap = picture.Source;
                climbLayer.IsChecked = false;
                Check(picture.Source != climbMap && !key.Text!.Contains("Lime") && seedBox.Text == "1207" &&
                    makeLevel.IsEnabled && text.Text == original, prefix + " hides climb hints independently of path and height layers");
                climbLayer.IsChecked = true;
                Check(key.Text == withClimbs, prefix + " restores climb hints on the same preview");
                var plainMap = picture.Source;
                heights.IsChecked = true;
                Check(picture.Source != plainMap && key.Text!.Contains("Higher ground") && !key.Text.Contains("Paths") &&
                    makeLevel.IsEnabled && text.Text == original, prefix + " shows floor height independently of the route without rebuilding");
                Check(key.Text!.Contains(prefix == "RandomLevel" ? "Blue · Swim     Orange · Hazard" : "Blue · Water"),
                    prefix + " identifies the height map's water colours for this game");
                Click(Find<Button>(level, prefix + "Generate"));
                Wait(() => makeLevel.IsEnabled, prefix + " reroll");
                string? rolled = seedBox.Text;
                Click(Find<Button>(level, prefix + "PreviousSeed"));
                Wait(() => makeLevel.IsEnabled, prefix + " previous");
                Check(seedBox.Text == "1207" && text.Text == original, prefix + " restores a seed");
                seedBox.Text = "12x"; Pump();
                var restore = Find<Button>(level, prefix + "PreviousSeed");
                Check(restore.IsEnabled && Equals(restore.Content, "Restore seed") &&
                    !Find<Button>(level, prefix + "NextSeed").IsEnabled && !makeLevel.IsEnabled,
                    prefix + " offers recovery after a typo");
                Click(restore);
                Wait(() => makeLevel.IsEnabled, prefix + " restore");
                Check(seedBox.Text == "1207" && text.Text == original &&
                    Find<Button>(level, prefix + "NextSeed").IsEnabled, prefix + " recovers the last map and forward history");
                Click(Find<Button>(level, prefix + "NextSeed"));
                Wait(() => makeLevel.IsEnabled, prefix + " next");
                Check(seedBox.Text == rolled && nameBox.Text == "CLIFF WALK", prefix + " restores next seed");
                seedBox.Text = "1207";
                Find<ComboBox>(level, prefix + "Difficulty").SelectedIndex = 2;
                Check(!makeLevel.IsEnabled && picture.Source == null && !Find<Button>(level, prefix + "Enlarge").IsEnabled, prefix + " hides the superseded map");
                Wait(() => makeLevel.IsEnabled, prefix + " automatic refresh");
                Check(text.Text!.Contains(", hard,") && !Find<Button>(level, prefix + "NextSeed").IsEnabled, prefix + " previews current difficulty");
                Find<CheckBox>(level, prefix + "Routes").IsChecked = true;
                Check(heights.IsChecked == true && key.Text!.Contains("Higher ground") && seedBox.Text == "1207",
                    prefix + " keeps elevation across seed history and difficulty changes");
                heights.IsChecked = false;
                Check(!key.Text!.Contains("Higher ground") && makeLevel.IsEnabled, prefix + " restores the texture preview");
                var fillBox = Find<CheckBox>(level, prefix + "FillIn");
                Check(fillBox.IsChecked == true, prefix + " starts with objects and collectibles included");
                var objBox = Find<ComboBox>(level, prefix + "Objects");
                var placementNote = Find<TextBlock>(level, prefix + "ObjectsNote");
                if (prefix == "Spyro2Ground")
                {
                    objBox.SelectedIndex = 1; Pump();
                    Check(fillBox.IsChecked == false && placementNote.IsVisible && placementNote.Text!.Contains("Terrain only"), "Clearing the level warns that it needs treasure and objectives");
                    objBox.SelectedIndex = 0; Pump();
                    Check(fillBox.IsChecked == true && !placementNote.IsVisible, "Keeping objects again restores placement");
                }
                if (fillBox.IsVisible) fillBox.IsChecked = false;
                if (prefix == "Spyro2Ground") objBox.SelectedIndex = 1;
                bool? priorFill = fillBox.IsChecked;
                var custom = Find<CheckBox>(level, prefix + "Sources");
                custom.IsChecked = true; Pump();
                Check(fillBox.IsChecked == true && !fillBox.IsVisible && !objBox.IsVisible && placementNote.IsVisible, prefix + " shows the mix without a competing object choice");
                custom.IsChecked = false; Pump();
                Check(fillBox.IsChecked == priorFill, prefix + " restores previous fill preference");
                if (prefix == "Spyro2Ground")
                {
                    Check(objBox.SelectedIndex == 1 && placementNote.Text!.Contains("Terrain only"), "The clear option survives a temporary source mix");
                    objBox.SelectedIndex = 0; Pump();
                    Check(fillBox.IsChecked == false, "Keeping objects again respects a previously unticked placement choice");
                }
                fillBox.IsChecked = true;
                Wait(() => makeLevel.IsEnabled, prefix + " original settings");
                if (Environment.GetEnvironmentVariable("SPYRO_CAPTURE_PREVIEWS") is { Length: > 0 } folder)
                {
                    Directory.CreateDirectory(folder);
                    using var frame = level.CaptureRenderedFrame();
                    frame?.Save(Path.Combine(folder, prefix + ".png"));
                    heights.IsChecked = true;
                    Pump(5);
                    using var relief = level.CaptureRenderedFrame();
                    relief?.Save(Path.Combine(folder, prefix + "Height.png"));
                }
                Click(Find<Button>(level, prefix + "Enlarge"));
                Wait(() => level.OwnedWindows.Any(w => w.Name == prefix + "MapDialog"), prefix + " large map");
                var expanded = level.OwnedWindows.First(w => w.Name == prefix + "MapDialog");
                var enlarged = Find<Image>(expanded, prefix + "LargeMap");
                var same = picture.Source;
                Check(expanded.CanResize && enlarged.Source == same && same != null, prefix + " enlarges the existing bitmap");
                var trace = Find<ComboBox>(expanded, prefix + "Trace");
                var routeKey = Find<TextBlock>(expanded, prefix + "TraceKey");
                Check(trace.ItemCount > 1, prefix + " has destinations from the terrain survey");
                trace.SelectedIndex = trace.ItemCount - 1;
                var traced = enlarged.Source;
                Check(traced != same && picture.Source == same && routeKey.Text!.Contains("Possible route") &&
                    seedBox.Text == "1207" && makeLevel.IsEnabled, prefix + " traces a route without rerolling");
                Find<CheckBox>(expanded, prefix + "ClimbsLarge").IsChecked = false;
                Check(enlarged.Source != traced && enlarged.Source != picture.Source && trace.SelectedIndex > 0,
                    prefix + " preserves the selected route on a layer change");
                trace.SelectedIndex = 0;
                Check(enlarged.Source == picture.Source && enlarged.Source != same && climbLayer.IsChecked == false,
                    prefix + " keeps the two map sizes in sync");
                Find<CheckBox>(expanded, prefix + "ClimbsLarge").IsChecked = true;
                Find<CheckBox>(expanded, prefix + "ElevationLarge").IsChecked = true;
                if (Environment.GetEnvironmentVariable("SPYRO_CAPTURE_PREVIEWS") is { Length: > 0 } screenshots)
                {
                    Pump(5);
                    using var full = expanded.CaptureRenderedFrame();
                    full?.Save(Path.Combine(screenshots, prefix + "Expanded.png"));
                    trace.SelectedIndex = 1;
                    Pump(5);
                    using var pathFrame = expanded.CaptureRenderedFrame();
                    pathFrame?.Save(Path.Combine(screenshots, prefix + "Route.png"));
                }
                Click(Find<Button>(expanded, prefix + "CloseMap")); Pump();
                Check(heights.IsChecked == true && seedBox.Text == "1207" && makeLevel.IsEnabled && !expanded.IsVisible,
                    prefix + " returns to the same level with the selected layers");
                Click(makeLevel);
                Wait(() => previewTask.IsCompleted, prefix + " preview accepted");
                previewTask.GetAwaiter().GetResult();
                Console.WriteLine(prefix + " preview OK");
            }

            // The window, with no disc: it shows the plan and says why it can't make the game yet.
            var task = (Task)Invoke(window, "RandomGameAsync")!;
            Wait(() => window.OwnedWindows.Any(w => w.Name == "RandomGameDialog"), "the Random Game window");
            var dialog = window.OwnedWindows.First(w => w.Name == "RandomGameDialog"); Pump(5);
            Check(dialog.Title == "Random Game" && dialog.CanResize, "the window is Random Game and can be resized");
            Check(Find<TextBlock>(dialog, "RandomGameRefusal").Text!.Contains("Open your original Spyro the Dragon disc", StringComparison.Ordinal) && !Find<Button>(dialog, "RandomGameMake").IsEnabled,
                "without the disc: said, and Make Game is greyed");
            var scroll = Find<ScrollViewer>(dialog, "RandomGameScroll");
            foreach (string pinned in new[] { "RandomGameMake", "RandomGameCancel", "RandomGameTotals" })
                Check(!Find<Control>(dialog, pinned).GetLogicalAncestors().Contains(scroll), pinned + " stays at the window's foot");
            CheckBox Box(int id) => Find<CheckBox>(dialog, "RandomGameLevel" + id);
            var all = RandomGameSlots.SpyroTheDragon;
            Check(all.All(s => dialog.GetLogicalDescendants().OfType<CheckBox>().Any(b => b.Name == "RandomGameLevel" + s.LevelId)), "every place of the game is listed");
            Check(RandomGameSlots.Ordinary.All(id => Box(id).IsChecked == true && Box(id).IsEnabled), "the 17 ordinary levels are ticked");
            Check(all.Where(s => s.Role == RandomGameRole.Flight).All(s => !Box(s.LevelId).IsEnabled && Box(s.LevelId).IsChecked == false && ToolTip.GetTip(Box(s.LevelId))?.ToString()?.Contains("flies") == true),
                "flight levels are greyed, and say why");
            Check(!Box(60).IsEnabled && ToolTip.GetTip(Box(60))?.ToString()?.Contains("end goal") == true, "Gnasty's World is greyed: its doorway's end goal");
            Check(new[] { 10, 20, 30, 40, 50, 14, 24, 34, 44, 54, 64 }.All(id => Box(id).IsEnabled && Box(id).IsChecked == false), "homeworlds, bosses' levels and Gnasty's Loot are offered, not ticked");
            Check(!Box(63).IsEnabled && ToolTip.GetTip(Box(63))?.ToString()?.Contains("ending") == true, "Gnasty Gnorc's level is greyed: the game ends there");
            Check(ToolTip.GetTip(Box(13))?.ToString() is { } town && town.Contains("4 dragons") && town.Contains("1 egg thief") && town.Contains("200 treasure"), "a place says what it holds");
            Check(ToolTip.GetTip(Box(11))?.ToString()?.Contains("a locked chest and its key") == true, "Stone Hill's locked chest is named");
            Check(ToolTip.GetTip(Box(14))?.ToString()?.Contains("has no boss") == true, "a boss's level says the boss doesn't come with it");

            string Totals() => Find<TextBlock>(dialog, "RandomGameTotals").Text ?? "";
            // The same seed: the planner's plan; another seed: another; the same again: the same.
            var seed = Find<TextBox>(dialog, "RandomGameSeed");
            seed.Text = "4242"; Pump(3);
            var shown = window.LastRandomGamePlanForTesting!;
            // (A new game's kinds: all three games', dealt over its levels; no other game's looks without their discs.)
            var expected = RandomGamePlanner.Make(new RandomGameOptions { Seed = 4242, Kinds = LookGames.AllGames });
            Check(shown.Levels.Count == 17 && shown.Levels.Count(l => l.Slot.SharesStartup) == 13 && shown.Levels.Zip(expected.Levels).All(p => p.First == p.Second), "the window's plan is the planner's for the seed (all 17 ordinary levels: 13 in short start-up places)");
            Check(shown.Levels.All(l => l.Level.Seed == RandomGamePlanner.SlotSeed(4242, l.LevelId)), "each level its place's seed");
            string Logic() => Find<TextBlock>(dialog, "RandomGameLogicPlan").Text ?? "";
            Check(Logic().StartsWith("This game can be finished: the 5 bosses and the ending (Gnasty Gnorc beaten) reached in 5 steps; every level can be reached (35 levels).", StringComparison.Ordinal) &&
                Logic().Contains("checked again with what each level really holds", StringComparison.Ordinal), "the plan is checked by the game's logic, in one line: " + Logic());
            string totals = Totals();
            int dragons = expected.Levels.Sum(l => l.Dragons), thieves = expected.Levels.Sum(l => l.Thieves), treasure = expected.Levels.Sum(l => l.Treasure), locked = expected.Levels.Count(l => l.LockedChest);
            Check(totals.Contains("17 levels made anew") && totals.Contains($"Dragons 80 ({dragons} in the new levels)") && totals.Contains($"Eggs 12 ({thieves} in the new levels)") &&
                  totals.Contains($"Treasure 12,000 ({treasure:N0} in the new levels)") && totals.Contains("100%") && totals.Contains("120% with Gnasty's Loot"), "the whole game's totals: " + totals);
            string note = Find<TextBlock>(dialog, "RandomGamePlanNote").Text!;
            Check(note.Contains($"{dragons} dragons, {thieves} egg thieves, {treasure:N0} treasure and {locked} locked chests", StringComparison.Ordinal) &&
                  !note.Contains("start-up", StringComparison.Ordinal) && note.Contains("The flight levels stay", StringComparison.Ordinal), "what the new levels hold, and why the others stay (no start-up room left out): " + note);
            seed.Text = "not a seed"; Pump(3);
            Check(Find<TextBlock>(dialog, "RandomGameSeedError").IsVisible && !Find<Button>(dialog, "RandomGameMake").IsEnabled,
                "An invalid seed is shown beside the field and disables Make Game.");
            seed.Text = "99"; Pump(3);
            Check(window.LastRandomGamePlanForTesting!.Levels.Zip(expected.Levels).All(p => p.First.LevelId == p.Second.LevelId && p.First.Level.Seed != p.Second.Level.Seed), "another seed: every level another");
            Click(Find<Button>(dialog, "RandomGameNewSeed"));
            Check(seed.Text != "99" && long.Parse(seed.Text!) is >= 1 and < 999_999_999, "New Seed rolls one");
            string? rolledCampaign = seed.Text;
            Click(Find<Button>(dialog, "RandomGameSeedUndo"));
            Check(seed.Text == "99" && !Find<Button>(dialog, "RandomGameSeedUndo").IsEnabled, "Undo restores the previous campaign seed");
            var redo = Find<Button>(dialog, "RandomGameSeedRedo");
            if (Environment.GetEnvironmentVariable("SPYRO_CAPTURE_PREVIEWS") is { Length: > 0 } campaignFolder)
            {
                Directory.CreateDirectory(campaignFolder);
                var sizeBox = Find<ComboBox>(dialog, "RandomGameSize");
                int previousSize = sizeBox.SelectedIndex;
                sizeBox.SelectedIndex = 3; Pump(3);
                using var campaignShot = dialog.CaptureRenderedFrame();
                campaignShot?.Save(Path.Combine(campaignFolder, "RandomGame.png"));
                sizeBox.SelectedIndex = previousSize; Pump(3);
            }
            Check(redo.IsEnabled && redo.Bounds.Width > 0 && seed.Bounds.Width >= 100, "Redo and the campaign seed fit together");
            Click(redo); Pump(3);
            Check(seed.Text == rolledCampaign && !redo.IsEnabled, "Redo restores the exact campaign roll");
            Click(Find<Button>(dialog, "RandomGameSeedUndo"));
            seed.Text = "4242"; Pump(3);
            Check(!redo.IsEnabled, "Typing a different seed clears redo");
            Check(window.LastRandomGamePlanForTesting!.Levels.Zip(expected.Levels).All(p => p.First == p.Second), "back to the seed: the same plan");

            // The ticks and the choices follow into the plan and the totals.
            Box(11).IsChecked = false; Pump(3);
            Check(window.LastRandomGamePlanForTesting!.Levels.Count == 16 && Totals().Contains($"Dragons 80 ({dragons - 4} in the new levels)") && Totals().Contains("100%"), "Stone Hill not ticked: 16 levels, the game still 80 dragons and 100%");
            Click(Find<Button>(dialog, "RandomGameEverything"));
            var everything = window.LastRandomGamePlanForTesting!;
            Check(everything.Levels.Count == 28 && everything.For(10)?.Level.Doorways == 5 && everything.Levels.Count(l => l.Homeworld) == 5 && everything.Levels.Count(l => l.Slot.SharesStartup) == 19 && everything.For(63) == null && Totals().Contains("2,000 above 100%"),
                "everything that can be: 28 levels (the five homeworlds with their doorways, 19 short start-up places; Gnasty Gnorc's stays)");
            Check(Logic().StartsWith("This game can be finished:", StringComparison.Ordinal), "everything that can be: the plan can be finished: " + Logic());
            Click(Find<Button>(dialog, "RandomGameOrdinary"));
            Check(window.LastRandomGamePlanForTesting!.Levels.Zip(expected.Levels).All(p => p.First == p.Second), "Ordinary Levels: back to the seed's 17");
            Find<ComboBox>(dialog, "RandomGameDifficulty").SelectedIndex = 2; Pump(3);
            Check(Find<ComboBox>(dialog, "RandomGameSize").ItemsSource!.Cast<object>().ElementAtOrDefault(3)?.ToString() == RandomGamePlanner.FitLabel, "Fit encounters is available in RandomGameSize");
            Find<ComboBox>(dialog, "RandomGameSize").SelectedIndex = 3; Pump(3);
            Check(window.LastRandomGamePlanForTesting!.Levels.Select(l => l.Level.Size).Distinct().Count() == 2, "Fit encounters sizes individual places in one game");
            Find<ComboBox>(dialog, "RandomGameSize").SelectedIndex = 1; Pump(3);
            Find<CheckBox>(dialog, "RandomGameSwim").IsChecked = true; Pump(3);
            var styled = window.LastRandomGamePlanForTesting!;
            Check(styled.Levels.All(l => l.Level.Difficulty == LevelDifficulty.Hard && l.Level.Size == LevelSize.Small && l.Level.Swimming == true), "difficulty, size and swimming reach every level");
            var scenery = Find<ComboBox>(dialog, "RandomGameScenery");
            int allThree = scenery.ItemsSource!.Cast<object>().Select(o => o.ToString()).ToList().FindIndex(l => l!.StartsWith("All three games, always", StringComparison.Ordinal));
            Check(allThree > 0, "buildings and trees from all three games can be chosen");
            scenery.SelectedIndex = allThree; Pump(3);
            Check(window.LastRandomGamePlanForTesting!.Levels.All(l => l.Level.SceneryFrom == SceneryFrom.AllGames), "all three games' buildings and trees reach every level");
            var kinds = Find<ComboBox>(dialog, "RandomGameKinds");
            var kindItems = kinds.Items.Cast<ComboBoxItem>().Select(o => o.Content?.ToString()).ToList();
            Check(kinds.ItemCount == MainWindow.RandomLevelKinds.Length && kindItems[4]!.Contains("all three games", StringComparison.Ordinal) && kindItems[3]!.Contains("Year of the Dragon", StringComparison.Ordinal) && kinds.SelectedIndex == 4,
                "kinds: Spyro the Dragon's, Spyro 2's, both games', Year of the Dragon's, all three games' (a new game: all three games')");
            kinds.SelectedIndex = 2; Pump(3);
            Check(window.LastRandomGamePlanForTesting!.Levels.All(l => l.Level.Kinds == LookGames.BothGames), "both games' kinds reach every level");
            kinds.SelectedIndex = Array.FindIndex(MainWindow.RandomLevelKinds, k => k.Style == LevelStyle.Ruins);
            Find<ComboBox>(dialog, "RandomGameLayout").SelectedIndex = 4;
            Find<ComboBox>(dialog, "RandomGamePaths").SelectedIndex = 2;
            Pump(3);
            Check(window.LastRandomGamePlanForTesting!.Levels.All(l => l.Level.Style == LevelStyle.Ruins && l.Level.Layout == "courts" && l.Level.Paths == LevelPaths.Never),
                "an explicit terrain kind, layout and path policy reach the plan");
            Find<CheckBox>(dialog, "RandomGameEditTreasure").IsChecked = true;
            var stoneTreasure = Find<NumericUpDown>(dialog, "RandomGameTreasure11");
            stoneTreasure.Value = 250;
            Pump(3);
            Check(window.LastRandomGamePlanForTesting is { TreasureRefusal: null } target && target.For(11)?.Treasure == 250 && target.Total("gem")?.Total == 12000,
                "the dialog saves an exact treasure target and balances the rest of the world");
            var looks = Find<ComboBox>(dialog, "RandomGameLooks");
            Check(looks.ItemCount >= 3 && looks.Items.Cast<ComboBoxItem>().Skip(1).All(i => !i.IsEnabled), "looks: the seed's choices, other games' greyed without their discs");
            Check(!Find<NumericUpDown>(dialog, "RandomGameOrbs").IsEnabled && !Find<NumericUpDown>(dialog, "RandomGameYotdEggs").IsEnabled &&
                  ToolTip.GetTip(Find<NumericUpDown>(dialog, "RandomGameOrbs"))?.ToString()?.Contains("Spyro 2 disc") == true, "orbs and eggs need their discs, and say so");
            var objectsFrom = Find<ComboBox>(dialog, "RandomGameObjectsFrom").Items.Cast<ComboBoxItem>().ToList();
            Check(objectsFrom.Count == 3 && !objectsFrom[1].IsEnabled && !objectsFrom[2].IsEnabled && objectsFrom[2].Content?.ToString()?.StartsWith("All three games", StringComparison.Ordinal) == true,
                "objects from both games and all three games need their discs");
            Check(looks.Items.Cast<ComboBoxItem>().Any(i => i.Content?.ToString()?.Contains("all three games", StringComparison.Ordinal) == true), "looks from all three games are offered");
            Click(Find<Button>(dialog, "RandomGameCancel"));
            Wait(() => task.IsCompleted, "the window to close");
            Check(!File.Exists(RandomGameRecord.PathFor(root)) && !Directory.EnumerateFiles(root, "*.scene.json", SearchOption.AllDirectories).Any(), "cancelled: nothing made");

            // Asked without the disc: refused in words, nothing written.
            window.RandomGameChoiceForTesting = () => new(new RandomGameOptions { Seed = 7 });
            var refused = (Task)Invoke(window, "RandomGameAsync")!;
            Wait(() => refused.IsCompleted, "the refusal");
            Check(Status(window).Contains("Open your original Spyro the Dragon disc", StringComparison.Ordinal) && !File.Exists(RandomGameRecord.PathFor(root)), "Make without the disc: said, nothing written");
            window.RandomGameChoiceForTesting = null;

            // A game made before: the window starts from its seed and offers one of its levels again.
            var made = RandomGameRecord.From(new RandomGameOptions { Seed = 31337, Difficulty = LevelDifficulty.Easy, Levels = [11, 21] }, "spyro1",
            [
                new RandomGameMade { LevelId = 11, Place = "Stone Hill", Name = "SHADY HILLS", Made = true, Treasure = 200, TreasureWanted = 200, Dragons = 4, DragonsWanted = 4, Thieves = 1, ThievesWanted = 1, LockedChest = true, LockedChestWanted = true, Exit = true },
                new RandomGameMade { LevelId = 21, Place = "Dry Canyon", Name = "RED MESAS", Made = true, Treasure = 390, TreasureWanted = 400, Dragons = 4, DragonsWanted = 4, Thieves = 1, ThievesWanted = 1, LockedChest = true, LockedChestWanted = true, Exit = true },
            ]);
            made.Save(root);
            task = (Task)Invoke(window, "RandomGameAsync")!;
            Wait(() => window.OwnedWindows.Any(w => w.Name == "RandomGameDialog"), "the Random Game window again");
            dialog = window.OwnedWindows.First(w => w.Name == "RandomGameDialog"); Pump(5);
            Check(Find<TextBox>(dialog, "RandomGameSeed").Text == "31337" && Find<ComboBox>(dialog, "RandomGameDifficulty").SelectedIndex == 0 &&
                  Box(11).IsChecked == true && Box(12).IsChecked == false, "starts from the game made before (its seed, difficulty, levels)");
            var again = Find<ComboBox>(dialog, "RandomGameAgainLevel");
            Check(again.ItemsSource!.Cast<object>().Select(o => o.ToString()).SequenceEqual(["SHADY HILLS (in Stone Hill's place)", "RED MESAS (in Dry Canyon's place)"]) &&
                  Find<CheckBox>(dialog, "RandomGameAgainAnotherWay").IsChecked == true && !Find<Button>(dialog, "RandomGameAgain").IsEnabled, "one level again: its levels by name (greyed without the disc)");
            Click(Find<Button>(dialog, "RandomGameCancel"));
            Wait(() => task.IsCompleted, "the window to close again");
            string summary = MainWindow.RandomGameSummary(made, RandomGamePlanner.Make(made.Options()));
            Check(summary.Contains("2 levels made anew") && summary.Contains("treasure 11,990 of 12,000") && summary.Contains("dragons 80 of 80") && summary.Contains("eggs 12 of 12") &&
                  summary.Contains("Short of what their places held: Dry Canyon"), "the summary: each kind's whole-game total, and the place that came up short: " + summary);
            // The game's logic of the game made before: Dry Canyon's 10 missing treasure keep Gnasty's Loot shut, laid to it;
            // the project has no level built in the game's places, so nothing is said about the project.
            var logic = RandomGameLogic.Check(Spyro1RandomGameLogic.Build(Spyro1RandomGameLogic.FromRecord(made)), Spyro1RandomGameLogic.Rules);
            Check(!logic.Finishable && logic.Refusal.Contains("Gnasty's Loot's doorway in Gnasty's World needs 12,000 treasure found; only 11,990 can be reached before it.", StringComparison.Ordinal) && logic.Offending.SequenceEqual(["drycanyon"]),
                "the game made before cannot reach Gnasty's Loot, and says why: " + logic.Refusal);
            Check((string)Invoke(window, "ProjectLogicWarning")! == "" && Invoke(window, "ProjectLogicGame") == null, "nothing built in the game's places: the project's logic says nothing");
            // One object off the route, in a level the project holds (1.0.3 stopped Create BIN for it everywhere, with no way on):
            // a project that is no Random Game's is told and made; a Random Game's is fixed first and stopped only when that
            // cannot be done; Fix It For Me's own runs only say it.
            File.Delete(RandomGameRecord.PathFor(root));
            static string Id() => Guid.NewGuid().ToString("N");
            string statue = Id();
            var ledge = SceneDocument.New("SHADY HILLS") with
            {
                Spawn = new(80, 112, 100),
                Surfaces = [new(Id(), [new(0, 0, 100), new(1024, 0, 100), new(1024, 512, 100), new(0, 512, 100)], new(90, 140, 60), null),
                    new(Id(), [new(300, 100, 900), new(500, 100, 900), new(500, 300, 900), new(300, 300, 900)], new(90, 140, 60), null)],
                Objects = [new(statue, new Moby { SourceByte36 = LevelCompletionCheck.DragonStatueClass, Position = new(400, 200, 900) })],
                Design = [new("end", new(900, 200, 100), default, 0)], RandomObjects = [statue],
            };
            string ledgePath = SceneDocumentStore.PathForTarget(root, "stonehill");
            File.WriteAllBytes(ledgePath, ledge.Serialize());
            string told = (string?)Invoke(window, "ProjectLogicWarning") ?? "";
            Check(told.Contains("no return route", StringComparison.Ordinal), "the dragon on the ledge is off the route: " + told);
            bool Asked(bool quiet)
            {
                Set(window!, "_quietCreate", quiet); Set(window!, "_createBinLogicLine", "");
                try { var go = (Task<bool>)Invoke(window!, "RandomGameLogicBeforeCreateBinAsync")!; Wait(() => go.IsCompleted, "Create BIN's check"); return go.Result; }
                finally { Set(window!, "_quietCreate", false); }
            }
            string Line() => Get<string>(window!, "_createBinLogicLine");
            Check(Asked(quiet: false) && Line().StartsWith(" Note:", StringComparison.Ordinal) && Line().Contains("no return route", StringComparison.Ordinal),
                "Create BIN makes a project's own level and says which object is off the route: " + Status(window) + Line());
            made.Save(root);
            Check(Asked(quiet: true) && Line().Contains("no return route", StringComparison.Ordinal), "Fix It For Me's runs of a Random Game only say it: " + Line());
            // (The place is not one the game made, so its fix leaves it alone.)
            RandomGameRecord.From(new RandomGameOptions { Seed = 31337, Levels = [21] }, "spyro1", [made.Made[1] with { Made = false }]).Save(root);
            Check(!Asked(quiet: false) && Status(window).StartsWith("Create BIN stopped", StringComparison.Ordinal) && Status(window).Contains("no return route", StringComparison.Ordinal),
                "a Random Game that cannot be fixed is stopped, with the object named: " + Status(window));
            File.WriteAllText(ledgePath, "{");
            Check(!Asked(quiet: false) && Status(window).Contains("Could not verify the saved level for Stone Hill", StringComparison.Ordinal), "a damaged saved level is stopped before anything is written: " + Status(window));
            Check(Asked(quiet: true), "and left to Create BIN's own refusal in Fix It For Me, which can leave the level out");
            // A Spyro 2 Random Game made before 1.0.3 without its displaced rewards as pickups: it can be finished, not to 100%,
            // and Create BIN still makes it. One that asked for the rewards, or made since, needs them all.
            string? Spyro2Refusal(bool? keep, params bool[] checkedGrounds)
            {
                new RandomGameRecord { Host = "spyro2", Seed = 7, Spyro2Settings = new(true, false, false, false, 0, 0, KeepRewards: keep) }.Save(root);
                var edits = new Spyro.Editor.Core.Spyro2.Spyro2Edits();
                for (int i = 0; i < checkedGrounds.Length; i++)
                    edits.For(Spyro.Editor.Core.Spyro2.Spyro2Levels.All[1 + i]).NewGround = new() { Level = 1 + i, Name = "made", Sectors = [1], CheckCompletion = checkedGrounds[i] };
                return window!.Spyro2RandomGameRefusal(edits);
            }
            Check(Spyro2Refusal(false, false, false) == null && Spyro2Refusal(null, false) == null, "an older Spyro 2 game without its rewards is still made: " + Spyro2Refusal(false, false, false));
            Check(Spyro2Refusal(false, false, true) == null, "also with one of its levels made again since");
            Check(Spyro2Refusal(true, false)?.Contains("100%", StringComparison.Ordinal) == true && Spyro2Refusal(false, true)?.Contains("100%", StringComparison.Ordinal) == true,
                "a game that keeps every reward, or made since 1.0.3, is stopped when one is lost");

            // From Make until the first level: the other games' looks are measured (the first time only). It is said at once and a
            // second game is turned away; Stop leaves the game made before as it was. (Discs nothing reads.)
            var cross = new RandomGameOptions { Seed = 7, Levels = [1, 11], Looks = LookGames.AllGames };
            var slow = new TaskCompletionSource<RandomLevelLooks>();
            window.RandomLevelLooksMeasuringForTesting = told => { told?.Report("Measuring the look of Glimmer…"); return slow.Task; };
            string standIn = Path.Combine(root, "stand-in.bin"); File.WriteAllBytes(standIn, new byte[2352]);
            Get<TextBox>(window, "_discImagePathBox").Text = standIn;
            // (The window's answer, given once: what follows is as the user has it.)
            window.RandomGameChoiceForTesting = () => { window.RandomGameChoiceForTesting = null; return new(cross); };
            string kept = File.ReadAllText(RandomGameRecord.PathFor(root));
            var first = (Task)Invoke(window, "RandomGameAsync")!; Pump(3);
            var second = (Task)Invoke(window, "RandomGameAsync")!; Pump(3);
            string said = Status(window);
            var working = window.OwnedWindows.Single();
            bool turnedAway = second.IsCompletedSuccessfully && !first.IsCompleted && Find<TextBlock>(working, "RandomGameProgressText").Text == said;
            Click(Find<Button>(working, "RandomGameStop")); slow.SetResult(RandomLevelLooks.Spyro1Only);
            Wait(() => first.IsCompleted, "the stopped game");
            Check(turnedAway && said == "Measuring the look of Glimmer… (from your disc, only the first time)" && first.IsCompletedSuccessfully && Status(window) == "Random Game stopped. Nothing was changed."
                && File.ReadAllText(RandomGameRecord.PathFor(root)) == kept && !Get<bool>(window, "_randomGameBusy") && window.OwnedWindows.Count == 0, "Make says at once that the looks are measured, a second game is turned away, Stop changes nothing: " + said + " | " + Status(window));

            slow = new TaskCompletionSource<RandomLevelLooks>();
            Set(window, "_spyro2Source", new Spyro2StandIn());
            window.Spyro2RandomGameChoiceForTesting = () => { window.Spyro2RandomGameChoiceForTesting = null; return new(cross, FillIn: true, OwnSky: false, ClearObjects: false) { KeepRewards = true }; };
            first = window.Spyro2RandomGameAsync(); Pump(3);
            second = window.Spyro2RandomGameAsync(); Pump(3);
            said = Get<TextBlock>(window, "_spyro2Status").Text ?? "";
            working = window.OwnedWindows.Single();
            turnedAway = second.IsCompletedSuccessfully && !first.IsCompleted && Find<TextBlock>(working, "Spyro2RandomGameProgressText").Text == said;
            slow.SetException(new InvalidOperationException("The looks could not be read."));
            Wait(() => first.IsCompleted, "Spyro 2's game to end");
            Check(turnedAway && said == MainWindow.MeasuringLooksWords && first.IsFaulted && !Get<bool>(window, "_spyro2RandomGameBusy") && window.OwnedWindows.Count == 0,
                "Spyro 2: the same, and the tab is free again when the looks can't be measured: " + said);
            window.RandomLevelLooksMeasuringForTesting = null; Set(window, "_spyro2Source", null);

            // A level laid out again until it fitted is not read as one Create BIN refuses (seed 612230442's Autumn Plains said so six times).
            const string noRoom = "Create BIN would refuse it (Autumn Plains has no memory left for the power shrines' code).";
            List<string> fitted = ["No selected track fits this song slot.", noRoom, noRoom], small = [noRoom, "Made small to fit its memory."], clean = ["Made without places from the games, which left no room here."];
            MainWindow.ForgetRefusals(fitted, [noRoom, noRoom], said: false); MainWindow.ForgetRefusals(small, [noRoom], said: true); MainWindow.ForgetRefusals(clean, [], said: false);
            Check(fitted.SequenceEqual(["No selected track fits this song slot.", "Laid out again until it fitted its memory."]) && small.SequenceEqual(["Made small to fit its memory."]) && clean.Count == 1,
                "Spyro 2: a level that fits after all keeps none of its earlier layouts' refusals: " + string.Join(" | ", fitted));
            Console.WriteLine($"RANDOM_GAME_UI_OK checks={checks} sourceOpened=false nativeOutputWritten=false fixtures={root}");
        }
        finally
        {
            window?.Close(); Pump(); Environment.CurrentDirectory = previousDir;
            Environment.SetEnvironmentVariable("SPYRO_EDITOR_WORKSPACE", workspace); Environment.SetEnvironmentVariable("SPYRO_EDITOR_RELEASE", release);
        }
    }

    /// <summary>A Spyro 2 game with a disc nothing reads.</summary>
    private sealed class Spyro2StandIn : ISpyro2Source
    {
        public IReadOnlyList<Spyro2LevelRow> Levels => [];
        public Spyro2Disc? Disc { get; } = (Spyro2Disc)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(Spyro2Disc));
        public bool IsGemHolder(int cls) => false;
        public IReadOnlyList<string> Check(Spyro2Edits edits) => [];
        public Task<Spyro2LevelShown> LoadAsync(Spyro2LevelRow level, string pictureFolder, CancellationToken token) => throw new NotSupportedException();
        public Task<string> BuildAsync(Spyro2Edits edits, string outputBin, CancellationToken token) => throw new NotSupportedException();
    }

    internal static string FindCatalogFolder()
    {
        foreach (string start in new[] { Environment.CurrentDirectory, AppContext.BaseDirectory })
            for (var dir = new DirectoryInfo(start); dir != null; dir = dir.Parent)
                if (File.Exists(Path.Combine(dir.FullName, "spyro-level-catalog.json")) && Directory.Exists(Path.Combine(dir.FullName, "src")))
                    return dir.FullName;
        throw new InvalidOperationException("spyro-level-catalog.json was not found.");
    }
    private static string Status(MainWindow w) => Get<TextBlock>(w, "_statusText").Text ?? "";
    private static void Pump(int times = 1) { for (int i = 0; i < times; i++) { Dispatcher.UIThread.RunJobs(); Thread.Sleep(5); } }
    private static void Wait(Func<bool> predicate, string what, double seconds = 30, double longest = WaitLimit.Longest)
    {
        var limit = new WaitLimit(seconds, longest);
        while (!predicate()) { Pump(); if (limit.Over) throw new TimeoutException($"Random Game: {what} ({limit})"); }
        Pump();
    }
    private static void Click(Button button) { button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump(3); }
    private static T Find<T>(Control root, string name) where T : Control =>
        root.GetLogicalDescendants().OfType<T>().FirstOrDefault(c => c.Name == name) ?? throw new InvalidOperationException("Missing control " + name);
    private static T Get<T>(object target, string name) => (T)target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(target)!;
    private static void Set(object target, string name, object? value) => target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(target, value);
    private static object? Invoke(object target, string name, params object?[] args) => target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(target, args);
}
