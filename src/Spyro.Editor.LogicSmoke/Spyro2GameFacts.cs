using System.Buffers.Binary;
using Spyro.Editor.Core.Logic;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;

/// <summary>The Spyro 2 Random Game's logic (Spyro2GameLogic, Spyro2GroundGates; source-free): what a new ground loses, the
/// Moneybags who are taken out, the plan that keeps the levels the game needs, the refusal, the words.</summary>
static class Spyro2GameFacts
{
    static readonly int[] Ordinary = [.. Spyro2Levels.All.Where(l => l.Kind == Spyro2LevelKind.Level).Select(l => l.Index)];
    static readonly int[] Homes = [0, 9, 21];
    static string Names(IEnumerable<int> levels) => string.Join(", ", levels.Order().Select(i => Spyro2Levels.All[i].Name));

    /// <summary>Who starts a game the new ground loses is put away with it; who only talks, hands over a talisman or has a
    /// game that works stays (Spyro2OldThings.OldGames).</summary>
    static void LostGames(Action<bool, string> check)
    {
        static IReadOnlySet<string> Gives(params string[] ids) => ids.ToHashSet();
        IReadOnlySet<int> Gone(int level, Dictionary<int, IReadOnlySet<string>> givers, params (int, int)[] objects) => Spyro2OldThings.OldGames(Spyro2Levels.All[level], givers, objects);
        check(Gone(6, new() { [31] = Gives("sunnybeach.orb2", "sunnybeach.orb3"), [32] = Gives("sunnybeach.talisman"), [41] = Gives("sunnybeach.orb1") }).SetEquals([31]),
            "Spyro 2 lost games: the cook goes with his turtles, King Fromit (a talisman) and Gromit (his game works) stay");
        check(Gone(4, new() { [42] = Gives("hurricos.orb1"), [43] = Gives("hurricos.orb2"), [246] = Gives("hurricos.orb3") }).Count == 0, "Spyro 2 lost games: who only talks stays (Amper, Spike, Watt)");
        check(Gone(26, new() { [24] = Gives("metropolis.orb2"), [29] = Gives("metropolis.orb1", "metropolis.orb3", "metropolis.orb4") }, (28, 595), (19, 594), (24, 592)).SetEquals([19, 29]), "Spyro 2 lost games: the Inventor Droid goes with his saucers, the Logistics Droid and his ox stay");
        // The ox does nothing without the thing at his side that makes his bombs.
        List<(int Class, Vector3f Position)> own = [.. Enumerable.Range(0, 60).Select(i => (i == 41 ? 654 : i == 28 ? 595 : 1, new Vector3f(1000 + i, 2000, 300)))];
        IReadOnlyList<Spyro2ObjectChange> Side(params Spyro2ObjectChange[] moves) => Spyro2OldThings.Beside(Spyro2Levels.All[26], own, moves);
        var gone41 = new Spyro2ObjectChange { Index = 41, Removed = true };
        check(Side(new() { Index = 28, Position = new(5000, 6000, 700) }, gone41) is [_, { Index: 41, Removed: false, PlacesFollow: true, Position: { X: 5049, Y: 5972, Z: 700 } }]
            && Side(gone41) is [{ Index: 41, Removed: false, Position: { X: 1077, Y: 1972, Z: 300 } }]
            && Side(new() { Index = 28, Removed = true }, gone41) is [{ Index: 28 }, { Index: 41, Removed: true }]
            && ReferenceEquals(Spyro2OldThings.Beside(Spyro2Levels.All[25], own, [gone41]) is [{ } same] ? same : null, gone41),
            "Spyro 2 lost games: what makes the ox's bombs stands at his side wherever he went, and goes when he goes");
        check(Gone(18, new() { [45] = Gives("fracturehills.orb1", "fracturehills.orb2"), [60] = Gives("fracturehills.orb3") }, (46, 141), (60, 133)).SetEquals([45, 46]),
            "Spyro 2 lost games: Hunter and the Alchemist go together, Krista stays");
        var orbs = Spyro2Levels.All.Where(l => l.Kind is Spyro2LevelKind.Level or Spyro2LevelKind.Homeworld).SelectMany(l => Spyro2GameLogic.Lost(l)).Where(l => l.Kind == "orb").Select(l => l.Id).ToHashSet();
        check(Spyro2OldThings.OnlyTalk.All(orbs.Contains) && Spyro2OldThings.Players.All(p => orbs.Contains(p.Task) && Spyro2Rewards.CanPlace(p.Task)), "Spyro 2 lost games: every orb named by the rule is one a new ground loses");
        // Who waits for a thing that goes with the old ground never starts the task: it is lost, its reward laid out.
        check(Spyro2OldThings.WaitsFor.All(w => Spyro2OldThings.MissesAPart(w.Task) && orbs.Contains(w.Task) && Spyro2GameLogic.ToPlace(Spyro2Levels.All[w.Level]).Contains(w.Task)),
            "Spyro 2 lost games: every task that waits for something put away is lost and its orb laid out");
        check(Spyro2OldThings.WaitsFor.All(w => Gone(w.Level, new() { [w.Giver] = Gives(w.Task) }).SetEquals([w.Giver])), "Spyro 2 lost games: who would wait for ever is put away with the task");
        // Whose creatures need their way over the old ground: the same.
        check(Spyro2OldThings.OldWays.All(w => orbs.Contains(w.Task) && Spyro2GameLogic.ToPlace(Spyro2Levels.All[w.Level]).Contains(w.Task) && Spyro2Rewards.CanPlace(w.Task) && !Spyro2OldThings.Parts.Any(p => p.Task == w.Task)),
            "Spyro 2 lost games: the cowleks' two orbs, the cannon's, the rock's and the Inventor Droid's are laid out on a new ground");
        check(Gone(13, new() { [28] = Gives("zephyr.orb1", "zephyr.orb2"), [56] = Gives("zephyr.talisman") }, (27, 196), (56, 200)).SetEquals([27, 28]) && Gone(12, new() { [100] = Gives("breezeharbor.orb2") }, (7, 367), (9, 1)).SetEquals([7, 100]) && Gone(21, [], (20, 682), (17, 680)).SetEquals([20]),
            "Spyro 2 lost games: Bo Peep goes with her cowleks, Gobble with his targets and the rock with its orb; Corporal Glug (a talisman) and the boulders with gems stay");
        // The wizards of Cloud Temples speak as soon as their stolen wands are gone.
        List<int> cloud = [.. Enumerable.Range(0, 60).Select(i => i is 1 or 32 or 35 or 36 or 38 or 56 ? 455 : i is 33 or 34 or 37 or 39 or 55 ? 456 : 1)];
        IReadOnlyList<Spyro2ObjectChange> Early(params Spyro2ObjectChange[] moves) => Spyro2OldThings.WithoutEarlySpeakers(Spyro2Levels.All[23], cloud, moves);
        var stands38 = new Spyro2ObjectChange { Index = 38, Position = new(5000, 6000, 700) };
        var gone39 = new Spyro2ObjectChange { Index = 39, Removed = true };
        check(Gone(23, new() { [22] = Gives("cloudtemples.orb1"), [32] = Gives("cloudtemples.orb2") }, [.. cloud.Select((c, i) => (i, c))]).IsSupersetOf([1, 35, 36, 38, 56])
            && Early(stands38, gone39) is [{ Index: 39, Removed: true }, { Index: 38, Removed: true }] && Early(stands38) is [{ Index: 38, Removed: false }] && Early(gone39) is [_, { Index: 38, Removed: true }]
            && Spyro2OldThings.WithoutEarlySpeakers(Spyro2Levels.All[22], cloud, [stands38, gone39]) is [{ Index: 38, Removed: false }, _],
            "Spyro 2 lost games: the wizards of Cloud Temples go with their stolen wands, in a level made earlier too; where the wands are, they stay");
        check(!Spyro2OldThings.MissesAPart("colossus.talisman") && !Spyro2OldThings.MissesAPart("roboticafarms.orb1"), "Spyro 2 lost games: a neighbour's task is not touched (Ned's talisman, Applebee's bugs)");
        IReadOnlyList<string> Waits(params int[] away) => Spyro2OldThings.Waiting(3, [.. Enumerable.Range(0, 80).Select(i => new Spyro2Object(i, i == 24 ? 403 : i == 71 ? 35 : 1, new Vector3f(0, 0, away.Contains(i) ? -60000 : 100), 0, new byte[Spyro2Object.RecordBytes]))]);
        check(Waits(71).SequenceEqual(["colossus.orb3"]) && Waits().Count == 0 && Waits(24, 71).Count == 0,
            "Spyro 2 lost games: a finished level where someone waits for a missing thing is found, one without is not");
        check(Spyro2OldThings.WaitsFor.Any(w => w is { Level: 12, Giver: 99, Index: 26, Class: 371 }) && Gone(12, new() { [99] = Gives("breezeharbor.orb1") }).SetEquals([99]) && Spyro2OldThings.LostSince("breezeharbor.orb1") == 0,
            "Spyro 2 lost games: Fisher, who starts the level again without his trolley, goes with it");
        bool Got(params string[] waiting) => LogicChecker.Check(Spyro2GameLogic.MapWith([new Spyro2NewGroundLogic(10) { Waiting = waiting }])).Got.Contains("skelosbadlands.talisman");
        check(Got() && !Got("skelosbadlands.talisman"), "Spyro 2 lost games: the checker does not count on a reward whose giver waits for ever");
        // A level made before this rule keeps its Hunter, and with him the orb that was not laid out.
        var fracture = Spyro2Levels.All[18];
        var before = new Spyro2LevelEdits { Level = 18 };
        check(Spyro2Rewards.NativeTasks(fracture, before).SetEquals(["fracturehills.orb1"]) && !Spyro2GameLogic.ToPlace(fracture, carried: Spyro2Rewards.NativeTasks(fracture, before)).Contains("fracturehills.orb1"),
            "Spyro 2 lost games: a Fracture Hills made earlier still builds as it was made");
        var now = new Spyro2LevelEdits { Level = 18 };
        now.Remove(45);
        check(Spyro2Rewards.NativeTasks(fracture, now).Count == 0 && Spyro2GameLogic.ToPlace(fracture, carried: Spyro2Rewards.NativeTasks(fracture, now)).Contains("fracturehills.orb1"),
            "Spyro 2 lost games: with Hunter put away both his orbs are laid out");
        OlderGame(check);
    }

    /// <summary>A whole game as version 2.0 made it (21 levels, every reward of its list laid out; the thirteen orbs whose task
    /// waits for something put away, or for a way of the old ground, were not in it): Create BIN takes it and says so in one line, and asks the same game made now
    /// for them (2026-12-23: the owner's own game was refused).</summary>
    private static void OlderGame(Action<bool, string> check)
    {
        var waits = Spyro2OldThings.WaitsFor.Select(w => w.Task).Concat(Spyro2OldThings.OldWays.Select(w => w.Task)).Where(t => Spyro2OldThings.LostSince(t) > 0).ToHashSet();
        Spyro2Edits Game(int rules, string? forget = null)
        {
            var game = new Spyro2Edits();
            foreach (var level in Spyro2Levels.All.Where(l => l.Kind is Spyro2LevelKind.Level or Spyro2LevelKind.Homeworld))
            {
                var e = game.For(level);
                e.NewGround = new Spyro2NewGround { Level = level.Index, Name = "made", Sectors = [1], CheckCompletion = true, TaskRules = rules };
                foreach (string id in Spyro2GameLogic.ToPlace(level, carried: Spyro2Rewards.NativeTasks(level, e)).Where(id => Spyro2OldThings.LostSince(id) <= (rules == 1 ? 1 : 0) && id != forget))
                    if (Spyro2Rewards.OrbBits.TryGetValue(id, out int bit))
                    {
                        if (Spyro2Rewards.FreeOrbs.FirstOrDefault(f => f.Level == level.Index && f.Bit == bit) is { Index: > 0 } own) e.Move(own.Index, new Vector3f(100, 100, 100));
                        else
                        {
                            var (donor, index) = Spyro2Rewards.DonorFor(level);
                            (e.Imported ??= new()).Add(Spyro2Levels.All[donor], index, new(100, 100, 100), 0).OwnWords = new() { [Spyro2Rewards.OrbWord] = bit << 16 };
                        }
                    }
                    else Spyro2Objectives.Add(e.FromSpyro1 ??= new(), Spyro2ObjectiveKind.Talisman, "", new(100, 100, 100), 0);
            }
            return game;
        }
        static List<string> Missing(Spyro2Edits g) => [.. g.Levels.SelectMany(e => Spyro2Rewards.Missing(Spyro2Levels.All[e.Level], e))];
        static List<(Spyro2Level, IReadOnlySet<string>, IReadOnlyList<string>)> Left(Spyro2Edits g, IReadOnlyList<string> waiting) =>
            [.. g.Levels.Select(e => (Spyro2Levels.All[e.Level], Spyro2Rewards.AsMadeBefore(Spyro2Levels.All[e.Level], e), waiting))];
        static string? Refused(Spyro2Edits g) => Spyro2GameLogic.Refusal(g.Levels.Select(e => e.Level), l => Spyro2Rewards.Placed(Spyro2Levels.All[l], g.Find(l)),
            keepRewards: true, carried: l => Spyro2Rewards.Carried(Spyro2Levels.All[l], g.Find(l)));
        var old = Game(0);
        check(old.Levels.Count == 21 && Missing(old).Count == 0 && Left(old, []).Sum(x => x.Item2.Count) == 13 && Refused(old) is null, "Spyro 2 older game: 21 levels made by 2.0 are taken, thirteen orbs left as they were");
        var between = Game(1);
        check(Missing(between).Count == 0 && Left(between, []).SelectMany(x => x.Item2).Order().SequenceEqual(["breezeharbor.orb2", "metropolis.orb1", "metropolis.orb3", "wintertundra.orb3", "zephyr.orb1", "zephyr.orb2"]) && Refused(between) is null
            && Missing(Game(1, "colossus.orb3")).SequenceEqual(["colossus.orb3"]), "Spyro 2 older game: one made by the list before the cowleks were on it is taken, and still asked for what that list had");
        var kept = Spyro2Edits.FromJson(old.ToJson());
        check(Missing(kept).Count == 0 && !old.ToJson().Contains("taskRules", StringComparison.OrdinalIgnoreCase), "Spyro 2 older game: a project file without the mark is an older game");
        check(Missing(Game(0, "colossus.orb1")).SequenceEqual(["colossus.orb1"]), "Spyro 2 older game: a reward its own list asked for is still asked for");
        var now = Game(Spyro2NewGround.CurrentTaskRules);
        check(Missing(Spyro2Edits.FromJson(now.ToJson())).ToHashSet().SetEquals(waits) && Left(now, []).All(x => x.Item2.Count == 0) && Refused(now) is not null, "Spyro 2 older game: made now, the same game is asked for all thirteen");
        check(Spyro2Rewards.OldGameNotes(Left(now, [])).Count == 0, "Spyro 2 older game: a game made now has no line");
        check(Spyro2Rewards.OldGameNotes(Left(old, [.. waits])) is [var all] && all.Contains(" 13 orbs can't be won", StringComparison.Ordinal) && !all.Contains("stays with", StringComparison.Ordinal), "Spyro 2 older game: one line names what nobody can win");
        check(Spyro2Rewards.OldGameNotes(Left(old, ["colossus.orb3"])) is [var one] && one.Contains(" 1 orb can't be won", StringComparison.Ordinal) && one.Contains("Colossus. Make that level again", StringComparison.Ordinal) && one.Contains("stays with its own task", StringComparison.Ordinal), "Spyro 2 older game: and what may still work");
    }

    public static void Check(Action<bool, string> check)
    {
        var map = Spyro2GameLogic.Map();
        // What a new ground loses: tasks built round the old ground.
        var glimmer = Spyro2Levels.All[1];
        check(Spyro2GameLogic.Lost(glimmer).Select(l => l.Id).Order().SequenceEqual(["glimmer.orb1", "glimmer.orb2", "glimmer.orb3"]), "Spyro 2 logic: Glimmer's new ground loses its three orbs (lizards' places, lamps on pillars, the cave), not its talisman (Twitchy)");
        check(Spyro2GameLogic.Lost(Spyro2Levels.All[3]).Select(l => l.Id).Order().SequenceEqual(["colossus.orb1", "colossus.orb2", "colossus.orb3"]) && Spyro2GameLogic.Lost(Spyro2Levels.All[3]).Count(l => l.ReliesOn.Any(r => r.Contains("rink"))) == 2, "Spyro 2 logic: Colossus loses its two hockey orbs (the rink) and the Professor's (his scene waits for the spirit)");
        var talismanLevels = Ordinary.Where(i => Spyro2GameLogic.Lost(Spyro2Levels.All[i]).Any(l => l.Kind == "talisman")).ToList();
        check(Names(talismanLevels) == "Aquaria Towers, Sunny Beach, Crystal Glacier, Breeze Harbor, Shady Oasis, Magma Cone", "Spyro 2 logic: six levels' talismans need their own ground: " + Names(talismanLevels));
        check(Ordinary.Sum(i => Spyro2GameLogic.Lost(Spyro2Levels.All[i]).Count(l => l.Kind == "orb")) == 46, "Spyro 2 logic: 46 orbs of the ordinary levels need their own ground (the stage-1 audit's 33, the one Hunter of Fracture Hills only offers after a lost game, seven whose giver waits for something that goes with it, three whose creatures need their way over it, and the Inventor Droid's two)");
        LostGames(check);
        check(Spyro2GameLogic.Lost(Spyro2Levels.All[5], new HashSet<string>(Spyro2GameLogic.Lost(Spyro2Levels.All[5]).Select(l => l.Id))).Count == 0, "Spyro 2 logic: a task whose piece came along (carried) is not lost");

        // Moneybags' gates of ground: the table against the map, and the plan without their prices.
        foreach (var gate in Spyro2GroundGates.OfGround)
        {
            var cost = map.Costs.FirstOrDefault(c => c.Id == gate.Cost);
            check(cost != null && cost.Gems == gate.Gems && map.Region(cost.Region)?.Level == Spyro2GameLogic.Key(Spyro2Levels.All[gate.Level]), $"Spyro 2 logic: {gate.Name} is the map's {gate.Cost} ({gate.Gems} gems in {Spyro2Levels.All[gate.Level].Name})");
        }
        check(Spyro2GroundGates.OfGround.Sum(g => g.Gems) == 1400 && Spyro2GroundGates.OfGround.Select(g => g.Price).Order().SequenceEqual([0, 1, 2, 3, 7, 11]), "Spyro 2 logic: six of Moneybags' prices (1,400 gems) open pieces of ground");
        var sf = Spyro2GameLogic.Plan(new Spyro2NewGroundLogic(0));
        check(sf.Costs.Any(c => c.Id == "summerforest.moneybags.swim") && sf.Costs.All(c => c.Id != "summerforest.moneybags.wall"), "Spyro 2 logic: Summer Forest's new ground keeps the swimming lesson, not the wall's price");
        var ap = Spyro2GameLogic.Plan(new Spyro2NewGroundLogic(9));
        check(ap.Costs.Select(c => c.Id).Order().SequenceEqual(["autumnplains.moneybags.climb", "autumnplains.moneybags.icyspeedway", "autumnplains.moneybags.zephyr"]), "Spyro 2 logic: Autumn Plains' new ground keeps climbing and the two portals, not the little castle's bridge");
        check(Spyro2GameLogic.Plan(new Spyro2NewGroundLogic(1)).Costs.Count == 0, "Spyro 2 logic: Glimmer's new ground: no price for the bridge it has not got");
        var paid = LogicChecker.Check(Spyro2GameLogic.MapWith([new Spyro2NewGroundLogic(1), new Spyro2NewGroundLogic(0)]));
        check(!paid.Paid.Contains("glimmer.moneybags.bridge") && !paid.Paid.Contains("summerforest.moneybags.wall") && paid.Paid.Contains("summerforest.moneybags.swim"), "Spyro 2 logic: the route pays for nothing that is gone");
        var logic = new byte[0x20];
        BinaryPrimitives.WriteUInt32LittleEndian(logic.AsSpan(0x10), 0x04008704);
        var record = new byte[Spyro2Object.RecordBytes];
        BinaryPrimitives.WriteUInt32LittleEndian(record, 0x10);
        check(Spyro2GroundGates.PriceOf(new Spyro2Object(163, 119, new Vector3f(0, 0, 0), 0, record), logic) == 7 && Spyro2GroundGates.OfPrice(7)!.Level == 0
            && Spyro2GroundGates.PriceOf(new Spyro2Object(1, 365, new Vector3f(0, 0, 0), 0, record), logic) == null, "Spyro 2 logic: a Moneybags' price row is his own data's byte 1 (Summer Forest's 163: row 7, the wall); Elora sells nothing");
        check(Spyro2GroundGates.Note(Spyro2GroundGates.OfPrice(3)!).Contains("no such bridge", StringComparison.Ordinal), "Spyro 2 logic: the note says why: " + Spyro2GroundGates.Note(Spyro2GroundGates.OfPrice(3)!));

        // Every ordinary level made anew: not finishable (Crush's door: 4 of 6 talismans); the plan keeps the six talisman levels.
        var all = LogicChecker.Check(Spyro2GameLogic.MapWith(Ordinary.Select(i => new Spyro2NewGroundLogic(i))));
        check(!Spyro2GameLogic.Done(all) && Spyro2GameLogic.Missing(all).Contains("Crush's door asks for 6 talismans (has 4)", StringComparison.Ordinal), "Spyro 2 logic: every ordinary level anew can't be finished: " + Spyro2GameLogic.Missing(all));
        var plan = Spyro2GameLogic.Choose(Ordinary);
        var complete = Spyro2GameLogic.Choose([.. Ordinary, .. Homes], requireComplete: true);
        check(complete.Finishable && complete.Result.Goal("hundred")?.Met == true && complete.Result.Final.Count("orb") == 64
            && complete.Result.Final.Count("talisman") == 14 && complete.Kept.Count > plan.Kept.Count,
            "without replacement pickups, retain terrain needed for every mission through 100%");
        check(plan.Finishable && Names(plan.Kept.Select(k => k.Level)) == Names([.. talismanLevels, 1, 3, 13]), "Spyro 2 logic: the plan keeps those six levels' own ground, and Glimmer's, Colossus' and Zephyr's for Ripto's forty orbs: " + Names(plan.Kept.Select(k => k.Level)));
        check(plan.NewGrounds.Count == Ordinary.Length - 9 && plan.Kept.All(k => k.Why.StartsWith(Spyro2Levels.All[k.Level].Name + " keeps its own ground: ", StringComparison.Ordinal) && k.Why.Contains(talismanLevels.Contains(k.Level) ? "talisman" : "orbs", StringComparison.Ordinal)),
            "Spyro 2 logic: each kept level says why: " + plan.Kept[0].Why);
        check(plan.Result.Final.Count("orb") >= 40 && plan.Result.Goal("crush")!.Met && plan.Result.Goal("gulp")!.Met && plan.Result.Goal("ending")!.Met, $"Spyro 2 logic: then Crush, Gulp and Ripto (40 orbs; {plan.Result.Final.Count("orb")} can be won)");
        check(Spyro2GameLogic.Choose(Ordinary).Kept.SequenceEqual(plan.Kept), "Spyro 2 logic: the same levels asked give the same plan");
        // The shared check (RandomGameLogic): the ending, Crush, Gulp and every level required; its route record.
        check(plan.Verdict.Finishable && plan.Verdict.Line.StartsWith("This game can be finished", StringComparison.Ordinal) && plan.Verdict.RequiredLevels.Count == 29
            && plan.Verdict.Required.Select(g => g.Id).Order().SequenceEqual(["crush", "ending", "gulp"]), "Spyro 2 logic: the shared verdict: " + plan.Verdict.Line);
        var shared = RandomGameRoute.From(plan.Verdict, plan.Kept.Select(k => k.Why));
        check(shared.Host == "spyro2" && shared.Finishable && shared.Fixed.Count == 9 && shared.Route.Count > 10 && RandomGameRoute.PathFor("p", "spyro2").EndsWith("random-game-route-spyro2.json", StringComparison.Ordinal),
            "Spyro 2 logic: the shared route record (random-game-route-spyro2.json) with the kept levels as what was fixed");
        var unfinished = Spyro2GameLogic.Verdict([new Spyro2NewGroundLogic(5)]);
        check(!unfinished.Finishable && unfinished.Offending.Contains("aquariatowers") && unfinished.Refusal.Contains("talisman", StringComparison.Ordinal), "Spyro 2 logic: the shared verdict lays Aquaria Towers' lost talisman to it: " + unfinished.Refusal);
        string line = Spyro2GameLogic.Line(plan);
        check(line.StartsWith("Logic: this game can be finished", StringComparison.Ordinal) && line.Contains("Kept their own ground: Aquaria Towers", StringComparison.Ordinal) && line.Contains("Dragon Shores' park", StringComparison.Ordinal), "Spyro 2 logic: one plain line: " + line);
        string route = Spyro2GameLogic.Route(plan);
        check(route.Contains("- Aquaria Towers keeps its own ground", StringComparison.Ordinal) && route.Contains("Step 1:", StringComparison.Ordinal) && route.Contains("pay 500 gems", StringComparison.Ordinal), "Spyro 2 logic: the route lists the kept levels and the steps");

        // With the homeworlds: a boss's door and the hole behind it are a piece of the homeworld's own ground; on a new ground
        // the boss's trigger asks for the door's own condition instead (Spyro2Homeworlds.BossDoorOverlay), so the homeworlds
        // take new grounds and only the six talisman levels keep theirs.
        check(Spyro2GameLogic.BossDoor(Spyro2Levels.All[0])?.Key == "summerforest>crushsdungeon" && Spyro2GameLogic.BossDoor(Spyro2Levels.All[9])?.Key == "autumnplains>gulpsoverlook"
            && Spyro2GameLogic.BossDoor(Spyro2Levels.All[21])?.Key == "wintertundra>riptosarena", "Spyro 2 logic: each homeworld's way to its boss is its boss's door");
        check(Homes.All(h => Spyro2GameLogic.BossDoorsCarried.Contains(h) && !Spyro2GameLogic.LosesBossDoor(Spyro2Levels.All[h])), "Spyro 2 logic: every homeworld's boss's door works on a new ground");
        var sfOnly = LogicChecker.Check(Spyro2GameLogic.MapWith([new Spyro2NewGroundLogic(0)]));
        check(sfOnly.Goal("crush")?.Met == true && !sfOnly.Blocks.Any(b => b.Id == "summerforest>crushsdungeon"), "Spyro 2 logic: a new Summer Forest still reaches Crush (his door opens on six talismans)");
        var homes = Spyro2GameLogic.Choose([.. Ordinary, .. Homes]);
        check(homes.Finishable && !homes.Kept.Any(k => Homes.Contains(k.Level)) && homes.Result.Final.Count("orb") >= 40,
            $"Spyro 2 logic: with the homeworlds the plan keeps {Names(homes.Kept.Select(k => k.Level))}, no homeworld ({homes.Result.Final.Count("orb")} orbs)");

        // Everything new (Spyro2Rewards): no level kept, the rewards of lost tasks placed, every boss, Dragon Shores, 100%.
        var everything = Spyro2GameLogic.ChooseEverything([.. Ordinary, .. Homes]);
        check(everything.Everything && everything.Finishable && everything.Kept.Count == 0 && everything.NewGrounds.Count == Ordinary.Length + 3, "Spyro 2 all-new: every ordinary level and homeworld gets a new ground, none kept");
        check(everything.Result.Final.Count("orb") == 64 && everything.Result.Final.Count("talisman") == 14 && everything.Result.Goal("dragonshores")?.Met == true && everything.Result.Goal("hundred")?.Met == true && everything.Result.Goal("ending")?.Met == true,
            $"Spyro 2 all-new: Ripto, Dragon Shores' park and 100% ({everything.Result.Final.Count("orb")} orbs, {everything.Result.Final.Count("talisman")} talismans)");
        var placedCount = Ordinary.Concat(Homes).Sum(i => Spyro2GameLogic.ToPlace(Spyro2Levels.All[i]).Count);
        check(Spyro2GameLogic.ToPlace(Spyro2Levels.All[5]).SequenceEqual(["aquariatowers.orb1", "aquariatowers.orb2", "aquariatowers.orb3", "aquariatowers.talisman"]) && placedCount == 46 + 6 + 4 + 2 + 3,
            $"Spyro 2 all-new: the rewards placed are the lost tasks' (Aquaria: three orbs and the talisman; {placedCount} in all)");
        check(Spyro2GameLogic.ToPlace(glimmer, ["Twitchy the Gemcutter"]).Contains("glimmer.talisman"), "Spyro 2 all-new: a giver off Spyro's walk has his reward placed too");
        var chosen = Spyro2GameLogic.ChooseWithRewards([1, 2]);
        check(!chosen.Everything && chosen.NewGrounds.SequenceEqual([1, 2]) && chosen.Result.Goal("hundred")?.Met == true,
            "Spyro 2 custom campaign: Glimmer and Idol Springs can both change terrain and keep the route to 100%");
        check(Spyro2GameLogic.Refusal([1, 2], keepRewards: true) != null &&
            Spyro2GameLogic.Refusal([1, 2], l => Spyro2GameLogic.ToPlace(Spyro2Levels.All[l]).ToHashSet(), keepRewards: true) == null,
            "Spyro 2 custom campaign: Create BIN checks for the missing rewards when the project requires 100%");
        var hunt = new HashSet<string> { "glimmer.orb1" };
        var lamps = Spyro2GameLogic.ToPlace(glimmer, carried: hunt).ToHashSet();
        check(lamps.SetEquals(["glimmer.orb2", "glimmer.orb3"]) &&
            Spyro2GameLogic.Refusal([1], _ => lamps, keepRewards: true, carried: _ => hunt) == null &&
            Spyro2GameLogic.Refusal([1], _ => lamps, keepRewards: true) != null,
            "Spyro 2 custom campaign: Glimmer's fitted hunt counts as its original reward and the two lamp orbs still get placed");
        var noPlaced = Spyro2GameLogic.ChooseEverything([.. Ordinary, .. Homes], l => new Spyro2NewGroundLogic(l));
        check(!noPlaced.Finishable && Spyro2GameLogic.Line(noPlaced).Contains("CANNOT", StringComparison.Ordinal), "Spyro 2 all-new: without the placed rewards it can't be finished: " + Spyro2GameLogic.Line(noPlaced));
        check(Spyro2GameLogic.Line(everything).StartsWith("Logic: this all-new game can be finished to 100%", StringComparison.Ordinal), "Spyro 2 all-new: one plain line: " + Spyro2GameLogic.Line(everything));
        // The orb numbers: each level's orbs once each, below its count (the executable's table 0x80064834), 64 in all.
        int[] orbCounts = [4, 3, 2, 3, 3, 3, 3, 1, 0, 2, 3, 2, 2, 4, 1, 2, 2, 3, 3, 1, 0, 3, 3, 3, 1, 3, 4, 0, 0];
        check(Spyro2Rewards.OrbBits.Count == 64 && Spyro2Levels.All.All(l => Spyro2Rewards.OrbBits.Where(kv => kv.Key.StartsWith(Spyro2Rewards.Key(l) + ".orb", StringComparison.Ordinal)).Select(kv => kv.Value).Order().SequenceEqual(Enumerable.Range(0, orbCounts[l.Index]))),
            "Spyro 2 all-new: every level's orbs have the game's numbers, each once");
        check(map.Locations.Where(l => l.Kind == "orb").All(l => Spyro2Rewards.OrbBits.ContainsKey(l.Id)), "Spyro 2 all-new: every orb of the map has its number");
        check(Spyro2Rewards.OrbId(Spyro2Levels.All[4], 0) == "hurricos.orb2" && Spyro2Rewards.OrbId(Spyro2Levels.All[13], 3) == "zephyr.orb3", "Spyro 2 all-new: numbers read from the talkers (Hurricos' factory is orb 0, Zephyr's seeds orb 3)");
        // What a level's edits place (the logic's and Create BIN's view): a copied free orb with its number, a homeworld's own
        // free orb moved, a placed talisman.
        var edits = new Spyro2LevelEdits { Level = 5 };
        edits.Imported = new Spyro2ImportEdits();
        edits.Imported.Add(Spyro2Levels.All[Spyro2Rewards.OrbDonorLevel], Spyro2Rewards.OrbDonorIndex, new Vector3f(1, 2, 3), 0).OwnWords = new() { [Spyro2Rewards.OrbWord] = 2 << 16 };
        edits.FromSpyro1 = new Spyro2Spyro1Edits();
        Spyro2Objectives.Add(edits.FromSpyro1, Spyro2ObjectiveKind.Talisman, "", new Vector3f(4, 5, 6), 0);
        check(Spyro2Rewards.Placed(Spyro2Levels.All[5], edits).Order().SequenceEqual(["aquariatowers.orb3", "aquariatowers.talisman"]), "Spyro 2 all-new: the edits' placed rewards (orb 2 = Aquaria's third, the talisman)");
        var sfEdits = new Spyro2LevelEdits { Level = 0 };
        sfEdits.Move(126, new Vector3f(10, 10, 10));
        check(Spyro2Rewards.Placed(Spyro2Levels.All[0], sfEdits).SequenceEqual(["summerforest.orb3"]), "Spyro 2 all-new: a homeworld's own free orb moved is placed");
        check(Spyro2Rewards.Clear(edits) == 2 && Spyro2Rewards.Placed(Spyro2Levels.All[5], edits).Count == 0, "Spyro 2 all-new: placed rewards come out again (a game made again)");
        check(Spyro2GameLogic.Refusal([5], l => Spyro2GameLogic.ToPlace(Spyro2Levels.All[l]).ToHashSet()) == null, "Spyro 2 all-new: Create BIN lets Aquaria Towers anew through with its rewards placed");

        // What a new ground really holds: someone Spyro can't reach costs that level's tasks; gems not reached are short.
        var off = Spyro2GameLogic.Choose([1], l => new Spyro2NewGroundLogic(l) { PeopleOff = ["Twitchy"] });
        check(off.Kept.Count == 1 && off.Kept[0].Level == 1 && off.Kept[0].Why.Contains("Twitchy", StringComparison.Ordinal) && off.Finishable, "Spyro 2 logic: a giver Spyro can't reach keeps Glimmer's own ground: " + off.Kept[0].Why);
        var shortGems = Spyro2GameLogic.Plan(new Spyro2NewGroundLogic(2) { Gems = 350 });
        check(shortGems.Locations.Single(l => l.Kind == "gems").Gives[LogicMap.GemItem] == 350, "Spyro 2 logic: a new ground counts the gems Spyro reaches on it");
        check(Spyro2GameLogic.MapWith(Ordinary.Select(i => new Spyro2NewGroundLogic(i))).Problems().Count == 0, "Spyro 2 logic: the map with every ordinary level anew has no problems");

        // Create BIN's refusal.
        string? refusal = Spyro2GameLogic.Refusal([5]);
        check(refusal != null && refusal.Contains("Crush's door", StringComparison.Ordinal) && refusal.Contains("Aquaria Towers", StringComparison.Ordinal) && refusal.Contains("Put Back Its Own Ground", StringComparison.Ordinal), "Spyro 2 logic: Create BIN refuses Aquaria Towers anew: " + refusal);
        check(Spyro2GameLogic.Refusal([1, 2, 3]) == null && Spyro2GameLogic.Refusal([]) == null && Spyro2GameLogic.Refusal(plan.NewGrounds) == null, "Spyro 2 logic: and lets the planned game through");
    }

    /// <summary>--s2-plan [level indexes…]: the plan for these levels (default: every ordinary level, then with the homeworlds).</summary>
    public static int Lab(string[] levels)
    {
        var asks = levels.Length > 0 ? [[.. levels.Select(int.Parse)]] : new[] { Ordinary, [.. Ordinary, .. Homes] };
        foreach (var ask in asks)
        {
            var plan = Spyro2GameLogic.Choose(ask);
            Console.WriteLine($"## {Names(ask)}\n");
            Console.WriteLine(Spyro2GameLogic.Route(plan));
        }
        return 0;
    }
}
