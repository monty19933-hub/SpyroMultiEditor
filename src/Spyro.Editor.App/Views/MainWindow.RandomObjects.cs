using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Diagnostics;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Scene;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.App.Views;

/// <summary>Objects › Random objects: fills a level you built with objects placed the way the game places them
/// (<see cref="LevelScatter"/>): pick whose things (a level's animals and chests) and whose enemies, how hard it should
/// be, type the treasure the level should hold and how many dragonfly eggs, and press Randomize. Every press takes away what the last one
/// placed and places anew, another way. Everything it places is an ordinary added object.</summary>
public sealed partial class MainWindow
{
    /// <param name="EnemyLevelKey">Whose enemies ("" : the level type's).</param>
    /// <param name="EnemyClass">One kind of enemy only (its class), or 0 for all of that level's kinds.</param>
    /// <param name="Treasure">The gems the level holds in all when it is done, as the game counts them.</param>
    /// <param name="Difficulty">How hard the arrangement is (<see cref="LevelScatter.Request.Difficulty"/>); it also sets
    /// how many animals there are for Sparx (none in Kaizo) and whether there is an extra life (none in Kaizo).</param>
    /// <param name="Scenery">The level type's own scenery too: its trees or cactuses, torches and lamps, flowers and grass.</param>
    /// <param name="TealGems">A rare few teal gems (50 each) take part of the treasure (<see cref="LevelScatter.HighGemsFor"/>).</param>
    /// <param name="RainbowGems">A rare few rainbow gems (100 each) take part of the treasure.</param>
    /// <param name="BothGames">Objects from both games: Spyro 2's kinds that can come into Spyro the Dragon (its gems, pots,
    /// vases, chests, sheep, frogs, ladybirds, rats, bone warrior, torches and lamp posts: <see cref="Spyro.Editor.Core.Spyro2ToSpyro1.Spyro2IntoSpyro1"/>)
    /// take part of the level's own (needs the Spyro 2 disc).</param>
    /// <param name="Orbs">Spyro 2's orbs to hide in the level, collectibles counted toward 100% (needs the Spyro 2 disc).</param>
    /// <param name="YotdEggs">Year of the Dragon's eggs to hide, counted as the game's eggs (needs the Year of the Dragon disc).</param>
    /// <param name="LockedChest">A locked chest with its key: true or false asks for one or none (Create › Random Game…
    /// keeps a place's own); null leaves it to the chests' choice, as before.</param>
    /// <param name="Yotd">Year of the Dragon's kinds too ("all three games", with <paramref name="BothGames"/>): its gems,
    /// gem baskets, vases and bottles, bunnies, frogs and lizards, rhynoc and scorpion, torches (<see cref="Spyro.Editor.Core.Spyro2ToSpyro1.YotdIntoSpyro1"/>;
    /// needs the Year of the Dragon disc).</param>
    internal sealed record RandomObjectsChoice(string LevelKey, string EnemyLevelKey, int EnemyClass, int Enemies, int Treasure, int Eggs,
        bool Chests = true, bool Animals = true, bool Thieves = true, bool Dragons = true, bool Exit = true, long? Seed = null,
        LevelDifficulty Difficulty = LevelDifficulty.Medium, bool Scenery = true, bool TealGems = false, bool RainbowGems = false,
        bool BothGames = false, int Orbs = 0, int YotdEggs = 0, bool Yotd = false, bool? LockedChest = null)
    {
        public int? DragonCount { get; init; }
        public int? ModelBudget { get; init; }

        /// <summary>Models of the level's list kept free while the kinds are tried on, for what comes on top of them (its dragons,
        /// the way out, orbs and eggs): raised by itself when the finished arrangement needs more than the list holds.</summary>
        public int SparedModels { get; init; }
        public RandomSources? Sources { get; init; }
        public RandomGemSource GemSource { get; init; }
    }

    /// <summary>What "both games" draws on, in one line for the Random objects card.</summary>
    internal const string BothGamesObjectsNote =
        "Both games: Spyro 2's gems, pots, vases, chests, sheep, frogs, ladybirds, rats, its bone warrior and its torches and lamp posts join Spyro the Dragon's " +
        "(each behaves as the nearest Spyro the Dragon object; needs your Spyro 2 disc). Orbs and Year of the Dragon eggs are collectibles that count toward 100%.";

    /// <summary>What "all three games" adds (after <see cref="BothGamesObjectsNote"/>).</summary>
    internal const string AllGamesObjectsNote =
        "All three games: Year of the Dragon's gems, gem baskets, vases and bottles, bunnies, frogs, lizards, its rhynoc and scorpion and its torches join them too " +
        "(needs your Year of the Dragon disc; without it the other two games' are used).";

    /// <summary>The "Objects from" choices (the first two in their old places).</summary>
    internal static readonly string[] RandomObjectsFromChoices =
        ["This game: Spyro the Dragon's objects", "Both games: Spyro the Dragon's and Spyro 2's", "All three games: Year of the Dragon's too"];

    /// <summary>What a scenery object of the game is to Random objects, by its class: a tree or cactus, a torch or lamp
    /// that stands on the floor, one that hangs on a wall, or flowers and grass. Null: not placed (flags fly from
    /// tower tops, a stalactite hangs from a roof, tents and banners belong to one level's own places).</summary>
    internal static LevelScatter.Kind? RandomObjectsSceneryKind(int classId) => classId switch
    {
        0x07F or 0x08A or 0x08D or 0x0DE or 0x0DF or 0x0E0 or 0x162 or 0x163 or 0x164 or 0x1F3 or 0x1F4 or 0x1F7 or 0x1F8 or 0x0CE or 0x0EF or 0x0F2 or 0x1EF => LevelScatter.Kind.Tree,
        0x1E6 or 0x081 or 0x040 or 0x192 => LevelScatter.Kind.Light,
        0x080 or 0x04A => LevelScatter.Kind.WallLight,
        0x150 or 0x156 or 0x1F5 or 0x005 or 0x050 => LevelScatter.Kind.Plant,
        _ => null,
    };

    /// <summary>What the last Randomize placed, by kind (for tests and the card's note).</summary>
    internal IReadOnlyDictionary<string, int> LastRandomObjects { get; private set; } = new Dictionary<string, int>();
    /// <summary>Of what the last Randomize placed, Spyro 2's kinds by name (for tests and the note).</summary>
    internal IReadOnlyDictionary<string, int> LastRandomObjectsFromSpyro2 { get; private set; } = new Dictionary<string, int>();
    /// <summary>Of what the last Randomize placed, Year of the Dragon's kinds by name.</summary>
    internal IReadOnlyDictionary<string, int> LastRandomObjectsFromYotd { get; private set; } = new Dictionary<string, int>();
    /// <summary>Why Create BIN would refuse what the last Randomize placed (null: it would not).</summary>
    internal string? LastRandomObjectsRefusal { get; private set; }

    private Border? _randomObjectsCard;
    private ComboBox? _randomObjectsLevel, _randomObjectsEnemyLevel, _randomObjectsEnemyKind, _randomObjectsDifficulty;
    private NumericUpDown? _randomObjectsTreasure, _randomObjectsEggs, _randomObjectsOrbs, _randomObjectsYotdEggs;
    private ComboBox? _randomObjectsFrom;
    private CheckBox? _randomObjectsEnemies, _randomObjectsChests, _randomObjectsAnimals, _randomObjectsThieves, _randomObjectsDragons, _randomObjectsExit;
    private CheckBox? _randomObjectsScenery, _randomObjectsTeal, _randomObjectsRainbow;
    private TextBlock? _randomObjectsNote;
    private List<(int Class, string Name)> _randomObjectsEnemyKinds = [];
    private string? _randomObjectsScene;
    private readonly Random _randomObjectsSeeds = new();
    /// <summary>The enemies a level of this treasure and difficulty gets: as many as the game's own levels have for
    /// their treasure (about seven for every hundred gems), fewer when easy, more when hard.</summary>
    internal static int RandomObjectsEnemies(LevelDifficulty difficulty, int treasure = 300) => LevelScatter.EnemiesFor(treasure, difficulty);

    /// <summary>The levels whose things can be chosen: the game's levels on foot (not the flights).</summary>
    private List<LevelDefinition> RandomObjectsLevels() =>
        [.. _retailCatalog.Levels.Where(l => l.LevelId is >= 10 and <= 64 && l.SourceWadEntry > 0 && !l.Key.Contains("flight", StringComparison.OrdinalIgnoreCase)).OrderBy(l => l.LevelId)];

    private Border BuildRandomObjectsCard()
    {
        var levels = RandomObjectsLevels();
        StackPanel content = new();
        content.Children.Add(new TextBlock
        {
            TextWrapping = TextWrapping.Wrap, FontSize = 12, Foreground = new SolidColorBrush(Color.FromRgb(90, 98, 110)),
            Text = "Fills the level the way the game's own levels are filled, by their measure: for the gems you ask for, about as many chests, enemies and loose gems as a level of the game with that treasure has. Most of the treasure is in chests and with enemies; loose gems, mostly reds and greens, lie in ones, twos and threes by the walls and along the way, the best at the hardest places. Press it again for another arrangement.",
        });
        ComboBox Combo(string name, IEnumerable<string> items, int selected = 0) =>
            new() { Name = name, HorizontalAlignment = HorizontalAlignment.Stretch, ItemsSource = items.ToArray(), SelectedIndex = selected };
        Control Row(string label, Control control, string? tip = null)
        {
            Grid row = new() { ColumnDefinitions = new ColumnDefinitions("120,*") };
            TextBlock text = new() { Text = label, VerticalAlignment = VerticalAlignment.Center, FontSize = 12 };
            if (tip != null) { ToolTip.SetTip(text, tip); ToolTip.SetTip(control, tip); }
            Grid.SetColumn(control, 1);
            row.Children.Add(text); row.Children.Add(control);
            return row;
        }
        _randomObjectsFrom = Combo("RandomObjectsFrom", RandomObjectsFromChoices);
        content.Children.Add(Row("Objects from", _randomObjectsFrom, "Whose objects: Spyro the Dragon's only, Spyro 2's gems, pots, vases, chests, animals, bone warrior, torches and lamp posts mixed in with them, or Year of the Dragon's too (each behaves as the nearest Spyro the Dragon object, so the level's gems, saves and 100% work as always)."));
        content.Children.Add(new TextBlock { Name = "RandomObjectsFromNote", Text = BothGamesObjectsNote + " " + AllGamesObjectsNote, TextWrapping = TextWrapping.Wrap, FontSize = 12, Foreground = new SolidColorBrush(Color.FromRgb(90, 98, 110)), Margin = new Thickness(0, 0, 0, 4) });
        _randomObjectsLevel = Combo("RandomObjectsLevel", levels.Select(l => l.DisplayName));
        _randomObjectsEnemyLevel = Combo("RandomObjectsEnemyLevel", new[] { "The same level" }.Concat(levels.Select(l => l.DisplayName)));
        _randomObjectsEnemyKind = Combo("RandomObjectsEnemyKind", ["All of its enemies"]);
        _randomObjectsDifficulty = Combo("RandomObjectsDifficulty", ["Easy", "Medium", "Hard", "Kaizo"], 1);
        _randomObjectsTreasure = new() { Name = "RandomObjectsTreasure", Minimum = 0, Maximum = 2000, Increment = 10, Value = 300, FormatString = "0", HorizontalAlignment = HorizontalAlignment.Stretch };
        _randomObjectsEggs = new() { Name = "RandomObjectsEggs", Minimum = 0, Maximum = 12, Increment = 1, Value = 0, FormatString = "0", HorizontalAlignment = HorizontalAlignment.Stretch };
        content.Children.Add(Row("Level type", _randomObjectsLevel, "Whose things: that level's animals, chests and gems."));
        content.Children.Add(Row("Enemy type", _randomObjectsEnemyLevel, "Whose enemies: the same level's, or another level's."));
        content.Children.Add(Row("", _randomObjectsEnemyKind, "All of that level's kinds of enemy, or one kind only."));
        content.Children.Add(Row("Difficulty", _randomObjectsDifficulty, "Easy: a few enemies, kept well back from where Spyro comes in, and plenty of animals for Sparx. Medium: as the game's own levels. Hard: many enemies waiting close together, few animals, more of the treasure behind enemies and chests. Kaizo: enemies everywhere, no animals for Sparx and no extra life."));
        content.Children.Add(Row("Gems", _randomObjectsTreasure, "The treasure the level holds in all, as the game counts it (a red gem 1, green 2, blue 5, gold 10, pink 25). Loose gems of every colour, with what the chests and enemies give, come to exactly this."));
        content.Children.Add(Row("Dragonfly eggs", _randomObjectsEggs, "Dragonfly eggs to hide in the level. They come from the Japanese version of the game: choose that disc in Add object… first."));
        _randomObjectsOrbs = new() { Name = "RandomObjectsOrbs", Minimum = 0, Maximum = 12, Increment = 1, Value = 0, FormatString = "0", HorizontalAlignment = HorizontalAlignment.Stretch };
        _randomObjectsYotdEggs = new() { Name = "RandomObjectsYotdEggs", Minimum = 0, Maximum = 12, Increment = 1, Value = 0, FormatString = "0", HorizontalAlignment = HorizontalAlignment.Stretch };
        content.Children.Add(Row("Spyro 2 orbs", _randomObjectsOrbs, "Spyro 2's orbs to hide at the level's hardest places: collectibles the inventory counts level by level, saved on the memory card, part of 100% and of what opens Gnasty's Loot. Needs your Spyro 2 disc. Dragonfly eggs are saved separately when orbs use the inventory column."));
        content.Children.Add(Row("Year of the Dragon eggs", _randomObjectsYotdEggs, "Year of the Dragon's eggs to hide: each is one of the game's eggs (the egg row, 100%, Gnasty's Loot). Needs your Year of the Dragon disc (Look › Music)."));
        CheckBox Box(string name, string text, string tip) { CheckBox box = new() { Name = name, Content = text, IsChecked = true, FontSize = 12 }; ToolTip.SetTip(box, tip); return box; }
        _randomObjectsEnemies = Box("RandomObjectsEnemies", "Enemies", "The enemy type's enemies, waiting in the rooms beyond the first and on the paths: as many as a level of the game with that many gems has, fewer when easy, more when hard.");
        _randomObjectsChests = Box("RandomObjectsChests", "Chests of every kind", "Baskets and vases, strong chests, chests that take three flames, firework and spring chests, an extra life, and a locked chest with its key.");
        _randomObjectsAnimals = Box("RandomObjectsAnimals", "Animals", "The level type's animals (sheep, rabbits, chickens…), in little groups: food for Sparx.");
        _randomObjectsThieves = Box("RandomObjectsThieves", "Egg thieves", "The egg thieves this level's place in the game has, each with a run; in a place that has none (a new world's levels, your new level, many of the game's own), one egg thief. Every thief is an egg of the game: its totals (inventory, 100%, Gnasty's Loot) follow at Create BIN.");
        _randomObjectsDragons = Box("RandomObjectsDragons", "Dragons", "The dragons this level's place in the game has, spread through the rooms. A level of your new world takes the dragons of the level whose objects you chose above (its homeworld: Artisans').");
        _randomObjectsExit = Box("RandomObjectsExit", "The way out", "A Return Home vortex at the far end from where Spyro starts (in a new world's level it leads back to the world's homeworld); in a homeworld, its balloonist and his balloon.");
        _randomObjectsScenery = Box("RandomObjectsScenery", "Trees, torches, flowers", "The level type's own scenery, placed the way that level has it: trees or cactuses on open ground or along the banks, torches and lamp posts by the edges of paths, lamps on the walls, flowers and grass in little clusters. Levels whose scenery is part of their land have none to place.");
        _randomObjectsTeal = Box("RandomObjectsTeal", "Teal gems (50)", "A rare few teal gems worth 50 each, each alone at one of the level's hardest places: on a ledge only a glide reaches, at the top of a climb, at the far end. They are part of the Gems total, which stays exact. A level needs 100 gems for one.");
        _randomObjectsRainbow = Box("RandomObjectsRainbow", "Rainbow gems (100)", "A rare few rainbow gems worth 100 each, each alone at one of the level's hardest places. They are part of the Gems total, which stays exact. A level needs 200 gems for one (300 with teal gems too).");
        _randomObjectsTeal.IsChecked = _randomObjectsRainbow.IsChecked = false;
        Grid boxes = new() { ColumnDefinitions = new ColumnDefinitions("*,*"), RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto,Auto") };
        foreach (var (box, i) in new[] { _randomObjectsEnemies, _randomObjectsChests, _randomObjectsAnimals, _randomObjectsThieves, _randomObjectsDragons, _randomObjectsExit, _randomObjectsScenery }.Select((b, i) => (b, i)))
        { Grid.SetColumn(box, i % 2); Grid.SetRow(box, i / 2); boxes.Children.Add(box); }
        // The rare gems on a row of their own: they are off unless asked for.
        Grid.SetColumn(_randomObjectsTeal, 0); Grid.SetRow(_randomObjectsTeal, 4); boxes.Children.Add(_randomObjectsTeal);
        Grid.SetColumn(_randomObjectsRainbow, 1); Grid.SetRow(_randomObjectsRainbow, 4); boxes.Children.Add(_randomObjectsRainbow);
        content.Children.Add(boxes);
        Button randomize = NewAsyncButton("Randomize", async () => { if (ReadRandomObjectsChoice() is { } choice) await RandomizeObjectsAsync(choice); });
        randomize.Name = "RandomObjectsRandomize";
        StyleModernPrimaryButton(randomize, ModernBlue);
        Button remove = NewButton("Remove Them", () => { RemoveRandomObjects(true); });
        remove.Name = "RandomObjectsRemove";
        StyleModernSecondaryButton(remove);
        ToolTip.SetTip(remove, "Takes away everything Randomize placed. What you added yourself stays.");
        Grid buttons = new() { ColumnDefinitions = new ColumnDefinitions("*,8,*") };
        Grid.SetColumn(remove, 2);
        randomize.HorizontalAlignment = remove.HorizontalAlignment = HorizontalAlignment.Stretch;
        buttons.Children.Add(randomize); buttons.Children.Add(remove);
        content.Children.Add(buttons);
        _randomObjectsNote = new() { Name = "RandomObjectsNote", TextWrapping = TextWrapping.Wrap, FontSize = 12, IsVisible = false };
        content.Children.Add(_randomObjectsNote);
        _randomObjectsLevel.SelectionChanged += (_, _) => RefreshRandomObjectsEnemyKinds();
        _randomObjectsEnemyLevel.SelectionChanged += (_, _) => RefreshRandomObjectsEnemyKinds();
        _randomObjectsCard = TerrainCard("Random objects", content);
        _randomObjectsCard.Name = "RandomObjectsCard";
        _randomObjectsCard.IsVisible = false;
        return _randomObjectsCard;
    }

    /// <summary>The card shows in a level you built; its level type starts as the level this one takes the place of (or
    /// <paramref name="look"/>, the level a generated level was made in the style of) and its gems as that level's treasure.</summary>
    private void RefreshRandomObjectsCard(string? look = null, LevelDifficulty? difficulty = null, bool bothGames = false, bool allGames = false)
    {
        if (_randomObjectsCard == null) return;
        if (difficulty is { } made && _randomObjectsDifficulty != null) _randomObjectsDifficulty.SelectedIndex = (int)made;
        // A level made in a look of Spyro 2 (or of both games) starts on both games' objects; in a look of Year of the
        // Dragon, on all three games'.
        if (allGames && _randomObjectsFrom != null) _randomObjectsFrom.SelectedIndex = 2;
        else if (bothGames && _randomObjectsFrom != null && _randomObjectsFrom.SelectedIndex < 1) _randomObjectsFrom.SelectedIndex = 1;
        _randomObjectsCard.IsVisible = _freshSceneDocument != null;
        if (_freshSceneDocument == null || _randomObjectsLevel == null) return;
        // Only when another level is opened (or a look is given): the choices stay as the user left them otherwise.
        if (look == null && _randomObjectsScene == _freshSceneDocument.Id) return;
        _randomObjectsScene = _freshSceneDocument.Id;
        var levels = RandomObjectsLevels();
        string? key = look ?? _freshSceneDocument.TargetBinding?.LevelKey;
        int at = key == null ? -1 : levels.FindIndex(l => string.Equals(l.Key, key, StringComparison.OrdinalIgnoreCase));
        if (at >= 0) _randomObjectsLevel.SelectedIndex = at;
        if (_randomObjectsNote != null) _randomObjectsNote.IsVisible = false;
        RefreshRandomObjectsEnemyKinds();
    }

    private string RandomObjectsEnemyLevelKey()
    {
        var levels = RandomObjectsLevels();
        // No levels to choose from (a project whose level list has not been read from a disc yet).
        if (levels.Count == 0) return "";
        int type = Math.Clamp(_randomObjectsLevel?.SelectedIndex ?? 0, 0, levels.Count - 1), enemy = _randomObjectsEnemyLevel?.SelectedIndex ?? 0;
        return enemy <= 0 || enemy > levels.Count ? levels[type].Key : levels[enemy - 1].Key;
    }

    /// <summary>The kinds of enemy the chosen level has, once the disc's objects have been read (until then: all of them).</summary>
    private void RefreshRandomObjectsEnemyKinds()
    {
        if (_randomObjectsEnemyKind == null) return;
        string key = RandomObjectsEnemyLevelKey();
        _randomObjectsEnemyKinds = _universalCatalog is { } ready
            ? [.. RandomObjectsEnemies(ready.Entries, key).Select(k => (k.Entry.ClassId, k.Entry.Name)).OrderBy(k => k.Name, StringComparer.OrdinalIgnoreCase)]
            : [];
        _randomObjectsEnemyKind.ItemsSource = new[] { "All of its enemies" }.Concat(_randomObjectsEnemyKinds.Select(k => k.Name)).ToArray();
        _randomObjectsEnemyKind.SelectedIndex = 0;
    }

    /// <summary>0 for one that stands on its own, 1 for one that names another object of its level (<see cref="UniversalPartnerRows"/>).</summary>
    private int StandsAlone(UniversalMobyVariant v)
    {
        if (_universalCatalog is not { } ready) return 0;
        try { var data = ready.Library.Get(v.SourceLevelKey).Data; return UniversalPartnerRows.Of(data, data.CaptureRow(v.SourceLevelKey, v.SourceRow)).Count == 0 ? 0 : 1; }
        catch (Exception e) when (e is InvalidDataException or ArgumentException or IndexOutOfRangeException) { return 0; }
    }

    private List<(UniversalMobyCatalogEntry Entry, UniversalMobyVariant Variant)> RandomObjectsEnemies(IReadOnlyList<UniversalMobyCatalogEntry> entries, string key)
    {
        bool IsEnemy(UniversalMobyVariant v)
        {
            if (!_universalSourceNames.TryGetValue((v.SourceLevelKey, v.SourceRow), out var name)) return false;
            var (category, subcategory) = UniversalMobyCatalogBuilder.Categorize(name.Item1, name.Item2);
            return category == "Enemies" && subcategory != "Egg Thieves" && !name.Item2.Contains("candidate", StringComparison.OrdinalIgnoreCase);
        }
        return [.. entries.Where(e => e.Placeable)
            .Select(e => (e, e.Variants.Where(v => string.Equals(v.SourceLevelKey, key, StringComparison.OrdinalIgnoreCase)
                && v.Extractable && v.HasBehavior && (v.HasLocalModel || v.SharedModel) && IsEnemy(v)
                && !UniversalPartnerRows.NeedsPartner(v.SourceLevelKey, v.ClassId)).OrderBy(StandsAlone).FirstOrDefault()))
            .Where(p => p.Item2 != null).Select(p => (p.e, p.Item2!))];
    }

    private RandomObjectsChoice? ReadRandomObjectsChoice()
    {
        if (_randomObjectsLevel == null) return null;
        var levels = RandomObjectsLevels();
        if (levels.Count == 0) { _statusText.Text = "Random objects needs the original Spyro the Dragon disc: open your game first."; return null; }
        string type = levels[Math.Clamp(_randomObjectsLevel.SelectedIndex, 0, levels.Count - 1)].Key;
        int kind = _randomObjectsEnemyKind?.SelectedIndex ?? 0;
        var difficulty = (LevelDifficulty)Math.Clamp(_randomObjectsDifficulty?.SelectedIndex ?? 1, 0, 3);
        return new(type, RandomObjectsEnemyLevelKey(), kind > 0 && kind <= _randomObjectsEnemyKinds.Count ? _randomObjectsEnemyKinds[kind - 1].Class : 0,
            _randomObjectsEnemies?.IsChecked == false ? 0 : RandomObjectsEnemies(difficulty, (int)(_randomObjectsTreasure?.Value ?? 300)),
            (int)(_randomObjectsTreasure?.Value ?? 300), (int)(_randomObjectsEggs?.Value ?? 0),
            _randomObjectsChests?.IsChecked == true, _randomObjectsAnimals?.IsChecked == true, _randomObjectsThieves?.IsChecked == true,
            _randomObjectsDragons?.IsChecked == true, _randomObjectsExit?.IsChecked == true, Difficulty: difficulty,
            Scenery: _randomObjectsScenery?.IsChecked == true, TealGems: _randomObjectsTeal?.IsChecked == true, RainbowGems: _randomObjectsRainbow?.IsChecked == true,
            BothGames: _randomObjectsFrom?.SelectedIndex >= 1, Yotd: _randomObjectsFrom?.SelectedIndex == 2, Orbs: (int)(_randomObjectsOrbs?.Value ?? 0), YotdEggs: (int)(_randomObjectsYotdEggs?.Value ?? 0));
    }

    /// <summary>Takes away what Randomize placed (the objects go altogether; their save rows wait for the next
    /// Randomize). Returns how many went.</summary>
    private int RemoveRandomObjects(bool report)
    {
        if (_freshSceneDocument == null || _startBlankBusy || _createBinBusy) return 0;
        var placed = (_freshSceneDocument.RandomObjects ?? []).ToHashSet(StringComparer.Ordinal);
        var gone = _currentMobys.Where(m => placed.Contains(m.UniversalPlacementId)).ToList();
        // Their rows, where the level's ledger already knows them, can be taken again.
        var known = _freshSceneDocument.Ledger.Entries.Select(e => e.Id).ToHashSet(StringComparer.Ordinal);
        var rows = (_freshSceneDocument.RandomObjectRows ?? []).Concat(gone.Select(m => m.UniversalPlacementId)).Where(known.Contains).Distinct(StringComparer.Ordinal).ToArray();
        foreach (var m in gone) _currentMobys.Remove(m);
        _freshSceneDocument = _freshSceneDocument with { RandomObjects = null, RandomObjectRows = rows.Length > 0 ? rows : null };
        if (gone.Count > 0)
        {
            if (_selectedMoby != null && gone.Contains(_selectedMoby)) _selectedMoby = null;
            if (_currentLevel != null) MobyRelationshipRepair.RepairChestContentLinks(_currentLevel.Key, _currentMobys);
            InvalidateBuildSafetySummary();
            _viewport.Mobys = _currentMobys;
        }
        if (report)
        {
            RefreshPlacedObjectRoutes(); RefreshMobyList(null); RefreshCurrentLevelDetails();
            _statusText.Text = gone.Count == 0 ? "Randomize has placed nothing in this level." : $"Removed the {Count(gone.Count, "object", "objects")} Randomize placed.";
            if (_randomObjectsNote != null) _randomObjectsNote.IsVisible = false;
        }
        return gone.Count;
    }

    private async Task RandomizeObjectsAsync(RandomObjectsChoice choice)
    {
        if (_startBlankBusy || _createBinBusy || _regularEditorPersistenceBusy || _workspaceTransitionBusy || _loadingLevel) return;
        if (_freshSceneDocument == null || _currentLevel == null || _currentGeometry == null)
        { _statusText.Text = "Random objects works in a level you built: New Level, Random Level, Start Blank or a level from another game. Open one first."; return; }
        var level = _currentLevel; string root = _workspace.RootPath;
        _statusText.Text = "Reading the original disc's objects…";
        UniversalSourceLibrary lib; IReadOnlyList<UniversalMobyCatalogEntry> entries;
        try { (_, lib, entries) = await EnsureUniversalCatalogAsync(); }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
        { _statusText.Text = "Random objects needs the original Spyro the Dragon disc: " + e.Message; return; }
        if (_currentLevel != level || _workspace.RootPath != root || _freshSceneDocument == null) return;
        var japanese = ResolveUniversalJapaneseSource();
        var pools = choice.Sources;
        var extras = pools?.Extras ?? BonusAssets.None;
        var specials = UniversalSpecialCatalog.Entries(japanese != null, extras.HasFlag(BonusAssets.Crash) && ResolveUniversalCrashDisc() != null);
        if (pools != null)
            choice = choice with { BothGames = pools.Uses(SceneryGame.Spyro2), Yotd = pools.Uses(SceneryGame.YearOfTheDragon),
                GemSource = pools.GemChoice(), Eggs = pools.HuntSize };
        long seed = choice.Seed ?? _randomObjectsSeeds.NextInt64(1, long.MaxValue);
        var rnd = new LevelRandom(seed);
        // Both games: Spyro 2's kinds that come into Spyro the Dragon, each on the nearest Spyro the Dragon object's behaviour.
        // (A random of their own decides which of them stand where, so the rest is placed as with this game alone.)
        var mix = new LevelRandom(seed ^ 0x5350_4932);
        List<(Spyro.Editor.Core.Spyro2ToSpyro1.Spyro2IntoSpyro1Kind Kind, UniversalMobyCatalogEntry Entry)> spyro2 = [];
        List<string> crossNotes = [];
        bool spyro2Gems = pools?.Gems.HasFlag(SourceGames.Spyro2) ?? choice.GemSource is RandomGemSource.Spyro2 or RandomGemSource.Mixed;
        bool yotdGems = pools?.Gems.HasFlag(SourceGames.Spyro3) ?? choice.GemSource is RandomGemSource.YearOfTheDragon or RandomGemSource.Mixed;
        if (choice.BothGames || choice.Orbs > 0 || choice.Yotd || spyro2Gems || yotdGems)
        {
            await Task.Run(() => AttachOtherGameDiscs(lib));
            if (_currentLevel != level || _workspace.RootPath != root || _freshSceneDocument == null) return;
        }
        if (choice.BothGames || spyro2Gems)
        {
            if (Spyro.Editor.Core.Spyro2ToSpyro1.Spyro2IntoSpyro1.DiscOf(lib) == null)
                crossNotes.Add("Spyro 2's objects need your Spyro 2 disc (the Spyro 2 tab's Choose disc…): only Spyro the Dragon's were placed.");
            else
                spyro2 = [.. Spyro.Editor.Core.Spyro2ToSpyro1.Spyro2IntoSpyro1Catalog.Entries(true, lib).Where(e => e.RestrictionReason == null)
                    .Select(e => (Kind: Spyro.Editor.Core.Spyro2ToSpyro1.Spyro2IntoSpyro1.Find(e.Id)!, Entry: e))
                    .Where(p => p.Kind != null && (choice.BothGames || p.Kind.Category == Spyro.Editor.Core.Spyro2ToSpyro1.Spyro2IntoSpyro1Category.Gem))];
        }
        // All three games: Year of the Dragon's kinds join Spyro 2's (the same kind of record: a model on a Spyro the Dragon
        // object's behaviour), after them, so a level of both games is placed as before.
        if (choice.Yotd || yotdGems)
        {
            if (Spyro.Editor.Core.Spyro2ToSpyro1.YotdIntoSpyro1.DiscOf(lib) == null)
                crossNotes.Add("Year of the Dragon's objects need your Year of the Dragon disc (Create ▾ › New Level from Spyro: Year of the Dragon… › Choose Year of the Dragon disc…): the other games' were placed.");
            else
                spyro2.AddRange(Spyro.Editor.Core.Spyro2ToSpyro1.YotdIntoSpyro1.Entries(true, lib).Where(e => e.RestrictionReason == null)
                    .Select(e => (Kind: Spyro.Editor.Core.Spyro2ToSpyro1.YotdIntoSpyro1.Find(e.Id)!, Entry: e))
                    .Where(p => p.Kind != null && (choice.Yotd || p.Kind.Category == Spyro.Editor.Core.Spyro2ToSpyro1.Spyro2IntoSpyro1Category.Gem)));
        }

        RemoveRandomObjects(false);
        string? key = _freshSceneDocument.TargetBinding?.LevelKey;
        if (key != null && _freshSceneDocument.Ledger.Extension == null &&
            UniversalSaveIdentities.ForReplacement(lib, key) is { } extension)
            _freshSceneDocument = _freshSceneDocument with { Ledger = _freshSceneDocument.Ledger with { Extension = extension } };
        var slot = key == null ? null : _retailCatalog.FindByKey(key);
        var own = slot is { SourceWadEntry: > 0 } ? LevelCompletionCheck.OriginalRows(lib.Get(key!).Data) : LevelOwnRows.None;
        var live = _currentMobys.Where(m => m.IsAdded && !m.IsRemoved).ToList();
        bool Has(int row) => live.Any(m => string.Equals(m.CrossLevelSourceLevelKey, key, StringComparison.OrdinalIgnoreCase) && m.CrossLevelSourceTrueIndex == row);
        // (A level of your new world has no place in the game: it takes one level's dragons as guests, MainWindow.WorldDragons.cs.)
        string? dragonKey = WorldDragonLevel(choice.LevelKey, lib) ?? key;
        var dragonRows = !choice.Dragons ? [] : dragonKey != key ? WorldDragonRows(lib, dragonKey!) : own.Dragons.Where(r => !Has(r)).ToList();
        if (choice.DragonCount is { } count && count < dragonRows.Count) dragonRows = [.. dragonRows.Take(count)];
        var thiefRows = choice.Thieves ? own.Thieves.Where(r => !Has(r)).ToList() : [];
        // (A level in a place that never had a Return Home vortex, one of a new world's levels or the project's new
        // level, wants one too: LevelCompletionCheck.PlaceWantsExit.)
        var gap = LevelCompletionCheck.Check(own, key ?? "", true, [], live.Select(m => (m.CrossLevelSourceLevelKey, m.CrossLevelSourceTrueIndex)), LevelCompletionCheck.SourceClass(lib),
            LevelCompletionCheck.PlaceWantsExit(_freshSceneDocument));
        // A homeworld's way out is its balloonist, who comes with his balloon.
        (UniversalMobyCatalogEntry Entry, UniversalMobyVariant Variant)? balloonist = null;
        if (slot is { LevelId: var home } && home % 10 == 0 && home is >= 10 and <= 60 && _freshSceneDocument.WorldLevelId == null &&
            entries.FirstOrDefault(e => e.ClassId == UniversalBalloonistRows.BalloonistClass + home / 10 - 1 && e.Placeable) is { } guide &&
            guide.Variants.FirstOrDefault(v => v.RestrictionReason == null && string.Equals(v.SourceLevelKey, key, StringComparison.OrdinalIgnoreCase)) is { } his && !Has(his.SourceRow))
            balloonist = (guide, his);
        // Your world's homeworld: Artisans' balloonist (it is built on Artisans' place), unless the world is off the route.
        else if (_freshSceneDocument.WorldLevelId == NewWorldDocument.Homeworld && (NewWorldDocument.Read(root)?.Balloon?.OnRoute ?? true) &&
            entries.FirstOrDefault(e => e.ClassId == UniversalBalloonistRows.BalloonistClass && e.Placeable) is { } pilot &&
            pilot.Variants.FirstOrDefault(v => v.RestrictionReason == null && v.SourceLevelKey == NativeNewWorldExport.TemplateKey) is { } marco &&
            !live.Any(m => m.SourceByte37 == 0 && m.SourceByte36 is >= UniversalBalloonistRows.BalloonistClass and <= UniversalBalloonistRows.BalloonistClass + 5))
            balloonist = (pilot, marco);
        bool exit = choice.Exit && (gap.ExitNeeded && !gap.ExitPresent || balloonist != null);
        List<(string Source, int Row, UniversalRowTemplate Template, int Nodes)> thieves = [];
        foreach (int row in thiefRows)
        {
            var template = lib.Get(key!).Data.CaptureRow(key!, row);
            thieves.Add((key!, row, template, UniversalPropertyCoordinates.DefaultPath(template, 0, 0, 0)?.Count ?? 0));
        }

        // A kind of object: the level's own copy first (nothing new to bring in), then the level type's, then any level's.
        (UniversalMobyCatalogEntry Entry, UniversalMobyVariant Variant)? Of(int classId, params string?[] prefer)
        {
            if (entries.FirstOrDefault(e => e.ClassId == classId && e.Placeable) is not { } entry) return null;
            var usable = entry.Variants.Where(v => v.RestrictionReason == null).ToList();
            foreach (string? level in prefer)
                if (level != null && usable.FirstOrDefault(v => string.Equals(v.SourceLevelKey, level, StringComparison.OrdinalIgnoreCase)) is { } hit) return (entry, hit);
            return usable.Count > 0 ? (entry, usable[0]) : null;
        }
        // A level whose place has no egg thief of its own gets one all the same: the level type's, else any level's
        // (one a level; the game's egg totals follow the thieves a game holds, NativeEggTotals). None when the level
        // already has a thief.
        (UniversalMobyCatalogEntry Entry, UniversalMobyVariant Variant)? guestThief = null;
        if (choice.Thieves && own.Thieves.Count == 0 && !live.Any(m => m.ClassId == LevelCompletionCheck.EggThiefClass))
            guestThief = Of(LevelCompletionCheck.EggThiefClass, choice.LevelKey);
        // (Haunted Towers' 0x086 and Gnorc Cove's 0x0C7 are creatures, not chests: their models, 2026-12-22.)
        var chestClasses = new (LevelScatter.Kind Kind, int[] Classes)[]
        {
            (LevelScatter.Kind.Basket, [0x0C2]), (LevelScatter.Kind.StrongChest, [0x0C3]), (LevelScatter.Kind.FlameChest, [0x186]), (LevelScatter.Kind.Firework, [0x138]),
            (LevelScatter.Kind.SpringChest, [0x149]), (LevelScatter.Kind.LifeChest, [0x1A5]), (LevelScatter.Kind.LockedChest, [0x0AE]),
            // (Only at the foot of a generated level's supercharge track: only a supercharged Spyro breaks it.)
            (LevelScatter.Kind.MetalChest, [SuperchargeRules.Spyro1MetalChestClass]),
        };
        var chest = new Dictionary<LevelScatter.Kind, (UniversalMobyCatalogEntry Entry, UniversalMobyVariant Variant)>();
        if (choice.Chests)
            foreach (var (kind, classes) in chestClasses)
                if (classes.Select(c => Of(c, key, choice.LevelKey)).FirstOrDefault(v => v != null) is { } found) chest[kind] = found;
        var keyKind = Of(0x0AD, chest.TryGetValue(LevelScatter.Kind.LockedChest, out var lockedKind) ? lockedKind.Variant.SourceLevelKey : null, key, choice.LevelKey);
        if (keyKind == null || choice.LockedChest == false) chest.Remove(LevelScatter.Kind.LockedChest);
        if (choice.Difficulty == LevelDifficulty.Kaizo) chest.Remove(LevelScatter.Kind.LifeChest);
        // Spyro 2's kinds, sorted into the jobs Random objects places: gems by value, pots, vases and jars among the
        // baskets, chests and boulders among the strong chests, its animals with the level type's, its bone warrior with the
        // enemies, its torches and lamp posts with the torches.
        var chestS2 = new Dictionary<LevelScatter.Kind, (UniversalMobyCatalogEntry Entry, UniversalMobyVariant Variant)>();
        var gemS2 = new Dictionary<int, (UniversalMobyCatalogEntry Entry, UniversalMobyVariant Variant)>();
        var selectedGems = new Dictionary<(RandomGemSource Source, int Value), (UniversalMobyCatalogEntry Entry, UniversalMobyVariant Variant)>();
        List<(UniversalMobyCatalogEntry Entry, UniversalMobyVariant Variant)> foeS2 = [], animalS2 = [];
        List<(LevelScatter.Kind Kind, UniversalMobyCatalogEntry Entry, UniversalMobyVariant Variant)> sceneryS2 = [];
        foreach (var (kind, entry) in spyro2)
        {
            var v = entry.Default;
            if (pools != null)
            {
                var allowed = kind.Category switch
                {
                    Spyro.Editor.Core.Spyro2ToSpyro1.Spyro2IntoSpyro1Category.Gem => pools.Gems,
                    Spyro.Editor.Core.Spyro2ToSpyro1.Spyro2IntoSpyro1Category.Enemy => pools.Enemies,
                    _ => pools.Objects,
                };
                if (!allowed.HasFlag(kind.FromYotd ? SourceGames.Spyro3 : SourceGames.Spyro2)) continue;
            }
            switch (kind.Category)
            {
                case Spyro.Editor.Core.Spyro2ToSpyro1.Spyro2IntoSpyro1Category.Gem when int.TryParse(kind.Id.AsSpan(4), out int value):
                    // (One cut per value: Spyro 2's or, with all three games, Year of the Dragon's about half the time.)
                    if (choice.GemSource == RandomGemSource.MatchObjects)
                    {
                        if (!gemS2.ContainsKey(value) || mix.Chance(0.5)) gemS2[value] = (entry, v);
                    }
                    else
                    {
                        var source = IsYotdKindVariant(v) ? RandomGemSource.YearOfTheDragon : RandomGemSource.Spyro2;
                        if (source == choice.GemSource || choice.GemSource == RandomGemSource.Mixed)
                            selectedGems[(source, value)] = (entry, v);
                    }
                    break;
                case Spyro.Editor.Core.Spyro2ToSpyro1.Spyro2IntoSpyro1Category.Container when choice.Chests:
                {
                    var job = kind.DonorClass == 0xC3 ? LevelScatter.Kind.StrongChest : LevelScatter.Kind.Basket;
                    if (!chestS2.ContainsKey(job) || mix.Chance(0.5)) chestS2[job] = (entry, v);
                    break;
                }
                case Spyro.Editor.Core.Spyro2ToSpyro1.Spyro2IntoSpyro1Category.Fodder when choice.Animals: animalS2.Add((entry, v)); break;
                case Spyro.Editor.Core.Spyro2ToSpyro1.Spyro2IntoSpyro1Category.Enemy when choice.Enemies > 0: foeS2.Add((entry, v)); break;
                case Spyro.Editor.Core.Spyro2ToSpyro1.Spyro2IntoSpyro1Category.Prop when choice.Scenery && kind.Id is "torch" or "lamp": sceneryS2.Add((LevelScatter.Kind.Light, entry, v)); break;
            }
        }
        mix.Shuffle(animalS2);
        animalS2 = [.. animalS2.Take(2)];
        // Enemies: the chosen kind, or up to four of the chosen level's kinds (each kind is brought into the level whole).
        string enemyLevel = choice.EnemyLevelKey is { Length: > 0 } other ? other : choice.LevelKey;
        var foeKinds = RandomObjectsEnemies(entries, enemyLevel).Where(k => choice.EnemyClass == 0 || k.Entry.ClassId == choice.EnemyClass).OrderBy(k => k.Entry.ClassId).ToList();
        rnd.Shuffle(foeKinds);
        var animalKinds = choice.Animals
            ? entries.Where(e => e.Placeable && e.Category == "NPCs" && e.SubCategory == "Fodder & Animals" && !e.Name.Contains("cage", StringComparison.OrdinalIgnoreCase))
                .Select(e => (e, e.Variants.Where(v => string.Equals(v.SourceLevelKey, choice.LevelKey, StringComparison.OrdinalIgnoreCase) && v.RestrictionReason == null).OrderBy(StandsAlone).FirstOrDefault()))
                .Where(p => p.Item2 != null).Select(p => (Entry: p.e, Variant: p.Item2!)).OrderBy(p => p.Entry.ClassId).ToList()
            : [];
        if (pools != null)
        {
            // The number of encounters drives cast size. Reserve one representative per
            // selected game before picking a second creature from the same game.
            int limit = Math.Clamp(choice.Enemies / 4, 2, pools.Chaos ? 4 : 3);
            int hostKinds = pools.Enemies.HasFlag(SourceGames.Spyro1) && foeKinds.Count > 0 ? 1 : 0;
            mix.Aside("enemy cast").Shuffle(foeS2);
            var groups = foeS2.GroupBy(k => IsYotdKindVariant(k.Variant)).Select(g => new Queue<(UniversalMobyCatalogEntry Entry, UniversalMobyVariant Variant)>(g)).ToList();
            foeS2.Clear();
            while (foeS2.Count < limit - hostKinds && groups.Any(q => q.Count > 0))
                foreach (var q in groups)
                    if (foeS2.Count < limit - hostKinds && q.TryDequeue(out var pick)) foeS2.Add(pick);
            foeKinds = [.. foeKinds.Take(limit - foeS2.Count)];
        }
        // Scenery: the level type's own, a kind or two of each sort (every kind is brought into the level whole).
        List<(LevelScatter.Kind Kind, UniversalMobyCatalogEntry Entry, UniversalMobyVariant Variant)> sceneryKinds = [];
        if (choice.Scenery)
        {
            var all = entries.Where(e => e.Placeable && e.Category == "Props" && RandomObjectsSceneryKind(e.ClassId) != null)
                .Select(e => (Kind: RandomObjectsSceneryKind(e.ClassId)!.Value, Entry: e, Variant: e.Variants.FirstOrDefault(v => string.Equals(v.SourceLevelKey, choice.LevelKey, StringComparison.OrdinalIgnoreCase) && v.RestrictionReason == null)))
                .Where(p => p.Variant != null).OrderBy(p => p.Entry.ClassId).ToList();
            rnd.Shuffle(all);
            foreach (var group in all.GroupBy(p => p.Kind))
                sceneryKinds.AddRange(group.Take(group.Key is LevelScatter.Kind.Tree or LevelScatter.Kind.Plant ? 2 : 1).Select(p => (p.Kind, p.Entry, p.Variant!)));
        }
        if (pools is { } selected)
        {
            if (!selected.Enemies.HasFlag(SourceGames.Spyro1)) foeKinds.Clear();
            if (!selected.Objects.HasFlag(SourceGames.Spyro1))
            {
                animalKinds.Clear();
                sceneryKinds.Clear();
                // Locked pairs and supercharge rewards are tied to the host's route.
                foreach (var job in chest.Keys.Where(k => k is not (LevelScatter.Kind.LockedChest or LevelScatter.Kind.MetalChest)).ToList())
                    chest.Remove(job);
            }
        }
        // Only kinds Create BIN takes in this level. Some creatures need things of their own level that this one lacks
        // (a Haunted Towers wizard his resurrection effect), so each kind is tried on first: the level as it is, with
        // one of the kind. Kinds that are refused are left out and named.
        _statusText.Text = "Checking which objects this level can hold…";
        INativeAuthoredCompilation? compilation = null;
        try { compilation = await CaptureFreshNativeAsync(); }
        catch (Exception e) when (e is IOException or InvalidDataException or InvalidOperationException or UnauthorizedAccessException) { compilation = null; }
        if (_currentLevel != level || _workspace.RootPath != root || _freshSceneDocument == null) return;
        var special = UniversalSpecials(japanese, lib);
        var standing = CurrentUniversalPlacements();
        var retiredSlots = standing.Where(p => p.Retired && p.EditorId != null && p.PersistentSlot != null)
            .ToDictionary(p => p.EditorId!, p => p.PersistentSlot!.Value, StringComparer.Ordinal);
        var spareIds = (_freshSceneDocument.RandomObjectRows ?? []).Where(retiredSlots.ContainsKey).Distinct(StringComparer.Ordinal).ToArray();
        List<string> refusedKinds = [];
        // Kinds whose route Create BIN takes only as it came (a Misty Bog boar's): they are placed only where that
        // route, moved with them, lies on the floor.
        HashSet<(string, int)> fixedRoutes = [];
        // A palette trial must spend the same empty rows as Randomize. Other retired rows keep their owners.
        string? TryPalette(IEnumerable<UniversalMobyPlacement> roots)
        {
            if (compilation == null) return null;
            List<UniversalMobyPlacement> trial = [.. standing];
            var reuse = new Queue<string>(spareIds);
            foreach (var rootPlacement in roots)
            {
                IReadOnlyList<UniversalMobyPlacement> group;
                try { group = UniversalPlacementGroups.Expand(lib.Get, rootPlacement); }
                catch (InvalidDataException) { group = [rootPlacement]; }
                foreach (var member in group)
                {
                    if (reuse.TryDequeue(out string? id))
                    {
                        int saveSlot = retiredSlots[id];
                        trial[saveSlot] = member with { EditorId = id, PersistentSlot = saveSlot };
                    }
                    else trial.Add(member with { PersistentSlot = trial.Count });
                }
            }
            var (preview, failure) = DryRunFresh(compilation, lib, trial, special);
            // A campaign export adds its own registrations. Leave those slots
            // free while choosing optional variants, before scattering a level.
            if (failure == null && preview != null && (choice.ModelBudget ?? (choice.SparedModels > 0 ? 63 - choice.SparedModels : null)) is int budget &&
                new Spyro.Editor.Core.Universal.UniversalLevelData(preview.LevelData).Registrations().Count > budget)
                return choice.ModelBudget != null ? "The campaign needs the remaining model slots for export." : "The level's dragons and way out need the remaining model slots.";
            return failure;
        }
        UniversalMobyPlacement TrialPlacement(UniversalMobyVariant v)
        {
            byte[] row = lib.Get(v.SourceLevelKey).Data.Row(v.SourceRow);
            return new(v.SourceLevelKey, v.SourceRow, BitConverter.ToInt32(row, 0x0C), BitConverter.ToInt32(row, 0x10),
                BitConverter.ToInt32(row, 0x14), EditorId: Guid.NewGuid().ToString("N"));
        }
        string? Refusal(UniversalMobyVariant v, bool movedRoute = false)
        {
            if (compilation == null || UniversalSpecialCatalog.IsSpecial(v)) return null;
            var one = TrialPlacement(v);
            if (movedRoute)
            {
                // The same placement with its route's points a step aside, as a fitted route would have them.
                List<int[]>? path;
                try { path = UniversalPropertyCoordinates.DefaultPath(lib.Get(v.SourceLevelKey).Data.CaptureRow(v.SourceLevelKey, v.SourceRow), one.X, one.Y, one.Z); }
                catch (Exception e) when (e is InvalidDataException or ArgumentException or IndexOutOfRangeException) { path = null; }
                if (path == null) return null;
                one = one with { PathNodes = [.. path.Select(n => { var p = (int[])n.Clone(); p[0] += 16; return p; })] };
            }
            return TryPalette([one]);
        }
        // Together, too: some kinds cannot share a level (their code looks at the kind of other objects), and every kind
        // takes memory. The wanted kinds are tried all at once; when the level refuses them together they are taken on
        // one at a time (gems, route requirements, enemies, animals, then optional props) and whatever will not go with the rest is left out.
        var gemKinds = GemValue.Known.Where(g => g.Value is 1 or 2 or 5 or 10 or 25).Select(g => Of(g.IdByte, key, choice.LevelKey)).Where(g => g != null).Select(g => g!.Value).ToList();
        var chestKinds = chest.ToList();
        // Spyro 2's kinds are tried with the rest; those the level cannot take are left out and named.
        var spyro2Kinds = gemS2.Values.Concat(selectedGems.Values).Concat(chestS2.Values).Concat(foeS2).Concat(animalS2).Concat(sceneryS2.Select(p => (p.Entry, p.Variant))).ToList();
        var keptS2 = new HashSet<UniversalMobyVariant>();
        (foeKinds, animalKinds, var keptChests, bool keyFits, sceneryKinds, bool guestFits) = await Task.Run(() =>
        {
            string? Together(IEnumerable<UniversalMobyVariant> kinds) =>
                TryPalette(kinds.Where(v => !UniversalSpecialCatalog.IsSpecial(v)).DistinctBy(v => (v.SourceLevelKey, v.SourceRow)).Select(TrialPlacement));
            var wantFoes = foeKinds.Take(4).ToList(); var wantAnimals = animalKinds.Take(2).ToList();
            var all = gemKinds.Select(g => g.Variant).Concat(chestKinds.Select(c => c.Value.Variant)).Concat(keyKind is { } k0 ? [k0.Variant] : []).Concat(guestThief is { } g0 ? [g0.Variant] : [])
                .Concat(wantFoes.Select(f => f.Variant)).Concat(wantAnimals.Select(a => a.Variant)).Concat(sceneryKinds.Select(p => p.Variant)).Concat(spyro2Kinds.Select(p => p.Variant)).ToList();
            List<(UniversalMobyCatalogEntry Entry, UniversalMobyVariant Variant)> foes = [], animals = [];
            List<(LevelScatter.Kind Kind, UniversalMobyCatalogEntry Entry, UniversalMobyVariant Variant)> scenery = [];
            var chests = new Dictionary<LevelScatter.Kind, (UniversalMobyCatalogEntry Entry, UniversalMobyVariant Variant)>();
            bool keyOk = keyKind != null, guestOk = guestThief != null;
            if (Together(all) == null) { foes = wantFoes; animals = wantAnimals; scenery = sceneryKinds; foreach (var c in chestKinds) chests[c.Key] = c.Value; lock (keptS2) keptS2.UnionWith(spyro2Kinds.Select(p => p.Variant)); }
            else
            {
                List<UniversalMobyVariant> taken = [];
                bool Take(UniversalMobyVariant v, string name)
                {
                    if (Together(taken.Append(v)) is not { } refusal) { taken.Add(v); return true; }
                    EditorDiagnostics.RecordAction("Random Objects skipped a variant", $"{level.Key}: {name} ({v.SourceLevelKey}/{v.SourceRow}): {refusal}");
                    lock (refusedKinds) refusedKinds.Add(name);
                    return false;
                }
                foreach (var g in gemKinds) Take(g.Variant, g.Entry.Name);
                // Keep the route's lock and track, then try the fighting cast
                // before spending the remaining model slots on extra chest
                // variants. A fixed patrol may fail every site on new terrain.
                bool Required(LevelScatter.Kind kind) => kind is LevelScatter.Kind.LockedChest or LevelScatter.Kind.MetalChest;
                foreach (var c in chestKinds.Where(c => Required(c.Key)))
                    if (Take(c.Value.Variant, c.Value.Entry.Name)) chests[c.Key] = c.Value;
                if (keyKind is { } k1) keyOk = Take(k1.Variant, k1.Entry.Name);
                if (guestThief is { } g1) guestOk = Take(g1.Variant, "egg thief");
                foreach (var f in foeKinds) { if (foes.Count >= 4) break; if (Take(f.Variant, f.Entry.Name)) foes.Add(f); }
                foreach (var f in foeS2)
                    if (Take(f.Variant, f.Entry.Name)) lock (keptS2) keptS2.Add(f.Variant);
                foreach (var a in animalKinds) { if (animals.Count >= 2) break; if (Take(a.Variant, a.Entry.Name)) animals.Add(a); }
                foreach (var c in chestKinds.Where(c => !Required(c.Key)))
                    if (Take(c.Value.Variant, c.Value.Entry.Name)) chests[c.Key] = c.Value;
                // Spyro 2's (both games): what will go with the rest, before the scenery.
                foreach (var p in spyro2Kinds.Where(p => !foeS2.Contains(p) && !sceneryS2.Any(q => q.Variant == p.Variant)))
                    if (Take(p.Variant, p.Entry.Name)) lock (keptS2) keptS2.Add(p.Variant);
                // Scenery last: what the level has room for after everything that is played with.
                foreach (var p in sceneryKinds) if (Take(p.Variant, p.Entry.Name)) scenery.Add(p);
                foreach (var p in sceneryS2) if (Take(p.Variant, p.Entry.Name)) lock (keptS2) keptS2.Add(p.Variant);
            }
            // Whose route may not be changed.
            foreach (var kind in foes.Concat(animals).Concat(foeS2.Concat(animalS2).Where(k => keptS2.Contains(k.Variant))))
                if (Refusal(kind.Variant) == null && Refusal(kind.Variant, movedRoute: true) != null) lock (fixedRoutes) fixedRoutes.Add((kind.Variant.SourceLevelKey, kind.Variant.SourceRow));
            return (foes, animals, chests, keyOk, scenery, guestOk);
        });
        if (_currentLevel != level || _workspace.RootPath != root || _freshSceneDocument == null) return;
        chest.Clear();
        foreach (var c in keptChests) chest[c.Key] = c.Value;
        if (!keyFits) chest.Remove(LevelScatter.Kind.LockedChest);
        // Spyro 2's kinds the level takes, among the level's own.
        foreach (var k in chestS2.Where(c => !keptS2.Contains(c.Value.Variant)).Select(c => c.Key).ToList()) chestS2.Remove(k);
        foreach (var k in gemS2.Where(c => !keptS2.Contains(c.Value.Variant)).Select(c => c.Key).ToList()) gemS2.Remove(k);
        foreach (var k in selectedGems.Where(c => !keptS2.Contains(c.Value.Variant)).Select(c => c.Key).ToList()) selectedGems.Remove(k);
        RandomGemSource[] gemGames = [RandomGemSource.SpyroTheDragon, .. selectedGems.Keys.Select(k => k.Source).Distinct().Order()];
        if (pools != null)
        {
            gemGames = [.. RandomSources.Pool(pools.Gems).Select(game => (RandomGemSource)((int)game + 1))];
            mix.Aside("gem groups").Shuffle(gemGames);
        }
        var gemGroups = new Dictionary<int, RandomGemSource>();
        // Fill the first groups from every available game before using the same source again.
        new LevelRandom(seed ^ 0x47454D47).Shuffle(gemGames);
        int gemFallbacks = 0;
        // (Spyro 2's enemy second in line, so a level with a few enemies has it among them.)
        foeKinds.InsertRange(Math.Min(1, foeKinds.Count), foeS2.Where(k => keptS2.Contains(k.Variant)));
        animalKinds.AddRange(animalS2.Where(k => keptS2.Contains(k.Variant)));
        sceneryKinds.AddRange(sceneryS2.Where(k => keptS2.Contains(k.Variant)));
        bool IsSpyro2(UniversalMobyVariant v) => IsSpyro2Variant(v) || IsYotdKindVariant(v);
        string Spyro2Name(UniversalMobyVariant v) => IsYotdKindVariant(v) ? YotdKindName(v) : Spyro2KindName(v);
        if (guestFits && guestThief is { } guest)
        {
            try
            {
                var template = lib.Get(guest.Variant.SourceLevelKey).Data.CaptureRow(guest.Variant.SourceLevelKey, guest.Variant.SourceRow);
                thieves.Add((guest.Variant.SourceLevelKey, guest.Variant.SourceRow, template, UniversalPropertyCoordinates.DefaultPath(template, 0, 0, 0)?.Count ?? 0));
            }
            catch (Exception e) when (e is InvalidDataException or ArgumentException or IndexOutOfRangeException) { }
        }
        var eggEntry = specials.FirstOrDefault(e => e.SubCategory == "Dragonfly Eggs");
        var tealEntry = specials.FirstOrDefault(e => e.ClassId == UniversalHighValueGems.TealClass && e.Placeable);
        var rainbowEntry = specials.FirstOrDefault(e => e.ClassId == UniversalHighValueGems.RainbowClass && e.Placeable);
        int eggs = eggEntry is { Placeable: true } ? choice.Eggs : 0;
        // Spyro 2's orbs and Year of the Dragon's eggs: collectibles counted toward 100% (Add Object › Collectibles › Objectives).
        var objectives = choice.Orbs > 0 || choice.YotdEggs > 0 ? ObjectiveEntries(lib) : [];
        var orbEntry = objectives.FirstOrDefault(e => e.ClassId == Spyro.Editor.Core.Objectives.ObjectiveCollectibles.OrbClass);
        var yotdEggEntry = objectives.FirstOrDefault(e => e.ClassId == Spyro.Editor.Core.Objectives.ObjectiveCollectibles.EggClass);
        int orbs = orbEntry is { RestrictionReason: null } ? choice.Orbs : 0, yotdEggs = yotdEggEntry is { RestrictionReason: null } ? choice.YotdEggs : 0;
        if (choice.Orbs > 0 && orbs == 0) crossNotes.Add(orbEntry?.RestrictionReason ?? Spyro.Editor.Core.Objectives.ObjectiveCollectibles.NoSpyro2);
        if (choice.YotdEggs > 0 && yotdEggs == 0) crossNotes.Add(yotdEggEntry?.RestrictionReason ?? Spyro.Editor.Core.Objectives.ObjectiveCollectibles.NoYotd);
        if (orbs + yotdEggs > 0 && eggs > 0)
            crossNotes.Add("Dragonfly eggs are saved bonus pickups. Orbs and Year of the Dragon eggs use the inventory column.");

        var scene = CaptureFreshScene();
        var spare = new Queue<string>(spareIds);
        // A new world's homeworld is built on Artisans' place at Create BIN and has only the rows Artisans leaves.
        int taken = scene.TargetBinding?.NativePrefixRows ?? (scene.WorldLevelId == NewWorldDocument.Homeworld ? 256 - NativeNewWorldExport.HomeworldSaveRoom(lib, _retailCatalog) : 0);
        int free = Math.Max(0, scene.Ledger.SaveCapacity(taken) - scene.Ledger.Entries.Count + spare.Count);
        var occupied = _currentMobys.Where(m => !m.IsRemoved).Select(m => m.Position).ToList();
        int before = _currentMobys.Where(m => !m.IsRemoved).Sum(m => m.TreasureValue);
        // Count an enemy and its helpers together, so only enemies that make the plan use those rows.
        int enemyRows = 1;
        foreach (var kind in foeKinds)
        {
            try { enemyRows = Math.Max(enemyRows, lib.Get(kind.Variant.SourceLevelKey).Data.CaptureRow(kind.Variant.SourceLevelKey, kind.Variant.SourceRow).SourceRowIndices.Count); }
            catch (Exception e) when (e is InvalidDataException or ArgumentException or IndexOutOfRangeException) { }
        }
        int wantedTreasure = Math.Max(0, choice.Treasure - before);
        // Leave room for manual additions when the treasure can use an ordinary mix of gem colours. In a crowded
        // slot those rows go to the requested objectives and treasure instead of making almost every gem pink.
        int objectiveRows = 3 * dragonRows.Count + thieves.Count + eggs + orbs + yotdEggs + (exit ? balloonist != null ? 2 : 1 : 0);
        int budget = Math.Max(free - LevelFillSpareRows, Math.Min(free, objectiveRows + (wantedTreasure + 9) / 10));
        // Use the same checked path-edge slots as torches. Only one of each, even on a
        // large map. The butterfly crate has no treasure to subtract from the gem budget.
        Queue<(UniversalMobyCatalogEntry Entry, UniversalMobyVariant Variant)> landmarks = new();
        void Landmark(int cls)
        {
            if (specials.FirstOrDefault(e => e.Placeable && e.Variants.Any(v => v.ClassId == cls)) is { } entry)
                landmarks.Enqueue((entry, entry.Variants.First(v => v.ClassId == cls)));
        }
        if (extras.HasFlag(BonusAssets.Signs)) Landmark(UniversalDragonflyEggs.SignClass);
        if (extras.HasFlag(BonusAssets.Crash)) Landmark(0x112);
        var frog = extras.HasFlag(BonusAssets.Crash) ? specials.FirstOrDefault(e => e.Placeable && e.ClassId == UniversalCrashEnemies.Frog.Class) : null;
        var trail = _freshSceneDocument.Design is { Count: > 0 } && key != null && RandomGameSlots.Find(key) is { } host
            ? LevelScatter.GemTrail.From(lib.Get(key).Data, host) : null;
        var request = new LevelScatter.Request(seed, foeKinds.Count > 0 ? choice.Enemies : frog != null ? Math.Min(1, choice.Enemies) : 0, animalKinds.Count > 0 ? LevelScatter.AnimalsFor(choice.Difficulty) : 0,
            wantedTreasure, budget)
        {
            GuidePosts = landmarks.Any(l => l.Variant.ClassId == UniversalDragonflyEggs.SignClass) ? 1 : 0,
            RescueStages = [.. dragonRows.Select(r => NativeDragonRescueCamera.Stage.From(lib.Get(dragonKey!).Data.CaptureRow(dragonKey!, r)))],
            OriginalTrail = trail, EnemySaveRows = enemyRows, Dragons = dragonRows.Count, ThiefRoutes = [.. thieves.Select(t => t.Nodes)],
            ThiefCourses = [.. thieves.Select(t => ThiefCourse.Read(t.Template))], Exit = exit,
            ChestKinds = chest.Keys.Concat(chestS2.Keys).ToHashSet(), Eggs = eggs + orbs + yotdEggs, Difficulty = choice.Difficulty,
            // About as many of each sort as a level of the game has; fewer where the level has no room or no rows left.
            Scenery = sceneryKinds.Select(p => p.Kind).Concat(Enumerable.Repeat(LevelScatter.Kind.Light, landmarks.Count)).Distinct().ToDictionary(k => k, k => k switch
            {
                LevelScatter.Kind.Tree => 12, LevelScatter.Kind.Light => sceneryKinds.Any(p => p.Kind == k) ? 10 : landmarks.Count, LevelScatter.Kind.WallLight => 6, _ => 16,
            }),
            TealGems = choice.TealGems && tealEntry != null, RainbowGems = choice.RainbowGems && rainbowEntry != null,
        };
        var plan = await Task.Run(() => LevelScatter.Make(scene, request, scene.GemSpots, occupied));
        if (_currentLevel != level || _workspace.RootPath != root || _freshSceneDocument == null) return;

        _startBlankBusy = true;
        List<string> ids = [], missing = [];
        Dictionary<string, int> placed = [];
        // Of what was placed, Spyro 2's (by its own name: "Spyro 2 pot").
        Dictionary<string, int> fromSpyro2 = [];
        var groupFromSpyro2 = new Dictionary<int, bool>();
        Dictionary<string, int> fromYotd = [];
        void Spyro2Placed(UniversalMobyVariant v)
        {
            if (!IsSpyro2(v)) return;
            var into = IsYotdKindVariant(v) ? fromYotd : fromSpyro2;
            string n = Spyro2Name(v); into[n] = into.GetValueOrDefault(n) + 1;
        }
        int eggTurn = 0;
        // Do not spend a scarce objective site on a bonus at the expense of a story reward.
        int safeEggs = Math.Max(0, plan.Items.Count(i => i.Kind == LevelScatter.Kind.Egg) - orbs - yotdEggs);
        if (eggs > safeEggs) crossNotes.Add($"Room for {safeEggs} of {eggs} dragonfly eggs after story rewards.");
        eggs = Math.Min(eggs, safeEggs);
        List<Moby> dragonflies = [];
        UniversalMobyVariant? eggVariant = null;
        Dictionary<Moby, int> givers = [], foeGivers = [];
        // What was placed, stood on the floor together at the end (MainWindow.Grounding.cs); wall lamps hang where put.
        List<Moby> toGround = [];
        // The level's save rows: every object takes one, and some kinds bring others with them (a wizard his helpers,
        // a balloonist his balloon). What does not fit is taken out again, so the level can always be saved.
        int usedRows = 0, leftOut = 0;
        bool Track(IReadOnlyList<Moby> objects, string what, bool ground = true)
        {
            if (objects.Count == 0) return false;
            if (usedRows + objects.Count > budget)
            {
                foreach (var m in objects) _currentMobys.Remove(m);
                leftOut++;
                return false;
            }
            usedRows += objects.Count;
            if (ground && what != "wall lamp") toGround.Add(objects[0]);
            foreach (var m in objects)
            {
                // A row an earlier Randomize used and gave back, while there are any.
                if (spare.Count > 0) m.UniversalPlacementId = spare.Dequeue();
                ids.Add(m.UniversalPlacementId);
            }
            placed[what] = placed.GetValueOrDefault(what) + 1;
            return true;
        }
        void Give(Moby m, int gems)
        {
            var match = GemValue.Known.Where(g => g.Value == gems).ToList();
            if (match.Count == 0) return;
            // (Its name says what it gives now: "Spring chest (Yellow reward)" stood in the list for one with a blue gem.)
            if (Moby.IsGeneratedGemLabel(m.Label, rewardCarrier: true)) m.Label = m.SuggestedRewardGemLabel(match[0]);
            m.Flag4B = match[0].IdByte; m.UniversalRewardByte = match[0].IdByte;
        }
        // An enemy's route (if its kind has one) fitted to the floor where it stands, shrunk if need be.
        List<int[]>? Route(UniversalRowTemplate template, LevelScatter.Item item, out bool fits, bool asItCame = false)
        {
            fits = true;
            var row = template.Row;
            var home = new Vector3f(BitConverter.ToInt32(row, 0x0C) / 16f, BitConverter.ToInt32(row, 0x10) / 16f, BitConverter.ToInt32(row, 0x14) / 16f);
            var raw = UniversalPropertyCoordinates.DefaultPath(template, BitConverter.ToInt32(row, 0x0C), BitConverter.ToInt32(row, 0x10), BitConverter.ToInt32(row, 0x14));
            if (raw == null) return null;
            if (asItCame)
            {
                // Its route may not be changed: it fits here only if, moved with it, every point lies on the floor.
                var moved = raw.Select(n => new Vector3f(n[0] / 16f - home.X + item.Position.X, n[1] / 16f - home.Y + item.Position.Y, n[2] / 16f - home.Z + item.Position.Z));
                fits = plan.Grid != null && plan.Grid.Holds(moved, 28);
                return null;
            }
            var fitted = plan.Grid == null ? null : LevelFill.FitRoute(plan.Grid, home, [.. raw.Select(n => new Vector3f(n[0] / 16f, n[1] / 16f, n[2] / 16f))], item.Position);
            if (fitted == null) { fits = false; return null; }
            return [.. raw.Select((n, j) => { var p = (int[])n.Clone(); p[0] = (int)MathF.Round(fitted[j].X * 16); p[1] = (int)MathF.Round(fitted[j].Y * 16); p[2] = (int)MathF.Round(fitted[j].Z * 16); return p; })];
        }
        try
        {
            _groundingDeferred = true;
            var foeTemplates = foeKinds.Select(k => { try { return (UniversalRowTemplate?)lib.Get(k.Variant.SourceLevelKey).Data.CaptureRow(k.Variant.SourceLevelKey, k.Variant.SourceRow); } catch (Exception e) when (e is InvalidDataException or ArgumentException or IndexOutOfRangeException) { return null; } }).ToList();
            var animalTemplates = animalKinds.Select(k => { try { return (UniversalRowTemplate?)lib.Get(k.Variant.SourceLevelKey).Data.CaptureRow(k.Variant.SourceLevelKey, k.Variant.SourceRow); } catch (Exception e) when (e is InvalidDataException or ArgumentException or IndexOutOfRangeException) { return null; } }).ToList();
            int done = 0, dragon = 0, thief = 0, foe = 0, animal = 0;
            // One kind of enemy to an area of the level: the ground a kind holds is told by the company it keeps there.
            var foePlaces = plan.Items.Where(i => i.Kind == LevelScatter.Kind.Enemy).Select(i => i.Position).Distinct().ToList();
            var foeAreas = LevelScatter.CreatureAreas(foePlaces, scene.Spawn, Math.Max(1, foeKinds.Count));
            // A locked chest comes with its key (one group: Create BIN makes the chest name its key's row, or the key
            // could not be picked up); the key is then moved to the place planned for it.
            var keySpot = plan.Items.FirstOrDefault(i => i.Kind == LevelScatter.Kind.Key);
            bool keyComesWithChest = chest.TryGetValue(LevelScatter.Kind.LockedChest, out var pair) && LockedChestBringsKey(lib, pair.Variant);
            // The teal and rainbow gems first: they are part of the treasure everything else is measured against.
            foreach (var (position, value) in plan.HighGems)
            {
                var entry = value == LevelScatter.Rainbow ? rainbowEntry : tealEntry;
                string what = value == LevelScatter.Rainbow ? "rainbow gem" : "teal gem";
                var objects = entry == null ? [] : await AddUniversalMobyAtAsync(lib, entry, entry.Variants[0], position, 0);
                if (objects.Count == 0) missing.Add(what); else Track(objects, what);
            }
            foreach (var item in plan.Items.OrderBy(i => i.Kind switch
            {
                LevelScatter.Kind.Exit => 0,
                LevelScatter.Kind.Dragon or LevelScatter.Kind.Thief or LevelScatter.Kind.Egg => 1,
                _ => 2,
            }))
            {
                if (++done % 4 == 1) _statusText.Text = $"Placing objects ({done} of {plan.Items.Count})…";
                // Scenery goes in last, after the gems: it takes only the save rows that are left over.
                if (item.Kind is LevelScatter.Kind.Tree or LevelScatter.Kind.Light or LevelScatter.Kind.WallLight or LevelScatter.Kind.Plant) continue;
                if (usedRows >= budget) { leftOut++; continue; }
                IReadOnlyList<Moby> objects = [];
                switch (item.Kind)
                {
                    case LevelScatter.Kind.Exit when balloonist is { } flier:
                    {
                        objects = await AddUniversalMobyAtAsync(lib, flier.Entry, flier.Variant, item.Position, item.Yaw);
                        if (objects.Count == 0) missing.Add("balloonist"); else Track(objects, "balloonist");
                        break;
                    }
                    case LevelScatter.Kind.Exit:
                    {
                        int ownExit = own.Exits.Count > 0 ? own.Exits[0] : -1;
                        (UniversalMobyCatalogEntry Entry, UniversalMobyVariant Variant)? exitKind = null;
                        if (ownExit >= 0)
                        {
                            var p = entries.SelectMany(e => e.Variants.Select(x => (e, x))).FirstOrDefault(p => string.Equals(p.x.SourceLevelKey, key, StringComparison.OrdinalIgnoreCase) && p.x.SourceRow == ownExit);
                            if (p.e != null) exitKind = (p.e, p.x);
                        }
                        exitKind ??= Of(LevelCompletionCheck.ReturnHomeClass, key, choice.LevelKey);
                        if (exitKind is { } way) objects = await AddUniversalMobyAtAsync(lib, way.Entry, way.Variant, item.Position, item.Yaw);
                        if (objects.Count == 0) missing.Add("Return Home"); else Track(objects, "Return Home vortex");
                        break;
                    }
                    case LevelScatter.Kind.Dragon when dragon < dragonRows.Count:
                    {
                        int row = dragonRows[dragon++];
                        var v = entries.SelectMany(e => e.Variants.Select(x => (e, x))).FirstOrDefault(p => string.Equals(p.x.SourceLevelKey, dragonKey, StringComparison.OrdinalIgnoreCase) && p.x.SourceRow == row);
                        if (v.e != null) objects = await AddUniversalMobyAtAsync(lib, v.e, v.x, item.Position, item.Yaw);
                        if (objects.Count == 0) missing.Add("dragon"); else Track(objects, "dragon");
                        break;
                    }
                    case LevelScatter.Kind.Thief when thief < thieves.Count:
                    {
                        var (from, row, template, _) = thieves[thief++];
                        var v = entries.SelectMany(e => e.Variants.Select(x => (e, x))).FirstOrDefault(p => string.Equals(p.x.SourceLevelKey, from, StringComparison.OrdinalIgnoreCase) && p.x.SourceRow == row);
                        if (v.e != null) objects = await AddUniversalMobyAtAsync(lib, v.e, v.x, item.Position, item.Yaw);
                        if (objects.Count == 0) { missing.Add("egg thief"); break; }
                        var runner = objects[0];
                        if (item.Route is { } run && UniversalPropertyCoordinates.DefaultPath(template, (int)MathF.Round(runner.Position.X * 16), (int)MathF.Round(runner.Position.Y * 16), (int)MathF.Round(runner.Position.Z * 16)) is { } original &&
                            original.Count == run.Count)
                            runner.UniversalPathNodes = [.. original.Select((n, k) => { var p = (int[])n.Clone(); p[0] = (int)MathF.Round(run[k].X * 16); p[1] = (int)MathF.Round(run[k].Y * 16); p[2] = (int)MathF.Round(run[k].Z * 16); return p; })];
                        Track(objects, "egg thief");
                        break;
                    }
                    case LevelScatter.Kind.Enemy:
                    {
                        if (foe == 0 && frog != null)
                            objects = await AddUniversalMobyAtAsync(lib, frog, frog.Variants[0], item.Position, item.Yaw, japanese);
                        // A scripted path still has to fit here; else the next of the cast takes the place.
                        int lead = foe;
                        if (pools != null && foeKinds.Count > 0)
                            lead = foeAreas[foePlaces.IndexOf(item.Position)];
                        for (int k = 0; k < foeKinds.Count && objects.Count == 0; k++)
                        {
                            int at = (lead + k) % foeKinds.Count;
                            if (foeTemplates[at] is not { } template) continue;
                            var route = Route(template, item, out bool fits, fixedRoutes.Contains((foeKinds[at].Variant.SourceLevelKey, foeKinds[at].Variant.SourceRow)));
                            if (!fits) continue;
                            objects = await AddUniversalMobyAtAsync(lib, foeKinds[at].Entry, foeKinds[at].Variant, item.Position, item.Yaw);
                            if (objects.Count > 0 && route != null) objects[0].UniversalPathNodes = route;
                            if (objects.Count > 0) Spyro2Placed(foeKinds[at].Variant);
                        }
                        foe++;
                        // An enemy starts with what it gives in its own level. One that gives a gem can give another
                        // (UniversalRewardChoice), so it takes part in the balancing below; the last in line, after the chests.
                        if (objects.Count > 0)
                        {
                            if (Track(objects, "enemy") && CanChooseReward(objects[0]) && LevelScatter.Colours.Contains(objects[0].TreasureValue))
                                foeGivers[objects[0]] = objects[0].TreasureValue;
                        }
                        break;
                    }
                    case LevelScatter.Kind.Animal:
                    {
                        for (int k = 0; k < animalKinds.Count && objects.Count == 0; k++)
                        {
                            int at = (animal + k) % animalKinds.Count;
                            if (animalTemplates[at] is not { } template) continue;
                            var route = Route(template, item, out bool fits, fixedRoutes.Contains((animalKinds[at].Variant.SourceLevelKey, animalKinds[at].Variant.SourceRow)));
                            if (!fits) continue;
                            objects = await AddUniversalMobyAtAsync(lib, animalKinds[at].Entry, animalKinds[at].Variant, item.Position, item.Yaw);
                            if (objects.Count > 0 && route != null) objects[0].UniversalPathNodes = route;
                            if (objects.Count > 0) Spyro2Placed(animalKinds[at].Variant);
                        }
                        animal += rnd.Chance(0.3) ? 1 : 0;
                        if (objects.Count > 0) Track(objects, "animal");
                        break;
                    }
                    case LevelScatter.Kind.Key:
                        if (keyComesWithChest) break;
                        if (keyKind is { } kk) objects = await AddUniversalMobyAtAsync(lib, kk.Entry, kk.Variant, item.Position, item.Yaw);
                        if (objects.Count == 0) missing.Add("key"); else Track(objects, "key");
                        break;
                    case LevelScatter.Kind.Egg when eggTurn++ >= eggs:
                    {
                        // The orbs, then Year of the Dragon's eggs, at the places after the dragonfly eggs'.
                        bool orb = eggTurn - eggs <= orbs;
                        var objective = orb ? orbEntry : yotdEggEntry;
                        string what = orb ? "Spyro 2 orb" : "Year of the Dragon egg";
                        if (objective != null) objects = await AddUniversalMobyAtAsync(lib, objective, objective.Variants[0], item.Position, item.Yaw);
                        if (objects.Count == 0) missing.Add(what); else Track(objects, what);
                        break;
                    }
                    case LevelScatter.Kind.Egg:
                        if (eggEntry != null)
                        {
                            var variant = eggVariant ?? eggEntry.Variants[rnd.Next(eggEntry.Variants.Count)];
                            if (pools != null) eggVariant = variant; // one model per generated hunt
                            objects = await AddUniversalMobyAtAsync(lib, eggEntry, variant, item.Position, item.Yaw, japanese);
                        }
                        if (objects.Count == 0) missing.Add("dragonfly egg");
                        else if (Track(objects, "dragonfly egg")) dragonflies.Add(objects[0]);
                        break;
                    default:
                    {
                        bool has = chest.TryGetValue(item.Kind, out var c);
                        // Both games: Spyro 2's pot, vase, jar, chest or boulder in about half of the places of its kind.
                        if (chestS2.TryGetValue(item.Kind, out var c2) && (!has || mix.Chance(0.5))) { c = c2; has = true; }
                        if (!has) break;
                        objects = await AddUniversalMobyAtAsync(lib, c.Entry, c.Variant, item.Position, item.Yaw);
                        if (objects.Count == 0) { missing.Add(c.Entry.Name); break; }
                        Spyro2Placed(c.Variant);
                        // The chest itself is the one that stands where it was put; what it gives is set on it.
                        var body = objects.FirstOrDefault(m => !m.IsGemLike && !m.IsKey) ?? objects[0];
                        bool chooseReward = item.Kind is not (LevelScatter.Kind.LifeChest or LevelScatter.Kind.LockedChest);
                        if (chooseReward) Give(body, item.Reward);
                        var itsKey = item.Kind == LevelScatter.Kind.LockedChest ? objects.FirstOrDefault(m => m.IsKey) : null;
                        if (itsKey != null && keySpot != null)
                        {
                            var at = LockedChestKeyAt(keySpot.Position);
                            MoveMoby(itsKey, at.X - itsKey.Position.X, at.Y - itsKey.Position.Y, at.Z - itsKey.Position.Z);
                        }
                        bool added = Track(objects, item.Kind switch
                        {
                            LevelScatter.Kind.Basket => "basket", LevelScatter.Kind.StrongChest => "strong chest", LevelScatter.Kind.FlameChest => "three-flame chest",
                            LevelScatter.Kind.Firework => "firework chest", LevelScatter.Kind.SpringChest => "spring chest", LevelScatter.Kind.LifeChest => "extra life chest",
                            LevelScatter.Kind.MetalChest => "metal chest", _ => "locked chest",
                        });
                        if (added && chooseReward) givers[body] = item.Reward;
                        if (itsKey != null && _currentMobys.Contains(itsKey)) placed["key"] = placed.GetValueOrDefault("key") + 1;
                        break;
                    }
                }
            }
            // Enemies give what they give in their own levels, so the chests take up the difference: up or down a colour
            // at a time until the loose gems have about the share of the treasure that was planned for them. When the
            // chests are down to red gems and the loose gems still have too little (a level's enemies that all give
            // gold and pink), the enemies come down a colour at a time too.
            int planned = plan.Gems.Sum(g => g.Value);
            // A short trail can run out of save slots. Move the extra value to containers
            // so that a short opening path can still use the original low-value colours.
            if (trail != null) planned = Math.Min(planned, (int)Math.Ceiling(trail.Mean * plan.Gems.Count));
            // Only the generic mix reserves enough treasure for every colour.
            double least = trail == null ? Math.Max(planned * 0.8 - 2, choice.Treasure >= 100 ? 48 : 0)
                : Math.Max(plan.Gems.Count, planned - 2);
            for (int guard = 0; guard < 900 && givers.Count + foeGivers.Count > 0 && planned > 0; guard++)
            {
                int left = choice.Treasure - _currentMobys.Where(m => !m.IsRemoved).Sum(m => m.TreasureValue);
                if (left < least)
                {
                    var rich = givers.Where(g => g.Value > 1).OrderByDescending(g => g.Value).ThenBy(g => g.Key.TrueIndex).Select(g => g.Key).FirstOrDefault();
                    if (rich == null)
                    {
                        var foeRich = foeGivers.Where(g => g.Value > 1).OrderByDescending(g => g.Value).ThenBy(g => g.Key.TrueIndex).Select(g => g.Key).FirstOrDefault();
                        if (foeRich == null) break;
                        int less = LevelScatter.Colours[Array.IndexOf(LevelScatter.Colours, foeGivers[foeRich]) - 1];
                        Give(foeRich, less); foeGivers[foeRich] = less;
                        continue;
                    }
                    int lower = LevelScatter.Colours[Array.IndexOf(LevelScatter.Colours, givers[rich]) - 1];
                    Give(rich, lower); givers[rich] = lower;
                }
                else if (left > (trail == null ? planned * 1.2 : planned) + 2)
                {
                    var poor = givers.Where(g => g.Value < 25).OrderBy(g => g.Value).ThenBy(g => g.Key.TrueIndex).Select(g => g.Key).FirstOrDefault();
                    if (poor == null) break;
                    int higher = LevelScatter.Colours[Array.IndexOf(LevelScatter.Colours, givers[poor]) + 1];
                    if (left - (higher - givers[poor]) < (trail == null ? planned * 0.8 - 2 : least)) break;
                    Give(poor, higher); givers[poor] = higher;
                }
                else break;
            }
            // Gems last: what is in the level by now (chests, enemies, anything that was there) is counted as the editor
            // counts it, and the loose gems make up the rest of the treasure exactly.
            int soFar = _currentMobys.Where(m => !m.IsRemoved).Sum(m => m.TreasureValue);
            int loose = choice.Treasure - soFar;
            // As many of the planned gems as the rows left hold (whole groups first, in the plan's order).
            int gemRoom = Math.Min(plan.Gems.Count, Math.Max(0, budget - usedRows));
            if (gemRoom < plan.Gems.Count) leftOut += plan.Gems.Count - gemRoom;
            // Few enough that one of every colour fits what is left for them (a pink, a gold, a blue and a green cost 38
            // more than reds): what enemies give is their own, so the loose gems' share is only known now.
            if (trail == null && loose >= 48) gemRoom = Math.Min(gemRoom, Math.Max(5, loose - 38));
            var values = gemRoom > 0 && loose > 0
                ? LevelScatter.Values([.. plan.GemHardness.Take(gemRoom)], [.. plan.GemGroups.Take(gemRoom)], loose, new LevelRandom(seed ^ 0x47454D53), trail) : [];
            if (soFar + values.Sum() != choice.Treasure)
            {
                // Native enemies, especially imported ones, may drop less than their planned share. Preserve the seed's
                // arrangement and adjust gem values first, then a few actual chest or enemy rewards if necessary.
                var editable = givers.Keys.Concat(foeGivers.Keys).Where(CanChooseReward).ToArray();
                int fixedTreasure = soFar - editable.Sum(m => m.TreasureValue);
                int target = choice.Treasure - fixedTreasure;
                int[] fitted = LevelScatter.FitPlacedTreasure(
                    [.. Enumerable.Range(0, gemRoom).Select(i => values.ElementAtOrDefault(i)), .. editable.Select(m => m.TreasureValue)], gemRoom, target);
                if (Math.Abs(fixedTreasure + fitted.Sum() - choice.Treasure) < Math.Abs(soFar + values.Sum() - choice.Treasure))
                {
                    values = fitted[..gemRoom];
                    for (int i = 0; i < editable.Length; i++)
                        if (fitted[gemRoom + i] != editable[i].TreasureValue) Give(editable[i], fitted[gemRoom + i]);
                }
            }
            for (int i = 0; i < values.Length; i++)
            {
                if (values[i] <= 0) continue;
                if (i % 6 == 0) _statusText.Text = $"Placing gems ({i + 1} of {values.Length})…";
                int cls = GemValue.Known.First(g => g.Value == values[i]).IdByte;
                if (Of(cls, key, choice.LevelKey) is not { } gem) { missing.Add("gem"); continue; }
                int group = i < plan.GemGroups.Count ? plan.GemGroups[i] : -1 - i;
                if (choice.GemSource == RandomGemSource.MatchObjects && gemS2.TryGetValue(values[i], out var gem2))
                {
                    if (!groupFromSpyro2.TryGetValue(group, out bool spyro2Group)) groupFromSpyro2[group] = spyro2Group = mix.Chance(0.5);
                    if (spyro2Group) gem = gem2;
                }
                else if (choice.GemSource is RandomGemSource.Mixed or RandomGemSource.Spyro2 or RandomGemSource.YearOfTheDragon)
                {
                    if (!gemGroups.TryGetValue(group, out var source))
                        gemGroups[group] = source = choice.GemSource == RandomGemSource.Mixed
                            ? gemGames[gemGroups.Count % gemGames.Length] : choice.GemSource;
                    if (source != RandomGemSource.SpyroTheDragon)
                    {
                        if (selectedGems.TryGetValue((source, values[i]), out var chosenGem)) gem = chosenGem;
                        else gemFallbacks++;
                    }
                }
                bool underwater = plan.UnderwaterGemGroups.Contains(group);
                var at = plan.Gems[i].Position;
                var objects = await AddUniversalMobyAtAsync(lib, gem.Entry, gem.Variant, at, 0);
                if (objects.Count == 0) { missing.Add("gem"); continue; }
                if (underwater)
                {
                    // Add Object snaps to the floor. Restore the height where a diving Spyro can collect this gem.
                    var pickup = objects[0];
                    MoveLinkedMobyGroup(pickup, at.X - pickup.Position.X, at.Y - pickup.Position.Y,
                        at.Z - pickup.Position.Z, snapToTerrain: false);
                }
                Spyro2Placed(gem.Variant);
                Track(objects, values[i] switch { 1 => "red gem", 2 => "green gem", 5 => "blue gem", 10 => "gold gem", _ => "pink gem" },
                    ground: !underwater);
            }
            if (landmarks.TryPeek(out var firstProp) && firstProp.Variant.ClassId == UniversalDragonflyEggs.SignClass &&
                !plan.Items.Any(i => i.Guide))
            {
                landmarks.Dequeue();
                crossNotes.Add("No clear spot for a flame sign on the opening walk.");
            }
            // Scenery: each sort's kinds in turn.
            var sceneryTurn = new Dictionary<LevelScatter.Kind, int>();
            foreach (var item in plan.Items.Where(i => i.Kind is LevelScatter.Kind.Tree or LevelScatter.Kind.Light or LevelScatter.Kind.WallLight or LevelScatter.Kind.Plant))
            {
                if (item.Kind == LevelScatter.Kind.Light && usedRows < budget && landmarks.TryDequeue(out var landmark))
                {
                    var props = await AddUniversalMobyAtAsync(lib, landmark.Entry, landmark.Variant, item.Position, item.Yaw, japanese);
                    if (props.Count == 0) continue;
                    bool sign = landmark.Variant.ClassId == UniversalDragonflyEggs.SignClass;
                    if (sign)
                    {
                        string goal = dragonflies.Count == 1 ? "FIND THE DRAGONFLY EGG" : $"FIND {dragonflies.Count} DRAGONFLY EGGS";
                        string hint = dragonflies.Count == 0 ? "JUMP AGAIN TO GLIDE"
                            : dragonflies.All(o => o.Position.Z > item.Position.Z + 90) ? goal + "\nLOOK UP ON THE LEDGES"
                            : dragonflies.All(o => o.Position.Z < item.Position.Z - 90) ? goal + "\nCHECK THE LOWER PATHS"
                            : goal + "\nEXPLORE THE SIDE PATHS";
                        SetUniversalSignText(props[0], hint);
                    }
                    Track(props, sign ? "Japanese sign" : "Crash crate");
                    continue;
                }
                var kinds = sceneryKinds.Where(p => p.Kind == item.Kind).ToList();
                if (kinds.Count == 0 || usedRows >= budget) continue;
                int turn = sceneryTurn.GetValueOrDefault(item.Kind);
                var (_, entry, variant) = kinds[turn % kinds.Count];
                // Flowers and grass of a cluster are one kind; trees take turns.
                sceneryTurn[item.Kind] = turn + (item.Kind == LevelScatter.Kind.Plant && rnd.Chance(0.7) ? 0 : 1);
                _statusText.Text = "Placing scenery…";
                var objects = await AddUniversalMobyAtAsync(lib, entry, variant, item.Position, item.Yaw);
                if (objects.Count == 0) continue;
                Spyro2Placed(variant);
                // A wall lamp hangs where it was put (objects are set down on the floor when added).
                if (item.Kind == LevelScatter.Kind.WallLight)
                    MoveMoby(objects[0], item.Position.X - objects[0].Position.X, item.Position.Y - objects[0].Position.Y, item.Position.Z - objects[0].Position.Z);
                Track(objects, item.Kind switch { LevelScatter.Kind.Tree => "tree", LevelScatter.Kind.Light => "torch", LevelScatter.Kind.WallLight => "wall lamp", _ => "plant" });
            }
            // Everything placed stands on the floor as the games stand theirs: its whole footprint, not only its middle.
            _groundingDeferred = false;
            LastRandomObjectsGrounding = GroundSpyro1Mobys(toGround, requireReturn: _freshSceneDocument?.Design is { Count: > 0 });
        }
        catch (Exception e) when (e is IOException or InvalidDataException or ArgumentException or InvalidOperationException)
        { missing.Add(e.Message); }
        finally
        {
            _groundingDeferred = false;
            _startBlankBusy = false;
            _freshSceneDocument = _freshSceneDocument! with { RandomObjects = ids.Count > 0 ? [.. ids] : null, RandomObjectRows = spare.Count > 0 ? [.. spare] : null };
            RefreshPlacedObjectRoutes(); RefreshMobyList(null); RefreshCurrentLevelDetails();
        }
        // The whole arrangement once more, as Create BIN will take it.
        string? wholeRefusal = null;
        if (compilation != null && ids.Count > 0)
        {
            _statusText.Text = "Checking the level as Create BIN will build it…";
            var all = CurrentUniversalPlacements();
            wholeRefusal = await Task.Run(() => DryRunFresh(compilation, lib, all, special).Error);
            if (_currentLevel != level || _workspace.RootPath != root || _freshSceneDocument == null) return;
        }
        // Teal and rainbow gems sparkle with the game's collectible-star effect, which this level, built with these
        // objects, has no certified place for (Create BIN refuses them: seen with Dark Passage's objects). Pressing
        // Randomize again would not help, so the arrangement is made again at once without them, the treasure in
        // ordinary gems, and the note says why.
        if (wholeRefusal != null && wholeRefusal.Contains("High-value gem", StringComparison.Ordinal) && (choice.TealGems || choice.RainbowGems))
        {
            await RandomizeObjectsAsync(choice with { TealGems = false, RainbowGems = false, Seed = seed });
            string why = $"Teal and rainbow gems were left out: with {(_retailCatalog.FindByKey(choice.LevelKey)?.DisplayName ?? "this level type")}'s objects this level cannot show their sparkle (Create BIN would refuse them); their part of the treasure is in ordinary gems. Another level type may take them.";
            _statusText.Text += " " + why;
            if (_randomObjectsNote != null) _randomObjectsNote.Text += " " + why;
            return;
        }
        if (wholeRefusal != null && pools != null && (extras & (BonusAssets.Crash | BonusAssets.Signs)) != 0)
        {
            var skip = extras.HasFlag(BonusAssets.Crash) ? BonusAssets.Crash : BonusAssets.Signs;
            await RandomizeObjectsAsync(choice with { Sources = pools with { Extras = extras & ~skip }, Seed = seed });
            string why = skip == BonusAssets.Crash ? " Crash objects were left out to fit this level." : " Signs were left out to fit this level.";
            _statusText.Text += why;
            if (_randomObjectsNote != null) _randomObjectsNote.Text += why;
            return;
        }
        // The dragons, the way out and the like come on top of the kinds tried on. When they no longer fit the level's list of
        // models, the arrangement is made again at once with a few kinds fewer (a random game does this itself).
        if (wholeRefusal != null && choice.ModelBudget == null && choice.SparedModels < 16 && wholeRefusal.Contains("model registration slots", StringComparison.Ordinal))
        {
            await RandomizeObjectsAsync(choice with { SparedModels = choice.SparedModels + 4, Seed = seed });
            return;
        }
        LastRandomObjects = placed;
        LastRandomObjectsFromSpyro2 = fromSpyro2;
        LastRandomObjectsFromYotd = fromYotd;
        LastRandomObjectsRefusal = wholeRefusal;
        int treasure = _currentMobys.Where(m => !m.IsRemoved).Sum(m => m.TreasureValue);
        int gemCount = placed.Where(p => p.Key.EndsWith(" gem", StringComparison.Ordinal)).Sum(p => p.Value);
        var parts = placed.Where(p => !p.Key.EndsWith(" gem", StringComparison.Ordinal)).OrderByDescending(p => p.Value).ThenBy(p => p.Key, StringComparer.Ordinal)
            .Select(p => p.Value == 1 ? "1 " + p.Key : $"{p.Value} {p.Key switch { "enemy" => "enemies", "egg thief" => "egg thieves", "Return Home vortex" => "Return Home vortexes", "key" => "keys", "torch" => "torches and lamps", "plant" => "flowers and grasses", var w when w.EndsWith("chest") => w + "s", var w => w + "s" }}").ToList();
        if (gemCount > 0)
            parts.Add($"{gemCount} gems ({string.Join(", ", new[] { "red", "green", "blue", "gold", "pink", "teal", "rainbow" }.Where(c => placed.ContainsKey(c + " gem")).Select(c => $"{placed[c + " gem"]} {c}"))})");
        List<string> notes = [.. plan.Notes];
        if (fromSpyro2.Count > 0)
            notes.Add("From Spyro 2: " + string.Join(", ", fromSpyro2.OrderByDescending(p => p.Value).ThenBy(p => p.Key, StringComparer.Ordinal).Select(p => $"{p.Value} × {p.Key}")) + ".");
        else if (choice.BothGames && spyro2.Any(p => !p.Kind.FromYotd)) notes.Add("No Spyro 2 objects could go in this level with the rest (see what was left out).");
        if (fromYotd.Count > 0)
            notes.Add("From Year of the Dragon: " + string.Join(", ", fromYotd.OrderByDescending(p => p.Value).ThenBy(p => p.Key, StringComparer.Ordinal).Select(p => $"{p.Value} × {p.Key}")) + ".");
        else if (choice.Yotd && spyro2.Any(p => p.Kind.FromYotd)) notes.Add("No Year of the Dragon objects could go in this level with the rest (see what was left out).");
        notes.AddRange(crossNotes);
        if (refusedKinds.Count > 0) notes.Add($"Left out because this level cannot hold them: {string.Join(", ", refusedKinds.Distinct())}.");
        if (wholeRefusal != null) notes.Add($"Create BIN would refuse this arrangement ({wholeRefusal}) Press Randomize again, or choose another enemy type.");
        if (leftOut > 0) notes.Add($"The level's save rows are full: {Count(leftOut, "thing was", "things were")} left out.");
        if (choice.Eggs > 0 && eggEntry is not { Placeable: true }) notes.Add("Dragonfly eggs come from the Japanese version of the game: choose that disc in Add object… first.");
        if ((choice.TealGems || choice.RainbowGems) && plan.HighGems.Count == 0 && LevelScatter.HighGemsFor(request.Treasure, choice.TealGems, choice.RainbowGems) == (0, 0))
            notes.Add($"{request.Treasure} gems are too few for a teal or rainbow gem: a teal gem needs 100 (150 with rainbow gems asked for too), a rainbow gem 200 (300 with teal ones).");
        if (choice.Scenery && sceneryKinds.Count == 0 && _retailCatalog.FindByKey(choice.LevelKey) is { } sceneryLevel)
            notes.Add($"{sceneryLevel.DisplayName} has no scenery objects to place: its trees and torches are part of its land.");
        if (choice.Difficulty == LevelDifficulty.Kaizo && (choice.Animals || choice.Chests)) notes.Add("Kaizo: no animals for Sparx and no extra life.");
        if (choice.Enemies > 0 && placed.GetValueOrDefault("enemy") == 0 && foeKinds.Count > 0)
            notes.Add("No enemy could use the available patrol routes. Try another enemy source or more open ground.");
        if (choice.Enemies > 0 && foeKinds.Count == 0 && placed.GetValueOrDefault("enemy") == 0) notes.Add($"{_retailCatalog.FindByKey(enemyLevel)?.DisplayName ?? "That level"} has no enemies that can be placed.");
        if (gemFallbacks > 0) notes.Add($"{gemFallbacks} gems used Spyro the Dragon's models to keep the treasure total.");
        if (choice.DragonCount is { } requestedDragons && requestedDragons > dragonRows.Count)
            notes.Add($"This place can use {dragonRows.Count} of the {requestedDragons} dragon rescues requested.");
        if (choice.Dragons && own.Dragons.Count == 0 && dragonKey == key)
            notes.Add("Dragons belong to a level's place in the game; this level's place has none.");
        if (treasure != choice.Treasure && choice.Treasure > 0) notes.Add($"The level's treasure comes to {treasure}.");
        string summary = parts.Count == 0
            ? "Nothing was placed" + (missing.Count > 0 ? ": " + string.Join("; ", missing.Distinct()) : ".")
            : $"Placed {string.Join(", ", parts)}. The level's treasure is {treasure}." +
              (notes.Any(n => n.Length > 0) ? " " + string.Join(" ", notes.Where(n => n.Length > 0)) : "") +
              (missing.Count > 0 ? " Not placed: " + string.Join(", ", missing.Distinct()) + "." : "");
        _statusText.Text = summary + (parts.Count > 0 ? " Randomize again for another arrangement; Save Level keeps this one." : "");
        if (_randomObjectsNote != null) { _randomObjectsNote.Text = summary; _randomObjectsNote.IsVisible = true; }
    }
}
