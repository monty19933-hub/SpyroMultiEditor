using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Scene;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.App.Views;

/// <summary>Create on the Spyro 2 tab: the open level gets a whole new ground (<see cref="Spyro2TerrainCompiler"/>), a
/// random level's or one of Spyro the Dragon's levels', keeping its textures (each new face takes the level's own texture
/// nearest in colour), sky, sounds and the code of its objects. Its objects stay where they still stand, or move onto the
/// nearest open floor (so its gems still add up), or all go. A random level made here follows Spyro 2's swimming rule;
/// a Spyro the Dragon level keeps its own (Spyro can't swim in it: its water is sinking or deadly ground).</summary>
public partial class MainWindow
{
    internal sealed record Spyro2GroundChoice(RandomLevelOptions? Random, string? Spyro1Key, Spyro2ObjectsOnNewGround Objects);
    /// <summary>Tests: answers the new-ground window (null: cancel).</summary>
    internal Func<Spyro2GroundChoice?>? Spyro2GroundChoiceForTesting { get; set; }

    private Button BuildSpyro2CreateMenu()
    {
        var create = BuildActionMenu("Create", "Spyro2CreateMenu",
            new ToolbarAction("Random Level Here…", () => NewSpyro2GroundAsync(random: true)),
            new ToolbarAction("Ground from Spyro the Dragon…", () => NewSpyro2GroundAsync(random: false)),
            new ToolbarAction("Put Back Its Own Ground", () => { PutBackSpyro2Ground(); return Task.CompletedTask; }));
        ToolTip.SetTip(create, "Give the open Spyro 2 level a new ground: a random level's, or one of Spyro the Dragon's levels'.");
        return create;
    }

    /// <summary>Why the open level can't take a new ground (null: it can).</summary>
    private string? Spyro2NewGroundRefusal(Spyro2Level level) => level.Kind switch
    {
        Spyro2LevelKind.Level => null,
        Spyro2LevelKind.Homeworld => $"{level.Name} is a homeworld: in Spyro 2 its doorways are part of its ground, so a new ground would leave it without them. Choose one of its levels.",
        _ => $"{level.Name} can't take a new ground yet: only the game's ordinary levels can (not speedways, bosses or bonus levels).",
    };

    internal async Task NewSpyro2GroundAsync(bool random)
    {
        if (_spyro2Source?.Disc is not { } disc || CurrentSpyro2Level() is not { } level || _spyro2Level is not { } row) { _spyro2Status.Text = "Open a level of your Spyro 2 disc first."; return; }
        if (Spyro2NewGroundRefusal(level) is { } why) { _spyro2Status.Text = why; return; }
        var choice = Spyro2GroundChoiceForTesting != null ? Spyro2GroundChoiceForTesting() : await ShowSpyro2GroundDialogAsync(random, level);
        if (choice == null || CurrentSpyro2Level()?.Index != level.Index) return;
        SaveSpyro2Edits();
        var catalog = _retailCatalog;
        string? spyro1Path = choice.Spyro1Key is { } key ? FindCachedTerrainOverlayPath(key) : null;
        if (choice.Random == null && (spyro1Path == null || !File.Exists(spyro1Path)))
        {
            _spyro2Status.Text = "That Spyro the Dragon level hasn't been read yet: open it once on Spyro the Dragon's tab, then try again.";
            return;
        }
        var lookSource = choice.Random != null ? RandomLevelLookSource() : null;
        // The games' own trees and rocks (read from the discs the first time): the level's own keep its own textures.
        SceneryLibrary? scenery = null;
        if (choice.Random != null)
        {
            _spyro2Status.Text = "Reading the games' own trees and rocks…";
            scenery = await RandomLevelSceneryAsync(new Progress<string>(_ => _spyro2Status.Text = "Reading the games' own trees and rocks from your discs (only the first time)…"));
            if (CurrentSpyro2Level()?.Index != level.Index) return;
        }
        // The new ground brings its own pictures (Spyro the Dragon's textures read from the original disc); what doesn't fit
        // the level's texture memory takes the level's own texture nearest in colour.
        string spyro1Image = ResolveUniversalSourceDisc();
        _spyro2Status.Text = $"Making {level.Name}'s new ground (this can take a minute)…";
        Spyro2TerrainCompileResult result; string name; string? liquidNote = null, sceneryNote = null;
        try
        {
            (result, name) = await Task.Run(() =>
            {
                SceneDocument scene; string what; Spyro2WaterRule water;
                if (choice.Random is { } options)
                {
                    // Liquids only of the kinds the level has (Spyro 2 sinks, burns or swims Spyro only in levels made
                    // with them): otherwise the new ground's water would be plain ground Spyro walks on.
                    var grounds = Spyro2TerrainMap.Read(disc, level).Grounds;
                    bool swim = grounds.Contains(Spyro2Ground.Water), sink = grounds.Contains(Spyro2Ground.Sink) || grounds.Contains(Spyro2Ground.DeadlySink),
                        hot = grounds.Contains(Spyro2Ground.Hot);
                    if (!swim && !sink && !hot)
                    {
                        options = options with { Hazards = false, Rivers = false };
                        liquidNote = $"{level.Name} has no water, mud or lava of its own, so the random level is made without rivers and pools.";
                    }
                    else if (!swim && !sink) options = options with { Liquid = SurfaceRole.Lava };
                    else if (options.Liquid == SurfaceRole.Lava && !hot || options.Liquid == SurfaceRole.Goo && !sink || options.Liquid == null)
                        options = options with { Liquid = SurfaceRole.Water };
                    options = options with { ForGame = SceneryGame.Spyro2, HostLevel = level.Name };
                    var made = RandomLevelGenerator.Generate(options, catalog, compile: false, source: lookSource, scenery: scenery);
                    sceneryNote = made.Report.Notes.FirstOrDefault(n => n.StartsWith("The games' own scenery", StringComparison.Ordinal));
                    scene = made.Scene; what = $"a random level ({made.Scene.Name}, seed {options.Seed})"; water = Spyro2WaterRule.Swim;
                }
                else
                {
                    var def = catalog.FindByKey(choice.Spyro1Key!) ?? throw new InvalidDataException($"Spyro the Dragon has no level {choice.Spyro1Key}.");
                    scene = Spyro2CrossoverScenes.FromSpyro1(GeometryOverlayLoader.LoadFirstCandidate(spyro1Path!), def.DisplayName, def.SourceWadEntry);
                    what = $"Spyro the Dragon's {def.DisplayName}"; water = Spyro2WaterRule.Sink;
                }
                var compiled = Spyro2TerrainCompiler.Compile(disc, level, scene, new Spyro2TerrainCompileOptions
                {
                    MaterialColour = Spyro2CrossoverScenes.Spyro1Colours(catalog), Water = water, Objects = choice.Objects, Name = what,
                    MaterialPicture = Spyro2TerrainCompiler.Pictures(File.Exists(spyro1Image) ? spyro1Image : null),
                });
                return (compiled, what);
            });
        }
        catch (Exception e) when (e is InvalidDataException or IOException or System.Text.Json.JsonException)
        {
            _spyro2Status.Text = $"{level.Name} can't take that ground: {e.Message}";
            return;
        }
        if (CurrentSpyro2Level()?.Index != level.Index) return;
        var levelEdits = EditCurrentSpyro2Level();
        // The level's own object changes and start as they were, for Put Back Its Own Ground (kept once: a second new
        // ground replaces the first, and Put Back still returns to before both).
        string before = Spyro2BeforeNewGroundPath(level);
        if (levelEdits.NewGround == null)
        {
            var kept = new Spyro2Edits();
            var copy = kept.For(level);
            copy.Objects = Spyro2Edits.FromJson(_spyro2Edits.ToJson()).Find(level.Index)?.Objects ?? [];
            copy.Start = levelEdits.Start;
            Directory.CreateDirectory(Path.GetDirectoryName(before)!);
            File.WriteAllText(before, kept.ToJson());
        }
        result.ApplyTo(levelEdits);
        Spyro2Changed();
        SaveSpyro2Edits();
        await OpenSpyro2LevelAsync(row);
        var r = result.Report;
        _spyro2Status.Text = $"{level.Name} has a new ground: {name}, {r.Faces:N0} faces. Objects: {r.ObjectsKept} stand where they were, {r.ObjectsMoved} moved onto the new ground, {r.ObjectsTakenOut} taken out." +
            (liquidNote != null ? " " + liquidNote : "") + (sceneryNote != null ? " " + sceneryNote : "") + (r.Notes.Count > 0 ? " " + string.Join(" ", r.Notes) : "") + " Create BIN puts it in the game; Create › Put Back Its Own Ground undoes it.";
    }

    /// <summary>The level's own ground again, with its start and its objects where the game has them (copies, objects
    /// brought from other levels and its look stay).</summary>
    private string Spyro2BeforeNewGroundPath(Spyro2Level level) =>
        Path.Combine(_workspace.RootPath, "_local", "spyro2", $"before-new-ground-{level.Index:00}.json");

    internal void PutBackSpyro2Ground()
    {
        if (CurrentSpyro2Edits() is not { NewGround: not null } edits || _spyro2Level is not { } row || CurrentSpyro2Level() is not { } level) { _spyro2Status.Text = "This level has its own ground."; return; }
        edits.NewGround = null;
        // The objects and start as they were before the new ground (the user's own changes); none kept: the game's own.
        string before = Spyro2BeforeNewGroundPath(level);
        Spyro2LevelEdits? kept = null;
        try { if (File.Exists(before)) kept = Spyro2Edits.FromJson(File.ReadAllText(before)).Find(level.Index); }
        catch (Exception e) when (e is IOException or System.Text.Json.JsonException or InvalidDataException) { }
        edits.Objects = kept?.Objects ?? [];
        edits.Start = kept?.Start;
        try { File.Delete(before); } catch (IOException) { }
        Spyro2Changed();
        SaveSpyro2Edits();
        _ = OpenSpyro2LevelAsync(row);
        _spyro2Status.Text = $"{row.Name} has its own ground again, with its objects and start as they were before the new ground.";
    }

    /// <summary>The open level as its new ground makes it, for the view (null when it has none or the writer refuses).</summary>
    private async Task<Spyro2LevelShown> WithSpyro2NewGroundAsync(Spyro2LevelShown shown, Spyro2LevelRow row, string pictures, CancellationToken token)
    {
        if (_spyro2Source?.Disc is not { } disc || _spyro2Edits.Find(row.Index) is not { NewGround: not null } edits) return shown;
        var copy = Spyro2Edits.FromJson(_spyro2Edits.ToJson()).Find(row.Index)!;
        try
        {
            var edited = await Task.Run(() => Spyro2TerrainMap.EditedSceneAsync(disc, Spyro2Levels.All[row.Index], copy, pictures, token), token);
            return shown with { Scene = edited.Scene, Textures = edited.Pictures, Summary = $"{edited.Scene.Surfaces.Count:N0} faces of its new ground ({edits.NewGround!.Name}), {shown.Objects.Count:N0} objects." };
        }
        catch (InvalidDataException e) { _spyro2Status.Text = $"{row.Name}'s new ground can't be shown: {e.Message}"; return shown; }
    }

    private async Task<Spyro2GroundChoice?> ShowSpyro2GroundDialogAsync(bool random, Spyro2Level level)
    {
        var content = new StackPanel { Margin = new Thickness(22), Spacing = 10 };
        content.Children.Add(new TextBlock { Text = random ? $"A random level in {level.Name}'s place" : $"A Spyro the Dragon level in {level.Name}'s place", FontSize = 19, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap });
        content.Children.Add(new TextBlock
        {
            TextWrapping = TextWrapping.Wrap, FontSize = 12, Foreground = new SolidColorBrush(ModernMutedInk),
            Text = $"{level.Name} gets a whole new ground and keeps its own textures (each new face takes the one nearest in colour), sky, sounds and objects. " +
                   (random ? "Spyro can swim in its water where Spyro 2 has swimming water in this level." : "Spyro the Dragon's rule stays with its level: Spyro can't swim there (its water sinks him)."),
        });
        ComboBox? style = null, size = null, look = null, from = null, sceneryFrom = null; TextBox? seed = null;
        var sceneryChoices = SceneryChoices(SceneryGame.Spyro2);
        List<(string Key, string Name)> spyro1 = [];
        if (random)
        {
            style = new ComboBox { Name = "Spyro2GroundStyle", HorizontalAlignment = HorizontalAlignment.Stretch, ItemsSource = RandomLevelKinds.Select(k => k.Label).ToArray(), SelectedIndex = 1 };
            size = new ComboBox { Name = "Spyro2GroundSize", HorizontalAlignment = HorizontalAlignment.Stretch, ItemsSource = new[] { "Small (fits most levels)", "Medium" }, SelectedIndex = 0 };
            var themes = LevelThemes.All.ToList();
            look = new ComboBox { Name = "Spyro2GroundLook", HorizontalAlignment = HorizontalAlignment.Stretch, ItemsSource = new[] { "Surprise me" }.Concat(themes.Select(t => "Like " + t.Name)).ToArray(), SelectedIndex = 0 };
            seed = new TextBox { Name = "Spyro2GroundSeed", Text = Random.Shared.Next(1, 100000).ToString() };
            content.Children.Add(new TextBlock { Text = "Kind of place", FontSize = 12 }); content.Children.Add(style);
            content.Children.Add(new TextBlock { Text = "Size", FontSize = 12 }); content.Children.Add(size);
            content.Children.Add(new TextBlock { Text = "Look (picks the colours its faces match)", FontSize = 12 }); content.Children.Add(look);
            sceneryFrom = new ComboBox { Name = "Spyro2GroundScenery", HorizontalAlignment = HorizontalAlignment.Stretch, ItemsSource = sceneryChoices.Select(c => c.Label).ToArray(), SelectedIndex = 0 };
            content.Children.Add(new TextBlock { Text = "Trees and rocks from", FontSize = 12 }); content.Children.Add(sceneryFrom);
            content.Children.Add(new TextBlock { Text = SceneryChoiceNote + $" {level.Name}'s own keep its own textures.", TextWrapping = TextWrapping.Wrap, FontSize = 12, Foreground = new SolidColorBrush(ModernMutedInk) });
            content.Children.Add(new TextBlock { Text = "Seed (the same seed makes the same level)", FontSize = 12 }); content.Children.Add(seed);
        }
        else
        {
            spyro1 = [.. _retailCatalog.Levels.Where(l => l.LevelId is >= 10 and <= 64 && FindCachedTerrainOverlayPath(l.Key) is { } p && File.Exists(p)).Select(l => (l.Key, l.DisplayName))];
            if (spyro1.Count == 0)
            {
                _spyro2Status.Text = "Open your Spyro the Dragon game on its tab first: its levels are read from there.";
                return null;
            }
            from = new ComboBox { Name = "Spyro2GroundFrom", HorizontalAlignment = HorizontalAlignment.Stretch, ItemsSource = spyro1.Select(l => l.Name).ToArray(), SelectedIndex = 0 };
            content.Children.Add(new TextBlock { Text = "Spyro the Dragon's level", FontSize = 12 }); content.Children.Add(from);
            content.Children.Add(new TextBlock { Text = "Big levels (Stone Hill, Town Square) don't fit most Spyro 2 levels' memory; the editor says so.", TextWrapping = TextWrapping.Wrap, FontSize = 12, Foreground = new SolidColorBrush(ModernMutedInk) });
        }
        var objects = new ComboBox
        {
            Name = "Spyro2GroundObjects", HorizontalAlignment = HorizontalAlignment.Stretch, SelectedIndex = 0,
            ItemsSource = new[] { "Keep its objects: those off the new ground move onto it (its gems still add up)", "Take all its objects out (its gems then no longer add up)" },
        };
        content.Children.Add(new TextBlock { Text = "Its objects", FontSize = 12 }); content.Children.Add(objects);
        var cancel = NewButton("Cancel"); var make = NewButton("Make It");
        StyleModernPrimaryButton(make, ModernBlue, 110);
        content.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right, Children = { cancel, make } });
        var dialog = new Window { Name = "Spyro2GroundDialog", Title = "Spyro 2: New Ground", Width = 560, SizeToContent = SizeToContent.Height, CanResize = false, WindowStartupLocation = WindowStartupLocation.CenterOwner, Content = content };
        cancel.Click += (_, _) => dialog.Close(false); make.Click += (_, _) => dialog.Close(true);
        if (!await dialog.ShowDialog<bool>(this)) return null;
        var mode = objects.SelectedIndex == 1 ? Spyro2ObjectsOnNewGround.ClearAll : Spyro2ObjectsOnNewGround.KeepStanding;
        if (!random) return new(null, spyro1[Math.Max(0, from!.SelectedIndex)].Key, mode);
        long.TryParse(seed!.Text, out long s);
        var options = new RandomLevelOptions
        {
            Seed = s == 0 ? Random.Shared.Next(1, 100000) : s,
            Style = RandomLevelKinds[Math.Max(0, style!.SelectedIndex)].Style,
            Size = size!.SelectedIndex == 1 ? LevelSize.Medium : LevelSize.Small,
            Theme = look!.SelectedIndex > 0 ? LevelThemes.All[look.SelectedIndex - 1].Key : null,
            SceneryFrom = sceneryChoices[Math.Clamp(sceneryFrom!.SelectedIndex, 0, sceneryChoices.Length - 1)].From,
        };
        return new(options, null, mode);
    }
}
