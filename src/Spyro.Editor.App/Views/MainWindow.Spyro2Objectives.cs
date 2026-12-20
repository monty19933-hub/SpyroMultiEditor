using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.App.Views;

/// <summary>The other games' objectives on the Spyro 2 tab (<see cref="Spyro2Objectives"/>): Spyro the Dragon's dragons to
/// free and Year of the Dragon's eggs, counted by the game's Guidebook. They are kept with the level's objects from Spyro
/// the Dragon (<see cref="Spyro2LevelEdits.FromSpyro1"/>, flagged <see cref="Spyro2Spyro1Object.Objective"/>), so moving,
/// turning, copying and removing them work as for those.</summary>
public partial class MainWindow
{
    /// <summary>The source "level" Add Object's window and its test hook use for the objectives (the test hook's class:
    /// 0 a dragon, 1 an egg).</summary>
    internal const int Spyro2ObjectivesSource = -3;
    private readonly Dictionary<(int Level, Spyro2ObjectiveKind Kind), string?> _spyro2ObjectiveRefusals = [];

    /// <summary>Why a kind of objective can't go in the open level (null: it can), counting the level's other edits.
    /// Slow (it writes the level); call off the UI thread.</summary>
    internal string? Spyro2ObjectiveRefusal(Spyro2Level level, Spyro2ObjectiveKind kind, Spyro2LevelEdits? current)
    {
        var library = Spyro2Spyro1Library();
        if (library is null) return kind == Spyro2ObjectiveKind.Dragon ? Spyro2Objectives.NoSpyro1 : "Year of the Dragon's eggs come in through Spyro the Dragon's objects: open your Spyro the Dragon (USA) disc on its tab first.";
        if (kind == Spyro2ObjectiveKind.YotdEgg && Spyro.Editor.Core.Spyro2ToSpyro1.YotdIntoSpyro1.DiscOf(library) is null) return Spyro2Objectives.NoYotd;
        if (_spyro2Source?.Disc is not { } disc) return "Open a level of your Spyro 2 disc first.";
        string? source = kind == Spyro2ObjectiveKind.Dragon ? Spyro2Objectives.DragonSource(library) : Spyro2Objectives.EggSource;
        if (source is null) return "No level of your Spyro the Dragon disc has the crystal dragon's model.";
        // The level as it is, with one more of the kind beside Spyro's start.
        var trial = System.Text.Json.JsonSerializer.Deserialize<Spyro2LevelEdits>(System.Text.Json.JsonSerializer.Serialize(current ?? new Spyro2LevelEdits { Level = level.Index, LevelName = level.Name }))!;
        Spyro2Objectives.Add(trial.FromSpyro1 ??= new Spyro2Spyro1Edits(), kind, source, new(4096, 4096, 64), 0);
        try { return Spyro2Spyro1Import.Refusal(disc, level, trial, library); }
        catch (Exception e) when (e is IOException or InvalidDataException) { return e.Message; }
    }

    /// <summary>Puts a dragon or an egg into the open level, beside the selected object or Spyro's start.</summary>
    internal async Task AddSpyro2ObjectiveAsync(Spyro2ObjectiveKind kind)
    {
        if (CurrentSpyro2Level() is not { } level) return;
        NoteSpyro2Spyro1Disc();
        var current = CurrentSpyro2Edits();
        string? why = await Task.Run(() => Spyro2ObjectiveRefusal(level, kind, current));
        if (why is not null) { _spyro2Status.Text = why; return; }
        var library = Spyro2Spyro1Library()!;
        var edits = EditCurrentSpyro2Level();
        var added = Spyro2Objectives.Add(edits.FromSpyro1 ??= new Spyro2Spyro1Edits(), kind, Spyro2Objectives.DragonSource(library) ?? "", Spyro2PlaceForNewObject(), 0);
        // Stood on the floor Spyro reaches, as every other Add Object stands what it adds (MainWindow.Grounding.cs): the
        // place beside the start can be the rock under the level.
        GroundSpyro2(level, id => id == $"spyro1:{added.Id}");
        RebuildSpyro2Rows();
        Spyro2Changed();
        RefreshSpyro2Panels();
        if (_spyro2Markers.FirstOrDefault(m => m.Index == Spyro2Spyro1MarkerBase + added.Id) is { } marker) { _spyro2Viewport.FocusMobys([marker]); ShowSpyro2Selection(marker); }
        var (dragons, eggs) = Spyro2Objectives.In(edits);
        _spyro2Status.Text = $"Added a {(kind == Spyro2ObjectiveKind.Dragon ? "dragon to free" : "Year of the Dragon egg")}: {level.Name} now holds {Count(dragons, "dragon")} and {Count(eggs, "egg")}, counted in the Guidebook. Drag it where you want it.";
        static string Count(int n, string one) => $"{n} {one}{(n == 1 ? "" : "s")}";
    }

    /// <summary>The objectives' entries in Add Object's window: name, note, refusal.</summary>
    private async Task<IReadOnlyList<(Spyro2ObjectiveKind Kind, string Name, string? Refusal)>> Spyro2ObjectiveChoicesAsync(Spyro2Level level)
    {
        var current = CurrentSpyro2Edits();
        List<(Spyro2ObjectiveKind, string, string?)> result = [];
        foreach (var kind in new[] { Spyro2ObjectiveKind.Dragon, Spyro2ObjectiveKind.YotdEgg })
        {
            string? refusal;
            lock (_spyro2ObjectiveRefusals)
                if (!_spyro2ObjectiveRefusals.TryGetValue((level.Index, kind), out refusal)) refusal = "?";
            if (refusal == "?")
            {
                refusal = await Task.Run(() => Spyro2ObjectiveRefusal(level, kind, current));
                // Only "can" is remembered: a refusal may go away once a disc is chosen or other edits change.
                if (refusal is null) lock (_spyro2ObjectiveRefusals) _spyro2ObjectiveRefusals[(level.Index, kind)] = null;
            }
            result.Add((kind, Spyro2Objectives.NameOf(kind), refusal));
        }
        return result;
    }

    /// <summary>The whole game's dragons and eggs in the saved edits (for the Game tab and Create BIN's message).</summary>
    internal (int Dragons, int Eggs, int Levels) Spyro2ObjectiveTotals()
    {
        if (_spyro2Edits is not { } all) return (0, 0, 0);
        int d = 0, e = 0, levels = 0;
        foreach (var l in all.Levels)
        {
            var (ld, le) = Spyro2Objectives.In(l);
            d += ld; e += le;
            if (ld + le > 0) levels++;
        }
        return (d, e, levels);
    }

    /// <summary>Random Objects' and Random Game's dragons and eggs for the open level (the window's choice; tests set them).</summary>
    internal int Spyro2ScatterDragons { get; set; }
    internal int Spyro2ScatterEggs { get; set; }

    /// <summary>Spreads <paramref name="dragons"/> and <paramref name="eggs"/> over the open level at places Random Objects
    /// finds for rewards (reachable corners, raised places and side paths), clear of doors and other objects.
    /// The ones an earlier spread placed are taken out first. Fewer go in
    /// when the level has no room for them all (said). Returns what was done in words.</summary>
    internal async Task<string> SpreadSpyro2ObjectivesAsync(Spyro2Level level, Spyro2Disc disc, long seed, int dragons, int eggs) =>
        (await SpreadSpyro2ObjectivesCountedAsync(level, disc, seed, dragons, eggs)).Words;

    /// <summary><see cref="SpreadSpyro2ObjectivesAsync"/>, with how many dragons and eggs went in.</summary>
    private async Task<(string Words, int Dragons, int Eggs)> SpreadSpyro2ObjectivesCountedAsync(Spyro2Level level, Spyro2Disc disc, long seed, int dragons, int eggs)
    {
        var current = EditCurrentSpyro2Level();
        static bool Generated(Spyro2Spyro1Object o) => o.Objective == true && o.Random == true;
        if (dragons + eggs == 0)
        {
            if (current.FromSpyro1?.Objects.RemoveAll(Generated) > 0) { RebuildSpyro2Rows(); Spyro2Changed(); RefreshSpyro2Panels(); }
            return ("", 0, 0);
        }
        NoteSpyro2Spyro1Disc();
        if (Spyro2Spyro1Library() is not { } library) return (Spyro2Objectives.NoSpyro1, 0, 0);
        string note = "";
        if (eggs > 0 && Spyro.Editor.Core.Spyro2ToSpyro1.YotdIntoSpyro1.DiscOf(library) is null)
        {
            if (dragons == 0) return (Spyro2Objectives.NoYotd, 0, 0);
            eggs = 0;
            note = "(No Year of the Dragon disc: no eggs.) ";
        }
        string source = await Task.Run(() => Spyro2Objectives.DragonSource(library)) ?? "";
        var all = new Spyro2Edits(); all.Levels.Add(current);
        var copy = Spyro2Edits.FromJson(all.ToJson()).Find(level.Index) ?? new Spyro2LevelEdits { Level = level.Index, LevelName = level.Name };
        copy.FromSpyro1?.Objects.RemoveAll(Generated);
        List<(Vector3f At, int Heading)> chosen;
        try
        {
            chosen = await Task.Run(() =>
            {
                var data = copy.IsEmpty ? Spyro2LevelData.Parse(level, Spyro2Levels.ReadEntry(disc, level))
                    : Spyro2Export.Preview(disc, level, copy, library).Level;
                var ground = new Spyro2RewardGround(data, requireReturn: true);
                var spots = ground.Spots(dragons + eggs, seed ^ 0x0B7EC7, data.Objects, landmarks: copy.NewGround?.RewardSites, forCutscene: true, routes: (level, copy));
                return spots.Select(s => (s.At, Spyro2Scatter.Facing(s.At, ground.Survey.Approach(s.At)))).ToList();
            });
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or ArgumentOutOfRangeException) { return ($"{level.Name} has no places for dragons and eggs: {ex.Message}", 0, 0); }
        current.FromSpyro1?.Objects.RemoveAll(Generated);
        // Dragons and eggs taking turns, so both kinds stand deep in the level.
        var kinds = Enumerable.Range(0, chosen.Count).Select(i => (i % 2 == 0 && dragons > 0) || eggs == 0 ? Spyro2ObjectiveKind.Dragon : Spyro2ObjectiveKind.YotdEgg).ToList();
        int d = 0, e = 0;
        for (int i = 0; i < kinds.Count; i++)
        {
            var k = kinds[i];
            if (k == Spyro2ObjectiveKind.Dragon && d >= dragons) k = Spyro2ObjectiveKind.YotdEgg;
            if (k == Spyro2ObjectiveKind.YotdEgg && e >= eggs) k = Spyro2ObjectiveKind.Dragon;
            if (k == Spyro2ObjectiveKind.Dragon) d++; else e++;
            var o = Spyro2Objectives.Add(current.FromSpyro1 ??= new Spyro2Spyro1Edits(), k, source, chosen[i].At, chosen[i].Heading);
            o.Random = true;
        }
        // Stood on the floor Spyro reaches (Random Objects stood its own before these came; MainWindow.Grounding.cs).
        var ids = current.FromSpyro1?.Objects.Where(o => o.Objective == true && o.Random == true).Select(o => $"spyro1:{o.Id}").ToHashSet() ?? [];
        if (ids.Count > 0) GroundSpyro2(level, ids.Contains);
        // Fewer when the level has no room for them all, measured as Create BIN measures the level (with the code every
        // level then carries).
        int placed = d + e, dropped = 0;
        string? Refused() => Spyro2RefusalCarrying(disc, level, Spyro2Edits.FromJson(_spyro2Edits.ToJson()).Find(level.Index) ?? current, new(Objectives: Spyro2ObjectivesOfProject()));
        string? why = null;
        while (placed > 0 && await Task.Run(Refused) is { } refused)
        {
            why = refused;
            var last = current.FromSpyro1!.Objects.Last(o => o.Objective == true && o.Random == true);
            current.FromSpyro1.Remove(last.Id);
            if (last.Class == Spyro2Objectives.EggId) e--; else d--;
            placed--; dropped++;
        }
        RebuildSpyro2Rows(); Spyro2Changed(); RefreshSpyro2Panels();
        string Count(int n, string one) => $"{n} {one}{(n == 1 ? "" : "s")}";
        return (note + $"{level.Name}: {Count(d, "dragon")} and {Count(e, "Year of the Dragon egg")} placed (counted in the Guidebook)." +
            (dropped > 0 ? $" {dropped} left out: the level has no room for more ({why})." : "") + (d + e < dragons + eggs - dropped ? " The level had fewer good places than asked for." : ""), d, e);
    }

    /// <summary>A Random Game's dragons and eggs: the whole-game totals dealt out over the levels it made (evenly, the
    /// seed choosing which levels take one more), each level opened and given its share by <see cref="SpreadSpyro2ObjectivesAsync"/>.
    /// Returns the whole game's totals in words.</summary>
    private async Task<(RandomGameRecord Record, string Words)> SpreadSpyro2RandomGameObjectivesAsync(Spyro2Disc disc, RandomGameRecord record, int dragons, int eggs, long seed)
    {
        // (Not the extra homeworld's places: the game saves dragons and eggs for its own 29 levels.)
        var levels = record.Made.Where(m => m.Made && !Spyro2NewWorld.IsPlace(m.LevelId)).Select(m => m.LevelId).Order().ToList();
        if (levels.Count == 0) return (record, "");
        var rng = new Random((int)(seed ^ (seed >> 32)) ^ 0x0B7EC7);
        int[] Deal(int total)
        {
            int[] share = new int[levels.Count];
            for (int i = 0; i < levels.Count; i++) share[i] = total / levels.Count;
            foreach (int i in Enumerable.Range(0, levels.Count).OrderBy(_ => rng.Next()).Take(total % levels.Count)) share[i]++;
            return share;
        }
        int[] d = Deal(dragons), e = Deal(eggs);
        List<string> notes = [];
        // A level without room for its share passes what it could not take to the next level (the whole game's totals kept
        // where the levels have room).
        int carryD = 0, carryE = 0;
        for (int i = 0; i < levels.Count; i++)
        {
            int wantD = d[i] + carryD, wantE = e[i] + carryE;
            int levelId = levels[i];
            if (wantD + wantE == 0 && _spyro2Edits.Find(levelId)?.FromSpyro1?.Objects.Any(o => o.Random == true && o.Objective == true) != true) continue;
            var planned = record.Made.First(m => m.LevelId == levelId);
            record = record.With(planned with { DragonsWanted = wantD, YotdEggsWanted = wantE });
            carryD = wantD; carryE = wantE;
            if (!await OpenSpyro2LevelByIndexAsync(levels[i]) || CurrentSpyro2Level() is not { } level || level.Index != levels[i]) continue;
            _spyro2Status.Text = $"Random Game: dragons and eggs in {level.Name}…";
            var (words, placedD, placedE) = await SpreadSpyro2ObjectivesCountedAsync(level, disc, seed + levels[i], wantD, wantE);
            notes.Add(words);
            record = record.With(record.Made.First(m => m.LevelId == levelId) with { Dragons = placedD, YotdEggs = placedE });
            carryD = wantD - placedD; carryE = wantE - placedE;
            SaveSpyro2Edits();
        }
        if (dragons + eggs == 0) return (record, "");
        var (allDragons, allEggs, inLevels) = Spyro2ObjectiveTotals();
        return (record, $"Dragons {allDragons} and Year of the Dragon eggs {allEggs} in {inLevels} levels (the Guidebook counts them: each level's page and the whole game's)." +
            (carryD + carryE > 0 ? " Fewer than asked: " + string.Join(" ", notes.Where(n => n.Contains("left out") || n.Contains("fewer"))) : ""));
    }
}
