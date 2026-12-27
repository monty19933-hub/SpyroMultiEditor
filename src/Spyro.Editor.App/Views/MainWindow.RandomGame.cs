using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Spyro.Editor.Core.Diagnostics;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Logic;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Music.NewSongs;
using Spyro.Editor.Core.Objectives;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.App.Views;

/// <summary>Create › Random Game…: every level of the game made anew at once from one seed (<see cref="RandomGamePlanner"/>),
/// each with the Random Level window's machinery in its own place (File › Random Level…, "In place of …") and then filled
/// with Random objects so it keeps its role in the game: its dragons, its egg thieves, its treasure (the game still comes
/// to 12,000 for 100%), its locked chest and key where it had one, its Return Home vortex (a homeworld: its doorways and
/// balloonist). Spyro 2's orbs and Year of the Dragon's eggs can be spread over the levels, each kind with its own
/// whole-game total. What each place got is kept in random-game.json, so the game can be shown and one level made again
/// while the others stay.</summary>
public sealed partial class MainWindow
{
    /// <summary>What the Random Game window asked for: the game's choices, and (when making one place again) that place and
    /// whether it is made another way (a new seed for it alone).</summary>
    internal sealed record RandomGameRequest(RandomGameOptions Options, int? Only = null, bool AnotherWay = false);
    /// <summary>Answers the Random Game window in tests (null: cancel).</summary>
    internal Func<RandomGameRequest?>? RandomGameChoiceForTesting { get; set; }
    /// <summary>Tests: the plan the window showed last and the record the last run left.</summary>
    internal RandomGamePlan? LastRandomGamePlanForTesting { get; private set; }
    internal RandomGameRecord? LastRandomGameForTesting { get; private set; }
    private bool _randomGameStop, _randomGameBusy;

    private async Task RandomGameAsync()
    {
        if (_randomGameBusy || _startBlankBusy || _createBinBusy || _regularEditorPersistenceBusy || _workspaceTransitionBusy || _loadingLevel) return;
        if ((HasUnsavedTerrainEdits() || HasUnsavedMobyEdits()) && !await SaveCurrentEditsAsync()) return;
        string root = _workspace.RootPath;
        var previous = RandomGameRecord.Read(root);
        var request = RandomGameChoiceForTesting != null ? RandomGameChoiceForTesting() : await RandomGameWindowAsync(previous);
        if (request == null || _workspace.RootPath != root || _randomGameBusy || _createBinBusy) return;
        await RunRandomGameAsync(() => MakeRandomGameAsync(request, previous));
    }

    /// <summary>Create BIN was pressed in the window a finished Random Game shows.</summary>
    private bool _randomGameCreateBin;

    /// <summary><paramref name="make"/> as a Random Game: Create BIN waits while it runs. Create BIN pressed in the window it
    /// ends with starts once the game counts as finished (pressed inside it, it was turned away without a game: 1.0 to
    /// 1.0.4).</summary>
    internal async Task RunRandomGameAsync(Func<Task> make)
    {
        _randomGameBusy = true; _randomGameCreateBin = false;
        try { await make(); }
        finally { _randomGameBusy = false; }
        if (_randomGameCreateBin) await CreateObjectTestBinAsync();
    }

    /// <summary>Why a game can't be made now (null: it can): the levels are made in the original disc's places.</summary>
    private string? RandomGameRefusal()
    {
        string disc = ResolveUniversalSourceDisc();
        if (string.IsNullOrEmpty(disc) || !File.Exists(disc))
            return "Open your original Spyro the Dragon disc first (☰ › Open Game…): every level is made in the place of one of its levels.";
        if (_retailCatalog.Levels.Count(l => l.LevelId is >= 10 and <= 64) < 35) return "The game's levels have not been read yet: open your Spyro the Dragon disc first (☰ › Open Game…).";
        return null;
    }

    private static string RandomGameRoleWords(RandomGameSlot slot) => slot.Role switch
    {
        RandomGameRole.Homeworld => "homeworld: made by Random Homeworld, with a doorway to each of its levels and its balloonist",
        RandomGameRole.Boss => "the boss's level: a level made anew has no boss (the boss fight is the game's own)",
        RandomGameRole.Bonus => "the bonus level: its 2,000 treasure counts above 100%",
        RandomGameRole.Flight => "a flight level",
        _ => "a level",
    };

    /// <summary>The Random Game window: the game's seed and choices, which places are made anew (every ordinary level ticked;
    /// homeworlds, bosses' levels and Gnasty's Loot when asked; flights and Gnasty's World always stay, and say why), and each
    /// kind's whole-game total as the plan has it. With a game made before: make one of its levels again.</summary>
    private async Task<RandomGameRequest?> RandomGameWindowAsync(RandomGameRecord? previous)
    {
        var rnd = new Random();
        TextBlock Label(string text) => new() { Text = text, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 6, 0, 0), TextWrapping = TextWrapping.Wrap };
        TextBlock Note(string text, string? name = null) => new() { Name = name, Text = text, TextWrapping = TextWrapping.Wrap, FontSize = 12, Opacity = 0.75 };
        ComboBox Combo(string name, IEnumerable<object> items, int selected = 0) =>
            new() { Name = name, HorizontalAlignment = HorizontalAlignment.Stretch, ItemsSource = items.ToArray(), SelectedIndex = selected, MaxDropDownHeight = 460 };
        bool spyro2Disc = Spyro2DiscLocator.IsUsable(Spyro2DiscLocator.Find(_workspace));
        bool yotdDisc = YearOfTheDragonDiscLocator.IsUsable(YearOfTheDragonDiscLocator.Find(_workspace));
        string? refusal = RandomGameRefusal();

        var left = new StackPanel { Spacing = 6, Width = 360 };
        var seedBox = new TextBox { Name = "RandomGameSeed", Width = 150, Text = (previous?.Seed ?? rnd.NextInt64(1, 999_999_999)).ToString() };
        var newSeed = NewButton("New Seed"); newSeed.Name = "RandomGameNewSeed";
        ToolTip.SetTip(newSeed, "Roll a new seed for the whole game.");
        left.Children.Add(Label("Campaign seed"));
        ToolTip.SetTip(seedBox, "Use this number with the same settings to recreate the campaign.");
        var seedError = AddRandomGameSeed(left, seedBox, newSeed);
        var sourcePanel = new StackPanel { Spacing = 4 };
        left.Children.Add(sourcePanel);
        var difficulty = Combo("RandomGameDifficulty", ["Easy", "Medium", "Hard", "Kaizo"], (int)(previous?.Difficulty ?? LevelDifficulty.Medium));
        ToolTip.SetTip(difficulty, "Every level of the game this hard: its paths and jumps, its enemies and its animals for Sparx (Random Level's and Random objects' difficulty).");
        left.Children.Add(Label("Difficulty")); left.Children.Add(difficulty);
        // The seed's choices of the Random Level window: the kinds and looks each level's own seed picks among.
        var terrain = AddRandomGameTerrain(left, "RandomGame", previous == null ? LookGames.AllGames : previous.Kinds, previous?.Terrain, out var terrainControls);
        var looks = RandomLevelLookChoices(null).Where(c => c.Theme == null && !c.Heading).ToList();
        var look = Combo("RandomGameLooks", LookChoiceItems(looks), previous == null ? AllGamesLooks(looks) : Math.Max(0, looks.FindIndex(c => c.Games == previous.Looks && !c.Unavailable)));
        ToolTip.SetTip(look, RandomGameLooksTip);
        left.Children.Add(Label("In the style of")); left.Children.Add(look);
        var sceneryChoices = SceneryChoices(SceneryGame.SpyroTheDragon);
        var scenery = Combo("RandomGameScenery", sceneryChoices.Select(c => (object)c.Label), Math.Max(0, Array.FindIndex(sceneryChoices, c => c.From == previous?.SceneryFrom)));
        ToolTip.SetTip(scenery, SceneryChoiceNote);
        left.Children.Add(Label("Buildings and trees from")); left.Children.Add(scenery);
        var fromGames = Combo("RandomGamePlaces", PlaceChoices.Select(c => (object)c.Label), PlaceChoiceIndex(PlacesOffered(SceneryGame.SpyroTheDragon) ? previous?.Places ?? UsualPlaces : PlacesMix.None));
        ToolTip.SetTip(fromGames, PlaceChoiceNote + " No place is used twice in a game, and homeworlds have none.");
        if (PlacesOffered(SceneryGame.SpyroTheDragon)) { left.Children.Add(Label("Places from the games")); left.Children.Add(fromGames); }
        var objectsFrom = Combo("RandomGameObjectsFrom",
            [new ComboBoxItem { Content = "This game: Spyro the Dragon's objects" },
             new ComboBoxItem { Content = spyro2Disc ? "Both games: Spyro the Dragon's and Spyro 2's" : "Both games (choose your Spyro 2 disc on the Spyro 2 tab first)", IsEnabled = spyro2Disc },
             new ComboBoxItem { Content = yotdDisc ? "All three games: Year of the Dragon's too" : "All three games (choose your Year of the Dragon disc first)", IsEnabled = yotdDisc }],
            previous == null ? (yotdDisc ? 2 : spyro2Disc ? 1 : 0) : previous.AllGamesObjects && yotdDisc ? 2 : previous.BothGamesObjects && spyro2Disc ? 1 : 0);
        ToolTip.SetTip(objectsFrom, BothGamesObjectsNote + " " + AllGamesObjectsNote);
        var followLook = new CheckBox
        {
            Name = "RandomGameObjectsFollowLook", Content = "Include objects from each level's terrain look",
            IsChecked = previous?.ObjectsFollowLook ?? true, IsEnabled = spyro2Disc || yotdDisc,
        };
        left.Children.Add(Label("Enemies and objects from")); left.Children.Add(objectsFrom); left.Children.Add(followLook);
        var gemsFrom = GemSourceChoice("RandomGameGemsFrom", previous?.GemSource ?? RandomGemSource.MatchObjects, spyro2Disc, yotdDisc);
        left.Children.Add(Label("Loose gems from")); left.Children.Add(gemsFrom);
        var size = Combo("RandomGameSize", ["Each level's seed: small or medium", "Every level small", "Every level medium", RandomGamePlanner.FitLabel], previous?.FitEncounters == true ? 3 : previous?.Size switch { LevelSize.Small => 1, LevelSize.Medium => 2, _ => 0 });
        ToolTip.SetTip(size, RandomGamePlanner.FitTip);
        left.Children.Add(Label("Size")); left.Children.Add(size);
        var swim = new CheckBox { Name = "RandomGameSwim", Content = "Lakes to swim in", IsThreeState = true, IsChecked = previous?.Swimming };
        ToolTip.SetTip(swim, "A filled square leaves it to each level's seed; a tick asks every level for lakes Spyro swims in; empty: none. Homeworlds never have them.");
        left.Children.Add(swim);
        var powers = new CheckBox { Name = "RandomGamePowers", Content = "Power-ups in some levels, and a power shrine in your new world", IsChecked = spyro2Disc && previous?.Powers == true, IsEnabled = spyro2Disc };
        ToolTip.SetTip(powers, spyro2Disc ? "A superflame power-up (lit after a few of the level's enemies and animals are defeated) in about one level in three, on the way with a metal chest just ahead that only superflame or a supercharge breaks; and in your new world (the sixth homeworld: File › New World…) a shrine that gives superflame for good once the whole game's dragons, eggs, gems and orbs are found."
            : Spyro.Editor.Core.Powers.Spyro1Powers.NoSpyro2);
        ToolTip.SetShowOnDisabled(powers, true);
        left.Children.Add(powers);
        // Sparx's help (Game tab › Sparx): on for the first random game of a project, afterwards as the project has it.
        var sparx = new CheckBox { Name = "RandomGameSparx", Content = "Sparx points to treasure (hold L2 and R2)", IsChecked = previous == null || SparxTreasureChosen() };
        ToolTip.SetTip(sparx, "Hold L2 and R2 together, or click the left stick, and Sparx points to the nearest treasure you haven't found. The same choice is on the Game tab, under Sparx.");
        left.Children.Add(sparx);
        // Skill points (Game tab › Skill points): likewise.
        var skills = new CheckBox { Name = "RandomGameSkillPoints", Content = "Skill points: a secret challenge in every level", IsChecked = previous == null || SkillPointsChosen() };
        ToolTip.SetTip(skills, "Each level gets one challenge made for what stands in it, such as beating every enemy without being hurt. The pause screen says which; earning one gives an extra life. The same choice is on the Game tab, under Skill points.");
        left.Children.Add(skills);
        left.Children.Add(Label("Collectibles in the new levels"));
        var orbs = new NumericUpDown { Name = "RandomGameOrbs", Minimum = 0, Maximum = 204, Increment = 1, Value = spyro2Disc ? previous?.Orbs ?? 0 : 0, FormatString = "0", IsEnabled = spyro2Disc, Width = 130 };
        var eggs = new NumericUpDown { Name = "RandomGameYotdEggs", Minimum = 0, Maximum = 48, Increment = 1, Value = yotdDisc ? previous?.YotdEggs ?? 0 : 0, FormatString = "0", IsEnabled = yotdDisc, Width = 130 };
        ToolTip.SetTip(orbs, spyro2Disc ? "Spyro 2's orbs for the whole game, more where a level has more treasure (12 at most a level). Each is counted in the inventory, in 100% and by Gnasty's Loot's doorway." : Spyro.Editor.Core.Objectives.ObjectiveCollectibles.NoSpyro2);
        ToolTip.SetTip(eggs, yotdDisc ? "Year of the Dragon's eggs for the whole game (12 at most a level): each is one of the game's eggs (the egg row, 100%, Gnasty's Loot)." : Spyro.Editor.Core.Objectives.ObjectiveCollectibles.NoYotd);
        ToolTip.SetShowOnDisabled(orbs, true); ToolTip.SetShowOnDisabled(eggs, true);
        var dragonsCount = new NumericUpDown
        {
            Name = "RandomGameDragonRescues", Minimum = 0, Maximum = 80, Increment = 1, Value = previous?.DragonRescues, FormatString = "0", Width = 130,
        };
        ToolTip.SetTip(dragonsCount, "Leave blank for the original counts. Enter a total for the levels being made. The generator keeps earlier rescues first for balloon routes and uses the rescue scenes each level already has.");
        var counts = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), RowDefinitions = new RowDefinitions("Auto,Auto,Auto") };
        void CountRow(int row, string text, Control box) { var t = new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center, FontSize = 12 }; box.Margin = new Thickness(0, 2, 0, 2); Grid.SetRow(t, row); Grid.SetRow(box, row); Grid.SetColumn(box, 1); counts.Children.Add(t); counts.Children.Add(box); }
        CountRow(0, "Dragon rescues", dragonsCount); CountRow(1, "Spyro 2 orbs", orbs); CountRow(2, "Year of the Dragon eggs", eggs);
        left.Children.Add(counts);

        // The places, world by world.
        var sources = AddSourcePicker(sourcePanel, "RandomGame", SceneryGame.SpyroTheDragon, previous?.Sources,
            true, spyro2Disc, yotdDisc, terrainControls[0], look, objectsFrom, gemsFrom, followLook, scenery);
        sources.NewSongsBox.IsChecked = previous?.NewSongs == true;
        void SyncRewards()
        {
            orbs.IsEnabled = spyro2Disc && sources.Value?.Collectibles.HasFlag(SourceGames.Spyro2) != false;
            eggs.IsEnabled = yotdDisc && sources.Value?.Collectibles.HasFlag(SourceGames.Spyro3) != false;
        }
        sources.Changed += SyncRewards;
        SyncRewards();
        var right = new StackPanel { Spacing = 4, Width = 400 };
        right.Children.Add(Label("Levels made anew"));
        right.Children.Add(Note("Ticked levels are made anew in their own places: the doorways that led to them lead to the new levels, and each keeps what the game counted there."));
        var setTreasure = new CheckBox { Name = "RandomGameEditTreasure", Content = "Set treasure targets by level", IsChecked = previous?.TreasureByLevel is { Count: > 0 } };
        ToolTip.SetTip(setTreasure, "Enter a gem value target for a level you are rebuilding. Blank targets share the remaining treasure in that world. The world's total stays the same for balloon routes and 100%.");
        right.Children.Add(setTreasure);
        var treasureBoxes = new Dictionary<int, NumericUpDown>();
        var list = new StackPanel { Name = "RandomGameLevels", Spacing = 1 };
        var boxes = new Dictionary<int, CheckBox>();
        var chosen = (previous?.Levels ?? [.. RandomGameSlots.Ordinary]).ToHashSet();
        string[] worlds = ["", "Artisans", "Peace Keepers", "Magic Crafters", "Beast Makers", "Dream Weavers", "Gnasty's World"];
        foreach (var world in RandomGameSlots.SpyroTheDragon.GroupBy(s => s.LevelId / 10))
        {
            list.Children.Add(new TextBlock { Text = worlds[world.Key], FontWeight = FontWeight.SemiBold, FontSize = 12, Margin = new Thickness(0, 6, 0, 0) });
            foreach (var slot in world)
            {
                string? kept = RandomGameSlots.Kept(slot);
                var box = new CheckBox
                {
                    Name = $"RandomGameLevel{slot.LevelId}", FontSize = 12, Margin = new Thickness(12, 0, 0, 0), IsChecked = kept == null && chosen.Contains(slot.LevelId), IsEnabled = kept == null,
                    Content = slot.Role == RandomGameRole.Level ? slot.Name : $"{slot.Name} ({slot.Role switch { RandomGameRole.Homeworld => "homeworld", RandomGameRole.Boss => "boss", RandomGameRole.Bonus => "bonus level", _ => "flight: stays" }})",
                };
                ToolTip.SetTip(box, kept ?? $"{slot.Name}'s place, {RandomGameRoleWords(slot)}: {Count(slot.Dragons, "dragon", "dragons")}, {Count(slot.Eggs, "egg thief", "egg thieves")}, {slot.Treasure:N0} treasure" +
                    (slot.LockedChest ? ", a locked chest and its key" : "") + ".");
                ToolTip.SetShowOnDisabled(box, true);
                boxes[slot.LevelId] = box;
                var row = new DockPanel();
                if (kept == null && slot.Role != RandomGameRole.Bonus)
                {
                    var target = new NumericUpDown
                    {
                        Name = $"RandomGameTreasure{slot.LevelId}", Width = 105, Minimum = 0, Maximum = 12000, Increment = 25,
                        FormatString = "0", Value = previous?.TreasureByLevel?.TryGetValue(slot.LevelId, out int value) == true ? value : null,
                        IsVisible = setTreasure.IsChecked == true, IsEnabled = box.IsChecked == true,
                    };
                    ToolTip.SetTip(target, $"Treasure value for {slot.Name}. Its original value is {slot.Treasure:N0}.");
                    DockPanel.SetDock(target, Dock.Right);
                    row.Children.Add(target);
                    treasureBoxes.Add(slot.LevelId, target);
                }
                row.Children.Add(box);
                list.Children.Add(row);
            }
        }
        right.Children.Add(new ScrollViewer { Content = list, MaxHeight = 380 });
        var quick = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var ordinary = NewButton("Ordinary Levels"); ordinary.Name = "RandomGameOrdinary";
        var everything = NewButton("Everything That Can Be"); everything.Name = "RandomGameEverything";
        ToolTip.SetTip(everything, "Every place but the flights, Gnasty's World and Gnasty Gnorc's level (the ending): the homeworlds (Random Homeworld), the other bosses' levels and Gnasty's Loot too.");
        quick.Children.Add(ordinary); quick.Children.Add(everything);
        right.Children.Add(quick);

        var totals = new TextBlock { Name = "RandomGameTotals", TextWrapping = TextWrapping.Wrap, FontSize = 13, MaxWidth = 780 };
        var planNote = new TextBlock { Name = "RandomGamePlanNote", TextWrapping = TextWrapping.Wrap, FontSize = 12, Opacity = 0.8, MaxWidth = 780 };
        var logicLine = new TextBlock { Name = "RandomGameLogicPlan", TextWrapping = TextWrapping.Wrap, FontSize = 12, MaxWidth = 780 };
        var endGoal = ProjectEndGoalForLogic(_workspace.RootPath);

        RandomGameOptions Read()
        {
            var (kinds, terrainChoices) = terrain();
            long seed = long.TryParse(seedBox.Text?.Trim(), out long s) && s > 0 ? s : 1;
            return new RandomGameOptions
            {
                Seed = seed, Difficulty = (LevelDifficulty)Math.Clamp(difficulty.SelectedIndex, 0, 3),
                Sources = sources.Value, Kinds = sources.Value != null ? LookGames.AllGames : kinds, Terrain = sources.Value != null && terrainChoices != null ? terrainChoices with { Style = null } : terrainChoices,
                Looks = sources.Value != null ? LookGames.AllGames : looks[Math.Clamp(look.SelectedIndex, 0, looks.Count - 1)].Games,
                SceneryFrom = sceneryChoices[Math.Clamp(scenery.SelectedIndex, 0, sceneryChoices.Length - 1)].From, Places = ChosenPlaces(fromGames),
                BothGamesObjects = sources.Value?.Uses(SceneryGame.Spyro2) ?? objectsFrom.SelectedIndex >= 1 && (spyro2Disc || yotdDisc), AllGamesObjects = sources.Value?.Uses(SceneryGame.YearOfTheDragon) ?? objectsFrom.SelectedIndex == 2 && yotdDisc,
                GemSource = sources.Value?.GemChoice() ?? (RandomGemSource)Math.Max(0, gemsFrom.SelectedIndex),
                DragonRescues = (int?)dragonsCount.Value,
                TreasureByLevel = setTreasure.IsChecked == true
                    ? treasureBoxes.Where(t => boxes[t.Key].IsChecked == true && t.Value.Value.HasValue)
                        .ToDictionary(t => t.Key, t => (int)t.Value.Value!.Value)
                    : null,
                ObjectsFollowLook = followLook.IsEnabled && followLook.IsChecked == true,
                FitEncounters = size.SelectedIndex == 3,
                Size = size.SelectedIndex switch { 1 => LevelSize.Small, 2 => LevelSize.Medium, _ => null },
                Swimming = swim.IsChecked,
                Levels = [.. boxes.Where(b => b.Value.IsChecked == true && b.Value.IsEnabled).Select(b => b.Key).Order()],
                Orbs = sources.Value?.Count(SceneryGame.Spyro2, (int?)orbs.Value, boxes.Count(b => b.Value.IsChecked == true && b.Value.IsEnabled)) ?? (spyro2Disc ? (int)(orbs.Value ?? 0) : 0),
                YotdEggs = sources.Value?.Count(SceneryGame.YearOfTheDragon, (int?)eggs.Value, boxes.Count(b => b.Value.IsChecked == true && b.Value.IsEnabled)) ?? (yotdDisc ? (int)(eggs.Value ?? 0) : 0), Powers = spyro2Disc && powers.IsChecked == true,
                Turns = previous != null && previous.Seed == seed ? previous.Turns : null, NewSongs = sources.NewSongs,
            };
        }
        Button cancel = NewButton("Cancel"), make = NewButton("Make Game");
        cancel.Name = "RandomGameCancel"; make.Name = "RandomGameMake";
        StyleModernPrimaryButton(make, ModernBlue, 132);
        void Show()
        {
            var plan = RandomGamePlanner.Make(Read());
            LastRandomGamePlanForTesting = plan;
            bool tooManyRescues = plan.Options.DragonRescues is int requested && requested > plan.Levels.Sum(l => l.Dragons);
            var (core, bonus) = plan.Percent();
            totals.Text = $"{Count(plan.Levels.Count, "level", "levels")} made anew. The whole game: {plan.DescribeTotals()}. Everything found: {core}%" +
                (bonus > core ? $" ({bonus}% with Gnasty's Loot's treasure)." : ".");
            int dragons = plan.Levels.Sum(l => l.Dragons), thieves = plan.Levels.Sum(l => l.Thieves), locked = plan.Levels.Count(l => l.LockedChest);
            planNote.Text = plan.Levels.Count == 0 ? "Tick at least one level." :
                $"The new levels hold {Count(dragons, "dragon", "dragons")}, {Count(thieves, "egg thief", "egg thieves")}, {plan.Levels.Sum(l => l.Treasure):N0} treasure and {Count(locked, "locked chest", "locked chests")} with their keys" +
                (plan.Levels.Sum(l => l.Orbs) is > 0 and var o ? $", and {Count(o, "orb", "orbs")}" : "") + (plan.Levels.Sum(l => l.YotdEggs) is > 0 and var e ? $", {Count(e, "Year of the Dragon egg", "Year of the Dragon eggs")}" : "") +
                ". " + (plan.Kept.Any(k => k.Slot.Role == RandomGameRole.Flight) ? "The flight levels stay: Spyro flies the whole time there, and a random level is walked. " : "") +
                string.Join(" ", plan.Kept.Where(k => k.Slot.Role != RandomGameRole.Flight && RandomGameSlots.Kept(k.Slot) != null).Select(k => k.Why)) +
                " Levels made anew lose what you built in those places (a recovery copy of each is kept).";
            // The randomizer's logic: the plan (everything in its place) must reach every boss, the ending and every level.
            var planned = plan.Levels.Count == 0 ? null : RandomGamePlanLogic(plan, endGoal);
            logicLine.Text = plan.TreasureRefusal ?? (tooManyRescues ? $"The selected levels have {plan.Levels.Sum(l => l.Dragons)} rescue scenes available. Lower the total or select more levels."
                : planned == null ? "" : planned.Finishable ? planned.Line + " Once made, the game is checked again with what each level really holds." : planned.Refusal);
            logicLine.Foreground = plan.TreasureRefusal != null || tooManyRescues || planned?.Finishable == false ? new SolidColorBrush(Color.FromRgb(170, 60, 40)) : null;
            bool validSeed = ValidRandomGameSeed(seedBox, seedError);
            make.IsEnabled = refusal == null && plan.TreasureRefusal == null && plan.Levels.Count > 0 && planned?.Finishable != false && !tooManyRescues && validSeed;
        }
        seedBox.TextChanged += (_, _) => Show();
        foreach (var c in new[] { difficulty, look, scenery, objectsFrom, size }.Concat(terrainControls)) c.SelectionChanged += (_, _) => Show();
        swim.IsCheckedChanged += (_, _) => Show();
        sources.Changed += Show;
        orbs.ValueChanged += (_, _) => Show(); eggs.ValueChanged += (_, _) => Show(); dragonsCount.ValueChanged += (_, _) => Show();
        setTreasure.IsCheckedChanged += (_, _) =>
        {
            foreach (var target in treasureBoxes.Values) target.IsVisible = setTreasure.IsChecked == true;
            Show();
        };
        foreach (var (id, box) in boxes) box.IsCheckedChanged += (_, _) =>
        {
            if (treasureBoxes.TryGetValue(id, out var target)) target.IsEnabled = box.IsChecked == true;
            Show();
        };
        foreach (var target in treasureBoxes.Values) target.ValueChanged += (_, _) => Show();
        ordinary.Click += (_, _) => { foreach (var (id, b) in boxes) if (b.IsEnabled) b.IsChecked = RandomGameSlots.Ordinary.Contains(id); Show(); };
        everything.Click += (_, _) => { foreach (var b in boxes.Values) if (b.IsEnabled) b.IsChecked = true; Show(); };

        var columns = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 24, Children = { left, right } };
        var content = new StackPanel { Margin = new Thickness(20, 16, 20, 8), Spacing = 10 };
        content.Children.Add(new TextBlock { Text = "Make a random game", FontSize = 20, FontWeight = FontWeight.SemiBold });
        content.Children.Add(new TextBlock
        {
            TextWrapping = TextWrapping.Wrap, MaxWidth = 780, HorizontalAlignment = HorizontalAlignment.Left, FontSize = 13,
            Text = "Choose the levels to rebuild from one seed. Each keeps its gem total, rescues, thieves, keys and exits. Portals keep their destinations. Use Create BIN to export the game.",
        });
        if (refusal != null) content.Children.Add(new TextBlock { Name = "RandomGameRefusal", Text = refusal, TextWrapping = TextWrapping.Wrap, Foreground = new SolidColorBrush(Color.FromRgb(170, 60, 40)), MaxWidth = 780 });
        content.Children.Add(columns);
        var footer = new StackPanel { Margin = new Thickness(20, 6, 20, 16), Spacing = 8 };
        footer.Children.Add(totals); footer.Children.Add(planNote); footer.Children.Add(logicLine);
        // A game made before: one of its levels again (the others stay).
        ComboBox? again = null; CheckBox? anotherWay = null; Button? remake = null;
        var made = previous?.Made.Where(m => m.Made).OrderBy(m => m.LevelId).ToList() ?? [];
        if (made.Count > 0)
        {
            again = Combo("RandomGameAgainLevel", made.Select(m => (object)$"{m.Name} (in {m.Place}'s place)"));
            anotherWay = new CheckBox { Name = "RandomGameAgainAnotherWay", Content = "Another way (a new seed for it alone)", IsChecked = true };
            remake = NewButton("Make It Again"); remake.Name = "RandomGameAgain";
            ToolTip.SetTip(remake, "Makes this one level again, with the game's choices; the other levels stay as they are.");
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { new TextBlock { Text = "One level again:", VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeight.SemiBold }, again, anotherWay, remake } };
            again.Width = 300; again.HorizontalAlignment = HorizontalAlignment.Left;
            remake.IsEnabled = refusal == null;
            footer.Children.Add(row);
        }
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right, Children = { cancel, make } };
        footer.Children.Add(actions);
        var body = new DockPanel();
        var footerFrame = new Border { BorderBrush = new SolidColorBrush(Color.FromArgb(40, 0, 0, 0)), BorderThickness = new Thickness(0, 1, 0, 0), Child = footer };
        DockPanel.SetDock(footerFrame, Dock.Bottom);
        body.Children.Add(footerFrame);
        body.Children.Add(new ScrollViewer { Name = "RandomGameScroll", Content = content, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled });
        var dialog = new Window
        {
            Name = "RandomGameDialog", Title = "Random Game", Width = 840, SizeToContent = SizeToContent.Height, CanResize = true, MinHeight = 360,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Content = body,
        };
        if (ScreenFit.MaxHeightOver(this) is { } tallest) dialog.MaxHeight = tallest;
        Show();
        RandomGameRequest? answer = null;
        cancel.Click += (_, _) => dialog.Close();
        make.Click += (_, _) => { ChooseSparxTreasure(sparx.IsChecked == true); ChooseSkillPoints(skills.IsChecked == true); answer = new(Read()); dialog.Close(); };
        if (remake != null)
            remake.Click += (_, _) =>
            {
                var m = made[Math.Clamp(again!.SelectedIndex, 0, made.Count - 1)];
                answer = new(previous!.Options(), m.LevelId, anotherWay!.IsChecked == true);
                dialog.Close();
            };
        await dialog.ShowDialog(this);
        return answer;
    }

    /// <summary>Makes the game the window asked for, place after place (or the one place asked to be made again), and keeps
    /// what each got in random-game.json after each place (stopping keeps the places made so far).</summary>
    /// <param name="quiet">No window when it is done (Fix It For Me making one place again).</param>
    private async Task MakeRandomGameAsync(RandomGameRequest request, RandomGameRecord? previous, bool quiet = false)
    {
        if (RandomGameRefusal() is { } why) { _statusText.Text = why; return; }
        using var hatchling = UseProjectCrossoverHatchling();
        string root = _workspace.RootPath;
        var options = request.Options;
        RandomGameRecord record;
        if (request.Only is int only && previous != null)
        {
            // One place again: the game as it was, that place another way when asked (another seed for it alone).
            options = previous.Options();
            if (request.AnotherWay)
            {
                var turns = new Dictionary<int, int>(options.Turns ?? new Dictionary<int, int>()) { [only] = options.TurnOf(only) + 1 };
                options = options with { Turns = turns };
            }
            record = RandomGameRecord.From(options, "spyro1", previous.Made);
        }
        else record = RandomGameRecord.From(options, "spyro1");
        var plan = RandomGamePlanner.Make(options);
        if (plan.TreasureRefusal is { } targetProblem) { _statusText.Text = "Random Game: " + targetProblem; return; }
        int asked = plan.Levels.Count(l => request.Only == null || l.LevelId == request.Only);
        if (asked == 0) { _statusText.Text = "Random Game: no level to make (tick at least one)."; return; }
        // Shown from the press on Make: the first time, the other games' looks are measured before the first level.
        _randomGameStop = false;
        using var progress = new CampaignProgress(this, "", "Spyro the Dragon", asked,
            "Stopping keeps the finished levels. Campaign checks run after all levels are built.",
            RandomGameChoiceForTesting == null, () => _randomGameStop = true);
        var progressText = progress.Text;
        _statusText.Text = RandomGameChoosingWords;
        // Each level's kind and look dealt across the games asked for, none twice (RandomGameDeal); its song from its
        // look's game where a free song place takes it.
        var dealt = await DealRandomGameAsync(options, [.. plan.Levels.Select(l => (l.LevelId, l.Level))],
            m => _statusText.Text = progressText.Text = m + " (from your disc, only the first time)");
        if (_workspace.RootPath != root) return;
        // Stopped before any level: the game made before keeps its record.
        if (_randomGameStop) { _statusText.Text = "Random Game stopped. Nothing was changed."; return; }
        plan = plan with { Levels = [.. plan.Levels.Select(l => dealt.TryGetValue(l.LevelId, out var d) ? l with { Level = d.Options } : l)] };
        var songsGiven = new HashSet<int>();
        var levels = plan.Levels.Where(l => request.Only == null || l.LevelId == request.Only).ToList();
        // The randomizer's logic: the game as planned (everything in its place) must be finishable before anything is made.
        if (request.Only == null && RandomGamePlanLogic(plan, ProjectEndGoalForLogic(root)) is { Finishable: false } planned)
        { _statusText.Text = "Random Game: " + planned.Refusal; return; }
        record.Save(root);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        EditorDiagnostics.RecordAction($"Random Game: seed {options.Seed}, {levels.Count} levels");
        int done = 0;
        RandomGameLogicOutcome? logic = null;
        string powerWords = "";
        // Treasure a place had no save rows for (a place the game filled to the brim, Ice Cavern's or Dark Passage's, keeps
        // its own objects' rows) goes to the next roomy level of the SAME world, so the game still comes to 12,000 for 100%
        // and no balloonist (nor Gnasty's Loot) asks for treasure that now lies beyond him; a locked chest with its key
        // that found no room goes with it. What no place of its world takes is the logic's to place (below).
        var carry = new Spyro1Carry();
        int Room(RandomGameLevel l) => RandomGameRoom(l);
        // The places with the fewest save rows free first, so what they have no room for can go to roomier levels after;
        // homeworlds after the levels: a homeworld's doorways carry whole copies of their levels' skies, so it is measured
        // against a PlayStation's 2 MB with the skies its levels were given.
        levels = [.. levels.OrderBy(l => l.Homeworld ? 1 : 0).ThenBy(Room).ThenBy(l => l.LevelId)];
        try
        {
            foreach (var level in levels)
            {
                if (_randomGameStop || _workspace.RootPath != root) break;
                string line = $"Random Game: {++done} of {levels.Count}: a new level in {level.Slot.Name}'s place…";
                _statusText.Text = line;
                progress.Begin(done, level.Slot.Name);
                progressText.Text = "Generating the terrain…";
                // One place made again: what the game asked of it before (its own treasure and any it took over).
                var before = request.Only is null ? null : previous?.Made.FirstOrDefault(m => m.LevelId == level.LevelId);
                int wanted = before?.TreasureWanted ?? level.Treasure;
                bool roomy = Room(level) >= RandomGameRoomyRows && level.Slot.Role != RandomGameRole.Bonus;
                // Orbs and Year of the Dragon eggs a place had no room for go the same way (12 at most a level).
                var take = roomy && request.Only == null
                    ? carry.Take(level.LevelId, RandomGamePlanner.MostPerLevel - level.Orbs, RandomGamePlanner.MostPerLevel - level.YotdEggs, canTakeLockedChest: !level.LockedChest,
                        canTakeTreasure: options.TreasureByLevel?.ContainsKey(level.LevelId) != true)
                    // (A place with rows for a few more objects but not for treasure takes a locked chest with its key.)
                    : request.Only == null && !level.LockedChest && Room(level) >= RandomGameChestRows && level.Slot.Role != RandomGameRole.Bonus ? carry.TakeLockedChest(level.LevelId)
                    : Spyro1Carry.Owed.None;
                int extra = take.Treasure;
                int orbsWanted = before != null ? Math.Max(level.Orbs, before.OrbsWanted) : level.Orbs + take.Orbs;
                int eggsWanted = before != null ? Math.Max(level.YotdEggs, before.YotdEggsWanted) : level.YotdEggs + take.Eggs;
                bool chestOf = take.LockedChests.Count > 0;
                string? carried = extra > 0 || chestOf ? $"It holds {(extra > 0 ? $"{extra:N0} more treasure than its place had" : "")}{(extra > 0 && chestOf ? " and " : "")}" +
                    $"{(chestOf ? $"{RandomGameSlots.Find(take.LockedChests[0])?.Name}'s locked chest with its key" : "")}: what {take.From} had no room for." : null;
                string? chestWent = before?.Notes.FirstOrDefault(n => n.StartsWith(PairWentNote, StringComparison.Ordinal));
                bool? chestWanted = chestWent != null ? false : chestOf || before?.LockedChestWanted == true ? true : null;
                var result = await MakeRandomGameLevelAsync(level, options, s => progressText.Text = s, wanted + extra, carried, orbsWanted, eggsWanted, chestWanted,
                    dealt.GetValueOrDefault(level.LevelId)?.SongGame, songsGiven);
                if (chestWent != null) result = result with { Notes = [.. result.Notes, chestWent] };
                // What it could not hold goes on (a chest it took and could not hold, as its own place's).
                carry.Owe(level.LevelId, level.Slot.Name, result.TreasureWanted - result.Treasure, result.OrbsWanted - result.Orbs, result.YotdEggsWanted - result.YotdEggs,
                    lockedChest: level.LockedChest && !result.LockedChest);
                if (chestOf && !result.LockedChest) carry.Owe(take.LockedChests[0], RandomGameSlots.Find(take.LockedChests[0])?.Name ?? "", 0, lockedChest: true);
                record = record.With(result);
                if (chestOf && result.LockedChest && record.Made.FirstOrDefault(m => m.LevelId == take.LockedChests[0]) is { } giver)
                    record = record.With(giver with { Notes = [.. giver.Notes, $"Its locked chest and key went to {level.Slot.Name}."] });
                record.Save(root);
                EditorDiagnostics.RecordAction($"Random Game: {level.Slot.Name}: {result.Name}, treasure {result.Treasure}/{result.TreasureWanted}, dragons {result.Dragons}/{result.DragonsWanted}, thieves {result.Thieves}/{result.ThievesWanted}{(result.Notes.Count > 0 ? ": " + string.Join(" ", result.Notes) : "")}");
            }
            // The randomizer's logic: the game as made (each place's real contents) must be finishable; while not, what
            // may move is moved, the offending level made again with other seeds, then its place keeps the game's level.
            if (!_randomGameStop && _workspace.RootPath == root)
            {
                progress.CheckCampaign();
                progressText.Text = "Random Game: checking that every boss, the ending and every level can be reached…";
                logic = await RandomGameLogicAfterMakingAsync(record, s => progressText.Text = "Random Game: " + s, request.Only);
                record = RandomGameRecord.Read(root) ?? record;
            }
            // Power-ups in some levels and the shrine in the new world (MainWindow.Spyro1Powers.cs), each level measured again.
            if (!_randomGameStop && _workspace.RootPath == root && request.Options.Powers && request.Only == null)
            {
                progressText.Text = "Random Game: power-ups and the power shrine…";
                powerWords = await Spyro1RandomGamePowersAsync(record, request.Options.Seed);
            }
        }
        finally
        {
            progress.Dispose();
            LastRandomGameForTesting = record;
        }
        // Back to where the game starts (New Game starts in Artisans or what stands in its place).
        if (_retailCatalog.FindByKey("artisans") is { } artisans && _workspace.RootPath == root) await OpenLevelForRandomGameAsync(artisans);
        string summary = RandomGameSummary(record, plan);
        _statusText.Text = (_randomGameStop ? "Random Game stopped: " : "Random Game made: ") + summary + $" ({clock.Elapsed.TotalMinutes:0.#} min.) " +
            (logic == null ? "" : logic.Words + " ") + (powerWords.Length > 0 ? powerWords + " " : "") + (logic?.Finishable == false ? "Create BIN will stop until it can be finished." : "Create BIN puts the whole game on a disc.");
        RefreshGameNavigator();
        if (!quiet && RandomGameChoiceForTesting == null) await ShowRandomGameMadeAsync(record, plan, logic);
    }

    /// <summary>Create BIN: the levels of the game that Random Game made (its record names them, and the saved level still has
    /// the name it was made with) must fit a PlayStation's 2 MB in every memory setting; the last memory step refuses one
    /// that does not (<see cref="NativeExtendedRam.ApplyForExport"/>), before the disc is written.</summary>
    private void RequireRandomGameLevelsFitPlayStation(GameRam.Scope memory, IEnumerable<SceneDocument> saved)
    {
        RandomGameRecord? record;
        try { record = RandomGameRecord.Read(_workspace.RootPath); }
        catch (Exception e) when (e is IOException or InvalidDataException or System.Text.Json.JsonException or UnauthorizedAccessException) { return; }
        if (record == null) return;
        foreach (var scene in saved)
            if (scene.TargetBinding is { } at && record.Made.FirstOrDefault(m => m.LevelId == at.LevelId) is { Made: true } m && !KeptOwnLevel(m) &&
                string.Equals(m.Name, scene.Name, StringComparison.Ordinal))
                memory.RequirePlayStation(at.LevelId, $"{scene.Name}, the level Random Game made in {m.Place}'s place,");
    }

    /// <summary>Fix It For Me for a level Random Game made that does not fit a PlayStation's 2 MB
    /// (<see cref="NativeExtendedRam.PlayStationRefusal"/>): that place made again the same way (its own seed) under the rule
    /// that every level Random Game makes fits 2 MB (smaller, then with only its own kinds of object), or given back the
    /// game's own level when none fits.</summary>
    private async Task<(bool Done, string Message)> RemakeRandomPlaceForMeAsync(int levelId)
    {
        string root = _workspace.RootPath;
        if (RandomGameRecord.Read(root) is not { } previous || RandomGameSlots.Find(levelId) is not { } slot || previous.Made.All(m => m.LevelId != levelId))
            return (false, "The project has no Random Game level in that place to make again: make it fit by hand (fewer objects, or a smaller level).");
        await MakeRandomGameAsync(new RandomGameRequest(previous.Options(), levelId), previous, quiet: true);
        var made = RandomGameRecord.Read(root)?.Made.FirstOrDefault(m => m.LevelId == levelId);
        if (made is not { Made: true }) return (false, $"{slot.Name}'s level could not be made again: {_statusText.Text}");
        if (KeptOwnForRoom(made)) return (true, $"{slot.Name} keeps the game's own level: no level made there fits a PlayStation's 2 MB (the one made is kept in your project; More › Left Out of the Game… shows it).");
        // (Made again under the rule, its room was measured: a record without it is the one from before.)
        if (made.PlayStationRoom is not int room || room < RandomGamePlayStationMargin) return (false, $"{slot.Name}'s level could not be made again to fit 2 MB: {_statusText.Text}");
        return (true, $"{slot.Name}'s level was made again to fit a PlayStation's 2 MB: {made.Name} ({made.Size.ToString().ToLowerInvariant()}" +
            (made.PlayStationRoom is int left ? $", {left / 1024.0:0.#} KB to spare" : "") + ").");
    }

    /// <summary>What a run of the game gave, in words: each kind's whole-game total as the new levels and the places kept
    /// hold it, and the places that did not get everything they were to hold.</summary>
    internal static string RandomGameSummary(RandomGameRecord record, RandomGamePlan plan)
    {
        // (A place the game's logic gave back its own level counts as kept.)
        var made = record.Made.Where(m => m.Made && !KeptOwnLevel(m)).ToList();
        var kept = RandomGameSlots.SpyroTheDragon.Where(s => !made.Any(m => m.LevelId == s.LevelId)).ToList();
        int treasure = made.Sum(m => m.Treasure) + kept.Where(s => s.Role != RandomGameRole.Bonus).Sum(s => s.Treasure) - made.Where(m => m.LevelId == 64).Sum(m => m.Treasure);
        int dragons = made.Sum(m => m.Dragons) + kept.Sum(s => s.Dragons), eggs = made.Sum(m => m.Thieves) + kept.Sum(s => s.Eggs);
        int orbs = made.Sum(m => m.Orbs), yotd = made.Sum(m => m.YotdEggs);
        List<string> parts = [$"{Count(made.Count, "level", "levels")} made anew", $"treasure {treasure:N0} of 12,000", $"dragons {dragons} of {plan.Total(ObjectiveLedger.Dragon.Id)?.Total ?? 80}", $"eggs {eggs + yotd} of {12 + plan.Levels.Sum(l => l.YotdEggs)}"];
        if (plan.Levels.Sum(l => l.Orbs) is > 0 and var wantedOrbs) parts.Add($"orbs {orbs} of {wantedOrbs}");
        var short_ = made.Where(m => !m.Complete).Select(m => m.Place).ToList();
        // A locked chest with its key is moved with its place's treasure when the place had no room; one that found no
        // place anywhere is said plainly.
        var chestsLost = made.Where(m => m.LockedChestWanted && !m.LockedChest && !m.Notes.Any(n => n.StartsWith(PairWentNote, StringComparison.Ordinal))).Select(m => m.Place).ToList();
        int chests = RandomGameSlots.SpyroTheDragon.Count(s => s.LockedChest);
        string failed = string.Join(", ", record.Made.Where(m => !m.Made).Select(m => m.Place));
        string ownLevel = string.Join(", ", record.Made.Where(m => m.Made && KeptOwnLevel(m) && !KeptOwnForRoom(m)).Select(m => m.Place));
        string ownRoom = string.Join(", ", record.Made.Where(m => m.Made && KeptOwnForRoom(m)).Select(m => m.Place));
        return string.Join(", ", parts) + "." + (short_.Count > 0 ? $" Short of what their places held: {string.Join(", ", short_)} (see Random Game… for each)." : "") +
            (failed.Length > 0 ? $" Not made (they stay as they were): {failed}." : "") +
            (ownLevel.Length > 0 ? $" Keeping the game's own level, so the game can be finished: {ownLevel}." : "") +
            (ownRoom.Length > 0 ? $" Keeping the game's own level, because no level made there fits a PlayStation's 2 MB: {ownRoom}." : "") +
            (chestsLost.Count > 0 ? $" {string.Join(" and ", chestsLost)}'s locked chest{(chestsLost.Count == 1 ? "" : "s")} and key{(chestsLost.Count == 1 ? "" : "s")} could not go in anywhere: the game has {chests - chestsLost.Count} locked chests, not {chests}." : "");
    }

    /// <summary>Opens a level of the game in the editor and waits until it is ready to work on.</summary>
    private async Task<bool> OpenLevelForRandomGameAsync(LevelDefinition level)
    {
        if ((HasUnsavedTerrainEdits() || HasUnsavedMobyEdits()) && !await SaveCurrentEditsAsync()) return false;
        if (_currentLevel?.Key != level.Key || _currentGeometry == null) await SelectLevelAsync(level);
        for (int wait = 0; wait < 2400; wait++)
        {
            if (!_loadingLevel && _levelSelectionAsyncInFlight == 0 && _currentLevel?.Key == level.Key && _currentGeometry != null) return true;
            await Task.Delay(50);
        }
        return false;
    }

    /// <summary>One place's level: the random level in its place, then its objects so it keeps its role; when Create BIN
    /// would refuse the arrangement, placed again another way, then the level made again small.</summary>
    /// <summary>The open built level's model registrations as its objects compose (a level holds 63; Create BIN adds a few of
    /// its own for the game's features), or null when the composition can't be tried.</summary>
    /// <para>Room: the bytes the composed level leaves below a PlayStation's 2 MB limit (<see cref="GameRam.LowLimit"/>,
    /// negative when it ends past it), its whole load counted (overlay, level data, models and its objects' layout) whatever
    /// the memory setting.</para>
    internal async Task<(int? Used, string? Error, long? Room)> RandomGameModelSlotsAsync()
    {
        if (_freshSceneDocument == null) return (null, null, null);
        try
        {
            var (_, lib, _) = await EnsureUniversalCatalogAsync();
            var compilation = await CaptureFreshNativeAsync();
            var special = UniversalSpecials(ResolveUniversalJapaneseSource(), lib);
            var placements = CurrentUniversalPlacements();
            var (result, error) = await Task.Run(() => DryRunFresh(compilation, lib, placements, special));
            if (result == null) return (null, error, null);
            var data = new Spyro.Editor.Core.Universal.UniversalLevelData(result.LevelData);
            long swim = 0;
            if (NativeSwimming.Applies(_freshSceneDocument))
            {
                // The composed terrain and prepared material table are also what Create BIN uses to size the controller.
                int controller = compilation is NativeClearedLevelCompilation replacement
                    ? NativeSwimming.RoomNeededFor(result.LevelData, NativeSwimming.LiquidKinds(replacement.Document))
                    : NativeSwimming.RoomNeeded;
                swim = controller + RandomGameSwimAnimationRoom();
            }
            else if (NativeSwimming.LiquidsMove(_freshSceneDocument))
                swim = NativeSwimming.LiquidRoomNeeded;
            return (data.Registrations().Count, error, RandomGamePlayStationRoom(result.Ram, data) - swim);
        }
        catch (Exception e) when (e is IOException or InvalidDataException or InvalidOperationException or UnauthorizedAccessException) { return (null, e.Message, null); }
    }

    /// <summary>The bytes a composed level leaves below a PlayStation's 2 MB limit (negative: past it). In the 8 MB layout the
    /// composer's end is what loads below the draw buffers, so the objects' layout (the scene) is added back.</summary>
    internal static long RandomGamePlayStationRoom(Spyro.Editor.Core.Universal.UniversalRamBudget ram, Spyro.Editor.Core.Universal.UniversalLevelData composed) =>
        (long)GameRam.LowLimit - ram.FinalEnd - (ram.ExtendedRam ? GameRam.SceneBytes(composed) : 0);

    /// <summary>Every level Random Game makes fits a PlayStation's 2 MB, whatever the project's memory setting, so the game
    /// plays on a normal console and in DuckStation as it comes (2026-11-29: seed 4242's Dream Weavers fitted only the 8 MB
    /// layout and locked up a 2 MB console on its first frame). A level is made with this many bytes to spare at least: what
    /// Create BIN adds after the editor's own composition (measured: see <see cref="RandomGameMade.PlayStationRoom"/>).</summary>
    internal const int RandomGamePlayStationMargin = 4096;
    /// <summary>The words of the leave-out (and the record's note) when no level made in a place fits 2 MB.</summary>
    internal const string KeptOwnRoomNote = "keeps the game's own level: no level made there fits a PlayStation's 2 MB";
    internal const string FewerEdgeWallsNote = "Left out some of the invisible walls at the level's outer edge to fit its memory: Spyro may be able to climb over it somewhere.";
    internal static bool KeptOwnForRoom(RandomGameMade m) => m.Notes.Any(n => n.Contains(KeptOwnRoomNote, StringComparison.Ordinal));
    /// <summary>The composer's words when a level's objects do not fit its game RAM (<see cref="UniversalMobyComposer"/>).</summary>
    internal const string RandomGameNoRoomWords = "does not have enough game RAM";
    /// <summary>A borrowed level's enemies that none of them stand on the new ground (patrols too long for it).</summary>
    private const string NoBorrowedEnemies = "none of the selected enemies could be placed";
    /// <summary>The start of the note of a place whose level as made Create BIN may refuse (and Fix It For Me leave out).</summary>
    internal const string MayLeaveOutNote = "Create BIN may leave this level out: ";

    /// <summary>Model registrations a level made anew may use (of 63), leaving room for what Create BIN adds.</summary>
    internal const int RandomGameModelSlots = 61;

    /// <summary>A level with at least this many save rows free after its place's own takes treasure another place had no
    /// room for.</summary>
    internal const int RandomGameRoomyRows = 90;
    /// <summary>A level with at least this many save rows free (its own objects' rows aside) takes a locked chest with its key
    /// another place of its world had no room for (four rows more).</summary>
    internal const int RandomGameChestRows = 60;
    /// <summary>The save rows a place leaves for new objects (its own objects' rows stay).</summary>
    internal int RandomGameRoom(RandomGameLevel l) => 256 - (_retailCatalog.FindByKey(l.Slot.Key)?.SourceRecordCount ?? 256);

    /// <summary>The brand-new songs the other levels of a Spyro the Dragon game play so far, and which are in this one's homeworld.</summary>
    private IReadOnlyCollection<NewSongNeighbour> NewSongsBeside(IEnumerable<RandomGameMade> made, RandomGameSlot slot)
    {
        string root = _workspace.RootPath;
        return [.. made.Where(m => m.Made && m.LevelId != slot.LevelId)
            .Select(m => (m.LevelId, Song: RandomGameSlots.Find(m.LevelId) is { } place && SceneMusicTrack(SceneDocumentStore.PathForTarget(root, place.Key)) is { } track ? NewSong.Of(track) : null))
            .Where(m => m.Song != null).Select(m => new NewSongNeighbour(m.Song!, m.LevelId / 10 == slot.LevelId / 10))];
    }

    /// <param name="songGame">The game whose song the level plays (its look's, dealt): another game's where a free song
    /// place takes it, none given twice in the game (<paramref name="songsGiven"/>).</param>
    private async Task<RandomGameMade> MakeRandomGameLevelAsync(RandomGameLevel level, RandomGameOptions game, Action<string> progress, int treasureWanted, string? extraNote = null, int? orbsWanted = null, int? eggsWanted = null,
        bool? lockedChest = null, SceneryGame? songGame = null, ISet<int>? songsGiven = null)
    {
        var slot = level.Slot;
        // (lockedChest: a place with no locked chest of its own takes another's, with its key, that found no room there.)
        bool wantsChest = lockedChest ?? level.LockedChest;
        var made = new RandomGameMade
        {
            LevelId = slot.LevelId, Place = slot.Name, Seed = level.Level.Seed, Size = level.Level.Size, TreasureWanted = treasureWanted, DragonsWanted = level.Dragons,
            ThievesWanted = level.Thieves, OrbsWanted = orbsWanted ?? level.Orbs, YotdEggsWanted = eggsWanted ?? level.YotdEggs, LockedChestWanted = wantsChest,
        };
        List<string> notes = [];
        // Every check below (the objects' dry runs, the composition) holds the level to a PlayStation's 2 MB, whatever the
        // project's memory setting: a game Random Game makes plays on a normal console and in DuckStation as it comes.
        using var playStation = GameRam.Use(GameMemoryMode.PlayStation2MB);
        if (_retailCatalog.FindByKey(slot.Key) is not { } def || !await OpenLevelForRandomGameAsync(def))
            return made with { Notes = [$"{slot.Name} could not be opened: {_statusText.Text}"] };
        var soFar = RandomGameRecord.Read(_workspace.RootPath);
        var options = RandomGameOptions.Without(level.Level, soFar?.Made, slot.LevelId, (soFar?.Levels ?? []).Where(l => RandomGameSlots.Find(l)?.Role != RandomGameRole.Homeworld));
        // Brand-new songs: the level's own, made from its seed in the mood of what it looks like and unlike the songs of the
        // game's levels made before it, those of its own homeworld above all.
        if (game.NewSongSounds(NewSongGames()) is { } newSounds) options = options with { Music = null, NewSongSounds = newSounds, NewSongsBeside = RandomGameMade.ToldBefore(soFar?.Made, slot.LevelId, options.Seed)?.SongsBeside() ?? NewSongsBeside(soFar?.Made ?? [], slot) };
        else if (songGame is { } sg && options.Music == null && Spyro1RandomGameSong(sg, options.Theme, slot.Key, songsGiven ?? new HashSet<int>()) is int song)
        {
            options = options with { Music = song };
            songsGiven?.Add(song);
        }
        made = made with { Told = RandomGameTold.Of(options) };
        if (game.Sources != null && options.Music == null && options.NewSongSounds == null)
        {
            if (game.Sources.Music.HasFlag(SourceGames.Spyro1))
            {
                var songs = Spyro.Editor.Core.YearOfTheDragon.YotdRandomGame.Spyro1Songs.Where(n => MusicTrackCatalog.Find(n)?.IsSelectable == true).ToList();
                new LevelRandom(options.Seed).Aside("native songs").Shuffle(songs);
                int native = songs.OrderBy(n => songsGiven?.Contains(n) == true).First();
                options = options with { Music = native };
                songsGiven?.Add(native);
            }
            else notes.Add("No selected track fits the music slots here. The level keeps its default song.");
        }
        RandomLevelResult? result = null;
        // The look's own objects first; when Create BIN would refuse them in this place (another level's creatures can
        // need things of their own level: its particles, its effects), the place's own level's objects, which always
        // belong there; then the level made again small with them.
        string? refused = null;
        // (tooBig: the last refusal was the 2 MB limit; room: the bytes the level as made leaves below it.)
        bool tooBig = false;
        long? room = null;
        for (int attempt = 0; attempt < 2; attempt++)
        {
            progress(attempt == 0 ? "Making the level…" : "Making it again smaller…");
            result = await MakeRandomLevelAsync(new RandomLevelChoice(options, RandomLevelPlace.OpenLevel), null, quiet: true);
            if (result == null)
            {
                notes.Add($"The level could not be made ({_statusText.Text}).");
                if (options.Size == LevelSize.Small) break;
                options = options with { Size = LevelSize.Small };
                continue;
            }
            // (A look of Year of the Dragon, or a mix with one, brings all three games' objects, as Random Level's fill does.)
            bool yotdLook = result.Report.LookGame == SceneryGame.YearOfTheDragon || RandomLevelLooks.IsMixKey(result.Report.Theme) && RandomLevelLooks.NeedsYotd(result.Report.Theme, null);
            bool followLook = game.ObjectsFollowLook != false;
            bool both = game.BothGamesObjects || followLook && (result.Report.LookGame == SceneryGame.Spyro2 || RandomLevelLooks.IsMixKey(result.Report.Theme) || yotdLook);
            bool yotd = game.AllGamesObjects || followLook && yotdLook;
            var kinds = attempt == 0 && !string.Equals(result.Report.ObjectsLevel, slot.Key, StringComparison.OrdinalIgnoreCase)
                ? new[] { result.Report.ObjectsLevel, slot.Key } : new[] { slot.Key };
            foreach (string kindsFrom in kinds)
            {
                progress(kindsFrom == slot.Key && kinds.Length > 1 ? $"Placing {slot.Name}'s own kinds of object…" : "Placing its objects…");
                // Both model registrations and level RAM can run out. The source recipe
                // normally overrides BothGames and Yotd, so narrow the retry recipe too.
                bool lean = kindsFrom == slot.Key && (kinds.Length > 1 || attempt > 0 && refused != null);
                var sources = lean ? game.Sources?.CompactObjects() : game.Sources;
                var choice = new RandomObjectsChoice(kindsFrom, kindsFrom, 0, RandomObjectsEnemies(game.Difficulty, treasureWanted), treasureWanted, 0,
                    Thieves: level.Thieves > 0, Seed: level.ObjectsSeed, Difficulty: game.Difficulty, Scenery: !lean, BothGames: both && !lean, Orbs: made.OrbsWanted, YotdEggs: made.YotdEggsWanted, Yotd: yotd && !lean, LockedChest: wantsChest)
                { Sources = sources, GemSource = lean && sources == null ? RandomGemSource.MatchObjects : game.GemSource, DragonCount = level.Dragons, ModelBudget = RandomGameModelSlots };
                // (Whatever stops one place's objects is said for that place; the game goes on.)
                // (A level too big with the invisible walls at its edge gives those up first, then its objects.)
                while (true)
                {
                    LastRandomObjects = new Dictionary<string, int>(); LastRandomObjectsRefusal = null;
                    try { await RandomizeObjectsAsync(choice); refused = LastRandomObjectsRefusal; }
                    catch (Exception e) when (e is ArgumentException or InvalidOperationException or InvalidDataException or IOException)
                    {
                        _startBlankBusy = false; refused = "Random objects stopped: " + e.Message;
                        EditorDiagnostics.RecordException($"Random Game: {slot.Name}'s objects", e);
                    }
                    // A level near the 63 model registrations can pass here and still be refused by Create BIN, which adds a
                    // few of its own: such a level is placed again with fewer kinds.
                    // (The composer's own refusal for room, held to 2 MB here, is the 2 MB limit too.)
                    tooBig = refused?.Contains(RandomGameNoRoomWords, StringComparison.Ordinal) == true;
                    // A borrowed cast can consist entirely of fixed patrols that
                    // cannot fit the generated floor. Try the slot's own cast before
                    // accepting a silent stage, respecting the selected games.
                    if (refused == null && kindsFrom != slot.Key && slot.Role == RandomGameRole.Level &&
                        choice.Enemies > 0 && LastRandomObjects.GetValueOrDefault("enemy") == 0 &&
                        (game.Sources == null || game.Sources.Enemies.HasFlag(SourceGames.Spyro1)))
                        refused = NoBorrowedEnemies;
                    if (refused == null && await RandomGameModelSlotsAsync() is var (used, slotError, left))
                    {
                        room = left;
                        if (slotError != null || used > RandomGameModelSlots)
                            refused = slotError ?? $"its objects register {used} of a level's 63 models, too near the limit";
                        // The whole level as Create BIN will load it, against a PlayStation's 2 MB (with room for what Create BIN adds).
                        else if (left < RandomGamePlayStationMargin)
                        {
                            refused = $"{slot.Name}'s level would need {Math.Max(1, (RandomGamePlayStationMargin - left.Value + 1023) / 1024):N0} KB more game RAM than a PlayStation's 2 MB has";
                            tooBig = true;
                        }
                    }
                    if (!tooBig || _freshSceneDocument == null || RimWalls.Fewer(_freshSceneDocument) is not { } fewer) break;
                    _freshSceneDocument = fewer;
                    if (!notes.Contains(FewerEdgeWallsNote)) notes.Add(FewerEdgeWallsNote);
                }
                if (refused == null)
                {
                    if (lean) notes.Add("Used fewer types of objects to fit the level's memory and model limits.");
                    break;
                }
                string from = _retailCatalog.FindByKey(kindsFrom)?.DisplayName ?? kindsFrom;
                notes.Add((refused == NoBorrowedEnemies ? $"None of {from}'s enemies found a place here" : $"Create BIN would have refused {from}'s objects here ({refused})") +
                    (kindsFrom != slot.Key ? $": {slot.Name}'s own kinds were placed instead." : attempt == 0 ? ": the level was made again small." : "."));
            }
            if (refused == null) break;
            options = options with { Size = LevelSize.Small };
        }
        if (result == null || _freshSceneDocument == null) return made with { Notes = notes };
        if (!await SaveFreshSceneAsync()) notes.Add("The level could not be saved: " + _statusText.Text);
        // No level made here fits 2 MB, even small and with only the place's own kinds of object: the place keeps the game's
        // own level (the level made is kept in the project, left out of the game), as the game's logic gives a place back.
        string built = Spyro.Editor.Core.Persistence.ExportParts.Built(slot.Key);
        if (tooBig)
        {
            string why = $"{slot.Name} {KeptOwnRoomNote} ({refused}, even small with only its own kinds of object)";
            LeaveOut(built, why);
            notes.Add(why + ". More › Left Out of the Game… shows it.");
            refused = null;
        }
        // Made to fit: a place that kept its own level for room before (an earlier game, or Fix It For Me's remake) plays it.
        else if (LeftOutItems().FirstOrDefault(i => i.Part == built) is { } was && was.Why.Contains(KeptOwnRoomNote, StringComparison.Ordinal))
            PutBack(built);
        var placed = LastRandomObjects;
        if (slot.Role != RandomGameRole.Homeworld && placed.GetValueOrDefault("enemy") == 0)
            notes.Add("No regular enemies fit this layout and object selection. Try another seed or another enemy source.");
        var standing = _currentMobys.Where(m => !m.IsRemoved).ToList();
        int treasure = standing.Sum(m => m.TreasureValue);
        if (extraNote != null) notes.Add(extraNote);
        int saveCapacity = _freshSceneDocument.Ledger.SaveCapacity(_freshSceneDocument.TargetBinding?.NativePrefixRows ?? 0);
        if (treasure != treasureWanted) notes.Add($"Placed {treasure:N0} of {treasureWanted:N0} treasure with {saveCapacity} save rows available for added objects{(treasure < treasureWanted ? "; the remaining treasure goes to the next level with room" : "")}.");
        if (refused != null) notes.Add(MayLeaveOutNote + refused);
        if (!tooBig && game.Sources?.HuntResult(placed.GetValueOrDefault("dragonfly egg"), placed.GetValueOrDefault("Japanese sign") > 0) is { } hunt)
            notes.Add(hunt);
        int orbsIn = placed.GetValueOrDefault("Spyro 2 orb"), eggsIn = placed.GetValueOrDefault("Year of the Dragon egg");
        if (made.OrbsWanted > level.Orbs || made.YotdEggsWanted > level.YotdEggs)
            notes.Add($"It holds {made.OrbsWanted - level.Orbs + made.YotdEggsWanted - level.YotdEggs} more orbs and eggs than its share: what earlier levels had no room for.");
        if (orbsIn < made.OrbsWanted || eggsIn < made.YotdEggsWanted)
            notes.Add($"Orbs {orbsIn} of {made.OrbsWanted}, Year of the Dragon eggs {eggsIn} of {made.YotdEggsWanted} found room; the rest go to the next level with room.");
        int dragons = placed.GetValueOrDefault("dragon"), thieves = placed.GetValueOrDefault("egg thief");
        if (dragons < level.Dragons) notes.Add($"{dragons} of its {level.Dragons} dragons found room.");
        if (thieves < level.Thieves) notes.Add($"{thieves} of its {level.Thieves} egg thieves found room.");
        bool locked = placed.GetValueOrDefault("locked chest") > 0;
        if (wantsChest && !locked) notes.Add(level.LockedChest ? "Its locked chest and key could not go in with these objects: they go to the next place of its world with room." : "The locked chest and key it was to take could not go in either.");
        return made with
        {
            Name = result.Scene.Name, Seed = options.Seed, Size = options.Size, Made = true, Look = RandomLevelLookTitle(result.Report.Theme), Kind = result.Report.Style.ToString(), Places = PlacesOf(result),
            Faces = result.Scene.Surfaces.Count, Treasure = treasure, Dragons = dragons, Thieves = thieves, Orbs = orbsIn,
            YotdEggs = eggsIn, LockedChest = locked,
            Exit = placed.GetValueOrDefault("Return Home vortex") > 0 || placed.GetValueOrDefault("balloonist") > 0 || standing.Any(m => m.SourceByte36 == Spyro.Editor.Core.Universal.LevelCompletionCheck.ReturnHomeClass && m.SourceByte37 == 0),
            Doorways = _freshSceneDocument?.Portals?.Count ?? 0, Notes = notes, PlayStationRoom = room is long r ? (int)Math.Clamp(r, int.MinValue, int.MaxValue) : null,
        };
    }

    /// <summary>The game as made: each place's new level with what it holds against what the place held, the whole game's
    /// totals, and Create BIN.</summary>
    private async Task ShowRandomGameMadeAsync(RandomGameRecord record, RandomGamePlan plan, RandomGameLogicOutcome? logic = null)
    {
        string? route = logic == null ? null : logic.Words + " See random-game-route.json in the project.";
        _randomGameCreateBin = await ReviewRandomGameAsync(SceneryGame.SpyroTheDragon, "Your random game is made",
            RandomGameSummary(record, plan), record.Made,
            "Create BIN puts the campaign on one disc. New Game starts in Artisans. If a level won't fit, Fix It For Me can leave it out. Use Random Game to remake an individual level.",
            logic: route, campaignSeed: record.Seed,
            settings: new(record.Difficulty, record.Size, record.FitEncounters, record.Swimming, record.Sources) { NewSongs = record.NewSongs });
    }
}
