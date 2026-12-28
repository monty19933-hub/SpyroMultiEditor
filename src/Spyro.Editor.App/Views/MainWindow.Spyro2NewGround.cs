using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Scene;
using Spyro.Editor.Core.Spyro2;

using Spyro.Editor.Core.Music.NewSongs;

namespace Spyro.Editor.App.Views;

/// <summary>Create on the Spyro 2 tab: the open level gets a whole new ground (<see cref="Spyro2TerrainCompiler"/>), a
/// random level's or one of Spyro the Dragon's levels', keeping its textures (each new face takes the level's own texture
/// nearest in colour), sky, sounds and the code of its objects. Its objects stay where they still stand, or move onto the
/// nearest open floor (so its gems still add up), or all go. A random level made here follows Spyro 2's swimming rule;
/// a Spyro the Dragon level keeps its own (Spyro can't swim in it: its water is sinking or deadly ground).</summary>
public partial class MainWindow
{
    /// <summary>What the new-ground window asked for: a random level's options (or a Spyro the Dragon level's key), what
    /// becomes of the level's objects; then whether to fill it with random objects, keep its own sky, the song it plays
    /// (null: its own) and the window's preview (the level itself when nothing changed since).</summary>
    internal sealed record Spyro2GroundChoice(RandomLevelOptions? Random, string? Spyro1Key, Spyro2ObjectsOnNewGround Objects,
        bool FillIn = false, bool OwnSky = false, int? Song = null, RandomLevelResult? Preview = null, int? Spyro1Song = null)
    {
        /// <summary>The level gets a fly-in like Spyro the Dragon's (MainWindow.Spyro2FlyIn.cs).</summary>
        public bool FlyIn { get; init; }
        public int? Dragons { get; init; }
        public int? Eggs { get; init; }
        // Null leaves the choice to the level's look. False uses this game's objects.
        public bool? MixObjects { get; init; }
        public bool MixYotdObjects { get; init; }
        public RandomSources? Sources { get; init; }
        public RandomGemSource GemSource { get; init; }
        /// <summary>Filled with the level's own objects only, arranged over the new ground: they take no memory (a homeworld with
        /// none left for the other games' kinds, whose own used to stay where they happened to stand).</summary>
        public bool OwnKinds { get; init; }
        /// <summary>The level plays a brand-new song made from its seed with these games' sounds (MainWindow.NewSongs.cs).</summary>
        public NewSongGame? NewSongSounds { get; init; }
    }
    /// <summary>Tests: answers the new-ground window (null: cancel).</summary>
    internal Func<Spyro2GroundChoice?>? Spyro2GroundChoiceForTesting { get; set; }

    private Button BuildSpyro2CreateMenu()
    {
        var create = BuildActionMenu("Create", "Spyro2CreateMenu", Spyro2CreateActions());
        ToolTip.SetTip(create, "Give the open Spyro 2 level a new ground (a random level's, or one of Spyro the Dragon's levels'), make the whole game anew, or add a homeworld.");
        return create;
    }

    /// <summary>A random level's options for a Spyro 2 level's new ground: its liquids only of the kinds the level has
    /// (Spyro 2 sinks, burns or swims Spyro only in levels made with them: otherwise the new ground's water would be plain
    /// ground Spyro walks on); none at all: no rivers and pools, said in <c>Note</c>. Unknown grounds (no disc): as asked.</summary>
    internal static (RandomLevelOptions Options, string? Note) Spyro2GroundOptions(RandomLevelOptions options, Spyro2Level level, IReadOnlyList<Spyro2Ground>? grounds)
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
            // Lakes to swim in only where Spyro 2 swims Spyro (its swimming moves come with the level).
            if (!swim) options = options with { Swimming = false };
        }
        // A homeworld's random level keeps a place for each doorway and for its boss's door (Spyro2Homeworlds).
        return (options with { ForGame = SceneryGame.Spyro2, HostLevel = level.Name, Doorways = Spyro2Homeworlds.Places(level), DoorwayLooks = options.DoorwayLooks ?? Spyro2Homeworlds.Behind(level) }, note);
    }

    /// <summary>Why the open level can't take a new ground (null: it can). A homeworld takes a random level's (each doorway
    /// stands in it, Spyro2Homeworlds), not another game's level (<paramref name="random"/> false: it has no places for them).</summary>
    private string? Spyro2NewGroundRefusal(Spyro2Level level, bool random = true) => level.Kind switch
    {
        Spyro2LevelKind.Level => null,
        Spyro2LevelKind.Homeworld when Spyro2Homeworlds.Takes(level) && random => null,
        Spyro2LevelKind.Homeworld => $"{level.Name} is a homeworld: its doorways are part of its ground, and only a random level keeps a place for each of them (Create › Random Level…). Choose one of its levels for another game's ground.",
        _ => $"{level.Name} can't take a new ground yet: only the game's ordinary levels and homeworlds can (not speedways, bosses or bonus levels).",
    };

    /// <param name="given">The choice made already (Create › Random Game… on this tab): no window, and what stops it is said
    /// in the status line instead of a window. Returns whether the level got its new ground.</param>
    /// <param name="blank">☰ › Start Blank in Current Level…: a blank ground (<see cref="BlankGround"/>) in the level's place,
    /// asked for in a window of its own (MainWindow.OtherGamesMenus.cs).</param>
    internal async Task<bool> NewSpyro2GroundAsync(bool random, Spyro2GroundChoice? given = null, bool blank = false)
    {
        string command = blank ? "Start Blank" : random ? "Random Level Here" : "New Level from Spyro the Dragon";
        const string noDisc = "Open your Spyro 2: Ripto's Rage! disc first (☰ › Open Game…), then open one of its levels in Your game.";
        if (_spyro2Source == null)
        {
            await ShowSpyro2NoticeAsync(command, noDisc);
            return false;
        }
        if (CurrentSpyro2Level() is not { } level || _spyro2Level is null)
        {
            await ShowSpyro2NoticeAsync(command, "Open one of Spyro 2's levels first (Glimmer, Idol Springs…, in Your game on the left): its ground is the one replaced.");
            return false;
        }
        if (given != null && Spyro2NewGroundRefusal(level, random) is { } refused) { _spyro2Status.Text = refused; return false; }
        if (Spyro2NewGroundRefusal(level, random) is { } why)
        {
            // Offer the nearest level that can take a new ground (a homeworld's own first level, say).
            if (NearestSpyro2Level(level, l => Spyro2NewGroundRefusal(l, random) == null) is not { } nearest)
            {
                await ShowSpyro2NoticeAsync(command, why);
                return false;
            }
            if (await ShowSpyro2NoticeAsync($"{level.Name} can't take a new ground", why + $" {nearest.Name} can: open it and make one there?", $"Open {nearest.Name}", "Cancel") != 0) return false;
            if (!await OpenSpyro2LevelByIndexAsync(nearest.Index)) return false;
            level = CurrentSpyro2Level()!;
        }
        if (_spyro2Source?.Disc is not { } disc)
        {
            await ShowSpyro2NoticeAsync(command, noDisc);
            return false;
        }
        var row = _spyro2Level!;
        var choice = given ?? (blank ? await Spyro2StartBlankChoiceAsync(level) : Spyro2GroundChoiceForTesting != null ? Spyro2GroundChoiceForTesting() : await ShowSpyro2GroundDialogAsync(random, level));
        if (choice == null || CurrentSpyro2Level()?.Index != level.Index) return false;
        SaveSpyro2Edits();
        var catalog = _retailCatalog;
        string? spyro1Path = choice.Spyro1Key is { } key ? FindCachedTerrainOverlayPath(key) : null;
        if (choice.Random == null && (spyro1Path == null || !File.Exists(spyro1Path)))
        {
            await ShowSpyro2NoticeAsync(command, "That Spyro the Dragon level hasn't been read yet: open it once on Spyro the Dragon's tab, then try again.");
            return false;
        }
        var lookSource = choice.Random != null ? RandomLevelLookSource() : null;
        // Spyro 2's looks (measured from this disc the first time) and mixes of both games' looks.
        RandomLevelLooks? looks = null;
        if (choice.Random is { } wanted && UsesCrossGameLooks(wanted))
        {
            looks = await RandomLevelLooksAsync(new Progress<string>(_ => _spyro2Status.Text = "Measuring Spyro 2's and Year of the Dragon's levels' looks from your discs (only the first time)…"));
            if (CurrentSpyro2Level()?.Index != level.Index) return false;
        }
        // The games' own trees and rocks (read from the discs the first time): the level's own keep its own textures.
        SceneryLibrary? scenery = null;
        if (choice.Random != null)
        {
            _spyro2Status.Text = "Reading the games' own buildings, trees and rocks…";
            scenery = await RandomLevelSceneryAsync(new Progress<string>(_ => _spyro2Status.Text = "Reading the games' own buildings, trees and rocks from your discs (only the first time)…"));
            if (CurrentSpyro2Level()?.Index != level.Index) return false;
        }
        // The new ground brings its own pictures (Spyro the Dragon's textures read from the original disc); what doesn't fit
        // the level's texture memory takes the level's own texture nearest in colour.
        string spyro1Image = ResolveUniversalSourceDisc();
        _spyro2Status.Text = $"Making {level.Name}'s new ground (this can take a minute)…";
        Spyro2TerrainCompileResult result; string name; string? liquidNote = null, sceneryNote = null, lookNote = null, lookTitle = null, skyFrom = null;
        _spyro2LastGroundLook = null; _lastGroundPlaces = null; _spyro2LastSongMood = null;
        NewSongMood? songMood = null;
        bool fillBoth = false, fillYotd = false;
        Spyro.Editor.Core.Sky.OtherGameSky? otherSky = null; // a Year of the Dragon look's own sky (Spyro2OtherSkies)
        string? noSky = null; // why a Spyro the Dragon look's sky could not come (MainWindow.Spyro1Skies.cs)
        try
        {
            (result, name) = await Task.Run(() =>
            {
                SceneDocument scene; string what; Spyro2WaterRule water; RandomLevelResult? homeMade = null;
                if (choice.Random is { } asked)
                {
                    // Liquids only of the kinds the level has; the window's preview is the level itself when it was
                    // made with the same choices.
                    (var options, liquidNote) = Spyro2GroundOptions(asked, level, Spyro2TerrainMap.Read(disc, level).Grounds);
                    if (blank) liquidNote = null;   // (a blank ground has no rivers or pools to speak of)
                    var made = choice.Preview is { } shown && (options.Doorways == 0 || shown.Doorways.Count > 0) ? shown : RandomLevelGenerator.Generate(options, catalog, compile: false, source: lookSource, scenery: scenery, looks: looks);
                    if (Spyro2Homeworlds.Takes(level)) homeMade = made;
                    _lastGroundPlaces = PlacesOf(made);
                    songMood = made.Report.SongMood;
                    fillBoth = made.Report.LookGame != SceneryGame.Spyro2 || RandomLevelLooks.IsMixKey(made.Report.Theme);
                    // (In a look of Year of the Dragon, or a mix with one, all three games' objects.)
                    fillYotd = made.Report.LookGame == SceneryGame.YearOfTheDragon || RandomLevelLooks.IsMixKey(made.Report.Theme) && RandomLevelLooks.NeedsYotd(made.Report.Theme, null);
                    sceneryNote = made.Report.Notes.FirstOrDefault(n => n.StartsWith("The games' own scenery", StringComparison.Ordinal));
                    // A look of another game: what it gave, in words, and the Spyro 2 level whose sky goes with it.
                    if (made.Report.LookGame is SceneryGame.Spyro2 or SceneryGame.YearOfTheDragon || RandomLevelLooks.IsMixKey(made.Report.Theme))
                    {
                        // (The look's own name is kept as it is: a sentence cut at its first full stop named
                        // "Sgt. Byrd's Base" "Sgt".)
                        lookTitle = looks?.Find(made.Report.Theme)?.Title ?? made.Report.Theme;
                        lookNote = $"In the style of {lookTitle}." +
                            (made.Report.Notes.FirstOrDefault(n => n.Contains("came with", StringComparison.Ordinal)) is { } kept ? " " + kept : "") +
                            (made.Report.Notes.FirstOrDefault(n => n.StartsWith("Spyro 2's looks are measured", StringComparison.Ordinal) || n.StartsWith("Year of the Dragon's looks are measured", StringComparison.Ordinal)) is { } missing ? " " + missing : "");
                    }
                    if (!choice.OwnSky && made.Report.Spyro2Level is { } other && !string.Equals(other, level.Name, StringComparison.OrdinalIgnoreCase)) skyFrom = other;
                    // A look of Year of the Dragon (or a mix with its floors) brings that level's own sky, kept beside the looks.
                    if (!choice.OwnSky && skyFrom == null && looks?.Find(made.Report.Theme) is { NativeSky: { } nativeSky, YotdLevel: { } yotdName }
                        && Spyro.Editor.Core.YearOfTheDragon.YearOfTheDragonLevels.All.FirstOrDefault(l => l.Name == yotdName) is { } yotdLevel)
                        otherSky = Spyro2OtherSkies.FromYotdCache(nativeSky, yotdLevel.Index, yotdName);
                    // A look of Spyro the Dragon (or a mix with its floors) brings its level's sky, turned into Spyro 2's sky layout.
                    if (!choice.OwnSky && skyFrom == null && otherSky == null) (otherSky, noSky) = Spyro1LookSky(looks, made.Report.Theme, spyro1Image);
                    scene = made.Scene; what = blank ? BlankGroundWords : $"a random level ({made.Scene.Name}, seed {options.Seed})"; water = Spyro2WaterRule.Swim;
                }
                else
                {
                    var def = catalog.FindByKey(choice.Spyro1Key!) ?? throw new InvalidDataException($"Spyro the Dragon has no level {choice.Spyro1Key}.");
                    // Its water, ooze and lava as Spyro the Dragon keeps them (on its collision), deadly as there (HurtWater).
                    scene = Spyro2CrossoverScenes.FromSpyro1(GeometryOverlayLoader.LoadFirstCandidate(spyro1Path!), def.DisplayName, def.SourceWadEntry,
                        liquids: Spyro1Liquids.FromDisc(spyro1Image, def.SourceWadEntry, def.DisplayName), levelKey: def.Key);
                    what = $"Spyro the Dragon's {def.DisplayName}"; water = Spyro2WaterRule.Sink;
                    // It brings its own sky too, turned into Spyro 2's sky layout.
                    if (!choice.OwnSky) (otherSky, noSky) = Spyro1SkyOf(def.Key, spyro1Image);
                }
                var compiled = RimWalls.Fit(scene, ground => Spyro2TerrainCompiler.Compile(disc, level, ground, new Spyro2TerrainCompileOptions
                {
                    MaterialColour = Spyro2CrossoverScenes.Spyro1Colours(catalog), Water = water, Objects = choice.Objects, Name = what,
                    MaterialPicture = Spyro2TerrainCompiler.Pictures(File.Exists(spyro1Image) ? spyro1Image : null),
                    // A homeworld: a place for each doorway and its boss's door (more on its open floor when the level kept too few).
                    Doorways = homeMade is { } home ? Spyro2Homeworlds.PlacesFor(home, Spyro2Homeworlds.Places(level)) : null,
                }));
                return (compiled, what);
            });
        }
        catch (Exception e) when (e is InvalidDataException or IOException or System.Text.Json.JsonException)
        {
            if (given != null) { _spyro2Status.Text = $"{level.Name} can't take that ground: {e.Message}"; return false; }
            await ShowSpyro2NoticeAsync($"{level.Name} can't take that ground", e.Message);
            return false;
        }
        if (CurrentSpyro2Level()?.Index != level.Index) return false;
        result.Ground.CheckCompletion = random && !blank && choice.Objects == Spyro2ObjectsOnNewGround.KeepStanding;
        // Random Game performs this after dealing its levels. A single layout needs its own
        // mission pass. Keep the previous level intact if the complete replacement cannot fit.
        bool single = given == null && result.Ground.CheckCompletion;
        var previousLevel = single ? Spyro2Edits.FromJson(_spyro2Edits.ToJson()).Find(level.Index) : null;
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
        // Another new ground: laid out for the level's objects as they were before the first one. Where that ground had put
        // them, or taken them out, says nothing about this one (made again the same way, a level came out different).
        else (levelEdits.Objects, levelEdits.Start) = Spyro2BeforeNewGround(level);
        Spyro2Supercharge.TakeOutTrackBoxes(levelEdits, SuperchargeGround.Runs(Spyro2Supercharge.Tracks(levelEdits.NewGround, null, level.Name)));
        // (What an earlier filling brought goes first, or what it stood for would come back after the new ground had put it away.)
        if (choice.FillIn) Spyro2Scatter.TakeOutBrought(levelEdits);
        // (So do the rewards and objectives given for the last ground: this one gets its own once it is filled.)
        if (result.Ground.CheckCompletion) Spyro2Rewards.Clear(levelEdits);
        result.ApplyTo(levelEdits);
        // The objects the new ground moved, stood on it as the game stands its own (MainWindow.Grounding.cs).
        GroundSpyro2(level);
        // A look of another Spyro 2 level brings that level's sky, where this level has the memory for it.
        string? skyNote = null;
        if (skyFrom != null)
        {
            var from = Spyro2Levels.Find(skyFrom);
            var withSky = Spyro2Edits.FromJson(_spyro2Edits.ToJson());
            Spyro2LookEditing.SetSky(withSky, level, from);
            var spyro1 = Spyro2Spyro1Library();
            string? refusal = await Task.Run(() => Spyro2Export.Refusal(disc, level, withSky.For(level), spyro1));
            if (refusal == null) { Spyro2LookEditing.SetSky(_spyro2Edits, level, from); skyNote = $"It has {Spyro2LookWriter.Possessive(from.Name)} sky (Look › Sky changes it)."; }
            else skyNote = $"It keeps its own sky: {refusal}";
        }
        else if (otherSky != null)
        {
            var withSky = Spyro2Edits.FromJson(_spyro2Edits.ToJson());
            Spyro2OtherSkies.SetSky(withSky, level, otherSky);
            var spyro1 = Spyro2Spyro1Library();
            string? refusal = await Task.Run(() => Spyro2Export.Refusal(disc, level, withSky.For(level), spyro1));
            if (refusal == null) { Spyro2OtherSkies.SetSky(_spyro2Edits, level, otherSky); skyNote = $"It has the sky of {otherSky.Name} (Look › Sky changes it)."; }
            else skyNote = $"It keeps its own sky: {refusal}";
        }
        else if (noSky != null) skyNote = $"It keeps its own sky: {noSky}";
        // The song asked for (null: its own).
        string? songNote = null;
        if (choice.Song is int song)
            try
            {
                Spyro2LookEditing.SetSong(_spyro2Edits, level, song == Spyro2Music.ReleaseLevelSongs[level.TemplateIndex] ? null : song);
                songNote = $"It plays {Spyro2Look.Songs.FirstOrDefault(t => t.Number == song)?.Name ?? $"song {song}"} (Look › Music changes it).";
            }
            catch (InvalidDataException e) { songNote = e.Message; }
        // Or one of Spyro the Dragon's, copied from its disc onto the end of the Spyro 2 disc at Create BIN.
        if (choice.Spyro1Song is int track)
            try
            {
                Spyro2LookEditing.SetSpyro1Song(_spyro2Edits, level, track);
                songNote = $"It plays {Spyro2SongsFromSpyro1.SongName(track)} (Look › Music changes it).";
            }
            catch (InvalidDataException e) { songNote = e.Message; }
        _spyro2LastSongMood = songMood;
        // Or a brand-new one, made from the seed in the mood of what the level looks like.
        if (choice.NewSongSounds is { } newSounds && choice.Random is { } seeded && songMood is { } mood)
        {
            var brandNew = NewSongChooser.For(seeded.Seed, mood, newSounds);
            try
            {
                Spyro2LookEditing.SetSpyro1Song(_spyro2Edits, level, brandNew.TrackId);
                songNote = $"It plays {brandNew.Name}, a song nobody has heard (Look › Music plays and changes it).";
            }
            catch (InvalidDataException e) { songNote = e.Message; }
        }
        // The fly-in asked for (MainWindow.Spyro2FlyIn.cs).
        if (choice.FlyIn && await GiveSpyro2FlyInAsync([level.Index]) is var (flying, without))
        {
            if (flying > 0) songNote = (songNote != null ? songNote + " " : "") + "Spyro flies in when he enters it (Look › Fly-in turns it off).";
            else if (without.Count > 0) songNote = (songNote != null ? songNote + " " : "") + without[0] + ".";
        }
        Spyro2Changed();
        SaveSpyro2Edits();
        await OpenSpyro2LevelAsync(row);
        var r = result.Report;
        string made = $"{level.Name} has a new ground: {name}, {r.Faces:N0} faces. Objects: {r.ObjectsKept} stand where they were, {r.ObjectsMoved} moved onto the new ground, {r.ObjectsTakenOut} taken out." +
            (lookNote != null ? " " + lookNote : "") + (skyNote != null ? " " + skyNote : "") + (songNote != null ? " " + songNote : "") +
            (liquidNote != null ? " " + liquidNote : "") + (sceneryNote != null ? " " + sceneryNote : "") + (r.Notes.Count > 0 ? " " + string.Join(" ", r.Notes) : "") + " Create BIN puts it in the game; ☰ › Restore Before Clear… puts its own ground back.";
        _spyro2Status.Text = made;
        _spyro2LastGroundLook = lookTitle;
        // Then filled with random objects: its own placed afresh over the new ground (in a look of Spyro the Dragon's or a
        // mix, with Spyro the Dragon's kinds in its groups as well, when that disc is open).
        if (choice.FillIn && choice.Objects == Spyro2ObjectsOnNewGround.KeepStanding && CurrentSpyro2Level()?.Index == level.Index)
        {
            bool mix = choice.Sources != null || (choice.MixObjects ?? fillBoth);
            var scatter = new Spyro2ScatterOptions
            {
                Seed = choice.Random?.Seed ?? 1,
                Spyro1 = mix || choice.GemSource is RandomGemSource.SpyroTheDragon or RandomGemSource.Mixed ? [] : null,
                Spyro1Holders = mix, Spyro1Enemies = mix, Spyro1Fodder = mix,
                Sources = choice.Sources, GemSource = choice.GemSource,
                Spyro1Share = choice.Sources is { } pools && !pools.Objects.HasFlag(SourceGames.Spyro2) ? 1 : 0.35,
                RequireReturn = true,
            };
            if (choice.OwnKinds) scatter = new Spyro2ScatterOptions { Seed = scatter.Seed, RequireReturn = true };
            string words = await PlaceSpyro2RandomObjectsAsync(level, disc, scatter, quiet: true, yotd: !choice.OwnKinds && (choice.MixObjects.HasValue ? choice.MixYotdObjects : fillYotd)) ?? "";
            if (choice.Dragons.HasValue || choice.Eggs.HasValue)
                words += " " + await SpreadSpyro2ObjectivesAsync(level, disc, scatter.Seed, choice.Dragons ?? 0, choice.Eggs ?? 0);
            _spyro2Status.Text = made + " Random objects: " + words;
        }
        if (single)
        {
            try
            {
                // (Its people, rewards and routes are still to be seen to: without them Create BIN would refuse the level.)
                if (CurrentSpyro2Level()?.Index != level.Index) throw new OperationCanceledException("Another level was opened while its new ground was being made. Make it again and stay in the level until it is ready.");
                var library = Spyro2Spyro1Library();
                var edits = _spyro2Edits.For(level);
                Spyro2Rewards.Clear(edits);
                var copy = Spyro2Edits.FromJson(_spyro2Edits.ToJson()).For(level);
                var reach = await Task.Run(() => ReachSpyro2NewGround(disc, level, copy, library));
                foreach (var (thing, spot) in reach.PeopleOff.Concat(reach.GemsOff))
                    if (spot.HasValue)
                    {
                        edits.Move(thing.Index, spot.Value);
                        edits.Change(thing.Index).PlacesFollow = true;
                    }
                Spyro2Changed();
                var moved = Spyro2Edits.FromJson(_spyro2Edits.ToJson()).For(level);
                var checkedRoute = await Task.Run(() => ReachSpyro2NewGround(disc, level, moved, library));
                if (checkedRoute.GemsOffValue > 0)
                    throw new InvalidDataException($"{checkedRoute.GemsOffValue} gems are outside the return route.");
                var people = checkedRoute.PeopleOff.Select(p => Spyro2Classes.Find(p.Thing.Class).Name).Distinct().ToList();
                var (placed, missing) = await PlaceSpyro2RewardsAsync(disc, level, level.IsHomeworld ? [] : people, choice.Random?.Seed ?? 1);
                if (missing.Count > 0) throw new InvalidDataException("No room for " + string.Join(", ", missing) + ".");
                var final = Spyro2Edits.FromJson(_spyro2Edits.ToJson()).For(level);
                await Task.Run(() => CheckSpyro2Layout(disc, level, final, library));
                var status = _spyro2Status.Text;
                if (CurrentSpyro2Level()?.Index == level.Index) await OpenSpyro2LevelAsync(row);
                _spyro2Status.Text = status + (placed.Count > 0 ? " " + Spyro2RewardsWords(placed) : "");
            }
            catch (Exception ex) when (ex is InvalidDataException or IOException or InvalidOperationException or OperationCanceledException)
            {
                if (_spyro2Source?.Disc != disc) return false;
                _spyro2Edits.Levels.RemoveAll(l => l.Level == level.Index);
                if (previousLevel != null) _spyro2Edits.Levels.Add(previousLevel);
                Spyro2Changed();
                if (CurrentSpyro2Level()?.Index == level.Index) await OpenSpyro2LevelAsync(row);
                _spyro2Status.Text = $"{level.Name} kept its previous layout. {ex.Message}" + (ex is OperationCanceledException ? "" : " Try another seed.");
                return false;
            }
        }
        return true;
    }

    /// <summary>The level's own ground again, with its start and its objects where the game has them (copies, objects
    /// brought from other levels and its look stay).</summary>
    private string Spyro2BeforeNewGroundPath(Spyro2Level level) =>
        Path.Combine(_workspace.RootPath, "_local", "spyro2", $"before-new-ground-{level.Index:00}.json");

    /// <summary>The level's object changes and start from before its (first) new ground; none kept: the game's own.</summary>
    private (List<Spyro2ObjectChange> Objects, Spyro2StartChange? Start) Spyro2BeforeNewGround(Spyro2Level level)
    {
        string before = Spyro2BeforeNewGroundPath(level);
        Spyro2LevelEdits? kept = null;
        try { if (File.Exists(before)) kept = Spyro2Edits.FromJson(File.ReadAllText(before)).Find(level.Index); }
        catch (Exception e) when (e is IOException or System.Text.Json.JsonException or InvalidDataException) { }
        return (kept?.Objects ?? [], kept?.Start);
    }

    internal void PutBackSpyro2Ground()
    {
        if (CurrentSpyro2Edits() is not { NewGround: not null } edits || _spyro2Level is not { } row || CurrentSpyro2Level() is not { } level) { _spyro2Status.Text = "This level has its own ground."; return; }
        Spyro2Supercharge.TakeOutTrackBoxes(edits, SuperchargeGround.Runs(Spyro2Supercharge.Tracks(edits.NewGround, null, level.Name)));
        edits.NewGround = null;
        // The objects and start as they were before the new ground (the user's own changes); none kept: the game's own.
        (edits.Objects, edits.Start) = Spyro2BeforeNewGround(level);
        // What Random objects brought from the other games for the new ground (Spyro the Dragon's gems stand in for the
        // level's own, which are back) and the rewards placed for tasks the new ground lost go with it: else the level's
        // gems add up twice (a Random Game's level that kept its own ground, 2026-11-29: 461 of 400).
        Spyro2Scatter.TakeOutBrought(edits);
        Spyro2Rewards.Clear(edits);
        try { File.Delete(Spyro2BeforeNewGroundPath(level)); } catch (IOException) { }
        Spyro2Changed();
        SaveSpyro2Edits();
        _ = OpenSpyro2LevelAsync(row);
        _spyro2Status.Text = $"{row.Name} has its own ground again, with its objects and start as they were before the new ground.";
    }

    /// <summary>The open level as its new ground makes it, for the view (null when it has none or the writer refuses).</summary>
    private async Task<Spyro2LevelShown> WithSpyro2NewGroundAsync(Spyro2LevelShown shown, Spyro2LevelRow row, string pictures, CancellationToken token)
    {
        if (_spyro2Source?.Disc is not { } disc || _spyro2Edits.Find(row.Index) is not { NewGround: not null } edits) return shown;
        NoteSpyro2Spyro1Disc();
        var level = Spyro2LevelAt(row.Index);
        var copy = Spyro2Edits.FromJson(_spyro2Edits.ToJson()).Find(row.Index)!;
        try
        {
            var edited = await Task.Run(() => Spyro2TerrainMap.EditedSceneAsync(disc, level, copy, pictures, token, Spyro2Spyro1Library()), token);
            var result = shown with { Scene = edited.Scene, Textures = edited.Pictures, Summary = $"{edited.Scene.Surfaces.Count:N0} faces of its new ground ({edits.NewGround!.Name}), {shown.Objects.Count:N0} objects." };
            if (shown.Objects.FirstOrDefault(o => o.Class == Spyro2RewardGround.ExitClass && !o.Removed) is { } exit &&
                edited.Data.Objects.FirstOrDefault(o => o.Index == exit.Index && !o.Removed) is { } resolved)
            {
                var saved = copy.Find(exit.Index)?.Position ?? exit.Position;
                if (saved != resolved.Position)
                    result = result with { TerrainExit = (exit.Index, saved, resolved.Position) };
            }
            return result;
        }
        catch (InvalidDataException e) { _spyro2Status.Text = $"{row.Name}'s new ground can't be shown: {e.Message}"; return shown; }
    }

    private async Task<Spyro2GroundChoice?> ShowSpyro2GroundDialogAsync(bool random, Spyro2Level level)
    {
        if (random)
        {
            // Spyro the Dragon's Random Level window, in the Spyro 2 level's place.
            var (asked, preview) = await RandomLevelWindowAsync(false, level);
            return asked == null ? null : new(asked.Options, null, asked.Spyro2Objects, asked.FillIn, asked.Spyro2OwnSky, asked.Spyro2Song, preview, asked.Spyro1Song) { NewSongSounds = asked.NewSongSounds, FlyIn = asked.FlyIn, Dragons = asked.Dragons, Eggs = asked.Eggs, Sources = asked.Sources, GemSource = asked.GemSource, MixObjects = asked.MixObjects, MixYotdObjects = asked.MixYotdObjects };
        }
        var content = new StackPanel { Margin = new Thickness(22), Spacing = 10 };
        content.Children.Add(new TextBlock { Text = $"A Spyro the Dragon level in {level.Name}'s place", FontSize = 19, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap });
        content.Children.Add(new TextBlock
        {
            TextWrapping = TextWrapping.Wrap, FontSize = 12, Foreground = new SolidColorBrush(ModernMutedInk),
            Text = $"{level.Name} gets a whole new ground and keeps its sounds and objects. Its faces keep Spyro the Dragon's textures where the level has room, else take its own nearest in colour. " +
                   "Spyro the Dragon's rule stays with its level: Spyro can't swim there, and its water, ooze and lava still cost him a life.",
        });
        List<(string Key, string Name)> spyro1 = [.. _retailCatalog.Levels.Where(l => l.LevelId is >= 10 and <= 64 && FindCachedTerrainOverlayPath(l.Key) is { } p && File.Exists(p)).Select(l => (l.Key, l.DisplayName))];
        if (spyro1.Count == 0)
        {
            await ShowSpyro2NoticeAsync("New Level from Spyro the Dragon", "Open your Spyro the Dragon game on its tab first (Open Game…): its levels are read from there.");
            return null;
        }
        var from = new ComboBox { Name = "Spyro2GroundFrom", HorizontalAlignment = HorizontalAlignment.Stretch, ItemsSource = spyro1.Select(l => l.Name).ToArray(), SelectedIndex = 0 };
        content.Children.Add(new TextBlock { Text = "Spyro the Dragon's level", FontSize = 12 }); content.Children.Add(from);
        content.Children.Add(new TextBlock { Text = "Big levels (Stone Hill, Town Square) don't fit most Spyro 2 levels' memory; the editor says so.", TextWrapping = TextWrapping.Wrap, FontSize = 12, Foreground = new SolidColorBrush(ModernMutedInk) });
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
        return new(null, spyro1[Math.Max(0, from.SelectedIndex)].Key, mode);
    }
}
