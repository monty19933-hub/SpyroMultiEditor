using Avalonia.Controls;
using Spyro.Editor.Core.Diagnostics;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Scene;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

using Spyro.Editor.Core.Music.NewSongs;

namespace Spyro.Editor.App.Views;

/// <summary>The Year of the Dragon level the shared Random Level window makes a new ground for, and its kinds of liquid
/// ground (water Spyro swims in, sinking, burning; null: unknown, all offered).</summary>
internal sealed record YotdRandomHost(YearOfTheDragonLevel Level, IReadOnlyList<Spyro2Ground>? Grounds,
    Action<RandomLevelResult, long>? CheckLayout = null);

/// <summary>A new ground made in a Year of the Dragon level: the random level's name ("QUIET FOLD"), its look's key, what it
/// came to, and the notes said about it (its objects, the other games' kinds mixed in).</summary>
internal sealed record YotdGroundMade(string Name, string? Look, int Faces, IReadOnlyList<string> Notes, YotdObjectsReport? Mixed, Spyro.Editor.Core.Music.NewSongs.NewSongMood SongMood);

/// <summary>Create on the Year of the Dragon tab: Random Level Here… gives the open level's main area a whole new ground
/// (<see cref="YearOfTheDragonTerrainCompiler"/>) made in the shared Random Level window, as the Spyro 2 tab's does. The level
/// keeps its textures (each new face takes the level's own nearest in colour), ground kinds, sky, sounds and sub-areas; its
/// main area's gems, baskets, vases, eggs, creatures and people are placed afresh over the new ground (its gems still add up,
/// every egg stays), and with "All three games" some of them become the other games' kinds doing their jobs
/// (<see cref="YearOfTheDragonRandomObjects.Mix"/>). Put Back Its Own Ground undoes it. Random Objects… places the open
/// level's objects afresh on the ground it has (MainWindow.YearOfTheDragonRandomGame.cs, with Random Game…).</summary>
public partial class MainWindow
{
    /// <summary>Tests: answers the Random Level window for the Year of the Dragon tab (null: cancel).</summary>
    internal Func<RandomLevelChoice?>? YotdGroundChoiceForTesting { get; set; }

    /// <summary>The progress lines of the first runs that measure the games' looks and read their scenery (the same words on
    /// every tab).</summary>
    internal const string MeasuringLooksWords = "Measuring Spyro 2's and Year of the Dragon's levels' looks from your discs (only the first time)…",
        ReadingSceneryWords = "Reading the games' own buildings, trees and rocks from your discs (only the first time)…";

    private Button BuildYotdCreateMenu()
    {
        var create = BuildActionMenu("Create", "YotdCreateMenu", YotdCreateActions());
        ToolTip.SetTip(create, "Give the open Year of the Dragon level a new ground (a random level's, made in its place), place its objects afresh, or make every level of the game anew from one seed.");
        return create;
    }

    /// <summary>A random level's options for a Year of the Dragon level's new ground: its liquids only of the kinds the level
    /// has, lakes to swim in only where Spyro swims there (as the Spyro 2 tab's), built for a game whose compiler takes the
    /// faces' colours (<see cref="SceneryGame.Spyro2"/>: no carrier slots).</summary>
    internal static (RandomLevelOptions Options, string? Note) YotdGroundOptions(RandomLevelOptions options, YearOfTheDragonLevel level, IReadOnlyList<Spyro2Ground>? grounds)
    {
        string? note = null;
        if (grounds != null)
        {
            bool swim = grounds.Contains(Spyro2Ground.Water), sink = grounds.Contains(Spyro2Ground.Sink) || grounds.Contains(Spyro2Ground.DeadlySink),
                hot = grounds.Contains(Spyro2Ground.Hot);
            if (!swim && !sink && !hot)
            {
                // (A sea or a lake it still has is water: the liquid such a level draws, if any.)
                options = options with { Hazards = false, Rivers = false, Liquid = options.Liquid ?? SurfaceRole.Water };
                note = $"{level.Name} has no water, mud or lava of its own, so the random level is made without rivers and pools.";
            }
            else if (!swim && !sink) options = options with { Liquid = SurfaceRole.Lava };
            // (Left to the seed in a level without water to swim in: its sinking ooze, the liquid it has, drawn as that.)
            else if (options.Liquid == null) options = options with { Liquid = swim ? SurfaceRole.Water : SurfaceRole.Goo };
            else if (options.Liquid == SurfaceRole.Lava && !hot || options.Liquid == SurfaceRole.Goo && !sink)
                options = options with { Liquid = SurfaceRole.Water };
            if (!swim) options = options with { Swimming = false };
        }
        // A homeworld: a place for each of its doorways (each leads to its level as before).
        return (YearOfTheDragonTerrainCompiler.ForPlayer(options, level) with { ForGame = SceneryGame.Spyro2, SceneryHome = SceneryGame.YearOfTheDragon, HostLevel = null, Doorways = YearOfTheDragonHomeworlds.Places(level),
            DoorwayLooks = options.DoorwayLooks ?? YearOfTheDragonHomeworlds.Behind(level) }, note);
    }

    /// <summary>Whose objects a Year of the Dragon level's new ground gets (the Random Level window's line).</summary>
    internal const string YotdObjectsNote =
        "The editor keeps every egg and the original gem total. Mixing games can change the gems, containers, animals and enemies you see.";

    /// <summary>The two basic sources for a new Year of the Dragon ground.</summary>
    internal static readonly string[] YotdObjectsChoices =
    [
        "Rearrange Year of the Dragon objects",
        "Mix objects from all three games",
    ];

    /// <summary>Why a Year of the Dragon level's new ground can't swim: Spyro's swimming moves come with the levels that
    /// have swimming water.</summary>
    internal static string YotdNoSwimming(string level) =>
        $"Spyro can't swim in {level}. In Year of the Dragon, Spyro swims only in levels whose own pieces of him include his swimming moves: of the levels that can take a random level, Sunny Villa, Seashell Shore, Bamboo Terrace, Lost Fleet, Crystal Islands and Dino Mines. Open one of those to make a level with swimming.";

    /// <summary>The nearest level of the same homeworld (else any) that can take a new ground.</summary>
    private static YearOfTheDragonLevel? NearestYotdLevel(YearOfTheDragonLevel from) =>
        YearOfTheDragonLevels.All.Where(l => YearOfTheDragonTerrainCompiler.Refusal(l) == null)
            .OrderBy(l => l.Index / 9 == from.Index / 9 ? 0 : 1).ThenBy(l => Math.Abs(l.Index - from.Index)).FirstOrDefault();

    internal async Task NewYotdGroundAsync()
    {
        const string command = "Random Level Here";
        if (_yotdSource?.Disc is not { } disc)
        {
            await ShowYotdNoticeAsync(command, "Open your Spyro: Year of the Dragon disc first (☰ › Open Game…), then open one of its levels.");
            return;
        }
        if (_yotdArea is not { } area)
        {
            await ShowYotdNoticeAsync(command, "Open one of Year of the Dragon's levels first (Sunny Villa, Cloud Spires…, in Your game on the left): its ground is the one replaced.");
            return;
        }
        var level = YearOfTheDragonLevels.All[area.Level];
        byte[] entry;
        try { entry = await Task.Run(() => YearOfTheDragonLevels.ReadEntry(disc, level)); }
        catch (Exception e) when (e is InvalidDataException or IOException) { await ShowYotdNoticeAsync(command, e.Message); return; }
        if (YearOfTheDragonTerrainCompiler.Refusal(level, entry) is { } why)
        {
            // Offer the nearest level that can take a new ground (one of the homeworld's own, say).
            if (NearestYotdLevel(level) is not { } nearest || _yotdSource.Areas.FirstOrDefault(a => a.Level == nearest.Index && a.Main) is not { } row)
            {
                await ShowYotdNoticeAsync(command, why);
                return;
            }
            if (await ShowYotdNoticeAsync($"{level.Name} can't take a new ground", why + $" {nearest.Name} can: open it and make one there?", $"Open {nearest.Name}", "Cancel") != 0) return;
            await OpenYotdAreaAsync(row);
            if (_yotdArea?.Level != nearest.Index) return;
            level = nearest;
            entry = await Task.Run(() => YearOfTheDragonLevels.ReadEntry(disc, level));
        }
        else if (!area.Main && _yotdSource.Areas.FirstOrDefault(a => a.Level == area.Level && a.Main) is { } mainRow)
        {
            // The main area's ground is the one replaced: show it.
            await OpenYotdAreaAsync(mainRow);
            if (_yotdArea?.Level != level.Index) return;
        }
        var grounds = YotdGrounds(level, entry);
        RandomLevelChoice? choice; RandomLevelResult? preview = null;
        bool replaceTasks = YearOfTheDragonRandomGameLogic.KeepsOwnGround(level) != null;
        YotdTerrainCompileResult? prepared = null;
        var catalog = _retailCatalog;
        string spyro1Image = ResolveUniversalSourceDisc();
        if (YotdGroundChoiceForTesting != null) choice = YotdGroundChoiceForTesting();
        else (choice, preview) = await RandomLevelWindowAsync(false, null, new YotdRandomHost(level, grounds,
            (made, seed) => prepared = CompileYotdLayout(disc, level, catalog, spyro1Image, made, seed, replaceTasks, false)));
        if (choice == null || _yotdArea?.Level != level.Index || _yotdSource?.Disc != disc) return;
        await MakeYotdGroundAsync(level, entry, grounds, choice, preview, quiet: false,
            everythingNew: replaceTasks, prepared: preview == null ? null : prepared);
    }

    // Check the exact same mission replacements, doorways and return routes for a
    // preview as for a campaign. This builds detached data and never edits a project.
    private static YotdTerrainCompileResult CompileYotdLayout(YearOfTheDragonDisc disc, YearOfTheDragonLevel level,
        LevelCatalog catalog, string spyro1Image, RandomLevelResult made, long seed, bool everythingNew, bool requireChase)
    {
        var compiled = RimWalls.Fit(made.Scene, ground => YearOfTheDragonTerrainCompiler.Compile(disc, level, ground, new YotdTerrainCompileOptions
        {
            MaterialColour = Spyro2CrossoverScenes.Spyro1Colours(catalog), Seed = seed,
            Name = $"a random level ({made.Scene.Name}, seed {seed})", Doorways = YearOfTheDragonSubDoorways.Places(level, made),
            EverythingNew = everythingNew, MaterialPicture = Spyro2TerrainCompiler.Pictures(File.Exists(spyro1Image) ? spyro1Image : null),
        }));
        if (requireChase && compiled.Ground.ThiefChases is not { Count: > 0 })
            throw new InvalidDataException("The thief needs a wider stretch of connected ground.");
        compiled.Ground.CheckCompletion = true;
        var broken = YearOfTheDragonRandomGameLogic.Breaks(level, compiled.Ground);
        if (broken.Count > 0) throw new InvalidDataException($"{level.Name} needs another layout. {broken[0].Why}");
        return compiled;
    }

    /// <summary>The level's kinds of liquid ground (null: they can't be read).</summary>
    private static IReadOnlyList<Spyro2Ground>? YotdGrounds(YearOfTheDragonLevel level, byte[] entry)
    {
        try { return YearOfTheDragonTerrainCompiler.Grounds(level, entry, YearOfTheDragonTerrainCompiler.Terrain(level, entry)); }
        catch (InvalidDataException) { return null; }
    }

    /// <summary>Makes the random level of <paramref name="choice"/> and puts it in <paramref name="level"/>'s main area as its
    /// new ground, its objects placed afresh over it (and, with <see cref="RandomLevelChoice.YotdAllGames"/>, some swapped for
    /// the other games' kinds). Null when it could not be made or the game could not take it (nothing changes then; the status
    /// line says why, and a window too unless <paramref name="quiet"/>: Random Game makes the levels one after another).</summary>
    internal async Task<YotdGroundMade?> MakeYotdGroundAsync(YearOfTheDragonLevel level, byte[] entry, IReadOnlyList<Spyro2Ground>? grounds, RandomLevelChoice choice, RandomLevelResult? preview, bool quiet, bool everythingNew = false,
        YotdRandomGameOptions? campaign = null, bool requireChase = false, YotdTerrainCompileResult? prepared = null)
    {
        if (_yotdSource?.Disc is not { } disc) return null;
        SaveYotdEdits();
        var catalog = _retailCatalog;
        string spyro1Image = ResolveUniversalSourceDisc();
        var lookSource = RandomLevelLookSource();
        RandomLevelLooks? looks = null;
        if (UsesCrossGameLooks(choice.Options))
        {
            looks = await RandomLevelLooksAsync(new Progress<string>(_ => _yotdStatus.Text = MeasuringLooksWords));
            if (_yotdArea?.Level != level.Index) return null;
        }
        _yotdStatus.Text = "Reading the games' own buildings, trees and rocks…";
        var scenery = await RandomLevelSceneryAsync(new Progress<string>(_ => _yotdStatus.Text = ReadingSceneryWords));
        if (_yotdArea?.Level != level.Index) return null;
        _yotdStatus.Text = $"Making {level.Name}'s new ground (this can take a minute)…";
        EditorDiagnostics.RecordAction("Year of the Dragon: Random Level Here", $"{level.Name} seed {choice.Options.Seed}");
        YotdTerrainCompileResult result; string name, scene; string? liquidNote = null, look; NewSongMood songMood = default;
        try
        {
            (result, name, scene, look) = await Task.Run(() =>
            {
                (var options, liquidNote) = YotdGroundOptions(choice.Options, level, grounds);
                var made = preview ?? RandomLevelGenerator.Generate(options, catalog, compile: false, source: lookSource, scenery: scenery, looks: looks);
                _lastGroundPlaces = PlacesOf(made);
                string what = $"a random level ({made.Scene.Name}, seed {options.Seed})";
                var compiled = prepared ?? CompileYotdLayout(disc, level, catalog, spyro1Image, made, options.Seed, everythingNew, requireChase);
                songMood = made.Report.SongMood;
                return (compiled, what, made.Scene.Name, made.Report.Theme);
            });
        }
        catch (Exception e) when (e is InvalidDataException or IOException or InvalidOperationException or ArgumentException)
        {
            if (quiet) _yotdStatus.Text = $"{level.Name} can't take that ground: {e.Message}";
            else await ShowYotdNoticeAsync($"{level.Name} can't take that ground", e.Message);
            return null;
        }
        if (_yotdArea?.Level != level.Index) return null;
        RememberYotdUndo();
        var main = _yotdEdits.For(new YearOfTheDragonArea(level, 0));
        var leaving = YotdGroundGoes(level, main);
        result.ApplyTo(main);
        YotdPowersFollow(level, main, leaving.Start);
        // The whole level as written (memory with its other changes): taken back at once when the game could not take it.
        // (Every check Create BIN makes, the way to its eggs and gems included.)
        if (YotdLevelRefusal(level, campaign: campaign) is { } refused)
        {
            TakeBackYotdChange(refused);
            if (!quiet) await ShowYotdNoticeAsync("That can't go in", refused);
            return null;
        }
        var mixed = choice.YotdAllGames || choice.GemSource is RandomGemSource.SpyroTheDragon or RandomGemSource.Mixed
            ? await MixYotdForeignAsync(level, entry, main, choice.Options.Seed, choice.YotdAllGames, choice.GemSource, campaign, choice.Sources) : null;
        // The look's own sky (a look of any of the three games: MainWindow.Spyro1Skies.cs), unless the level keeps its own.
        string? skyNote = choice.Spyro2OwnSky ? null : await GiveYotdLookSkyAsync(level, look, looks);
        // Everything placed on the new ground stands on it as the game stands its own (MainWindow.Grounding.cs).
        LastYotdGrounding = GroundYotd(new YearOfTheDragonArea(level, 0));
        // A metal chest at the foot of each supercharge track (MainWindow.Supercharge.cs).
        string? chests = await GiveYotdMetalChestsAsync(level, entry);
        string? powerChests = YotdPowerChestsFollow(level, _yotdEdits.For(new YearOfTheDragonArea(level, 0)), leaving);
        // Everything in and stood on the floor: Create BIN's checks once more, before the level counts as made.
        if (quiet && YotdLevelRefusal(level, campaign: campaign) is { } off)
        {
            TakeBackYotdChange(off);
            return null;
        }
        // A brand-new song (MainWindow.NewSongs.cs), or one from the mix's games.
        string? songNote = null;
        if (campaign == null && choice.NewSongSounds is { } newSounds)
        {
            var brandNew = NewSongChooser.For(choice.Options.Seed, songMood, newSounds);
            try
            {
                YearOfTheDragonSongs.SetOtherSong(_yotdEdits, level, brandNew.TrackId);
                songNote = $"It plays {brandNew.Name}, a song nobody has heard (Look › Music plays and changes it).";
            }
            catch (InvalidDataException e) { songNote = e.Message; }
        }
        else if (campaign == null && choice.Sources is { } sources)
            YotdRandomGame.SetSongs(_yotdEdits, [level], YotdSongShuffle.AllGames, choice.Options.Seed,
                File.Exists(ResolveUniversalSourceDisc()), !string.IsNullOrEmpty(Spyro.Editor.Core.Spyro2.Spyro2DiscLocator.Find(_workspace)), sources);
        YotdChanged();
        if (_yotdSource.Areas.FirstOrDefault(a => a.Level == level.Index && a.Main) is { } shownRow) await OpenYotdAreaAsync(shownRow);
        var r = result.Report;
        List<string> notes = [.. r.Notes];
        if (liquidNote != null) notes.Add(liquidNote);
        if (skyNote != null) notes.Add(skyNote);
        if (songNote != null) notes.Add(songNote);
        if (mixed != null) notes.AddRange(mixed.Notes);
        if (chests != null) notes.Add(chests);
        if (powerChests != null) notes.Add(powerChests);
        if (choice.Dragons.HasValue || choice.Orbs.HasValue)
            if (await SpreadYotdObjectivesAsync(level, choice.Options.Seed, choice.Dragons ?? 0, choice.Orbs ?? 0) is { } objectives)
                notes.Add(objectives);
        // The fly-in asked for (MainWindow.YearOfTheDragonFlyIn.cs).
        if (choice.FlyIn && GiveYotdFlyIn([level.Index]) is var (flying, without))
            notes.Add(flying > 0 ? "Spyro flies in when he enters it (Look › Fly-in turns it off)." : without.Count > 0 ? without[0] + "." : "");
        // (What was brought and placed after the check above, checked too: said here rather than first by Create BIN.)
        if (!quiet && YotdLevelRefusal(level) is { } left) notes.Add($"Create BIN can't put it in as it is: {left}");
        _yotdStatus.Text = $"{level.Name} has a new ground: {name}, {r.Faces:N0} faces. " + string.Join(" ", notes) + " Create BIN puts it in the game; ☰ › Restore Before Clear… puts its own ground back.";
        return new YotdGroundMade(scene, look, r.Faces, notes, mixed, songMood);
    }

    /// <summary>Why the level as edited can't go into the game (every check Create BIN makes for it, its gems adding up
    /// included; null: it can).</summary>
    private string? YotdLevelRefusal(YearOfTheDragonLevel level, YotdEdits? all = null, YotdRandomGameOptions? campaign = null)
    {
        if (_yotdSource == null) return null;
        try
        {
            var selected = all ?? _yotdEdits;
            var edits = selected.OfLevel(level.Index);
            var refusal = _yotdSource.Disc is { } disc
                ? YearOfTheDragonExport.CampaignRefusal(disc, level, selected, _yotdSource.Foreign,
                    (campaign?.Dragons ?? 0) + (campaign?.Orbs ?? 0))
                : _yotdSource.Refusal(level.Index, edits);
            if (refusal != null) return refusal;
            return _yotdSource.LevelGems(level.Index, edits) is { } gems && gems.Now != gems.Release
                ? $"{level.Name}'s placed gems would add up to {gems.Now}, not {gems.Release}." : null;
        }
        catch (Exception e) when (e is IOException or InvalidDataException) { return e.Message; }
    }

    /// <summary>Takes back the last change (it could not go in) without a window; true (for chaining).</summary>
    private bool TakeBackYotdChange(string why)
    {
        if (_yotdUndo.Count > 0) RestoreYotdUndo();
        RebuildYotdRows();
        RefreshYotdPanels();
        _yotdStatus.Text = why;
        EditorDiagnostics.RecordAction("Year of the Dragon: taken back", why);
        return true;
    }

    /// <summary>Swaps some of the level's main-area objects for the other games' kinds (as many roles as the level has memory
    /// for: <see cref="YearOfTheDragonRandomObjects.MixWithin"/>, tried on a copy of the edits off the window's thread, then
    /// put into <paramref name="main"/>); null without a game.</summary>
    private async Task<YotdObjectsReport?> MixYotdForeignAsync(YearOfTheDragonLevel level, byte[] entry, YotdAreaEdits main, long seed, bool mixObjects, RandomGemSource gemSource, YotdRandomGameOptions? campaign, RandomSources? sources)
    {
        if (_yotdSource is not { } source) return null;
        var row = source.Areas.FirstOrDefault(a => a.Level == level.Index && a.Main) ?? new YotdAreaRow(level.Index, 0, level.Name, YearOfTheDragonAreas.Homeworld(level), "level") { LevelName = level.Name };
        _yotdStatus.Text = $"Bringing Spyro the Dragon's and Spyro 2's kinds into {level.Name}…";
        var trial = YotdEdits.FromJson(_yotdEdits.ToJson());
        var trialMain = trial.For(new YearOfTheDragonArea(level, 0));
        try
        {
            var (report, refused) = await Task.Run(() =>
            {
                var choices = source.ForeignChoices(row);
                var objects = YearOfTheDragonAreaData.Parse(new YearOfTheDragonArea(level, 0), entry).Objects;
                bool hunt = sources != null && (sources.Extras & (BonusAssets.Signs | BonusAssets.DragonflyEggs)) != 0;
                float fall = hunt && source.Disc is { } disc ? YearOfTheDragonTerrainCompiler.FallHeight(disc.Executable(), level) : 0;
                return YearOfTheDragonRandomObjects.MixWithin(trialMain, objects, choices, seed, () => YotdLevelRefusal(level, trial, campaign), mixObjects, gemSource, sources,
                    hunt || mixObjects ? YearOfTheDragonRandomObjects.MainArea(level, entry, trialMain) : null, fall);   // (its ground says where a chest can be opened)
            });
            main.Objects = trialMain.Objects; main.Foreign = trialMain.Foreign;
            if (refused.Count > 0) EditorDiagnostics.RecordAction("Year of the Dragon: fewer kinds of other games", $"{level.Name}: {string.Join(" | ", refused)}");
            return refused.Count > 0 && report.Swapped + report.Placed > 0
                ? report with { Notes = [.. report.Notes, "Fewer of the other games' kinds came in than asked: the level has no room for more."] }
                : refused.Count > 0 ? report with { Notes = ["The other games' kinds could not come in: " + refused[^1]] } : report;
        }
        catch (Exception e) when (e is IOException or InvalidDataException or ArgumentException)
        {
            EditorDiagnostics.RecordException($"Year of the Dragon: other games' kinds in {level.Name}", e);
            return new(0, 0, [], ["The other games' kinds could not come in: " + e.Message]);
        }
    }

    /// <summary>The level's own ground again, with its objects and start as the game has them (copies added stay).</summary>
    internal async Task PutBackYotdGroundAsync()
    {
        if (_yotdArea is not { } area || _yotdEdits.Find(area.Level, 0) is not { NewGround: not null } main) { _yotdStatus.Text = "This level has its own ground."; return; }
        RememberYotdUndo();
        // The other games' objects swapped in for its own go with the ground (its own come back); those added stay.
        var level = YearOfTheDragonLevels.All[area.Level];
        var leaving = YotdGroundGoes(level, main);
        main.NewGround = null;
        main.Objects.Clear();
        main.Start = null;
        YotdPowersFollow(level, main, leaving.Start);
        YotdPowerChestsFollow(level, main, leaving);
        // A sky chosen for the new ground may need more memory than the level's own ground leaves: its own sky comes back too then.
        bool ownSky = false;
        if (_yotdEdits.Looks.FirstOrDefault(x => x.Level == level.Index) is { Sky: { } sky } look && YotdLevelRefusal(level) != null)
        {
            look.Sky = null;
            ownSky = YotdLevelRefusal(level) is null;
            if (!ownSky) look.Sky = sky;
        }
        YotdChanged();
        if (_yotdSource?.Areas.FirstOrDefault(a => a.Level == area.Level && a.Main) is { } row) await OpenYotdAreaAsync(row);
        _yotdStatus.Text = $"{area.LevelName} has its own ground again, with its objects and start where the game has them."
            + (ownSky ? " Its own sky is back too: with this ground the level has no memory for the other one." : "");
    }
}
