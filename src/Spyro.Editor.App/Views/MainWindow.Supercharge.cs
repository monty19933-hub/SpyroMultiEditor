using Spyro.Editor.Core.Diagnostics;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Powers;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Universal;
using Spyro.Editor.Core.YearOfTheDragon;

namespace Spyro.Editor.App.Views;

/// <summary>Supercharge tracks and metal chests (<see cref="SuperchargeRules"/>). Spyro the Dragon's tab: a metal chest (class
/// 0x191) is added only to a level with supercharge ground, for only a supercharged Spyro breaks it. Spyro 2 and Year of the
/// Dragon tabs: Random Level's supercharge tracks (the games' own supercharge, <see cref="SuperchargeProgram"/>) and a metal
/// chest at the foot of each (Spyro 2: Sunny Beach's metal box; Year of the Dragon: Spyro the Dragon's metal chest, guarded
/// so only a supercharged Spyro breaks it), put there with the level's random objects.</summary>
public sealed partial class MainWindow
{
    /// <summary>Whether the open level has supercharge ground: a level you built with supercharge faces, one of the
    /// game's levels with supercharge ramps of its own, or one given supercharge tiles with Tile Type….</summary>
    private bool CurrentLevelHasSuperchargeGround()
    {
        if (_currentLevel == null) return false;
        if (_freshSceneDocument != null) return NativeSuperchargeAnimations.Needed(_freshSceneDocument);
        if (NativeSuperchargeAnimations.CarriedBy(_currentLevel.LevelId)) return true;
        try { return UniversalLiquidSplashes.KindsInTerrainEdits(CurrentTerrainEditsPath()).Any(k => k.Type == AuthoredSurfaceKind.Supercharge.Type); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException) { return false; }
    }

    /// <summary>Why a metal chest cannot be added to the open level, in plain words (null when it can, or when the object
    /// is no metal chest).</summary>
    private string? MetalChestAddRefusal(UniversalMobyVariant v) =>
        v.ClassId == SuperchargeRules.Spyro1MetalChestClass && _currentLevel != null && !CurrentLevelHasSuperchargeGround()
            && !_currentMobys.Any(m => !m.IsRemoved && m.ClassId == Spyro.Editor.Core.Powers.Spyro1Powers.GateClass)
            ? SuperchargeRules.NoGroundMessage(_currentLevel.DisplayName is { Length: > 0 } name ? name : _currentLevel.Key) : null;

    /// <summary>The Add Object name of a metal chest (the game's records call it a super flame chest).</summary>
    private static string MetalChestName(string name) => name.Replace("Super flame chest", "Metal chest", StringComparison.Ordinal);

    /// <summary>Why the Random Level window's supercharge tracks are greyed for a hosted level (null: they are offered).</summary>
    private static string? RandomLevelTracksRefusal(Spyro2Level? spyro2, YotdRandomHost? yotd) =>
        spyro2 is { } s2 ? SuperchargeRules.Spyro2TracksRefusal(s2) : yotd is { } y3 ? SuperchargeRules.YotdTracksRefusal(y3.Level) : null;

    /// <summary>Tests: the last words about metal chests put at supercharge tracks' feet.</summary>
    internal string? LastMetalChestWordsForTesting { get; private set; }

    /// <summary>A metal box (Sunny Beach's) at the foot of each supercharge track of the open Spyro 2 level's new ground, where
    /// none stands yet and the level takes it (measured as Create BIN measures it); in words (null: the level has no track).</summary>
    private async Task<string?> GiveSpyro2MetalChestsAsync(Spyro2Disc disc, Spyro2Level level)
    {
        var edits = EditCurrentSpyro2Level();
        var runs = SuperchargeGround.Runs(Spyro2Supercharge.Tracks(edits.NewGround, null, level.Name));
        if (runs.Count == 0) return LastMetalChestWordsForTesting = null;
        int given = 0; string? why = null;
        var snapshot = Spyro2Edits.FromJson(_spyro2Edits.ToJson()).For(level);
        var library = Spyro2Spyro1Library();
        Spyro2ScatterSurvey route;
        try
        {
            route = await Task.Run(() =>
            {
                var data = Spyro2Export.Preview(disc, level, snapshot, library).Level;
                return Spyro2ScatterFloor.From(data, allowTracks: true).Survey(data.Start, requireReturn: true);
            });
        }
        catch (InvalidDataException e)
        {
            return LastMetalChestWordsForTesting = $"Skipped the metal boxes because the track could not be checked. {e.Message}";
        }
        if (CurrentSpyro2Level()?.Index != level.Index) return null;
        edits.Imported ??= new Spyro2ImportEdits();
        foreach (var run in runs)
        {
            if (edits.Imported.Objects.Any(o => Spyro2Powers.IsMetalBox(o) && MathF.Abs(o.Position.X - run.Chest.X) < 120 && MathF.Abs(o.Position.Y - run.Chest.Y) < 120)) { given++; continue; }
            if (!run.CanChargeTo(route, run.Chest)) { why = "no clear charge and return route"; continue; }
            var box = Spyro2Powers.AddMetalBox(edits.Imported, run.Chest, run.ChestHeading);
            // (Measured on the level as it is now, its new ground and the supercharge in: the box kind's own check reads the
            // level as released.)
            why = await Task.Run(() => Spyro2RefusalCarrying(disc, level, Spyro2Edits.FromJson(_spyro2Edits.ToJson()).Find(level.Index)!));
            if (why is null) given++;
            else edits.Imported.Remove(box.Id);
        }
        RebuildSpyro2Rows(); Spyro2Changed(); RefreshSpyro2Panels();
        return LastMetalChestWordsForTesting = given == runs.Count
            ? $"A metal box (Sunny Beach's) waits at the foot of {(runs.Count == 1 ? "the supercharge track" : $"each of the {runs.Count} supercharge tracks")}: only a supercharged Spyro (or superflame) breaks it."
            : $"{runs.Count - given} of the supercharge tracks has no metal box at its foot: {why}";
    }

    /// <summary>Why a metal chest can't go into the open Year of the Dragon area (null: it can, or the kind is not one): only
    /// a supercharged Spyro breaks it, so the level's main area must have supercharge ground (a random level made with
    /// supercharge tracks).</summary>
    private string? YotdMetalChestRefusal(string key, YotdAreaRow here)
    {
        if (key != YearOfTheDragonSupercharge.MetalChestKind) return null;
        var level = YearOfTheDragonLevels.All[here.Level];
        return YearOfTheDragonSupercharge.HasGround(_yotdEdits.Find(here.Level, 0)?.NewGround) ? null : SuperchargeRules.NoHostedGroundMessage(level.Name);
    }

    /// <summary>A metal chest (Spyro the Dragon's, guarded so only a supercharged Spyro breaks it) at the foot of each
    /// supercharge track of a Year of the Dragon level's new ground, in place of one of the level's own baskets (its gems go
    /// into the chest, so the level's gems still add up), where the level takes it; in words (null: no track).</summary>
    private async Task<string?> GiveYotdMetalChestsAsync(YearOfTheDragonLevel level, byte[] entry)
    {
        var area = new YearOfTheDragonArea(level, 0);
        var runs = YearOfTheDragonSupercharge.Runs(_yotdEdits.Find(level.Index, 0)?.NewGround, level.Name);
        if (runs.Count == 0) return null;
        var objects = YearOfTheDragonAreaData.Parse(area, entry).Objects;
        int given = 0; string? why = null;
        foreach (var run in runs)
        {
            var main = _yotdEdits.For(area);
            if (main.Foreign.Any(f => f.Kind == YearOfTheDragonSupercharge.MetalChestKind && MathF.Abs(f.Position.X - run.Chest.X) < 120 && MathF.Abs(f.Position.Y - run.Chest.Y) < 120)) { given++; continue; }
            // One of the level's own baskets (still standing, not already traded for another game's object) gives its gems.
            var basket = objects.Where(o => YearOfTheDragonNewGroundObjects.Role(o) == "container" && main.Find(o.Index) is not { Removed: true })
                .OrderByDescending(o => main.Find(o.Index)?.GemValue ?? o.Byte50).FirstOrDefault();
            if (basket is null) { why = $"{level.Name} has no basket of its own left to give the chest its gems"; continue; }
            string before = _yotdEdits.ToJson();
            int gems = main.Find(basket.Index)?.GemValue ?? basket.Byte50;
            var change = main.Change(basket.Index); change.Removed = true; change.Position = run.Chest;
            main.AddForeign(YearOfTheDragonSupercharge.MetalChestKind, run.Chest, run.ChestHeading, gems > 0 ? gems : null).Replaces = basket.Index;
            why = await Task.Run(() => YotdLevelRefusal(level));
            if (why is null) given++;
            else _yotdEdits = YotdEdits.FromJson(before);
        }
        GroundYotd(area);
        RebuildYotdRows(); RefreshYotdPanels();
        return LastMetalChestWordsForTesting = given == runs.Count
            ? $"A metal chest (Spyro the Dragon's) waits at the foot of {(runs.Count == 1 ? "the supercharge track" : $"each of the {runs.Count} supercharge tracks")}, with one of the level's baskets' gems in it: only a supercharged Spyro breaks it."
            : $"{runs.Count - given} of the supercharge tracks has no metal chest at its foot: {why}.";
    }

    /// <summary>A Random Game's metal boxes: one at the foot of every supercharge track of the levels made (each level measured
    /// as Create BIN measures it, with what the game puts in every level); in words ("" when no level has a track).</summary>
    private async Task<string> GiveSpyro2RandomGameMetalBoxesAsync(Spyro2Disc disc, RandomGameRecord record, int? only)
    {
        int levels = 0, boxes = 0; List<string> without = [];
        foreach (var made in record.Made.Where(m => m.Made && (only is null || only == m.LevelId)))
        {
            var level = Spyro2LevelAt(made.LevelId);
            if (Spyro2Supercharge.Tracks(_spyro2Edits.Find(level.Index)?.NewGround, null, level.Name).Count == 0) continue;
            if (!await OpenSpyro2LevelByIndexAsync(level.Index) || CurrentSpyro2Level()?.Index != level.Index) continue;
            levels++;
            string? words = await GiveSpyro2MetalChestsAsync(disc, level);
            int now = _spyro2Edits.Find(level.Index)?.Imported?.Objects.Count(Spyro2Powers.IsMetalBox) ?? 0;
            boxes += now;
            if (now == 0 && words is not null) without.Add($"{level.Name}: {words}");
        }
        if (levels == 0) return "";
        Spyro2Changed(); SaveSpyro2Edits();
        EditorDiagnostics.RecordAction("Spyro 2 Random Game: supercharge tracks", $"{levels} level(s), {boxes} metal box(es)" + (without.Count > 0 ? " · " + string.Join(" | ", without) : ""));
        return $"Supercharge tracks in {levels} level{(levels == 1 ? "" : "s")}, {boxes} with a metal box at the foot.";
    }
}
