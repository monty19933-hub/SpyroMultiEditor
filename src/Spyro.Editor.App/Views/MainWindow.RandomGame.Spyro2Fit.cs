using Spyro.Editor.Core.Diagnostics;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Grounding;
using Spyro.Editor.Core.Logic;
using Spyro.Editor.Core.Powers;
using Spyro.Editor.Core.Spyro2;

using Spyro.Editor.Core.Music.NewSongs;

namespace Spyro.Editor.App.Views;

/// <summary>A Spyro 2 Random Game never handed out unbuildable (owner's showcase, 2026-11-29: three all-new games with
/// power-ups and the extra homeworld passed the logic check and then Create BIN refused them — Skelos Badlands' objects
/// numbered past 254 once a power-up was added, Autumn Plains without the memory for the dragons and eggs' code every level
/// carries). Each level is made measured with the code the game will put in it (<see cref="Spyro2GameCode"/>: its fly-in,
/// the dragons and eggs' code, the shrines' code); each later step (power-ups, fly-ins, dragons and eggs) is measured as
/// Create BIN measures the level; and at the end the whole game is measured exactly as Create BIN measures it
/// (<see cref="Spyro2Export.Problems"/>, the levels left out taken out, the logic) and every level it would refuse is fixed:
/// its power-up taken out, its fly-in off, made again from its next seed (its rewards, dragons and eggs placed again), or
/// fewer of the other games' dragons and eggs. Fix It For Me on Create BIN's window does the same for a game made before.</summary>
public sealed partial class MainWindow
{
    /// <summary>The code the Random Game being made will put in its levels (null: none being made).</summary>
    private Spyro2GameCode? _spyro2GameCode;

    /// <summary>How many rounds of fixing the whole game is given, and how many times one level is made again.</summary>
    internal const int Spyro2FitRounds = 8, Spyro2FitRemakes = 2;

    /// <summary>Tests: answers Create BIN's offer to fix a Random Game it would refuse (its words → true: Fix It For Me).</summary>
    internal static Func<IReadOnlyList<string>, bool>? Spyro2FixItAnswerForTesting;

    /// <summary>The code a Random Game asked for puts in its levels: the dragons and eggs' code when the game will hold any
    /// (an all-new game places talismans; dragons or eggs asked for; or the project holds some already), the shrines' code
    /// when it gets shrines (or holds them), the fly-in where asked.</summary>
    private Spyro2GameCode Spyro2GameCodeFor(Spyro2RandomGameRequest request, bool keepRewards)
    {
        int shrines = Spyro2Powers.Prepare(_spyro2Edits).Sets.Count;
        // (An all-new game places at most the game's 14 talismans as collectibles.)
        int objectives = Math.Max(Spyro2ObjectivesOfProject(), (keepRewards ? 14 : 0) + request.Dragons + request.Eggs);
        return new(FlyIn: request.FlyIn, Objectives: objectives, ShrineSets: request.Powers ? Math.Max(shrines, PowerShrineHomes.Plan(PowerGame.Spyro2).Count) : shrines);
    }

    /// <summary>The code the project's game puts in its levels as it stands (for fixing a game made before): the dragons and
    /// eggs' code when it holds any (or a placed talisman), the shrines' code, a fly-in where any level has one.</summary>
    private Spyro2GameCode Spyro2GameCodeOfProject() =>
        new(FlyIn: _spyro2Edits.Levels.Any(l => l.Look?.FlyIn == true), Objectives: Spyro2ObjectivesOfProject(), ShrineSets: Spyro2Powers.Prepare(_spyro2Edits).Sets.Count);

    /// <summary>The dragons, eggs and placed talismans the project's Spyro 2 game holds (the dragons and eggs' code counts them).</summary>
    private int Spyro2ObjectivesOfProject() =>
        _spyro2Edits.Levels.Sum(l => l.FromSpyro1?.Objects.Count(o => o.Objective == true) ?? 0);

    /// <summary>Why Create BIN would refuse <paramref name="level"/> with <paramref name="edits"/> once it carries the code the
    /// game being made will put in it (<paramref name="also"/> adds to it); null: it would not.</summary>
    private string? Spyro2RefusalCarrying(Spyro2Disc disc, Spyro2Level level, Spyro2LevelEdits edits, Spyro2GameCode? also = null)
    {
        var code = _spyro2GameCode ?? new();
        if (also is { } more) code = code.With(more);
        return code.IsEmpty ? Spyro2Export.Refusal(disc, level, edits, Spyro2Spyro1Library()) : Spyro2Export.Refusal(disc, level, edits, Spyro2Spyro1Library(), code);
    }

    /// <summary>What Create BIN would refuse the game with, measured as Create BIN measures it (the edits as saved, the levels
    /// left out taken out, then <see cref="ISpyro2Source.Problems"/> and the Random Game's logic).</summary>
    private static List<Spyro2ExportProblem> Spyro2CreateBinMeasure(ISpyro2Source source, Spyro2Edits edits, Func<Spyro2Edits, string?> unfinishable)
    {
        var problems = source.Problems(edits).ToList();
        if (unfinishable(edits) is { } why) problems.Add(new(null, why));
        return problems;
    }

    private async Task<List<Spyro2ExportProblem>> Spyro2CreateBinProblemsAsync()
    {
        if (_spyro2Source is not { } source) return [];
        SaveSpyro2Edits();
        var edits = Spyro2Edits.FromJson(_spyro2Edits.ToJson());
        WithoutSpyro2LeftOut(edits);
        return await Task.Run(() => Spyro2CreateBinMeasure(source, edits, Spyro2RandomGameRefusal));
    }

    /// <summary>Stands what the game placed (the grounding check Create BIN asks about): each changed level whose objects
    /// are not standing right is stood as Create BIN's Fix It stands it. Returns how many objects were stood.</summary>
    private async Task<int> StandSpyro2GameAsync(int? only)
    {
        if (!ObjectGrounding.Enabled || _spyro2Source?.Disc is not { } disc) return 0;
        var levels = _spyro2Edits.Levels.Where(l => !l.IsEmpty && l.Level >= 0 && l.Level < Spyro2Levels.Count && (only is null || only == l.Level)).Select(l => l.Level).ToList();
        List<int> wrong = [];
        await Task.Run(() =>
        {
            foreach (int index in levels)
                try { if (_spyro2Edits.Find(index) is { } e && Spyro2Grounding.Check(disc, Spyro2LevelAt(index), e) is { WrongBefore: > 0 }) wrong.Add(index); }
                catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException) { }
        });
        int stood = 0;
        foreach (int index in wrong) stood += GroundSpyro2(Spyro2LevelAt(index))?.Changed ?? 0;
        if (stood > 0) SaveSpyro2Edits();
        return stood;
    }

    /// <summary>The whole game measured as Create BIN measures it, and each level it would refuse fixed, a step at a time,
    /// until nothing stops it (or nothing more can be done): an object added by hand that can't be there and the level's power-up (and its metal box) taken out; its fly-in
    /// off; the level made again from its next seed (a Random Game's level: its rewards, dragons and eggs placed again);
    /// one of the other games' dragons or eggs fewer. What was done goes into <paramref name="notes"/>; returns what still
    /// stops Create BIN (empty: nothing).</summary>
    internal async Task<List<Spyro2ExportProblem>> FitSpyro2RandomGameAsync(Spyro2Disc disc, bool fill, List<string> notes, int? only = null)
    {
        string root = _workspace.RootPath;
        using var hatchling = UseProjectCrossoverHatchling();
        var remade = new Dictionary<int, int>();
        var code = _spyro2GameCode;
        // A game made before: each level made again is measured with the code the game puts in it as it stands.
        _spyro2GameCode ??= Spyro2GameCodeOfProject();
        try { return await FitSpyro2RandomGameCoreAsync(disc, fill, notes, root, remade, only); }
        finally { _spyro2GameCode = code; }
    }

    private async Task<List<Spyro2ExportProblem>> FitSpyro2RandomGameCoreAsync(Spyro2Disc disc, bool fill, List<string> notes, string root, Dictionary<int, int> remade, int? only)
    {
        var problems = await Spyro2CreateBinProblemsAsync();
        for (int round = 0; round < Spyro2FitRounds && problems.Count > 0 && _workspace.RootPath == root; round++)
        {
            bool changed = false;
            // The other games' songs: Spyro 2's song list holds as many as the songs no level plays any more (a level made
            // later can play an earlier level's song again), and the disc as many minutes: levels share them until they fit.
            if (only is null && Spyro2SongsFromSpyro1.Plan(_spyro2Edits).Problem is { } songs)
            {
                var shared = ShareSpyro2Songs();
                if (shared.Count > 0)
                {
                    notes.Add($"{string.Join(", ", shared)} {(shared.Count == 1 ? "shares" : "share")} another level's song of the other games ({songs})");
                    changed = true; _spyro2Unsaved = true; SaveSpyro2Edits();
                }
            }
            foreach (var group in problems.Where(p => p.Level is int i && i >= 0 && i < Spyro2Levels.Count && (only is null || only == i)).GroupBy(p => p.Level!.Value))
            {
                var level = Spyro2LevelAt(group.Key);
                string why = group.First().Message;
                _spyro2Status.Text = $"Random Game: making {level.Name} fit what Create BIN measures…";
                EditorDiagnostics.RecordAction($"Spyro 2 Random Game: Create BIN would refuse {level.Name}", why);
                var edits = _spyro2Edits.Find(level.Index);
                // An object of another level added by hand that Create BIN names as what stops it (a kind the editor refuses
                // since it was added): only that comes out this round, nothing else done to the level would help.
                var brought = edits?.Imported;
                var never = brought is { IsEmpty: false }
                    ? await Task.Run(() => brought.Refused([.. group.Select(p => p.Message)], o => o.SourceLevel >= 0 && o.SourceLevel < Spyro2Levels.Count ? Spyro2ObjectImport.Refusal(disc, level, Spyro2Levels.All[o.SourceLevel], o.SourceIndex) : null)) : [];
                if (never.Count > 0)
                {
                    foreach (var (o, _) in never) brought!.Remove(o.Id);
                    notes.Add($"{level.Name}: {(never.Count == 1 ? "an object" : $"{never.Count} objects")} from {string.Join(" and ", never.Select(n => Spyro2Levels.All[n.Object.SourceLevel].Name).Distinct())} taken out ({never[0].Why.Split(" If it is already")[0]})");
                    changed = true;
                }
                // Its power-up (the gate and the metal box beside it): the last thing the game put in it.
                else if (edits?.Imported?.Objects.RemoveAll(o => Spyro2Powers.GateOf(o) is not null || Spyro2Powers.IsMetalBox(o)) is > 0)
                {
                    notes.Add($"{level.Name}: its power-up was taken out, so Create BIN can make it ({why})");
                    changed = true;
                }
                else if (Spyro2LookEditing.HasFlyIn(_spyro2Edits, level))
                {
                    Spyro2LookEditing.SetFlyIn(_spyro2Edits, level, false);
                    notes.Add($"{level.Name}: no fly-in, so Create BIN can make it ({why})");
                    changed = true;
                }
                else if (RandomGameRecord.Read(root, "spyro2")?.Made.Any(m => m.LevelId == level.Index && m.Made) == true && remade.GetValueOrDefault(level.Index) < Spyro2FitRemakes)
                {
                    remade[level.Index] = remade.GetValueOrDefault(level.Index) + 1;
                    notes.Add($"{level.Name}: made again from its next seed, so Create BIN can make it ({why})");
                    await RemakeSpyro2RandomGameLevelAsync(disc, level, fill);
                    changed = true;
                }
                else if (edits?.FromSpyro1?.Objects.LastOrDefault(o => o.Objective == true && o.Class != Spyro2Objectives.TalismanId) is { } last)
                {
                    edits.FromSpyro1.Remove(last.Id);
                    notes.Add($"{level.Name}: one {(last.Class == Spyro2Objectives.EggId ? "Year of the Dragon egg" : "dragon")} fewer, so Create BIN can make it ({why})");
                    changed = true;
                }
                if (changed) { _spyro2Unsaved = true; SaveSpyro2Edits(); }
            }
            if (!changed) break;
            Spyro2Changed();
            problems = await Spyro2CreateBinProblemsAsync();
        }
        if (CurrentSpyro2Level() is { } open && _spyro2Edits.Find(open.Index) is not null) { RebuildSpyro2Rows(); RefreshSpyro2Panels(); }
        foreach (var p in problems) EditorDiagnostics.RecordAction("Spyro 2 Random Game: Create BIN would still stop", p.Message);
        return problems;
    }

    /// <summary>Levels playing the other games' songs share them until the game's song list and the disc hold them: the
    /// song fewest levels play (the latest of them first) is given up, its levels taking the song of the same game most
    /// levels play. Returns the levels that took another's song.</summary>
    private List<string> ShareSpyro2Songs()
    {
        List<string> moved = [];
        for (int guard = 0; guard < 64 && Spyro2SongsFromSpyro1.Plan(_spyro2Edits).Problem is not null; guard++)
        {
            var playing = Spyro2Levels.All.Select(l => (Level: l, Track: Spyro2LookEditing.Spyro1SongOf(_spyro2Edits, l))).Where(p => p.Track is not null).ToList();
            var tracks = playing.GroupBy(p => p.Track!.Value).ToList();
            if (tracks.Count <= 1) break;
            var drop = tracks.OrderBy(t => t.Count()).ThenByDescending(t => t.Max(p => p.Level.Index)).First();
            // (A brand-new song gives way to the one most like it.)
            int keep = NewSong.Of(drop.Key) is { } dropped && NewSongChooser.Closest(dropped, tracks.Where(t => t.Key != drop.Key).Select(t => NewSong.Of(t.Key)).OfType<NewSong>()) is { } alike ? alike.TrackId
                : tracks.Where(t => t.Key != drop.Key).OrderByDescending(t => Spyro2SongsFromSpyro1.IsYotd(t.Key) == Spyro2SongsFromSpyro1.IsYotd(drop.Key)).ThenByDescending(t => t.Count()).First().Key;
            foreach (var (level, _) in drop) { Spyro2LookEditing.SetSpyro1Song(_spyro2Edits, level, keep); moved.Add(level.Name); }
        }
        return moved;
    }

    /// <summary>One level of the project's Random Game made again from its next seed, as "one level again, another way"
    /// makes it (its look and kind as the game dealt them), its rewards placed again (an all-new game) and the dragons and
    /// eggs it held spread on it again.</summary>
    private async Task RemakeSpyro2RandomGameLevelAsync(Spyro2Disc disc, Spyro2Level level, bool fill)
    {
        string root = _workspace.RootPath;
        if (RandomGameRecord.Read(root, "spyro2") is not { } previous) return;
        var mine = _spyro2Edits.Find(level.Index)?.FromSpyro1?.Objects.Where(o => o.Objective == true && o.Random == true && o.Class != Spyro2Objectives.TalismanId).ToList() ?? [];
        int eggs = mine.Count(o => o.Class == Spyro2Objectives.EggId), dragons = mine.Count - eggs;
        var options = previous.Options();
        options = options with { Turns = new Dictionary<int, int>(options.Turns ?? new Dictionary<int, int>()) { [level.Index] = options.TurnOf(level.Index) + 1 } };
        var record = previous with { Turns = options.Turns?.ToDictionary() };
        var settings = previous.Spyro2Settings;
        fill = settings is null ? fill : settings.FillIn && !settings.ClearObjects;
        var places = previous.Made.Where(m => m.Made || m.LevelId == level.Index).Select(m => m.LevelId).Distinct().Order().ToList();
        var dealt = await DealRandomGameAsync(options, [.. places.Select(i => (i, RandomGamePlanner.Spyro2LevelOptions(options, i)))]);
        var songs = new HashSet<int>();
        async Task<RandomGameRecord> Again(Spyro2Level l, RandomGameRecord game, bool landOnly)
        {
            var turns = new Dictionary<int, int>(game.Turns ?? []) { [l.Index] = (game.Turns?.GetValueOrDefault(l.Index) ?? 0) + 1 };
            game = game with { Turns = turns };
            var o = game.Options();
            if (landOnly) o = o with { Places = PlacesMix.None };
            var deal = dealt.GetValueOrDefault(l.Index);
            var seed = RandomGamePlanner.Spyro2LevelOptions(o, l.Index).Seed;
            game = game.With(await MakeSpyro2RandomGameLevelAsync(l, disc, o, fill, settings?.OwnSky == true, settings?.ClearObjects == true, deal is null ? null : deal with { Options = deal.Options with { Seed = seed, Places = o.Places } }, songs, settings?.UseLookObjects ?? true));
            game.Save(root);
            return game;
        }
        var made = await MakeSpyro2RandomGameLevelAsync(level, disc, options, fill, settings?.OwnSky == true, settings?.ClearObjects == true, dealt.GetValueOrDefault(level.Index), songs, settings?.UseLookObjects ?? true);
        record = record.With(made);
        record.Save(root);
        if (Spyro2RandomGameKeepsRewards(previous))
            (record, _) = await CheckSpyro2RewardsAsync(disc, record, level.Index, Spyro2RandomGameWasEverything(), Again);
        else (record, _) = await CheckSpyro2RandomGameAsync(disc, record, Spyro2RandomGamePlan(places), level.Index);
        record.Save(root);
        if (dragons + eggs > 0 && made.Made && await OpenSpyro2LevelByIndexAsync(level.Index) && CurrentSpyro2Level()?.Index == level.Index)
        {
            await SpreadSpyro2ObjectivesAsync(level, disc, options.Seed + level.Index + 1_000 * options.TurnOf(level.Index), dragons, eggs);
            SaveSpyro2Edits();
        }
        EditorDiagnostics.RecordAction($"Spyro 2 Random Game: {level.Name} made again (turn {options.TurnOf(level.Index)}): {(made.Made ? made.Name : "kept its own ground")}");
    }

    /// <summary>Gives the levels made the fly-in asked for, each measured as Create BIN measures it with the fly-in (a level
    /// it would refuse with one keeps none, and is said). Returns how many have it, and what was left without.</summary>
    private async Task<(int Given, List<string> Without)> GiveSpyro2FlyInAsync(IEnumerable<int> levelIndexes)
    {
        int n = 0;
        List<string> without = [];
        var disc = _spyro2Source?.Disc;
        foreach (int index in levelIndexes.Distinct())
        {
            var level = Spyro2LevelAt(index);
            if (Spyro2FlyIn.Refusal(level) is not null) continue;
            Spyro2LookEditing.SetFlyIn(_spyro2Edits, level, true);
            if (disc is not null && _spyro2Edits.Find(index) is { } edits)
            {
                var copy = Spyro2Edits.FromJson(_spyro2Edits.ToJson()).Find(index)!;
                if (await Task.Run(() => Spyro2RefusalCarrying(disc, level, copy)) is { } why)
                {
                    Spyro2LookEditing.SetFlyIn(_spyro2Edits, level, false);
                    without.Add($"{level.Name} has no fly-in ({why})");
                    continue;
                }
            }
            n++;
        }
        return (n, without);
    }
}
