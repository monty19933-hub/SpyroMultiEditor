using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Spyro.Editor.Core.Diagnostics;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Logic;
using Spyro.Editor.Core.Sky;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Universal;
using Spyro.Editor.Core.YearOfTheDragon;

using Spyro.Editor.Core.Music.NewSongs;

namespace Spyro.Editor.App.Views;

/// <summary>The Year of the Dragon tab's Create › Random Objects… and Create › Random Game…:
/// <list type="bullet">
/// <item>Random Objects… places the open level's objects afresh on the ground it has (its own: its gems, gem holders,
/// animals and creatures; a new ground: all of them), from a seed, and with "All three games" swaps some of them for the
/// other games' kinds doing their jobs (<see cref="YearOfTheDragonRandomObjects"/>);</item>
/// <item>Random Game… (Year of the Dragon as the host, the same window as Spyro the Dragon's and Spyro 2's) makes every
/// ordinary level anew from one seed (<see cref="YotdRandomGame"/>): each of the sixteen gets a new ground as Random Level
/// Here makes it (or, asked to keep the grounds, its objects re-laid), the other games' kinds mixed in when asked, songs and skies
/// shuffled when asked; each keeps its eggs and its gems' total. What each level got is kept in random-game-yotd.json, so
/// one level can be made again another way.</item>
/// </list></summary>
public partial class MainWindow
{
    internal sealed record YotdRandomGameRequest(YotdRandomGameOptions Options, int? Only = null, bool AnotherWay = false);
    /// <summary>Tests: answers the Random Game window (null: cancel).</summary>
    internal Func<YotdRandomGameRequest?>? YotdRandomGameChoiceForTesting { get; set; }
    /// <summary>Tests: answers the Random Objects window (null: cancel).</summary>
    internal Func<(long Seed, bool AllGames)?>? YotdRandomObjectsChoiceForTesting { get; set; }
    internal YotdRandomGameRecord? LastYotdRandomGameForTesting { get; private set; }
    private bool _yotdRandomGameStop, _yotdRandomGameBusy;

    // -----------------------------------------------------------------------------------------------------------------
    // Random Objects… (the open level).

    internal async Task YotdRandomObjectsAsync()
    {
        const string command = "Random Objects";
        if (_yotdSource?.Disc is null)
        {
            await ShowYotdNoticeAsync(command, "Open your Spyro: Year of the Dragon disc first (☰ › Open Game…), then open one of its levels.");
            return;
        }
        if (_yotdArea is not { } area)
        {
            await ShowYotdNoticeAsync(command, "Open one of Year of the Dragon's levels first (Sunny Villa, Seashell Shore…, in Your game on the left): its objects are the ones placed afresh.");
            return;
        }
        var level = YearOfTheDragonLevels.All[area.Level];
        if (YotdRandomGame.Kept(level) is { } why)
        {
            await ShowYotdNoticeAsync(command, $"Random Objects places the objects of the levels Spyro plays on foot. {why.Replace(": it stays.", ".", StringComparison.Ordinal)} Choose one of the homeworld's other levels.");
            return;
        }
        var asked = YotdRandomObjectsChoiceForTesting != null ? YotdRandomObjectsChoiceForTesting() : await YotdRandomObjectsWindowAsync(level);
        if (asked is not { } choice || _yotdArea?.Level != level.Index) return;
        if (await RelayYotdLevelAsync(level, choice.Seed, choice.AllGames) is not { } report) return;
        var collectibles = YotdObjectivesCountForTesting?.Invoke() ?? _yotdObjectivesAsked;
        string? dealt = await SpreadYotdObjectivesAsync(level, choice.Seed, collectibles.Dragons, collectibles.Orbs);
        if (_yotdSource.Areas.FirstOrDefault(a => a.Level == level.Index && a.Main) is { } row) await OpenYotdAreaAsync(row);
        _yotdStatus.Text = $"{level.Name}'s objects are placed afresh (seed {choice.Seed}). " + string.Join(" ", report.Notes) + (dealt is null ? "" : " " + dealt) + " Its gems still add up; Undo takes it back.";
    }

    /// <summary>The Random Objects window: a seed, and whose kinds come in.</summary>
    private async Task<(long Seed, bool AllGames)?> YotdRandomObjectsWindowAsync(YearOfTheDragonLevel level)
    {
        var rnd = new Random();
        bool newGround = _yotdEdits.Find(level.Index, 0)?.NewGround != null;
        var content = new StackPanel { Margin = new Thickness(22), Spacing = 10, Width = 520 };
        content.Children.Add(new TextBlock { Text = $"Random objects for {level.Name}", FontSize = 18, FontWeight = FontWeight.SemiBold });
        content.Children.Add(new TextBlock
        {
            Name = "YotdRandomObjectsNote", TextWrapping = TextWrapping.Wrap, FontSize = 12.5,
            Text = newGround
                ? $"{level.Name}'s objects are placed afresh over its new ground: its gems, gem holders, eggs, creatures and people (its unseen helpers stay)."
                : $"{level.Name}'s gems, gem baskets, vases and bottles, animals and creatures are placed afresh over its own ground, where Spyro walks from his start. Its eggs, people, keys and everything else stay where the game puts them, so its tasks and skill points are as they were.",
        });
        var seed = new TextBox { Name = "YotdRandomObjectsSeed", Width = 150, Text = rnd.NextInt64(1, 999_999_999).ToString() };
        var roll = NewButton("New Seed"); roll.Name = "YotdRandomObjectsNewSeed";
        content.Children.Add(new TextBlock { Text = "Seed: the same seed always places them the same way", FontWeight = FontWeight.SemiBold });
        var seedError = AddRandomGameSeed(content, seed, roll);
        var from = new ComboBox
        {
            Name = "YotdRandomObjectsFrom", HorizontalAlignment = HorizontalAlignment.Stretch, SelectedIndex = 0,
            ItemsSource = new[] { "This game: Year of the Dragon's own objects", "All three games: some become Spyro the Dragon's and Spyro 2's kinds doing their jobs" },
        };
        ToolTip.SetTip(from, YotdObjectsNote);
        content.Children.Add(new TextBlock { Text = "Objects from", FontWeight = FontWeight.SemiBold });
        content.Children.Add(from);
        content.Children.Add(new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 12, Opacity = 0.75, Text = YotdObjectsNote });
        var collectibles = AddYotdObjectiveCounts(content, "Collectibles to add", YotdObjectivesCountTip, YearOfTheDragonObjectives.MaxPerLevel,
            YearOfTheDragonObjectives.RandomIn(_yotdEdits.For(new YearOfTheDragonArea(level, 0))), "YotdRandomObjects");
        Button cancel = NewButton("Cancel"), make = NewButton("Place Objects");
        cancel.Name = "YotdRandomObjectsCancel"; make.Name = "YotdRandomObjectsMake";
        StyleModernPrimaryButton(make, ModernBlue, 132);
        content.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right, Children = { cancel, make } });
        var dialog = new Window { Name = "YotdRandomObjectsDialog", Title = "Year of the Dragon: Random Objects", SizeToContent = SizeToContent.WidthAndHeight, CanResize = false, WindowStartupLocation = WindowStartupLocation.CenterOwner, Content = content };
        (long, bool)? answer = null;
        cancel.Click += (_, _) => dialog.Close();
        seed.TextChanging += (_, _) => make.IsEnabled = ValidRandomGameSeed(seed, seedError);
        make.Click += (_, _) =>
        {
            if (!ValidRandomGameSeed(seed, seedError)) return;
            answer = (long.Parse(seed.Text!.Trim()), from.SelectedIndex == 1);
            _yotdObjectivesAsked = collectibles();
            dialog.Close();
        };
        await dialog.ShowDialog(this);
        return answer;
    }

    /// <summary>Places the level's main-area objects afresh with <paramref name="seed"/> on the ground it has, then (with
    /// <paramref name="allGames"/>) swaps some for the other games' kinds, as many as the level has room for. Tried on a copy
    /// of the edits; kept only when the game can take the level (null: it could not; the status line says why).</summary>
    internal async Task<YotdObjectsReport?> RelayYotdLevelAsync(YearOfTheDragonLevel level, long seed, bool allGames,
        RandomGemSource gemSource = RandomGemSource.MatchObjects, YotdRandomGameOptions? campaign = null)
    {
        if (_yotdSource is not { Disc: { } disc } source) return null;
        SaveYotdEdits();
        _yotdStatus.Text = $"Placing {level.Name}'s objects afresh…";
        EditorDiagnostics.RecordAction("Year of the Dragon: Random Objects", $"{level.Name} seed {seed}{(allGames ? ", all three games" : "")}");
        var trial = YotdEdits.FromJson(_yotdEdits.ToJson());
        var main = trial.For(new YearOfTheDragonArea(level, 0));
        var row = source.Areas.FirstOrDefault(a => a.Level == level.Index && a.Main) ?? YotdDiscSource.Row(new YearOfTheDragonArea(level, 0));
        YotdObjectsReport report;
        try
        {
            report = await Task.Run(() =>
            {
                byte[] entry = YearOfTheDragonLevels.ReadEntry(disc, level);
                float fall = YearOfTheDragonTerrainCompiler.FallHeight(disc.Executable(), level);
                // A metal chest an older version left on a ground with no track to it: its gems would count twice.
                if (!YearOfTheDragonSupercharge.HasGround(main.NewGround)) YearOfTheDragonSupercharge.TakeOutChests(main);
                var data = YearOfTheDragonRandomObjects.MainArea(level, entry, main);
                var placed = YearOfTheDragonRandomObjects.Fill(main, data, seed, fall);
                // (Afterwards: before it the level may hold more than it has memory for, and its gems can't be added up.)
                PayYotdPowerChests(disc, level, trial, main);
                if (YotdLevelRefusal(level, trial, campaign) is { } refused) throw new InvalidDataException(refused);
                if (!allGames && gemSource is not (RandomGemSource.SpyroTheDragon or RandomGemSource.Mixed)) return placed;
                var (mixed, _) = YearOfTheDragonRandomObjects.MixWithin(main, data.Objects, source.ForeignChoices(row), seed, () => YotdLevelRefusal(level, trial, campaign), allGames, gemSource, campaign?.Game.Sources, data, fall);
                return placed with { Swapped = mixed.Swapped, Kinds = mixed.Kinds, Notes = [.. placed.Notes, .. mixed.Swapped + mixed.Placed > 0 ? mixed.Notes : ["None of the other games' kinds could come in here (the level has no room, or none of them can do a job of its own)."]] };
            });
        }
        catch (Exception e) when (e is InvalidDataException or IOException or ArgumentException)
        {
            _yotdStatus.Text = $"{level.Name}'s objects stay where they were: {e.Message}";
            if (!_yotdRandomGameBusy) await ShowYotdNoticeAsync($"{level.Name}'s objects can't be placed afresh", e.Message);
            return null;
        }
        RememberYotdUndo();
        var into = _yotdEdits.For(new YearOfTheDragonArea(level, 0));
        into.Objects = main.Objects; into.Foreign = main.Foreign;
        LastYotdGrounding = GroundYotd(new YearOfTheDragonArea(level, 0));
        YotdChanged();
        if (_yotdArea?.Level == level.Index) { RebuildYotdRows(); RefreshYotdPanels(); }
        return report;
    }

    // -----------------------------------------------------------------------------------------------------------------
    // Random Game….

    internal async Task YotdRandomGameAsync()
    {
        if (_yotdSource?.Disc is null)
        {
            await ShowYotdNoticeAsync("Random Game", "Open your Spyro: Year of the Dragon disc first (☰ › Open Game…): every level is made anew in its own place.");
            return;
        }
        if (_yotdRandomGameBusy || _yotdBuilding) return;
        string root = _workspace.RootPath;
        var previous = YotdRandomGameRecord.Read(root);
        var request = YotdRandomGameChoiceForTesting != null ? YotdRandomGameChoiceForTesting() : await YotdRandomGameWindowAsync(previous);
        if (request == null || _workspace.RootPath != root || _yotdRandomGameBusy || _yotdBuilding) return;
        await MakeYotdRandomGameAsync(request, previous);

    }

    private static string YotdWayWords(YotdRandomGameWay way) => way == YotdRandomGameWay.NewGround ? "new ground" : "objects re-laid";

    /// <summary>The Random Game window (as Spyro the Dragon's and Spyro 2's): the seed and choices, the levels made anew
    /// (every ordinary level ticked, each saying whether it gets a new ground or its objects re-laid; the others greyed,
    /// saying why), what isn't randomized, and with a game made before, one level again.</summary>
    private async Task<YotdRandomGameRequest?> YotdRandomGameWindowAsync(YotdRandomGameRecord? previous)
    {
        var rnd = new Random();
        TextBlock Label(string text) => new() { Text = text, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 6, 0, 0), TextWrapping = TextWrapping.Wrap };
        ComboBox Combo(string name, IEnumerable<object> items, int selected = 0) =>
            new() { Name = name, HorizontalAlignment = HorizontalAlignment.Stretch, ItemsSource = items.ToArray(), SelectedIndex = selected, MaxDropDownHeight = 460 };
        var discs = YotdOtherDiscs();
        bool spyro1 = discs.Spyro1Image != null, spyro2 = discs.Spyro2Image != null;
        var left = new StackPanel { Spacing = 6, Width = 370 };
        var seedBox = new TextBox { Name = "YotdRandomGameSeed", Width = 150, Text = (previous?.Seed ?? rnd.NextInt64(1, 999_999_999)).ToString() };
        var newSeed = NewButton("New Seed"); newSeed.Name = "YotdRandomGameNewSeed";
        ToolTip.SetTip(newSeed, "Roll a new seed for the whole game.");
        left.Children.Add(Label("Campaign seed"));
        ToolTip.SetTip(seedBox, "Use this number with the same settings to recreate the campaign.");
        var seedError = AddRandomGameSeed(left, seedBox, newSeed);
        var sourcePanel = new StackPanel { Spacing = 4 };
        left.Children.Add(sourcePanel);
        var difficulty = Combo("YotdRandomGameDifficulty", ["Easy", "Medium", "Hard", "Kaizo"], (int)(previous?.Difficulty ?? LevelDifficulty.Medium));
        ToolTip.SetTip(difficulty, "Every new ground this hard: its paths and jumps, as Random Level makes them.");
        left.Children.Add(Label("Difficulty")); left.Children.Add(difficulty);
        var terrain = AddRandomGameTerrain(left, "YotdRandomGame", previous == null ? LookGames.AllGames : previous.Kinds, previous?.Terrain, out var terrainControls);
        var looks = RandomLevelLookChoices("").Where(c => c.Theme == null && !c.Heading).ToList();
        var look = Combo("YotdRandomGameLooks", LookChoiceItems(looks), Math.Max(0, looks.FindIndex(c => c.Games == (previous?.Looks ?? LookGames.AllGames) && !c.Unavailable)));
        ToolTip.SetTip(look, RandomGameLooksTip + " Its faces take the level's own textures nearest in colour.");
        left.Children.Add(Label("In the style of")); left.Children.Add(look);
        var sceneryChoices = SceneryChoices(SceneryGame.YearOfTheDragon);
        var scenery = Combo("YotdRandomGameScenery", sceneryChoices.Select(c => (object)c.Label), Math.Max(0, Array.FindIndex(sceneryChoices, c => c.From == previous?.SceneryFrom)));
        ToolTip.SetTip(scenery, SceneryChoiceNote);
        left.Children.Add(Label("Buildings and trees from")); left.Children.Add(scenery);
        var fromGames = Combo("YotdRandomGamePlaces", PlaceChoices.Select(c => (object)c.Label), PlaceChoiceIndex(PlacesOffered(SceneryGame.YearOfTheDragon) ? previous?.Places ?? UsualPlaces : PlacesMix.None));
        ToolTip.SetTip(fromGames, PlaceChoiceNote + " No place is used twice in a game, and homeworlds have none.");
        if (PlacesOffered(SceneryGame.YearOfTheDragon)) { left.Children.Add(Label("Places from the games")); left.Children.Add(fromGames); }
        var objectsFrom = Combo("YotdRandomGameObjectsFrom",
            [new ComboBoxItem { Content = "This game: Year of the Dragon's own objects" },
             new ComboBoxItem { Content = spyro1 || spyro2 ? "All three games: Spyro the Dragon's and Spyro 2's kinds mixed in" : "All three games (open Spyro the Dragon's or Spyro 2's disc on its tab first)", IsEnabled = spyro1 || spyro2 }],
            (previous == null || previous.AllGamesObjects) && (spyro1 || spyro2) ? 1 : 0);
        ToolTip.SetTip(objectsFrom, YotdObjectsNote);
        left.Children.Add(Label("Objects from")); left.Children.Add(objectsFrom);
        var gemsFrom = GemSourceChoice("YotdRandomGameGemsFrom", previous?.GemSource ?? RandomGemSource.MatchObjects,
            true, true, spyro1, sharedSequelCut: true);
        left.Children.Add(Label("Loose gems from")); left.Children.Add(gemsFrom);
        var grounds = Combo("YotdRandomGameGrounds",
            ["Everything new: every level and homeworld a new ground (a task that needs its old ground becomes an egg to pick up)", "A new ground for every level whose tasks work on one (the others keep their own)", "Every level keeps its ground: its objects re-laid"],
            previous == null || previous.EverythingNew ? 0 : previous.NewGrounds ? 1 : 2);
        ToolTip.SetTip(grounds, "Everything new: all sixteen levels Spyro plays on foot, Sheila's, Sgt. Byrd's and Bentley's levels and (with \"homeworlds too\") the four homeworlds get a new ground; a task made for a level's own ground (a thief's run, Moneybags' bridge, a glide lesson) has its egg put on the new ground to pick up, hidden as Insomniac hides eggs (the end of a side way, a ledge to glide to), counted and saved like the game's own; the thief and the Moneybags who sold a piece of the old ground are left out. " +
            "The second choice keeps a level's own ground wherever one of its tasks needs it. A new ground that does not fit the level's memory is made again small, else the level keeps its own with its objects re-laid.");
        left.Children.Add(Label("The levels")); left.Children.Add(grounds);
        // A fresh campaign starts with the broader layout. The per-level fit pass still tries
        // Small on constrained slots. Keep the original choice for saved games, including old
        // records where a missing size meant Small.
        var size = Combo("YotdRandomGameSize", ["Small", "Medium where it fits, otherwise Small", RandomGamePlanner.FitLabel],
            previous?.FitEncounters == true ? 2 : previous == null || previous.Size == LevelSize.Medium ? 1 : 0);
        ToolTip.SetTip(size, RandomGamePlanner.FitTip);
        left.Children.Add(Label("Size of the new grounds")); left.Children.Add(size);
        var swim = new CheckBox { Name = "YotdRandomGameSwim", Content = "Lakes to swim in (only where Year of the Dragon swims)", IsThreeState = true, IsChecked = previous?.Swimming };
        ToolTip.SetTip(swim, YotdNoSwimming("a level without swimming water"));
        left.Children.Add(swim);
        // A fly-in like Spyro the Dragon's in each level made (MainWindow.YearOfTheDragonFlyIn.cs), off unless chosen.
        var flyIn = new CheckBox { Name = "YotdRandomGameFlyIn", Content = FlyInText, IsChecked = previous?.FlyIn == true };
        ToolTip.SetTip(flyIn, YotdFlyInTip);
        left.Children.Add(flyIn);
        var homeworlds = new CheckBox { Name = "YotdRandomGameHomeworlds", Content = "Homeworlds too (a new ground with all their doorways)", IsChecked = previous?.Homeworlds ?? true };
        ToolTip.SetTip(homeworlds, "Sunrise Spring, Midday Garden, Evening Lake and Midnight Mountain each get a new ground with every doorway: walking in loads its level as before, Exit Level brings Spyro back out in front of that doorway, the eggs each doorway needs stay, and the people and gates at the doorways (Moneybags at a friend's cage) move with them. Needs \"A new ground for every level\".");
        left.Children.Add(homeworlds);
        var extraHomeworld = YotdExtraHomeworldBox(); left.Children.Add(extraHomeworld);
        var powers = new CheckBox { Name = "YotdRandomGamePowers", Content = "Power-ups in some levels, and power shrines in Midnight Mountain", IsChecked = spyro2 && previous?.Powers == true, IsEnabled = spyro2 };
        ToolTip.SetTip(powers, spyro2 ? "A power-up (superflame or invincibility), lit after a few of the level's enemies and animals are defeated, in about one level in three, on the way with a metal chest just ahead that only a power breaks; and in Midnight Mountain shrines that give invincibility and superflame for good once half and all of the game's gems, eggs (and any dragons and orbs) are found (in Evening Lake when Midnight Mountain has no memory left for them)."
            : Spyro.Editor.Core.Powers.YotdPowers.NoSpyro2);
        ToolTip.SetShowOnDisabled(powers, true);
        left.Children.Add(powers);
        var songs = Combo("YotdRandomGameSongs",
            ["Each level its own song", "Shuffle Year of the Dragon's songs among the levels", spyro1 || spyro2 ? "Shuffle songs across all three games" : "Shuffle songs across all three games (open the other games' discs first)"],
            (int)(previous?.Songs ?? (spyro1 || spyro2 ? YotdSongShuffle.AllGames : YotdSongShuffle.Own)));
        ToolTip.SetTip(songs, "All three games: Spyro the Dragon's and Spyro 2's songs are copied from their discs onto the end of the Year of the Dragon disc at Create BIN. A 74-minute CD-R holds about 11 minutes more than the game (up to 8 songs from the other games, one for each song place no level plays any more); a song that does not fit gives way to one of Year of the Dragon's.");
        left.Children.Add(Label("Songs")); left.Children.Add(songs);
        ComboBox dragonTotal = null!, orbTotal = null!;
        var collectibles = AddYotdObjectiveCounts(left, "Collectibles over the whole game", YotdObjectivesCountTip, 40, (previous?.Dragons ?? 0, previous?.Orbs ?? 0), "YotdRandomGame", (d, o) => (dragonTotal, orbTotal) = (d, o));
        var skies = Combo("YotdRandomGameSkies",
            ["Each level its own sky", "Shuffle Year of the Dragon's levels' skies", spyro1 || spyro2 ? "Skies from all three games' levels" : "Skies from all three games' levels (open the other games' discs first)"],
            (int)(previous?.Skies ?? YotdSkyShuffle.Own));
        ToolTip.SetTip(skies, "A level's sub-areas show its sky too. Spyro 2 keeps skies as Year of the Dragon does; Spyro the Dragon's are turned into this game's sky layout (every triangle where it was). A larger sky costs the level memory: one it has no room for is left out (the level keeps its own).");
        left.Children.Add(Label("Skies")); left.Children.Add(skies);

        var sources = AddSourcePicker(sourcePanel, "YotdRandomGame", SceneryGame.YearOfTheDragon, previous?.Sources,
            spyro1, spyro2, true, terrainControls[0], look, objectsFrom, gemsFrom, songs, scenery);
        void SyncRewards()
        {
            dragonTotal.IsEnabled = sources.Value?.Collectibles.HasFlag(SourceGames.Spyro1) ?? true;
            orbTotal.IsEnabled = sources.Value?.Collectibles.HasFlag(SourceGames.Spyro2) ?? true;
        }
        sources.Changed += SyncRewards;
        // (Brand-new songs take the place of the shuffle.)
        void SyncSongs() => songs.IsEnabled = sources.Value == null && !sources.NewSongs;
        sources.Changed += SyncSongs;
        sources.NewSongsBox.IsChecked = previous?.NewSongs == true;
        SyncRewards();
        SyncSongs();
        var right = new StackPanel { Spacing = 4, Width = 390 };
        right.Children.Add(Label("Levels made anew"));
        var list = new StackPanel { Name = "YotdRandomGameLevels", Spacing = 1 };
        var boxes = new Dictionary<int, CheckBox>();
        var chosen = (previous?.Levels is { Count: > 0 } l ? l : [.. YotdRandomGame.Randomized.Select(x => x.Index)]).ToHashSet();
        foreach (var home in YearOfTheDragonLevels.All.GroupBy(YearOfTheDragonAreas.Homeworld))
        {
            list.Children.Add(new TextBlock { Text = home.Key, FontWeight = FontWeight.SemiBold, FontSize = 12, Margin = new Thickness(0, 6, 0, 0) });
            foreach (var level in home)
            {
                string? kept = YotdRandomGame.Kept(level);
                bool isHome = YotdRandomGame.IsHomeworld(level), open = kept == null || isHome && homeworlds.IsChecked == true;
                var box = new CheckBox { Name = $"YotdRandomGameLevel{level.Index}", FontSize = 12, Margin = new Thickness(12, 0, 0, 0), IsEnabled = open, IsChecked = open && (chosen.Contains(level.Index) || isHome && previous?.Levels is not { Count: > 0 }), Content = level.Name };
                ToolTip.SetShowOnDisabled(box, true);
                if (kept != null) ToolTip.SetTip(box, kept);
                boxes[level.Index] = box;
                list.Children.Add(box);
            }
        }
        right.Children.Add(new ScrollViewer { Content = list, MaxHeight = 400 });
        void ShowWays()
        {
            foreach (var (index, box) in boxes)
            {
                var level = YearOfTheDragonLevels.All[index];
                if (YotdRandomGame.WayOf(level, grounds.SelectedIndex != 2, homeworlds.IsChecked == true) is not { } way) continue;
                box.Content = $"{level.Name} ({YotdWayWords(way)})";
                ToolTip.SetTip(box, way == YotdRandomGameWay.NewGround
                    ? $"{level.Name}'s main area gets a new ground from the game's seed, its objects placed afresh over it; its gems still add up and every egg stays" +
                        (grounds.SelectedIndex == 0 ? " (an egg whose task needs the old ground lies on the new ground to pick up)." : ".")
                    : $"{level.Name} keeps its ground; its gems, gem holders, animals and creatures are re-laid over it. Its eggs, people and everything else stay where the game puts them.");
            }
        }
        var planNote = new TextBlock { Name = "YotdRandomGamePlanNote", TextWrapping = TextWrapping.Wrap, FontSize = 13, MaxWidth = 800 };
        var note = new TextBlock { Name = "YotdRandomGameNote", TextWrapping = TextWrapping.Wrap, FontSize = 12, Opacity = 0.8, MaxWidth = 800, Text = YotdRandomGame.NotRandomized };
        YotdRandomGameOptions Read()
        {
            var (kinds, terrainChoices) = terrain();
            long seed = long.TryParse(seedBox.Text?.Trim(), out long s) && s > 0 ? s : 1;
            bool all = sources.Value != null || objectsFrom.SelectedIndex == 1 && (spyro1 || spyro2);
            return new YotdRandomGameOptions
            {
                Game = new RandomGameOptions
                {
                    Seed = seed, Difficulty = (LevelDifficulty)Math.Clamp(difficulty.SelectedIndex, 0, 3),
                    Sources = sources.Value, Kinds = sources.Value != null ? LookGames.AllGames : kinds, Terrain = sources.Value != null && terrainChoices != null ? terrainChoices with { Style = null } : terrainChoices, Looks = sources.Value != null ? LookGames.AllGames : looks[Math.Clamp(look.SelectedIndex, 0, looks.Count - 1)].Games,
                    SceneryFrom = sceneryChoices[Math.Clamp(scenery.SelectedIndex, 0, sceneryChoices.Length - 1)].From, Places = ChosenPlaces(fromGames),
                    AllGamesObjects = all, BothGamesObjects = all, GemSource = sources.Value?.GemChoice() ?? (RandomGemSource)Math.Max(0, gemsFrom.SelectedIndex), FitEncounters = size.SelectedIndex == 2,
                Size = size.SelectedIndex switch { 0 => LevelSize.Small, 1 => LevelSize.Medium, _ => null }, Swimming = swim.IsChecked,
                    Levels = [.. boxes.Where(b => b.Value.IsChecked == true && b.Value.IsEnabled).Select(b => b.Key).Order()],
                    Turns = previous != null && previous.Seed == seed ? previous.Turns : null,
                    Powers = spyro2 && powers.IsChecked == true, NewSongs = sources.NewSongs,
                },
                NewGrounds = grounds.SelectedIndex != 2,
                EverythingNew = grounds.SelectedIndex == 0,
                Homeworlds = homeworlds.IsChecked == true && grounds.SelectedIndex != 2,
                Songs = sources.Value != null ? YotdSongShuffle.AllGames : songs.SelectedIndex == 2 && !(spyro1 || spyro2) ? YotdSongShuffle.Shuffle : (YotdSongShuffle)Math.Clamp(songs.SelectedIndex, 0, 2),
                Skies = (YotdSkyShuffle)Math.Clamp(skies.SelectedIndex, 0, 2),
                FlyIn = flyIn.IsChecked == true,
            };
        }
        Button cancel = NewButton("Cancel"), make = NewButton("Make Game");
        cancel.Name = "YotdRandomGameCancel"; make.Name = "YotdRandomGameMake";
        StyleModernPrimaryButton(make, ModernBlue, 132);
        void Show()
        {
            ShowWays();
            var plan = YotdRandomGame.Plan(Read());
            int ground = plan.Count(p => p.Way == YotdRandomGameWay.NewGround), relaid = plan.Count - ground;
            planNote.Text = plan.Count == 0 ? "Tick at least one level." :
                $"{Count(plan.Count, "level", "levels")} made anew: {YotdWaysWords(ground, relaid)}. Each keeps its eggs and its gems still add up to its total." +
                (grounds.SelectedIndex == 0 ? " Tasks that need a level's old ground become eggs to pick up on its new ground (the window after the game lists them)." : "") +
                (Read().Game.AllGamesObjects ? " Some of their gems, gem holders, animals and creatures become Spyro the Dragon's and Spyro 2's kinds doing their jobs." : "") +
                " Levels made anew lose what you changed in their main areas (Undo takes the game back).";
            bool validSeed = ValidRandomGameSeed(seedBox, seedError);
            make.IsEnabled = plan.Count > 0 && validSeed;
        }
        sources.Changed += Show;
        seedBox.TextChanged += (_, _) => Show();
        foreach (var c in new[] { objectsFrom, size }) c.SelectionChanged += (_, _) => Show();
        // Everything new takes the homeworlds along (they can still be left out).
        grounds.SelectionChanged += (_, _) => { if (grounds.SelectedIndex == 0 && homeworlds.IsChecked != true) homeworlds.IsChecked = true; Show(); };
        foreach (var b in boxes.Values) b.IsCheckedChanged += (_, _) => Show();
        homeworlds.IsCheckedChanged += (_, _) =>
        {
            // The homeworlds' boxes open (ticked) with "homeworlds too" and close without it.
            foreach (var (index, box) in boxes.Where(b => YotdRandomGame.IsHomeworld(YearOfTheDragonLevels.All[b.Key])))
            {
                box.IsEnabled = homeworlds.IsChecked == true; box.IsChecked = homeworlds.IsChecked == true;
                if (homeworlds.IsChecked != true) ToolTip.SetTip(box, YotdRandomGame.Kept(YearOfTheDragonLevels.All[index]));
            }
            Show();
        };

        var content = new StackPanel { Margin = new Thickness(20, 16, 20, 8), Spacing = 10 };
        content.Children.Add(new TextBlock { Text = "Make a random Year of the Dragon game", FontSize = 20, FontWeight = FontWeight.SemiBold });
        content.Children.Add(new TextBlock
        {
            TextWrapping = TextWrapping.Wrap, MaxWidth = 800, FontSize = 13,
            Text = "Choose the levels to rebuild from one seed. Levels with terrain-dependent tasks keep their ground and get new placements. Portals keep their destinations. Use Create BIN to export the game.",
        });
        content.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 24, Children = { left, right } });
        var footer = new StackPanel { Margin = new Thickness(20, 6, 20, 16), Spacing = 8, Children = { planNote, note } };
        YotdRandomGameRequest? answer = null;
        Window? shown = null;
        var made = previous?.Made.Where(m => m.Made).OrderBy(m => m.LevelId).ToList() ?? [];
        if (made.Count > 0 && previous != null)
        {
            var again = Combo("YotdRandomGameAgainLevel", made.Select(m => (object)$"{m.Place} ({m.Kind}{(m.Name.Length > 0 && m.Name != m.Place ? ": " + m.Name : "")})"));
            again.Width = 300; again.HorizontalAlignment = HorizontalAlignment.Left;
            var another = new CheckBox { Name = "YotdRandomGameAgainAnotherWay", Content = "Another way (a new seed for it alone)", IsChecked = true };
            var remake = NewButton("Make It Again"); remake.Name = "YotdRandomGameAgain";
            ToolTip.SetTip(remake, "Makes this one level again, with the game's choices; the other levels stay as they are.");
            footer.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { new TextBlock { Text = "One level again:", VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeight.SemiBold }, again, another, remake } });
            remake.Click += (_, _) => { answer = new(previous.Options(), made[Math.Clamp(again.SelectedIndex, 0, made.Count - 1)].LevelId, another.IsChecked == true); shown?.Close(); };
        }
        footer.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right, Children = { cancel, make } });
        var body = new DockPanel();
        var footerFrame = new Border { BorderBrush = new SolidColorBrush(Color.FromArgb(40, 0, 0, 0)), BorderThickness = new Thickness(0, 1, 0, 0), Child = footer };
        DockPanel.SetDock(footerFrame, Dock.Bottom);
        body.Children.Add(footerFrame);
        body.Children.Add(new ScrollViewer { Name = "YotdRandomGameScroll", Content = content, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled });
        var dialog = new Window { Name = "YotdRandomGameDialog", Title = "Year of the Dragon: Random Game", Width = 860, SizeToContent = SizeToContent.Height, CanResize = true, MinHeight = 360, WindowStartupLocation = WindowStartupLocation.CenterOwner, Content = body };
        if (ScreenFit.MaxHeightOver(this) is { } tallest) dialog.MaxHeight = tallest;
        shown = dialog;
        Show();
        cancel.Click += (_, _) => dialog.Close();
        make.Click += (_, _) =>
        {
            var (dragons, orbs) = collectibles();
            int count = boxes.Count(b => b.Value.IsChecked == true && b.Value.IsEnabled);
            answer = new(Read() with { Dragons = sources.Value?.Count(SceneryGame.SpyroTheDragon, dragons, count) ?? dragons,
                Orbs = sources.Value?.Count(SceneryGame.Spyro2, orbs, count) ?? orbs });
            _yotdExtraHomeworldAsked = extraHomeworld.IsChecked == true;
            dialog.Close();
        };
        await dialog.ShowDialog(this);
        return answer;
    }

    /// <summary>Makes the game (or the one level asked to be made again), level after level, keeping what each got in
    /// random-game-yotd.json after each; then the songs and skies; then a window with what the game holds and Create BIN.</summary>
    private async Task MakeYotdRandomGameAsync(YotdRandomGameRequest request, YotdRandomGameRecord? previous)
    {
        if (_yotdSource?.Disc is not { } disc) return;
        string root = _workspace.RootPath;
        var options = request.Options;
        var beforePickups = request.Only is int remake && _yotdEdits.Find(remake, 0) is { } beforeArea
            ? YearOfTheDragonObjectives.RandomIn(beforeArea) : (Dragons: 0, Orbs: 0);
        YotdRandomGameRecord record;
        if (request.Only is int only && previous != null)
        {
            options = previous.Options();
            if (request.AnotherWay)
                options = options with { Game = options.Game with { Turns = new Dictionary<int, int>(options.Game.Turns ?? new Dictionary<int, int>()) { [only] = options.Game.TurnOf(only) + 1 } } };
            record = YotdRandomGameRecord.From(options, previous.Made) with { SongsAndSkies = previous.SongsAndSkies, KeptOwnGround = previous.KeptOwnGround, Logic = previous.Logic };
        }
        else
        {
            if (YotdObjectivesCountForTesting?.Invoke() is { } collectibles)
                options = options with { Dragons = collectibles.Dragons, Orbs = collectibles.Orbs };
            record = YotdRandomGameRecord.From(options);
        }
        // Each new ground's kind and look dealt across the games asked for, none twice (RandomGameDeal).
        var fullPlan = YotdRandomGame.Plan(options);
        int asked = fullPlan.Count(p => request.Only == null || p.Level.Index == request.Only);
        if (asked == 0) { _yotdStatus.Text = "Random Game: no level to make (tick at least one)."; return; }
        // Busy and shown from the press on Make: the first time, the other games' looks are measured before the first level,
        // and a second game asked for meanwhile would run beside this one.
        _yotdRandomGameStop = false; _yotdRandomGameBusy = true;
        RefreshYotdActions();
        using var progress = new CampaignProgress(this, "Yotd", "Year of the Dragon", asked,
            "Stopping restores your previous game, including the levels already processed in this run.",
            YotdRandomGameChoiceForTesting == null, () => _yotdRandomGameStop = true);
        var progressText = progress.Text;
        _yotdStatus.Text = RandomGameChoosingWords;
        List<YotdRandomGameLevel> plan;
        bool begun = false;
        try
        {
            var dealtGrounds = await DealRandomGameAsync(options.Game, [.. fullPlan.Where(p => p.Way == YotdRandomGameWay.NewGround).Select(p => (p.Level.Index, p.Ground))],
                _ => _yotdStatus.Text = progressText.Text = MeasuringLooksWords);
            plan = [.. fullPlan.Select(p => dealtGrounds.TryGetValue(p.Level.Index, out var d) ? p with { Ground = d.Options } : p).Where(p => request.Only == null || p.Level.Index == request.Only)];
            if (_workspace.RootPath != root) return;
            if (_yotdRandomGameStop || _yotdSource?.Disc != disc) { _yotdStatus.Text = "Random Game stopped. Nothing was changed."; return; }
            if (!SaveYotdEdits()) return;
            // Keep both the editor changes and the files used to resume the game.
            var files = new[] { YotdRandomGameRecord.PathFor(root), RandomGameRoute.PathFor(root, "yotd") }
                .ToDictionary(path => path, path => File.Exists(path) ? File.ReadAllText(path) : null);
            PushYotdUndo(new(_yotdEdits.ToJson(), files));
            if (_yotdUndo.Count > YotdUndoDepth) _yotdUndo.RemoveAt(0); // (not while busy: the levels' own steps are taken together below)
            begun = true;
        }
        finally
        {
            // Stopped, or something failed: the tab is free again.
            if (!begun) { _yotdRandomGameBusy = false; _yotdExtraHomeworldAsked = null; RefreshYotdActions(); }
        }
        int undoDepth = _yotdUndo.Count;
        _yotdLastDrag = null;
        string? refused = null;
        string extraWords = "";
        bool committed = false;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        EditorDiagnostics.RecordAction("Year of the Dragon: Random Game", $"seed {options.Game.Seed}, {plan.Count} levels");
        try
        {
            record.Save(root);
            if (request.Only == null) extraWords = ApplyYotdExtraHomeworldAsked();
            // A game made anew: its levels' songs and skies start from their own.
            if (request.Only == null)
                foreach (var p in plan)
                    if (_yotdEdits.Looks.FirstOrDefault(x => x.Level == p.Level.Index) is { } look) { look.Song = null; look.OtherSong = null; look.Sky = null; }
            _yotdEdits.TidyLooks();
            int done = 0;
            foreach (var level in plan)
            {
                if (_yotdRandomGameStop || _workspace.RootPath != root || _yotdSource?.Disc != disc) break;
                string line = $"Random Game: {++done} of {plan.Count}: {level.Level.Name} ({YotdWayWords(level.Way)})…";
                _yotdStatus.Text = line;
                progress.Begin(done, level.Level.Name);
                progressText.Text = YotdWayWords(level.Way);
                RandomGameMade made;
                // An earlier game's power-ups, shrines and metal chests in this level go with its old objects (a chest's gems
                // would count twice); the power-ups are dealt again after the levels when asked for.
                if (request.Only == null)
                    foreach (var e in _yotdEdits.OfLevel(level.Level.Index))
                    {
                        e.Foreign.RemoveAll(f => Spyro.Editor.Core.Powers.YotdPowers.IsPowerKind(f.Kind));
                        if (!options.FlyIn) e.FlyIn = null;
                    }
                try { made = await MakeYotdRandomGameLevelAsync(level, options, s => progressText.Text = s); }
                catch (Exception e) when (e is IOException or InvalidDataException or InvalidOperationException or ArgumentException)
                {
                    EditorDiagnostics.RecordException($"Year of the Dragon Random Game: {level.Level.Name}", e);
                    made = new RandomGameMade { LevelId = level.Level.Index, Place = level.Level.Name, Notes = [$"It could not be made: {e.Message}"] };
                }
                record = record.With(made);
                record.Save(root);
                EditorDiagnostics.RecordAction($"Year of the Dragon Random Game: {level.Level.Name}: {(made.Made ? $"{made.Kind} {made.Name}" : "kept")}, gems {made.Treasure}/{made.TreasureWanted}{(made.Notes.Count > 0 ? ": " + string.Join(" ", made.Notes) : "")}");
            }
            // The game's logic: every egg door, Moneybags gate and boss reached in order (YearOfTheDragonRandomGameLogic); levels
            // made again or kept on their own ground until it is, else the whole game is taken back (below).
            if (!_yotdRandomGameStop && _workspace.RootPath == root && _yotdSource?.Disc == disc)
            {
                progress.CheckCampaign();
                progressText.Text = "Random Game: checking that the game can be finished…";
                var host = new YotdLogicHost(this, plan, options, s => progressText.Text = "Random Game: checking that the game can be finished…\n" + s);
                var outcome = await RandomGameLogic.FixAsync(host, YearOfTheDragonRandomGameLogic.Rules);
                foreach (var made in host.Made) record = record.With(made);
                var keptForTasks = plan.Where(p => p.Way == YotdRandomGameWay.NewGround && !options.EverythingNew && YearOfTheDragonRandomGameLogic.KeepsOwnGround(p.Level) != null).Select(p => p.Level.Index);
                record = record with { Logic = YearOfTheDragonRandomGameLogic.Words(outcome), KeptOwnGround = [.. (record.KeptOwnGround ?? []).Concat(keptForTasks).Concat(host.Kept).Distinct().Order()] };
                // Everything new: what became of every level's tasks (eggs to pick up, who was left out), for the window.
                if (options.EverythingNew)
                    record = record with
                    {
                        TaskEggs = [.. YearOfTheDragonLevels.All.SelectMany(l => YearOfTheDragonTasks.Told(disc, l, _yotdEdits.Find(l.Index, 0)?.NewGround).Select(w => $"{l.Name}: {w}"))],
                    };
                RandomGameRoute.From(outcome.Verdict, outcome.Done).Save(root);
                record.Save(root);
                EditorDiagnostics.RecordAction("Year of the Dragon Random Game: logic", outcome.Words);
                if (!outcome.Finishable) refused = outcome.Words;
            }
            if (request.Only is int remade && !_yotdRandomGameStop && refused == null && _workspace.RootPath == root
                && _yotdSource?.Disc == disc && record.Made.FirstOrDefault(m => m.LevelId == remade) is { } remadeLevel)
            {
                // A remake keeps the level's actual share of the campaign rewards, including any it took from another level.
                string? result = null;
                if (beforePickups.Dragons + beforePickups.Orbs > 0)
                    result = await SpreadYotdObjectivesAsync(YearOfTheDragonLevels.All[remade], options.Game.Seed ^ (remade * 7919L),
                        beforePickups.Dragons, beforePickups.Orbs);
                var after = _yotdEdits.Find(remade, 0) is { } area ? YearOfTheDragonObjectives.RandomIn(area) : (Dragons: 0, Orbs: 0);
                if (after != beforePickups)
                    refused = $"{remadeLevel.Place}'s new layout could not keep its {beforePickups.Dragons} dragons and {beforePickups.Orbs} orbs. {result}".TrimEnd();
                else
                {
                    var previousLevel = previous?.Made.FirstOrDefault(m => m.LevelId == remade);
                    record = record.With(remadeLevel with
                    {
                        Dragons = after.Dragons, Orbs = after.Orbs,
                        DragonsWanted = previousLevel?.DragonsWanted ?? after.Dragons,
                        OrbsWanted = previousLevel?.OrbsWanted ?? after.Orbs,
                    });
                    record.Save(root);
                }
            }
            if (request.Only == null && !_yotdRandomGameStop && refused == null && _workspace.RootPath == root && _yotdSource?.Disc == disc)
            {
                // Dragons and orbs (Spyro the Dragon's, Spyro 2's) dealt over the levels made.
                var madeLevels = record.Made.Where(m => m.Made).Select(m => YearOfTheDragonLevels.All[m.LevelId]).ToList();
                progressText.Text = "Random Game: the dragons and orbs…";
                _yotdGameObjectivesDealt = await DealYotdObjectivesAsync(madeLevels, options.Game.Seed, options.Dragons, options.Orbs);
                var objectives = YearOfTheDragonObjectives.Deal([.. madeLevels.Select(l => l.Index)], options.Dragons, options.Orbs, options.Game.Seed);
                foreach (var m in record.Made.Where(m => m.Made))
                {
                    var wanted = objectives[m.LevelId];
                    var placed = _yotdEdits.Find(m.LevelId, 0) is { } area ? YearOfTheDragonObjectives.RandomIn(area) : (0, 0);
                    record = record.With(m with { Dragons = placed.Item1, DragonsWanted = wanted.Dragons, Orbs = placed.Item2, OrbsWanted = wanted.Orbs });
                }
                if (options.Game.Powers)
                {
                    progressText.Text = "Random Game: power-ups and the power shrines…";
                    string powerWords = await YotdRandomGamePowersAsync(madeLevels, options.Game.Seed);
                    _yotdGameObjectivesDealt = ((_yotdGameObjectivesDealt ?? "") + " " + powerWords).Trim();
                }
                progressText.Text = "Random Game: the songs and skies…";
                record = record with { SongsAndSkies = [.. await YotdRandomGameLooksAsync(plan.Select(p => p.Level).ToList(), options, record.Made)] };
                record.Save(root);
                // The fly-ins asked for, each level measured with its own (one without room keeps none).
                if (options.FlyIn)
                {
                    var (flying, without) = GiveYotdFlyIn(madeLevels.Select(l => l.Index));
                    _yotdGameObjectivesDealt = (_yotdGameObjectivesDealt is { } d0 ? d0 + " " : "") + $"{flying} level{(flying == 1 ? "" : "s")} have a fly-in." + (without.Count > 0 ? " " + string.Join(". ", without) + "." : "");
                }
            }
            committed = refused == null && !_yotdRandomGameStop && _workspace.RootPath == root && _yotdSource?.Disc == disc;
        }
        finally
        {
            _yotdExtraHomeworldAsked = null;
            _yotdRandomGameBusy = false;
            progress.Dispose();
            LastYotdRandomGameForTesting = record;
            // The steps the levels took are one step for the whole game.
            if (_yotdUndo.Count > undoDepth) _yotdUndo.RemoveRange(undoDepth, _yotdUndo.Count - undoDepth);
            if (_workspace.RootPath == root)
            {
                if (!committed) RestoreYotdUndo();
                _yotdUnsaved = true;
                SaveYotdEdits();
            }
            RefreshYotdActions();
        }
        if (_workspace.RootPath != root) return;
        if (refused != null)
        {
            // A game that can't be finished is never handed out: the whole game is taken back.
            RebuildYotdRows();
            RefreshYotdPanels();
            RefreshYotdNavigator();
            _yotdStatus.Text = "Random Game not made: " + refused;
            if (YotdRandomGameChoiceForTesting == null) await ShowYotdNoticeAsync("This random game can't be finished", refused + " Nothing was changed: try another seed.");
            return;
        }
        if (!committed)
        {
            RebuildYotdRows();
            RefreshYotdPanels();
            RefreshYotdNavigator();
            _yotdStatus.Text = "Random Game stopped. Your previous game was restored.";
            _yotdGameObjectivesDealt = null;
            return;
        }
        string summary = YotdRandomGameSummary(record) + (_yotdGameObjectivesDealt is { } dealt ? " " + dealt : "") + extraWords;
        _yotdGameObjectivesDealt = null;
        _yotdStatus.Text = "Random Game made: " + summary + $" ({clock.Elapsed.TotalMinutes:0.#} min.) Create BIN puts the whole game on a disc.";
        RefreshYotdNavigator();
        if (YotdRandomGameChoiceForTesting == null) await ShowYotdRandomGameMadeAsync(record);
    }

    /// <summary>One level of the game: its new ground (made small when it does not fit; else its own ground kept and its
    /// objects re-laid), or its objects re-laid; the other games' kinds mixed in when asked.</summary>
    private async Task<RandomGameMade> MakeYotdRandomGameLevelAsync(YotdRandomGameLevel planned, YotdRandomGameOptions options, Action<string> progress)
    {
        var level = planned.Level;
        void DescribeHunt(List<string> notes)
        {
            if (options.Game.Sources is not { } recipe) return;
            var imports = _yotdEdits.Find(level.Index, 0)?.Foreign
                .Where(o => o.Random == true).Select(o => YearOfTheDragonForeign.Find(o.Kind))
                .Where(k => k != null && CrossoverBonus.IsBonus(k)).Select(k => k!.SourceClass).ToList() ?? [];
            if (recipe.HuntResult(imports.Count(CrossoverBonus.IsEgg), imports.Contains(CrossoverBonus.Sign)) is { } hunt)
                notes.Add(hunt);
        }
        var made = new RandomGameMade { LevelId = level.Index, Place = level.Name };
        if (_yotdSource is not { Disc: { } disc } source) return made with { Notes = ["Year of the Dragon's disc is not open."] };
        List<string> notes = [];
        planned = planned with { Ground = RandomGameOptions.Without(planned.Ground, YotdRandomGameRecord.Read(_workspace.RootPath)?.Made, level.Index,
            YotdRandomGame.Plan(options).Where(p => p.Way == YotdRandomGameWay.NewGround && p.Ground.Doorways == 0).Select(p => p.Level.Index)) };
        made = made with { Told = RandomGameTold.Of(planned.Ground) };
        bool allGames = options.Game.AllGamesObjects;
        if (source.Areas.FirstOrDefault(a => a.Level == level.Index && a.Main) is { } row && _yotdArea?.Key != row.Key)
        {
            progress($"Opening {level.Name}…");
            await OpenYotdAreaAsync(row);
        }
        byte[] entry = await Task.Run(() => YearOfTheDragonLevels.ReadEntry(disc, level));
        var (_, releaseGems) = source.LevelGems(level.Index, []) ?? (0, 0);
        // A level whose main task relies on its own ground keeps it (YearOfTheDragonRandomGameLogic: the game must stay finishable),
        // unless everything is new: then that task's egg lies on the new ground to pick up (YearOfTheDragonEverythingNew).
        string? keep = planned.Way == YotdRandomGameWay.NewGround && !options.EverythingNew ? YearOfTheDragonRandomGameLogic.KeepsOwnGround(level) : null;
        if (keep != null) notes.Add($"It keeps its own ground: {keep}.");
        if (planned.Way == YotdRandomGameWay.NewGround && keep == null && _yotdArea?.Level == level.Index)
        {
            if (YearOfTheDragonTerrainCompiler.Refusal(level, entry) is { } refused) notes.Add(refused);
            else
            {
                var grounds = YotdGrounds(level, entry);
                if (options.Game.FitEncounters && YearOfTheDragonTerrainCompiler.DoorwayCount(level) == 0)
                {
                    var count = YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(level, 0), entry)
                        .Objects.Select(YearOfTheDragonNewGroundObjects.Role).ToList();
                    int enemies = count.Count(r => r == "enemy"), animals = count.Count(r => r == "fodder");
                    int rewards = count.Count(r => r is "gem" or "container");
                    int objectives = count.Count(r => r == "egg") + YearOfTheDragonAreas.SubAreaCount(level);
                    var ground = planned.Ground with
                    {
                        Size = RandomGamePlanner.EncounterSize(enemies, animals, rewards, objectives, canTryLarge: true),
                        EncounterFloor = RandomGamePlanner.EncounterFloor(enemies, animals, rewards, objectives),
                    };
                    planned = planned with { Ground = ground };
                }
                List<RandomLevelOptions> tries = [planned.Ground];
                if (planned.Ground.Size == LevelSize.Large)
                    tries.Add(planned.Ground with { Size = LevelSize.Medium });
                // A homeworld needs room for all its doorways: another seed, then a larger size; a level small to fit.
                // (A homeworld's doorways need a place each, inside the game's space, with floor in front: several seeds are tried.)
                // (Midnight Mountain's seven doorways and, everything new, its vehicle and the way to the Sorceress: more seeds.)
                if (YearOfTheDragonTerrainCompiler.DoorwayCount(level) > 0)
                {
                    int more = YearOfTheDragonTerrainCompiler.DoorwayCount(level) >= 7 || options.EverythingNew ? 9 : 5, large = YearOfTheDragonTerrainCompiler.DoorwayCount(level) >= 7 ? 4 : 1;
                    tries.AddRange([.. Enumerable.Range(1, more).Select(k => planned.Ground with { Seed = planned.Ground.Seed % 999_999_000 + 7919 * k }),
                        .. Enumerable.Range(0, large).Select(k => planned.Ground with { Size = LevelSize.Large, Seed = planned.Ground.Seed % 999_999_000 + 104_723 * k })]);
                }
                // A level with sub-areas needs a place for each doorway into them, reached from the start: other seeds too.
                else if (YearOfTheDragonAreas.SubAreaCount(level) > 0)
                    tries.AddRange([.. Enumerable.Range(1, 3).Select(k => planned.Ground with { Size = planned.Ground.Size == LevelSize.Large ? LevelSize.Medium : planned.Ground.Size, Seed = planned.Ground.Seed % 999_999_000 + 7919 * k }), .. planned.Ground.Size != LevelSize.Small ? [planned.Ground with { Size = LevelSize.Small }] : Array.Empty<RandomLevelOptions>(),
                        // (Three doorways, Dino Mines' among them, seldom find a place each: more seeds before the level keeps its own ground.)
                        .. Enumerable.Range(4, YearOfTheDragonAreas.SubAreaCount(level) >= 3 ? 6 : 0).Select(k => planned.Ground with { Size = LevelSize.Medium, Seed = planned.Ground.Seed % 999_999_000 + 7919 * k })]);
                else if (planned.Ground.Size != LevelSize.Small) tries.Add(planned.Ground with { Size = LevelSize.Small });
                // Preserve a chase in the campaign even if the first layout only has
                // room for a pickup. Only test extra seeds before the normal fallback.
                // An individual Random Level always uses the previewed layout.
                var candidates = new List<(RandomLevelOptions Ground, bool Chase)>();
                if (options.EverythingNew && level.Index is 9 or 13 or 27)
                {
                    candidates.Add((planned.Ground, true));
                    for (int k = 1; k <= 4; k++)
                        candidates.Add((planned.Ground with { Seed = planned.Ground.Seed % 999_999_000 + 7919 * k }, true));
                }
                candidates.AddRange(tries.Select(t => (t, false)));
                List<string> groundFailures = [];
                foreach (var (asked, seekChase) in candidates)
                {
                    int sizeChange = asked.Size.CompareTo(planned.Ground.Size);
                    progress(seekChase ? "Fitting the egg thief’s chase…" : sizeChange switch
                    {
                        < 0 => "Trying a smaller layout…",
                        > 0 => "Trying a larger layout for the doorways…",
                        _ => "Making its new ground…",
                    });
                    // (The game's skies are as its Skies choice says, after the grounds: YotdRandomGameLooksAsync.)
                    var choice = new RandomLevelChoice(asked, RandomLevelPlace.YotdGround) { Sources = options.Game.Sources, YotdAllGames = allGames, GemSource = options.Game.GemSource, Spyro2OwnSky = true };
                    if (await MakeYotdGroundAsync(level, entry, grounds, choice, null, quiet: true, everythingNew: options.EverythingNew, campaign: options, requireChase: seekChase) is { } ground)
                    {
                        if (_yotdEdits.Find(level.Index, 0)?.NewGround?.ThiefChases is { Count: > 0 })
                            notes.Add(asked.Seed == planned.Ground.Seed
                                ? "Catch the egg thief on a route fitted to this ground."
                                : "Used another layout to keep the egg thief and his chase.");
                        if (sizeChange < 0) notes.Add("Used a smaller layout to fit its memory.");
                        if (sizeChange > 0) notes.Add("Used a larger layout to fit its doorways.");
                        if (options.EverythingNew)
                        {
                            progress("Its people’s new objectives…");
                            await AskForYotdEggsAsync(disc, level, options);
                        }
                        notes.AddRange(YearOfTheDragonTasks.Told(disc, level, _yotdEdits.Find(level.Index, 0)?.NewGround));
                        DescribeHunt(notes);
                        if (ground.Mixed is { Swapped: > 0 } m) notes.Add($"Other games' kinds: {m.KindWords}.");
                        else if (ground.Mixed is { } none && none.Notes.Count > 0) notes.AddRange(none.Notes);
                        var now = source.LevelGems(level.Index, _yotdEdits.OfLevel(level.Index));
                        return made with
                        {
                            Made = true, Kind = "a new ground", Name = ground.Name, Seed = asked.Seed, Size = asked.Size, Look = RandomLevelLookTitle(ground.Look), Faces = ground.Faces, Places = _lastGroundPlaces, SongMood = ground.SongMood,
                            Treasure = now?.Now ?? 0, TreasureWanted = now?.Release ?? releaseGems, Notes = notes,
                        };
                    }
                    groundFailures.Add(_yotdStatus.Text ?? "Its new ground could not be made.");
                }
                notes.AddRange(groundFailures.Distinct(StringComparer.Ordinal));
                notes.Add("It keeps its own ground; its objects were re-laid over it instead.");
            }
        }
        // A homeworld or a friend's level kept for its tasks stays as the game has it (its people's errands and the friend's
        // own objects are not re-laid: a friend's level has no floor of Spyro's own to re-lay them on).
        if (keep != null && (YotdRandomGame.IsHomeworld(level) || YearOfTheDragonTerrainCompiler.FriendClass(level) != null))
        {
            if (_yotdEdits.Find(level.Index, 0) is { } kept)
            {
                var left = YotdGroundGoes(level, kept);
                kept.NewGround = null; kept.Objects.Clear(); kept.Start = null; kept.Added.Clear();
                YotdPowersFollow(level, kept, left.Start);
                YotdPowerChestsFollow(level, kept, left);
                YotdChanged();
            }
            return made with { Made = true, Kind = "its own ground", Name = level.Name, Look = "its own", Treasure = releaseGems, TreasureWanted = releaseGems, Notes = notes };
        }
        // Its own ground (a ground of an earlier game taken back first) and its objects re-laid. A level 1.0.3 or 1.0.4 could
        // not make again has its own ground and still a chest of the one before, so more gems than its total: the same.
        if (_yotdEdits.Find(level.Index, 0) is { } old
            && (old.NewGround != null || source.LevelGems(level.Index, _yotdEdits.OfLevel(level.Index)) is { } held && held.Now > held.Release))
        {
            var left = YotdGroundGoes(level, old);
            old.NewGround = null; old.Objects.Clear(); old.Start = null;
            YotdPowersFollow(level, old, left.Start);
            YotdPowerChestsFollow(level, old, left);
            YotdChanged();
        }
        progress("Placing its objects afresh…");
        if (await RelayYotdLevelAsync(level, planned.ObjectsSeed, allGames, options.Game.GemSource, options) is not { } report)
            return made with { Notes = [.. notes, _yotdStatus.Text ?? "Its objects could not be placed afresh."] };
        DescribeHunt(notes);
        if (report.Swapped > 0) notes.Add($"Other games' kinds: {report.KindWords}.");
        var gems = source.LevelGems(level.Index, _yotdEdits.OfLevel(level.Index));
        return made with
        {
            Made = true, Kind = "objects re-laid", Name = level.Name, Seed = planned.ObjectsSeed, Faces = 0, Look = "its own",
            Treasure = gems?.Now ?? 0, TreasureWanted = gems?.Release ?? releaseGems, Notes = notes,
        };
    }

    /// <summary>Gives a level made anew new objectives of its own (YearOfTheDragonTasks): somebody asks for something this ground has and
    /// gives one of its eggs for it. As many as fit in the level, with room left for the fly-in and the dragons and orbs asked for; the
    /// other eggs stay where they lie.</summary>
    private async Task AskForYotdEggsAsync(Spyro.Editor.Core.Music.YearOfTheDragonDisc disc, YearOfTheDragonLevel level, YotdRandomGameOptions options)
    {
        if (!YearOfTheDragonTasks.Offered(level) || _yotdSource is not { } source || _yotdEdits.Find(level.Index, 0) is not { NewGround.Eggs: not null } main) return;
        var trial = YotdEdits.FromJson(_yotdEdits.ToJson());
        var tried = trial.For(new YearOfTheDragonArea(level, 0));
        var (given, asked) = await Task.Run(() =>
        {
            if (options.FlyIn && YearOfTheDragonFlyIn.Refusal(level) is null)
            {
                tried.FlyIn = true;
                if (YotdLevelRefusal(level, trial, options) != null) tried.FlyIn = null;
            }
            List<Spyro2LevelTask> fits;
            int all;
            try
            {
                // (A level made again has its power-up and the chest beside it already; in a game made anew they come after the objectives.
                // So these are chosen as if they were not there, for the same ones again, unless one would stand in their way.)
                var bare = YotdEdits.FromJson(trial.ToJson());
                YotdWithoutPowers(disc, level, bare.For(new YearOfTheDragonArea(level, 0)));
                fits = Chosen(bare);
                var powers = tried.Foreign.Where(f => Spyro.Editor.Core.Powers.YotdPowers.IsPowerKind(f.Kind)).Select(f => f.Position).ToList();
                if (powers.Count > 0 && YearOfTheDragonTasks.Places(new YotdNewGround { Level = level.Index, Tasks = fits }).Any(p => powers.Any(at => MathF.Abs(at.Z - p.Z) <= 200
                    && MathF.Sqrt((at.X - p.X) * (at.X - p.X) + (at.Y - p.Y) * (at.Y - p.Y)) < Spyro.Editor.Core.Powers.PowerPlaces.Room - 1))) fits = Chosen(trial);
                all = fits.Count;
            }
            catch (Exception e) when (e is IOException or InvalidDataException or ArgumentException or InvalidOperationException)
            {
                EditorDiagnostics.RecordException($"Year of the Dragon objectives: {level.Name}", e);
                return ([], 0);
            }
            List<Spyro2LevelTask> Chosen(YotdEdits edits)
            {
                var written = YearOfTheDragonExport.Preview(disc, level, edits.OfLevel(level.Index), source.Foreign);
                return [.. YearOfTheDragonTasks.Choose(disc, level, edits.For(new YearOfTheDragonArea(level, 0)), written, RandomGamePlanner.SlotSeed(options.Game.Seed ^ 0x5441_534B, level.Index),
                    YearOfTheDragonTerrainCompiler.FallHeight(disc.Executable(), level)).Select(c => c.Task)];
            }
            foreach (var task in fits) YearOfTheDragonTasks.Give(tried, task);
            while (fits.Count > 0 && YotdLevelRefusal(level, trial, options) is { } refusal)
            {
                EditorDiagnostics.RecordAction($"Year of the Dragon objectives: {level.Name} takes {fits.Count - 1} of {all} ({refusal})");
                YearOfTheDragonTasks.TakeBack(tried, fits[^1]);
                fits.RemoveAt(fits.Count - 1);
            }
            return (fits, all);
        });
        if (given.Count == 0) return;
        foreach (var task in given) YearOfTheDragonTasks.Give(main, task);
        EditorDiagnostics.RecordAction($"Year of the Dragon objectives: {level.Name}: {given.Count} of {asked}");
        YotdChanged();
        if (_yotdArea?.Level == level.Index) { RebuildYotdRows(); RefreshYotdPanels(); }
    }

    /// <summary>The Random Game as the shared fix loop works on it (RandomGameLogic.FixAsync): the game's logic as the edits
    /// stand; a level made again with another seed (only when what it broke is its doorways, not a task: another seed
    /// would not change a task); a level kept on its own ground (its objects re-laid; a homeworld as the game has it).</summary>
    private sealed class YotdLogicHost(MainWindow window, IReadOnlyList<YotdRandomGameLevel> plan, YotdRandomGameOptions options, Action<string> progress) : IRandomGameLogicHost
    {
        public List<RandomGameMade> Made { get; } = [];
        public List<int> Kept { get; } = [];

        public RandomGameLogicGame Logic() => YearOfTheDragonRandomGameLogic.Game(window._yotdEdits, options.Game.Seed);

        public Task<string?> MoveCollectiblesAsync(RandomGameLogicVerdict verdict) => Task.FromResult<string?>(null);

        private YotdRandomGameLevel? Planned(string key) => YearOfTheDragonRandomGameLogic.LevelOf(key) is { } level
            ? plan.FirstOrDefault(p => p.Level.Index == level.Index)
            : null;

        public async Task<string?> RemakeAsync(string key, int attempt, RandomGameLogicVerdict verdict)
        {
            if (Planned(key) is not { } planned || !options.EverythingNew && YearOfTheDragonRandomGameLogic.KeepsOwnGround(planned.Level) != null || YotdRandomGame.IsHomeworld(planned.Level)) return null;
            var again = planned with { Ground = planned.Ground with { Seed = planned.Ground.Seed % 999_999_000 + 104_729 * attempt } };
            progress($"{planned.Level.Name}: made again with another seed…");
            var made = await window.MakeYotdRandomGameLevelAsync(again, options, progress);
            Made.Add(made);
            return $"{planned.Level.Name} was made again (seed {again.Ground.Seed}).";
        }

        public async Task<string?> KeepOriginalAsync(string key, RandomGameLogicVerdict verdict)
        {
            if (Planned(key) is not { } planned) return null;
            var level = planned.Level;
            string why = YearOfTheDragonRandomGameLogic.Breaks(level, window._yotdEdits.Find(level.Index, 0)?.NewGround).FirstOrDefault()?.Why ?? "the game could not be finished with its new ground";
            progress($"{level.Name}: keeps its own ground…");
            RandomGameMade made;
            if (YotdRandomGame.IsHomeworld(level))
            {
                // A homeworld keeps the game's own (its people's errands are not re-laid on its ground).
                if (window._yotdEdits.Find(level.Index, 0) is { } old)
                {
                    var left = window.YotdGroundGoes(level, old);
                    old.NewGround = null; old.Objects.Clear(); old.Start = null;
                    window.YotdPowersFollow(level, old, left.Start);
                    window.YotdPowerChestsFollow(level, old, left);
                    window.YotdChanged();
                }
                var gems = window._yotdSource?.LevelGems(level.Index, window._yotdEdits.OfLevel(level.Index));
                made = new RandomGameMade
                {
                    LevelId = level.Index, Place = level.Name, Made = true, Kind = "its own ground", Name = level.Name, Look = "its own",
                    Treasure = gems?.Now ?? 0, TreasureWanted = gems?.Release ?? 0, Notes = [$"It keeps its own ground: {why}."],
                };
            }
            else
            {
                made = await window.MakeYotdRandomGameLevelAsync(planned with { Way = YotdRandomGameWay.Relaid }, options, progress);
                made = made with { Notes = [.. made.Notes, $"It keeps its own ground: {why}."] };
            }
            Made.Add(made);
            Kept.Add(level.Index);
            return $"{level.Name} keeps its own ground ({why}).";
        }
    }

    /// <summary>The songs and skies of the game's levels as asked (Year of the Dragon's shuffled, or of all three games;
    /// skies only where the level has memory for them), in words.</summary>
    private async Task<IReadOnlyList<string>> YotdRandomGameLooksAsync(IReadOnlyList<YearOfTheDragonLevel> levels, YotdRandomGameOptions options, IReadOnlyList<RandomGameMade> made)
    {
        List<string> said = [];
        if (_yotdSource?.Disc is not { } disc) return said;
        var discs = YotdOtherDiscs();
        // Brand-new songs, if asked for: each level's by its own seed and what it looks like (its own ground: what it is), and
        // unlike the other levels' songs, those of its own homeworld (nine levels each) above all.
        Func<YearOfTheDragonLevel, NewSong>? brandNew = null;
        if (options.Game.NewSongSounds(NewSongGames()) is { } sounds)
        {
            var places = levels.Select(level =>
            {
                var one = made.FirstOrDefault(m => m.LevelId == level.Index);
                return (level.Index, World: level.Index / 9, Seed: one?.Seed is > 0 and var own ? own : RandomGamePlanner.SlotSeed(options.Game.Seed, level.Index), Mood: one?.SongMood ?? NewSongChooser.MoodOf(null, level.Name));
            }).ToList();
            var dealt = await Task.Run(() => NewSongChooser.Deal(places, sounds));
            brandNew = level => dealt[level.Index];
        }
        said.AddRange(YotdRandomGame.SetSongs(_yotdEdits, levels, options.Songs, options.Game.Seed, discs.Spyro1Image != null, discs.Spyro2Image != null, options.Game.Sources, brandNew));
        if (options.Skies != YotdSkyShuffle.Own)
        {
            var edits = YotdEdits.FromJson(_yotdEdits.ToJson());
            var foreign = _yotdSource.Foreign;
            var skies = await Task.Run(() =>
            {
                Spyro2Disc? spyro2 = null;
                try { spyro2 = discs.Spyro2Image is { } path ? new Spyro2Disc(path) : null; }
                catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException) { }
                List<(YearOfTheDragonLevel Level, OtherGameSky Sky)> chosen = [];
                foreach (var level in levels)
                {
                    OtherGameSky? pick = null;
                    bool open = edits.Find(level.Index, 0)?.NewGround != null;
                    foreach (var (game, index) in YotdRandomGame.SkyChoices(level, options.Skies, options.Game.Seed, spyro2 != null, 6, discs.Spyro1Image != null))
                    {
                        try
                        {
                            var sky = game == OtherGameSky.Spyro2 ? Spyro2OtherSkies.Sky(spyro2!, Spyro2Levels.All[index])
                                : game == OtherGameSky.Spyro1 ? Spyro1Skies.Sky(discs.Spyro1Image!, Spyro1Skies.All[index])
                                : YearOfTheDragonSkies.Sky(disc, YearOfTheDragonLevels.All[index]);
                            if (YearOfTheDragonExport.CampaignRefusal(disc, level, edits, foreign, proposedSky: sky) != null) continue;
                            // Retain the first fitting sky as a fallback. Only automatic
                            // selections on generated terrain need the extra horizon check.
                            pick ??= sky;
                            if (open)
                            {
                                var decoded = Spyro2Sky.Decode(Convert.FromBase64String(sky.Block));
                                if (!YotdRandomGame.HasOpenHorizon(Spyro2Sky.Render(decoded, 128), decoded.Background)) continue;
                            }
                            pick = sky;
                            break;
                        }
                        catch (Exception e) when (e is IOException or InvalidDataException) { }
                    }
                    if (pick != null) chosen.Add((level, pick));
                }
                return chosen;
            });
            foreach (var (level, sky) in skies)
            {
                YearOfTheDragonSkies.SetSky(_yotdEdits, level, sky);
                said.Add($"{level.Name} has the sky of {sky.Name}.");
            }
        }
        YotdChanged();
        return said;
    }

    /// <summary>"16 new grounds", "3 new grounds, 2 levels with their objects re-laid", "5 levels with their objects re-laid".</summary>
    private static string YotdWaysWords(int ground, int relaid)
    {
        string relay = $"{Count(relaid, "level", "levels")} with {(relaid == 1 ? "its" : "their")} objects re-laid";
        return relaid == 0 ? Count(ground, "new ground", "new grounds") : ground == 0 ? relay : $"{Count(ground, "new ground", "new grounds")}, {relay}";
    }

    /// <summary>What the game holds, in words: the levels made anew and how, their gems against their totals, the levels
    /// that did not get everything.</summary>
    internal static string YotdRandomGameSummary(YotdRandomGameRecord record)
    {
        var made = record.Made.Where(m => m.Made).ToList();
        int ground = made.Count(m => m.Kind == "a new ground"), asIs = made.Count(m => m.Kind == "its own ground");
        string failed = string.Join(", ", record.Made.Where(m => !m.Made).Select(m => m.Place));
        var off = made.Where(m => m.Treasure != m.TreasureWanted).Select(m => m.Place).ToList();
        return $"{Count(made.Count - asIs, "level", "levels")} made anew ({YotdWaysWords(ground, made.Count - ground - asIs)}); " +
            $"their gems {made.Sum(m => m.Treasure):N0} of {made.Sum(m => m.TreasureWanted):N0}; every egg kept." +
            (off.Count > 0 ? $" Gems not adding up: {string.Join(", ", off)}." : "") + (failed.Length > 0 ? $" Not made (they stay as they were): {failed}." : "") +
            (record.KeptOwnGround is { Count: > 0 } kept ? $" {Count(kept.Count, "level keeps", "levels keep")} {(kept.Count == 1 ? "its" : "their")} own ground for {(kept.Count == 1 ? "its" : "their")} tasks ({string.Join(", ", kept.Select(i => YearOfTheDragonLevels.All[i].Name))})." : "") +
            (record.Logic is { Length: > 0 } logic ? " " + logic : "");
    }

    private async Task ShowYotdRandomGameMadeAsync(YotdRandomGameRecord record)
    {
        if (await ReviewRandomGameAsync(SceneryGame.YearOfTheDragon, "Your random Year of the Dragon game is made",
            YotdRandomGameSummary(record), record.Made, YotdRandomGame.NotRandomized,
            music: record.SongsAndSkies, tasks: record.TaskEggs, campaignSeed: record.Seed,
            settings: new(record.Difficulty, record.Size, record.FitEncounters, record.Swimming, record.Sources) { NewSongs = record.NewSongs })) await CreateYotdBinAsync();
    }
}
