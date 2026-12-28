using System.Text.Json;
using Spyro.Editor.Core.Diagnostics;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Logic;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.App.Views;

/// <summary>The Spyro 2 Random Game's "Everything new" (the owner, 2026-11-24: "create entirely new levels and homeworlds"):
/// every ordinary level and the three homeworlds get a new ground and none keeps its own; an orb or talisman whose task
/// needed the old ground (or whose giver stands where Spyro can't go) is placed on the new ground as a collectible the
/// game counts as its own (Spyro2Rewards: the game's free orb, the placed talisman), at a dead end, on a ledge or by
/// enemies; the boss doors work on the new homeworlds (Spyro2Homeworlds.BossDoorOverlay); and the checker asks for every
/// boss, Dragon Shores and 100%. What was placed where is kept in random-game-spyro2-rewards.json and said in the window.</summary>
public sealed partial class MainWindow
{
    /// <summary>The rewards placed on new ground, beside random-game-spyro2.json. Its presence identifies an
    /// all-new game saved before generation settings were recorded.</summary>
    internal const string Spyro2RewardsFile = "random-game-spyro2-rewards.json";

    /// <summary>A placed reward: its level, map id and names, where it stands and the kind of place, the stage of the
    /// search that found its spot (0: Spyro 2's own rules; Spyro2RewardGround.Stages), and who gives it for what (null: it lies there).</summary>
    internal sealed record Spyro2RewardRow(int Level, string Place, string Id, string Name, string Task, bool Talisman, string Where, float X, float Y, float Z, int Stage = 0, string? Asked = null);

    /// <summary>Tests: the level (index) whose rewards find no spot the first time they are placed (the game then makes it
    /// again from another seed).</summary>
    internal int? Spyro2RewardNoSpotOnceForTesting { get; set; }

    /// <summary>The rewards placed in the last all-new game made here (tests).</summary>
    internal List<Spyro2RewardRow>? LastSpyro2RewardsForTesting { get; private set; }

    /// <summary>The Random Game window alone (tests: what Make Game asks for).</summary>
    internal Task<Spyro2RandomGameRequest?> Spyro2RandomGameWindowForTestingAsync() => Spyro2RandomGameWindowAsync(null);

    /// <summary>Whether the project's Random Game was made all-new.</summary>
    internal bool Spyro2RandomGameWasEverything() => RandomGameRecord.Read(_workspace.RootPath, "spyro2")?.Spyro2Settings?.Everything
        ?? File.Exists(Path.Combine(_workspace.RootPath, Spyro2RewardsFile));

    private bool Spyro2RandomGameKeepsRewards(RandomGameRecord record) =>
        record.Spyro2Settings?.KeepsRewards ?? Spyro2RandomGameWasEverything();

    private static List<Spyro2RewardRow> ReadSpyro2Rewards(string root)
    {
        try { return JsonSerializer.Deserialize<List<Spyro2RewardRow>>(File.ReadAllText(Path.Combine(root, Spyro2RewardsFile))) ?? []; }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return []; }
    }

    private static void SaveSpyro2Rewards(string root, IEnumerable<Spyro2RewardRow> rows)
    {
        try { File.WriteAllText(Path.Combine(root, Spyro2RewardsFile), JsonSerializer.Serialize(rows.OrderBy(r => r.Level).ThenBy(r => r.Id).ToList(), new JsonSerializerOptions { WriteIndented = true })); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { EditorDiagnostics.RecordAction("Spyro 2 Random Game: the placed rewards were not saved: " + e.Message); }
    }

    /// <summary>Places a made level's rewards (its earlier ones taken out first): the orbs and talisman its new ground can't
    /// give by their tasks, on Spyro's walk as Create BIN writes the level. Returns the rows placed and what found no spot.</summary>
    private async Task<(List<Spyro2RewardRow> Rows, List<string> NoRoom)> PlaceSpyro2RewardsAsync(Spyro2Disc disc, Spyro2Level level, IReadOnlyList<string> peopleOff, long seed)
    {
        var edits = _spyro2Edits.For(level);
        _spyro2Unsaved |= Spyro2Rewards.Clear(edits) > 0;
        var ids = Spyro2GameLogic.ToPlace(level, peopleOff, world: _spyro2Edits.NewWorld,
            carried: Spyro2Rewards.NativeTasks(level, edits));
        if (ids.Count == 0) { SaveSpyro2Edits(); return ([], []); }
        if (Spyro2RewardNoSpotOnceForTesting == level.Index)
        {
            Spyro2RewardNoSpotOnceForTesting = null;
            SaveSpyro2Edits();
            return ([], [.. ids]);
        }
        var library = Spyro2Spyro1Library();
        var copy = Spyro2Edits.FromJson(_spyro2Edits.ToJson()).Find(level.Index)!;
        var data = (await Task.Run(() => Spyro2Export.Preview(disc, level, copy, library))).Level;
        var (placed, noRoom) = Spyro2Rewards.Place(level, edits, data, ids, RandomGamePlanner.SlotSeed(seed ^ 0x5245_5744, level.Index));
        _spyro2Unsaved |= placed.Count > 0;
        GroundSpyro2(level);
        SaveSpyro2Edits();
        // What Create BIN would say of the level with them (too many objects, no memory): the rewards come out again.
        var with = Spyro2Edits.FromJson(_spyro2Edits.ToJson()).Find(level.Index)!;
        if (await Task.Run(() => Spyro2RefusalCarrying(disc, level, with)) is { } refusal)
        {
            _spyro2Unsaved |= Spyro2Rewards.Clear(edits) > 0;
            SaveSpyro2Edits();
            return ([], [.. ids.Select(id => $"{id} ({refusal})")]);
        }
        var asked = await AskForSpyro2OrbsAsync(disc, level, edits, placed, seed, library);
        var map = Spyro2GameLogic.Map(_spyro2Edits.NewWorld);
        var rows = placed.Select(p => map.Location(p.Id) is { } l
            ? new Spyro2RewardRow(level.Index, level.Name, p.Id, l.Name ?? p.Id, l.Task ?? "", p.Talisman, p.Where, p.At.X, p.At.Y, p.At.Z, p.Stage)
            : new Spyro2RewardRow(level.Index, level.Name, p.Id, p.Id, "", p.Talisman, p.Where, p.At.X, p.At.Y, p.At.Z, p.Stage))
            .Select(r => asked.TryGetValue(r.Id, out var a) ? r with { Asked = a.Words, X = a.At.X, Y = a.At.Y, Z = a.At.Z } : r).ToList();
        return (rows, noRoom);
    }

    /// <summary>Gives a made level's placed orbs new objectives of its own (Spyro2Tasks): somebody asks for something this ground
    /// has. As many as fit in the level; the other orbs stay where they lie. Returns who gives which orb for what, by map id.</summary>
    private async Task<Dictionary<string, (string Words, Vector3f At)>> AskForSpyro2OrbsAsync(Spyro2Disc disc, Spyro2Level level, Spyro2LevelEdits edits, IReadOnlyList<Spyro2PlacedReward> placed,
        long seed, Spyro.Editor.Core.Universal.UniversalSourceLibrary? library)
    {
        Dictionary<string, (string, Vector3f)> asked = [];
        if (!Spyro2Tasks.Offered(level) || edits.NewGround is not { IsEmpty: false }) return asked;
        var copy = Spyro2Edits.FromJson(_spyro2Edits.ToJson()).Find(level.Index)!;
        var chosen = await Task.Run(() =>
        {
            var (data, written) = Spyro2Export.Preview(disc, level, copy, library);
            return Spyro2Tasks.Choose(disc, level, copy, data, written, new Spyro2RewardGround(data, requireReturn: true), placed, RandomGamePlanner.SlotSeed(seed ^ 0x5441_534B, level.Index));
        });
        if (chosen.Count == 0) return asked;
        var given = chosen.Select(c => (c.Task, c.Id, Orb: Spyro2Tasks.Give(edits, c.Task))).ToList();
        while (true)
        {
            var with = Spyro2Edits.FromJson(_spyro2Edits.ToJson()).Find(level.Index)!;
            string? refusal = given.Count == 0 ? null : await Task.Run(() => Spyro2RefusalCarrying(disc, level, with));
            if (refusal is null) break;
            EditorDiagnostics.RecordAction($"Spyro 2 objectives: {level.Name} takes {given.Count - 1} of {chosen.Count} ({refusal})");
            Spyro2Tasks.TakeBack(edits, given[^1].Task, given[^1].Orb);
            given.RemoveAt(given.Count - 1);
        }
        _spyro2Unsaved |= given.Count > 0;
        SaveSpyro2Edits();
        var cast = Spyro2Tasks.Cast(disc, level, edits.Tasks);
        foreach (var (task, id, _) in given)
            if (cast.FirstOrDefault(c => c.Task == task && c.Part == 0) is { } who) asked[id] = ($"{who.Name}: {Spyro2Tasks.Words(task, cast)}", task.Position);
        return asked;
    }

    /// <summary>The placed rewards in plain words for the window (by level).</summary>
    internal static string Spyro2RewardsWords(IReadOnlyList<Spyro2RewardRow> rows)
    {
        if (rows.Count == 0) return "No task needed its level's old ground, so no reward was placed.";
        int orbs = rows.Count(r => !r.Talisman), talismans = rows.Count(r => r.Talisman);
        var lines = rows.GroupBy(r => r.Place).Select(g => $"{g.Key}: " + string.Join("; ", g.Select(r =>
            r.Talisman ? $"its talisman ({(r.Task.Length > 0 ? r.Task : "its task")}) at {r.Where}" : r.Asked is { } asked ? $"the orb \"{r.Name}\" (new objective: {asked})" : $"the orb \"{r.Name}\" ({(r.Task.Length > 0 ? r.Task : "its task")}) at {r.Where}")));
        return $"{Count(orbs, "orb")} and {Count(talismans, "talisman")} whose tasks needed the old ground are on the new grounds: somebody of the level asks for something new, or they lie there to pick up (the game counts and saves them as its own):\n" + string.Join("\n", lines);
    }
}
