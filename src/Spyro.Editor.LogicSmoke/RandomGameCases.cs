using System.Diagnostics;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Logic;
using Spyro.Editor.Core.Objectives;
using Spyro.Editor.Core.Powers;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>Random Game's logic (RandomGameLogic, shared by the three tabs; Spyro1RandomGameLogic, Spyro the Dragon's
/// side), source-free: plans and made games that can be finished, games that cannot and their refusal in words, the
/// levels blamed, the fix loop's order, the carry rule (within its world), the route file.</summary>
static class RandomGameCases
{
    public static void Check(Action<bool, string> check)
    {
        // ---- plans: the planned game holds everything, so it can always be finished ----
        foreach (long seed in new long[] { 1, 4242, 20261122 })
        {
            var ordinary = RandomGamePlanner.Make(new RandomGameOptions { Seed = seed });
            var every = RandomGamePlanner.Make(new RandomGameOptions { Seed = seed, Levels = [.. RandomGameSlots.SpyroTheDragon.Select(s => s.LevelId)], Orbs = 20, YotdEggs = 10 });
            foreach (var (plan, what) in new[] { (ordinary, "the 17 ordinary levels"), (every, "everything that can be made anew, 20 orbs and 10 eggs") })
            {
                var verdict = RandomGameLogic.Check(Spyro1RandomGameLogic.Build(Spyro1RandomGameLogic.FromPlan(plan), seed: seed), Spyro1RandomGameLogic.Rules);
                check(verdict.Finishable && verdict.Line.StartsWith("This game can be finished: the 5 bosses and the ending (Gnasty Gnorc beaten) reached in", StringComparison.Ordinal)
                    && verdict.Line.Contains("every level can be reached (35 levels)", StringComparison.Ordinal) && verdict.Steps is >= 4 and <= 8,
                    $"seed {seed}, {what}: the plan can be finished: {verdict.Line} {verdict.Refusal}");
            }
            check(every.For(63) == null, $"seed {seed}: everything that can be made anew keeps Gnasty Gnorc's level (the ending)");
        }

        SharedLogicRegressions(check);

        // Ice Cavern shared 90 with Cliff Town. The two missing gems are in Twilight Harbor.
        foreach (int shortBy in new[] { 0, 2 })
        {
            var shared = new[] { Full(23) with { Treasure = 310 }, Full(22) with { Treasure = 490 },
                Full(62) with { Treasure = 400 - shortBy, RouteProblem = "No return route in Twilight Harbor." } };
            var blocked = RandomGameLogic.Check(Spyro1RandomGameLogic.Build(shared), Spyro1RandomGameLogic.Rules);
            check(!blocked.Finishable && blocked.Offending.SequenceEqual(new[] { "twilightharbor" }),
                $"Only the level with the blocked path needs repair (missing treasure {shortBy})");
            var host = new FakeHost(shared) { Remake = (id, _) => Full(id) };
            var repaired = RandomGameLogic.Fix(host, Spyro1RandomGameLogic.Rules);
            check(repaired.Finishable && host.Calls.SequenceEqual(new[] { "move", "remake twilightharbor 1" }),
                "The fix leaves shared treasure in Ice Cavern and Cliff Town untouched");
        }

        // ---- a game made before the fix, with Gnasty Gnorc's level made anew: no ending ----
        var gnastyGone = Places(ordinaryAll: true).Append(Full(63)).ToList();
        var noEnding = RandomGameLogic.Check(Spyro1RandomGameLogic.Build(gnastyGone), Spyro1RandomGameLogic.Rules);
        check(!noEnding.Finishable && noEnding.Problems.Any(p => p.Kind == "goal" && p.Words.Contains("can never happen: nothing in the game gives it any more (Gnasty Gnorc made anew)", StringComparison.Ordinal))
            && noEnding.Offending.SequenceEqual(["gnastygnorc"]), "Gnasty Gnorc's level made anew: the ending can never happen, laid to that level: " + noEnding.Refusal);
        var keepGnasty = new FakeHost(gnastyGone);
        var keptEnding = RandomGameLogic.Fix(keepGnasty, Spyro1RandomGameLogic.Rules);
        check(keptEnding.Finishable && keepGnasty.Calls.SequenceEqual(["move", "remake gnastygnorc 1", "remake gnastygnorc 2", "keep gnastygnorc"]) && keptEnding.Done.Count == 3,
            "the fix loop: move collectibles, two other seeds, then keep the game's own level: " + string.Join(", ", keepGnasty.Calls) + " → " + keptEnding.Words);

        // ---- the first balloon short of dragons ----
        var fewDragons = Places(ordinaryAll: true).Select(p => p.LevelId is 11 or 12 or 13 ? p with { Dragons = 0 } : p).ToList();
        var balloon = RandomGameLogic.Check(Spyro1RandomGameLogic.Build(fewDragons), Spyro1RandomGameLogic.Rules);
        check(!balloon.Finishable && balloon.Problems[0].Words == "MARCO's balloon from Artisans to Peace Keepers needs 10 dragons; only 5 can be reached before it."
            && balloon.Refusal.StartsWith("This game cannot be finished. MARCO's balloon from Artisans to Peace Keepers needs 10 dragons; only 5 can be reached before it. So 29 levels (Peace Keepers, Doctor Shemp, ", StringComparison.Ordinal)
            && balloon.Refusal.Contains("Gnasty Gnorc beaten (the ending) cannot be reached.", StringComparison.Ordinal),
            "three Artisans levels without dragons: refused in words: " + balloon.Refusal);
        check(balloon.Offending.SequenceEqual(["stonehill", "townsquare", "darkhollow"]), "the levels short of dragons are blamed, most short first: " + string.Join(", ", balloon.Offending));
        // The second seed for Stone Hill gives it its dragons back: 9 of 10; Town Square's first seed does the rest.
        var remakes = new FakeHost(fewDragons) { Remake = (id, attempt) => id == 11 && attempt == 2 || id == 13 ? Full(id) : null };
        var fixedDragons = RandomGameLogic.Fix(remakes, Spyro1RandomGameLogic.Rules);
        check(fixedDragons.Finishable && remakes.Calls.SequenceEqual(["move", "remake stonehill 1", "remake stonehill 2", "remake townsquare 1"]),
            "made again with other seeds until the balloon can be paid: " + string.Join(", ", remakes.Calls));

        // ---- the owner's example: 50 dragons for the fourth balloon ----
        var fortySeven = Places(ordinaryAll: true).Select(p => p.LevelId is 31 or 42 or 43 ? p with { Dragons = 0 } : p).ToList();
        var cray = RandomGameLogic.Check(Spyro1RandomGameLogic.Build(fortySeven), Spyro1RandomGameLogic.Rules);
        check(cray.Problems.FirstOrDefault()?.Words == "CRAY's balloon from Beast Makers to Dream Weavers needs 50 dragons; only 47 can be reached before it." &&
            cray.Problems.Any(p => p.Kind == "level" && p.Words == "So 11 levels (Dream Weavers, Jacques, Icy Flight, Gnasty's World, Gnasty Gnorc, Gnasty's Loot and 5 more) cannot be reached."),
            "47 dragons before Dream Weavers: " + cray.Refusal);

        // ---- treasure carried to a later world: the fifth balloon (6,000 treasure found) can no longer be paid ----
        var carriedLate = Places(ordinaryAll: true).Select(p => p.LevelId switch
        {
            21 or 22 or 23 or 31 or 32 or 33 or 41 or 42 or 43 or 51 or 52 or 53 => p with { Treasure = 0 },
            61 => p with { Treasure = p.Treasure + 5600 },
            _ => p,
        }).ToList();
        var amos = RandomGameLogic.Check(Spyro1RandomGameLogic.Build(carriedLate), Spyro1RandomGameLogic.Rules);
        check(!amos.Finishable && amos.Problems.FirstOrDefault()?.Words == "AMOS's balloon from Dream Weavers to Gnasty's World needs 6,000 treasure found; only 5,000 can be reached before it.",
            "treasure carried out of its world to Gnasty's World: a balloon asks for treasure that now lies beyond it: " + amos.Refusal);
        var carry = new Spyro1Carry();
        carry.Owe(23, "Ice Cavern", 375, orbs: 1, lockedChest: true);
        carry.Owe(51, "Dark Passage", 500, eggs: 1);
        carry.Owe(52, "Lofty Castle", 166);
        check(carry.Take(31, 12, 12, true) == Spyro1Carry.Owed.None, "carried treasure never goes to another world's place");
        var cliff = carry.Take(22, 11, 12, canTakeLockedChest: true);
        check(cliff.Treasure == 375 && cliff.Orbs == 1 && cliff.LockedChests.SequenceEqual([23]) && cliff.From == "Ice Cavern" && !carry.Left.ContainsKey(2),
            "Ice Cavern's treasure, orb, and its locked chest with its key go to Cliff Town (Peace Keepers' world)");
        var haunted = carry.Take(53, 12, 0, canTakeLockedChest: false);
        check(haunted.Treasure == 666 && haunted.From == "Dark Passage and Lofty Castle" && carry.Left[5].Eggs == 1 && carry.Left[5].Treasure == 0,
            "Dream Weavers' world: Haunted Towers takes Dark Passage's and Lofty Castle's treasure; the egg it has no room for stays owed");
        check(Spyro1Carry.Takers(5, [11, 21, 52, 53, 61, 64]).SequenceEqual([52, 53, 21, 11]), "what a world still owes may go to its own places, then earlier worlds', never later ones");
        var chestOnly = new Spyro1Carry();
        chestOnly.Owe(23, "Ice Cavern", 300, lockedChest: true);
        var pair = chestOnly.TakeLockedChest(22);
        check(pair.LockedChests.SequenceEqual([23]) && pair.Treasure == 0 && chestOnly.Left[2].Treasure == 300 && chestOnly.Left[2].LockedChests.Count == 0 && chestOnly.TakeLockedChest(21) == Spyro1Carry.Owed.None,
            "a place with rows for a few more objects takes only the locked chest with its key (Cliff Town, 89 rows free, for Ice Cavern); the treasure stays owed");

        // ---- what a made game still owes (the fix loop's first step): a world's shares less what its places hold ----
        var proofPlan = RandomGamePlanner.Make(new RandomGameOptions { Seed = 20261123, Levels = [20, 22, 23, 24, 41, 42, 43] });
        RandomGameMade M(int id, int treasure, bool locked, params string[] notes) => new()
        {
            LevelId = id, Place = RandomGameSlots.Find(id)!.Name, Made = true, Treasure = treasure, TreasureWanted = treasure, LockedChest = locked, LockedChestWanted = RandomGameSlots.Find(id)!.LockedChest, Notes = [.. notes],
        };
        var madeGame = new RandomGameRecord
        {
            Host = "spyro1", Seed = 20261123, Levels = [20, 22, 23, 24, 41, 42, 43],
            Made = [M(20, 500, true), M(22, 400, true), M(23, 100, false, "Its locked chest and key went to Cliff Town."), M(24, 300, true), M(41, 456, false), M(42, 444, false), M(43, 500, true)],
        };
        var all = Spyro1Carry.Still(madeGame, proofPlan, _ => true).Left;
        check(all.Count == 0, "a game whose carried treasure and locked chest stayed in their worlds owes nothing (Peace Keepers took Ice Cavern's 300, Terrace Village Misty Bog's 56): " + string.Join("; ", all.Select(p => $"{p.Key}: {p.Value}")));
        var noPk = Spyro1Carry.Still(madeGame, proofPlan, id => id != 20).Left;
        check(noPk.Count == 1 && noPk[2].Treasure == 300 && noPk[2].From == "Ice Cavern" && noPk[2].LockedChests.Count == 0,
            "Peace Keepers left out (its own level back): the 300 it held for Ice Cavern are owed again, in Peace Keepers' world only");
        var noCliff = Spyro1Carry.Still(madeGame, proofPlan, id => id != 22).Left;
        check(noCliff[2].LockedChests.SequenceEqual([23]), "Cliff Town left out: Ice Cavern's locked chest with its key, which it held, is owed again");

        // ---- a homeworld made anew: a doorway short, then no balloonist ----
        var pk = Places(ordinaryAll: false).Append(Full(20) with { Doorways = [21, 22, 23, 24] }).ToList();
        var night = RandomGameLogic.Check(Spyro1RandomGameLogic.Build(pk), Spyro1RandomGameLogic.Rules);
        check(!night.Finishable && night.Problems[0].Words == "Night Flight's doorway in Peace Keepers can never open: Peace Keepers made anew has no doorway to Night Flight." &&
            night.Problems.Any(p => p.Words == "So Night Flight and Gnasty's Loot cannot be reached.") && night.Offending.SequenceEqual(["peacekeepers"]), "a homeworld without a doorway: " + night.Refusal);
        var mc = Places(ordinaryAll: false).Append(Full(30) with { Balloonist = false }).ToList();
        var tuco = RandomGameLogic.Check(Spyro1RandomGameLogic.Build(mc), Spyro1RandomGameLogic.Rules);
        check(!tuco.Finishable && tuco.Problems[0].Words == "TUCO's balloon from Magic Crafters to Beast Makers can never open: Magic Crafters made anew has no balloonist." && tuco.Offending.SequenceEqual(["magiccrafters"]),
            "a homeworld without its balloonist: " + tuco.Refusal);

        // ---- the end goal: what the doorway to Gnasty's Loot asks ----
        var lost = Places(ordinaryAll: true).Select(p => p.LevelId == 42 ? p with { Dragons = 2, Eggs = 0 } : p).ToList();
        var loot = Spyro1RandomGameLogic.Build(lost).Map.Connections.Single(c => c.Key == Spyro1RandomGameLogic.LootDoorway).Needs;
        check(loot == LogicNeed.All(LogicNeed.Item("dragon", 78), LogicNeed.Item("egg", 12), new LogicGems(12000, true)) && RandomGameLogic.Check(Spyro1RandomGameLogic.Build(lost), Spyro1RandomGameLogic.Rules).Finishable,
            "the doorway to Gnasty's Loot asks for every dragon the game holds (Create BIN writes the game's totals): two fewer, still finishable");
        var withObjectives = Spyro1RandomGameLogic.Build(Places(ordinaryAll: true).Select(p => p.LevelId == 11 ? p with { Orbs = 3, YotdEggs = 2 } : p));
        var mixedRoute = RandomGameRoute.From(RandomGameLogic.Check(withObjectives, Spyro1RandomGameLogic.Rules));
        check(mixedRoute.Goals.Single(g => g.Id == "hundred").Name == "100% (80 dragons, 14 eggs, 3 orbs, 12,000 treasure)" &&
            mixedRoute.Goals.Single(g => g.Id == "loot").Name.Contains("14 eggs, 3 orbs"),
            "the saved route describes all required guest eggs and orbs");
        var oneOrb = Spyro1RandomGameLogic.Build(Places(ordinaryAll: true).Select(p => p.LevelId == 11 ? p with { Orbs = 1 } : p));
        check(oneOrb.Map.Goals.Single(g => g.Id == "hundred").Name.Contains("12 eggs, 1 orb, 12,000"),
            "the route uses the singular for one guest orb");
        check(withObjectives.Map.Connections.Single(c => c.Key == Spyro1RandomGameLogic.LootDoorway).Needs == LogicNeed.All(LogicNeed.Item("dragon", 80), LogicNeed.Item("egg", 14), new LogicGems(12000, true), LogicNeed.Item("orb", 3)),
            "orbs and Year of the Dragon eggs count at Gnasty's Loot (eggs with the game's own)");
        var short200 = Places(ordinaryAll: true).Select(p => p.LevelId == 11 ? p with { Treasure = 0 } : p).ToList();
        var lootShort = RandomGameLogic.Check(Spyro1RandomGameLogic.Build(short200), Spyro1RandomGameLogic.Rules);
        check(lootShort.Problems.FirstOrDefault()?.Words == "Gnasty's Loot's doorway in Gnasty's World needs 12,000 treasure found; only 11,800 can be reached before it." && lootShort.Offending.SequenceEqual(["stonehill"]),
            "200 treasure lost: Gnasty's Loot never opens, laid to Stone Hill: " + lootShort.Refusal);
        var total = RandomGameLogic.Check(Spyro1RandomGameLogic.Build(short200, ObjectiveEndGoal.Total(90)), Spyro1RandomGameLogic.Rules);
        check(total.Finishable, "with a whole-game total as the end goal, treasure is not asked: finishable");
        var above = RandomGameLogic.Check(Spyro1RandomGameLogic.Build(Places(ordinaryAll: true), ObjectiveEndGoal.Percent(110)), Spyro1RandomGameLogic.Rules);
        check(above.Finishable && above.RequiredLevels.Count == 34 && !above.RequiredLevels.Contains("gnastysloot"),
            "an end goal the game itself cannot meet (110%) is the project's, not the random game's: not asked of it");

        // ---- locked chests and the record ----
        var record = new RandomGameRecord
        {
            Host = "spyro1", Seed = 7, Levels = [23, 20],
            Made = [new RandomGameMade { LevelId = 23, Place = "Ice Cavern", Made = true, Treasure = 400, TreasureWanted = 400, Dragons = 5, DragonsWanted = 5, LockedChest = false, LockedChestWanted = true },
                new RandomGameMade { LevelId = 20, Place = "Peace Keepers", Made = true, Treasure = 200, TreasureWanted = 200, Dragons = 3, DragonsWanted = 3, Thieves = 1, ThievesWanted = 1, LockedChest = true, Doorways = 5, Exit = true },
                new RandomGameMade { LevelId = 22, Place = "Cliff Town", Made = false }],
        };
        var fromRecord = Spyro1RandomGameLogic.FromRecord(record);
        check(fromRecord.Count == 2 && fromRecord.Single(p => p.LevelId == 20).Doorways!.Count == 5 && fromRecord.Single(p => p.LevelId == 20).Balloonist && !fromRecord.Single(p => p.LevelId == 23).LockedChest,
            "a record's places as the logic sees them (made only; a homeworld's doorways and balloonist)");
        var iceGame = Spyro1RandomGameLogic.Build(fromRecord, seed: 7);
        check(RandomGameLogic.Check(iceGame, Spyro1RandomGameLogic.Rules).Finishable && RandomGameLogic.Shortfalls(iceGame)["icecavern"].Keys.OrderBy(k => k, StringComparer.Ordinal).SequenceEqual(["key.icecavern", "lockedchest"]),
            "a lost locked chest does not stop the game, and is seen as a shortfall");

        // ---- the route file ----
        var made = RandomGameLogic.Check(Spyro1RandomGameLogic.Build(Places(ordinaryAll: true), seed: 20261122), Spyro1RandomGameLogic.Rules);
        var route = RandomGameRoute.From(made, ["Ice Cavern's locked chest went to Cliff Town."]);
        var back = RandomGameRoute.FromJson(route.ToJson())!;
        check(back.ToJson() == route.ToJson() && back.Finishable && back.Steps == made.Steps && back.Line == made.Line && back.Seed == 20261122 && back.Fixed.Count == 1,
            "the route reads back as itself (finishable, the line, the steps, what was fixed)");
        int first = back.Route.First(s => s.Levels.Contains("peacekeepers")).Number;
        check(back.Route[first - 2].Has.GetValueOrDefault("dragon") >= 10 && back.Route.Take(first - 1).SelectMany(s => s.Levels).Contains("stonehill") && back.Route[0].Got.Any(g => g.Level == "stonehill" && g.Gives.GetValueOrDefault("dragon") == 4),
            $"the route says where the first 10 dragons are and that Peace Keepers comes next (step {first})");
        check(back.Goals.Single(g => g.Id == "ending").Required && back.Goals.Single(g => g.Id == "ending").Step is > 0 && back.Remade.Count == 17, "the route's goals, each with its step");
        string dir = Path.Combine(Path.GetTempPath(), "logic-route-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            route.Save(dir);
            check(File.Exists(Path.Combine(dir, "random-game-route.json")) && RandomGameRoute.Read(dir)!.ToJson() == route.ToJson(), "saved as random-game-route.json and read back");
            check(RandomGameRoute.PathFor(dir, "spyro2").EndsWith("random-game-route-spyro2.json", StringComparison.Ordinal) && RandomGameRoute.PathFor(dir, "yotd").EndsWith("random-game-route-yotd.json", StringComparison.Ordinal),
                "Spyro 2's and Year of the Dragon's routes have files of their own");
            check(RandomGameRoute.Read(dir, "spyro2") == null, "no route: null");
        }
        finally { Directory.Delete(dir, true); }

        // ---- fast: a whole check (build + check) well under a second ----
        var clock = Stopwatch.StartNew();
        for (int i = 0; i < 20; i++) RandomGameLogic.Check(Spyro1RandomGameLogic.Build(Places(ordinaryAll: true).Select(p => p with { Treasure = p.Treasure + i })), Spyro1RandomGameLogic.Rules);
        double each = clock.Elapsed.TotalMilliseconds / 20;
        check(each < 250, $"a whole check takes {each:0.#} ms");
    }

    private static void SharedLogicRegressions(Action<bool, string> check)
    {
        var original = LogicMap.Load("spyro1");
        const string endingLevel = "gnastygnorc";
        var ids = original.Regions.Where(r => r.Level == endingLevel).Select(r => r.Id).ToHashSet();
        var erased = original with
        {
            Regions = [.. original.Regions.Where(r => !ids.Contains(r.Id))],
            Connections = [.. original.Connections.Where(c => !ids.Contains(c.From) && !ids.Contains(c.To))],
            Locations = [.. original.Locations.Where(l => !ids.Contains(l.Region))],
            Goals = [.. original.Goals.Where(g => g.Id != original.Goal)],
            Goal = "",
        };
        var noEnding = RandomGameLogic.Check(new(original, erased, [endingLevel]));
        var route = RandomGameRoute.From(noEnding);
        check(!noEnding.Finishable && noEnding.RequiredLevels.Contains(endingLevel) && noEnding.Offending.Contains(endingLevel)
            && route.Goals.Any(g => g.Id == original.Goal && g.Required && !g.Met),
            "A deleted level and ending remain required, and the saved route names them.");

        var twoBalloonists = new FakeHost([Full(10) with { Balloonist = false }, Full(30) with { Balloonist = false }]);
        var fixedChain = RandomGameLogic.Fix(twoBalloonists, Spyro1RandomGameLogic.Rules, tries: 0);
        check(fixedChain.Finishable && twoBalloonists.Calls.SequenceEqual(["move", "keep artisans", "keep magiccrafters"]),
            "Restoring Artisans exposes the next broken balloonist and the same repair run fixes it.");

        var world = YearOfTheDragonNewWorld.Default();
        var withWorld = YearOfTheDragonRandomGameLogic.Check(new YotdEdits { NewWorld = world });
        check(withWorld.Finishable && withWorld.RequiredLevels.Contains("extra-homeworld") && withWorld.RequiredLevels.Contains("extra-level-1")
            && withWorld.RequiredLevels.Contains("extra-level-2") && withWorld.Result.Reached.Contains("mushroomspeedway.main"),
            "Year of the Dragon's extra homeworld and copies are required on the route, with Mushroom Speedway still reachable.");
        check(withWorld.Game.Map.Connections.Any(c => c.Key == "sunrisespring>mushroomspeedway" && c.To == "extra-homeworld.main" && !c.TwoWay)
            && withWorld.Game.Map.Connections.Any(c => c.From == "extra-homeworld.main" && c.To == "sunrisespring.main")
            && withWorld.Game.Map.Locations.All(l => !l.Region.StartsWith("extra-", StringComparison.Ordinal)),
            "The extra homeworld uses the retargeted entry and exit with the original collectibles counted once.");

        var settings = new Spyro2RandomGameSettings(false, true, true, false, 3, 4, OwnSky: true, UseLookObjects: false);
        var spyro2 = RandomGameRecord.From(new RandomGameOptions { Seed = 404, BothGamesObjects = true, Powers = true }, "spyro2") with { Spyro2Settings = settings };
        var saved = RandomGameRecord.FromJson(spyro2.ToJson());
        var legacy = RandomGameRecord.FromJson("{\"host\":\"spyro2\",\"seed\":404}");
        check(saved?.Spyro2Settings == settings && saved.Options() is { Powers: true, BothGamesObjects: true } && legacy is { Spyro2Settings: null, Seed: 404 },
            "New Spyro 2 choices round-trip, and a legacy record still loads.");

        var edits = new Spyro2Edits();
        var guests = edits.For(Spyro2Levels.All[1]).FromSpyro1 = new Spyro2Spyro1Edits();
        guests.Add(Spyro2Objectives.DragonModelClass, "stonehill", default, 0).Objective = true;
        guests.Add(Spyro2Objectives.EggId, "lostfleet", default, 0).Objective = true;
        guests.Add(Spyro2Objectives.TalismanId, "", default, 0).Objective = true;
        var map = Spyro2GameLogic.Map();
        var shrine = new PowerPlacement("test.shrine", "wintertundra", PowerKind.Invincibility, true,
            new PowerNeeds().With(ObjectiveLedger.Dragon.Id, 1).With(ObjectiveLedger.YotdEgg.Id, 1));
        var augmented = Spyro2GameLogic.WithGuestCollectibles(map, edits);
        check(PowerLogic.Problems(map, [shrine]).Count == 1 && PowerLogic.Problems(augmented, [shrine]).Count == 0
            && augmented.Locations.Count == map.Locations.Count + 2 && augmented.Locations.TakeLast(2).All(l => augmented.Region(l.Region)?.Level == "glimmer"),
            "Spyro 2's shrine check counts imported dragons and eggs when their level can be reached, without duplicating talismans.");
    }

    /// <summary>Every ordinary level (or none) made anew holding what its place held.</summary>
    private static IEnumerable<Spyro1LogicPlace> Places(bool ordinaryAll) => ordinaryAll ? RandomGameSlots.Ordinary.Select(Full) : [];
    private static Spyro1LogicPlace Full(int id)
    {
        var s = RandomGameSlots.Find(id)!;
        return new Spyro1LogicPlace(id) { Treasure = s.Treasure, Dragons = s.Dragons, Eggs = s.Eggs, LockedChest = s.LockedChest };
    }

    /// <summary>A game whose steps are recorded: moving collectibles does nothing, a remake gives what <see cref="Remake"/>
    /// says (null: still the same), keeping the original takes the place out of the game's made places.</summary>
    private sealed class FakeHost(IEnumerable<Spyro1LogicPlace> places) : IRandomGameLogicHost
    {
        private readonly Dictionary<int, Spyro1LogicPlace> _places = places.ToDictionary(p => p.LevelId);
        public List<string> Calls { get; } = [];
        public Func<int, int, Spyro1LogicPlace?>? Remake { get; init; }
        public RandomGameLogicGame Logic() => Spyro1RandomGameLogic.Build(_places.Values);
        public Task<string?> MoveCollectiblesAsync(RandomGameLogicVerdict verdict) { Calls.Add("move"); return Task.FromResult<string?>(null); }
        public Task<string?> RemakeAsync(string level, int attempt, RandomGameLogicVerdict verdict)
        {
            Calls.Add($"remake {level} {attempt}");
            int id = RandomGameSlots.Find(level)!.LevelId;
            if (Remake?.Invoke(id, attempt) is { } again) _places[id] = again;
            return Task.FromResult<string?>($"{level} made again (seed {attempt}).");
        }
        public Task<string?> KeepOriginalAsync(string level, RandomGameLogicVerdict verdict)
        {
            Calls.Add($"keep {level}");
            _places.Remove(RandomGameSlots.Find(level)!.LevelId);
            return Task.FromResult<string?>($"{level} keeps the game's own level.");
        }
    }
}
