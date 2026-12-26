using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Platform.Storage;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Scene;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.App.Views;

/// <summary>File ▾ › Random Level…: a level made from a seed and a few choices (<see cref="RandomLevelGenerator"/>): a
/// valley, islands, sky islands, caverns, a canyon trail or a castle, every jump, glide and climb inside Spyro's moves,
/// textured from the game's own levels or with painted or the user's own pictures, under a painted or borrowed sky. It
/// goes in place of the open level (with a recovery copy), in the project's New Level slot, or in a level of the
/// project's new world, ready for objects.</summary>
public sealed partial class MainWindow
{
    internal enum RandomLevelPlace { OpenLevel, NewLevel, World, Spyro2Ground, YotdGround }
    internal sealed record RandomLevelChoice(RandomLevelOptions Options, RandomLevelPlace Place, int WorldLevelId = 0, bool FillIn = false)
    {
        /// <summary>The Spyro 2 tab's window: what becomes of the level's objects, whether it keeps its own sky, and the
        /// Spyro 2 song it plays (null: its own).</summary>
        public Spyro2ObjectsOnNewGround Spyro2Objects { get; init; }
        public bool Spyro2OwnSky { get; init; }
        public int? Spyro2Song { get; init; }
        /// <summary>The Spyro 2 tab's window: a Spyro the Dragon track the level plays instead (null: none).</summary>
        public int? Spyro1Song { get; init; }
        /// <summary>The Spyro 2 and Year of the Dragon tabs' windows: the level plays a brand-new song made from its seed with these
        /// games' sounds (Spyro the Dragon's: <see cref="RandomLevelOptions.NewSongSounds"/>).</summary>
        public Spyro.Editor.Core.Music.NewSongs.NewSongGame? NewSongSounds { get; init; }
        /// <summary>The Year of the Dragon tab's window: some of the level's own objects swapped for the other games' kinds.</summary>
        public bool YotdAllGames { get; init; }
        /// <summary>The Spyro 2 tab's window: the level gets a fly-in like Spyro the Dragon's (MainWindow.Spyro2FlyIn.cs).</summary>
        public bool FlyIn { get; init; }
        public int? Treasure { get; init; }
        public RandomSources? Sources { get; init; }
        public RandomGemSource GemSource { get; init; }
        public bool? MixObjects { get; init; }
        public bool MixYotdObjects { get; init; }
        public int? Dragons { get; init; }
        public int? Orbs { get; init; }
        public int? Eggs { get; init; }
    }
    /// <summary>Answers the Random Level dialog in tests (null: cancel).</summary>
    internal Func<RandomLevelChoice?>? RandomLevelChoiceForTesting { get; set; }
    /// <summary>The last random level made (tests read it).</summary>
    internal RandomLevelResult? LastRandomLevelForTesting { get; private set; }
    /// <summary>Tests: the scenery library, carrier slots and looks the last random level was made with.</summary>
    internal (SceneryLibrary? Scenery, PictureCarriers? Carriers, RandomLevelLooks? Looks) LastRandomLevelInputsForTesting { get; private set; }
    private List<(int Wad, int Id)>? _pictureCarriers;
    private string? _pictureCarriersDisc;

    /// <summary>The kinds of level, by game (a heading for each game; the first five leave it to the seed among one game's
    /// kinds, both games' or all three games'; the first three in their old places).</summary>
    internal static readonly (LevelStyle? Style, LookGames? Games, string Label, bool Heading)[] RandomLevelKinds =
    [
        (null, null, "Surprise me (Spyro the Dragon's kinds)", false), (null, LookGames.Spyro2, "Surprise me from Spyro 2's kinds", false),
        (null, LookGames.BothGames, "Surprise me from both games' kinds", false),
        (null, LookGames.YearOfTheDragon, "Surprise me from Year of the Dragon's kinds", false), (null, LookGames.AllGames, "Surprise me from all three games' kinds", false),
        (null, null, "Spyro the Dragon", true),
        (LevelStyle.Valley, null, "Clearings among the hills (like Artisans)", false), (LevelStyle.Islands, null, "Islands in the water", false),
        (LevelStyle.SkyIslands, null, "Islands in the sky (like Lofty Castle)", false), (LevelStyle.Caverns, null, "Caverns and tunnels", false),
        (LevelStyle.Canyon, null, "Canyon (like Dry Canyon)", false), (LevelStyle.Castle, null, "Castle courtyards", false),
        (null, null, "Spyro 2: Ripto's Rage!", true),
        (LevelStyle.Lagoon, null, "A lagoon, the land climbing round it (like Idol Springs)", false),
        (LevelStyle.Coast, null, "A coast with beaches and the sea (like Sunny Beach)", false),
        (LevelStyle.TempleTown, null, "A temple town of terraces (like Glimmer, Colossus)", false),
        (LevelStyle.Badlands, null, "Badlands of low mesas (like Skelos Badlands)", false),
        (null, null, "Spyro: Year of the Dragon", true),
        (LevelStyle.Mountain, null, "A mountain climbed in terraces (like Sheila's Alp, Icy Peak)", false),
        (LevelStyle.Swamp, null, "A swamp of water and boardwalks (like Spooky Swamp)", false),
        (LevelStyle.Ruins, null, "The ruins of an old town (like Desert Ruins)", false),
    ];
    /// <summary>The kinds list's "surprise me from all three games' kinds" (the windows' first choice).</summary>
    internal static int AllGamesKinds => Array.FindIndex(RandomLevelKinds, k => k.Style == null && k.Games == LookGames.AllGames && !k.Heading);
    /// <summary>The kind list as combo-box items: game headings bold and not choosable, kinds indented under them.</summary>
    private static ComboBoxItem[] RandomLevelKindItems() =>
        [.. RandomLevelKinds.Select(k => new ComboBoxItem
        {
            Content = k.Label, IsEnabled = !k.Heading, FontWeight = k.Heading ? FontWeight.SemiBold : FontWeight.Normal,
            Margin = k.Style != null ? new Thickness(14, 0, 0, 0) : default,
        })];
    private static readonly string RandomLevelKindsNote =
        "Spyro 2's and Year of the Dragon's kinds are laid out by rules measured from their levels: how much of the floor is water, on how many terraces it stands, how far it climbs, how thinly it is spread. All three games' kinds: each game as likely as the others.";
    /// <summary>How a level is laid out (<see cref="RandomLevelOptions.Layout"/>); the first leaves it to the seed.</summary>
    private static readonly (string? Layout, string Label)[] RandomLevelLayouts =
    [
        (null, "Surprise me"), ("field", "A wide land with raised and sunken parts"), ("plateaus", "A low floor with plateaus to climb"),
        ("terraces", "Terraces climbing a hillside"), ("courts", "Yards side by side at their own heights"),
        ("journey", "A way from room to room, with an end"), ("loop", "A ring that comes back over its start"),
        ("hub", "A clearing with rooms round it"), ("arena", "One great room with a hill, a mound or a moat"), ("climb", "A hill of terraces to climb"),
        ("gorge", "A winding gorge"), ("web", "A web of rooms, more than one way round"),
    ];
    /// <summary>The Random Level window's "how the textures go together" and "Paths" choices (the usual first).</summary>
    internal static readonly (TextureMix Mix, string Label)[] RandomLevelTextureMixes =
    [
        (TextureMix.Matching, "Textures: matching (the usual)"),
        (TextureMix.AnythingGoes, "Textures: anything goes (the old mix)"),
    ];
    internal static readonly (LevelPaths Paths, string Label)[] RandomLevelPathChoices =
    [
        (LevelPaths.Usual, "Match the level type"),
        (LevelPaths.Always, "Always show paths"),
        (LevelPaths.Never, "Open ground without paths"),
    ];

    private static readonly (SurfaceRole? Liquid, string Label)[] RandomLevelLiquids =
    [
        (null, "Surprise me"), (SurfaceRole.Water, "Water"), (SurfaceRole.Goo, "Purple ooze"), (SurfaceRole.Lava, "Lava"),
    ];
    private static readonly (SurfaceRole Role, string Label)[] PictureRoles =
    [
        (SurfaceRole.Ground, "Ground"), (SurfaceRole.GroundAlt, "Banks and hilltops"), (SurfaceRole.Path, "Paths"), (SurfaceRole.Dirt, "Bare earth"),
        (SurfaceRole.Sand, "Sand and shores"), (SurfaceRole.CliffTop, "Tops of rock walls"), (SurfaceRole.Cliff, "Rock walls"), (SurfaceRole.Rock, "Rims and stepping stones"),
        (SurfaceRole.CaveWall, "Cave walls"), (SurfaceRole.Ceiling, "Cave ceilings"), (SurfaceRole.Brick, "Castle walls and towers"),
        (SurfaceRole.Paving, "Paving"), (SurfaceRole.Roof, "Tower roofs"), (SurfaceRole.Wood, "Bridges and planks"),
        (SurfaceRole.Underside, "Under floating islands"), (SurfaceRole.Water, "Water"), (SurfaceRole.Lava, "Lava"), (SurfaceRole.Goo, "Ooze"),
        (SurfaceRole.Charge, "Charge ramps"),
    ];

    private Task RandomLevelAsync() => RandomLevelAsync(homeworld: false);
    /// <summary>File ▾ › Random Homeworld…: the Random Level dialog set to make a homeworld.</summary>
    private Task RandomHomeworldAsync() => RandomLevelAsync(homeworld: true);
    internal Task RandomHomeworldForTestingAsync() => RandomLevelAsync(homeworld: true);

    private async Task RandomLevelAsync(bool homeworld)
    {
        if (_startBlankBusy || _createBinBusy || _regularEditorPersistenceBusy || _workspaceTransitionBusy || _loadingLevel) return;
        if ((HasUnsavedTerrainEdits() || HasUnsavedMobyEdits()) && !await SaveCurrentEditsAsync()) return;
        string root = _workspace.RootPath;
        var (choice, preview) = RandomLevelChoiceForTesting != null ? (RandomLevelChoiceForTesting(), null) : await ShowRandomLevelDialogAsync(homeworld);
        if (choice == null || _workspace.RootPath != root) return;
        await MakeRandomLevelAsync(choice, preview);
    }

    /// <summary>The levels a homeworld made in this place gets a doorway to: a homeworld of the game leads to its own
    /// levels, your new world's homeworld to the world's levels (and back out to the game only when the world has a
    /// doorway as well: reached by balloon, its balloonist flies Spyro back). None: the place is not a homeworld
    /// (doorways work only where the game keeps its doorway code).</summary>
    private IReadOnlyList<string> RandomHomeworldDoorways(RandomLevelPlace place, int worldLevelId)
    {
        try
        {
            switch (place)
            {
                case RandomLevelPlace.OpenLevel:
                {
                    string? key = _freshSceneDocument?.TargetBinding?.LevelKey ?? _currentLevel?.Key;
                    if (key == null || _retailCatalog.FindByKey(key) is not { } level || level.LevelId % 10 != 0) return [];
                    return [.. HomeworldPortalControlCatalog.ForLevel(key).OrderBy(d => d.DestinationLevelId)
                        .Select(d => _retailCatalog.Levels.FirstOrDefault(l => l.LevelId == d.DestinationLevelId)?.DisplayName ?? d.DestinationName)];
                }
                case RandomLevelPlace.World when worldLevelId == NewWorldDocument.Homeworld:
                {
                    if (NewWorldDocument.Read(_workspace.RootPath) is not { } world) return [];
                    var names = world.LevelIds.Where(id => id != NewWorldDocument.Homeworld).Select(id => DestinationNameOrNull(id) ?? $"level {id - NewWorldDocument.Homeworld}").ToList();
                    if (world.HasDoorway && _retailCatalog.FindByKey(world.EntryHomeworldKey) is { } back) names.Add($"{back.DisplayName} (the way back out)");
                    return names;
                }
            }
        }
        catch (Exception e) when (e is IOException or InvalidDataException or System.Text.Json.JsonException) { }
        return [];
    }

    /// <summary>The generated homeworld's doorways, built where the generator kept places for them: one to each level
    /// the scene's homeworld leads to (your world's homeworld: its levels, and the way back out only when the world has a
    /// doorway as well, <see cref="DoorwayWayBack"/>). Returns the scene and a sentence saying where they lead.</summary>
    private (SceneDocument Scene, string Note) WithHomeworldDoorways(SceneDocument scene, RandomLevelResult result)
    {
        if (result.Doorways.Count == 0 || result.DoorwayMaterial == null || SceneDoorways.Unavailable(scene, _retailCatalog) != null) return (scene, "");
        var destinations = SceneDoorways.Destinations(scene, _retailCatalog, DestinationNameOrNull, scene.WorldLevelId == NewWorldDocument.Homeworld ? DoorwayWayBack() : null);
        var shape = LevelThemes.DoorwayShape(result.Report.ObjectsLevel);
        var (built, added, problems) = SceneDoorways.AddAll(scene, result.Doorways, destinations, shape, result.DoorwayMaterial);
        if (added.Count == 0) return (scene, problems.Count > 0 ? "Its doorways could not be built: " + problems[0] : "");
        string names = string.Join(", ", added.Select(id => destinations.First(d => d.LevelId == id).Name));
        string missing = string.Join(", ", destinations.Where(d => !d.Taken && !added.Contains(d.LevelId)).Select(d => d.Name));
        var kinds = built.Portals!.Where(d => added.Contains(d.DestinationLevelId)).Select(d => DoorwayShapes.Find(d.Shape)?.Name.ToLowerInvariant() ?? "doorway").Distinct().ToList();
        string look = kinds.Count == 1 ? $"{kinds[0]} doorways" : $"doorways ({string.Join(", ", kinds.Take(kinds.Count - 1))} and {kinds[^1]})";
        if (added.Count == 1) look = $"a {kinds[0]} doorway";
        // (Round the games' own arches, where the generator stood them: the doorways' openings fit inside them.)
        string framed = result.Doorways.FirstOrDefault(d => d.Arch != null)?.Arch is { } arch ? $"each standing in {arch}" : "framed in the level's own stone";
        return (built, $"It has {look}, {framed}, to {names}" +
            (missing.Length > 0 ? $"; there was no place left for {missing} (add it with Links › Doorways)." : "."));
    }

    /// <summary>Where the level can go: in place of the open level (a game level, homeworld or one rebuilt from one), the
    /// project's New Level slot, and each level of the project's new world.</summary>
    private List<(RandomLevelPlace Place, int World, string Label)> RandomLevelPlaces()
    {
        List<(RandomLevelPlace, int, string)> places = [];
        if (_currentLevel != null && CanStartBlankCurrentLevel() && (_freshSceneDocument == null || _freshSceneDocument.TargetBinding != null))
            places.Add((RandomLevelPlace.OpenLevel, 0, $"In place of {_currentLevel.DisplayName} (a recovery copy is kept)"));
        bool hasNew = File.Exists(SceneDocumentStore.PathForTarget(_workspace.RootPath, "authored65"));
        places.Add((RandomLevelPlace.NewLevel, 0, hasNew ? "As the project's new level (the one there now is copied to backups)" : "As the project's new level (Create › New Level's slot)"));
        try
        {
            if (NewWorldDocument.Read(_workspace.RootPath) is { } world)
                foreach (int id in world.LevelIds)
                {
                    string path = SceneDocumentStore.PathForTarget(_workspace.RootPath, NewWorldDocument.KeyFor(id));
                    string now = File.Exists(path) ? SceneDocument.Read(path).Name : "empty";
                    places.Add((RandomLevelPlace.World, id, $"In {world.Name}: {(id == NewWorldDocument.Homeworld ? "its homeworld" : $"level {id - NewWorldDocument.Homeworld}")} (now {now})"));
                }
        }
        catch (Exception e) when (e is IOException or InvalidDataException or System.Text.Json.JsonException) { }
        return places;
    }

    private Task<(RandomLevelChoice? Choice, RandomLevelResult? Preview)> ShowRandomLevelDialogAsync(bool homeworld = false) => RandomLevelWindowAsync(homeworld, null);

    /// <summary>A control that says why it can't be used (its tip shows while it is greyed out).</summary>
    private static T NotOnSpyro2Yet<T>(T control, string why) where T : Control
    {
        control.IsEnabled = false;
        ToolTip.SetTip(control, why);
        ToolTip.SetShowOnDisabled(control, true);
        return control;
    }

    /// <summary>The Random Level window, for either game: Spyro the Dragon's (File › Random Level…, Random Homeworld…) or,
    /// with <paramref name="spyro2"/>, the Spyro 2 tab's Create › Random Level Here…, the same window in the open Spyro 2
    /// level's place: what Spyro 2 can't do yet is greyed out and says why; water, ooze and lava are limited to the kinds
    /// the level has; its objects stay, move or go, and can be filled in afresh. With <paramref name="yotd"/>, the Year of
    /// the Dragon tab's Create › Random Level Here…, the same window in a Year of the Dragon level's main area (as the
    /// Spyro 2 tab's, with what Year of the Dragon can't do yet greyed out; its objects are always placed afresh).</summary>
    private async Task<(RandomLevelChoice? Choice, RandomLevelResult? Preview)> RandomLevelWindowAsync(bool homeworld, Spyro2Level? spyro2, YotdRandomHost? yotd = null)
    {
        bool s2 = spyro2 != null, y3 = yotd != null, hosted = s2 || y3;
        // The level the window makes a new ground for (another game's), and that game's name in its words.
        string hostName = spyro2?.Name ?? yotd?.Level.Name ?? "", hostGame = y3 ? "Year of the Dragon" : "Spyro 2";
        // The controls' names: Spyro the Dragon's window's, the Spyro 2 tab's or the Year of the Dragon tab's.
        string n = y3 ? "YotdGround" : s2 ? "Spyro2Ground" : "RandomLevel";
        // The Spyro 2 level's own kinds of water, mud and lava (all, when there is no disc to read them from).
        IReadOnlyList<Spyro2Ground>? grounds = yotd?.Grounds;
        if (spyro2 != null && _spyro2Source?.Disc is { } spyro2Disc)
            try { grounds = await Task.Run(() => Spyro2TerrainMap.Read(spyro2Disc, spyro2).Grounds); }
            catch (Exception e) when (e is InvalidDataException or IOException) { }
        bool swim = grounds?.Contains(Spyro2Ground.Water) ?? true, sink = grounds == null || grounds.Contains(Spyro2Ground.Sink) || grounds.Contains(Spyro2Ground.DeadlySink),
            hot = grounds?.Contains(Spyro2Ground.Hot) ?? true;
        bool anyLiquid = swim || sink || hot;
        var allPlaces = spyro2 != null ? [(RandomLevelPlace.Spyro2Ground, 0, $"{spyro2.Name} terrain  ·  Undo with ☰ › Restore Before Clear…")]
            : y3 ? [(RandomLevelPlace.YotdGround, 0, $"{hostName} main area  ·  Undo with ☰ › Restore Before Clear…")] : RandomLevelPlaces();
        var places = allPlaces;
        var rnd = new Random();
        RandomLevelResult? preview = null;
        RandomLevelOptions? previewOptions = null;
        // The name the seed made for the level shown (the window fills the name box with it): the box holds a name of the
        // user's own only when it says something else, so the same seed and choices always make the same name.
        string? madeUpName = null;
        var pictures = new Dictionary<SurfaceRole, string>();
        CancellationTokenSource? running = null;

        TextBlock Label(string text) => new() { Text = text, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 6, 0, 0), TextWrapping = TextWrapping.Wrap };
        var left = new StackPanel { Spacing = 6, Width = 340 };
        var kind = new ComboBox { Name = n + "Kind", HorizontalAlignment = HorizontalAlignment.Stretch, ItemsSource = RandomLevelKindItems(), MaxDropDownHeight = 560,
            // (A new level: left to all three games' kinds, on every tab.)
            SelectedIndex = AllGamesKinds };
        ToolTip.SetTip(kind, RandomLevelKindsNote);
        var layout = new ComboBox { Name = n + "Layout", HorizontalAlignment = HorizontalAlignment.Stretch, ItemsSource = RandomLevelLayouts.Select(l => l.Label).ToArray(), SelectedIndex = 0 };
        ToolTip.SetTip(layout, "How the level's rooms lie. Left to the seed, every level is laid out another way, with a few big rooms, a mix, or many small ones.");
        // Both games' looks: Spyro the Dragon's levels, Spyro 2's (from the user's Spyro 2 disc) and mixes of the two.
        var lookChoices = RandomLevelLookChoices(hosted ? hostName : null);
        // (All three games' looks first, where another game's looks can be had.)
        var look = new ComboBox { Name = n + "Look", HorizontalAlignment = HorizontalAlignment.Stretch, ItemsSource = LookChoiceItems(lookChoices), SelectedIndex = AllGamesLooks(lookChoices), MaxDropDownHeight = 560 };
        ToolTip.SetTip(look, LookChoiceTip);
        // Spyro 2: a level's memory holds a small or a middling level (the editor says so when even that doesn't fit).
        var size = new ComboBox
        {
            Name = n + "Size", HorizontalAlignment = HorizontalAlignment.Stretch, SelectedIndex = hosted ? 0 : 1,
            ItemsSource = !hosted ? new[] { "Small", "Medium", "Large" } : new[]
            {
                new ComboBoxItem { Content = "Small" }, new ComboBoxItem { Content = "Medium" },
                y3 ? new ComboBoxItem { Content = "Large" }
                    : NotOnSpyro2Yet(new ComboBoxItem { Content = "Large" }, "Not on Spyro 2 yet: a large level is more than a Spyro 2 level's memory holds."),
            },
        };
        if (hosted) ToolTip.SetTip(size, "Small fits most levels. Larger layouts need more memory in the game.");
        var what = new ComboBox
        {
            Name = n + "Makes", HorizontalAlignment = HorizontalAlignment.Stretch, SelectedIndex = homeworld && !hosted ? 1 : 0,
            ItemsSource = !hosted ? new[] { "A level", "A homeworld with its doorways" } : new[]
            {
                new ComboBoxItem { Content = "A level" },
                NotOnSpyro2Yet(new ComboBoxItem { Content = "A homeworld with its doorways" }, y3
                    ? "Year of the Dragon: open a homeworld (Sunrise Spring, Midday Garden, Evening Lake, Midnight Mountain) and make a level there: its new ground gets all its doorways."
                    : "Spyro 2: open a homeworld (Summer Forest, Autumn Plains, Winter Tundra) and make a level there: its new ground gets all its doorways."),
            },
        };
        var whatNote = new TextBlock { Name = n + "MakesNote", TextWrapping = TextWrapping.Wrap, FontSize = 12, Opacity = 0.75, IsVisible = false };
        // A Year of the Dragon homeworld's new ground always gets a place for each doorway and the way back from its boss.
        if (yotd is { } home && Spyro.Editor.Core.YearOfTheDragon.YearOfTheDragonHomeworlds.Places(home.Level) is int homePlaces and > 0)
        {
            whatNote.Text = $"{home.Level.Name}'s new ground gets all {Spyro.Editor.Core.YearOfTheDragon.YearOfTheDragonTerrainCompiler.DoorwayCount(home.Level)} of its doorways (each leads to its level; Spyro comes back out in front of it) and a place where he comes back from its boss; the people and gates at them move along.";
            whatNote.IsVisible = true;
        }
        // A Spyro 2 homeworld's too (Spyro2Homeworlds): every doorway, and its boss's door.
        if (spyro2 is { } home2 && Spyro2Homeworlds.Takes(home2))
        {
            whatNote.Text = $"{home2.Name}'s new ground gets all {Spyro2Homeworlds.DoorwayCount(home2)} of its doorways (each leads to its level; Spyro comes back out in front of it) and its boss's door; the doorway gates and the people at them (Moneybags at a doorway he opens) move along.";
            whatNote.IsVisible = true;
        }
        var difficulty = new ComboBox { Name = n + "Difficulty", HorizontalAlignment = HorizontalAlignment.Stretch, ItemsSource = new[] { "Easy", "Medium", "Hard", "Kaizo" }, SelectedIndex = 1 };
        ToolTip.SetTip(difficulty, "Easy: wide paths, bridges, short hops, plenty of room. Hard: narrow paths, stepping stones, more ledges and lookouts, pools that cost a life. Kaizo: next to nothing to spare. Every jump and glide stays inside what Spyro can do.");
        left.Children.Add(Label("Make")); left.Children.Add(what); left.Children.Add(whatNote);
        var sourcePanel = new StackPanel { Spacing = 4 };
        left.Children.Add(sourcePanel);
        left.Children.Add(Label("Level type")); left.Children.Add(kind);
        left.Children.Add(Label("Layout")); left.Children.Add(layout);
        left.Children.Add(Label("Terrain look")); left.Children.Add(look);
        var explainLook = new Avalonia.Controls.Primitives.ToggleButton
        {
            Name = n + "LookHelp", Content = "How terrain looks work", MinHeight = 26, Padding = new Thickness(8, 3),
        };
        var lookNote = new TextBlock { Name = n + "LookNote", Text = BothGamesLookNote + " " + AllGamesLookNote +
            (RandomLevelYearOfTheDragonDisc().Length > 0 ? "" : " " + NoYearOfTheDragonLookNote),
            TextWrapping = TextWrapping.Wrap, FontSize = 12, Opacity = 0.85, IsVisible = false };
        explainLook.IsCheckedChanged += (_, _) => lookNote.IsVisible = explainLook.IsChecked == true;
        left.Children.Add(explainLook);
        left.Children.Add(lookNote);
        var sizeRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,12,*"), RowDefinitions = new RowDefinitions("Auto,Auto") };
        var sizeLabel = Label("Size"); var difficultyLabel = Label("Difficulty");
        Grid.SetColumn(difficultyLabel, 2); Grid.SetRow(size, 1); Grid.SetRow(difficulty, 1); Grid.SetColumn(difficulty, 2);
        sizeRow.Children.Add(sizeLabel); sizeRow.Children.Add(difficultyLabel); sizeRow.Children.Add(size); sizeRow.Children.Add(difficulty);
        left.Children.Add(sizeRow);
        left.Children.Add(Label("Features"));
        left.Children.Add(new TextBlock { Text = "A filled square lets the seed decide. Check to include a feature or clear to exclude it.", TextWrapping = TextWrapping.Wrap, FontSize = 12, Opacity = 0.75 });
        var featureGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto,Auto,Auto") };
        left.Children.Add(featureGrid);
        CheckBox Feature(string name, string text, string tip)
        {
            var box = new CheckBox { Name = name, Content = text, IsThreeState = true, IsChecked = null };
            ToolTip.SetTip(box, tip);
            int count = featureGrid.Children.Count;
            Grid.SetColumn(box, count % 2); Grid.SetRow(box, count / 2);
            featureGrid.Children.Add(box);
            return box;
        }
        var caves = Feature(n + "Caves", "Caves", "Caverns: more of the rooms are under rock. Canyons and castles: some paths run through tunnels.");
        var charge = Feature(n + "Charge", "Charge ramps", "A ramp too steep to walk, marked with arrows, up to a hidden nook: Spyro climbs it by charging.");
        var glides = Feature(n + "Glides", "Glides", "Steps up to a lookout, and a ledge across the room that Spyro reaches only by gliding from it.");
        var hazards = Feature(n + "Hazards", "Pools and marshes", "Pools at the side of some rooms, and marshes with a boardwalk (or stepping stones) out to an islet, of the level's water, ooze or lava.");
        var bridges = Feature(n + "Bridges", "Bridges", "Islands are joined by bridges (without them, by stepping stones).");
        var secrets = Feature(n + "Secrets", "Hidden nooks", "Small rooms off the level's rooms, with room for treasure.");
        var rivers = Feature(n + "Rivers", "Rivers", "A river (of the level's water, ooze or lava) across a big room from bank to bank, with a wooden bridge over it.");
        var houses = Feature(n + "Houses", "Houses", "Houses with roofs, doors and windows round the rooms, a few together like a village; Spyro walks round them.");
        var walls = Feature(n + "Walls", "Castle walls", "Castle walls with a tower at each end along rooms' edges, and battlements along a castle's walls.");
        var cuts = Feature(n + "Cuts", "Parts of real levels", "A part of the level it looks like (a keep, a fort, a tower, a hedge maze) stands whole in a room of its own, joined to its ground, where a room is big enough for one. Needs that level's own textures and your project's levels.");
        // Swimming (the owner's choice: random levels swim in both games): lakes, and the sea round islands, Spyro swims in.
        const string swimTip = "Lakes Spyro swims in, as in Spyro 2: a beach to wade in from and walk back out on, deep water to dive in with □, treasure on the bottom, now and then an islet only a swim reaches. Islands in the water: the sea round them is swum in. On by default where the place can swim.";
        var swimming = Feature(n + "Swim", "Swimming", hosted ? swimTip :
            "Swim in lakes and along beaches. Use □ to dive. Rivers under bridges can still cost a life. Turn on Floor height to see where you can swim.");
        swimming.IsChecked = true;
        // Supercharge tracks down to metal chests (SuperchargeRules): Spyro the Dragon's own supercharge ground and metal
        // chest; on the Spyro 2 and Year of the Dragon tabs their own supercharge (SuperchargeProgram) and metal chest.
        var tracks = Feature(n + "Supercharge", "Supercharge tracks", "A straight downhill strip of supercharge ground from a room's edge to a little room below it, where a metal chest waits that only a supercharged Spyro breaks: charge down the strip and keep charging into the chest. Random objects puts the chest there."
            + (s2 ? " In Spyro 2: the game's own supercharge (Hurricos'), and Sunny Beach's metal box." : y3 ? " In Year of the Dragon: the game's own supercharge ground (Molten Crater's), and Spyro the Dragon's metal chest." : ""));
        if (hosted && RandomLevelTracksRefusal(spyro2, yotd) is { } noTracks) { tracks.IsChecked = false; tracks.IsEnabled = false; ToolTip.SetTip(tracks, noTracks); }
        left.Children.Add(Label("Water, ooze or lava"));
        var liquid = new ComboBox { Name = n + "Liquid", HorizontalAlignment = HorizontalAlignment.Stretch, ItemsSource = RandomLevelLiquids.Select(l => l.Label).ToArray(), SelectedIndex = 0 };
        ToolTip.SetTip(liquid, hosted ? "Choose the liquid for rivers, marshes, pools and moats." :
            "Choose the hazard under bridges and in moats. With Surprise me, the editor uses ooze instead of dangerous water beside swimming areas. Selecting Water here still makes a hazard.");
        if (hosted)
        {
            // Spyro 2 (and Year of the Dragon) sink, burn or swim Spyro only in the kinds its level was made with: the
            // others are greyed out.
            string NotIn(string kind) => $"Not in {hostName}: it has no {kind} of its own, and {hostGame} sinks, burns or swims Spyro only in the kinds a level has.";
            liquid.ItemsSource = new[]
            {
                new ComboBoxItem { Content = !anyLiquid ? $"None ({hostName} has no water, mud or lava)" : hot && !swim && !sink ? "The level's own (lava)" : "The level's own (water)" },
                swim || sink ? new ComboBoxItem { Content = swim ? "Water (Spyro swims in it)" : "Water" } : NotOnSpyro2Yet(new ComboBoxItem { Content = "Water" }, NotIn("water")),
                sink ? new ComboBoxItem { Content = "Purple ooze" } : NotOnSpyro2Yet(new ComboBoxItem { Content = "Purple ooze" }, NotIn("mud or ooze")),
                hot ? new ComboBoxItem { Content = "Lava" } : NotOnSpyro2Yet(new ComboBoxItem { Content = "Lava" }, NotIn("lava")),
            };
            ToolTip.SetTip(liquid, $"What the new ground's rivers, marshes and pools are full of: only the kinds {hostName} has.");
            liquid.SelectedIndex = 0;
            if (!anyLiquid)
            {
                NotOnSpyro2Yet(liquid, $"{hostName} has no water, mud or lava of its own, so its new ground has no rivers or pools.");
                foreach (var box in new[] { hazards, rivers }) { box.IsChecked = false; NotOnSpyro2Yet(box, $"{hostName} has no water, mud or lava of its own."); }
            }
            // Spyro 2 swims Spyro only in a level made with swimming water: its swimming moves come with the level.
            if (!swim) { swimming.IsChecked = false; NotOnSpyro2Yet(swimming, y3 ? YotdNoSwimming(hostName) : Spyro2NoSwimming(hostName)); }
        }
        left.Children.Add(liquid);
        // Whether the level has paths (the owner: "not EVERY level needs a path").
        left.Children.Add(Label("Paths"));
        var paths = new ComboBox { Name = n + "Paths", HorizontalAlignment = HorizontalAlignment.Stretch, ItemsSource = RandomLevelPathChoices.Select(c => c.Label).ToArray(), SelectedIndex = 0 };
        ToolTip.SetTip(paths, "Match the level type: as often as the three games' own levels of that kind have trodden paths or paved roads; the others are open ground, the way on shown by landmarks, stone plazas, the trees and rocks standing clear of it and lines of gems, or ways over water (bridges, stepping stones). Always: trodden paths in every level, as before. Never: open ground in every level.");
        left.Children.Add(paths);
        left.Children.Add(Label("Textures"));
        var gameTextures = new RadioButton { Name = n + "GameTextures", GroupName = n + "Textures", Content = "That level's own textures and colours", IsChecked = true };
        var painted = new RadioButton { Name = n + "Painted", GroupName = n + "Textures", Content = "New pictures painted in the look's colours" };
        left.Children.Add(gameTextures); left.Children.Add(painted);
        var ownPictures = NewButton("Use My Own Pictures…"); ownPictures.Name = n + "OwnPictures";
        var ownNote = new TextBlock { Name = n + "OwnNote", TextWrapping = TextWrapping.Wrap, FontSize = 12, Opacity = 0.75, Text = "None chosen: every surface follows the choice above." };
        left.Children.Add(ownPictures); left.Children.Add(ownNote);
        // How the three games' textures go together (the owner: "only use textures from the 3 games that match together").
        var textureMix = new ComboBox { Name = n + "TextureMix", HorizontalAlignment = HorizontalAlignment.Stretch, ItemsSource = RandomLevelTextureMixes.Select(c => c.Label).ToArray(), SelectedIndex = 0 };
        ToolTip.SetTip(textureMix, "Matching (the usual): the level's look chooses one family of textures; its rock, buildings, trees and rocks come only from levels whose textures match it (at most three levels in all), and a building that would clash is painted with the level's own textures instead. A mix of two looks is made only when their rock matches. Anything goes: the old mix of any look and any piece that suits the level's kind.");
        left.Children.Add(textureMix);
        if (hosted)
        {
            string why = y3 ? $"Not in Year of the Dragon yet: a new ground takes {hostName}'s own textures nearest in colour to the look's (its sub-areas share them)."
                : "Not on Spyro 2 yet: a new ground takes the look's own textures (brought in where the level has room, else the level's own nearest in colour).";
            NotOnSpyro2Yet(painted, why); NotOnSpyro2Yet(ownPictures, why);
            ownNote.Text = $"Painted pictures and your own pictures aren't on {hostGame} yet.";
        }
        left.Children.Add(Label("Buildings and trees from"));
        var sceneryChoices = SceneryChoices(y3 ? SceneryGame.YearOfTheDragon : s2 ? SceneryGame.Spyro2 : SceneryGame.SpyroTheDragon);
        var scenery = new ComboBox { Name = n + "Scenery", HorizontalAlignment = HorizontalAlignment.Stretch, ItemsSource = sceneryChoices.Select(c => c.Label).ToArray(), SelectedIndex = 0 };
        ToolTip.SetTip(scenery, "Where the level's houses, towers, temples, trees, rocks and crystals come from: the games' own, from their levels on your discs (by the level's look and kind: huts by a lagoon, temples in a temple town, leafy trees in a meadow, stumps in a bog, crystals in snow), or only the game the level is for.");
        left.Children.Add(scenery);
        bool placesHere = PlacesOffered(y3 ? SceneryGame.YearOfTheDragon : s2 ? SceneryGame.Spyro2 : SceneryGame.SpyroTheDragon);
        if (placesHere) left.Children.Add(Label("Places from the games"));
        var fromGames = new ComboBox { Name = n + "Places", HorizontalAlignment = HorizontalAlignment.Stretch, ItemsSource = PlaceChoices.Select(c => c.Label).ToArray(), SelectedIndex = PlaceChoiceIndex(placesHere ? UsualPlaces : PlacesMix.None) };
        ToolTip.SetTip(fromGames, PlaceChoiceNote);
        if (placesHere) left.Children.Add(fromGames);
        bool yotdDisc = RandomLevelYearOfTheDragonDisc().Length > 0;
        left.Children.Add(new TextBlock { Name = n + "SceneryNote", Text = SceneryChoiceNote + (yotdDisc ? "" : " " + NoYearOfTheDragonNote) + (s2 ? $" {spyro2!.Name}'s own keep its own textures." : ""), TextWrapping = TextWrapping.Wrap, FontSize = 12, Opacity = 0.75 });
        left.Children.Add(Label("Sky"));
        var paintedSky = new RadioButton { Name = n + "PaintedSky", GroupName = n + "Sky", Content = "A sky painted to match" };
        var gameSky = new RadioButton { Name = n + "GameSky", GroupName = n + "Sky", Content = "That level's sky", IsChecked = true };
        // Spyro 2 and Year of the Dragon: the look's own sky (where the level has the memory for it), or the level keeps its own.
        var ownSky = new RadioButton { Name = n + "OwnSky", GroupName = n + "Sky", Content = "Its own sky", IsVisible = hosted };
        var skyRow = new WrapPanel { Orientation = Orientation.Horizontal, ItemSpacing = 16 };
        skyRow.Children.Add(gameSky); skyRow.Children.Add(ownSky); skyRow.Children.Add(paintedSky);
        if (spyro2 != null)
        {
            ToolTip.SetTip(gameSky, $"The look brings its level's sky (a Spyro the Dragon level's turned into Spyro 2's sky layout, a Year of the Dragon level's as it is), where {spyro2.Name} has the memory for it.");
            NotOnSpyro2Yet(paintedSky, "Not on Spyro 2 yet: Look › Sky gives the level another Spyro 2 level's sky.");
        }
        if (y3)
        {
            // Year of the Dragon: the look's own sky (any of the three games'), which its sub-areas share, or its own.
            ToolTip.SetTip(gameSky, $"The look brings its level's sky (a Spyro the Dragon level's turned into Year of the Dragon's sky layout, a Spyro 2 level's as it is), where {hostName} has the memory for it; its sub-areas show it too.");
            NotOnSpyro2Yet(paintedSky, $"Not in Year of the Dragon yet: {hostName} takes its look's sky or keeps its own, which its sub-areas share.");
        }
        left.Children.Add(skyRow);
        // Spyro 2: a fly-in like Spyro the Dragon's (MainWindow.Spyro2FlyIn.cs), off unless chosen.
        // Year of the Dragon too (MainWindow.YearOfTheDragonFlyIn.cs).
        var flyIn = new CheckBox { Name = n + "FlyIn", Content = FlyInText, IsChecked = false, IsVisible = s2 || y3 };
        ToolTip.SetTip(flyIn, y3 ? YotdFlyInTip : Spyro2FlyInTip);
        if (spyro2 != null && Spyro2FlyIn.Refusal(spyro2) is { } noFlyIn) NotOnSpyro2Yet(flyIn, noFlyIn);
        if (yotd != null && Spyro.Editor.Core.YearOfTheDragon.YearOfTheDragonFlyIn.Refusal(yotd.Level) is { } noYotdFlyIn) NotOnSpyro2Yet(flyIn, noYotdFlyIn);
        left.Children.Add(flyIn);
        left.Children.Add(Label("Music"));
        // Both games' songs under a heading each (MainWindow.RandomLevelMusic.cs); a level of your own (the new level, a
        // world's levels) plays the game's own songs only, so the list follows the place chosen below.
        var music = new ComboBox { Name = n + "Music", HorizontalAlignment = HorizontalAlignment.Stretch };
        ToolTip.SetTip(music, "The song the level plays. The look's own: one of the songs of the level it looks like, picked by the seed. Spyro 2's songs and the other games' are copied from their discs at Create BIN. You can change it later in Look › Music.");
        IReadOnlyList<RandomMusicRow> musicRows = [];
        void SetMusicRows(IReadOnlyList<RandomMusicRow> rows, RandomMusicRow? was)
        {
            LastRandomLevelMusicRowsForTesting = musicRows = rows;
            ShowRandomLevelMusic(music, rows, was);
        }
        void ShowMusic(bool ownLevel) => SetMusicRows(RandomLevelMusicRows(ownLevel, _currentLevel?.Key), ChosenRandomLevelMusic(music));
        if (y3)
        {
            SetMusicRows(RandomLevelYotdMusicRows(hostName), null);
            ToolTip.SetTip(music, $"The song the level plays: {hostName}'s own, or one nobody has heard, made from the seed with the sounds in the music on your own discs. You can change it later in Look › Music.");
        }
        else if (s2)
        {
            SetMusicRows(RandomLevelSpyro2MusicRows(spyro2!), null);
            ToolTip.SetTip(music, "The song the level plays: its own, any of Spyro 2's, or one of Spyro the Dragon's (copied from its disc onto the end of the Spyro 2 disc at Create BIN). You can change it later in Look › Music.");
        }
        left.Children.Add(music);

        var right = new StackPanel { Spacing = 8, Width = 380 };
        var map = new Image { Name = n + "Map", Width = 300, Height = 300, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Center };
        RenderOptions.SetBitmapInterpolationMode(map, BitmapInterpolationMode.None);
        var expand = NewButton("Enlarge");
        expand.Name = n + "Enlarge";
        expand.IsEnabled = false;
        expand.HorizontalAlignment = HorizontalAlignment.Right;
        expand.VerticalAlignment = VerticalAlignment.Top;
        ToolTip.SetTip(expand, "Open a resizable map of this seed.");
        var mapBox = new Grid();
        mapBox.Children.Add(map);
        mapBox.Children.Add(expand);
        var mapFrame = new Border { Background = new SolidColorBrush(Color.FromRgb(24, 28, 40)), CornerRadius = new CornerRadius(6), Padding = new Thickness(8), Child = mapBox };
        var summary = new TextBlock { Name = n + "Summary", TextWrapping = TextWrapping.Wrap, MinHeight = 80, Text = "Making a level…" };
        var busy = new ProgressBar { IsIndeterminate = true, Height = 4, IsVisible = false };
        var nameBox = new TextBox { Name = n + "Name", MaxLength = NewWorldDocument.MaxNameLength, PlaceholderText = "Level name" };
        var seedBox = new TextBox { Name = n + "Seed", Text = rnd.NextInt64(1, 999_999_999).ToString() };
        var generate = NewButton("New Seed"); generate.Name = n + "Generate";
        ToolTip.SetTip(generate, "Roll a new seed and make another level with these choices.");
        var again = NewButton("Rebuild"); again.Name = n + "Rebuild";
        ToolTip.SetTip(again, "Make the level again from this seed with the choices on the left (and the name you typed).");
        var routes = new CheckBox { Name = n + "Routes", Content = "Paths & side trips", IsChecked = true };
        ToolTip.SetTip(routes, "Dots trace outdoor paths. Diamonds mark possible rewards on side paths and high ground. Actual pickups are placed when filling the level.");
        IReadOnlyList<Vector3f[]> climbs = [];
        IReadOnlyList<RandomLevelMap.Route> traces = [];
        var climbLayer = new CheckBox { Name = n + "Climbs", Content = "Climbs", IsChecked = true };
        ToolTip.SetTip(climbLayer, "Lime arrows point uphill. Each dot marks a possible foothold. The game may place gems here if the route is clear and there are enough gems.");
        var elevation = new CheckBox { Name = n + "Elevation", Content = "Floor height" };
        ToolTip.SetTip(elevation, "Hide scenery and show the highest floor or liquid at each point. Lighter ground is higher. This does not check whether a jump is possible.");
        var key = new TextBlock { Name = n + "Key", FontSize = 12, TextWrapping = TextWrapping.Wrap };
        void ShowMap()
        {
            expand.IsEnabled = preview != null;
            var old = map.Source as WriteableBitmap;
            bool details = routes.IsChecked == true;
            bool heights = elevation.IsChecked == true;
            bool uphill = climbLayer.IsChecked == true && climbs.Count > 0;
            map.Source = preview == null ? null : MapBitmap(preview, details, heights, uphill ? climbs : null, markWaterHazards: !hosted);
            old?.Dispose();
            key.Text = preview == null ? "" : "Cyan · Start" +
                (uphill ? $"     Lime · {climbs.Count} possible climb{(climbs.Count == 1 ? "" : "s")}" : "") +
                (details && preview.Scene.Ways is { Count: > 0 } ? "     Dots · Paths" : "") +
                (details && RewardLandmarks.FromScene(preview.Scene) != null ? "     ◇ Side trips" : "") +
                (preview.Doorways.Count > 0 ? "     Gold · Portals" : "") +
                (!heights ? "" : hosted ? "\nLight · Higher ground     Blue · Water     Orange · Lava or ooze"
                    : "\nLight · Higher ground     Blue · Swim     Orange · Hazard");
        }
        routes.IsCheckedChanged += (_, _) => ShowMap();
        climbLayer.IsCheckedChanged += (_, _) => ShowMap();
        elevation.IsCheckedChanged += (_, _) => ShowMap();
        var overlays = new WrapPanel { Orientation = Orientation.Horizontal };
        routes.Margin = climbLayer.Margin = new Thickness(0, 0, 12, 0);
        overlays.Children.Add(routes); overlays.Children.Add(climbLayer); overlays.Children.Add(elevation);
        right.Children.Add(mapFrame); right.Children.Add(key); right.Children.Add(overlays); right.Children.Add(busy);
        right.Children.Add(Label("Seed"));
        var seedRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        seedBox.Width = 140;
        seedRow.Children.Add(seedBox); seedRow.Children.Add(generate); seedRow.Children.Add(again);
        right.Children.Add(seedRow);
        var back = NewButton("Previous seed"); back.Name = n + "PreviousSeed";
        var forward = NewButton("Next seed"); forward.Name = n + "NextSeed";
        back.IsEnabled = forward.IsEnabled = false;
        ToolTip.SetTip(back, "Revisit an earlier seed with the current choices.");
        ToolTip.SetTip(forward, "Go forward through the seeds you previewed.");
        right.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { back, forward } });
        var history = new List<long>();
        int atSeed = -1;
        bool Unpreviewed() => atSeed >= 0 &&
            (!long.TryParse(seedBox.Text?.Trim(), out long value) || value != history[atSeed]);
        void SeedButtons()
        {
            bool restore = Unpreviewed();
            back.Content = restore ? "Restore seed" : "Previous seed";
            back.IsEnabled = restore || atSeed > 0;
            forward.IsEnabled = !restore && atSeed + 1 < history.Count;
        }
        void RecordSeed(long seed)
        {
            if (atSeed < 0 || history[atSeed] != seed)
            {
                history.RemoveRange(atSeed + 1, history.Count - atSeed - 1);
                history.Add(seed);
                if (history.Count > 50) history.RemoveAt(0);
                atSeed = history.Count - 1;
            }
            SeedButtons();
        }
        right.Children.Add(Label("Name"));
        right.Children.Add(nameBox);
        var overview = new TextBlock { Name = n + "Overview", TextWrapping = TextWrapping.Wrap, FontSize = 13 };
        var details = new Avalonia.Controls.Primitives.ToggleButton { Name = n + "Details",
            Content = "Level details", Padding = new Thickness(9, 4), IsVisible = false };
        details.IsCheckedChanged += (_, _) => summary.IsVisible = details.IsChecked == true || preview == null;
        right.Children.Add(overview);
        right.Children.Add(details);
        right.Children.Add(summary);


        right.Children.Add(Label("Collectibles"));
        ComboBox CountChoice(string key, string label, bool enabled, int max = 12)
        {
            var count = new ComboBox
            {
                Name = n + key,
                ItemsSource = new[] { "Default" }.Concat(Enumerable.Range(0, max + 1).Select(value => value.ToString())).ToArray(),
                SelectedIndex = 0,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                IsEnabled = enabled,
            };
            right.Children.Add(Label(label));
            right.Children.Add(count);
            return count;
        }
        var dragonCount = CountChoice("Dragons", "Dragon rescues", true, hosted ? 12 : 5);
        ComboBox? orbCount = !s2 ? CountChoice("Orbs", "Orbs", true) : null;
        ComboBox? eggCount = !y3 ? CountChoice("Eggs", "Year of the Dragon eggs", true) : null;
        NumericUpDown? treasureCount = null;
        if (!hosted)
        {
            right.Children.Add(Label("Treasure value"));
            treasureCount = new NumericUpDown { Name = n + "Treasure", Minimum = 0, Maximum = 14000, Increment = 25, Value = null };
            ToolTip.SetTip(treasureCount, "Leave blank to use the generated level\u0027s default treasure value.");
            right.Children.Add(treasureCount);
        }
        right.Children.Add(Label("Loose gems from"));
        var gemSource = GemSourceChoice(n + "GemsFrom", RandomGemSource.MatchObjects,
            hosted || !string.IsNullOrEmpty(Spyro2DiscLocator.Find(_workspace)),
            hosted || !string.IsNullOrEmpty(YearOfTheDragonDiscLocator.Find(_workspace)),
            !hosted || File.Exists(ResolveUniversalSourceDisc()), sharedSequelCut: hosted);
        right.Children.Add(gemSource);
        bool materialSpyro1 = !hosted || File.Exists(ResolveUniversalSourceDisc());
        bool materialSpyro2 = s2 || !string.IsNullOrEmpty(Spyro2DiscLocator.Find(_workspace));
        bool materialYotd = y3 || !string.IsNullOrEmpty(YearOfTheDragonDiscLocator.Find(_workspace));
        var objectMix = new ComboBox
        {
            Name = n + "ObjectMix", IsVisible = !y3, HorizontalAlignment = HorizontalAlignment.Stretch, SelectedIndex = 0,
            ItemsSource = new ComboBoxItem[]
            {
                new() { Content = "Match the terrain look" },
                new() { Content = s2 ? "Spyro 2" : "Spyro the Dragon" },
                new() { Content = "Spyro the Dragon and Spyro 2", IsEnabled = materialSpyro1 && materialSpyro2 },
                new() { Content = "All three games", IsEnabled = materialSpyro1 && materialSpyro2 && materialYotd },
            },
        };
        right.Children.Add(new TextBlock { Text = "Enemies and objects from", FontWeight = FontWeight.SemiBold, IsVisible = !y3 });
        right.Children.Add(objectMix);
        static int? CountValue(ComboBox? count) => count?.SelectedIndex > 0 ? count.SelectedIndex - 1 : null;

        var columns = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 24 };
        columns.Children.Add(left);
        columns.Children.Add(right);

        var content = new StackPanel { Margin = new Thickness(20, 16, 20, 8), Spacing = 10 };
        var heading = new TextBlock { Text = hosted ? $"A random level in {hostName}'s place" : homeworld ? "Make a random homeworld" : "Make a random level", FontSize = 20, FontWeight = FontWeight.SemiBold };
        content.Children.Add(heading);
        content.Children.Add(new TextBlock
        {
            TextWrapping = TextWrapping.Wrap, MaxWidth = 780, HorizontalAlignment = HorizontalAlignment.Left, FontSize = 13,
            Text = y3
                ? $"Rebuild {hostName}’s main area and place its rewards and characters on the new paths. The side areas and treasure total stay intact. Swimming requires water support in the original level."
                : s2
                ? $"Rebuild {spyro2!.Name} using the sources you choose. Textures use the closest local colours when space is tight. Swimming requires water support in the original level."
                : "Choose sources for this level or let the editor pick. The seed sets the layout. New Seed gives you a different route."
        });
        content.Children.Add(columns);
        // The place, the objects and the buttons stay at the foot of the window: the choices above scroll when the
        // window is taller than the screen.
        var footer = new StackPanel { Margin = new Thickness(20, 6, 20, 16), Spacing = 8 };
        var place = new ComboBox { Name = n + "Place", HorizontalAlignment = HorizontalAlignment.Stretch, ItemsSource = places.Select(p => p.Label).ToArray(), SelectedIndex = 0 };
        footer.Children.Add(new TextBlock { Text = "Destination", FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap });
        footer.Children.Add(place);
        // Spyro 2: the level's objects stand where they still can and move onto the new ground, or all go.
        var objects = new ComboBox
        {
            Name = n + "Objects", HorizontalAlignment = HorizontalAlignment.Stretch, SelectedIndex = 0, IsVisible = hosted,
            ItemsSource = y3 ? YotdObjectsChoices
                : new[] { "Keep objects and move any that need solid ground", "Clear all objects for manual editing" },
        };
        var objectLabel = new TextBlock { Text = "Objects", FontWeight = FontWeight.SemiBold, IsVisible = hosted };
        footer.Children.Add(objectLabel);
        footer.Children.Add(objects);
        var objectNote = new TextBlock { Name = n + "ObjectsNote", TextWrapping = TextWrapping.Wrap, FontSize = 13 };
        footer.Children.Add(objectNote);
        var fill = new CheckBox
        {
            Name = n + "FillIn", IsChecked = true, IsVisible = !y3,
            Content = s2 ? "Arrange the level’s gems, containers and enemies on the new terrain"
                : "Add gems, chests, enemies, dragons and a way home",
        };
        footer.Children.Add(fill);
        var sources = AddSourcePicker(sourcePanel, n, y3 ? SceneryGame.YearOfTheDragon : s2 ? SceneryGame.Spyro2 : SceneryGame.SpyroTheDragon,
            null, materialSpyro1, materialSpyro2, materialYotd, kind, look, music, scenery);
        void EnableCollectibles()
        {
            bool canFill = y3 || fill.IsChecked == true;
            bool manual = sources.Value == null;
            objectLabel.IsVisible = objects.IsVisible = hosted && manual;
            fill.IsVisible = !y3 && manual && (!s2 || objects.SelectedIndex != 1);
            objectNote.Text = sources.Value is { } mix
                ? mix.Chaos ? "Chaos uses all available game sources for objects and collectibles."
                    : "Your source choices above control the objects and collectibles."
                : y3 ? YotdObjectsNote
                : s2 && objects.SelectedIndex == 1 ? "Terrain only. You’ll need to add the missing treasure and objectives before this level can be completed."
                : !s2 && !canFill ? "Terrain only. Add objects and an exit before you play."
                : "";
            objectNote.IsVisible = objectNote.Text.Length > 0;
            dragonCount.IsEnabled = canFill;
            if (orbCount != null) orbCount.IsEnabled = canFill;
            if (eggCount != null) eggCount.IsEnabled = canFill;
            if (treasureCount != null) treasureCount.IsEnabled = canFill;
            gemSource.IsEnabled = objectMix.IsEnabled = canFill && sources.Value == null;
            if (canFill && sources.Value is { } recipe)
            {
                if (hosted) dragonCount.IsEnabled = recipe.Collectibles.HasFlag(SourceGames.Spyro1);
                if (orbCount != null) orbCount.IsEnabled = recipe.Collectibles.HasFlag(SourceGames.Spyro2);
                if (eggCount != null) eggCount.IsEnabled = recipe.Collectibles.HasFlag(SourceGames.Spyro3);
            }
        }
        fill.IsCheckedChanged += (_, _) => EnableCollectibles();
        EnableCollectibles();
        // Random objects arranges the level's own objects: none are left to arrange when they all go.
        bool? fillBeforeClear = null;
        objects.SelectionChanged += (_, _) =>
        {
            bool none = !y3 && objects.SelectedIndex == 1;
            if (none)
            {
                fillBeforeClear ??= fill.IsChecked == true;
                fill.IsChecked = false;
            }
            else if (fillBeforeClear is bool restore)
            {
                fill.IsChecked = restore;
                fillBeforeClear = null;
            }
            fill.IsEnabled = !none;
            EnableCollectibles();
            ToolTip.SetTip(fill, none ? "Random objects places the level's own objects afresh: with all of them taken out there are none to place." : null);
            ToolTip.SetShowOnDisabled(fill, true);
        };
        (int Objects, bool Fill, bool? BeforeClear)? previousFill = null;
        sources.Changed += () =>
        {
            if (sources.Value != null)
            {
                previousFill ??= (objects.SelectedIndex, fill.IsChecked == true, fillBeforeClear);
                if (hosted) objects.SelectedIndex = 0;
                fill.IsChecked = true;
            }
            else if (previousFill is { } prior)
            {
                objects.SelectedIndex = prior.Objects;
                fill.IsChecked = prior.Fill;
                fillBeforeClear = prior.BeforeClear;
                previousFill = null;
            }
            objects.IsEnabled = sources.Value == null;
            fill.IsEnabled = sources.Value == null && (!s2 || objects.SelectedIndex != 1);
            EnableCollectibles();
        };
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right };
        Button cancel = NewButton("Cancel"), make = NewButton("Make Level");
        cancel.Name = n + "Cancel"; make.Name = n + "Make";
        StyleModernPrimaryButton(make, ModernBlue, 132);
        bool rejectedLayout = false;
        var fitMessage = new TextBlock { Name = n + "FitMessage", TextWrapping = TextWrapping.Wrap, FontWeight = FontWeight.SemiBold, IsVisible = false };
        const int fitAttempts = 4;
        bool checkingFit = false;
        RandomLevelResult? checkedPreview = null;
        string? checkedName = null;
        var trySeed = NewButton("Find a Fit");
        ToolTip.SetTip(trySeed, $"Check up to {fitAttempts} more seeds with these settings. Review the first fit before choosing Make Level.");
        trySeed.Name = n + "TrySeed";
        trySeed.IsVisible = false;
        if (yotd?.CheckLayout != null)
        {
            footer.Children.Add(fitMessage);
            StyleModernPrimaryButton(trySeed, ModernBlue, 132);
            actions.Children.Add(trySeed);
        }
        actions.Children.Add(cancel); actions.Children.Add(make); footer.Children.Add(actions);
        var body = new DockPanel();
        var footerFrame = new Border { BorderBrush = new SolidColorBrush(Color.FromArgb(40, 0, 0, 0)), BorderThickness = new Thickness(0, 1, 0, 0), Child = footer };
        DockPanel.SetDock(footerFrame, Dock.Bottom);
        body.Children.Add(footerFrame);
        body.Children.Add(new ScrollViewer { Name = n + "Scroll", Content = content, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled });
        var dialog = new Window
        {
            Name = n + "Dialog", Title = y3 ? "Year of the Dragon: Random Level Here" : s2 ? "Spyro 2: Random Level Here" : "Random Level", Width = 840, SizeToContent = SizeToContent.Height, CanResize = true, MinHeight = 360,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Content = body
        };
        // No taller than the free part of the screen (the Dock stays clear of Make Level).
        if (ScreenFit.MaxHeightOver(this) is { } tallest) dialog.MaxHeight = tallest;

        expand.Click += async (_, _) =>
        {
            if (preview == null) return;
            var large = new Image { Name = n + "LargeMap", Source = map.Source, Stretch = Stretch.Uniform };
            RenderOptions.SetBitmapInterpolationMode(large, BitmapInterpolationMode.None);
            var legend = new TextBlock { Text = key.Text, TextWrapping = TextWrapping.Wrap };
            var terrain = preview;
            var choices = traces;
            var picker = new ComboBox { Name = n + "Trace", Width = 194, SelectedIndex = -1,
                ItemsSource = new[] { "Route from start…" }.Concat(choices.Select((r, i) => $"{i + 1}   {r.Name}")).ToList() };
            picker.SelectedIndex = 0;
            var routeKey = new TextBlock { Name = n + "TraceKey", VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
            var guide = new DockPanel { IsVisible = choices.Count > 0, LastChildFill = true };
            DockPanel.SetDock(picker, Dock.Left);
            picker.Margin = new Thickness(0, 0, 14, 0);
            guide.Children.Add(picker); guide.Children.Add(routeKey);
            WriteableBitmap? overlay = null;
            void DrawTrace()
            {
                var previous = overlay;
                int index = picker.SelectedIndex - 1;
                if (index < 0)
                {
                    overlay = null;
                    large.Source = map.Source;
                    routeKey.Text = "Pick a destination here or click near a side trip on the map.";
                }
                else
                {
                    var target = choices[index];
                    overlay = MapBitmap(terrain, routes.IsChecked == true, elevation.IsChecked == true,
                        climbLayer.IsChecked == true ? climbs : null, target, markWaterHazards: !hosted);
                    large.Source = overlay;
                    routeKey.Text = "Cyan · Possible route on terrain" +
                        (target.Crossings > 0 ? $"     Dashed · {target.Crossings} gap{(target.Crossings == 1 ? "" : "s")}" : "") +
                        (target.Water ? "     Includes swimming" : "") + "     Objects may change the path.";
                }
                previous?.Dispose();
            }
            picker.SelectionChanged += (_, _) => DrawTrace();
            large.PointerPressed += (_, e) =>
            {
                if (choices.Count == 0 || !e.GetCurrentPoint(large).Properties.IsLeftButtonPressed) return;
                var point = e.GetPosition(large);
                var size = large.Bounds.Size;
                int hit = RandomLevelMap.Pick(terrain, choices, size.Width, size.Height, point.X, point.Y);
                picker.SelectedIndex = hit + 1;
            };
            DrawTrace();
            var layers = new WrapPanel { Orientation = Orientation.Horizontal };
            // Use the same layer controls as the small map. Closing this window
            // keeps the chosen layers and never queues another generation.
            foreach (var source in new[] { routes, climbLayer, elevation })
            {
                var box = new CheckBox { Name = source.Name + "Large", Content = source.Content, IsChecked = source.IsChecked,
                    Margin = new Thickness(0, 0, 20, 0) };
                ToolTip.SetTip(box, ToolTip.GetTip(source));
                box.IsCheckedChanged += (_, _) =>
                {
                    large.Source = null;
                    source.IsChecked = box.IsChecked;
                    DrawTrace();
                    legend.Text = key.Text;
                };
                layers.Children.Add(box);
            }
            var closeMap = NewButton("Back to level");
            closeMap.Name = n + "CloseMap";
            var topBar = new DockPanel();
            DockPanel.SetDock(closeMap, Dock.Right);
            topBar.Children.Add(closeMap);
            topBar.Children.Add(new TextBlock { FontSize = 19, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center,
                Text = $"{RandomLevelTypedName(nameBox.Text, madeUpName) ?? preview.Scene.Name}    ·    Seed {seedBox.Text}" });
            var bar = new StackPanel { Spacing = 6, Margin = new Thickness(14, 10) };
            bar.Children.Add(topBar); bar.Children.Add(layers); bar.Children.Add(guide); bar.Children.Add(legend);
            var panel = new DockPanel();
            DockPanel.SetDock(bar, Dock.Top);
            panel.Children.Add(bar);
            panel.Children.Add(new Border { Background = mapFrame.Background, Child = large, Padding = new Thickness(12) });
            var expanded = new Window { Name = n + "MapDialog", Title = "Level map", Content = panel, Width = 940, Height = 820,
                MinWidth = 420, MinHeight = 320, WindowStartupLocation = WindowStartupLocation.CenterOwner, CanResize = true };
            closeMap.Click += (_, _) => expanded.Close();
            expanded.KeyDown += (_, e) =>
            {
                if (e.Key == Avalonia.Input.Key.Escape) { e.Handled = true; expanded.Close(); }
            };
            await expanded.ShowDialog(dialog);
            large.Source = null;
            overlay?.Dispose();
        };

        // Swimming where the place can have it: not the new level slot, nor a flight level's place (Spyro the Dragon).
        void ShowSwimming()
        {
            if (hosted) return;
            string? why = place.SelectedIndex >= 0 && place.SelectedIndex < places.Count ? RandomLevelNoSwimming(places[place.SelectedIndex].Place) : null;
            bool could = swimming.IsEnabled;
            swimming.IsEnabled = why == null;
            ToolTip.SetTip(swimming, why ?? swimTip);
            ToolTip.SetShowOnDisabled(swimming, true);
            if (why != null) swimming.IsChecked = false;
            else if (!could) swimming.IsChecked = true;
        }
        // A homeworld goes where the game keeps its doorway code: the places that are homeworlds.
        IReadOnlyList<string> Doorways() => what.SelectedIndex == 1 && place.SelectedIndex >= 0 && place.SelectedIndex < places.Count
            ? RandomHomeworldDoorways(places[place.SelectedIndex].Place, places[place.SelectedIndex].World) : [];
        void ShowPlaces()
        {
            bool home = what.SelectedIndex == 1;
            places = home ? [.. allPlaces.Where(p => RandomHomeworldDoorways(p.Place, p.World).Count > 0)] : allPlaces;
            place.ItemsSource = places.Count > 0 ? places.Select(p => p.Label).ToArray() : new[] { "No homeworld is open" };
            place.SelectedIndex = 0;
            place.IsEnabled = places.Count > 0;
            make.Content = home ? "Make Homeworld" : "Make Level";
            heading.Text = home ? "Make a random homeworld" : "Make a random level";
            ShowDoorways();
        }
        void ShowDoorways()
        {
            bool home = what.SelectedIndex == 1;
            var names = Doorways();
            whatNote.IsVisible = home;
            whatNote.Text = !home ? "" : places.Count == 0
                ? "A generated homeworld goes in the place of one of the game's homeworlds or in the homeworld of a world of your own. Open a homeworld first (the level picker), or make a world with Create › New World…, then choose this again."
                : $"Spyro arrives in the first of its parts. {(names.Count == 1 ? "A doorway" : $"{names.Count} doorways")} will stand round the land (a big part holds two or three at its edges, backs to the bank), each with open floor in front to fly back out onto: to {string.Join(", ", names)}.";
            make.IsEnabled = !checkingFit && !rejectedLayout && preview != null && !busy.IsVisible && (!home || places.Count > 0);
        }
        RandomLevelOptions Read()
        {
            long seed = long.Parse(seedBox.Text!.Trim());
            string? name = RandomLevelTypedName(nameBox.Text, madeUpName);
            var recipe = sources.Value;
            return new RandomLevelOptions
            {
                Seed = seed, Style = recipe != null ? null : RandomLevelKinds[Math.Max(0, kind.SelectedIndex)].Style, Kinds = recipe?.PickLook(recipe.Terrain, seed, "kind source") ?? RandomLevelKinds[Math.Max(0, kind.SelectedIndex)].Games,
                Size = (LevelSize)Math.Max(0, size.SelectedIndex),
                Layout = RandomLevelLayouts[Math.Clamp(layout.SelectedIndex, 0, RandomLevelLayouts.Length - 1)].Layout,
                Theme = recipe != null ? null : lookChoices[Math.Clamp(look.SelectedIndex, 0, lookChoices.Count - 1)].Theme,
                Looks = recipe?.PickLook(recipe.Looks, seed, "look source") ?? lookChoices[Math.Clamp(look.SelectedIndex, 0, lookChoices.Count - 1)].Games,
                Difficulty = (LevelDifficulty)Math.Clamp(difficulty.SelectedIndex, 0, 3), Doorways = Doorways().Count,
                DoorwayLooks = Doorways() is { Count: > 0 } leads ? RandomGameSlots.Behind(leads) : null,
                Caves = caves.IsChecked, ChargePaths = charge.IsChecked, SuperchargeTracks = tracks.IsEnabled ? tracks.IsChecked : false, Glides = glides.IsChecked, Hazards = hazards.IsChecked,
                Bridges = bridges.IsChecked, Secrets = secrets.IsChecked, Rivers = rivers.IsChecked, Houses = houses.IsChecked, Walls = walls.IsChecked, Cuts = cuts.IsChecked,
                Liquid = RandomLevelLiquids[Math.Clamp(liquid.SelectedIndex, 0, RandomLevelLiquids.Length - 1)].Liquid,
                Swimming = swimming.IsEnabled ? swimming.IsChecked : false,
                Textures = painted.IsChecked == true && !hosted ? LevelTextureMode.GeneratedPictures : LevelTextureMode.GameTextures,
                Pictures = new Dictionary<SurfaceRole, string>(hosted ? [] : pictures), PaintedSky = paintedSky.IsChecked == true && !hosted,
                Music = hosted ? null : MusicChoice(seed)?.Track, NewSongSounds = hosted ? null : NewSounds(seed),
                Name = string.IsNullOrEmpty(name) ? null : name,
                SceneryGames = recipe?.Objects,
                SceneryFrom = recipe != null ? SceneryFrom.AllGames : sceneryChoices[Math.Clamp(scenery.SelectedIndex, 0, sceneryChoices.Length - 1)].From,
                TextureMix = RandomLevelTextureMixes[Math.Clamp(textureMix.SelectedIndex, 0, RandomLevelTextureMixes.Length - 1)].Mix,
                Paths = RandomLevelPathChoices[Math.Clamp(paths.SelectedIndex, 0, RandomLevelPathChoices.Length - 1)].Paths,
                Places = ChosenPlaces(fromGames),
            };
        }
        bool opened = false;
        void InvalidatePreview(string message)
        {
            preview = null; previewOptions = null;
            checkedPreview = null; checkedName = null;
            rejectedLayout = false;
            fitMessage.IsVisible = trySeed.IsVisible = false;
            ShowMap();
            summary.IsVisible = true;
            details.IsVisible = overview.IsVisible = false;
            summary.Text = message;
            make.IsEnabled = false;
        }
        async Task Preview(bool debounce = true)
        {
            if (!opened) return;
            running?.Cancel();
            using var cancelSource = running = new CancellationTokenSource();
            try
            {
                if (!long.TryParse(seedBox.Text?.Trim(), out _))
                {
                    InvalidatePreview("Enter a whole number for the seed or choose New Seed.");
                    return;
                }
                var options = Read() with { Name = null };
                // Name, collectible counts and enemy choices do not change the terrain.
                if (debounce && preview != null && SamePreview(previewOptions, options))
                {
                    ShowPreviewSummary();
                    return;
                }
                busy.IsVisible = true;
                InvalidatePreview("Making a level…");
                if (debounce) await Task.Delay(325, cancelSource.Token);
                var catalog = _retailCatalog;
                var lookSource = RandomLevelLookSource();
                // The games' own trees and rocks (read from the discs the first time); Spyro 2's need carrier slots for
                // their pictures, in the folder the level will have, so the preview can be the level itself.
                var library = await RandomLevelSceneryAsync(new Progress<string>(_ => { if (running == cancelSource && !cancelSource.IsCancellationRequested) summary.Text = "Reading the games' own buildings, trees and rocks from your discs (only the first time)…"; }));
                if (cancelSource.IsCancellationRequested) return;
                // Spyro 2's looks, measured from the Spyro 2 disc the first time; their pictures ride in carrier slots too.
                var looks = UsesCrossGameLooks(options)
                    ? await RandomLevelLooksAsync(new Progress<string>(m => { if (running == cancelSource && !cancelSource.IsCancellationRequested) summary.Text = m + " (from your disc, only the first time)"; }))
                    : null;
                if (cancelSource.IsCancellationRequested) return;
                // Spyro 2: the new ground as Create › Random Level Here makes it (its pictures are brought in by the compiler).
                var carriers = !hosted && (NeedsSpyro2Pictures(options, library) || looks is { Spyro2.Count: > 0 } or { Yotd.Count: > 0 }) ? await RandomLevelCarriersAsync(RandomLevelPictureFolder(options.Seed)) : null;
                if (cancelSource.IsCancellationRequested) return;
                var result = await Task.Run(() => spyro2 != null
                    ? RandomLevelGenerator.Generate(Spyro2GroundOptions(options, spyro2, grounds).Options, catalog, compile: false, token: cancelSource.Token, source: lookSource, scenery: library, looks: looks)
                    : yotd != null
                    ? RandomLevelGenerator.Generate(YotdGroundOptions(options, yotd.Level, grounds).Options, catalog, compile: false, token: cancelSource.Token, source: lookSource, scenery: library, looks: looks)
                    : RandomLevelGenerator.Generate(options with { Textures = LevelTextureMode.GameTextures, Pictures = new Dictionary<SurfaceRole, string>() }, catalog, carriers, token: cancelSource.Token, source: lookSource, scenery: library, looks: looks), cancelSource.Token);
                if (cancelSource.IsCancellationRequested) return;
                var potential = await Task.Run(() => RandomLevelMap.Survey(result.Scene), cancelSource.Token);
                if (cancelSource.IsCancellationRequested) return;
                (climbs, traces) = potential;
                string? typed = RandomLevelTypedName(nameBox.Text, madeUpName);
                preview = result; previewOptions = options;
                if (!checkingFit) RecordSeed(options.Seed);
                ShowMap();
                madeUpName = result.Scene.Name;
                if (typed == null) nameBox.Text = madeUpName;
                ShowPreviewSummary();
            }
            catch (OperationCanceledException) { }
            catch (Exception e) when (e is InvalidDataException or InvalidOperationException or ArgumentException or IOException or UnauthorizedAccessException)
            {
                if (running == cancelSource && !cancelSource.IsCancellationRequested)
                    InvalidatePreview("Could not build this preview. " + e.Message + " Change the settings or try another seed.");
            }
            finally
            {
                if (running == cancelSource)
                {
                    running = null;
                    busy.IsVisible = false;
                    make.IsEnabled = !checkingFit && !rejectedLayout && preview != null && places.Count > 0;
                }
            }
        }
        // The plan described under the name the level will have: the one typed in the box, else the seed's own.
        void ShowPreviewSummary()
        {
            if (preview == null) return;
            var named = preview.Named(RandomLevelTypedName(nameBox.Text, madeUpName));
            var report = named.Report;
            bool warning = report.Unreached + report.NoWayBack > 0 || named.Doorways.Count < previewOptions!.Doorways ||
                report.Notes.Any(t => t.Contains("no verified way", StringComparison.Ordinal));
            string status = warning ? "Check the route before building." : "The floor check found routes out and back.";
            if (rejectedLayout) status = $"Change the layout or choose Find a Fit for {yotd!.Level.Name}.";
            else if (ReferenceEquals(checkedPreview, preview)) status = $"{yotd!.Level.Name} entrances, missions and return routes checked.";
            if (previewOptions!.Textures != LevelTextureMode.GameTextures || previewOptions.Pictures.Count != 0)
                status += " Preview uses game textures. Custom art is applied when you build.";
            string type = report.Style switch { LevelStyle.SkyIslands => "Sky islands", LevelStyle.TempleTown => "Temple town", _ => report.Style.ToString() };
            overview.Text = $"{type} · {report.Layout} · {report.Areas} areas · {report.Difficulty}\n{status}";
            overview.IsVisible = details.IsVisible = true;
            summary.IsVisible = warning || details.IsChecked == true;
            if (warning) details.IsChecked = true;
            summary.Text = named.Report.Summary + (named.Report.Notes.Count > 0 ? "\n" + string.Join("\n", named.Report.Notes.Take(3)) : "");
        }
        // A brand-new song's sounds (null: another song was chosen).
        Spyro.Editor.Core.Music.NewSongs.NewSongGame? NewSounds(long seed) => MusicChoice(seed)?.NewSong == true ? NewSongGames(sources.Value) : null;
        RandomMusicRow? MusicChoice(long seed)
        {
            if (sources.Value is not { } recipe) return ChosenRandomLevelMusic(music);
            var rows = musicRows;
            if (recipe.NewSongs && rows.FirstOrDefault(r => r.NewSong && r.Unavailable == null) is { } brandNew) return brandNew;
            SceneryGame? Game(RandomMusicRow r) => r.Spyro2Song != null ? SceneryGame.Spyro2 :
                r.Track is not int t ? null : MusicTrackCatalog.IsSpyro2(t) ? SceneryGame.Spyro2 :
                MusicTrackCatalog.IsYearOfTheDragon(t) ? SceneryGame.YearOfTheDragon :
                MusicTrackCatalog.FindAny(t)?.Game == MusicTrackCatalog.SpyroTheDragon ? SceneryGame.SpyroTheDragon : null;
            var groups = rows.Where(r => !r.Heading && r.Unavailable == null && Game(r) is { } game && recipe.Includes(recipe.Music, game))
                .GroupBy(Game).ToList();
            var random = new LevelRandom(seed).Aside("soundtrack");
            return groups.Count > 0 ? random.Pick(random.Pick(groups).ToList()) : null;
        }
        sources.Changed += async () => await Preview();
        foreach (var choice in new[] { kind, look, layout, size, difficulty, liquid, paths, scenery, fromGames, textureMix, music })
            choice.SelectionChanged += async (_, _) => await Preview();
        foreach (var feature in new Avalonia.Controls.Primitives.ToggleButton[]
                 { caves, charge, tracks, glides, hazards, bridges, secrets, rivers, houses, walls, cuts, swimming, painted, paintedSky })
            feature.IsCheckedChanged += async (_, _) => await Preview();
        bool settingSeed = false;
        seedBox.TextChanging += async (_, _) =>
        {
            if (settingSeed) return;
            SeedButtons();
            await Preview();
        };
        async Task SetSeed(long seed)
        {
            settingSeed = true;
            try { seedBox.Text = seed.ToString(); }
            finally { settingSeed = false; }
            SeedButtons();
            await Preview(false);
        }
        back.Click += async (_, _) =>
        {
            if (Unpreviewed()) await SetSeed(history[atSeed]);
            else if (atSeed > 0) await SetSeed(history[--atSeed]);
        };
        forward.Click += async (_, _) => { if (atSeed + 1 < history.Count) await SetSeed(history[++atSeed]); };
        nameBox.TextChanged += (_, _) => ShowPreviewSummary();
        bool OwnLevel() => place.SelectedIndex >= 0 && place.SelectedIndex < places.Count && places[place.SelectedIndex].Place is RandomLevelPlace.NewLevel or RandomLevelPlace.World;
        if (!hosted) ShowMusic(OwnLevel());
        ShowSwimming();
        what.SelectionChanged += async (_, _) => { ShowPlaces(); ShowSwimming(); if (!hosted) ShowMusic(OwnLevel()); await Preview(true); };
        place.SelectionChanged += async (_, _) =>
        {
            if (!hosted) ShowMusic(OwnLevel());
            bool swam = swimming.IsChecked != false;
            ShowSwimming();
            // Swimming taken away by the place (or given back): the level is made again.
            if (swam != (swimming.IsChecked != false) && what.SelectedIndex != 1) { await Preview(true); return; }
            if (what.SelectedIndex != 1) return;
            ShowDoorways();
            // Another homeworld, another number of doorways: the level is laid out again for them.
            if (previewOptions is { } shown && shown.Doorways != Doorways().Count) await Preview(true);
        };
        if (homeworld) ShowPlaces();
        generate.Click += async (_, _) => await SetSeed(rnd.NextInt64(1, 999_999_999));
        again.Click += async (_, _) => await Preview(false);
        ownPictures.Click += async (_, _) =>
        {
            await ShowRandomLevelPicturesAsync(dialog, pictures);
            await Preview();
            ownNote.Text = pictures.Count == 0 ? "None chosen: every surface follows the choice above." : $"Your pictures for: {string.Join(", ", PictureRoles.Where(r => pictures.ContainsKey(r.Role)).Select(r => r.Label))}.";
        };
        bool accepted = false;
        cancel.Click += (_, _) => dialog.Close();
        // A checked result belongs to this dialog, this map and this name.
        // The caller holds the detached native build until Make Level accepts it.
        async Task<bool> CheckLayout(bool search)
        {
            if (checkingFit || !opened || preview == null || !long.TryParse(seedBox.Text?.Trim(), out long seed) ||
                !SamePreview(previewOptions, Read())) return false;
            if (yotd?.CheckLayout is not { } check) return !search;
            if (!search && ReferenceEquals(checkedPreview, preview) && checkedName == preview.Named(Read().Name).Scene.Name) return true;
            checkingFit = true;
            var inputs = footer.Children.Where(c => c != actions && c != fitMessage && c.IsEnabled).ToList();
            foreach (var c in inputs) c.IsEnabled = false;
            content.IsEnabled = make.IsEnabled = trySeed.IsVisible = false;
            int limit = search ? fitAttempts : 1;
            try
            {
                for (int i = 1; i <= limit && opened; i++)
                {
                    if (search)
                    {
                        seed = seed == long.MaxValue ? 1 : seed + 1;
                        await SetSeed(seed);
                        if (!opened || preview == null || previewOptions?.Seed != seed) return false;
                    }
                    var candidate = preview;
                    var named = candidate.Named(Read().Name);
                    fitMessage.IsVisible = true;
                    fitMessage.Text = search ? $"Checking seed {seed} for {yotd.Level.Name}  ·  {i} of {limit}"
                        : $"Checking {yotd.Level.Name} entrances, missions and return routes…";
                    try
                    {
                        await Task.Run(() => check(named, seed));
                    }
                    catch (Exception e) when (e is InvalidDataException or IOException or InvalidOperationException or ArgumentException or UnauthorizedAccessException)
                    {
                        if (!opened || !ReferenceEquals(preview, candidate)) return false;
                        if (e is InvalidDataException && i < limit) continue;
                        rejectedLayout = e is InvalidDataException;
                        trySeed.IsVisible = rejectedLayout;
                        fitMessage.Text = search && rejectedLayout
                            ? $"No fit in {limit} tries. Seed {seed} failed. {e.Message}"
                            : $"Seed {seed} could not be used. {e.Message}";
                        ShowPreviewSummary();
                        return false;
                    }
                    if (!opened || !ReferenceEquals(preview, candidate) || !SamePreview(previewOptions, Read())) return false;
                    checkedPreview = candidate;
                    checkedName = named.Scene.Name;
                    rejectedLayout = false;
                    fitMessage.Text = $"Seed {seed} fits {yotd.Level.Name}. Review the map, then choose Make Level.";
                    ShowPreviewSummary();
                    return true;
                }
                return false;
            }
            finally
            {
                checkingFit = false;
                if (opened)
                {
                    if (search && previewOptions != null) RecordSeed(previewOptions.Seed);
                    foreach (var c in inputs) c.IsEnabled = true;
                    content.IsEnabled = true;
                    make.IsEnabled = !rejectedLayout && preview != null && !busy.IsVisible && places.Count > 0;
                }
            }
        }
        trySeed.Click += async (_, _) => { if (trySeed.IsVisible) await CheckLayout(true); };
        make.Click += async (_, _) =>
        {
            if (!make.IsEnabled || !await CheckLayout(false) || !opened) return;
            accepted = true;
            dialog.Close();
        };
        dialog.Opened += async (_, _) => { opened = true; await Preview(false); };
        dialog.Closed += (_, _) =>
        {
            opened = false;
            running?.Cancel();
            var old = map.Source as WriteableBitmap;
            map.Source = null;
            old?.Dispose();
        };
        await dialog.ShowDialog(this);
        if (!accepted || place.SelectedIndex < 0 || place.SelectedIndex >= places.Count) return (null, null);
        var chosen = places[place.SelectedIndex];
        var final = Read();
        // The preview was made with the game's textures; it is the level itself when nothing but the name changed.
        bool same = preview != null && final.Textures == LevelTextureMode.GameTextures && final.Pictures.Count == 0 &&
            SamePreview(previewOptions, final);
        // (A typed name is the level's name everywhere: its scene and the plan's description, which starts with it.)
        if (same) preview = preview!.Named(final.Name);
        var selectedSources = sources.Value;
        int? Reward(SceneryGame game, ComboBox? count) => selectedSources == null
            ? count?.IsEnabled == true ? CountValue(count) : null
            : selectedSources.Includes(selectedSources.Collectibles, game) ? CountValue(count) ?? 1 : 0;
        return (new RandomLevelChoice(final, chosen.Place, chosen.World, fill.IsChecked == true)
        {
            Spyro2Objects = objects.SelectedIndex == 1 ? Spyro2ObjectsOnNewGround.ClearAll : Spyro2ObjectsOnNewGround.KeepStanding,
            Spyro2OwnSky = ownSky.IsChecked == true,
            Sources = selectedSources,
            Spyro2Song = s2 ? MusicChoice(final.Seed)?.Spyro2Song : null,
            Spyro1Song = s2 ? MusicChoice(final.Seed)?.Track : null,
            NewSongSounds = hosted ? NewSounds(final.Seed) : null,
            YotdAllGames = y3 && (selectedSources != null || objects.SelectedIndex == 1),
            FlyIn = (s2 || y3) && flyIn.IsEnabled && flyIn.IsChecked == true,
            Treasure = treasureCount?.IsEnabled == true && treasureCount.Value is { } treasure ? (int)treasure : null,
            MixObjects = selectedSources != null ? true : objectMix.IsEnabled && !y3 && objectMix.SelectedIndex > 0 ? objectMix.SelectedIndex >= 2 : null,
            MixYotdObjects = selectedSources?.Uses(SceneryGame.YearOfTheDragon) ?? objectMix.IsEnabled && !y3 && objectMix.SelectedIndex == 3,
            GemSource = selectedSources != null ? selectedSources.GemChoice() : gemSource.IsEnabled ? (RandomGemSource)Math.Max(0, gemSource.SelectedIndex) : RandomGemSource.MatchObjects,
            Dragons = hosted ? Reward(SceneryGame.SpyroTheDragon, dragonCount) : CountValue(dragonCount),
            Orbs = s2 ? null : Reward(SceneryGame.Spyro2, orbCount),
            Eggs = y3 ? null : Reward(SceneryGame.YearOfTheDragon, eggCount),
        }, same ? preview : null);
    }

    /// <summary>The name typed in the Random Level window's name box, or null when the box is empty or still shows the name
    /// the seed made (<paramref name="madeUp"/>): that one belongs to the seed shown, and a level made from another seed is
    /// named by its own.</summary>
    internal static string? RandomLevelTypedName(string? box, string? madeUp)
    {
        string name = (box ?? "").Trim().ToUpperInvariant();
        return name.Length == 0 || name == madeUp ? null : name;
    }

    /// <summary>Reads a look's level from the project's level cache (the untouched original terrain), so the generator
    /// can stand that level's own towers, trees and rocks in the new level. Called off the UI thread; a level that
    /// cannot be read gives none, and the level is made without them.</summary>
    private Func<string, LevelPropSource?> RandomLevelLookSource()
    {
        var paths = LevelThemes.All.ToDictionary(t => t.Key, t => FindCachedTerrainOverlayPath(t.Key), StringComparer.OrdinalIgnoreCase);
        return key =>
        {
            if (!paths.TryGetValue(key, out string? path) || string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return null;
            lock (_randomLevelLookSources)
            {
                if (_randomLevelLookSources.TryGetValue(path, out var known)) return known;
                LevelPropSource? read = null;
                try
                {
                    if (GeometryCacheHealth.InspectOverlay(key, path)?.BlocksLoading != true)
                        read = LevelPropSource.FromGeometry(key, GeometryOverlayLoader.LoadFirstCandidate(path));
                }
                catch (Exception e) when (e is IOException or InvalidDataException or System.Text.Json.JsonException or UnauthorizedAccessException) { }
                return _randomLevelLookSources[path] = read;
            }
        };
    }
    private readonly Dictionary<string, LevelPropSource?> _randomLevelLookSources = new(StringComparer.OrdinalIgnoreCase);

    // Compare all inputs, including future terrain options, except the cosmetic name.
    private static bool SamePreview(RandomLevelOptions? preview, RandomLevelOptions options) =>
        preview != null && preview.Pictures.Count == options.Pictures.Count &&
        preview.Pictures.All(p => options.Pictures.TryGetValue(p.Key, out var v) && v == p.Value) &&
        preview with { Name = options.Name, Pictures = options.Pictures } == options;

    private static WriteableBitmap MapBitmap(RandomLevelResult r, bool details, bool elevation, IReadOnlyList<Vector3f[]>? climbs, RandomLevelMap.Route? trace = null, bool markWaterHazards = false)
    {
        var pixels = RandomLevelMap.Annotate(r, details, elevation, climbs, trace, markWaterHazards);
        var bitmap = new WriteableBitmap(new PixelSize(r.MapWidth, r.MapHeight), new Vector(96, 96), PixelFormats.Rgba8888, AlphaFormat.Unpremul);
        using var locked = bitmap.Lock();
        byte[] row = new byte[r.MapWidth * 4];
        for (int y = 0; y < r.MapHeight; y++)
        {
            for (int x = 0; x < r.MapWidth; x++)
            {
                var p = pixels[y * r.MapWidth + x];
                row[x * 4] = p.R; row[x * 4 + 1] = p.G; row[x * 4 + 2] = p.B; row[x * 4 + 3] = 255;
            }
            Marshal.Copy(row, 0, locked.Address + y * locked.RowBytes, row.Length);
        }
        return bitmap;
    }

    /// <summary>The user's own pictures, by the surfaces they go on.</summary>
    private async Task ShowRandomLevelPicturesAsync(Window owner, Dictionary<SurfaceRole, string> pictures)
    {
        var list = new StackPanel { Spacing = 6 };
        var dialog = new Window
        {
            Name = "RandomLevelPicturesDialog", Title = "Your Pictures", Width = 520, SizeToContent = SizeToContent.Height, CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
        void Fill()
        {
            list.Children.Clear();
            foreach (var (role, label) in PictureRoles)
            {
                var row = new Grid { ColumnDefinitions = new ColumnDefinitions("170,*,Auto,Auto") };
                row.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center });
                var file = new TextBlock { Text = pictures.TryGetValue(role, out var p) ? Path.GetFileName(p) : "(the level's own)", VerticalAlignment = VerticalAlignment.Center, Opacity = 0.8, TextTrimming = TextTrimming.CharacterEllipsis };
                Grid.SetColumn(file, 1); row.Children.Add(file);
                var choose = NewButton("Choose…"); choose.Name = $"RandomLevelPicture{role}"; Grid.SetColumn(choose, 2); row.Children.Add(choose);
                var clear = NewButton("Clear"); clear.IsEnabled = pictures.ContainsKey(role); Grid.SetColumn(clear, 3); row.Children.Add(clear);
                choose.Click += async (_, _) =>
                {
                    var files = await dialog.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
                    {
                        Title = $"A picture for {label.ToLowerInvariant()} (PNG, JPEG, WebP or BMP)", AllowMultiple = false,
                        FileTypeFilter = [new FilePickerFileType("Pictures") { Patterns = ["*.png", "*.jpg", "*.jpeg", "*.webp", "*.bmp"] }]
                    });
                    if (files.FirstOrDefault()?.Path.LocalPath is { } path) { pictures[role] = path; Fill(); }
                };
                clear.Click += (_, _) => { pictures.Remove(role); Fill(); };
                list.Children.Add(row);
            }
        }
        Fill();
        var content = new StackPanel { Margin = new Thickness(22), Spacing = 10 };
        content.Children.Add(new TextBlock { Text = "Your own pictures", FontSize = 18, FontWeight = FontWeight.SemiBold });
        content.Children.Add(new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            Text = "Choose a picture for any surface. It is shrunk to the game's 64 × 64 texture size and shown on every face of that kind; " +
                   "the rest keep the textures chosen in the main window. Pictures that repeat seamlessly edge to edge look best."
        });
        content.Children.Add(new ScrollViewer { Content = list, MaxHeight = 460 });
        var done = NewButton("Done"); done.Name = "RandomLevelPicturesDone"; done.HorizontalAlignment = HorizontalAlignment.Right;
        StyleModernPrimaryButton(done, ModernBlue, 100);
        done.Click += (_, _) => dialog.Close();
        content.Children.Add(done);
        dialog.Content = content;
        await dialog.ShowDialog(owner);
    }

    /// <summary>Makes the chosen level (pictures written into the project, textures checked against the built level's
    /// texture memory with fewer textures when they do not fit) and puts it where it was asked. Returns the level made
    /// (null: it stopped, the status line says why). <paramref name="quiet"/>: no window afterwards (Create › Random
    /// Game… makes level after level).</summary>
    private async Task<RandomLevelResult?> MakeRandomLevelAsync(RandomLevelChoice choice, RandomLevelResult? preview, bool quiet = false)
    {
        string root = _workspace.RootPath;
        var options = choice.Options;
        var slot = _currentLevel;
        if (options.Doorways > 0)
        {
            // A homeworld: as many doorways as the place's homeworld has levels to lead to.
            int doorways = RandomHomeworldDoorways(choice.Place, choice.WorldLevelId).Count;
            if (doorways == 0)
            {
                _statusText.Text = "A generated homeworld goes in the place of one of the game's homeworlds or in the homeworld of a world of your own: open a homeworld (or your world's homeworld) and choose Random Homeworld again.";
                return null;
            }
            if (doorways != options.Doorways) { options = options with { Doorways = doorways }; preview = null; }
        }
        _startBlankBusy = true;
        try
        {
            _statusText.Text = "Making the random level…";
            string folder = RandomLevelPictureFolder(options.Seed);
            var library = await RandomLevelSceneryAsync(new Progress<string>(_ => _statusText.Text = "Reading the games' own buildings, trees and rocks from your discs (only the first time)…"));
            bool needPictures = options.Textures == LevelTextureMode.GeneratedPictures || options.Pictures.Count > 0;
            PictureCarriers? carriers = null;
            string disc = ResolveUniversalSourceDisc();
            if (needPictures)
            {
                if (string.IsNullOrEmpty(disc) || !File.Exists(disc))
                { _statusText.Text = "Pictures need your original Spyro the Dragon disc (Open Game…). Choose the game's own textures, or open the disc first."; return null; }
                Directory.CreateDirectory(folder);
                // The user's pictures, read with the app's image support and written into the project at the game's size.
                var own = new Dictionary<SurfaceRole, string>();
                foreach (var (role, path) in options.Pictures)
                {
                    var image = DecodeSkyPicture(await File.ReadAllBytesAsync(path), 512);
                    string target = Path.Combine(folder, $"mine-{role.ToString().ToLowerInvariant()}.png");
                    await TerrainTexturePngWriter.WriteRgbaAsync(target, 64, 64, Resize64(image));
                    own[role] = target;
                }
                options = options with { Pictures = own };
                _statusText.Text = "Finding the game's texture slots that can carry pictures (the first time takes a moment)…";
                carriers = await RandomLevelCarriersAsync(folder);
            }
            var looks = UsesCrossGameLooks(options)
                ? await RandomLevelLooksAsync(new Progress<string>(m => _statusText.Text = m + " (from your disc, only the first time)"))
                : null;
            if (carriers == null && (NeedsSpyro2Pictures(options, library) || looks is { Spyro2.Count: > 0 } or { Yotd.Count: > 0 }) && await RandomLevelCarriersAsync(folder) is { } slots)
            {
                // Spyro 2's trees and a Spyro 2 look's textures ride in the game's carrier slots, with their pictures in
                // the level's folder.
                Directory.CreateDirectory(folder);
                carriers = slots;
            }
            string? replaced = choice.Place == RandomLevelPlace.OpenLevel ? _freshSceneDocument?.TargetBinding?.LevelKey ?? slot?.Key : null;
            var lookSource = RandomLevelLookSource();
            RandomLevelResult result = preview ?? await Task.Run(() => RandomLevelGenerator.Generate(options, _retailCatalog, carriers, source: lookSource, scenery: library, looks: looks));
            // Fewer textures when they do not fit the built level's texture memory.
            if (!string.IsNullOrEmpty(disc) && File.Exists(disc))
            {
                _statusText.Text = "Checking the level's textures fit the game's texture memory…";
                for (int budget = result.Materials.Count; ; )
                {
                    string? problem = await RandomLevelTextureCheck.CheckAsync(disc, _retailCatalog, result.Materials, replaced);
                    if (problem == null) break;
                    budget = Math.Min(budget, result.Materials.Count) - 3;
                    if (budget < 5) { _statusText.Text = "The level's textures do not fit the game's texture memory: " + problem; return null; }
                    int b = budget;
                    result = await Task.Run(() => RandomLevelGenerator.Generate(options, _retailCatalog, carriers, b, source: lookSource, scenery: library, looks: looks));
                }
            }
            foreach (var p in result.Pictures)
            {
                if (Path.GetDirectoryName(p.Path) is { Length: > 0 } dir) Directory.CreateDirectory(dir);
                await TerrainTexturePngWriter.WriteRgbaAsync(p.Path, 64, 64, p.Pixels);
            }
            if (_workspace.RootPath != root) return null;
            LastRandomLevelForTesting = result;
            LastRandomLevelInputsForTesting = (library, carriers, looks);
            var scene = result.Scene;
            string where, doors = "";
            switch (choice.Place)
            {
                case RandomLevelPlace.OpenLevel:
                {
                    if (slot == null || _currentLevel != slot) return null;
                    var binding = await StartBlankBindingAsync(slot);
                    string slotName = _retailCatalog.FindByKey(binding?.LevelKey ?? "")?.DisplayName ?? slot.DisplayName;
                    var blank = await StartBlankConfirmedAsync(slot, starter: false);
                    if (blank == null) return null;
                    if (blank.Ledger.Entries.Count > 0 && await FreeRetiredSaveRowsConfirmedAsync() > 0) blank = CaptureFreshScene();
                    (var placed, doors) = WithHomeworldDoorways(Placed(blank, scene), result);
                    ApplyFreshScene(placed);
                    if (!await SaveFreshSceneAsync()) return null;
                    where = $"in {slotName}{(slotName.EndsWith('s') ? "'" : "'s")} place (☰ › Restore Before Clear… brings {slotName} back)";
                    break;
                }
                case RandomLevelPlace.NewLevel:
                {
                    string existing = SceneDocumentStore.PathForTarget(root, "authored65");
                    if (File.Exists(existing))
                    {
                        string backups = Path.Combine(root, "backups"); Directory.CreateDirectory(backups);
                        File.Copy(existing, Path.Combine(backups, $"created-level-{DateTime.Now:yyyyMMdd-HHmmss}.scene.json"), overwrite: false);
                    }
                    ApplyFreshScene(scene with { TargetBinding = null, WorldLevelId = null });
                    if (!await SaveFreshSceneAsync()) return null;
                    where = "as the project's new level (Create BIN starts New Game in it)";
                    break;
                }
                default:
                {
                    string path = SceneDocumentStore.PathForTarget(root, NewWorldDocument.KeyFor(choice.WorldLevelId));
                    if (File.Exists(path))
                    {
                        string backups = Path.Combine(root, "backups"); Directory.CreateDirectory(backups);
                        File.Copy(path, Path.Combine(backups, $"world-level-{choice.WorldLevelId}-{DateTime.Now:yyyyMMdd-HHmmss}.scene.json"), overwrite: false);
                    }
                    (var placed, doors) = WithHomeworldDoorways(scene with { TargetBinding = null, WorldLevelId = choice.WorldLevelId }, result);
                    await placed.SaveAsync(path);
                    // A homeworld made in your world's place names the world (a world is called by its homeworld's name).
                    string renamed = "";
                    if (choice.WorldLevelId == NewWorldDocument.Homeworld && NewWorldDocument.Read(root) is { } world && world.NamedAfter(placed.Name) is var named && named != world)
                    {
                        await named.SaveAsync(root);
                        renamed = $"; your world is called {named.Name} now, after it (it was {world.Name}; renaming the homeworld renames the world)";
                    }
                    await OpenWorldLevelAsync(choice.WorldLevelId);
                    where = "in your world (the earlier version is in backups)" + renamed;
                    break;
                }
            }
            ApplyEditorExperienceForCurrentLevel(_modernTerrainWorkspaceTab);
            // Objects › Random objects starts on the level this one was made in the style of.
            // (A look of Year of the Dragon, or a mix with one, starts on all three games' objects.)
            bool yotdLook = result.Report.LookGame == SceneryGame.YearOfTheDragon || RandomLevelLooks.IsMixKey(result.Report.Theme) && RandomLevelLooks.NeedsYotd(result.Report.Theme, null);
            RefreshRandomObjectsCard(result.Report.ObjectsLevel, options.Difficulty, result.Report.LookGame == SceneryGame.Spyro2 || RandomLevelLooks.IsMixKey(result.Report.Theme), yotdLook);
            string filled = "";
            if (choice.FillIn)
            {
                // The way out, dragons, enemies, chests and gems, placed at random in that level's manner
                // (Objects › Random objects places them again another way).
                _startBlankBusy = false;
                // A level in a look of Spyro 2 (or a mix of both games) is filled with both games' objects.
                bool both = result.Report.LookGame == SceneryGame.Spyro2 || RandomLevelLooks.IsMixKey(result.Report.Theme);
                if (ReadRandomObjectsChoice() is { } objects)
                    await RandomizeObjectsAsync(objects with
                    {
                        LevelKey = result.Report.ObjectsLevel, EnemyLevelKey = result.Report.ObjectsLevel, EnemyClass = 0,
                        BothGames = choice.MixObjects ?? (objects.BothGames || both || yotdLook),
                        Yotd = choice.MixObjects.HasValue ? choice.MixYotdObjects : objects.Yotd || yotdLook, Seed = options.Seed,
                        Sources = choice.Sources, Treasure = choice.Treasure ?? objects.Treasure, DragonCount = choice.Dragons, GemSource = choice.GemSource,
                        Dragons = choice.Dragons is { } dragons ? dragons != 0 : objects.Dragons,
                        Orbs = choice.Orbs ?? objects.Orbs, YotdEggs = choice.Eggs ?? objects.YotdEggs,
                        Enemies = choice.Treasure is { } wanted && objects.Enemies > 0 ? RandomObjectsEnemies(options.Difficulty, wanted) : objects.Enemies,
                    });
                filled = " " + (_statusText.Text ?? "");
                _startBlankBusy = true;
                if (_freshSceneDocument != null) await SaveFreshSceneAsync();
            }
            if (doors.Length > 0) { _doorwaysSignature = ""; RefreshDoorwaysCard(); }
            _statusText.Text = $"{scene.Name} is made {where}. " + (doors.Length > 0 ? doors + " " : "") + (choice.FillIn ? "" : "Objects › Random objects fills it for you, or add objects and enemies with Add Object; then Create BIN.") + filled +
                (quiet || choice.Place is not (RandomLevelPlace.OpenLevel) ? "" : ProjectLogicWarning());
            if (RandomLevelChoiceForTesting == null && !quiet)
                await ShowRandomLevelReadyAsync(scene.Name, result.Report.Summary + (doors.Length > 0 ? "\n" + doors + " Links › Doorways moves, turns and reshapes them; their frames are ordinary tiles you can repaint." : ""), where, choice.FillIn,
                    doors.Length > 0 ? null : choice.Place switch { RandomLevelPlace.NewLevel => 65, RandomLevelPlace.World => choice.WorldLevelId, _ => _currentLevel?.LevelId });
            return result;
        }
        catch (Exception e) when (e is IOException or InvalidDataException or ArgumentException or UnauthorizedAccessException or InvalidOperationException or System.Text.Json.JsonException)
        { _statusText.Text = "The random level could not be made: " + e.Message; return null; }
        finally { _startBlankBusy = false; RefreshCurrentLevelDetails(); }
    }

    /// <summary>The generated level in an emptied level's place: its own faces (and the faces Spyro feels but does not see:
    /// a swum sea's deep floor and outer wall), start, sky, music, name, gem places and swimming, the emptied level's save
    /// rows and binding kept.</summary>
    internal static SceneDocument Placed(SceneDocument blank, SceneDocument level) => blank with
    {
        Name = level.Name, Surfaces = level.Surfaces, Spawn = level.Spawn, Heading = level.Heading, SkyColor = level.SkyColor,
        SkySourceWadEntry = level.SkySourceWadEntry, CustomSky = level.CustomSky, SkyBelow = level.SkyBelow, SeaBelow = level.SeaBelow, Ways = level.Ways, Design = level.Design, MusicTrack = level.MusicTrack, GemSpots = level.GemSpots,
        FarMeshes = null, CollisionFaces = level.CollisionFaces, Portals = null, Swimming = level.Swimming,
    };

    /// <summary>Why a random level made in this place cannot swim (null: it can): Spyro the Dragon's swimming goes in a
    /// level that takes one of the game's ground levels' places or a level of your new world.</summary>
    private string? RandomLevelNoSwimming(RandomLevelPlace place)
    {
        switch (place)
        {
            case RandomLevelPlace.NewLevel:
                return "Swimming can't be used when the level goes into your project's New Level. To use it, change \"Put it\" at the bottom of this window to \"In place of …\" (the level you have open) or to one of your own world's levels.";
            case RandomLevelPlace.OpenLevel:
                int id = _freshSceneDocument?.TargetBinding?.LevelId ?? _currentLevel?.LevelId ?? 0;
                return id is >= 10 and <= 64 && id % 10 == 5 ? "Swimming can't be used in place of a flight level, because Spyro flies the whole time there. Open one of the game's ordinary levels first." : null;
            default: return null;
        }
    }

    /// <summary>Why a Spyro 2 level's new ground can't swim: its swimming moves come with levels made with swimming water.</summary>
    internal static string Spyro2NoSwimming(string level) =>
        $"Spyro can't swim in {level}. In Spyro 2, Spyro can only swim in levels that already have swimming water: Idol Springs, Aquaria Towers, Sunny Beach and Mystic Marsh (his swimming moves are stored with those levels). Open one of those to make a level with swimming.";

    /// <summary>A picture shrunk (box average) to the game's 64 x 64 texture size.</summary>
    private static Rgba32[] Resize64(Spyro.Editor.Core.Sky.SkyImage image)
    {
        var px = new Rgba32[64 * 64];
        for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                int x0 = x * image.Width / 64, x1 = Math.Max(x0 + 1, (x + 1) * image.Width / 64), y0 = y * image.Height / 64, y1 = Math.Max(y0 + 1, (y + 1) * image.Height / 64);
                long r = 0, g = 0, b = 0, n = 0;
                for (int yy = y0; yy < y1; yy++) for (int xx = x0; xx < x1; xx++) { var p = image.Pixels[yy * image.Width + xx]; r += p.R; g += p.G; b += p.B; n++; }
                px[y * 64 + x] = new((byte)(r / n), (byte)(g / n), (byte)(b / n), 255);
            }
        return px;
    }

    private async Task ShowRandomLevelReadyAsync(string name, string summary, string where, bool filled, int? levelId = null)
    {
        var content = new StackPanel { Margin = new Thickness(22), Spacing = 12 };
        content.Children.Add(new TextBlock { Text = $"{name} is ready to build on", FontSize = 20, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap });
        content.Children.Add(new TextBlock { Name = "RandomLevelReadySummary", TextWrapping = TextWrapping.Wrap, Text = $"It is {where}.\n{summary}" });
        content.Children.Add(new TextBlock
        {
            TextWrapping = TextWrapping.Wrap, Text = filled
                ? "Its objects are placed. Objects › Random objects places them again another way (choose whose enemies, how many gems, dragonfly eggs), or move any of them yourself. Look changes the music and sky."
                : "Next, its objects: Objects › Random objects fills the level for you (enemies, chests, gems of every colour, dragons, the way out: choose a level type and press Randomize), " +
                  "or add them yourself with Add Object. the Ground tab and Choose Texture repaint any surface; Look changes the music and sky."
        });
        // How Spyro gets there and back: the doorway that leads to it and the way Return Home brings him out.
        string? way = levelId is int id ? RandomLevelWayIn(id, name) : null;
        bool links = false; Window? shown = null;
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right };
        if (way != null)
        {
            content.Children.Add(new TextBlock { Name = "RandomLevelReadyWay", TextWrapping = TextWrapping.Wrap, Text = way });
            var choose = NewButton(levelId == 65 && !RandomLevelHasDoorway(65) ? "Choose Its Doorway…" : "Level Links…"); choose.Name = "RandomLevelReadyLinks";
            ToolTip.SetTip(choose, "Links › Level Links…: which homeworld doorway leads to each level, and where each level's Return Home vortex brings Spyro back.");
            buttons.Children.Add(choose);
            choose.Click += (_, _) => { links = true; shown?.Close(); };
        }
        var ok = NewButton("OK"); ok.Name = "RandomLevelReadyOk"; StyleModernPrimaryButton(ok, ModernBlue, 100);
        buttons.Children.Add(ok);
        content.Children.Add(buttons);
        var dialog = new Window { Name = "RandomLevelReadyDialog", Title = "Random Level", Width = 540, SizeToContent = SizeToContent.Height, CanResize = false, WindowStartupLocation = WindowStartupLocation.CenterOwner, Content = content };
        ok.Click += (_, _) => dialog.Close();
        shown = dialog;
        await dialog.ShowDialog(this);
        if (links && levelId is int focus)
        {
            // The level is made and saved: the maker's hold ends here, or Level Links would find the editor busy with
            // the very level it was opened for and could change nothing.
            _startBlankBusy = false;
            await ShowLevelLinksAsync(focus);
        }
    }

    /// <summary>Whether a homeworld doorway is sent to this level (portal routes).</summary>
    private bool RandomLevelHasDoorway(int levelId)
    {
        try { return PortalRouteStore.Capture(_workspace.RootPath).Document.Destinations.Any(d => d.DestinationLevelId == levelId); }
        catch (Exception e) when (e is IOException or InvalidDataException or System.Text.Json.JsonException or UnauthorizedAccessException) { return false; }
    }

    /// <summary>A sentence on how Spyro gets to a level just made and back out of it.</summary>
    private string? RandomLevelWayIn(int levelId, string name)
    {
        if (levelId >= NewWorldDocument.Homeworld)
            return levelId == NewWorldDocument.Homeworld ? null : $"Spyro gets to {name} through its doorway in your world's homeworld, and its Return Home vortex brings him back there.";
        if (levelId == 65)
            return RandomLevelHasDoorway(65)
                ? $"A homeworld doorway leads to {name}; its Return Home vortex brings Spyro back out of it. Level Links… shows or changes which."
                : $"No doorway leads to {name} yet. Choose Its Doorway… sends one of a homeworld's doorways to it (its Return Home vortex then brings Spyro back out of that doorway), or choose {name} under New Game starts in when you Create BIN.";
        if (!PortalRouteDocument.IsLevelId(levelId) || levelId % 10 == 0) return null;
        var door = HomeworldPortalControlCatalog.All.FirstOrDefault(p => p.DestinationLevelId == levelId);
        string home = door == null ? "its homeworld" : _retailCatalog.FindByKey(door.HomeworldKey)?.DisplayName ?? "its homeworld";
        return $"Spyro gets to {name} through the doorway in {home} that led to the level it replaces, and its Return Home vortex brings him back out of it. Level Links… sends another doorway to it.";
    }
}
