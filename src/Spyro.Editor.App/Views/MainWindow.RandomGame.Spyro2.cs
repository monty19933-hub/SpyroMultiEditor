using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Spyro.Editor.Core.Diagnostics;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Logic;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Universal;

using Spyro.Editor.Core.Music.NewSongs;

namespace Spyro.Editor.App.Views;

/// <summary>Spyro 2 as the host of a Random Game (the Spyro 2 tab's Create › Random Game…): every ordinary Spyro 2 level
/// gets a new ground at once, from one seed, made as Random Level Here makes it (the shared Random Level machinery), its
/// objects kept (those off the new ground moved onto it) and, when asked, placed afresh by Random Objects. Each level's
/// gems still add up to its own total (Create BIN keeps the game's 10,000); its orbs' and talisman's givers stand on the new
/// ground, though a task built round the old ground may not work there. A level whose new ground does not fit its memory is
/// made again small, then left with its own ground, and said. What each level got is kept in random-game-spyro2.json.</summary>
public sealed partial class MainWindow
{
    internal sealed record Spyro2RandomGameRequest(RandomGameOptions Options, bool FillIn, int? Only = null, bool AnotherWay = false, bool OwnSky = false, bool ClearObjects = false)
    {
        /// <summary>Spyro the Dragon's dragons and Year of the Dragon's eggs spread over the levels made (whole-game totals).</summary>
        public int Dragons { get; init; }
        public int Eggs { get; init; }
        /// <summary>Every level made gets a fly-in like Spyro the Dragon's (MainWindow.Spyro2FlyIn.cs).</summary>
        public bool FlyIn { get; init; }
        /// <summary>Power-ups in some levels and power shrines in Winter Tundra (MainWindow.Powers).</summary>
        public bool Powers { get; init; }
        /// <summary>Everything new: no level keeps its own ground; the rewards of tasks that needed it are placed as
        /// collectibles (MainWindow.RandomGame.Spyro2AllNew.cs), checked for every boss, Dragon Shores and 100%.</summary>
        public bool Everything { get; init; }
        public bool KeepRewards { get; init; }
        public bool UseLookObjects { get; init; } = true;
        public Spyro2RandomGameSettings Settings() => new(FillIn, FlyIn, Powers, Everything, Dragons, Eggs, OwnSky, ClearObjects, UseLookObjects, Everything || KeepRewards);
    }
    internal Func<Spyro2RandomGameRequest?>? Spyro2RandomGameChoiceForTesting { get; set; }
    internal RandomGameRecord? LastSpyro2RandomGameForTesting { get; private set; }
    /// <summary>What Create BIN would still refuse the last Random Game made here with (tests; empty: nothing).</summary>
    internal IReadOnlyList<Spyro2ExportProblem>? LastSpyro2RandomGameStopsForTesting { get; private set; }

    /// <summary>The Spyro 2 levels a Random Game gives a new ground unless told otherwise (the ordinary levels: not
    /// homeworlds, speedways, bosses or bonus levels).</summary>
    internal static IReadOnlyList<Spyro2Level> Spyro2RandomGameLevels => [.. Spyro2Levels.All.Where(l => l.Kind == Spyro2LevelKind.Level)];

    /// <summary>The three homeworlds a Random Game also makes anew when asked ("Homeworlds too": each a new ground with all its
    /// doorways and its boss's door, Spyro2Homeworlds).</summary>
    internal static IReadOnlyList<Spyro2Level> Spyro2RandomGameHomeworlds => [.. Spyro2Levels.All.Where(Spyro2Homeworlds.Takes)];

    private bool _spyro2RandomGameBusy;

    internal async Task Spyro2RandomGameAsync()
    {
        if (_spyro2RandomGameBusy || _spyro2Building) return;
        if (_spyro2Source?.Disc is not { } disc)
        {
            await ShowSpyro2NoticeAsync("Random Game", "Open your Spyro 2: Ripto's Rage! disc first (☰ › Open Game…): every level's new ground is made in its own place.");
            return;
        }
        string root = _workspace.RootPath;
        var previous = RandomGameRecord.Read(root, "spyro2");
        var request = Spyro2RandomGameChoiceForTesting != null ? Spyro2RandomGameChoiceForTesting() : await Spyro2RandomGameWindowAsync(previous);
        if (request == null || _workspace.RootPath != root || _spyro2Source?.Disc != disc || _spyro2RandomGameBusy || _spyro2Building) return;
        var options = request.Options;
        // The extra homeworld first (its box): its places are made with the rest (Spyro2NewWorld.Places).
        string extraWords = request.Only == null ? ApplySpyro2ExtraHomeworldAsked() : "";
        var record = RandomGameRecord.From(options, "spyro2") with { Spyro2Settings = request.Settings() };
        if (request.Only is int only && previous != null)
        {
            options = previous.Options();
            if (request.AnotherWay) options = options with { Turns = new Dictionary<int, int>(options.Turns ?? new Dictionary<int, int>()) { [only] = options.TurnOf(only) + 1 } };
            if (previous.Spyro2Settings is { } saved)
                request = request with { FillIn = saved.FillIn, FlyIn = saved.FlyIn, OwnSky = saved.OwnSky, ClearObjects = saved.ClearObjects,
                    Everything = saved.Everything, KeepRewards = saved.KeepsRewards, UseLookObjects = saved.UseLookObjects };
            record = previous with { Turns = options.Turns?.ToDictionary() };
        }
        var levels = Spyro2RandomGameLevels.Concat(Spyro2RandomGameHomeworlds).OrderBy(l => l.Index)
            .Where(l => (options.Levels ?? [.. Spyro2RandomGameLevels.Select(x => x.Index)]).Contains(l.Index) && (request.Only == null || l.Index == request.Only))
            .Concat(Spyro2NewWorld.Places(_spyro2Edits.NewWorld).Where(p => request.Only == null || p.Index == request.Only)).ToList();
        // The logic first (Spyro2GameLogic): a level whose new ground would lose a talisman or the orbs the bosses' doors ask
        // for keeps its own ground, so the game can still be finished (one level again: as the game was planned); everything
        // new: none does, the rewards its tasks would lose are placed instead.
        bool everything = request.Everything || request.Only != null && previous?.Spyro2Settings == null && Spyro2RandomGameWasEverything();
        bool keepRewards = everything || request.KeepRewards;
        // Each level is made measured with the code the game will put in it (MainWindow.RandomGame.Spyro2Fit.cs).
        if (levels.Count == 0) { _spyro2Status.Text = "Random Game: no level to make."; return; }
        _spyro2GameCode = Spyro2GameCodeFor(request, keepRewards);
        await RunSpyro2RandomGameAsync(async () => await MakeSpyro2RandomGameAsync(request, disc, root, previous, options, record, levels, everything, keepRewards, extraWords));
    }

    /// <summary>Create BIN was pressed in the window a finished Random Game shows.</summary>
    private bool _spyro2RandomGameCreateBin;

    /// <summary><paramref name="make"/> as a Random Game (Create BIN waits while it runs), then Create BIN when it was pressed
    /// in the window the game ends with (as <see cref="RunRandomGameAsync"/>).</summary>
    internal async Task RunSpyro2RandomGameAsync(Func<Task> make)
    {
        _spyro2RandomGameBusy = true; _spyro2RandomGameCreateBin = false;
        RefreshSpyro2Actions();
        try { await make(); }
        finally
        {
            _spyro2GameCode = null;
            _spyro2RandomGameBusy = false;
            RefreshSpyro2Actions();
        }
        if (_spyro2RandomGameCreateBin) await CreateSpyro2BinAsync();
    }

    private async Task MakeSpyro2RandomGameAsync(Spyro2RandomGameRequest request, Spyro2Disc disc, string root, RandomGameRecord? previous, RandomGameOptions options,
        RandomGameRecord record, List<Spyro2Level> levels, bool everything, bool keepRewards, string extraWords)
    {
        using var hatchling = UseProjectCrossoverHatchling();
        var previousPickups = request.Only is int remake ? Spyro2Objectives.In(_spyro2Edits.Find(remake), generatedOnly: true) : default;
        var asked = request.Only is int one && previous != null ? previous.Made.Where(m => m.Made || m.LevelId == one).Select(m => m.LevelId) : levels.Select(l => l.Index);
        var plan = keepRewards
            ? Spyro2GameLogic.ChooseWithRewards(asked, world: _spyro2Edits.NewWorld) with { Everything = everything }
            : Spyro2GameLogic.Choose(asked, world: _spyro2Edits.NewWorld, onlyKeep: request.Only,
                // (One level of an older game again: the others may have lost an orb, which that level cannot make up for.)
                requireComplete: request.Only is not int sole || Spyro2GameLogic.KeepsEveryReward(previous?.Spyro2Settings,
                    _spyro2Edits.Levels.Where(l => l.Level != sole).Select(l => l.NewGround).OfType<Spyro2NewGround>().Where(g => !g.IsEmpty)));
        foreach (var (keep, why) in plan.Kept.Where(k => levels.Any(l => l.Index == k.Level)))
        {
            record = record.With(await KeepSpyro2OwnGroundAsync(Spyro2LevelAt(keep), why));
            EditorDiagnostics.RecordAction($"Spyro 2 Random Game: {why}");
        }
        levels = [.. levels.Where(l => !plan.Kept.Any(k => k.Level == l.Index))];
        record.Save(root);
        _spyro2Status.Text = RandomGameChoosingWords; // (the window shows the status line)
        using var progress = new CampaignProgress(this, "Spyro2", "Spyro 2", levels.Count,
            "You can hide this window while the editor works. Watch the Spyro 2 status line for updates.",
            Spyro2RandomGameChoiceForTesting == null && levels.Count > 0, status: () => _spyro2Status.Text);
        // Each level's kind and look dealt across the games asked for, none twice (RandomGameDeal), over every level the game
        // gives a new ground (one level again: as the game was dealt); its song from its look's game.
        var dealtPlaces = (request.Only is int again && previous != null ? previous.Made.Where(m => m.Made || m.LevelId == again).Select(m => m.LevelId) : levels.Select(l => l.Index)).Distinct().Order();
        var dealt = await DealRandomGameAsync(options, [.. dealtPlaces.Where(i => !Spyro2NewWorld.IsPlace(i)).Select(i => (i, RandomGamePlanner.Spyro2LevelOptions(options, i)))],
            _ => _spyro2Status.Text = progress.Text.Text = MeasuringLooksWords);
        // The extra homeworld's places dealt on their own, after the game's (whose levels are dealt as in a game without it).
        foreach (var (place, deal) in await DealRandomGameAsync(options, [.. dealtPlaces.Where(Spyro2NewWorld.IsPlace).Select(i => (i, RandomGamePlanner.Spyro2LevelOptions(options, i)))]))
            dealt[place] = deal;
        var songsGiven = new HashSet<int>();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        EditorDiagnostics.RecordAction($"Spyro 2 Random Game: seed {options.Seed}, {levels.Count} levels");
        int done = 0;
        foreach (var level in levels)
        {
            if (_workspace.RootPath != root || _spyro2Source?.Disc != disc) break;
            _spyro2Status.Text = $"Random Game: {++done} of {levels.Count}: {level.Name}'s new ground…";
            progress.Begin(done, level.Name);
            var made = await MakeSpyro2RandomGameLevelAsync(level, disc, options, request.FillIn && !request.ClearObjects, request.OwnSky, request.ClearObjects, dealt.GetValueOrDefault(level.Index), songsGiven, request.UseLookObjects);
            record = record.With(made);
            record.Save(root);
            EditorDiagnostics.RecordAction($"Spyro 2 Random Game: {level.Name}: {(made.Made ? made.Name : "kept its own ground")}, gems {made.Treasure}/{made.TreasureWanted}{(made.Notes.Count > 0 ? ": " + string.Join(" ", made.Notes) : "")}");
        }
        progress.CheckCampaign();
        // What each new ground really holds, checked again: people moved onto Spyro's walk, more levels kept if need be.
        if (_workspace.RootPath == root && _spyro2Source?.Disc == disc)
        {
            // A level where a placed reward finds no spot is made again from its next seed (its turn), as dealt.
            async Task<RandomGameRecord> Remake(Spyro2Level level, RandomGameRecord game, bool landOnly)
            {
                var turns = new Dictionary<int, int>(game.Turns ?? []) { [level.Index] = (game.Turns?.GetValueOrDefault(level.Index) ?? 0) + 1 };
                game = game with { Turns = turns };
                var again = game.Options();
                if (landOnly) again = again with { Places = PlacesMix.None };
                var deal = dealt.GetValueOrDefault(level.Index);
                var seed = RandomGamePlanner.Spyro2LevelOptions(again, level.Index).Seed;
                var made = await MakeSpyro2RandomGameLevelAsync(level, disc, again, request.FillIn && !request.ClearObjects, request.OwnSky, request.ClearObjects,
                    deal is null ? null : deal with { Options = deal.Options with { Seed = seed, Places = again.Places } }, songsGiven, request.UseLookObjects);
                game = game.With(made);
                game.Save(root);
                return game;
            }
            (record, plan) = keepRewards
                ? await CheckSpyro2RewardsAsync(disc, record, request.Only, everything, Remake)
                : await CheckSpyro2RandomGameAsync(disc, record, plan, request.Only);
            record.Save(root);
        }
        // Dragons and eggs: the whole-game totals dealt out over the levels made, a level at a time (Spyro2Objectives).
        string objectives = "";
        if (request.Only == null && _workspace.RootPath == root && _spyro2Source?.Disc == disc)
        {
            (record, objectives) = await SpreadSpyro2RandomGameObjectivesAsync(disc, record, request.Dragons, request.Eggs, options.Seed);
            record.Save(root);
        }
        else if (request.Only is int remade && _workspace.RootPath == root && _spyro2Source?.Disc == disc
            && record.Made.FirstOrDefault(m => m.LevelId == remade && m.Made) is { } remadeLevel)
        {
            // Preserve the level's actual share of the campaign's dragons and eggs on its new ground.
            if (previousPickups.Dragons + previousPickups.Eggs > 0 && await OpenSpyro2LevelByIndexAsync(remade)
                && CurrentSpyro2Level() is { } level && level.Index == remade)
            {
                long seed = RandomGamePlanner.Spyro2ObjectsSeed(record.Options(), remade);
                objectives = await SpreadSpyro2ObjectivesAsync(level, disc, seed, previousPickups.Dragons, previousPickups.Eggs);
                SaveSpyro2Edits();
            }
            var (dragons, eggs) = Spyro2Objectives.In(_spyro2Edits.Find(remade), generatedOnly: true);
            var previousLevel = previous?.Made.FirstOrDefault(m => m.LevelId == remade);
            record = record.With(remadeLevel with
            {
                Dragons = dragons, YotdEggs = eggs,
                DragonsWanted = Math.Max(previousPickups.Dragons, previousLevel?.DragonsWanted ?? 0),
                YotdEggsWanted = Math.Max(previousPickups.Eggs, previousLevel?.YotdEggsWanted ?? 0),
            });
            record.Save(root);
        }
        // The fly-in asked for: every level made that can have one (MainWindow.Spyro2FlyIn.cs).
        if (request.FlyIn && _workspace.RootPath == root)
        {
            var (flying, without) = await GiveSpyro2FlyInAsync(levels.Select(l => l.Index));
            if (flying > 0 || without.Count > 0) { Spyro2Changed(); SaveSpyro2Edits(); }
            if (flying > 0) objectives = (objectives.Length > 0 ? objectives + " " : "") + $"{Count(flying, "level has", "levels have")} a fly-in.";
            if (without.Count > 0) objectives = (objectives.Length > 0 ? objectives + " " : "") + string.Join("; ", without) + ".";
        }
        // Power-ups and shrines, after the dragons and eggs (a shrine's needs count them).
        if (request.Only == null && request.Powers) objectives = (objectives + " " + await Spyro2RandomGamePowersAsync(disc, record, options.Seed, plan.Verdict.Game.Map)).Trim();
        // A metal box at the foot of every supercharge track, after the power-ups (MainWindow.Supercharge.cs).
        if (_workspace.RootPath == root && await GiveSpyro2RandomGameMetalBoxesAsync(disc, record, request.Only) is { Length: > 0 } boxes) objectives = (objectives + " " + boxes).Trim();
        objectives += extraWords;
        if (_workspace.RootPath == root && await GiveSpyro2NewSongsAsync(record, options, request.Only) is { Length: > 0 } songWords) objectives = (objectives + " " + songWords).Trim();
        // Everything placed stands as the game stands its own (what Create BIN's grounding check asks about), then the whole
        // game is measured as Create BIN measures it and every level it would refuse is fixed (MainWindow.RandomGame.Spyro2Fit.cs).
        List<Spyro2ExportProblem> stops = [];
        List<string> fitted = [];
        if (_workspace.RootPath == root && _spyro2Source?.Disc == disc)
        {
            _spyro2Status.Text = "Random Game: everything standing on the floor…";
            int stood = await StandSpyro2GameAsync(request.Only);
            if (stood > 0) EditorDiagnostics.RecordAction($"Spyro 2 Random Game: stood {stood} objects on the floor");
            _spyro2Status.Text = "Random Game: the whole game measured as Create BIN measures it…";
            var requested = record.Made.ToDictionary(m => m.LevelId);
            stops = await FitSpyro2RandomGameAsync(disc, request.FillIn && !request.ClearObjects, fitted, request.Only);
            record = RandomGameRecord.Read(root, "spyro2") ?? record;
            foreach (var m in record.Made.Where(m => request.Only == null || m.LevelId == request.Only))
            {
                var before = requested.GetValueOrDefault(m.LevelId) ?? m;
                var (dragons, eggs) = Spyro2Objectives.In(_spyro2Edits.Find(m.LevelId), generatedOnly: true);
                record = record.With(m with { Dragons = dragons, YotdEggs = eggs, DragonsWanted = before.DragonsWanted, YotdEggsWanted = before.YotdEggsWanted });
            }
            record.Save(root);
            if (fitted.Count > 0) objectives = (objectives.Length > 0 ? objectives + " " : "") + "So that Create BIN makes it: " + string.Join("; ", fitted) + ".";
            if (LastSpyro2RandomGamePlanForTesting is { } replanned && keepRewards) plan = replanned;
        }
        // Report the objects that survived the final memory pass, including retries.
        if (options.Sources is { } sources && (sources.Extras & (BonusAssets.Signs | BonusAssets.DragonflyEggs)) != 0)
        {
            foreach (var m in record.Made.Where(m => m.Made && (request.Only == null || m.LevelId == request.Only)))
            {
                var imports = _spyro2Edits.Find(m.LevelId)?.FromSpyro1?.Objects.Where(o => o.Random == true).ToList() ?? [];
                var result = sources.HuntResult(imports.Count(o => CrossoverBonus.IsEgg(o.Class)), imports.Any(o => o.Class == CrossoverBonus.Sign));
                if (result != null) record = record.With(m with { Notes = [.. m.Notes.Where(n => !n.StartsWith("Bonus hunt · ", StringComparison.Ordinal)), result] });
            }
            record.Save(root);
        }
        LastSpyro2RandomGameForTesting = record;
        LastSpyro2RandomGameStopsForTesting = stops;
        var kept = record.Made.Where(m => !m.Made).Select(m => m.Place).ToList();
        int gems = record.Made.Where(m => m.Made).Sum(m => m.Treasure), wanted = record.Made.Where(m => m.Made).Sum(m => m.TreasureWanted);
        var keptByLogic = plan.Kept.Select(k => k.Level).ToHashSet();
        var otherKept = record.Made.Where(m => !m.Made && !keptByLogic.Contains(m.LevelId)).Select(m => m.Place).ToList();
        string words = $"{Count(record.Made.Count(m => m.Made), "level has", "levels have")} a new ground; their gems add up to {gems:N0} of {wanted:N0}." +
            (otherKept.Count > 0 ? $" Kept their own ground (it did not fit, or was refused): {string.Join(", ", otherKept)}." : "") +
            " " + Spyro2GameLogic.Line(plan) + (objectives.Length > 0 ? " " + objectives : "") +
            (!plan.Finishable ? " Create BIN won't make it until it can be finished." : stops.Count > 0 ? $" Create BIN would still stop: {stops[0].Message}" + (stops.Count > 1 ? $" (and {stops.Count - 1} more)" : "") : " Create BIN puts the whole game on a disc.");
        if (keepRewards && LastSpyro2RewardsForTesting is { } rewards) words += "\n\n" + Spyro2RewardsWords(rewards);
        progress.Dispose();
        _spyro2Status.Text = $"Random Game made ({clock.Elapsed.TotalMinutes:0.#} min): " + words;
        if (Spyro2RandomGameChoiceForTesting != null) return;
        string heading = !plan.Finishable ? "Your random Spyro 2 game can't be finished" :
            stops.Count > 0 ? "Your Spyro 2 game needs attention before export" : "Your random Spyro 2 game is made";
        string route = $"The route is in {Spyro2GameLogic.RouteFile} in your project folder.";
        if (Spyro2NoticeAnswerForTesting != null)
        {
            await ShowSpyro2NoticeAsync(heading, words + "\n\n" + route);
            return;
        }
        _spyro2RandomGameCreateBin = await ReviewRandomGameAsync(SceneryGame.Spyro2, heading, words, record.Made, route,
            canBuild: plan.Finishable && stops.Count == 0, campaignSeed: record.Seed,
            settings: new(record.Difficulty, record.Size, record.FitEncounters, record.Swimming, record.Sources) { NewSongs = record.NewSongs },
            replacements: keepRewards ? LastSpyro2RewardsForTesting : null);
    }

    /// <summary>One Spyro 2 level's new ground in a Random Game, checked against what Create BIN writes (memory, sky,
    /// objects): made again small, without random objects, or else the level keeps its own ground.</summary>
    /// <param name="dealt">The level's kind, look and song game as the game dealt them (null: its own seed's).</param>
    private async Task<RandomGameMade> MakeSpyro2RandomGameLevelAsync(Spyro2Level level, Spyro2Disc disc, RandomGameOptions game, bool fill, bool ownSky, bool clear = false,
        RandomGameDeal.Dealt? dealt = null, ISet<int>? songsGiven = null, bool useLookObjects = true)
    {
        var made = new RandomGameMade { LevelId = level.Index, Place = level.Name };
        List<string> notes = [];
        if (!await OpenSpyro2LevelByIndexAsync(level.Index) || CurrentSpyro2Level()?.Index != level.Index)
            return made with { Notes = [$"{level.Name} could not be opened."] };
        var soFar = RandomGameRecord.Read(_workspace.RootPath, "spyro2");
        var options = RandomGameOptions.Without(dealt?.Options ?? RandomGamePlanner.Spyro2LevelOptions(game, level.Index), soFar?.Made, level.Index,
            (soFar?.Levels ?? []).Where(l => RandomGamePlanner.Spyro2LevelOptions(game, l).Doorways == 0));
        made = made with { Told = RandomGameTold.Of(options) };
        if (game.FitEncounters && !Spyro2Homeworlds.Takes(level) && !level.IsExtraPlace)
        {
            // Inspect the release rows, never a previous roll of this level.
            var count = Spyro2SourceLevel(level.Index).Objects.Where(o => !o.Removed)
                .Select(o => Spyro2Scatter.Role(o.Class)).ToList();
            int enemies = count.Count(r => r == Spyro2ScatterRole.Enemy);
            int animals = count.Count(r => r == Spyro2ScatterRole.Fodder);
            int rewards = count.Count(r => r is Spyro2ScatterRole.Gem or Spyro2ScatterRole.Holder);
            options = options with
            {
                Size = RandomGamePlanner.EncounterSize(enemies, animals, rewards),
                EncounterFloor = RandomGamePlanner.EncounterFloor(enemies, animals, rewards),
            };
        }
        // Its look's game's song, where the disc has room for it (none given twice in the game). Brand-new songs come once every
        // level is made (GiveSpyro2NewSongsAsync): one by one the early ones would find no song place.
        bool brandNew = game.NewSongSounds(NewSongGames()) != null;
        var (song, spyro1Song) = !brandNew && dealt?.SongGame is { } songGame ? Spyro2RandomGameSong(songGame, options.Theme, level, songsGiven ?? new HashSet<int>(), game.Sources != null ? options.Seed : null) : (null, null);
        // (An extra homeworld's place plays Spyro 2's own songs: the other games' are placed for the game's 29 levels.)
        if (level.IsExtraPlace) spyro1Song = null;
        if (!brandNew && game.Sources != null && song == null && spyro1Song == null && !game.Sources.Music.HasFlag(SourceGames.Spyro2))
            notes.Add("No selected track fits this song slot. The level keeps its existing music.");
        if (song is int s2) songsGiven?.Add(200_000 + s2);
        if (spyro1Song is int s1) songsGiven?.Add(s1);
        var tries = new List<(RandomLevelOptions Options, bool Fill, bool Own)> { (options, fill, false) }; // (Own: filled with its own objects only.)
        if (Spyro2Homeworlds.Takes(level))
        {
            // A homeworld: medium at least (room for its doorways), and more seeds when one leaves a doorway without a floor
            // in front of it or a place for it.
            options = options with { Size = options.Size == LevelSize.Small ? LevelSize.Medium : options.Size };
            long SeedOf(int k) => k == 0 ? options.Seed : (options.Seed - 1 + 104_729L * k) % 999_999_999 + 1;
            tries = [.. Enumerable.Range(0, Spyro2HomeworldSeeds).Select(k => (options with { Seed = SeedOf(k) }, fill, false))];
            // (Its own objects arranged, which take no memory, before they are left where they stand.)
            if (fill) tries.AddRange([(options, true, true), (options with { Seed = SeedOf(1) }, true, true), (options, false, false)]);
            // Last, small (where its doorways fit): a homeworld whose medium grounds leave no room for the code the game
            // puts in every level (an all-new game with power shrines, 2026-11-29: Autumn Plains 2-4 KB short each time).
            tries.AddRange(Enumerable.Range(0, Spyro2HomeworldSeeds / 2).Select(k => (options with { Size = LevelSize.Small, Seed = SeedOf(k) }, fill, false)));
            if (fill) tries.AddRange([(options with { Size = LevelSize.Small }, true, true), (options with { Size = LevelSize.Small }, false, false)]);
        }
        else
        {
            if (options.Size != LevelSize.Small) tries.Add((options with { Size = LevelSize.Small }, fill, false));
            if (fill) tries.AddRange([(options with { Size = LevelSize.Small }, true, true), (options with { Size = LevelSize.Small }, false, false)]);
            // Last, new land only: a level whose places leave no room is better new without them than its old self.
            if (options.Places != PlacesMix.None) tries.Add((options with { Places = PlacesMix.None }, fill, false));
        }
        // A broad low plain can leave plenty of fighting room even when
        // the compiled walk misses the higher paths. Compare one alternative
        // before downsizing. Keep the original as a deterministic fallback.
        (int Reached, int Total)? initial = null;
        int alternative = -1;
        List<string> refusals = [];
        for (int attempt = 0; attempt < tries.Count; attempt++)
        {
            var (asked, withObjects, own) = tries[attempt];
            var choice = new Spyro2GroundChoice(asked, null, clear ? Spyro2ObjectsOnNewGround.ClearAll : Spyro2ObjectsOnNewGround.KeepStanding, FillIn: withObjects, OwnSky: ownSky, Song: song, Spyro1Song: spyro1Song)
            {
                MixObjects = useLookObjects ? null : game.BothGamesObjects,
                MixYotdObjects = game.AllGamesObjects,
                Sources = game.Sources, GemSource = game.GemSource, OwnKinds = own,
            };
            _spyro2NotArranged = null;
            if (!await NewSpyro2GroundAsync(random: true, choice))
            {
                notes.Add(_spyro2Status.Text ?? "Its new ground could not be made.");
                continue;
            }
            string? notArranged = _spyro2NotArranged;
            var edits = _spyro2Edits.For(level);
            // Measured as Create BIN measures it, with the code the game will put in it (its fly-in, the dragons and eggs' and
            // the shrines' code every level carries).
            string? refusal = await Task.Run(() => Spyro2RefusalCarrying(disc, level, edits));
            if (refusal == null)
            {
                var (built, write) = await Task.Run(() => Spyro2Export.Preview(disc, level, edits, Spyro2Spyro1Library()));
                if (write.Gems != write.ReleaseGems)
                {
                    notes.Add($"The layout only held {write.Gems:N0} of {write.ReleaseGems:N0} gems.");
                    PutBackSpyro2Ground();
                    continue;
                }
                int unverified = 0;
                if (game.FitEncounters && withObjects && !Spyro2Homeworlds.Takes(level) && !level.IsExtraPlace &&
                    edits.NewGround?.RewardSites is { Count: > 0 } sites)
                {
                    var tips = await Task.Run(() => Spyro2ScatterFloor.From(built).Survey(built.Start, requireReturn: true).BranchCoverage(sites));
                    if (initial == null && tips.Reached < tips.Total)
                    {
                        initial = tips;
                        alternative = attempt + 1;
                        var retry = asked with { Seed = RandomGamePlanner.BranchRetrySeed(asked.Seed) };
                        tries.Insert(alternative, (retry, true, own));
                        tries.Insert(alternative + 1, (asked, true, own));
                        PutBackSpyro2Ground();
                        continue;
                    }
                    if (attempt == alternative && initial is { } prior)
                    {
                        if (tips.Reached == 0 || tips.Reached < prior.Reached ||
                            tips.Total - tips.Reached >= prior.Total - prior.Reached)
                        {
                            PutBackSpyro2Ground();
                            continue;
                        }
                        notes.Add($"Fit encounters found return routes to {tips.Reached} of {tips.Total} branch ends on the second layout. The first had {prior.Reached} of {prior.Total}.");
                    }
                    unverified = tips.Total - tips.Reached;
                    if (unverified > 0)
                        notes.Add($"Return routes were verified to {tips.Reached} of {tips.Total} branch ends. Check the remaining paths in game.");
                }
                if (asked.Size != options.Size || withObjects != fill) notes.Add(asked.Size != options.Size ? "Made small to fit its memory." : "Its objects were kept where they stood (placed afresh they did not fit).");
                if (own) notes.Add("Filled with its own objects: it has no memory for the other games'.");
                if (asked.Places != options.Places) notes.Add("Made without places from the games, which left no room here.");
                if (notArranged != null) notes.Add($"Its objects were kept where they stood. {notArranged}");
                ForgetRefusals(notes, refusals, said: asked.Size != options.Size || withObjects != fill || own || asked.Places != options.Places);
                return made with
                {
                    Made = true, Name = Spyro2GroundName(edits.NewGround?.Name) ?? level.Name, Seed = asked.Seed, Size = asked.Size, Treasure = write.Gems, TreasureWanted = write.ReleaseGems,
                    Look = _spyro2LastGroundLook ?? "Spyro the Dragon's", Places = _lastGroundPlaces, UnverifiedBranchEnds = unverified, SongMood = _spyro2LastSongMood,
                    BranchRetryOf = attempt == alternative ? options.Seed : 0,
                    Notes = notes,
                };
            }
            refusals.Add($"Create BIN would refuse it ({refusal}).");
            notes.Add(refusals[^1]);
            PutBackSpyro2Ground();
        }
        if (_spyro2Edits.Find(level.Index) is { NewGround: not null }) PutBackSpyro2Ground();
        notes.Add("It keeps its own ground.");
        return made with { Notes = notes };
    }

    /// <summary>A level that fits after all is not to be read as one Create BIN refuses: what its earlier layouts were refused for
    /// goes, and one line says it was laid out again (<paramref name="said"/>: another line of its notes says what was changed).</summary>
    internal static void ForgetRefusals(List<string> notes, IReadOnlyCollection<string> refusals, bool said)
    {
        if (refusals.Count == 0) return;
        foreach (string refusal in refusals) EditorDiagnostics.RecordAction("Spyro 2 Random Game: a layout that did not fit", refusal);
        notes.RemoveAll(refusals.Contains);
        if (!said) notes.Add("Laid out again until it fitted its memory.");
    }

    /// <summary>The look the last new ground was made in ("Year of the Dragon's Sgt. Byrd's Base"), whole; null for a look
    /// of Spyro the Dragon's.</summary>
    private string? _spyro2LastGroundLook;
    /// <summary>The mood a brand-new song for the last random ground has.</summary>
    private NewSongMood? _spyro2LastSongMood;

    /// <summary>Brand-new songs for the levels made (or the one made again), if the game asks for them: all at once, levels that look
    /// alike sharing one where Spyro 2's song list or the disc can't hold one each. In words; empty: not asked for. (An extra
    /// homeworld's places play Spyro 2's own songs: the others are placed for the game's 29 levels.)</summary>
    private async Task<string> GiveSpyro2NewSongsAsync(RandomGameRecord record, RandomGameOptions options, int? only)
    {
        if (options.NewSongSounds(NewSongGames()) is not { } sounds) return "";
        var places = record.Made.Where(m => m.Made && m.LevelId < Spyro2Levels.Count && (only == null || m.LevelId == only)).ToList();
        if (places.Count == 0) return "";
        // Each unlike the others of the game, those of its own homeworld above all (one level made again: unlike what the others play).
        static int World(Spyro2Level level) => Array.IndexOf([.. Spyro2Levels.All.Select(l => l.Homeworld).Distinct()], level.Homeworld);
        var keep = Spyro2Levels.All.Where(l => places.All(p => p.LevelId != l.Index)).Select(l => (World: World(l), Song: Spyro2LookEditing.Spyro1SongOf(_spyro2Edits, l) is { } track ? NewSong.Of(track) : null))
            .Where(l => l.Song != null).Select(l => (l.World, l.Song!)).ToList();
        var asked = places.Select(m => (m.LevelId, World(Spyro2LevelAt(m.LevelId)), m.Seed, m.SongMood ?? NewSongChooser.MoodOf(null, m.Place))).ToList();
        var dealt = await Task.Run(() => NewSongChooser.Deal(asked, sounds, only == null ? null : keep));
        var wanted = places.Select(m => (Level: Spyro2LevelAt(m.LevelId), Song: dealt[m.LevelId])).ToList();
        var given = Spyro2LookEditing.SetNewSongs(_spyro2Edits, wanted);
        if (given == null)
        {
            // No room for even one more: the new song of another level that is most like it, if there is one.
            var others = Spyro2Levels.All.Where(l => wanted.All(w => w.Level.Index != l.Index)).Select(l => Spyro2LookEditing.Spyro1SongOf(_spyro2Edits, l)).OfType<int>().Select(NewSong.Of).OfType<NewSong>().ToList();
            foreach (var (level, song) in wanted)
                if (NewSongChooser.Closest(song, others) is { } near) Spyro2LookEditing.SetSpyro1Song(_spyro2Edits, level, near.TrackId);
        }
        Spyro2Changed();
        SaveSpyro2Edits();
        if (given == null) return $"{wanted[0].Level.Name} found no room for a song of its own.";
        int songs = given.Values.Distinct().Count();
        EditorDiagnostics.RecordAction($"Spyro 2 Random Game: {songs} brand-new songs for {wanted.Count} levels");
        return songs == wanted.Count ? wanted.Count == 1 ? $"It plays {given.Values.First().Name}, a song nobody has heard." : "Each plays a brand-new song of its own."
            : $"{Count(songs, "brand-new song", "brand-new songs")} for {wanted.Count} levels: the game has room for no more, so levels that look alike share one.";
    }

    /// <summary>Seeds a homeworld is tried with in a Random Game (its own, then others) before it keeps its own ground.</summary>
    internal const int Spyro2HomeworldSeeds = 6;

    /// <summary>The random level's own name in a new ground's description ("a random level (GREEN FIELDS, seed 5)").</summary>
    internal static string? Spyro2GroundName(string? described) =>
        described is { } d && d.IndexOf('(') is >= 0 and var open && d.IndexOf(", seed", open, StringComparison.Ordinal) is > 0 and var comma ? d[(open + 1)..comma] : described;

    /// <summary>The Spyro 2 tab's Random Game window: the game's seed and choices and the levels given a new ground (every
    /// ordinary level ticked; the rest greyed, saying why); with a game made before, one of its levels again.</summary>
    private async Task<Spyro2RandomGameRequest?> Spyro2RandomGameWindowAsync(RandomGameRecord? previous)
    {
        var rnd = new Random();
        TextBlock Label(string text) => new() { Text = text, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 6, 0, 0), TextWrapping = TextWrapping.Wrap };
        ComboBox Combo(string name, IEnumerable<object> items, int selected = 0) =>
            new() { Name = name, HorizontalAlignment = HorizontalAlignment.Stretch, ItemsSource = items.ToArray(), SelectedIndex = selected, MaxDropDownHeight = 460 };
        var left = new StackPanel { Spacing = 6, Width = 360 };
        var seedBox = new TextBox { Name = "Spyro2RandomGameSeed", Width = 150, Text = (previous?.Seed ?? rnd.NextInt64(1, 999_999_999)).ToString() };
        var newSeed = NewButton("New Seed"); newSeed.Name = "Spyro2RandomGameNewSeed";
        left.Children.Add(Label("Campaign seed"));
        ToolTip.SetTip(seedBox, "Use this number with the same settings to recreate the campaign.");
        var seedError = AddRandomGameSeed(left, seedBox, newSeed);
        var sourcePanel = new StackPanel { Spacing = 4 };
        left.Children.Add(sourcePanel);
        var difficulty = Combo("Spyro2RandomGameDifficulty", ["Easy", "Medium", "Hard", "Kaizo"], (int)(previous?.Difficulty ?? LevelDifficulty.Medium));
        left.Children.Add(Label("Difficulty")); left.Children.Add(difficulty);
        var terrain = AddRandomGameTerrain(left, "Spyro2RandomGame", previous == null ? LookGames.AllGames : previous.Kinds, previous?.Terrain, out var terrainControls);
        var looks = RandomLevelLookChoices("").Where(c => c.Theme == null && !c.Heading).ToList();
        var look = Combo("Spyro2RandomGameLooks", LookChoiceItems(looks), previous == null ? AllGamesLooks(looks) : Math.Max(0, looks.FindIndex(c => c.Games == previous.Looks && !c.Unavailable)));
        ToolTip.SetTip(look, RandomGameLooksTip);
        left.Children.Add(Label("In the style of")); left.Children.Add(look);
        var sceneryChoices = SceneryChoices(SceneryGame.Spyro2);
        var scenery = Combo("Spyro2RandomGameScenery", sceneryChoices.Select(c => (object)c.Label), Math.Max(0, Array.FindIndex(sceneryChoices, c => c.From == previous?.SceneryFrom)));
        ToolTip.SetTip(scenery, SceneryChoiceNote);
        left.Children.Add(Label("Buildings and trees from")); left.Children.Add(scenery);
        var fromGames = Combo("Spyro2RandomGamePlaces", PlaceChoices.Select(c => (object)c.Label), PlaceChoiceIndex(PlacesOffered(SceneryGame.Spyro2) ? previous?.Places ?? UsualPlaces : PlacesMix.None));
        ToolTip.SetTip(fromGames, PlaceChoiceNote + " No place is used twice in a game, and homeworlds have none.");
        if (PlacesOffered(SceneryGame.Spyro2)) { left.Children.Add(Label("Places from the games")); left.Children.Add(fromGames); }
        // A fresh campaign starts with the broader layout. The per-level fit pass still tries
        // Small on constrained slots. Keep the original choice for saved games, including old
        // records where a missing size meant Small.
        var size = Combo("Spyro2RandomGameSize", ["Small", "Medium where it fits, otherwise Small", RandomGamePlanner.FitLabel],
            previous?.FitEncounters == true ? 2 : previous == null || previous.Size == LevelSize.Medium ? 1 : 0);
        ToolTip.SetTip(size, RandomGamePlanner.FitTip);
        left.Children.Add(Label("Size")); left.Children.Add(size);
        var swim = new CheckBox { Name = "Spyro2RandomGameSwim", Content = "Lakes to swim in (only where Spyro 2 swims)", IsThreeState = true, IsChecked = previous?.Swimming };
        ToolTip.SetTip(swim, Spyro2NoSwimming("a level without swimming water"));
        left.Children.Add(swim);
        var settings = previous?.Spyro2Settings;
        var fill = new CheckBox { Name = "Spyro2RandomGameFill", Content = "Place each level's gems, vases, baskets, animals and enemies afresh (Random Objects)", IsChecked = settings?.FillIn ?? true };
        ToolTip.SetTip(fill, "Off: every object stays where it stood, those off the new ground moved onto it. Either way each level's gems still add up.");
        left.Children.Add(fill);
        NoteSpyro2Spyro1Disc();
        bool spyro1 = Spyro2Spyro1Library() != null, yotd = spyro1 && Spyro2YotdObjectsMissing().Length == 0;
        var objectsFrom = Combo("Spyro2RandomGameObjectsFrom",
            [new ComboBoxItem { Content = "Match each level's look" },
             new ComboBoxItem { Content = "This game: Spyro 2's objects" },
             new ComboBoxItem { Content = spyro1 ? "Both games: Spyro 2's and Spyro the Dragon's" : "Both games (open Spyro the Dragon's disc first)", IsEnabled = spyro1 },
             new ComboBoxItem { Content = yotd ? "All three games: Year of the Dragon's too" : "All three games (open both other discs first)", IsEnabled = yotd }],
            previous == null ? (yotd ? 3 : spyro1 ? 2 : 1) : settings?.UseLookObjects != false ? 0 : previous.AllGamesObjects && yotd ? 3 : previous.BothGamesObjects && spyro1 ? 2 : 1);
        objectsFrom.IsEnabled = fill.IsChecked == true;
        var gemsFrom = GemSourceChoice("Spyro2RandomGameGemsFrom", previous?.GemSource ?? RandomGemSource.MatchObjects,
            true, true, spyro1, sharedSequelCut: true);
        gemsFrom.IsEnabled = fill.IsChecked == true;
        fill.IsCheckedChanged += (_, _) => objectsFrom.IsEnabled = gemsFrom.IsEnabled = fill.IsChecked == true;
        ToolTip.SetTip(objectsFrom, Spyro2BothGamesObjectsNote + " " + Spyro2AllGamesObjectsNote);
        left.Children.Add(Label("Objects from")); left.Children.Add(objectsFrom);
        left.Children.Add(Label("Loose gems from")); left.Children.Add(gemsFrom);
        var flyIn = new CheckBox { Name = "Spyro2RandomGameFlyIn", Content = FlyInText, IsChecked = settings?.FlyIn == true };
        ToolTip.SetTip(flyIn, Spyro2FlyInTip);
        left.Children.Add(flyIn);
        var powers = new CheckBox { Name = "Spyro2RandomGamePowers", Content = "Power-ups in some levels, and power shrines in Winter Tundra (each for a share of the whole game's collectibles)", IsChecked = settings?.Powers == true };
        ToolTip.SetTip(powers, "The game's own power-up gates (superflame, or a supercharge; lit after a few enemies are defeated) in about one level in three, on the way with a metal box just ahead that only that power breaks; and in Winter Tundra shrines that give invincibility, superfly and superflame for good once half, three quarters and all of the game's orbs, talismans, gems (and any dragons and eggs) are found.");
        left.Children.Add(powers);
        var extraHomeworld = Spyro2ExtraHomeworldBox(); left.Children.Add(extraHomeworld);
        // The other games' objectives, whole-game totals (Spyro2Objectives).
        var dragonsBox = new TextBox { Name = "Spyro2RandomGameDragons", Width = 70, Text = (settings?.Dragons ?? 0).ToString(), IsEnabled = spyro1 };
        var eggsBox = new TextBox { Name = "Spyro2RandomGameEggs", Width = 70, Text = (settings?.Eggs ?? 0).ToString(), IsEnabled = yotd };
        ToolTip.SetTip(dragonsBox, Spyro2Objectives.DragonNote + " Needs your Spyro the Dragon disc.");
        ToolTip.SetTip(eggsBox, Spyro2Objectives.EggNote + " Needs your Year of the Dragon disc too.");
        left.Children.Add(Label("Other games' collectibles in the whole game (counted in the Guidebook; each level's 100% counts its own)"));
        left.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = {
            new TextBlock { Text = "Dragons", VerticalAlignment = VerticalAlignment.Center }, dragonsBox,
            new TextBlock { Text = "Year of the Dragon eggs", VerticalAlignment = VerticalAlignment.Center }, eggsBox } });
        int Total(TextBox box) => box.IsEnabled && int.TryParse(box.Text?.Trim(), out int n) ? Math.Clamp(n, 0, Spyro2ObjectiveExe.MaxObjectives) : 0;

        var sources = AddSourcePicker(sourcePanel, "Spyro2RandomGame", SceneryGame.Spyro2, previous?.Sources,
            spyro1, true, yotd, terrainControls[0], look, objectsFrom, gemsFrom, scenery);
        void SyncSources()
        {
            dragonsBox.IsEnabled = spyro1 && sources.Value?.Collectibles.HasFlag(SourceGames.Spyro1) != false;
            eggsBox.IsEnabled = yotd && sources.Value?.Collectibles.HasFlag(SourceGames.Spyro3) != false;
            if (sources.Value != null) fill.IsChecked = true;
            fill.IsEnabled = sources.Value == null;
            objectsFrom.IsEnabled = gemsFrom.IsEnabled = sources.Value == null && fill.IsChecked == true;
        }
        sources.Changed += SyncSources;
        sources.NewSongsBox.IsChecked = previous?.NewSongs == true;
        SyncSources();
        var right = new StackPanel { Spacing = 4, Width = 380 };
        right.Children.Add(Label("Levels given a new ground"));
        var list = new StackPanel { Name = "Spyro2RandomGameLevels", Spacing = 1 };
        var boxes = new Dictionary<int, CheckBox>();
        var chosen = (previous?.Levels is { Count: > 0 } l ? l : [.. Spyro2RandomGameLevels.Select(x => x.Index)]).ToHashSet();
        // Homeworlds too: Summer Forest, Autumn Plains and Winter Tundra get new grounds with all their doorways.
        // Everything new: every level and homeworld a new ground, none kept; lost tasks' rewards placed (the default).
        bool wasEverything = settings?.Everything ?? (previous == null || Spyro2RandomGameWasEverything());
        if (previous == null) chosen.UnionWith(Spyro2RandomGameLevels.Concat(Spyro2RandomGameHomeworlds).Select(l => l.Index));
        var everything = new CheckBox
        {
            Name = "Spyro2RandomGameEverything", FontWeight = FontWeight.SemiBold, IsChecked = wasEverything,
            Content = "Everything new (select all levels and homeworlds)",
        };
        ToolTip.SetTip(everything, "Choose every ordinary level and homeworld. Rewards for displaced missions become pickups.");
        right.Children.Add(everything);
        var rewardsReachable = new CheckBox
        {
            Name = "Spyro2RandomGameKeepRewards", Content = "Place displaced orbs and talismans as pickups",
            IsChecked = wasEverything || settings?.KeepRewards != false, IsEnabled = !wasEverything,
        };
        ToolTip.SetTip(rewardsReachable, "When a task needs its original terrain, its orb or talisman goes on a reachable ledge, at a dead end or near enemies. " +
            "These collectibles keep their original Guidebook entries. The editor checks the route through Dragon Shores and 100%.");
        right.Children.Add(rewardsReachable);
        var homeworlds = new CheckBox
        {
            Name = "Spyro2RandomGameHomeworlds", Content = "Homeworlds too (Summer Forest, Autumn Plains, Winter Tundra: every doorway and boss's door kept)",
            IsChecked = Spyro2RandomGameHomeworlds.Any(h => chosen.Contains(h.Index)),
        };
        ToolTip.SetTip(homeworlds, "Each homeworld gets a new ground with all its doorways: each leads to its level, Spyro comes back out of every level in front of it, " +
            "the doorway gates and the people at them (Moneybags at a doorway he opens) and the boss's door move along, and a saved game starts by its doorway. Its star pads, Moneybags and Elora stand on the new ground.");
        right.Children.Add(homeworlds);
        foreach (var home in Spyro2Levels.All.GroupBy(x => x.Homeworld))
        {
            list.Children.Add(new TextBlock { Text = home.Key, FontWeight = FontWeight.SemiBold, FontSize = 12, Margin = new Thickness(0, 6, 0, 0) });
            foreach (var level in home)
            {
                bool isHome = Spyro2Homeworlds.Takes(level);
                string? why = isHome && homeworlds.IsChecked != true ? $"{level.Name} is a homeworld: tick Homeworlds too to give it a new ground with all its doorways." : Spyro2NewGroundRefusal(level);
                var box = new CheckBox { Name = $"Spyro2RandomGameLevel{level.Index}", Content = level.Name, FontSize = 12, Margin = new Thickness(12, 0, 0, 0), IsEnabled = why == null, IsChecked = why == null && chosen.Contains(level.Index) };
                ToolTip.SetTip(box, why ?? (isHome ? $"{level.Name} gets a new ground with all {Spyro2Homeworlds.DoorwayCount(level)} of its doorways and its boss's door." : $"{level.Name} gets a new ground; its gems still add up, and its orbs' and talisman's givers stand on the new ground."));
                ToolTip.SetShowOnDisabled(box, true);
                boxes[level.Index] = box;
                list.Children.Add(box);
            }
        }
        right.Children.Add(new ScrollViewer { Content = list, MaxHeight = 380 });
        var note = new TextBlock
        {
            Name = "Spyro2RandomGameNote", TextWrapping = TextWrapping.Wrap, FontSize = 12, Opacity = 0.8, MaxWidth = 780,
            Text = "Each level keeps its gem total. Speedways, boss arenas and Dragon Shores keep their original terrain. " +
                   "Both options check the route to 100%. Turn off replacement pickups to keep the original terrain where a mission needs it.",
        };
        everything.IsCheckedChanged += (_, _) =>
        {
            rewardsReachable.IsEnabled = everything.IsChecked != true;
            if (everything.IsChecked != true) return;
            rewardsReachable.IsChecked = true;
            homeworlds.IsChecked = true;
            foreach (var (index, box) in boxes) if (Spyro2RandomGameLevels.Concat(Spyro2RandomGameHomeworlds).Any(l => l.Index == index)) { box.IsEnabled = true; box.IsChecked = true; }
        };
        homeworlds.IsCheckedChanged += (_, _) =>
        {
            foreach (var h in Spyro2RandomGameHomeworlds)
            {
                if (!boxes.TryGetValue(h.Index, out var box)) continue;
                box.IsEnabled = homeworlds.IsChecked == true; box.IsChecked = homeworlds.IsChecked == true;
                ToolTip.SetTip(box, box.IsEnabled ? $"{h.Name} gets a new ground with all {Spyro2Homeworlds.DoorwayCount(h)} of its doorways and its boss's door." : $"{h.Name} is a homeworld: tick Homeworlds too to give it a new ground with all its doorways.");
            }
        };
        RandomGameOptions Read()
        {
            var (kinds, terrainChoices) = terrain();
            return new()
            {
                Seed = long.TryParse(seedBox.Text?.Trim(), out long s) && s > 0 ? s : 1, Difficulty = (LevelDifficulty)Math.Clamp(difficulty.SelectedIndex, 0, 3),
                Sources = sources.Value, Kinds = sources.Value != null ? LookGames.AllGames : kinds, Terrain = sources.Value != null && terrainChoices != null ? terrainChoices with { Style = null } : terrainChoices, Looks = sources.Value != null ? LookGames.AllGames : looks[Math.Clamp(look.SelectedIndex, 0, looks.Count - 1)].Games,
                SceneryFrom = sceneryChoices[Math.Clamp(scenery.SelectedIndex, 0, sceneryChoices.Length - 1)].From, Places = ChosenPlaces(fromGames), FitEncounters = size.SelectedIndex == 2,
                Size = size.SelectedIndex switch { 0 => LevelSize.Small, 1 => LevelSize.Medium, _ => null },
                Swimming = swim.IsChecked, Levels = [.. boxes.Where(b => b.Value.IsChecked == true && b.Value.IsEnabled).Select(b => b.Key).Order()],
                BothGamesObjects = sources.Value != null || spyro1 && objectsFrom.SelectedIndex >= 2,
                AllGamesObjects = sources.Value?.Uses(SceneryGame.YearOfTheDragon) ?? yotd && objectsFrom.SelectedIndex == 3,
                GemSource = sources.Value?.GemChoice() ?? (RandomGemSource)Math.Max(0, gemsFrom.SelectedIndex),
                Turns = previous?.Seed == s ? previous.Turns : null, NewSongs = sources.NewSongs,
            };
        }
        Button cancel = NewButton("Cancel"), make = NewButton("Make Game");
        cancel.Name = "Spyro2RandomGameCancel"; make.Name = "Spyro2RandomGameMake";
        StyleModernPrimaryButton(make, ModernBlue, 132);
        var content = new StackPanel { Margin = new Thickness(20, 16, 20, 8), Spacing = 10 };
        content.Children.Add(new TextBlock { Text = "Make a random Spyro 2 game", FontSize = 20, FontWeight = FontWeight.SemiBold });
        content.Children.Add(new TextBlock { TextWrapping = TextWrapping.Wrap, MaxWidth = 780, FontSize = 13,
            Text = "Choose the levels to rebuild from one seed. Mix sources for their layouts, music and objects. Required tasks and gem totals stay in place. Use Create BIN to export the game." });
        content.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 24, Children = { left, right } });
        var footer = new StackPanel { Margin = new Thickness(20, 6, 20, 16), Spacing = 8, Children = { note } };
        Spyro2RandomGameRequest? answer = null;
        Window? shown = null;
        var made = previous?.Made.Where(m => m.Made).OrderBy(m => m.LevelId).ToList() ?? [];
        if (made.Count > 0)
        {
            var again = Combo("Spyro2RandomGameAgainLevel", made.Select(m => (object)$"{m.Place} ({m.Name})"));
            again.Width = 280; again.HorizontalAlignment = HorizontalAlignment.Left;
            var another = new CheckBox { Name = "Spyro2RandomGameAgainAnotherWay", Content = "Another way (a new seed for it alone)", IsChecked = true };
            var remake = NewButton("Make It Again"); remake.Name = "Spyro2RandomGameAgain";
            footer.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { new TextBlock { Text = "One level again:", VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeight.SemiBold }, again, another, remake } });
            ToolTip.SetTip(remake, "Makes this one level again, with the game's choices; the other levels stay as they are.");
            remake.Click += (_, _) => { answer = new(previous!.Options(), settings?.FillIn ?? true, made[Math.Clamp(again.SelectedIndex, 0, made.Count - 1)].LevelId, another.IsChecked == true); shown?.Close(); };
        }
        footer.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right, Children = { cancel, make } });
        var body = new DockPanel();
        var footerFrame = new Border { BorderBrush = new SolidColorBrush(Color.FromArgb(40, 0, 0, 0)), BorderThickness = new Thickness(0, 1, 0, 0), Child = footer };
        DockPanel.SetDock(footerFrame, Dock.Bottom);
        body.Children.Add(footerFrame);
        body.Children.Add(new ScrollViewer { Content = content, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled });
        var dialog = new Window { Name = "Spyro2RandomGameDialog", Title = "Spyro 2: Random Game", Width = 820, SizeToContent = SizeToContent.Height, CanResize = true, MinHeight = 360, WindowStartupLocation = WindowStartupLocation.CenterOwner, Content = body };
        if (ScreenFit.MaxHeightOver(this) is { } tallest) dialog.MaxHeight = tallest;
        shown = dialog;
        void Show()
        {
            bool valid = ValidRandomGameSeed(seedBox, seedError);
            make.IsEnabled = valid && boxes.Values.Any(x => x.IsEnabled && x.IsChecked == true);
        }
        foreach (var b in boxes.Values) b.IsCheckedChanged += (_, _) => Show();
        seedBox.TextChanged += (_, _) => Show();
        Show();
        cancel.Click += (_, _) => dialog.Close();
        make.Click += (_, _) => { answer = new(Read(), fill.IsChecked == true) { Dragons = sources.Value?.Count(SceneryGame.SpyroTheDragon, Total(dragonsBox), boxes.Count(b => b.Value.IsChecked == true && b.Value.IsEnabled)) ?? Total(dragonsBox), Eggs = sources.Value?.Count(SceneryGame.YearOfTheDragon, Total(eggsBox), boxes.Count(b => b.Value.IsChecked == true && b.Value.IsEnabled)) ?? Total(eggsBox), FlyIn = flyIn.IsChecked == true, Powers = powers.IsChecked == true, Everything = everything.IsChecked == true, KeepRewards = rewardsReachable.IsChecked == true, UseLookObjects = sources.Value == null && objectsFrom.SelectedIndex == 0 }; _spyro2ExtraHomeworldAsked = extraHomeworld.IsChecked == true; dialog.Close(); };
        await dialog.ShowDialog(this);
        return answer;
    }
}
