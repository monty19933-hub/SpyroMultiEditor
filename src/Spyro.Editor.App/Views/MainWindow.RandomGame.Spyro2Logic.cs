using Spyro.Editor.Core.Diagnostics;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Logic;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.App.Views;

/// <summary>The Spyro 2 Random Game's logic (Spyro2GameLogic): before the levels are made, the plan keeps the own ground of
/// each level whose new ground would lose what the game needs (a talisman every boss door counts, the orbs Ripto's door asks
/// for); after they are made, each new ground is checked as Create BIN writes it (the gems and people Spyro reaches from
/// his start; anyone he can't reach is moved onto his walk), the game played through again on paper, more levels keep their
/// own ground if it still can't be finished, and the route is kept beside the record (random-game-spyro2-route.txt).
/// Create BIN refuses a Random Game that can't be finished.</summary>
public sealed partial class MainWindow
{
    internal Spyro2GamePlan? LastSpyro2RandomGamePlanForTesting { get; private set; }

    /// <summary>The plan before anything is made: the levels asked for, less those that keep their own ground (with why).</summary>
    internal static Spyro2GamePlan Spyro2RandomGamePlan(IEnumerable<int> asked) => Spyro2GameLogic.Choose(asked, requireComplete: true);

    /// <summary>A level the plan keeps: its own ground back (a new ground from an earlier Random Game put back), its row saying why.</summary>
    private async Task<RandomGameMade> KeepSpyro2OwnGroundAsync(Spyro2Level level, string why)
    {
        if (_spyro2Edits.Find(level.Index) is { NewGround: not null } && await OpenSpyro2LevelByIndexAsync(level.Index) && CurrentSpyro2Level()?.Index == level.Index)
            PutBackSpyro2Ground();
        return new RandomGameMade { LevelId = level.Index, Place = level.Name, Notes = [why] };
    }

    /// <summary>After the levels are made: what each new ground really holds (as Create BIN writes it), people Spyro can't
    /// reach moved onto his walk (in the ordinary levels), the game checked again, and levels kept until it can be finished.
    /// Saves the route; returns the record and the plan.</summary>
    private async Task<(RandomGameRecord Record, Spyro2GamePlan Plan)> CheckSpyro2RandomGameAsync(Spyro2Disc disc, RandomGameRecord record, Spyro2GamePlan before, int? only = null)
    {
        var library = Spyro2Spyro1Library();
        var real = new Dictionary<int, Spyro2NewGroundLogic>();
        foreach (var m in record.Made.Where(m => m.Made).OrderBy(m => m.LevelId))
        {
            var level = Spyro2LevelAt(m.LevelId);
            if (_spyro2Edits.Find(level.Index) is not { NewGround: not null } edits) continue;
            _spyro2Status.Text = $"Random Game: checking {level.Name}'s new ground (what Spyro reaches)…";
            var copy = Spyro2Edits.FromJson(_spyro2Edits.ToJson()).Find(level.Index)!;
            var reach = await Task.Run(() => ReachSpyro2NewGround(disc, level, copy, library));
            var movable = reach.PeopleOff.Concat(reach.GemsOff).Where(o => o.Spot is not null).ToList();
            if (movable.Count > 0 && (only is null || only == level.Index))
            {
                // People and gems where Spyro's walk from his start doesn't reach: onto the nearest free floor of it (a
                // person's paths and home with him; in a homeworld, a talker kept clear of where Spyro arrives).
                foreach (var (thing, spot) in movable)
                {
                    edits.Move(thing.Index, spot!.Value);
                    edits.Change(thing.Index).PlacesFollow = true;
                }
                SaveSpyro2Edits();
                var moved = Spyro2Edits.FromJson(_spyro2Edits.ToJson()).Find(level.Index)!;
                string? refusal = await Task.Run(() => Spyro2RefusalCarrying(disc, level, moved));
                if (refusal == null) reach = await Task.Run(() => ReachSpyro2NewGround(disc, level, moved, library));
                int people = movable.Count(o => o.Thing.Gems <= 0), gemsMoved = movable.Where(o => o.Thing.Gems > 0).Sum(o => o.Thing.Gems);
                record = record.With(m with { Notes = [.. m.Notes, string.Join(" ", new[] {
                    people > 0 ? $"Moved {Count(people, "character", "characters")} onto reachable ground." : "",
                    gemsMoved > 0 ? $"Moved treasure worth {gemsMoved} gems onto reachable ground." : "" }.Where(s => s.Length > 0))] });
            }
            var stillOff = reach.PeopleOff.Select(o => Spyro2Classes.Find(o.Thing.Class).Name).Distinct().ToList();
            real[level.Index] = new Spyro2NewGroundLogic(level.Index)
            {
                Gems = reach.Gems == reach.AllGems ? null : reach.Gems,
                PeopleOff = level.IsHomeworld ? [] : stillOff,
                Waiting = reach.Waiting,
                Carried = Spyro2Rewards.NativeTasks(level, edits),
            };
            EditorDiagnostics.RecordAction($"Spyro 2 Random Game logic: {level.Name}: gems reached {reach.Gems}/{reach.AllGems}, people off the walk {reach.PeopleOff.Count} ({string.Join(", ", stillOff)} stay)");
        }
        var kept = before.Kept.ToDictionary(k => k.Level, k => k.Why);
        foreach (var m in record.Made.Where(m => !m.Made && !kept.ContainsKey(m.LevelId))) kept[m.LevelId] = string.Join(" ", m.Notes);
        var plan = Spyro2GameLogic.Choose(real.Keys, l => real[l], kept, record.Seed, _spyro2Edits.NewWorld, only, requireComplete: true);
        foreach (var (k, why) in plan.Kept.Where(k => real.ContainsKey(k.Level)))
            record = record.With(await KeepSpyro2OwnGroundAsync(Spyro2LevelAt(k), why));
        LastSpyro2RandomGamePlanForTesting = plan;
        // The route: the shared record (random-game-route-spyro2.json, RandomGameRoute) and the same in words.
        try { RandomGameRoute.From(plan.Verdict, plan.Kept.Select(k => k.Why)).Save(_workspace.RootPath); File.WriteAllText(Path.Combine(_workspace.RootPath, Spyro2GameLogic.RouteFile), Spyro2GameLogic.Route(plan)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { EditorDiagnostics.RecordAction("Spyro 2 Random Game: the route was not saved: " + e.Message); }
        EditorDiagnostics.RecordAction("Spyro 2 Random Game " + Spyro2GameLogic.Line(plan));
        return (record, plan);
    }

    /// <summary>What Spyro reaches on a level's new ground as Create BIN writes it; in a homeworld the people at its doorways
    /// and boss's door stay, and a talker moves only to a place clear of where Spyro arrives.</summary>
    private static void CheckSpyro2Layout(Spyro2Disc disc, Spyro2Level level, Spyro2LevelEdits edits, Spyro.Editor.Core.Universal.UniversalSourceLibrary? library)
    {
        var (data, write) = Spyro2Export.Preview(disc, level, edits, library);
        Spyro2Export.CheckGems(write);
        if (Spyro2Scatter.ArrivalConflict(disc, data) is { } actor)
            throw new InvalidDataException($"{Spyro2Classes.Find(actor.Class).Name} is too close to the start in {level.Name}.");
        Spyro2Rewards.CheckRoute(level, edits, data, write.Entry);
    }

    private static Spyro2Reach ReachSpyro2NewGround(Spyro2Disc disc, Spyro2Level level, Spyro2LevelEdits edits, Spyro.Editor.Core.Universal.UniversalSourceLibrary? library)
    {
        var data = Spyro2Export.Preview(disc, level, edits, library).Level;
        if (!level.IsHomeworld) return Spyro2GameLogic.Reach(data, edits: edits);
        var returns = edits.NewGround?.Returns;
        var doors = (edits.NewGround?.Portals ?? []).Select(p => Spyro2Homeworlds.BottomOf([.. Enumerable.Range(0, 5).Select(k => new Spyro.Editor.Core.Primitives.Vector3f(p[1 + 3 * k] / 16f, p[2 + 3 * k] / 16f, p[3 + 3 * k] / 16f))]))
            .Concat(data.Objects.Where(o => o.Class == Spyro2Homeworlds.BossDoor && !o.Removed).Select(o => o.Position)).ToList();
        return Spyro2GameLogic.Reach(data, p => Spyro2Homeworlds.ClearOfArrivals(p, data.Start, returns), doors);
    }

    /// <summary>Why Create BIN refuses the Spyro 2 tab's game (null: it doesn't): a Random Game was made here and the levels
    /// that now have a new ground leave it unfinishable.</summary>
    internal string? Spyro2RandomGameRefusal(Spyro2Edits edits)
    {
        var record = RandomGameRecord.Read(_workspace.RootPath, "spyro2");
        bool campaign = record != null;
        var layouts = edits.Levels.Where(l => l.NewGround is { IsEmpty: false } ground &&
            (campaign || ground.CheckCompletion)).Select(l => l.Level).ToList();
        if (!campaign && layouts.Count == 0) return null;
        return Spyro2GameLogic.Refusal(layouts,
            l => Spyro2Rewards.Placed(edits.LevelOf(l), edits.Find(l)), edits.NewWorld,
            keepRewards: Spyro2GameLogic.KeepsEveryReward(record?.Spyro2Settings, layouts.Select(l => edits.Find(l)!.NewGround!)),
            carried: l => Spyro2Rewards.Carried(edits.LevelOf(l), edits.Find(l)));
    }

    /// <summary>How many times an all-new game's level is made again from another seed when a reward finds no spot on it.</summary>
    internal const int Spyro2RewardRemakes = 2;

    /// <summary>The same for one level. A homeworld must have a way back to the return place of every doorway, all on one ground,
    /// and about four in ten of its layouts fail that: with two remakes one game in eight kept the old homeworld (Autumn Plains,
    /// eight seeds), so it may try more often. A layout takes about ten seconds.</summary>
    internal static int Spyro2RemakesOf(Spyro2Level level) => level.IsHomeworld ? 6 : Spyro2RewardRemakes;

    /// <summary>A game with reachable rewards after its levels are made: on each new ground, people and gems Spyro's walk doesn't reach
    /// moved onto it, then the orbs and talisman its tasks can't give placed as collectibles (Spyro2Rewards); the game
    /// checked for every boss, Dragon Shores and 100%. One level again (<paramref name="only"/>): only its rewards are
    /// placed afresh. A level where a reward finds no spot even with the rules eased is made again from another seed
    /// (<paramref name="remake"/>, at most <see cref="Spyro2RemakesOf"/> times) before the game says so; one with places from the
    /// games then once more without them, rather than lose its new ground to them. Saves the route
    /// and the placed rewards. A custom selection can keep its original terrain if a reward still has no spot.</summary>
    private async Task<(RandomGameRecord Record, Spyro2GamePlan Plan)> CheckSpyro2RewardsAsync(Spyro2Disc disc, RandomGameRecord record, int? only,
        bool everything, Func<Spyro2Level, RandomGameRecord, bool, Task<RandomGameRecord>>? remake = null)
    {
        var library = Spyro2Spyro1Library();
        var real = new Dictionary<int, Spyro2NewGroundLogic>();
        var rows = only is int one ? ReadSpyro2Rewards(_workspace.RootPath).Where(r => r.Level != one).ToList() : [];
        List<(int Level, string Why)> kept = [];
        foreach (var level in record.Made.Where(m => m.Made).OrderBy(m => m.LevelId).Select(m => Spyro2LevelAt(m.LevelId)).ToList())
        {
            if (_spyro2Edits.Find(level.Index) is not { NewGround: not null } edits) continue;
            if (only == null || only == level.Index)
            {
                var notes = new List<string>();
                List<Spyro2RewardRow> placed;
                List<string> noRoom;
                int again = 0;
                bool landOnly = false;
                while (true)
                {
                    _spyro2Status.Text = $"Random Game: {level.Name}'s new ground — what Spyro reaches, and the rewards its tasks can't give…";
                    _spyro2Unsaved |= Spyro2Rewards.Clear(edits) > 0;
                    var copy = Spyro2Edits.FromJson(_spyro2Edits.ToJson()).Find(level.Index)!;
                    var reach = await Task.Run(() => ReachSpyro2NewGround(disc, level, copy, library));
                    var movable = reach.PeopleOff.Concat(reach.GemsOff).Where(o => o.Spot is not null).ToList();
                    foreach (var (thing, spot) in movable)
                    {
                        edits.Move(thing.Index, spot!.Value);
                        edits.Change(thing.Index).PlacesFollow = true;
                    }
                    if (movable.Count > 0)
                    {
                        _spyro2Unsaved = true;
                        var moved = Spyro2Edits.FromJson(_spyro2Edits.ToJson()).Find(level.Index)!;
                        reach = await Task.Run(() => ReachSpyro2NewGround(disc, level, moved, library));
                    }
                    List<string> stillOff = level.IsHomeworld ? [] : [.. reach.PeopleOff.Select(o => Spyro2Classes.Find(o.Thing.Class).Name).Distinct()];
                    (placed, noRoom) = await PlaceSpyro2RewardsAsync(disc, level, stillOff, record.Seed);
                    noRoom.AddRange(reach.Waiting.Select(t => $"{t} waits for something that is not there"));
                    if (reach.GemsOffValue > 0) noRoom.Add($"{reach.GemsOffValue} gems off the return route");
                    if (noRoom.Count == 0 && edits.NewGround?.CheckCompletion == true)
                    {
                        // Include imported pickups and the actual saved orb numbers before
                        // accepting this attempt, while the generator can still try another.
                        var candidate = Spyro2Edits.FromJson(_spyro2Edits.ToJson()).For(level);
                        try { await Task.Run(() => CheckSpyro2Layout(disc, level, candidate, library)); }
                        catch (InvalidDataException ex) { noRoom.Add(ex.Message); }
                    }
                    if (movable.Count > 0 && noRoom.Count == 0)
                        notes.Add($"Moved {Count(movable.Count, "object", "objects")} onto reachable ground.");
                    if (noRoom.Count == 0 || remake is null || landOnly) break;
                    if (again >= Spyro2RemakesOf(level))
                    {
                        if (record.Made.FirstOrDefault(m => m.LevelId == level.Index)?.Places is not { Count: > 0 }) break;
                        landOnly = true;
                    }
                    // A missing reward, blocked return or unsafe start can all require a reroll.
                    again++;
                    string reason = string.Join(", ", noRoom).TrimEnd('.');
                    notes.Add($"{(landOnly ? "Made without places from the games" : "Retried with a new seed")}. Previous layout issue — {reason}.");
                    EditorDiagnostics.RecordAction($"Spyro 2 Random Game (everything new): {level.Name} retry {again} — {reason}");
                    record = await remake(level, record, landOnly);
                    if (_spyro2Edits.Find(level.Index) is not { NewGround: not null } remade) { noRoom = [.. noRoom.Select(n => $"{n} (made again, it kept its own ground)")]; placed = []; break; }
                    edits = remade;
                }
                if (noRoom.Count > 0)
                {
                    string why = $"{level.Name} kept its original ground. Layout check — {string.Join(", ", noRoom).TrimEnd('.')}.";
                    kept.Add((level.Index, why));
                    record = record.With(await KeepSpyro2OwnGroundAsync(level, why));
                    continue;
                }
                if (_spyro2Edits.Find(level.Index) is not { NewGround: not null }) continue;
                rows.AddRange(placed);
                var names = placed.Where(p => p.Asked is null).Select(p => p.Talisman ? "its talisman" : "orb “" + p.Name + "”").ToList();
                if (Spyro2Rewards.NativeTasks(level, edits).Count > 0)
                    notes.Add(edits.NewGround?.LampHunt != null
                        ? "Chase the three lamp thieves and return to Bruno for his orb."
                        : "Bounsa gives the lizard hunt orb after his original challenge on the new ground.");
                if (names.Count > 0) notes.Add("Pick up " + string.Join(", ", names) + ".");
                if (placed.Where(p => p.Asked != null).ToList() is { Count: > 0 } objectives) notes.Add("New objectives: " + string.Join("; ", objectives.Select(p => p.Asked)) + ".");
                if (placed.Any(p => p.Stage > 0)) notes.Add($"Used alternate placement rules for {Count(placed.Count(p => p.Stage > 0), "reward")}.");
                var m = record.Made.First(x => x.LevelId == level.Index);
                record = record.With(m with { Notes = [.. m.Notes, .. notes] });
                EditorDiagnostics.RecordAction($"Spyro 2 Random Game rewards: {level.Name}: {string.Join(" ", notes)}");
            }
            var final = Spyro2Edits.FromJson(_spyro2Edits.ToJson()).Find(level.Index)!;
            var reached = await Task.Run(() => ReachSpyro2NewGround(disc, level, final, library));
            real[level.Index] = new Spyro2NewGroundLogic(level.Index)
            {
                Gems = reached.Gems == reached.AllGems ? null : reached.Gems,
                PeopleOff = level.IsHomeworld ? [] : [.. reached.PeopleOff.Select(o => Spyro2Classes.Find(o.Thing.Class).Name).Distinct()],
                Waiting = reached.Waiting,
                Placed = Spyro2Rewards.Placed(level, final),
                Carried = Spyro2Rewards.NativeTasks(level, final),
            };
        }
        var plan = Spyro2GameLogic.ChooseWithRewards(real.Keys, l => real[l], record.Seed, _spyro2Edits.NewWorld)
            with { Everything = everything, Kept = kept };
        LastSpyro2RandomGamePlanForTesting = plan;
        LastSpyro2RewardsForTesting = rows;
        SaveSpyro2Rewards(_workspace.RootPath, rows);
        try { RandomGameRoute.From(plan.Verdict, kept.Select(k => k.Why)).Save(_workspace.RootPath); File.WriteAllText(Path.Combine(_workspace.RootPath, Spyro2GameLogic.RouteFile), Spyro2GameLogic.Route(plan) + Environment.NewLine + Spyro2RewardsWords(rows)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { EditorDiagnostics.RecordAction("Spyro 2 Random Game: the route was not saved: " + e.Message); }
        EditorDiagnostics.RecordAction("Spyro 2 Random Game " + Spyro2GameLogic.Line(plan));
        return (record, plan);
    }
}
