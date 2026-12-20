using System.Buffers.Binary;
using Spyro.Editor.Core.Exporting;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Objectives;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Universal;
using Spyro.Editor.Core.YearOfTheDragon;

// Random Game (Create › Random Game…): every level of a game randomized at once from one seed.
//   (no arguments)   source-free: the places and what each holds (80 dragons, 12 eggs, 12,000 treasure + Gnasty's Loot's
//                    2,000), the places that always stay and why, one seed per place (the same game from the same seed,
//                    a place's level the same whoever else is chosen), the levels' options from the game's choices, the
//                    totals of every kind (each its own, 100% exactly with everything found, 120 with Gnasty's Loot),
//                    orbs and Year of the Dragon eggs spread and capped, the record file, a few places' levels made
//                    twice by the generator (no disc: the same level from the same game seed).
//   --disc <USA bin> on the USA game (read only): the places' figures as the game has them (dragons, egg thieves, Return
//                    Home vortexes, locked chests, the treasure table), printed and checked against the table.
//   --game <bin> [random-game.json]  a game Create BIN made (read only): what its executable and Gnasty's World count
//                    (dragons, eggs, orbs, treasure per place, the doorway to Gnasty's Loot's goal, 100%), against the
//                    record's places when given.
int checks = 0, failed = 0;
bool verbose = Environment.GetEnvironmentVariable("VERBOSE") == "1";
void Check(bool ok, string what) { checks++; if (!ok) { failed++; Console.WriteLine("FAIL " + what); } else if (verbose) Console.WriteLine("ok   " + what); }
static string Root()
{
    for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
        if (File.Exists(Path.Combine(d.FullName, "spyro-level-catalog.json"))) return d.FullName;
    throw new InvalidOperationException("The repository root (spyro-level-catalog.json) was not found.");
}
int Finish(string marker)
{
    if (failed > 0) { Console.WriteLine($"RANDOM_GAME_FAILED checks={checks} failed={failed}"); return 1; }
    Console.WriteLine($"{marker} checks={checks}");
    return 0;
}

if (args.Length >= 2 && args[0] == "--disc") return Disc(args[1]);
if (args.Length >= 2 && args[0] == "--game") return Game(args[1], args.Length > 2 ? args[2] : null);
if (args.Length != 0) { Console.Error.WriteLine("usage: RandomGameSmoke [--disc <USA.bin>]"); return 2; }

// ---- the places ----
var slots = RandomGameSlots.SpyroTheDragon;
Check(slots.Count == 35 && slots.Select(s => s.LevelId).Distinct().Count() == 35, "35 places, each once");
Check(slots.Sum(s => s.Dragons) == 80, "80 dragons in the game");
Check(slots.Sum(s => s.Eggs) == 12, "12 egg thieves in the game");
Check(slots.Where(s => s.Role != RandomGameRole.Bonus).Sum(s => s.Treasure) == 12000 && slots.Sum(s => s.Treasure) == 14000, "12,000 treasure for 100%, 2,000 more in Gnasty's Loot");
foreach (var s in slots)
{
    Check(NativeDragonTotals.RetailPerLevel[s.Index] == s.Dragons, $"{s.Name}: dragons as the executable counts them ({s.Dragons})");
    Check(NativeEggTotals.RetailPerLevel[s.Index] == s.Eggs, $"{s.Name}: eggs as the executable counts them ({s.Eggs})");
    Check(s.Role == (s.LevelId % 10 == 0 ? RandomGameRole.Homeworld : s.LevelId % 10 == 5 ? RandomGameRole.Flight : s.LevelId == 64 ? RandomGameRole.Bonus :
        s.LevelId % 10 == 4 || s.LevelId == 63 ? RandomGameRole.Boss : RandomGameRole.Level), $"{s.Name}: its role");
    Check(s.Exit == (s.Role is RandomGameRole.Level or RandomGameRole.Boss or RandomGameRole.Bonus && s.LevelId != 63), $"{s.Name}: left by a Return Home vortex only where it is a level");
}
var catalog = LevelCatalog.Load(Root());
foreach (var s in slots) Check(catalog.FindByKey(s.Key) is { } def && def.LevelId == s.LevelId && def.DisplayName == s.Name, $"{s.Name}: the level catalog's own key and id");
Check(RandomGameSlots.Ordinary.Count == 17 && RandomGameSlots.Ordinary.All(id => RandomGameSlots.Find(id)!.Role == RandomGameRole.Level), "17 ordinary levels");
foreach (var s in slots.Where(s => s.Role == RandomGameRole.Flight))
    Check(RandomGameSlots.Kept(s) is { } why && why.Contains("flies", StringComparison.Ordinal), $"{s.Name} always stays, and says why");
Check(RandomGameSlots.Kept(RandomGameSlots.Find(60)!) is { } gw && gw.Contains("end goal", StringComparison.Ordinal), "Gnasty's World always stays (its doorway's end goal)");
Check(RandomGameSlots.Kept(RandomGameSlots.Find(10)!) == null && RandomGameSlots.Kept(RandomGameSlots.Find(14)!) == null && RandomGameSlots.Kept(RandomGameSlots.Find(64)!) == null,
    "homeworlds, bosses' levels and Gnasty's Loot can be chosen");

// ---- seeds: one a place ----
var seeds = slots.Select(s => RandomGamePlanner.SlotSeed(4242, s.LevelId)).ToList();
Check(seeds.All(x => x is >= 1 and <= 999_999_999), "a place's seed can be typed in the Random Level window");
Check(seeds.Distinct().Count() == seeds.Count, "every place of a game has a seed of its own");
Check(RandomGamePlanner.SlotSeed(4242, 11) == RandomGamePlanner.SlotSeed(4242, 11) && RandomGamePlanner.SlotSeed(4242, 11) != RandomGamePlanner.SlotSeed(4243, 11), "the same game seed, the same place seed; another game, another");
Check(Enumerable.Range(1, 200).Select(g => RandomGamePlanner.SlotSeed(g, 21)).Distinct().Count() == 200, "200 game seeds give 200 seeds for Dry Canyon's place");

// Custom sources are independent. Replay the same campaign and also change just its music.
var customSources = new RandomSources(SourceGames.Spyro2, SourceGames.Spyro3, SourceGames.Spyro3,
    SourceGames.Spyro1 | SourceGames.Spyro3, SourceGames.Spyro1 | SourceGames.Spyro2, SourceGames.Spyro1,
    SourceGames.Spyro1 | SourceGames.Spyro2, BonusAssets.Signs);
var customGame = new RandomGameOptions { Seed = 31415, Sources = customSources, GemSource = customSources.GemChoice(), Orbs = 9 };
var customPlan = RandomGamePlanner.Make(customGame);
Check(RandomGamePlanner.Make(customGame with { Orbs = customPlan.Levels.Count, YotdEggs = 50 }).Levels.All(l => l.Orbs == 1 && l.YotdEggs == 0),
    "one orb per stage, inactive rewards stay out");
Check(RandomGamePlanner.Make(customGame with { Orbs = 999 }).Levels.All(l => l.Orbs == RandomGamePlanner.MostPerLevel),
    "large totals fill all eligible levels to the cap");
var customLevels = customPlan.Levels.Select(l => (l.LevelId, l.Level)).ToList();
var deals = RandomGameDeal.Deal(customGame, customLevels, null);
Check(deals.All(d => d.Options.Style is { } style && !LevelKinds.IsYotd(style) && d.Options.SceneryGames == SourceGames.Spyro3 &&
        d.Options.Theme != null && LevelThemes.Find(d.Options.Theme) != null), "only selected level types, looks and scenery");
Check(deals.All(d => d.SongGame is SceneryGame.SpyroTheDragon or SceneryGame.YearOfTheDragon)
    && deals.Zip(deals.Skip(1)).All(x => x.First.SongGame != x.Second.SongGame), "two-game soundtrack, no boundary repeats");
Check(deals.SequenceEqual(RandomGameDeal.Deal(customGame, [.. customLevels.AsEnumerable().Reverse()], null)), "custom mix replay by place");
var otherMusic = RandomGameDeal.Deal(customGame with { Sources = customSources with { Music = SourceGames.Spyro2 } }, customLevels, null);
Check(otherMusic.All(d => d.SongGame == SceneryGame.Spyro2) && otherMusic.Select(d => d.Options).SequenceEqual(deals.Select(d => d.Options)),
    "changing music preserves terrain, seeds, looks and layout");
Check(customSources.GemChoice() == RandomGemSource.Spyro2 && !customSources.Uses(SceneryGame.Spyro2)
    && customSources.Uses(SceneryGame.YearOfTheDragon) && customSources.Count(SceneryGame.Spyro2, 9, 17) == 9
    && customSources.Count(SceneryGame.YearOfTheDragon, 9, 17) == 0 && customPlan.Levels.Sum(l => l.Orbs) == 9, "guest reward count independent of objects and enemies");
foreach (string host in new[] { "spyro1", "spyro2" })
    Check(RandomGameRecord.FromJson(RandomGameRecord.From(customGame, host).ToJson())?.Options().Sources == customSources, "remember all source settings for " + host);
Check(YotdRandomGameRecord.FromJson(YotdRandomGameRecord.From(new() { Game = customGame }).ToJson())?.Options().Game.Sources == customSources,
    "remember all source settings for Year of the Dragon");
var fit = customGame with { Size = null, FitEncounters = true };
Check(RandomGamePlanner.EncounterFloor(11, 16, 140) == 0 &&
    RandomGamePlanner.EncounterFloor(20, 6, 100, 4) > RandomGamePlanner.EncounterFloor(20, 6, 100) &&
    RandomGamePlanner.EncounterFloor(45, 6, 100) > RandomGamePlanner.EncounterFloor(20, 6, 100) &&
    RandomGamePlanner.EncounterFloor(int.MaxValue, 6, 100) == 14_000_000,
    "Room for encounters accounts for objectives and saturates, leaving light levels alone");
var busy = RandomGameSlots.Find(64)!;
Check(RandomGamePlanner.LevelOptions(fit, busy).EncounterFloor > 0 &&
    RandomGamePlanner.LevelOptions(fit with { FitEncounters = false }, busy).EncounterFloor == 0 &&
    RandomGamePlanner.LevelOptions(fit, RandomGameSlots.Find(10)!).EncounterFloor == 0,
    "Only Fit encounters requests more fighting room and homeworlds keep their doorways");
Check(RandomGamePlanner.EncounterSize(3, 1, 34) == LevelSize.Small &&
    RandomGamePlanner.EncounterSize(23, 5, 102) == LevelSize.Medium &&
    RandomGamePlanner.EncounterSize(15, 2, 88, 5) == LevelSize.Medium,
    "encounter sizing accounts for fights, rewards and objectives");
Check(RandomGamePlanner.EncounterSize(36, 0, 75) == LevelSize.Medium &&
    RandomGamePlanner.EncounterSize(36, 0, 75, canTryLarge: true) == LevelSize.Large &&
    RandomGamePlanner.EncounterSize(22, 1, 125, canTryLarge: true) == LevelSize.Large &&
    RandomGamePlanner.EncounterSize(22, 1, 124, canTryLarge: true) == LevelSize.Medium,
    "only hosts that can try Large expand crowded encounters");
foreach (string host in new[] { "spyro1", "spyro2" })
{
    var stored = RandomGameRecord.From(fit, host).ToJson();
    var legacy = RandomGameRecord.From(customGame, host).ToJson();
    Check(RandomGameRecord.FromJson(stored)?.Options() is { FitEncounters: true, Size: null } &&
        !legacy.Contains("fitEncounters", StringComparison.OrdinalIgnoreCase) &&
        RandomGameRecord.FromJson(legacy)?.Options().FitEncounters == false, "size choice and older saves for " + host);
}
Check(YotdRandomGameRecord.FromJson(YotdRandomGameRecord.From(new() { Game = fit }).ToJson())?.Options().Game
    is { FitEncounters: true, Size: null }, "remember encounter sizing in Year of the Dragon");
var malformed = customGame with { Sources = customSources with { Gems = SourceGames.None } };
Check(RandomGameRecord.FromJson(RandomGameRecord.From(malformed, "spyro1").ToJson()) == null, "refuse empty source pools on load");
foreach (var host in Enum.GetValues<SceneryGame>())
{
    var chaos = RandomSources.Everything(SourceGames.All, BonusAssets.Crash | BonusAssets.Signs | BonusAssets.DragonflyEggs, host);
    Check(chaos.Chaos && chaos.Valid() && chaos.Extras.HasFlag(BonusAssets.DragonflyEggs), "Chaos includes the bonus hunt in all three games");
    var compact = chaos.CompactObjects();
    Check(compact is { Chaos: false, Enemies: SourceGames.Spyro1, Gems: SourceGames.Spyro1, Objects: SourceGames.Spyro1 }
        && compact.Collectibles == chaos.Collectibles && compact.Extras == chaos.Extras && chaos.Enemies == SourceGames.All,
        "a space-limited fill reduces model variety without changing the campaign or its objectives");
    var guests = chaos with { Enemies = SourceGames.Spyro3, Gems = SourceGames.Spyro2, Objects = SourceGames.Spyro2 | SourceGames.Spyro3, EggsPerLevel = 3 };
    var limited = guests.CompactObjects();
    Check(limited.Valid() && limited.Enemies == guests.Enemies && limited.Gems == guests.Gems &&
        limited.Objects == SourceGames.Spyro2 && limited.HuntSize == 3 && limited.CompactObjects() == limited,
        "a retry keeps guest-only choices, hunt count and repeatability");
    var draw = RandomGameDeal.Deal(customGame with { Sources = chaos }, customLevels, null);
    Check(draw.Chunk(3).All(c => c.Select(d => d.SongGame).Distinct().Count() == c.Length && c.Select(d => LevelKinds.GameOf(d.Options.Style!.Value)).Distinct().Count() == c.Length),
        "Chaos balances kinds and music within each three levels");
}

// A sign and a Japanese egg survive a project round-trip, independently of native rewards.
{
    var trial = new Spyro2Edits();
    var level = trial.For(Spyro2Levels.All[1]);
    var placed = level.FromSpyro1 = new Spyro2Spyro1Edits();
    var sign = placed.Add(CrossoverBonus.Sign, CrossoverBonus.Key(CrossoverBonus.Sign), default, 0);
    sign.SignText = "GLIDE OVER THE WATER";
    var egg = placed.Add(CrossoverBonus.Egg, CrossoverBonus.Key(CrossoverBonus.Egg), default, 0, 5);
    egg.Random = true; egg.Replaces = 17; level.Change(17).Removed = true;
    var huntBack = Spyro2Edits.FromJson(trial.ToJson()).Levels.Single();
    Check(huntBack.FromSpyro1!.Find(sign.Id).SignText == sign.SignText && huntBack.Find(17)?.Removed != true &&
        huntBack.FromSpyro1.Find(egg.Id).GemValue == null && Spyro2Spyro1Catalog.Gems(huntBack.FromSpyro1.Find(egg.Id)) == 0,
        "Spyro 2 retains custom hints and restores the treasure under legacy bonus eggs");
    var world = new YotdEdits();
    var area = world.For(new YearOfTheDragonArea(YearOfTheDragonLevels.All[1], 0));
    var hint = area.AddForeign(YearOfTheDragonForeign.Spyro1Prefix + CrossoverBonus.Key(CrossoverBonus.Sign), default, 0);
    hint.SignText = sign.SignText;
    var pickup = area.AddForeign(YearOfTheDragonForeign.Spyro1Prefix + CrossoverBonus.Key(CrossoverBonus.Egg), new(100,100,40), 0);
    pickup.GemValue = 5; area.Change(10).Position = pickup.Position; area.Change(10).Removed = true;
    var restored = area.Clone();
    Check(restored.ForeignObject(hint.Id).SignText == hint.SignText && !restored.Change(10).Removed &&
        restored.Change(10).GemValue == 5 && YearOfTheDragonForeign.Gems(restored.ForeignObject(pickup.Id)) == 0,
        "Year of the Dragon preserves sign text and restores old egg swaps");
    YearOfTheDragonRandomObjects.Unmix(restored);
    Check(restored.Foreign.Single().SignText == sign.SignText, "a reroll removes the random bonus and preserves a manual sign");
}

Check(CrossoverBonus.HuntHint([(0x1F0, 100), (0x1F0, 150), (0x1F0, 185)], [125]) == "Find 3 purple eggs",
    "a multi-egg clue identifies the colour and actual count");
Check(CrossoverBonus.HuntHint([], [0]) == "Jump again to glide" &&
    CrossoverBonus.HuntHint([(CrossoverBonus.Egg, 300)], [0, 120]) == "Egg on higher ground" &&
    CrossoverBonus.HuntHint([(CrossoverBonus.Egg, 50), (CrossoverBonus.Egg, 100)], [200]) == "Eggs on lower ground" &&
    CrossoverBonus.HuntHint([(0x1F0, 100)], [0, 210]) == "Find the purple egg" &&
    CrossoverBonus.HuntHint([(0x1F0, 350), (0x1F2, 0)], [120]) == "Find dragonfly eggs", "clues agree with every sign and remaining egg site");

// ---- the plan ----
var plain = RandomGamePlanner.Make(new RandomGameOptions { Seed = 4242 });
// Places with the game's short start-up code are made anew like the rest (the first two take the executable's spare
// slots, every other its own start-up: NativeClearedRetailBinding): all 17 ordinary levels, in the game's order.
Check(RandomGameSlots.Ordinary.Count(id => !RandomGameSlots.Find(id)!.SharesStartup) == 4, "four ordinary places have their own start-up code");
Check(plain.Levels.Count == 17 && plain.Levels.Select(l => l.LevelId).SequenceEqual(RandomGameSlots.Ordinary) && plain.Levels.Count(l => l.Slot.SharesStartup) == 13,
      "default: all 17 ordinary levels made anew, 13 of them in short start-up places, in the game's order");
Check(plain.Kept.Count == 18 && plain.Kept.All(k => k.Why.Length > 0) && !plain.Kept.Any(k => k.Why.Contains("start-up", StringComparison.Ordinal)), "the other 18 places stay, each with a reason (none for start-up room)");
Check(Enumerable.Range(1, 60).All(g => RandomGamePlanner.Make(new RandomGameOptions { Seed = g }).Levels.Count == 17), "60 seeds: every seed makes all 17 ordinary levels");
Check(RandomGamePlanner.Make(new RandomGameOptions { Seed = 4242, Levels = [42] }).Levels.Single().LevelId == 42, "one short start-up place asked alone: made");
var everythingAsked = RandomGamePlanner.Make(new RandomGameOptions { Seed = 4242, Levels = [.. RandomGameSlots.SpyroTheDragon.Select(s => s.LevelId)] });
Check(everythingAsked.Levels.Count == 28 && everythingAsked.Levels.Count(l => l.Slot.SharesStartup) == 19 && everythingAsked.Kept.Count == 7 && everythingAsked.For(63) == null,
      "everything asked: 28 places made anew (19 short start-up places), the five flights, Gnasty's World and Gnasty Gnorc's level stay");
Check(RandomGameSlots.Kept(RandomGameSlots.Find(63)!) is { } gnasty && gnasty.Contains("ending", StringComparison.Ordinal), "Gnasty Gnorc's level always stays: the game ends there");
var again = RandomGamePlanner.Make(new RandomGameOptions { Seed = 4242 });
Check(plain.Levels.Zip(again.Levels).All(p => p.First == p.Second), "the same seed makes the same plan");
var other = RandomGamePlanner.Make(new RandomGameOptions { Seed = 777 });
Check(plain.Levels.Zip(other.Levels).All(p => p.First.Level.Seed != p.Second.Level.Seed), "another seed: every level another");
foreach (var l in plain.Levels)
{
    Check(l.Level.Seed == RandomGamePlanner.SlotSeed(4242, l.LevelId), $"{l.Slot.Name}: its level's seed is its place's");
    Check(l.Level.Size != LevelSize.Large && l.Level.Doorways == 0 && l.Level.Difficulty == LevelDifficulty.Medium, $"{l.Slot.Name}: not large, no doorways, the game's difficulty");
    Check(l.Treasure == l.Slot.Treasure && l.Dragons == l.Slot.Dragons && l.Thieves == l.Slot.Eggs && l.LockedChest == l.Slot.LockedChest, $"{l.Slot.Name}: keeps its role (treasure, dragons, thieves, locked chest)");
    Check(l.Orbs == 0 && l.YotdEggs == 0, $"{l.Slot.Name}: no orbs or eggs unless asked");
}
Check(plain.Levels.Select(l => l.Level.Size).Distinct().Count() == 2, "levels small and medium by their seeds");
var targets = new RandomGameOptions
{
    Seed = 4242, Levels = [10, 11, 12, 13, 21, 64],
    TreasureByLevel = new Dictionary<int, int> { [11] = 275, [12] = 50 },
    Terrain = new(LevelStyle.Ruins, "courts", LevelPaths.Never),
};
var targetPlan = RandomGamePlanner.Make(targets);
Check(targetPlan.TreasureRefusal == null && targetPlan.For(11)?.Treasure == 275 && targetPlan.For(12)?.Treasure == 50 &&
    targetPlan.For(64)?.Treasure == 2000 && targetPlan.Total(ObjectiveLedger.Gem.Id)?.Total == 12000 &&
    targetPlan.Levels.Where(l => l.LevelId / 10 == 1).Sum(l => l.Treasure) == targets.Levels!.Where(id => id / 10 == 1).Sum(id => RandomGameSlots.Find(id)!.Treasure),
    "explicit level treasure preserves each world and the campaign budget");
Check(targetPlan.TreasureRefusal == null && RandomGamePlanner.Make(targets with { Levels = [11], TreasureByLevel = new Dictionary<int, int> { [11] = 201 } }).TreasureRefusal != null,
    "a fixed world with an unassigned balance is refused with a reason");
var savedTargets = RandomGameRecord.From(targets, "spyro1").Options();
Check(RandomGamePlanner.BranchRetrySeed(394131230) == 394235959 &&
    RandomGamePlanner.BranchRetrySeed(999999999) == 104729,
    "the next branch layout preserves the editor's seed range and repeats for the Hurricos case");
var s2Ground = RandomGamePlanner.Spyro2LevelOptions(savedTargets, 1);
var s3Ground = YotdRandomGame.GroundOptions(YotdRandomGameRecord.From(new() { Game = savedTargets }).Options().Game, 1);
Check(savedTargets.TreasureByLevel?[11] == 275 && new[] { targetPlan.For(11)!.Level, s2Ground, s3Ground }
    .All(l => l.Style == LevelStyle.Ruins && l.Layout == "courts" && l.Paths == LevelPaths.Never),
    "treasure targets round-trip and all three campaign generators share the terrain choices");
Check(new[] { targetPlan.For(10)!.Level, RandomGamePlanner.Spyro2LevelOptions(savedTargets, 0), YotdRandomGame.GroundOptions(savedTargets, 0) }
    .All(l => l.Style == null && l.Layout == null && l.Doorways > 0 && l.Paths == LevelPaths.Never),
    "homeworlds keep doorway plazas when the campaign pins a terrain kind and layout");

var custom = new RandomGameOptions { Seed = 4242, DragonRescues = 54, GemSource = RandomGemSource.Mixed, ObjectsFollowLook = false };
var rescues = RandomGamePlanner.Make(custom);
Check(rescues.Levels.Sum(l => l.Dragons) == 54 && rescues.Total(ObjectiveLedger.Dragon.Id)?.Total == 80 - plain.Levels.Sum(l => l.Dragons) + 54,
    "custom rescue total changes the generated levels and the overall ledger");
Check(rescues.Levels.Where(l => l.LevelId < 50).All(l => l.Dragons == plain.For(l.LevelId)?.Dragons) &&
    rescues.Levels.Select(l => l.Dragons).SequenceEqual(RandomGamePlanner.Make(custom).Levels.Select(l => l.Dragons)),
    "custom rescue total leaves early balloon routes intact and distributes the remainder reproducibly");
var customRecord = RandomGameRecord.From(custom, "spyro1").Options();
Check(customRecord.DragonRescues == 54 && customRecord.GemSource == RandomGemSource.Mixed && customRecord.ObjectsFollowLook == false,
    "custom source and rescue options survive saving and reopening the plan");
Check(plain.Levels.Select(l => l.ObjectsSeed).Distinct().Count() == plain.Levels.Count && plain.Levels.All(l => l.ObjectsSeed != l.Level.Seed), "objects' seeds of their own");
// A place's level is the same whatever else is chosen: making one level again keeps the others.
var one = RandomGamePlanner.Make(new RandomGameOptions { Seed = 4242, Levels = [21] });
Check(one.Levels.Count == 1 && one.Levels[0].Level == plain.For(21)!.Level && one.Levels[0].ObjectsSeed == plain.For(21)!.ObjectsSeed, "Dry Canyon alone: the same level as in the whole game");
var some = RandomGamePlanner.Make(new RandomGameOptions { Seed = 4242, Levels = [11, 21, 31, 10, 15, 60, 64] });
Check(some.Levels.Select(l => l.LevelId).SequenceEqual([10, 11, 21, 31, 64]), "asked: Artisans, Stone Hill, Dry Canyon, Alpine Ridge, Gnasty's Loot (Sunny Flight and Gnasty's World stay)");
Check(some.For(11)!.Level == plain.For(11)!.Level, "Stone Hill the same in both games");
Check(some.For(10) is { Homeworld: true } home && home.Level.Doorways == 5 && home.Level.Swimming == false && home.Level.Size == LevelSize.Medium, "Artisans: a homeworld with 5 doorways, medium, no lakes");
Check(some.Kept.Any(k => k.Slot.LevelId == 15) && some.Kept.Any(k => k.Slot.LevelId == 60), "the flight and Gnasty's World stay though asked");
// One place made again another way: another seed for it alone.
var turned = RandomGamePlanner.Make(new RandomGameOptions { Seed = 4242, Turns = new Dictionary<int, int> { [21] = 1 } });
Check(turned.For(21)!.Level.Seed != plain.For(21)!.Level.Seed && turned.For(21)!.ObjectsSeed != plain.For(21)!.ObjectsSeed, "Dry Canyon's place made again: another seed");
Check(turned.Levels.Count == plain.Levels.Count && turned.Levels.Where(l => l.LevelId != 21).Zip(plain.Levels.Where(l => l.LevelId != 21)).All(p => p.First == p.Second), "the other levels as they were");
Check(RandomGamePlanner.SlotSeed(4242, 21, 0) == RandomGamePlanner.SlotSeed(4242, 21) && RandomGamePlanner.SlotSeed(4242, 21, 1) != RandomGamePlanner.SlotSeed(4242, 21, 2), "turns: each another seed");
// The game's choices reach every level.
var styled = RandomGamePlanner.Make(new RandomGameOptions { Seed = 9, Difficulty = LevelDifficulty.Hard, Looks = LookGames.BothGames, Kinds = LookGames.Spyro2,
    SceneryFrom = SceneryFrom.AllGames, Swimming = true, Size = LevelSize.Small });
Check(styled.Levels.All(l => l.Level.Difficulty == LevelDifficulty.Hard && l.Level.Looks == LookGames.BothGames && l.Level.Kinds == LookGames.Spyro2 &&
    l.Level.SceneryFrom == SceneryFrom.AllGames && l.Level.Swimming == true && l.Level.Size == LevelSize.Small), "difficulty, looks, kinds, scenery (all three games), swimming and size reach every level");
Check(RandomGameRecord.FromJson(RandomGameRecord.From(styled.Options, "spyro1").ToJson())?.SceneryFrom == SceneryFrom.AllGames, "the scenery choice is kept in the record");
var three = RandomGamePlanner.Make(new RandomGameOptions { Seed = 9, Looks = LookGames.AllGames, Kinds = LookGames.BothGames, BothGamesObjects = true, AllGamesObjects = true });
Check(three.Levels.All(l => l.Level.Looks == LookGames.AllGames), "all three games' looks reach every level");
Check(RandomGameRecord.FromJson(RandomGameRecord.From(three.Options, "spyro1").ToJson()) is { AllGamesObjects: true, BothGamesObjects: true, Looks: LookGames.AllGames } r3 &&
      RandomGamePlanner.Make(r3.Options()).Levels.Zip(three.Levels).All(p => p.First == p.Second), "all three games' objects and looks are kept in the record");
Check(RandomGamePlanner.Make(new RandomGameOptions { Seed = 9 }).Levels.All(l => l.Level.Swimming == null && l.Level.Looks == null && l.Level.Kinds == null), "left to each level's seed when not chosen");

// ---- totals: each kind its own, 100% exactly ----
Check(plain.Total("dragon") is { Total: 80 } dr && dr.InNewLevels == plain.Levels.Sum(l => l.Dragons), "dragons 80, the new levels' own counted in");
Check(plain.Total("egg") is { Total: 12 } eg && eg.InNewLevels == plain.Levels.Sum(l => l.Thieves), "eggs 12, the new levels' own counted in");
Check(plain.Totals.First(t => t.Kind.Id == "gem" && !t.Bonus) is { Total: 12000 } ge && ge.InNewLevels == plain.Levels.Sum(l => l.Treasure), "treasure 12,000, the new levels' own counted in");
var ordinary = RandomGamePlanner.Make(new RandomGameOptions { Seed = 4242, Levels = [11, 13, 21, 22] });
Check(ordinary.Total("dragon") is { Total: 80, InNewLevels: 15, InKeptPlaces: 65 } && ordinary.Total("egg") is { Total: 12, InNewLevels: 4 } &&
      ordinary.Totals.First(t => t.Kind.Id == "gem" && !t.Bonus) is { Total: 12000, InNewLevels: 1200 }, "the four own-start-up places: 15 dragons, 4 eggs, 1,200 treasure of the game's");
Check(plain.Totals.First(t => t.Bonus) is { Total: 2000, InNewLevels: 0 }, "Gnasty's Loot's 2,000 above 100%");
Check(plain.Percent() == (100, 120), "everything found: 100%, 120% with Gnasty's Loot");
var mixed = RandomGamePlanner.Make(new RandomGameOptions { Seed = 4242, Orbs = 40, YotdEggs = 20 });
Check(mixed.Total("orb") is { Total: 40, InNewLevels: 40 } && mixed.Levels.Sum(l => l.Orbs) == 40, "40 orbs spread over the levels");
Check(mixed.Total("yotd-egg") is { Total: 20 } && mixed.Levels.Sum(l => l.YotdEggs) == 20, "20 Year of the Dragon eggs spread over the levels");
Check(mixed.Levels.All(l => l.Orbs <= RandomGamePlanner.MostPerLevel && l.YotdEggs <= RandomGamePlanner.MostPerLevel), "at most 12 of each a level");
Check(mixed.Levels.All(l => l.Orbs > 0), "orbs in every level");
Check(mixed.For(21)!.Orbs >= mixed.For(11)!.Orbs, "more orbs where there is more treasure (Dry Canyon 400, Stone Hill 200)");
Check(mixed.Percent() == (100, 120), "orbs and eggs too: 100% exactly, 120 with Gnasty's Loot");
Check(mixed.Levels.Zip(plain.Levels).All(p => p.First.Level == p.Second.Level), "orbs and eggs change no level");
var collected = mixed.Totals.Where(t => !t.Bonus).Select(t => new ObjectiveCount(t.Kind, t.Kind.Id == "orb" ? t.Total - 1 : t.Total, t.Total)).ToList();
Check(ObjectiveLedger.SpyroTheDragon(collected) == 99, "one orb missing: 99%");
Check(RandomGamePlanner.Make(new RandomGameOptions { Seed = 1, Orbs = 1000 }).Total("orb")!.Total == 17 * 12, "orbs capped at 12 a level");
Check(RandomGamePlanner.Make(new RandomGameOptions { Seed = 1, YotdEggs = 1000 }).Total("yotd-egg")!.Total == ObjectiveCollectibles.MaxEggs - 12, "eggs capped at what the egg row shows (60 with the thieves')");
Check(RandomGamePlanner.Make(new RandomGameOptions { Seed = 1, YotdEggs = 30, Levels = [11] }).Total("yotd-egg")!.Total == 12, "one level: at most 12");
var loot = RandomGamePlanner.Make(new RandomGameOptions { Seed = 3, Levels = [11, 13, 21, 22, 64, 14] });
Check(loot.Totals.First(t => t.Bonus).InNewLevels == 2000 && loot.Percent() == (100, 120) && loot.Total("dragon")!.InNewLevels == 16, "with Gnasty's Loot and Toasty's level: still 100 and 120");
Check(plain.DescribeTotals().Contains("Dragons 80", StringComparison.Ordinal) && plain.DescribeTotals().Contains("above 100%", StringComparison.Ordinal), "the totals in words");
Check(RandomGamePlanner.Spread(7, [RandomGameSlots.Find(11)!, RandomGameSlots.Find(12)!], new LevelRandom(5)).Sum() == 7, "a spread adds up");

// ---- Spyro 2 as the host: one seed a level, small unless medium is asked ----
var s2 = Enumerable.Range(0, 29).Select(i => RandomGamePlanner.Spyro2LevelOptions(new RandomGameOptions { Seed = 4242 }, i)).ToList();
Check(s2.Select(o => o.Seed).Distinct().Count() == 29 && s2.All(o => o.Size == LevelSize.Small && o.Seed is >= 1 and <= 999_999_999), "Spyro 2: every level a seed of its own, small");
Check(RandomGamePlanner.Spyro2LevelOptions(new RandomGameOptions { Seed = 4242, Size = LevelSize.Medium }, 3).Size == LevelSize.Medium &&
      RandomGamePlanner.Spyro2LevelOptions(new RandomGameOptions { Seed = 4242, Size = LevelSize.Large }, 3).Size == LevelSize.Small, "Spyro 2: medium when asked, never large");
Check(RandomGamePlanner.Spyro2LevelOptions(new RandomGameOptions { Seed = 4242 }, 3) == s2[3] && RandomGamePlanner.Spyro2LevelOptions(new RandomGameOptions { Seed = 4242, Turns = new Dictionary<int, int> { [3] = 1 } }, 3).Seed != s2[3].Seed &&
      RandomGamePlanner.Spyro2LevelOptions(new RandomGameOptions { Seed = 4242, Turns = new Dictionary<int, int> { [3] = 1 } }, 4) == s2[4], "Spyro 2: the same seed the same level; a level made again another way alone");
Check(RandomGamePlanner.Spyro2ObjectsSeed(new RandomGameOptions { Seed = 4242 }, 3) != s2[3].Seed, "Spyro 2: objects' seed of its own");

// ---- the record ----
var record = RandomGameRecord.From(mixed.Options, "spyro1", [new RandomGameMade { LevelId = 11, Name = "SHADY HILLS", Made = true, Treasure = 200, TreasureWanted = 200, Dragons = 4, DragonsWanted = 4, Thieves = 1, ThievesWanted = 1 }]);
var back = RandomGameRecord.FromJson(record.ToJson());
Check(back != null && back.Seed == 4242 && back.Orbs == 40 && back.YotdEggs == 20 && back.Levels.SequenceEqual(RandomGameSlots.Ordinary) && back.Made.Count == 1 && back.Made[0].Name == "SHADY HILLS", "the record reads back");
Check(back != null && RandomGamePlanner.Make(back.Options()).Levels.Zip(mixed.Levels).All(p => p.First == p.Second), "the record makes the same game again");
var spyro2Places = Spyro2Levels.All.Where(l => l.Kind == Spyro2LevelKind.Level).Select(l => l.Index).ToArray();
var wholeSpyro2 = RandomGameRecord.From(new RandomGameOptions { Seed = 8427317 }, "spyro2");
Check(wholeSpyro2.Levels.SequenceEqual(spyro2Places), "a full Spyro 2 campaign saves all of its own ordinary places");
var legacySpyro2 = wholeSpyro2 with { Levels = [.. RandomGameSlots.Ordinary] };
Check(RandomGameRecord.FromJson(legacySpyro2.ToJson())?.Levels.SequenceEqual(spyro2Places) == true,
    "an older full Spyro 2 campaign can remake places using its own level indices");
var partialSpyro2 = RandomGameRecord.From(new RandomGameOptions { Levels = [1, 2] }, "spyro2");
Check(RandomGameRecord.FromJson(partialSpyro2.ToJson())?.Levels.SequenceEqual(new[] { 1, 2 }) == true,
    "a custom Spyro 2 campaign keeps its selected levels");
var turnedBack = RandomGameRecord.FromJson(RandomGameRecord.From(turned.Options, "spyro1").ToJson());
Check(turnedBack?.Turns?[21] == 1 && RandomGamePlanner.Make(turnedBack.Options()).For(21)!.Level == turned.For(21)!.Level, "a place made again another way is kept in the record");
var replaced = record.With(new RandomGameMade { LevelId = 11, Name = "OTHER" }).With(new RandomGameMade { LevelId = 12, Name = "B" });
Check(replaced.Made.Count == 2 && replaced.Made[0].Name == "OTHER" && replaced.Made[1].LevelId == 12, "a place made again replaces its row");
Check(record.Made[0].Complete && !(record.Made[0] with { Treasure = 199 }).Complete && !(record.Made[0] with { LockedChestWanted = true }).Complete, "a place is complete only with everything it was to hold");
string dir = Path.Combine(Path.GetTempPath(), "random-game-smoke-" + Environment.ProcessId);
Directory.CreateDirectory(dir);
try
{
    record.Save(dir);
    Check(RandomGameRecord.Read(dir) is { Seed: 4242 } && RandomGameRecord.Read(dir, "spyro2") == null, "saved in the project; the Spyro 2 host's apart");
    (record with { Host = "spyro2" }).Save(dir);
    Check(File.Exists(Path.Combine(dir, "random-game-spyro2.json")) && RandomGameRecord.Read(dir, "spyro2")?.Host == "spyro2", "the Spyro 2 host's own file");
}
finally { Directory.Delete(dir, true); }

// ---- the levels themselves (no disc): the same game seed makes the same levels ----
foreach (int id in new[] { 11, 21, 22 })
{
    var level = plain.For(id)!.Level;
    var a = RandomLevelGenerator.Generate(level, catalog, compile: false);
    var b = RandomLevelGenerator.Generate(RandomGamePlanner.Make(new RandomGameOptions { Seed = 4242, Levels = [id] }).Levels[0].Level, catalog, compile: false);
    Check(a.Scene.Fingerprint() == b.Scene.Fingerprint() && a.Scene.Surfaces.Count > 200, $"{RandomGameSlots.Find(id)!.Name}'s place: the same level from the same game seed ({a.Scene.Name}, {a.Scene.Surfaces.Count} faces)");
}
// A place with many things of its own and few save rows left (Ice Cavern's five dragons, its orb and eggs): Random
// objects places what fits and says the rest, never stops (it once asked for at least five loose gems in one row).
{
    var scene = RandomLevelGenerator.Generate(RandomGamePlanner.Make(new RandomGameOptions { Seed = 4242, Levels = [23] }).For(23)!.Level, catalog, compile: false).Scene;
    foreach (int rows in Enumerable.Range(16, 25))
    {
        string? error = null;
        try
        {
            var made = Spyro.Editor.Core.Editing.LevelScatter.Make(scene, new Spyro.Editor.Core.Editing.LevelScatter.Request(5, 2, 2, 400, rows) { Dragons = 5, Eggs = 3, Exit = true, ChestKinds = new HashSet<Spyro.Editor.Core.Editing.LevelScatter.Kind> { Spyro.Editor.Core.Editing.LevelScatter.Kind.LockedChest, Spyro.Editor.Core.Editing.LevelScatter.Kind.Basket } }, scene.GemSpots, []);
            if (made.Gems.Count > rows) error = $"{made.Gems.Count} gems in {rows} rows";
            // With the rows a locked chest, its key and the eggs need (23 with the dragons and the way out), they are placed:
            // the scatter makes room for them before enemies and chests (the logic: a full place keeps its locked chest).
            int pair = made.Items.Count(i => i.Kind == Spyro.Editor.Core.Editing.LevelScatter.Kind.LockedChest) + made.Items.Count(i => i.Kind == Spyro.Editor.Core.Editing.LevelScatter.Kind.Key);
            int eggs = made.Items.Count(i => i.Kind == Spyro.Editor.Core.Editing.LevelScatter.Kind.Egg);
            if (Environment.GetEnvironmentVariable("VERBOSE") == "1") Console.WriteLine($"     {rows} rows: chest+key {pair}, eggs {eggs}, items {made.Items.Count}");
            if (rows >= 24 && (pair != 2 || eggs != 3)) error = $"{rows} rows: locked chest and key {pair} of 2, eggs {eggs} of 3";
        }
        catch (ArgumentException e) { error = e.Message; }
        Check(error == null, $"Random objects with {rows} save rows left for 5 dragons, 3 eggs and 400 treasure: places what fits ({error ?? "ok"})");
    }
}
var x = RandomLevelGenerator.Generate(plain.For(11)!.Level, catalog, compile: false);
var y = RandomLevelGenerator.Generate(plain.For(21)!.Level, catalog, compile: false);
Check(x.Scene.Fingerprint() != y.Scene.Fingerprint(), "two places: two levels");
return Finish("RANDOM_GAME_FREE_OK");

int Disc(string bin)
{
    var cat = LevelCatalog.Load(Root());
    var lib = new UniversalSourceLibrary(bin, cat);
    byte[] exe = lib.Disc.Exe;
    foreach (var s in RandomGameSlots.SpyroTheDragon)
    {
        var data = lib.Get(s.Key).Data;
        var own = LevelCompletionCheck.OriginalRows(data);
        int rows = data.Scene().RowCount, locked = 0, keys = 0;
        for (int i = 0; i < rows; i++)
        {
            int c = BinaryPrimitives.ReadUInt16LittleEndian(data.Row(i).AsSpan(0x36));
            if (c == 0x0AE) locked++;
            if (c == 0x0AD) keys++;
        }
        int treasure = BinaryPrimitives.ReadUInt16LittleEndian(exe.AsSpan(0x5FC38 + s.Index * 2));
        Console.WriteLine($"{s.LevelId} {s.Name,-16} dragons {own.Dragons.Count} thieves {own.Thieves.Count} exits {own.Exits.Count} locked {locked} keys {keys} treasure {treasure}");
        // A thief or a statue may stand elsewhere than where the game counts it (a homeworld's rescue scenes), so the
        // statues are not compared one for one; the executable's tables are (above, source-free).
        Check(treasure == s.Treasure, $"{s.Name}: treasure {treasure} in the game's table");
        Check(own.Thieves.Count == s.Eggs, $"{s.Name}: {own.Thieves.Count} egg thieves in its rows");
        Check(locked > 0 == s.LockedChest, $"{s.Name}: locked chest {(locked > 0 ? "yes" : "no")}");
        Check(own.Exits.Count > 0 == s.Exit, $"{s.Name}: Return Home vortex {(own.Exits.Count > 0 ? "yes" : "no")}");
    }
    // Which places' start-up code has room for Start Blank's own (the rest share two spare slots in the executable).
    var census = NativeClearedRetailBinding.Census(exe);
    Console.WriteLine("short start-up code (two spare slots, then each its own start-up): " + string.Join(", ", census.Where(c => !c.NineSettersSupported).Select(c => c.LevelId)));
    foreach (var c in census)
        if (RandomGameSlots.Find(c.LevelId) is { } slot) Check(slot.SharesStartup == !c.NineSettersSupported, $"{slot.Name}: start-up code {(c.NineSettersSupported ? "its own" : "short (a spare slot or its own start-up)")}");
    return Finish("RANDOM_GAME_DISC_OK");
}

int Game(string bin, string? recordPath)
{
    var totals = ObjectiveTotals.Read(bin);
    Console.WriteLine(totals.Describe());
    var image = UniversalDiscImage.Read(bin);
    byte[] exe = image.Exe;
    var record = recordPath != null ? RandomGameRecord.FromJson(File.ReadAllText(recordPath)) : null;
    int sum = 0;
    foreach (var s in RandomGameSlots.SpyroTheDragon)
    {
        int treasure = BinaryPrimitives.ReadUInt16LittleEndian(exe.AsSpan(0x5FC38 + s.Index * 2));
        sum += s.Role == RandomGameRole.Bonus ? 0 : treasure;
        var made = record?.Made.FirstOrDefault(m => m.LevelId == s.LevelId && m.Made);
        Console.WriteLine($"{s.LevelId} {s.Name,-16} treasure {treasure,5} (the game's own {s.Treasure,5}) orbs {totals.OrbsPerLevel[s.Index]}" + (made != null ? $"  new level {made.Name}: holds {made.Treasure}, orbs {made.Orbs}" : ""));
        if (made != null) Check(treasure == made.Treasure, $"{s.Name}: the game counts the treasure the new level holds");
        if (made != null) Check(totals.OrbsPerLevel[s.Index] == made.Orbs, $"{s.Name}: the game counts its orbs");
    }
    // Every place made anew starts with the game's full start-up: the first two short places from the spare slots, every
    // further one from its own short start-up (sharing a copy's tail); the places kept keep their own.
    if (record != null)
    {
        int inSlots = 0, own = 0;
        foreach (var s in RandomGameSlots.SpyroTheDragon)
        {
            uint entry = BinaryPrimitives.ReadUInt32LittleEndian(exe.AsSpan(0x1BA4 + s.LevelId * 4));
            bool made = record.Made.Any(m => m.LevelId == s.LevelId && m.Made), stub = NativeClearedRetailBinding.IsStubLevel(exe, s.LevelId),
                slot = NativeClearedRetailBinding.RelocationSlots.Contains(entry);
            if (made) Check(UniversalExeBindings.Read(exe, s.LevelId).Count == 9, $"{s.Name}: its start-up sets all nine callbacks");
            if (made && s.SharesStartup) Check(slot || stub, $"{s.Name}: a spare slot's start-up or its own");
            if (!made) Check(!slot && !stub, $"{s.Name}: kept, with the game's own start-up");
            inSlots += made && slot ? 1 : 0; own += made && stub ? 1 : 0;
        }
        NativeClearedRetailBinding.RequireSharedTails(exe);
        // Every orb and Year of the Dragon egg is listed in the inventory's column under the saved row the game marks
        // when Spyro collects it (through the level's save map, which swimming and Spyro's look must keep in front).
        foreach (var place in ObjectiveColumnRows.Check(exe, image.EntryBytes))
            Check(place.Problems.Count == 0, $"{RandomGameSlots.Find(place.LevelId)?.Name ?? place.LevelId.ToString()}: the inventory's column counts its orbs and eggs ({string.Join("; ", place.Problems)})");
        Console.WriteLine($"start-ups: {inSlots} in the spare slots, {own} their own short start-ups made anew (sharing {string.Join(", ", NativeClearedRetailBinding.SharedTails(exe).Select(t => $"0x{t:X8}"))})");
    }
    Console.WriteLine($"treasure for 100%: {sum:N0}; whole game {totals.Treasure:N0}; dragons {totals.Dragons}; eggs {totals.Eggs} ({totals.YotdEggs} Year of the Dragon); orbs {totals.Orbs}; divisor {totals.Divisor}; goal {(totals.Goal ?? ObjectiveEndGoal.Everything).Describe()}");
    if (record != null)
    {
        var plan = RandomGamePlanner.Make(record.Options());
        Check(totals.Dragons == 80, "80 dragons in the game");
        Check(totals.Orbs == record.Made.Sum(m => m.Orbs), "the game's orbs are the new levels'");
        Check(totals.Eggs == 12 + record.Made.Sum(m => m.YotdEggs), "the game's eggs: the 12 thieves' and the new levels' Year of the Dragon eggs");
        // (What one place had no room for went on to a later level: the new levels together against their places' own.)
        int placesOwn = record.Made.Where(m => m.Made).Sum(m => RandomGameSlots.Find(m.LevelId)!.Treasure), held = record.Made.Where(m => m.Made).Sum(m => m.Treasure);
        Check(sum == 12000 - (placesOwn - held), $"the treasure for 100% is 12,000 less what the new levels together came short ({placesOwn - held})");
        Check(totals.Goal == null || totals.Goal.Kind == ObjectiveGoalKind.Everything, "the doorway to Gnasty's Loot asks for everything (the game's own rule)");
        Console.WriteLine("plan totals: " + plan.DescribeTotals());
    }
    return Finish("RANDOM_GAME_IMAGE_OK");
}
