using System.Text.Json.Nodes;
using Spyro.Editor.Core.Logic;

// Progression maps and the checker (Spyro.Editor.Core/Logic, FORMAT.md).
//   (no arguments)   source-free: the format (every need, its words, its JSON both ways, the errors), spheres, prices
//                    (paid when stuck, the one that opens something, gems in hand against gems found, payments that take
//                    gems and those that do not), goals and the step they are met at, blocks and what they miss, a
//                    deliberately broken plan caught, a random level plugged in, the same result every time; the shipped
//                    maps: no problems, the original games finishable, every goal met, their gates as the games ask.
//   --report <game>  the shipped map's playthrough in words (spheres as a route).
//   --project <dir>  a project's game as Create BIN's logic check sees it (its built levels' objects), read only.
//   --audit <out>    today's Random Game plans (Spyro the Dragon and Spyro 2, a few seeds, with and without the
//                    homeworlds) put through the checker (LogicAudit), written to <out>.
int checks = 0, failed = 0;
bool verbose = Environment.GetEnvironmentVariable("VERBOSE") == "1";
void Check(bool ok, string what) { checks++; if (!ok) { failed++; Console.WriteLine("FAIL " + what); } else if (verbose) Console.WriteLine("ok   " + what); }

if (args.Length >= 2 && args[0] == "--report") { Console.WriteLine(LogicChecker.Check(File.Exists(args[1]) ? LogicMap.Parse(File.ReadAllText(args[1])) : LogicMap.Load(args[1])).Report()); return 0; }
if (args.Length == 5 && args[0] == "--s2-gems") return Spyro2Lab.Gems(args[1], args[2], args[3], float.Parse(args[4]));
if (args.Length == 3 && args[0] == "--s2-walk") return Spyro2Lab.Walk(args[1], args[2]);
if (args.Length == 2 && args[0] == "--talisman-models") return Spyro2Lab.TalismanModels(args[1]);
if (args.Length == 3 && args[0] == "--talismans") return Spyro2Lab.Talismans(args[1], args[2]);
if (args.Length >= 2 && args[0] == "--audit") return LogicAuditLab.Run(args[1], args.Skip(2).ToArray());
if (args.Length >= 1 && args[0] == "--s2-plan") return Spyro2GameFacts.Lab(args[1..]);
if (args.Length >= 3 && args[0] == "--s2-reach") return Spyro2ReachLab.Run(args[1], args[2..].Select(int.Parse));
if (args.Length == 2 && args[0] == "--project") return ProjectLab.Run(args[1]);
if (args.Length != 0) { Console.Error.WriteLine("usage: LogicSmoke [--report <game> | --audit <out dir> [seeds…]]"); return 2; }

// ---- needs ----
LogicNeed N(string json) => LogicNeed.Parse(JsonNode.Parse(json), "test");
var st = new LogicState(paymentsReduceGems: true);
st.Add(new Dictionary<string, int> { ["talisman"] = 5, ["climb"] = 1, ["gem"] = 500, ["crush_beaten"] = 1, ["orb"] = 2, ["egg"] = 1 });
st.GemsPaid = 200;
st.Reached.Add("a.start");
Check(LogicNeed.Parse(null, "x").IsNothing && N("{}").IsNothing && N("true").IsNothing && N("{\"note\":\"x\"}").IsNothing, "nothing needs nothing (missing, {}, true, a note only)");
Check(!N("false").Met(st), "false never opens");
Check(N("{\"item\":\"climb\"}").Met(st) && !N("{\"item\":\"swim\"}").Met(st), "item: has it or not");
Check(N("{\"item\":\"talisman\",\"n\":5}").Met(st) && !N("{\"item\":\"talisman\",\"n\":6}").Met(st), "item with n");
Check(N("{\"event\":\"crush_beaten\"}").Met(st) && !N("{\"event\":\"gulp_beaten\"}").Met(st), "event");
Check(N("{\"count\":{\"item\":\"talisman\",\"n\":5}}").Met(st) && !N("{\"count\":{\"item\":\"talisman\",\"n\":6}}").Met(st), "count of an item");
Check(N("{\"count\":{\"items\":[\"orb\",\"egg\"],\"n\":3}}").Met(st) && !N("{\"count\":{\"items\":[\"orb\",\"egg\"],\"n\":4}}").Met(st), "count sums several items");
Check(N("{\"gems\":300}").Met(st) && !N("{\"gems\":301}").Met(st), "gems in hand: found less paid (payments take gems)");
Check(N("{\"gemsFound\":500}").Met(st) && !N("{\"gemsFound\":501}").Met(st), "gems found: whatever was paid");
var keep = new LogicState(paymentsReduceGems: false); keep.Add(new Dictionary<string, int> { ["gem"] = 500 }); keep.GemsPaid = 200;
Check(N("{\"gems\":500}").Met(keep) && keep.GemsInHand == 500, "gems in hand when payments take nothing: found");
Check(N("{\"reach\":\"a.start\"}").Met(st) && !N("{\"reach\":\"b.start\"}").Met(st), "reach a region");
Check(!N("{\"never\":\"the race path is gone\"}").Met(st) && N("{\"never\":\"the race path is gone\"}").Describe().Contains("race path", StringComparison.Ordinal), "never, with why");
Check(N("{\"all\":[{\"item\":\"climb\"},{\"gems\":300}]}").Met(st) && !N("{\"all\":[{\"item\":\"climb\"},{\"gems\":301}]}").Met(st), "all");
Check(N("[{\"item\":\"climb\"},{\"item\":\"talisman\"}]").Met(st), "a bare list is all");
Check(N("{\"any\":[{\"item\":\"swim\"},{\"item\":\"climb\"}]}").Met(st) && !N("{\"any\":[{\"item\":\"swim\"},{\"item\":\"headbash\"}]}").Met(st), "any");
Check(N("{\"all\":[]}").Met(st), "an empty all needs nothing");
string[] bad = ["{\"itme\":\"climb\"}", "{\"item\":\"climb\",\"gems\":3}", "{\"count\":{\"item\":\"orb\"}}", "{\"gems\":-1}", "{\"all\":{\"item\":\"x\"}}", "\"climb\"", "{\"item\":\"\"}"];
foreach (var b in bad)
{
    bool threw = false;
    try { N(b); } catch (LogicFormatException) { threw = true; }
    Check(threw, $"a wrong need is refused with words: {b}");
}
foreach (var json in new[] { "{\"item\":\"climb\"}", "{\"event\":\"crush_beaten\"}", "{\"count\":{\"item\":\"talisman\",\"n\":6}}", "{\"count\":{\"items\":[\"orb\",\"egg\"],\"n\":3}}",
    "{\"gems\":400}", "{\"gemsFound\":8000}", "{\"reach\":\"a.start\"}", "{\"never\":\"why\"}", "{\"all\":[{\"item\":\"climb\"},{\"any\":[{\"gems\":5},{\"item\":\"swim\"}]}]}" })
{
    var need = N(json);
    Check(LogicNeed.Parse(need.ToJson(), "round") == need, $"a need's JSON reads back as the same need: {json}");
}
Check(N("{\"count\":{\"item\":\"talisman\",\"n\":6}}").Missing(st) == "6 talismans (has 5)", "what is missing, in words: " + N("{\"count\":{\"item\":\"talisman\",\"n\":6}}").Missing(st));
Check(N("{\"gems\":400}").Missing(st) == "400 gems in hand (has 300)", "gems missing, in words");

// ---- a small game ----
// Hub (start) with two doorways: level A (open) gives 300 gems, 3 orbs and a talisman; level B (3 orbs) gives a talisman
// and 200 gems; Moneybags in the hub teaches swim for 200 (in hand) and opens a wall for 250; level C behind the wall has
// 150 gems and needs swim inside for its talisman; the boss door needs 3 talismans; 100% needs every gem.
const string toy = """
{
  "format": 1, "game": "toy", "name": "Toy game", "start": "hub",
  "payments": { "reduceGems": true },
  "items": [ { "id": "talisman", "name": "talismans", "total": 3 }, { "id": "orb", "name": "orbs", "total": 3 }, { "id": "gem", "name": "gems", "total": 650 } ],
  "regions": [
    { "id": "hub", "level": "hub", "name": "the hub" }, { "id": "a", "level": "levela", "name": "Level A" },
    { "id": "b", "level": "levelb", "name": "Level B" }, { "id": "c", "level": "levelc", "name": "Level C" },
    { "id": "c.deep", "level": "levelc", "name": "Level C under water" }, { "id": "boss", "level": "boss", "name": "the boss" }
  ],
  "connections": [
    { "from": "hub", "to": "a", "twoWay": true, "kind": "doorway" },
    { "id": "hub>b", "from": "hub", "to": "b", "twoWay": true, "needs": { "count": { "item": "orb", "n": 3 } } },
    { "from": "hub", "to": "c", "twoWay": true, "needs": { "event": "wall_down" } },
    { "from": "c", "to": "c.deep", "twoWay": true, "needs": { "item": "swim" } },
    { "from": "hub", "to": "boss", "needs": { "count": { "item": "talisman", "n": 3 } } }
  ],
  "locations": [
    { "id": "a.gems", "region": "a", "kind": "gems", "gives": { "gem": 300 } },
    { "id": "a.orbs", "region": "a", "kind": "orb", "gives": { "orb": 3 } },
    { "id": "a.talisman", "region": "a", "kind": "talisman", "gives": { "talisman": 1 } },
    { "id": "b.talisman", "region": "b", "kind": "talisman", "gives": { "talisman": 1 } },
    { "id": "b.gems", "region": "b", "kind": "gems", "gives": { "gem": 200 } },
    { "id": "c.talisman", "region": "c.deep", "kind": "talisman", "gives": { "talisman": 1 } },
    { "id": "c.gems", "region": "c", "kind": "gems", "gives": { "gem": 150 } },
    { "id": "boss.beaten", "region": "boss", "kind": "event", "gives": { "boss_beaten": 1 } }
  ],
  "costs": [
    { "id": "swim", "region": "hub", "gems": 200, "gives": { "swim": 1 }, "who": "Moneybags", "name": "learn to swim" },
    { "id": "wall", "region": "hub", "gems": 250, "gives": { "wall_down": 1 }, "who": "Moneybags", "name": "lower the wall" }
  ],
  "goal": "ending",
  "goals": [
    { "id": "ending", "name": "the boss beaten", "needs": { "event": "boss_beaten" } },
    { "id": "hundred", "name": "100%", "needs": { "all": [ { "gemsFound": 650 }, { "count": { "item": "talisman", "n": 3 } } ] } }
  ]
}
""";
var toyMap = LogicMap.Parse(toy);
Check(toyMap.Problems().Count == 0, "the toy map has no problems: " + string.Join(" ", toyMap.Problems()));
var r = LogicChecker.Check(toyMap);
Check(r.Finishable && r.Everything, "the toy game can be finished and everything got");
Check(r.Steps[0].NewRegions.SequenceEqual(["a"]) && r.Steps[0].Got.Select(l => l.Id).SequenceEqual(["a.gems", "a.orbs", "a.talisman"]), "step 1 is level A's sphere (all it holds)");
Check(r.Steps[1].NewRegions.SequenceEqual(["b"]) && r.Steps[1].Got.Count == 2, "step 2: level B opens with 3 orbs");
Check(r.Steps[2].Paid?.Id == "wall" && r.Steps[3].Paid == null, "when stuck, the price that opens something still needed is paid first (the wall: level C)");
var swimStep = r.Steps.First(s => s.Paid?.Id == "swim");
Check(swimStep.GemsInHand == 300 + 200 - 250 + 150 - 200 && swimStep.GemsFound == 650, "payments take gems from those in hand, not from those found");
Check(r.Goal("ending")!.Step == r.Steps.Count && r.Goal("hundred")!.Met, "goals met, the ending at the last step: " + r.Goal("ending")!.Step);
Check(r.Report().Contains("can be finished", StringComparison.Ordinal) && r.Report() == LogicChecker.Check(LogicMap.Parse(toy)).Report(), "the same map gives the same result (the report word for word)");
var poor = LogicMap.Parse(toy.Replace("\"gem\": 300", "\"gem\": 50"));
var rp = LogicChecker.Check(poor);
Check(!rp.Finishable && rp.Blocks.Any(b => b.What == "price" && b.Id == "swim" && b.Missing.Contains("gems in hand", StringComparison.Ordinal)),
    "too few gems for both prices (payments take gems): the swim lesson stays unpaid and the game cannot be finished");
var poorKeep = LogicMap.Parse(toy.Replace("\"gem\": 300", "\"gem\": 50").Replace("\"reduceGems\": true", "\"reduceGems\": false"));
Check(LogicChecker.Check(poorKeep).Finishable, "the same gems are enough when payments take none (prices compared with gems found)");
var stuck = LogicChecker.Check(toyMap, new LogicCheckOptions { NeverPay = new HashSet<string> { "wall" } });
Check(!stuck.Finishable && stuck.Blocks.Any(b => b.What == "way" && b.Id == "hub>c" && b.Missing == "wall down"), "a price never paid: the way it opens stays shut and says what it misses");
Check(stuck.Goal("ending") is { Met: false } g && g.Missing.Contains("boss beaten", StringComparison.Ordinal) && stuck.Blocks.Any(b => b.Id == "hub>boss" && b.Missing == "3 talismans (has 2)"),
    "the boss door says what it misses: 3 talismans (has 2)");
var eager = LogicChecker.Check(toyMap, new LogicCheckOptions { PayOnlyWhenStuck = false });
Check(eager.Finishable && eager.Steps.Any(s => s.Paid != null) && eager.Steps.First(s => s.Paid != null).Number <= 2, "paying as soon as possible pays before the spheres");

// A deliberately broken plan: level A made anew where its orbs come from a task that no longer works, and its talisman
// out of reach; the checker catches it and says what is missing.
var brokenPlan = LogicLevelPlan.FromReach(new LogicReach("levela", "Level A", [
    new LogicReachGroup("foot", new Dictionary<string, int> { ["gem"] = 300 }),
    new LogicReachGroup("never", new Dictionary<string, int> { ["orb"] = 3 }) { Kind = "orb", Why = "the race's path is not on the new ground" },
    new LogicReachGroup("climb", new Dictionary<string, int> { ["talisman"] = 1 }) { Kind = "talisman" },
]));
var broken = toyMap.WithLevel(brokenPlan);
Check(broken.Problems().Any(p => p.Contains("'climb', which nothing gives", StringComparison.Ordinal)), "a plan needing an ability nothing teaches is a problem of the map");
var rb = LogicChecker.Check(broken);
Check(!rb.Finishable && rb.Blocks.Any(b => b.What == "thing" && b.Missing.Contains("race's path", StringComparison.Ordinal)) && rb.Blocks.Any(b => b.Id == "hub>b" && b.Missing == "3 orbs (has 0)"),
    "the broken plan is caught: its orbs can never be got, so level B stays shut (3 orbs, has 0)");
Check(broken.Region("a") == null && broken.Region("levela.new") != null && broken.Connections.Any(c => c.From == "hub" && c.To == "levela.new" && c.TwoWay),
    "the level's old region is gone and its doorway leads to the new one");
var fixedPlan = LogicLevelPlan.FromReach(new LogicReach("levela", "Level A", [
    new LogicReachGroup("foot", new Dictionary<string, int> { ["gem"] = 300, ["orb"] = 3 }),
    new LogicReachGroup("glide", new Dictionary<string, int> { ["talisman"] = 1 }),
]) { Gates = new Dictionary<string, LogicNeed> { ["hub>b"] = LogicNeed.Item("orb", 2) } });
var withGlide = toyMap with { StartWith = new Dictionary<string, int> { ["glide"] = 1 } };
var rf = LogicChecker.Check(withGlide.WithLevel(fixedPlan));
Check(rf.Finishable && rf.Everything, "a working plan (on foot and gliding, with glide from the start) keeps the game finishable");
Check(withGlide.WithLevel(fixedPlan).Connections.First(c => c.Key == "hub>b").Needs == LogicNeed.Item("orb", 2), "a plan can give a gate new needs by its key");
var kept = toyMap.WithLevel(new LogicLevelPlan("hub", "hub.new") { Regions = [new LogicRegion("hub.new", "hub", "new hub")], KeepCosts = true });
Check(kept.Start == "hub.new" && kept.Costs.All(c => c.Region == "hub.new") && kept.Connections.All(c => c.From != "hub"), "a homeworld made anew keeps its Moneybags (moved to its entry) and its doorways, and Spyro starts in it");
Check(LogicChecker.Check(kept).Finishable && kept.Problems().Count == 0, "and the game with it can be finished");
var lootless = toyMap with { Goals = [.. toyMap.Goals, new LogicGoal("inb", "level B reached", new LogicReachNeed("b"))] };
var bMade = lootless.WithLevel(new LogicLevelPlan("levelb", "b.new") { Regions = [new LogicRegion("b.new", "levelb", "B anew")], Locations = [new LogicLocation("bn", "b.new", new Dictionary<string, int> { ["talisman"] = 1, ["gem"] = 200 }, LogicNeed.Nothing)] });
Check(bMade.FindGoal("inb")!.Needs == new LogicReachNeed("b.new") && bMade.Problems().Count == 0 && LogicChecker.Check(bMade).Goal("inb")!.Met, "a goal of reaching a level made anew asks for its new region");

// ---- the map's own checks ----
var dup = LogicMap.Parse(toy.Replace("\"id\": \"b.gems\"", "\"id\": \"a.gems\"").Replace("\"to\": \"boss\"", "\"to\": \"nowhere\""));
var problems = dup.Problems();
Check(problems.Any(p => p.Contains("'a.gems' is used for more than one", StringComparison.Ordinal)) && problems.Any(p => p.Contains("leads to 'nowhere'", StringComparison.Ordinal)),
    "a map's problems: ids used twice, a way to a region not there");
Check(LogicMap.Parse(toy.Replace("\"total\": 650", "\"total\": 800")).Problems().Any(p => p.Contains("gives 650 gems, not the game's 800", StringComparison.Ordinal)), "the map's totals are checked against the game's");
bool threwMap = false;
try { LogicMap.Parse("{\"format\":1,\"game\":\"x\",\"start\":\"a\",\"regions\":[{\"id\":\"a\"}]}"); } catch (LogicFormatException e) { threwMap = e.Message.Contains("regions[0]", StringComparison.Ordinal); }
Check(threwMap, "a region without its level is refused, naming the entry");
Check(LogicMap.Parse(toyMap.ToJson()).ToJson() == toyMap.ToJson(), "a map's JSON reads back as the same map");

// ---- the shipped maps ----
Check(LogicMap.Shipped.Contains("spyro1") && LogicMap.Shipped.Contains("spyro2"), "the shipped maps: " + string.Join(", ", LogicMap.Shipped));
foreach (var game in LogicMap.Shipped)
{
    var map = LogicMap.Load(game);
    Check(map.Problems().Count == 0, $"{game}: no problems: " + string.Join(" ", map.Problems().Take(5)));
    Check(LogicMap.Parse(map.ToJson()).ToJson() == map.ToJson(), $"{game}: reads back as itself");
    var result = LogicChecker.Check(map);
    Check(result.Finishable, $"{game}: the original game can be finished");
    foreach (var goal in result.Goals) Check(goal.Met, $"{game}: goal '{goal.Goal.Name}' met (step {goal.Step}) {goal.Missing}");
    Check(result.Everything, $"{game}: everything can be got and every price paid: {string.Join("; ", result.Blocks.Take(4).Select(b => b.Name + ": " + b.Missing))}");
    Check(map.Locations.All(l => l.Evidence != null) && map.Connections.All(c => c.Evidence != null || c.Needs.IsNothing) && map.Costs.All(c => c.Evidence != null),
        $"{game}: every location, gate and price says where it comes from");
}
Spyro1Facts.Check(Check);
Spyro2Facts.Check(Check);
YotdFacts.Check(Check);
Spyro2GameFacts.Check(Check);
Spyro2RewardFacts.Check(Check);
RandomGameCases.Check(Check);

if (failed > 0) { Console.WriteLine($"LOGIC_FAILED checks={checks} failed={failed}"); return 1; }
Console.WriteLine($"LOGIC_FREE_OK checks={checks}");
return 0;
