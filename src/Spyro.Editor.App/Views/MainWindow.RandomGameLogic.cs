using Spyro.Editor.Core.Diagnostics;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Logic;
using Spyro.Editor.Core.Objectives;
using Spyro.Editor.Core.Persistence;

namespace Spyro.Editor.App.Views;

/// <summary>The randomizer's logic on the Spyro the Dragon tab (<see cref="RandomGameLogic"/>, FORMAT.md "Random games"):
/// Random Game checks its plan, and again the game as made, that every boss, the ending and every level can be reached
/// with what the places really hold; when not, it moves what may move, makes the offending level again with other seeds,
/// then keeps that place's own level, and says plainly what is still blocked. Create BIN checks the game it is about to
/// make the same way; Random Level Here, Random Homeworld and Fix It For Me say when the game as a whole can no longer be
/// finished. The route is kept in random-game-route.json.</summary>
public sealed partial class MainWindow
{
    /// <summary>Tests: the last verdict the logic gave (Random Game, Create BIN).</summary>
    internal RandomGameLogicOutcome? LastRandomGameLogicForTesting { get; private set; }
    /// <summary>The line Create BIN adds to its result (the route's, or a warning).</summary>
    private string _createBinLogicLine = "";
    private readonly Dictionary<string, (DateTime When, long Size, Spyro1LogicPlace Place)> _logicScenes = new(StringComparer.Ordinal);

    /// <summary>The levels built in the game's places as Create BIN takes them (what Fix It For Me left out is not), each
    /// counted from its saved objects (a level's file is read again only when it changed).</summary>
    internal IReadOnlyList<Spyro1LogicPlace> ProjectLogicPlaces(string root, bool forExport = false)
    {
        List<Spyro1LogicPlace> places = [];
        foreach (var slot in RandomGameSlots.SpyroTheDragon)
        {
            if (IsLeftOut(ExportParts.Built(slot.Key))) continue;
            string path = SceneDocumentStore.PathForTarget(root, slot.Key);
            var info = new FileInfo(path);
            if (!info.Exists) continue;
            if (!_logicScenes.TryGetValue(path, out var hit) || hit.When != info.LastWriteTimeUtc || hit.Size != info.Length)
            {
                try { hit = (info.LastWriteTimeUtc, info.Length, Spyro1RandomGameLogic.FromScene(SceneDocument.Read(path), slot.LevelId)); }
                catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or System.Text.Json.JsonException)
                {
                    if (forExport) throw new InvalidDataException($"Could not verify the saved level for {slot.Name}. {e.Message}", e);
                    continue;
                }
                _logicScenes[path] = hit;
            }
            places.Add(hit.Place);
        }
        return places;
    }

    private ObjectiveEndGoal ProjectEndGoalForLogic(string root)
    {
        if (IsLeftOut(ExportParts.EndGoal)) return ObjectiveEndGoal.Everything;
        try { return ObjectiveEndGoal.Load(root); }
        catch (Exception e) when (e is IOException or InvalidDataException or InvalidOperationException or System.Text.Json.JsonException or FormatException) { return ObjectiveEndGoal.Everything; }
    }

    /// <summary>The game the project makes, as its logic sees it (null: no level is built in the game's places).</summary>
    internal RandomGameLogicGame? ProjectLogicGame()
    {
        string root = _workspace.RootPath;
        if (string.IsNullOrEmpty(root)) return null;
        var places = ProjectLogicPlaces(root);
        return places.Count == 0 ? null : Spyro1RandomGameLogic.Build(places, ProjectEndGoalForLogic(root), RandomGameRecord.Read(root)?.Seed ?? 0);
    }

    /// <summary>" Note: this game cannot be finished. …" when the game as a whole can no longer be finished; empty when it
    /// can (or nothing is built in the game's places).</summary>
    internal string ProjectLogicWarning()
    {
        try
        {
            return ProjectLogicGame() is { } game && RandomGameLogic.Check(game, Spyro1RandomGameLogic.Rules) is { Finishable: false } verdict
                ? " Note: " + verdict.Refusal.Replace("This game cannot be finished.", "the game as a whole can no longer be finished:", StringComparison.Ordinal) : "";
        }
        catch (Exception e) when (e is IOException or InvalidDataException or ArgumentException or InvalidOperationException) { return ""; }
    }

    /// <summary>Random Game's plan, checked before anything is made (everything placed as planned).</summary>
    internal static RandomGameLogicVerdict RandomGamePlanLogic(RandomGamePlan plan, ObjectiveEndGoal goal) =>
        RandomGameLogic.Check(Spyro1RandomGameLogic.Build(Spyro1RandomGameLogic.FromPlan(plan), goal, plan.Options.Seed), Spyro1RandomGameLogic.Rules);

    /// <summary>After Random Game made its places: the game as made, fixed in order while it cannot be finished; the route
    /// saved. Returns the outcome (its words go into the result).</summary>
    private async Task<RandomGameLogicOutcome?> RandomGameLogicAfterMakingAsync(RandomGameRecord record, Action<string> progress, int? only)
    {
        string root = _workspace.RootPath;
        var host = new Spyro1LogicHost(this, root, record, progress, fromScenes: true, only: only);
        RandomGameLogicOutcome outcome;
        try
        {
            await KeepEveryDragonAsync(host, progress);
            outcome = await RandomGameLogic.FixAsync(host, Spyro1RandomGameLogic.Rules);
        }
        catch (Exception e) when (e is IOException or InvalidDataException or ArgumentException or InvalidOperationException)
        {
            EditorDiagnostics.RecordException("Random Game: the game's logic", e);
            return null;
        }
        SaveRandomGameRoute(root, outcome);
        LastRandomGameLogicForTesting = outcome;
        EditorDiagnostics.RecordAction("Random Game: logic", outcome.Words);
        return outcome;
    }

    /// <summary>Before Create BIN: the game it is about to make, checked. A Random Game's game that cannot be finished is
    /// fixed the same way (its own places only); still not: Create BIN stops and says what is blocked. Any other project
    /// is only told, and so are Fix It For Me's own runs: also of an object in a generated level that Spyro cannot get to and
    /// back from (moved there by hand, or in a level an earlier version made). Returns false when Create BIN must stop.</summary>
    private async Task<bool> RandomGameLogicBeforeCreateBinAsync()
    {
        _createBinLogicLine = "";
        string root = _workspace.RootPath;
        var record = RandomGameRecord.Read(root);
        bool onlyTold = record == null || _quietCreate;
        // Repairs can change a scene after the first check. Only verify the files that
        // actually go into this export, including any newly written by the repair.
        bool ReadableLevels()
        {
            // (Fix It For Me goes on to the export's own refusal, which names the level it can leave out.)
            if (_quietCreate) return true;
            try { ProjectLogicPlaces(root, forExport: true); return true; }
            catch (InvalidDataException e)
            {
                EditorDiagnostics.RecordException("Create BIN: saved level", e);
                _statusText.Text = $"Create BIN stopped. {e.Message}";
                return false;
            }
        }
        RandomGameLogicGame? game;
        try
        {
            if (!ReadableLevels()) return false;
            game = ProjectLogicGame();
        }
        catch (Exception e) when (e is IOException or InvalidDataException or ArgumentException or InvalidOperationException)
        {
            EditorDiagnostics.RecordException("Create BIN: the game's logic", e);
            if (onlyTold) return true;
            _statusText.Text = $"Create BIN stopped. The campaign could not be checked. {e.Message}";
            return false;
        }
        if (game == null) return true;
        var verdict = RandomGameLogic.Check(game, Spyro1RandomGameLogic.Rules);
        RandomGameLogicOutcome outcome = new(verdict, []);
        if (!verdict.Finishable && record != null && !onlyTold)
        {
            // (Fix It For Me's own runs of Create BIN only say it: what it leaves out is the user's to put back.)
            var host = new Spyro1LogicHost(this, root, record, s => ReportCreateBinProgress("Checking the game…", "Create BIN: " + s), fromScenes: true);
            // (Random objects and Random Level wait while Create BIN runs: the fix works before the game is made.)
            bool busy = _createBinBusy;
            _createBinBusy = false;
            try { outcome = await RandomGameLogic.FixAsync(host, Spyro1RandomGameLogic.Rules); }
            catch (Exception e) when (e is IOException or InvalidDataException or ArgumentException or InvalidOperationException or UnauthorizedAccessException)
            {
                EditorDiagnostics.RecordException("Create BIN: fixing the game's logic", e);
                outcome = new(RandomGameLogic.Check(ProjectLogicGame() ?? game, Spyro1RandomGameLogic.Rules), [$"(Fixing it stopped: {e.Message})"]);
            }
            finally { _createBinBusy = busy; }
            if (!ReadableLevels()) return false;
        }
        LastRandomGameLogicForTesting = outcome;
        if (record != null) SaveRandomGameRoute(root, outcome);
        if (outcome.Finishable)
        {
            _createBinLogicLine = record != null || outcome.Done.Count > 0 ? " " + outcome.Words : "";
            return true;
        }
        EditorDiagnostics.RecordWarning("Create BIN: the game cannot be finished", outcome.Words);
        if (onlyTold) { _createBinLogicLine = " Note: " + outcome.Verdict.Refusal.Replace("This game cannot be finished.", "the game as a whole cannot be finished:", StringComparison.Ordinal); return true; }
        _statusText.Text = "Create BIN stopped: " + outcome.Words + " Random Game… makes a level again; More › Left Out of the Game… shows what was left out.";
        return false;
    }

    /// <summary>The places whose new level holds fewer dragons than the place held (they are the place's own: they cannot
    /// go to another place as treasure, orbs and eggs can).</summary>
    internal static IReadOnlyList<int> ShortOfDragons(RandomGameRecord record) =>
        [.. record.Made.Where(m => m.Made && !KeptOwnLevel(m) && m.Dragons < m.DragonsWanted).Select(m => m.LevelId)];

    /// <summary>The game's plan with each level's kind and look dealt as Make Game deals them (RandomGameDeal: stable across a
    /// place's turns), so a level the game's logic makes again keeps its dealt look (it took an undealt one: Cliff Town's
    /// DRY GULCH, made again to take Ice Cavern's treasure, came back as another level, refused by Create BIN).</summary>
    internal async Task<RandomGamePlan> DealtRandomGamePlanAsync(RandomGameOptions options)
    {
        var plan = RandomGamePlanner.Make(options);
        var dealt = await DealRandomGameAsync(options, [.. plan.Levels.Select(l => (l.LevelId, l.Level))]);
        return plan with { Levels = [.. plan.Levels.Select(l => dealt.TryGetValue(l.LevelId, out var d) ? l with { Level = d.Options } : l)] };
    }

    /// <summary>Whether Create BIN may refuse a place's level as made (its objects past what the level can register or hold).</summary>
    internal static bool MayBeLeftOut(RandomGameMade m) => m.Notes.Any(n => n.StartsWith(MayLeaveOutNote, StringComparison.Ordinal));

    /// <summary>The note of a place that keeps the game's own level because no level made there held its dragons.</summary>
    internal const string KeptOwnDragonsNote = "keeps the game's own level: no level made there had room for all of its dragons";

    /// <summary>A place whose new level found no room for all of its dragons is made again with its next
    /// seeds, then keeps the game's own level, so every dragon of the game is in it (2026-12-06: seed 1129's Ice Cavern got
    /// a level with no open floor and held 0 of its 5 dragons, and the game was made without them).</summary>
    private static async Task KeepEveryDragonAsync(Spyro1LogicHost host, Action<string> progress)
    {
        foreach (int id in ShortOfDragons(host.Record))
        {
            if (RandomGameSlots.Find(id) is not { } slot) continue;
            bool held = false;
            for (int attempt = 1; attempt <= RandomGameLogic.RemakeTries && !held; attempt++)
            {
                var was = host.Record.Made.First(m => m.LevelId == id);
                progress($"{slot.Name}'s level held {was.Dragons} of its {was.DragonsWanted} dragons: making it again with another seed ({attempt} of {RandomGameLogic.RemakeTries})…");
                if (await host.RemakeAsync(slot.Key, attempt) == null) break;
                held = !ShortOfDragons(host.Record).Contains(id);
            }
            if (!held) host.KeepOriginal(slot, $"{slot.Name} {KeptOwnDragonsNote}", $"{slot.Name} {KeptOwnDragonsNote} (the level made there is kept in your project; More › Left Out of the Game… puts it back).");
        }
    }

    private static void SaveRandomGameRoute(string root, RandomGameLogicOutcome outcome)
    {
        try { RandomGameRoute.From(outcome.Verdict, outcome.Done).Save(root); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { EditorDiagnostics.RecordException("Random Game: saving the route", e); }
    }

    /// <summary>The Spyro the Dragon tab's Random Game for the fix loop. Its game is the record's places (made by Random
    /// Game) or, before Create BIN, the levels built in the game's places as saved; it moves the treasure, orbs, eggs and
    /// locked chests the record says are still owed, makes a place again with its next seed, and keeps a place's own level
    /// by leaving its built level out of the game (More › Left Out of the Game… puts it back).</summary>
    /// <summary>The note a place whose locked chest and key went to another place of its world carries.</summary>
    internal const string PairWentNote = Spyro1Carry.PairWentNote;
    /// <summary>The note a place that keeps the game's own level carries (its built level is left out of the game).</summary>
    internal const string KeptOwnNote = "keeps the game's own level";
    internal static bool KeptOwnLevel(RandomGameMade m) => m.Notes.Any(n => n.Contains(KeptOwnNote, StringComparison.Ordinal));

    private sealed class Spyro1LogicHost(MainWindow window, string root, RandomGameRecord record, Action<string> progress, bool fromScenes = false, int? only = null) : IRandomGameLogicHost
    {
        public RandomGameRecord Record { get; private set; } = record;

        public RandomGameLogicGame Logic()
        {
            if (fromScenes && window.ProjectLogicGame() is { } game) return game;
            var places = Spyro1RandomGameLogic.FromRecord(Record).Where(p => !window.IsLeftOut(ExportParts.Built(RandomGameSlots.Find(p.LevelId)!.Key)));
            return Spyro1RandomGameLogic.Build(places, window.ProjectEndGoalForLogic(root), Record.Seed);
        }

        private bool Ours(int levelId) => (only is null || only == levelId) && Record.Made.Any(m => m.LevelId == levelId && m.Made);

        public async Task<string?> MoveCollectiblesAsync(RandomGameLogicVerdict verdict)
        {
            if (only is not null) return null;
            // What each world still owes: its places' own shares less what they hold (Spyro1Carry.Still), the places
            // the game's logic gave back their own level and those left out not counted.
            var options = Record.Options();
            var plan = await window.DealtRandomGamePlanAsync(options);
            var carry = Spyro1Carry.Still(Record, plan, id => !window.IsLeftOut(ExportParts.Built(RandomGameSlots.Find(id)?.Key ?? "")) && !(Record.Made.FirstOrDefault(m => m.LevelId == id) is { } k && KeptOwnLevel(k)));
            if (carry.Left.Count == 0) return null;
            List<string> did = [];
            foreach (var (world, owed) in carry.Left.OrderBy(p => p.Key))
            {
                // Its own world's places first (the roomiest first), then earlier worlds'; a place with rows for a few
                // more objects takes the rest (fewer gems of more value, as Random objects does in a full level).
                var made = Record.Made.Where(m => m.Made && !KeptOwnLevel(m)).Select(m => m.LevelId).ToList();
                var takers = Spyro1Carry.Takers(world, made).Select(id => plan.For(id)).OfType<RandomGameLevel>()
                    .Where(l => window.RandomGameRoom(l) >= RandomGameChestRows && !MayBeLeftOut(Record.Made.First(m => m.LevelId == l.LevelId))).OrderBy(l => owed.Treasure > 0 && options.TreasureByLevel?.ContainsKey(l.LevelId) == true)
                    .ThenByDescending(l => Spyro1RandomGameLogic.World(l.LevelId)).ThenByDescending(window.RandomGameRoom);
                foreach (var level in takers)
                {
                    int taker = level.LevelId;
                    var was = Record.Made.First(m => m.LevelId == taker);
                    bool chest = owed.LockedChests.Count > 0 && !level.LockedChest && !was.LockedChest;
                    int treasure = options.TreasureByLevel?.ContainsKey(taker) == true ? 0 : owed.Treasure;
                    if (treasure == 0 && owed.Orbs == 0 && owed.Eggs == 0 && !chest) continue;
                    progress($"placing what {owed.From} had no room for in {level.Slot.Name}…");
                    // (A locked chest it already holds for another place stays with it.)
                    var result = await window.MakeRandomGameLevelAsync(level, options, progress, was.TreasureWanted + treasure,
                        $"It holds what {owed.From} had no room for (the game's logic put it here).", Math.Min(RandomGamePlanner.MostPerLevel, was.OrbsWanted + owed.Orbs),
                        Math.Min(RandomGamePlanner.MostPerLevel, was.YotdEggsWanted + owed.Eggs), chest || was.LockedChestWanted ? true : null);
                    // More than the level can take (Create BIN would refuse it, where it did not before): it is made again as it
                    // was, and the next place is tried.
                    if (MayBeLeftOut(result) && !MayBeLeftOut(was))
                    {
                        progress($"{level.Slot.Name} has no room for it: making it again as it was…");
                        var back = await window.MakeRandomGameLevelAsync(level, options, progress, was.TreasureWanted,
                            was.Notes.FirstOrDefault(n => n.StartsWith("It holds ", StringComparison.Ordinal)), was.OrbsWanted, was.YotdEggsWanted, was.LockedChestWanted ? true : null);
                        if (was.Notes.FirstOrDefault(n => n.StartsWith(PairWentNote, StringComparison.Ordinal)) is { } went) back = back with { Notes = [.. back.Notes, went] };
                        Record = Record.With(back);
                        Record.Save(root);
                        continue;
                    }
                    Record = Record.With(result);
                    if (chest && result.LockedChest) Record = NoteChest(owed.LockedChests[0], level.Slot.Name);
                    Record.Save(root);
                    did.Add($"{level.Slot.Name} now holds what {owed.From} had no room for ({result.Treasure:N0} treasure{(chest && result.LockedChest ? ", a locked chest with its key" : "")}).");
                    break;
                }
            }
            return did.Count > 0 ? string.Join(" ", did) : null;
        }

        private RandomGameRecord NoteChest(int from, string to) =>
            Record.Made.FirstOrDefault(m => m.LevelId == from) is { } giver ? Record.With(giver with { Notes = [.. giver.Notes, $"Its locked chest and key went to {to}."] }) : Record;

        public Task<string?> RemakeAsync(string level, int attempt, RandomGameLogicVerdict verdict) => RemakeAsync(level, attempt);

        /// <summary><paramref name="level"/>'s place made again with its next seed (<paramref name="attempt"/> 1, 2, …).</summary>
        public async Task<string?> RemakeAsync(string level, int attempt)
        {
            if (RandomGameSlots.Find(level) is not { } slot || !Ours(slot.LevelId) || RandomGameSlots.Kept(slot) != null) return null;
            var options = Record.Options();
            options = options with { Turns = new Dictionary<int, int>(options.Turns ?? new Dictionary<int, int>()) { [slot.LevelId] = options.TurnOf(slot.LevelId) + 1 } };
            if ((await window.DealtRandomGamePlanAsync(options)).For(slot.LevelId) is not { } place) return null;
            var was = Record.Made.First(m => m.LevelId == slot.LevelId);
            progress($"{slot.Name} again with another seed ({attempt} of {RandomGameLogic.RemakeTries})…");
            // Its locked chest stays where it went (another place holds it), or with it (one it holds for another place).
            string? went = was.Notes.FirstOrDefault(n => n.StartsWith(PairWentNote, StringComparison.Ordinal));
            var result = await window.MakeRandomGameLevelAsync(place, options, progress, Math.Max(place.Treasure, was.TreasureWanted), null, Math.Max(place.Orbs, was.OrbsWanted), Math.Max(place.YotdEggs, was.YotdEggsWanted),
                went != null ? false : was.LockedChestWanted != place.LockedChest ? was.LockedChestWanted : null);
            if (went != null) result = result with { Notes = [.. result.Notes, went] };
            Record = RandomGameRecord.From(options, "spyro1", Record.Made).With(result);
            Record.Save(root);
            return $"{slot.Name} was made again with another seed (seed {result.Seed}).";
        }

        public Task<string?> KeepOriginalAsync(string level, RandomGameLogicVerdict verdict)
        {
            if (RandomGameSlots.Find(level) is not { } slot) return Task.FromResult<string?>(null);
            string why = $"The game's logic: with the level made in {slot.Name}'s place the game could not be finished ({verdict.Problems.FirstOrDefault()?.Words})";
            return Task.FromResult(KeepOriginal(slot, why, $"{slot.Name} keeps the game's own level: the level made there left the game unfinishable (More › Left Out of the Game… puts it back)."));
        }

        /// <summary>The place keeps the game's own level: its built level is left out of the game (<paramref name="why"/>)
        /// and its record carries <paramref name="note"/> (which says "keeps the game's own level").</summary>
        public string? KeepOriginal(RandomGameSlot slot, string why, string note)
        {
            if (!Ours(slot.LevelId)) return null;
            string part = ExportParts.Built(slot.Key);
            if (window.IsLeftOut(part)) return null;
            window.LeaveOut(part, why);
            if (Record.Made.FirstOrDefault(m => m.LevelId == slot.LevelId) is { } m)
            {
                Record = Record.With(m with { Notes = [.. m.Notes, note] });
                Record.Save(root);
            }
            return $"{slot.Name} keeps the game's own level (the level made there is left out of the game; More › Left Out of the Game… puts it back).";
        }
    }
}
