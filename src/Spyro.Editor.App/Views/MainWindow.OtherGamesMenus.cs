using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Spyro.Editor.Core.Diagnostics;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Scene;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.App.Views;

/// <summary>The entries of the shared Create ▾ and ☰ (<see cref="ShellMenuWords"/>) that Spyro 2 and Year of the Dragon
/// gained so their menus work as Spyro the Dragon's do, each through what the tab could already do:
/// <list type="bullet">
/// <item>Random Homeworld…: Random Level… in a homeworld's place (each doorway stands in it).</item>
/// <item>Start Blank in Current Level…: a blank ground (<see cref="BlankGround"/>) in the level's place, its own objects
/// placed afresh over it: the new-ground way of Random Level… with a flat field in place of a random level.</item>
/// <item>Fill In What the Level Needs…: the level's own gems, holders, animals and enemies placed afresh over its ground
/// (Random Objects with the level's own kinds, no window).</item>
/// <item>Restore Before Clear…: the level's own ground back (Put Back Its Own Ground).</item>
/// <item>Year of the Dragon's New Level from Spyro the Dragon…: one of Spyro the Dragon's levels as a level's ground (as
/// the Spyro 2 tab's), with a doorway into each sub-area.</item>
/// </list>
/// Left Out of the Game… is MainWindow.OtherGamesLeftOut.cs.</summary>
public sealed partial class MainWindow
{
    /// <summary>What a blank ground is called in the status line.</summary>
    private const string BlankGroundWords = "a blank ground (a flat field of grass with a stone path)";

    /// <summary>Tests: answers Year of the Dragon's New Level from Spyro the Dragon window (a Spyro the Dragon level's key; null: cancel).</summary>
    internal Func<string?>? YotdFromSpyro1ChoiceForTesting { get; set; }

    // ------------------------------------------------------------------------------------------------- Spyro 2

    /// <summary>Create › Random Homeworld… on the Spyro 2 tab: Random Level… in a homeworld's place (the open level's own
    /// homeworld, opened first when another level is open).</summary>
    internal async Task Spyro2RandomHomeworldAsync()
    {
        const string command = "Random Homeworld";
        if (_spyro2Source?.Disc == null)
        {
            await ShowSpyro2NoticeAsync(command, "Open your Spyro 2: Ripto's Rage! disc first (☰ › Open Game…): a random homeworld is made in one of its homeworlds' places.");
            return;
        }
        var open = CurrentSpyro2Level();
        if (open is not null && Spyro2Homeworlds.Takes(open)) { await NewSpyro2GroundAsync(random: true); return; }
        var home = Spyro2Levels.All.Where(Spyro2Homeworlds.Takes).OrderBy(h => open != null && h.Name == open.Homeworld ? 0 : 1).ThenBy(h => h.Index).First();
        string why = open == null ? "Open the homeworld whose place it takes." : $"{open.Name} is not a homeworld.";
        if (await ShowSpyro2NoticeAsync(command, $"{why} A random homeworld is made in a homeworld's place, with a doorway to each of its levels and its boss's door. Open {home.Name} and make one there?", $"Open {home.Name}", "Cancel") != 0) return;
        if (!await OpenSpyro2LevelByIndexAsync(home.Index)) return;
        await NewSpyro2GroundAsync(random: true);
    }

    /// <summary>☰ › Start Blank in Current Level… on the Spyro 2 tab: a blank ground in the open level's place, its objects
    /// moved onto it and then placed afresh over it (its gems still add up).</summary>
    internal async Task Spyro2StartBlankAsync()
    {
        if (!await NewSpyro2GroundAsync(random: true, blank: true)) return;
        if (CurrentSpyro2Level() is not { } level || _spyro2Source?.Disc is not { } disc) return;
        string made = _spyro2Status.Text ?? "";
        string words = await PlaceSpyro2RandomObjectsAsync(level, disc, new Spyro2ScatterOptions { Seed = Random.Shared.NextInt64(1, 999_999_999) }, quiet: true) ?? "";
        _spyro2Status.Text = made + (words.Length > 0 ? " Its objects: " + words : "");
        EditorDiagnostics.RecordAction("Spyro 2: Start Blank", level.Name);
    }

    /// <summary>The Start Blank question (the choice for the new-ground way; null: cancelled).</summary>
    private async Task<Spyro2GroundChoice?> Spyro2StartBlankChoiceAsync(Spyro2Level level)
    {
        bool home = Spyro2Homeworlds.Takes(level);
        if (await ShowSpyro2NoticeAsync($"Start Blank in {level.Name}",
                $"{level.Name} starts over on a blank ground: a wide, flat field of grass with a stone path from Spyro's start{(home ? ", with a doorway to each of its levels and its boss's door" : "")}. " +
                "Its own objects are placed afresh over it, so its gems still add up. Ground › Tiles, Brush and Paint shape it and paint it; ☰ › Restore Before Clear… puts its own ground back.",
                "Start Blank", "Cancel") != 0) return null;
        var blank = BlankGround.Make(_retailCatalog, Spyro2Homeworlds.Places(level));
        var options = new RandomLevelOptions { Seed = 1, Hazards = false, Rivers = false, Swimming = false };
        return new(options, null, Spyro2ObjectsOnNewGround.KeepStanding, FillIn: false, OwnSky: true, Preview: blank);
    }

    /// <summary>☰ › Fill In What the Level Needs… on the Spyro 2 tab: the level's own gems, gem holders, animals and enemies
    /// placed afresh over the ground it has, where Spyro walks to (its gems still add up).</summary>
    internal async Task Spyro2FillInAsync()
    {
        const string command = "Fill In What the Level Needs";
        if (_spyro2Source?.Disc is not { } disc) { await ShowSpyro2NoticeAsync(command, "Open your Spyro 2: Ripto's Rage! disc first (☰ › Open Game…), then open one of its levels in Your game."); return; }
        if (CurrentSpyro2Level() is not { } level) { await ShowSpyro2NoticeAsync(command, "Open one of Spyro 2's levels first (in Your game on the left): its own objects are the ones placed."); return; }
        if (Spyro2Scatter.Refusal(level) is { } why) { await ShowSpyro2NoticeAsync(command, why); return; }
        bool fresh = CurrentSpyro2Edits()?.NewGround != null;
        if (await ShowSpyro2NoticeAsync(command,
                $"{level.Name}'s own gems, gem baskets, vases and chests, animals and enemies are placed afresh over its {(fresh ? "new " : "")}ground, the way Spyro 2's levels place them, on floor Spyro reaches from his start. " +
                "Its gems still add up; its characters, orbs, talismans, portals and machinery stay where they are.", "Fill In", "Cancel") != 0) return;
        if (await PlaceSpyro2RandomObjectsAsync(level, disc, new Spyro2ScatterOptions { Seed = Random.Shared.NextInt64(1, 999_999_999) }, quiet: false) is { } words)
            _spyro2Status.Text = "Fill In: " + words;
    }

    /// <summary>☰ › Restore Before Clear… on the Spyro 2 tab: the level's own ground back (Put Back Its Own Ground), asked first.</summary>
    internal async Task Spyro2RestoreBeforeClearAsync()
    {
        const string command = "Restore Before Clear";
        if (CurrentSpyro2Edits() is not { NewGround: not null } || CurrentSpyro2Level() is not { } level)
        {
            await ShowSpyro2NoticeAsync(command, _spyro2Level == null ? "Open one of Spyro 2's levels first (in Your game on the left)."
                : $"{_spyro2Level.Name} has its own ground: there is nothing to restore. (This puts a level's own ground back after Start Blank, Random Level… or New Level from Spyro the Dragon….)");
            return;
        }
        if (await ShowSpyro2NoticeAsync($"Put back {level.Name}'s own ground?",
                "Its new ground goes; its objects and Spyro's start come back as they were before it (copies and objects brought from other levels stay).", "Put Back", "Cancel") != 0) return;
        PutBackSpyro2Ground();
    }

    // ------------------------------------------------------------------------------------------------- Year of the Dragon

    /// <summary>Create › Random Homeworld… on the Year of the Dragon tab: Random Level… in a homeworld's place (the open
    /// level's own homeworld, opened first when another level is open).</summary>
    internal async Task YotdRandomHomeworldAsync()
    {
        const string command = "Random Homeworld";
        if (_yotdSource?.Disc == null)
        {
            await ShowYotdNoticeAsync(command, "Open your Spyro: Year of the Dragon disc first (☰ › Open Game…): a random homeworld is made in one of its homeworlds' places.");
            return;
        }
        var open = _yotdArea is { } area ? YearOfTheDragonLevels.All[area.Level] : null;
        static bool Home(YearOfTheDragonLevel l) => YearOfTheDragonAreas.Play(l) == YearOfTheDragonPlay.Homeworld && YearOfTheDragonTerrainCompiler.Refusal(l) == null;
        if (open is not null && Home(open)) { await NewYotdGroundAsync(); return; }
        var home = YearOfTheDragonLevels.All.Where(Home).OrderBy(h => open != null && YearOfTheDragonAreas.Homeworld(h) == YearOfTheDragonAreas.Homeworld(open) ? 0 : 1).ThenBy(h => h.Index).FirstOrDefault();
        if (home == null || _yotdSource.Areas.FirstOrDefault(a => a.Level == home.Index && a.Main) is not { } row)
        {
            await ShowYotdNoticeAsync(command, "None of Year of the Dragon's homeworlds can take a random level here.");
            return;
        }
        string why = open == null ? "Open the homeworld whose place it takes." : $"{open.Name} is not a homeworld.";
        if (await ShowYotdNoticeAsync(command, $"{why} A random homeworld is made in a homeworld's place, with a doorway to each of its levels. Open {home.Name} and make one there?", $"Open {home.Name}", "Cancel") != 0) return;
        await OpenYotdAreaAsync(row);
        if (_yotdArea?.Level != home.Index) return;
        await NewYotdGroundAsync();
    }

    /// <summary>The open level (its main area shown) that can take a new ground, offering the nearest that can when it can't;
    /// null when there is none or the user said no (a window says why).</summary>
    private async Task<(YearOfTheDragonLevel Level, byte[] Entry)?> YotdGroundPlaceAsync(string command, bool homeworlds)
    {
        if (_yotdSource?.Disc is not { } disc)
        {
            await ShowYotdNoticeAsync(command, "Open your Spyro: Year of the Dragon disc first (☰ › Open Game…), then open one of its levels.");
            return null;
        }
        if (_yotdArea is not { } area)
        {
            await ShowYotdNoticeAsync(command, "Open one of Year of the Dragon's levels first (Sunny Villa, Cloud Spires…, in Your game on the left): its ground is the one replaced.");
            return null;
        }
        var level = YearOfTheDragonLevels.All[area.Level];
        byte[] entry;
        try { entry = await Task.Run(() => YearOfTheDragonLevels.ReadEntry(disc, level)); }
        catch (Exception e) when (e is InvalidDataException or IOException) { await ShowYotdNoticeAsync(command, e.Message); return null; }
        string? Refusal(YearOfTheDragonLevel l, byte[]? e) => !homeworlds && YearOfTheDragonAreas.Play(l) == YearOfTheDragonPlay.Homeworld
            ? $"{l.Name} is a homeworld: its doorways are part of its ground, and only a random level keeps a place for each of them (Create › Random Level…). Choose one of its levels for another game's ground."
            : YearOfTheDragonTerrainCompiler.Refusal(l, e);
        if (Refusal(level, entry) is { } why)
        {
            var nearest = YearOfTheDragonLevels.All.Where(l => Refusal(l, null) == null)
                .OrderBy(l => l.Index / 9 == level.Index / 9 ? 0 : 1).ThenBy(l => Math.Abs(l.Index - level.Index)).FirstOrDefault();
            if (nearest == null || _yotdSource.Areas.FirstOrDefault(a => a.Level == nearest.Index && a.Main) is not { } row)
            {
                await ShowYotdNoticeAsync(command, why);
                return null;
            }
            if (await ShowYotdNoticeAsync($"{level.Name} can't take a new ground", why + $" {nearest.Name} can: open it and make one there?", $"Open {nearest.Name}", "Cancel") != 0) return null;
            await OpenYotdAreaAsync(row);
            if (_yotdArea?.Level != nearest.Index) return null;
            level = nearest;
            entry = await Task.Run(() => YearOfTheDragonLevels.ReadEntry(disc, level));
        }
        else if (!area.Main && _yotdSource.Areas.FirstOrDefault(a => a.Level == area.Level && a.Main) is { } mainRow)
        {
            // The main area's ground is the one replaced: show it.
            await OpenYotdAreaAsync(mainRow);
            if (_yotdArea?.Level != level.Index) return null;
        }
        return (level, entry);
    }

    /// <summary>How many doorway places a new ground of <paramref name="level"/> needs: a homeworld's to its levels, a
    /// level's into its sub-areas.</summary>
    private static int YotdDoorwayPlaces(YearOfTheDragonLevel level) => YearOfTheDragonAreas.Play(level) == YearOfTheDragonPlay.Homeworld
        ? YearOfTheDragonHomeworlds.Places(level) : YearOfTheDragonAreas.SubAreaCount(level);

    /// <summary>☰ › Start Blank in Current Level… on the Year of the Dragon tab: a blank ground in the level's main area, a
    /// doorway on it for each of its levels or sub-areas, its own objects placed afresh over it.</summary>
    internal async Task YotdStartBlankAsync()
    {
        const string command = "Start Blank";
        if (await YotdGroundPlaceAsync(command, homeworlds: true) is not { } place) return;
        var (level, entry) = place;
        int doors = YotdDoorwayPlaces(level);
        if (await ShowYotdNoticeAsync($"Start Blank in {level.Name}",
                $"{level.Name}'s main area starts over on a blank ground: a wide, flat field of grass with a stone path from Spyro's start{(doors > 0 ? ", with " + (YearOfTheDragonAreas.Play(level) == YearOfTheDragonPlay.Homeworld ? "a doorway to each of its levels" : "a doorway into each of its sub-areas") : "")}. " +
                "Its own gems, baskets, eggs, creatures and people are placed afresh over it (its gems still add up). ☰ › Restore Before Clear… puts its own ground back.",
                "Start Blank", "Cancel") != 0) return;
        var catalog = _retailCatalog;
        var blank = await Task.Run(() => BlankGround.Make(catalog, doors));
        await PutYotdSceneAsync(level, entry, blank, BlankGroundWords, Spyro2WaterRule.Swim, command);
    }

    /// <summary>Create › New Level from Spyro the Dragon… on the Year of the Dragon tab: one of Spyro the Dragon's levels as
    /// a level's ground (its water sinks Spyro: Spyro the Dragon's levels never swim), a doorway into each sub-area on its
    /// open floor, the level's own objects placed afresh over it.</summary>
    internal async Task YotdFromSpyro1Async()
    {
        const string command = "New Level from Spyro the Dragon";
        if (await YotdGroundPlaceAsync(command, homeworlds: false) is not { } place) return;
        var (level, entry) = place;
        List<(string Key, string Name)> spyro1 = [.. _retailCatalog.Levels.Where(l => l.LevelId is >= 10 and <= 64 && FindCachedTerrainOverlayPath(l.Key) is { } p && File.Exists(p)).Select(l => (l.Key, l.DisplayName))];
        if (spyro1.Count == 0)
        {
            await ShowYotdNoticeAsync(command, "Open your Spyro the Dragon game on its tab first (☰ › Open Game… there): its levels are read from there.");
            return;
        }
        string? key = YotdFromSpyro1ChoiceForTesting != null ? YotdFromSpyro1ChoiceForTesting() : await YotdFromSpyro1WindowAsync(level, spyro1);
        if (key == null || _yotdArea?.Level != level.Index) return;
        var def = _retailCatalog.FindByKey(key);
        string? path = FindCachedTerrainOverlayPath(key);
        if (def == null || path == null || !File.Exists(path))
        {
            await ShowYotdNoticeAsync(command, "That Spyro the Dragon level hasn't been read yet: open it once on Spyro the Dragon's tab, then try again.");
            return;
        }
        int doors = YotdDoorwayPlaces(level);
        _yotdStatus.Text = $"Reading Spyro the Dragon's {def.DisplayName}…";
        RandomLevelResult made;
        string spyro1Disc = ResolveUniversalSourceDisc();
        try
        {
            made = await Task.Run(() => BlankGround.WithPlaces(
                Spyro2CrossoverScenes.FromSpyro1(GeometryOverlayLoader.LoadFirstCandidate(path), def.DisplayName, def.SourceWadEntry,
                    // (its water, ooze and lava as Spyro the Dragon keeps them, deadly as there: HurtWater)
                    liquids: Spyro1Liquids.FromDisc(spyro1Disc, def.SourceWadEntry, def.DisplayName), levelKey: def.Key), doors));
        }
        catch (Exception e) when (e is InvalidDataException or IOException)
        {
            await ShowYotdNoticeAsync(command, e.Message);
            return;
        }
        if (made.Doorways.Count < doors)
        {
            await ShowYotdNoticeAsync($"{level.Name} can't take {def.DisplayName}",
                $"{level.Name} has {doors} doorways into its sub-areas and {def.DisplayName} has open, level floor for {made.Doorways.Count} of them. Choose a bigger Spyro the Dragon level, or Start Blank / Random Level… here.");
            return;
        }
        await PutYotdSceneAsync(level, entry, made, $"Spyro the Dragon's {def.DisplayName}", Spyro2WaterRule.Sink, command);
    }

    private async Task<string?> YotdFromSpyro1WindowAsync(YearOfTheDragonLevel level, List<(string Key, string Name)> spyro1)
    {
        var content = new StackPanel { Margin = new Thickness(22), Spacing = 10 };
        content.Children.Add(new TextBlock { Text = $"A Spyro the Dragon level in {level.Name}'s place", FontSize = 19, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap });
        content.Children.Add(new TextBlock
        {
            TextWrapping = TextWrapping.Wrap, FontSize = 12, Foreground = new SolidColorBrush(ModernMutedInk),
            Text = $"{level.Name}'s main area gets a whole new ground, with a doorway into each of its sub-areas on its open floor. Its own gems, baskets, eggs, creatures and people are placed afresh over it (its gems still add up). " +
                   "Its faces bring their own pictures while the level has room (the rest take its own nearest in colour); its water, ooze and lava look like the level's own (brought from another Year of the Dragon level where it has none). Spyro the Dragon's rule stays with its level: Spyro can't swim there, and he drowns in its water, ooze and lava.",
        });
        var from = new ComboBox { Name = "YotdGroundFrom", HorizontalAlignment = HorizontalAlignment.Stretch, ItemsSource = spyro1.Select(l => l.Name).ToArray(), SelectedIndex = 0 };
        content.Children.Add(new TextBlock { Text = "Spyro the Dragon's level", FontSize = 12 }); content.Children.Add(from);
        content.Children.Add(new TextBlock { Text = "Big levels (Stone Hill, Town Square) don't fit most Year of the Dragon levels' memory; the editor says so.", TextWrapping = TextWrapping.Wrap, FontSize = 12, Foreground = new SolidColorBrush(ModernMutedInk) });
        var cancel = NewButton("Cancel"); var make = NewButton("Make It");
        StyleModernPrimaryButton(make, ModernBlue, 110);
        content.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right, Children = { cancel, make } });
        var dialog = new Window { Name = "YotdGroundDialog", Title = "Year of the Dragon: New Level from Spyro the Dragon", Width = 560, SizeToContent = SizeToContent.Height, CanResize = false, WindowStartupLocation = WindowStartupLocation.CenterOwner, Content = content };
        cancel.Click += (_, _) => dialog.Close(false); make.Click += (_, _) => dialog.Close(true);
        return await dialog.ShowDialog<bool>(this) ? spyro1[Math.Max(0, from.SelectedIndex)].Key : null;
    }

    /// <summary>The compiler's refusal for a ground that has no seed (a level of Spyro the Dragon): its advice to try another
    /// one becomes what can be done here.</summary>
    internal static string YotdImportRefusal(string why)
    {
        string plain = why;
        foreach (string advice in (string[])[" Try another seed.", " Try a different layout.", " Make it again (another seed)."])
            plain = plain.Replace(advice, "", StringComparison.Ordinal);
        return plain == why ? why : plain + " Choose another of Spyro the Dragon's levels, or put this one in another level's place.";
    }

    /// <summary>A scene put into <paramref name="level"/>'s main area as its new ground (the new-ground compiler, as Random
    /// Level… does it, its objects placed afresh over it); taken back at once when the game can't take it.</summary>
    private async Task PutYotdSceneAsync(YearOfTheDragonLevel level, byte[] entry, RandomLevelResult made, string what, Spyro2WaterRule water, string command)
    {
        if (_yotdSource?.Disc is not { } disc) return;
        SaveYotdEdits();
        var catalog = _retailCatalog;
        string spyro1Image = ResolveUniversalSourceDisc();
        _yotdStatus.Text = $"Making {level.Name}'s new ground (this can take a minute)…";
        EditorDiagnostics.RecordAction("Year of the Dragon: " + command, $"{level.Name}: {what}");
        YotdTerrainCompileResult result;
        try
        {
            result = await Task.Run(() => YearOfTheDragonTerrainCompiler.Compile(disc, level, made.Scene, new YotdTerrainCompileOptions
            {
                MaterialColour = Spyro2CrossoverScenes.Spyro1Colours(catalog), Seed = 1, Name = what, Water = water,
                Doorways = YearOfTheDragonSubDoorways.Places(level, made),
                MaterialPicture = Spyro2TerrainCompiler.Pictures(File.Exists(spyro1Image) ? spyro1Image : null),
            }));
        }
        catch (Exception e) when (e is InvalidDataException or IOException or InvalidOperationException or ArgumentException)
        {
            await ShowYotdNoticeAsync($"{level.Name} can't take that ground", YotdImportRefusal(e.Message));
            return;
        }
        if (_yotdArea?.Level != level.Index) return;
        RememberYotdUndo();
        var main = _yotdEdits.For(new YearOfTheDragonArea(level, 0));
        var left = YotdGroundGoes(level, main);
        result.ApplyTo(main);
        YotdPowersFollow(level, main, left.Start);
        if (!YotdChangeFits()) return;
        YotdPowerChestsFollow(level, main, left);
        YotdChanged();
        if (_yotdSource.Areas.FirstOrDefault(a => a.Level == level.Index && a.Main) is { } shownRow) await OpenYotdAreaAsync(shownRow);
        var r = result.Report;
        _yotdStatus.Text = $"{level.Name} has a new ground: {what}, {r.Faces:N0} faces. Its own objects are placed afresh over it. " + string.Join(" ", r.Notes) +
            " Create BIN puts it in the game; ☰ › Restore Before Clear… puts its own ground back.";
    }

    /// <summary>☰ › Fill In What the Level Needs… on the Year of the Dragon tab: the level's own gems, gem holders, animals
    /// and creatures placed afresh over the ground it has (Random Objects with its own kinds, no window).</summary>
    internal async Task YotdFillInAsync()
    {
        const string command = "Fill In What the Level Needs";
        if (_yotdSource?.Disc is null) { await ShowYotdNoticeAsync(command, "Open your Spyro: Year of the Dragon disc first (☰ › Open Game…), then open one of its levels."); return; }
        if (_yotdArea is not { } area) { await ShowYotdNoticeAsync(command, "Open one of Year of the Dragon's levels first (in Your game on the left): its own objects are the ones placed."); return; }
        var level = YearOfTheDragonLevels.All[area.Level];
        if (YotdRandomGame.Kept(level) is { } why)
        {
            await ShowYotdNoticeAsync(command, $"Fill In places the objects of the levels Spyro plays on foot. {why.Replace(": it stays.", ".", StringComparison.Ordinal)} Choose one of the homeworld's other levels.");
            return;
        }
        bool fresh = _yotdEdits.Find(level.Index, 0)?.NewGround != null;
        if (await ShowYotdNoticeAsync(command, fresh
                ? $"{level.Name}'s own gems, gem holders, eggs, creatures and people are placed afresh over its new ground. Its gems still add up and every egg stays."
                : $"{level.Name}'s gems, gem baskets, vases and bottles, animals and creatures are placed afresh over its own ground, where Spyro walks from his start. Its gems still add up; its eggs, people and keys stay where the game puts them.",
                "Fill In", "Cancel") != 0) return;
        long seed = Random.Shared.NextInt64(1, 999_999_999);
        if (await RelayYotdLevelAsync(level, seed, allGames: false) is not { } report) return;
        if (_yotdSource.Areas.FirstOrDefault(a => a.Level == level.Index && a.Main) is { } row) await OpenYotdAreaAsync(row);
        _yotdStatus.Text = $"Fill In: {level.Name}'s objects are placed afresh (seed {seed}). " + string.Join(" ", report.Notes) + " Its gems still add up; Undo takes it back.";
    }

    /// <summary>☰ › Restore Before Clear… on the Year of the Dragon tab: the level's own ground back (Put Back Its Own Ground), asked first.</summary>
    internal async Task YotdRestoreBeforeClearAsync()
    {
        const string command = "Restore Before Clear";
        if (_yotdArea is not { } area || _yotdEdits.Find(area.Level, 0)?.NewGround == null)
        {
            await ShowYotdNoticeAsync(command, _yotdArea == null ? "Open one of Year of the Dragon's levels first (in Your game on the left)."
                : $"{_yotdArea.LevelName} has its own ground: there is nothing to restore. (This puts a level's own ground back after Start Blank, Random Level… or New Level from Spyro the Dragon….)");
            return;
        }
        if (await ShowYotdNoticeAsync($"Put back {area.LevelName}'s own ground?",
                "Its new ground goes; its objects and Spyro's start come back where the game has them (copies you added stay). Undo takes this back too.", "Put Back", "Cancel") != 0) return;
        await PutBackYotdGroundAsync();
    }
}
