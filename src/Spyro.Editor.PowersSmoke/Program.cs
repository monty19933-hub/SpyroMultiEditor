using System.Buffers.Binary;
using System.Text.Json.Nodes;
using Spyro.Editor.Core.Logic;
using Spyro.Editor.Core.Powers;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.Universal;

// Power-ups and power shrines (Spyro.Editor.Core/Powers), no disc: what each game can do, requirement sets in words and
// for the checker, Spyro 2's gate settings, Create BIN's numbering of shrine sets, the refusals, the shrine program run
// instruction by instruction (dark below its set, given at it, powers kept for good, the level's own list only), the
// overlay routine, and the checker with shrines and power-ups on Spyro 2's map.
int checks = 0, failed = 0;
void Check(bool ok, string what)
{
    checks++;
    if (!ok) { failed++; Console.Error.WriteLine("FAILED: " + what); }
}

if (args.Length > 0 && args[0] != "--source-free") { Console.Error.WriteLine("usage: PowersSmoke [--source-free]"); return 2; }

// ---- What each game can do.
foreach (var game in Enum.GetValues<PowerGame>())
    foreach (var kind in PowerSupport.Kinds)
        Check(PowerSupport.For(game, kind).Words.Length > 10, $"{game} {kind} has words");
Check(PowerSupport.For(PowerGame.Spyro2, PowerKind.Superflame).CanPlace && PowerSupport.For(PowerGame.Spyro2, PowerKind.Superflame).CanShrine, "Spyro 2 superflame: place and shrine");
Check(PowerSupport.For(PowerGame.Spyro2, PowerKind.Superfly).CanShrine && PowerSupport.For(PowerGame.Spyro2, PowerKind.Invincibility).CanShrine, "Spyro 2 superfly and invincibility shrines");
Check(!PowerSupport.For(PowerGame.Spyro2, PowerKind.Supercharge).CanShrine && !PowerSupport.For(PowerGame.Spyro2, PowerKind.Superfreeze).CanShrine, "Spyro 2 supercharge/ice not for good");
Check(PowerSupport.PlaceRefusal(PowerGame.Spyro2, PowerKind.Superflame, 1) is null, "superflame in Glimmer");
// (2026-11-30: a supercharge power-up goes anywhere now: Create BIN brings Hurricos' supercharge where a level has none.)
Check(PowerSupport.PlaceRefusal(PowerGame.Spyro2, PowerKind.Supercharge, 1) is null, "supercharge in Glimmer (its code brought)");
Check(PowerSupport.PlaceRefusal(PowerGame.Spyro2, PowerKind.Supercharge, 2) is null, "supercharge in Idol Springs");
Check(PowerSupport.PlaceRefusal(PowerGame.Spyro2, PowerKind.Superfreeze, 23) is null && PowerSupport.PlaceRefusal(PowerGame.Spyro2, PowerKind.Superfreeze, 22) is not null, "ice breath only in Cloud Temples");
// Year of the Dragon and Spyro the Dragon (2026-11-30): Spyro the Dragon's superflame anywhere; in Year of the Dragon,
// invincibility anywhere, superflame in the four levels whose main area has its fireball, superfly only in Sunrise Spring; for good:
// superflame in both, invincibility in Year of the Dragon. (Before, both games refused every power: these fail on that code.)
Check(PowerSupport.PlaceRefusal(PowerGame.Yotd, PowerKind.Superflame, 9) is null && PowerSupport.PlaceRefusal(PowerGame.Yotd, PowerKind.Superflame, 36) is null, "YOTD superflame in Midday Garden and the Super Bonus Round");
Check(PowerSupport.PlaceRefusal(PowerGame.Yotd, PowerKind.Superflame, 1)?.Contains("Midday Garden") == true, "YOTD superflame refused in Sunny Villa, in words");
Check(PowerSupport.PlaceRefusal(PowerGame.Yotd, PowerKind.Invincibility, 1) is null, "YOTD invincibility in Sunny Villa");
Check(PowerSupport.PlaceRefusal(PowerGame.Yotd, PowerKind.Superfly, 0) is null && PowerSupport.PlaceRefusal(PowerGame.Yotd, PowerKind.Superfly, 1)?.Contains("Sunrise Spring") == true, "YOTD superfly only in Sunrise Spring");
Check(PowerSupport.ShrineRefusal(PowerGame.Yotd, PowerKind.Superflame) is null && PowerSupport.ShrineRefusal(PowerGame.Yotd, PowerKind.Invincibility) is null && PowerSupport.ShrineRefusal(PowerGame.Yotd, PowerKind.Superfly) is not null, "YOTD for good: superflame, invincibility");
Check(PowerSupport.PlaceRefusal(PowerGame.Spyro1, PowerKind.Superflame, 11) is null && PowerSupport.ShrineRefusal(PowerGame.Spyro1, PowerKind.Superflame) is null, "Spyro 1 superflame for a while and for good");
Check(PowerSupport.PlaceRefusal(PowerGame.Spyro1, PowerKind.Superfly, 11) is not null && PowerSupport.ShrineRefusal(PowerGame.Spyro1, PowerKind.Invincibility) is not null, "Spyro 1 has no superfly or invincibility");
Check(PowerShrineHomes.Plan(PowerGame.Yotd).Select(p => p.Kind).SequenceEqual([PowerKind.Invincibility, PowerKind.Superflame]) && PowerShrineHomes.Plan(PowerGame.Spyro1).Single() == (PowerKind.Superflame, 1.0), "Random Game shrines: YOTD invincibility + superflame, Spyro 1 superflame for everything");
Check(PowerSupport.FromId("superfly") == PowerKind.Superfly && PowerSupport.FromId("nothing") is null, "ids");

// ---- Requirement sets.
var owner = new PowerNeeds { Counts = new() { ["dragon"] = 50, ["orb"] = 40, ["gem"] = 14000, ["dragonfly-egg"] = 35, ["yotd-egg"] = 85 } };
Check(owner.Words() == "50 dragons, 40 orbs, 14,000 gems, 35 dragonfly eggs and 85 dragon eggs", "owner's example in words: " + owner.Words());
Check(new PowerNeeds().Words() == "nothing" && new PowerNeeds().IsEmpty, "empty needs");
Check(new PowerNeeds { Counts = new() { ["orb"] = 1 } }.Words() == "1 orb", "one orb");
var s1Totals = new Dictionary<string, int> { ["dragon"] = 80, ["orb"] = 64, ["gem"] = 14000, ["dragonfly-egg"] = 40, ["yotd-egg"] = 90, ["egg"] = 102 };
// Spyro the Dragon counts its eggs as one kind (the egg thieves' with Year of the Dragon's): the owner's example there.
var ownerS1 = new PowerNeeds { Counts = new() { ["dragon"] = 50, ["orb"] = 40, ["gem"] = 14000, ["egg"] = 85 } };
Check(PowerRequirementKinds.Refusal(PowerGame.Spyro1, ownerS1, s1Totals) is null, "owner's set in a Spyro 1 project holding enough");
Check(PowerRequirementKinds.Refusal(PowerGame.Spyro1, owner, s1Totals)?.Contains("can't count") == true, "Spyro 1 counts no dragonfly eggs or dragon eggs apart from its eggs");
Check(PowerRequirementKinds.Refusal(PowerGame.Spyro2, owner, s1Totals)?.Contains("dragonfly") == true, "Spyro 2 can't count dragonfly eggs");
Check(PowerRequirementKinds.Refusal(PowerGame.Spyro1, ownerS1.With("orb", 65), s1Totals)?.Contains("could never open") == true, "more than the game holds");
Check(PowerRequirementKinds.ForHost(PowerGame.Spyro1).Select(k => k.Id).SequenceEqual(["dragon", "egg", "gem", "orb"]) && ownerS1.Words() == "50 dragons, 40 orbs, 14,000 gems and 85 eggs", "Spyro 1 kinds and words: " + ownerS1.Words());
Check(PowerRequirementKinds.ForHost(PowerGame.Yotd).Select(k => k.Id).SequenceEqual(["dragon", "orb", "gem", "yotd-egg"]), "YOTD kinds");
var derived = PowerRequirementKinds.Derive(PowerGame.Spyro2, new Dictionary<string, int> { ["orb"] = 64, ["talisman"] = 14, ["gem"] = 10000, ["dragon"] = 3 }, 0.75);
Check(derived.Of("orb") == 48 && derived.Of("talisman") == 10 && derived.Of("gem") == 7500 && derived.Of("dragon") == 2 && derived.Of("yotd-egg") == 0, "derived 75%: " + derived.Words());
Check(PowerRequirementKinds.Derive(PowerGame.Spyro2, new Dictionary<string, int> { ["dragon"] = 1 }, 0.1).Of("dragon") == 1, "at least one of a kind present");
var need = LogicNeed.Parse(JsonNode.Parse(owner.LogicJson()), "test");
var state = new LogicState(true);
state.Add(new Dictionary<string, int> { ["dragon"] = 50, ["orb"] = 40, ["gem"] = 13999, ["dragonfly-egg"] = 35, ["yotd-egg"] = 85 });
Check(!need.Met(state), "13,999 gems: not yet");
state.Add(new Dictionary<string, int> { ["gem"] = 1 });
Check(need.Met(state), "every count reached");
state.GemsPaid = 5000;
Check(need.Met(state), "gems found count, not gems in hand");

// ---- Spyro 2's gate settings and Create BIN's numbering.
var words = Spyro2Powers.GateWords(PowerKind.Superflame, 30, 5);
Check(words[Spyro2Powers.PowerWord] == 3 && words[Spyro2Powers.TimeWord] == 1800 && words[Spyro2Powers.EnemiesWord] == 5, "superflame gate words");
Check(Spyro2Powers.GateWords(PowerKind.Superfly, 25, 200)[Spyro2Powers.EnemiesWord] == Spyro2Powers.MaxEnemies, "enemies capped");
Check(Spyro2Powers.GateType(PowerKind.Invincibility) == 0 && Spyro2Powers.GateType(PowerKind.Supercharge) == 1 && Spyro2Powers.GateType(PowerKind.Superfly) == 2 && Spyro2Powers.GateType(PowerKind.Superfreeze) == 7, "gate types as measured");
var edits = new Spyro2Edits();
var glimmer = edits.For(Spyro2Levels.All[1]);
glimmer.Imported = new Spyro2ImportEdits();
var gate = Spyro2Powers.Add(glimmer.Imported, PowerKind.Superflame, new(100, 100, 10), 0, 30, 2);
var shrineA = Spyro2Powers.Add(glimmer.Imported, PowerKind.Superfly, new(200, 100, 10), 0, 0, 0, new PowerShrine { Needs = new() { Counts = new() { ["orb"] = 3, ["gem"] = 50 } } });
var tundra = edits.For(Spyro2Levels.All[21]);
tundra.Imported = new Spyro2ImportEdits();
var shrineB = Spyro2Powers.Add(tundra.Imported, PowerKind.Invincibility, new(10, 10, 10), 0, 0, 0, new PowerShrine { Needs = new() { Counts = new() { ["gem"] = 50, ["orb"] = 3 } } });
var shrineC = Spyro2Powers.Add(tundra.Imported, PowerKind.Superflame, new(20, 10, 10), 0, 0, 0, new PowerShrine { Needs = new() { Counts = new() { ["orb"] = 64 } } });
Check(gate.SourceLevel == Spyro2Powers.DonorLevel && gate.SourceIndex == Spyro2Powers.DonorIndex, "the gate comes from Dragon Shores' object 99");
Check(Spyro2Powers.GateOf(gate) is { Kind: PowerKind.Superflame, Seconds: 30, Enemies: 2 } && Spyro2Powers.GateOf(shrineA) is null, "GateOf");
Check(Spyro2Powers.Words(gate).Contains("lit after 2 enemies") && Spyro2Powers.Words(shrineA).Contains("Superfly for good, for 3 orbs and 50 gems"), "words: " + Spyro2Powers.Words(shrineA));
var json = edits.ToJson();
var back = Spyro2Edits.FromJson(json);
Check(back.Find(1)!.Imported!.Objects[1].Shrine!.Needs.Of("orb") == 3 && back.Find(1)!.Imported!.Objects[0].OwnWords![Spyro2Powers.PowerWord] == 3, "edits file keeps gates and shrines");
var (prepared, sets) = Spyro2Powers.Prepare(edits);
Check(sets.Count == 2, "two different sets (the same counts in another order share one)");
Check(prepared.Find(21)!.Imported!.Objects[0].OwnWords![Spyro2Powers.TimeWord] == 0 && prepared.Find(21)!.Imported!.Objects[1].OwnWords![Spyro2Powers.TimeWord] == 1, "shrine set numbers");
Check(prepared.Find(21)!.Imported!.Objects[1].OwnWords![Spyro2Powers.PowerWord] == Spyro2Powers.ShrineType + (int)PowerKind.Superflame, "shrine type");
Check(edits.Find(21)!.Imported!.Objects[1].OwnWords![Spyro2Powers.TimeWord] == 0, "Prepare leaves the edits given alone");
Check(Spyro2Powers.Refusal(edits, Spyro2Powers.Totals(edits)) is null, "buildable");
var bad = Spyro2Edits.FromJson(json);
Spyro2Powers.Add(bad.Find(1)!.Imported!, PowerKind.Superfreeze, new(1, 1, 1), 0, 0, 0);
Check(Spyro2Powers.Refusal(bad)?.StartsWith("Glimmer: A superfreeze") == true, "an ice breath gate in Glimmer refused");
var tooMany = Spyro2Edits.FromJson(json);
tooMany.Find(21)!.Imported!.Objects[1].Shrine!.Needs.Counts["orb"] = 65;
Check(Spyro2Powers.Refusal(tooMany, Spyro2Powers.Totals(tooMany))?.Contains("could never open") == true, "65 orbs refused");

// ---- The shrine program, run.
const uint At = 0x80078000, Base = 0x80100000, Own = 0x80110000;
var objectives = new List<Spyro2ObjectivePlaced> { new(1, 255, Spyro2ObjectiveKind.Dragon), new(1, 254, Spyro2ObjectiveKind.YotdEgg) };
var setList = new List<PowerNeeds> { new() { Counts = new() { ["orb"] = 3, ["gem"] = 50 } }, new() { Counts = new() { ["orb"] = 4, ["dragon"] = 1, ["yotd-egg"] = 1 } } };
var (program, labels) = Spyro2Powers.Program(setList, objectives, At);
Cpu Fresh()
{
    var cpu = new Cpu();
    cpu.Put(At, program);
    cpu.SetWord(Spyro2Powers.GameState, 0);
    cpu.SetWord(Spyro2Powers.Objects, Base);
    cpu.SetWord(Base - 4, 3);
    cpu.SetWord(Spyro2Powers.Level, 1);
    cpu.SetWord(Spyro2Powers.CeilingTable + 4, 14098);
    // 0: a gem; 1: a superfly shrine (set 0); 2: a superflame shrine (set 1). Spyro beside 1.
    void Obj(int i, int cls, uint own, int x, int y, int z)
    {
        uint o = Base + 0x58 * (uint)i;
        cpu.SetWord(o, own); cpu.SetWord(o + 0x0C, (uint)x); cpu.SetWord(o + 0x10, (uint)y); cpu.SetWord(o + 0x14, (uint)z);
        cpu.SetByte(o + 0x36, (byte)cls); cpu.SetByte(o + 0x37, (byte)(cls >> 8)); cpu.SetByte(o + 0x48, 1);
    }
    Obj(0, 1, 0, 0, 0, 0);
    Obj(1, Spyro2Powers.GateClass, Own, 16000, 32000, 4800);
    Obj(2, Spyro2Powers.GateClass, Own + 0x100, 40000, 32000, 4800);
    cpu.SetWord(Own + 0x60, Spyro2Powers.ShrineType + (uint)PowerKind.Superfly); cpu.SetWord(Own + 0x58, 0);
    cpu.SetWord(Own + 0x160, Spyro2Powers.ShrineType + (uint)PowerKind.Superflame); cpu.SetWord(Own + 0x158, 1);
    cpu.SetWord(Spyro2Powers.Spyro, 16100); cpu.SetWord(Spyro2Powers.Spyro + 4, 32050); cpu.SetWord(Spyro2Powers.Spyro + 8, 4900);
    cpu.SetWord(Spyro2Powers.OrbCount, 2);
    cpu.SetWord(Spyro2Powers.LevelGems + 4, 60);
    cpu.SetWord(Spyro2Powers.ParticleGlobal, 0x80040000);
    cpu.SetWord(Spyro2Powers.ModelTable + 4, 0x80120000); cpu.SetByte(0x80120004, 7);
    cpu.Stubs[0x80040000] = null; cpu.Stubs[Spyro2Powers.PlaySound] = null;
    return cpu;
}
void Run(Cpu cpu, int a0 = 3) { cpu.Regs[4] = (uint)a0; cpu.Call(labels["Pass"]); }
byte Bits(Cpu cpu) => cpu.Byte(Spyro2Powers.PowerBits);
var c1 = Fresh();
Run(c1);
Check(c1.Byte(Base + 0x58 + 0x48) == 0 && c1.Byte(Base + 2 * 0x58 + 0x48) == 0, "below their sets: both shrines dark");
Check(Bits(c1) == 0 && c1.Calls.Count == 0, "nothing given, no sparkles");
c1.SetWord(Spyro2Powers.OrbCount, 3); c1.SetByte(Base + 0x58 + 0x48, 1);
Run(c1);
Check(Bits(c1) == 1 << (int)PowerKind.Superfly, "3 orbs + 60 gems, Spyro at the shrine: superfly given");
Check(c1.Calls.Any(c => c.At == 0x80040000 && c.A0 == 4 && c.A2 == Base + 0x58) && c1.Calls.Any(c => c.At == Spyro2Powers.PlaySound && c.A0 == 7), "sparkles and the gem's sound");
Check(c1.Byte(Base + 2 * 0x58 + 0x48) == 0, "the superflame shrine (4 orbs, a dragon, an egg) stays dark");
int calls = c1.Calls.Count;
Run(c1);
Check(c1.Calls.Count == calls, "given once only");
Check(c1.Word(Spyro2Powers.SuperflyOn) == 1 && c1.Word(Spyro2Powers.SuperflyTime) == 90 && c1.Word(Spyro2Powers.SuperflyCeiling) == 14098, "superfly kept: on, its time full, the level's ceiling");
Check(c1.Byte(Spyro2Powers.SuperflameFlag) == 0 && c1.Byte(Spyro2Powers.InvincibleFlag) == 0, "only the power given");
// Superflame shrine: 4 orbs, the dragon and the egg (level 1's bits 255 and 254).
c1.SetWord(Spyro2Powers.OrbCount, 4);
c1.SetWord(Spyro2Powers.Spyro, 40000);
Run(c1);
Check((Bits(c1) & 1 << (int)PowerKind.Superflame) == 0, "4 orbs but no dragon or egg: not yet");
c1.SetWord(Spyro2Powers.Bits + 32 + 28, 0x80000000u);
Run(c1);
Check((Bits(c1) & 1 << (int)PowerKind.Superflame) == 0, "the dragon but no egg: not yet");
c1.SetWord(Spyro2Powers.Bits + 32 + 28, 0xC0000000u);
Run(c1);
Check((Bits(c1) & 1 << (int)PowerKind.Superflame) != 0, "dragon and egg found: superflame given");
Run(c1);
Check(c1.Byte(Spyro2Powers.SuperflameFlag) == 1, "superflame kept through the game's own flag");
// Spyro far away: lit but not given.
var c2 = Fresh();
c2.SetWord(Spyro2Powers.OrbCount, 3); c2.SetWord(Spyro2Powers.Spyro, 16000 + 2000);
Run(c2);
Check(Bits(c2) == 0 && c2.Byte(Base + 0x58 + 0x48) == 1, "met, Spyro away: lit (left as the game set it), not given");
// Invincibility for good.
var c3 = Fresh();
c3.SetByte(Spyro2Powers.PowerBits, 1 << (int)PowerKind.Invincibility);
Run(c3);
Check(c3.Byte(Spyro2Powers.InvincibleFlag) == 1 && c3.Word(Spyro2Powers.SuperflyOn) == 0, "invincibility kept through the game's own flag");
// Another list (a level loading): powers kept, shrines left alone.
var c4 = Fresh();
c4.SetByte(Spyro2Powers.PowerBits, 1 << (int)PowerKind.Superflame);
c4.SetWord(Spyro2Powers.OrbCount, 3);
Run(c4, a0: 99);
Check(c4.Byte(Spyro2Powers.SuperflameFlag) == 1 && c4.Byte(Base + 0x58 + 0x48) == 1 && (Bits(c4) & 2) == 0, "not the level's own list: powers kept, shrines untouched");
// Not playing: nothing.
var c5 = Fresh();
c5.SetByte(Spyro2Powers.PowerBits, 1 << (int)PowerKind.Superflame);
c5.SetWord(Spyro2Powers.GameState, 5);
Run(c5);
Check(c5.Byte(Spyro2Powers.SuperflameFlag) == 0 && c5.Byte(Base + 0x58 + 0x48) == 1, "while a level loads: nothing");
// A set number past the table never opens.
var c6 = Fresh();
c6.SetWord(Own + 0x58, 7); c6.SetWord(Spyro2Powers.OrbCount, 99);
Run(c6);
Check(Bits(c6) == 0 && c6.Byte(Base + 0x58 + 0x48) == 0, "unknown set: dark");

// A level whose code can't fly Spyro (Spyro2Superfly): the shrine still gives superfly, but nothing starts it there.
var (still, stillLabels) = Spyro2Powers.Program(setList, objectives, At, superfly: false);
var c7 = Fresh();
c7.Put(At, still);
c7.SetWord(Spyro2Powers.OrbCount, 3);
for (int k = 0; k < 2; k++) { c7.Regs[4] = 3; c7.Call(stillLabels["Pass"]); }
Check(Bits(c7) == 1 << (int)PowerKind.Superfly, "no flying in the level: its shrine still gives superfly for the others");
Check(c7.Word(Spyro2Powers.SuperflyOn) == 0 && c7.Word(Spyro2Powers.SuperflyTime) == 0 && c7.Word(Spyro2Powers.SuperflyCeiling) == 0, "no flying in the level: superfly never on there");
c7.SetByte(Spyro2Powers.PowerBits, 7); c7.Regs[4] = 3; c7.Call(stillLabels["Pass"]);
Check(c7.Byte(Spyro2Powers.InvincibleFlag) == 1 && c7.Byte(Spyro2Powers.SuperflameFlag) == 1 && c7.Word(Spyro2Powers.SuperflyOn) == 0, "no flying in the level: the other two powers are kept");
Check(Spyro2Powers.OverlayBytes(setList, objectives) >= 4 * Math.Max(program.Length, still.Length), "the room measured holds either program");
Check(Spyro2Superfly.Native.Count == 10 && Spyro2Superfly.CanFly(Spyro2Levels.All[1], []) && !Spyro2Superfly.CanFly(Spyro2Levels.All[25], new byte[2048]) && !Spyro2Superfly.CanFly(Spyro2Levels.All[21], new byte[2048]),
    "ten levels fly by themselves; Robotica Farms and Winter Tundra do not");

// ---- The overlay routine.
const uint Ret = Spyro2Overlay.Base + 0x100;
byte[] overlay = new byte[0x1800];
BinaryPrimitives.WriteUInt32LittleEndian(overlay.AsSpan(0x100), 0x03E00008);
byte[] added = Spyro2Powers.AddToOverlay(overlay, Ret, setList, objectives, 204);
Check(added.Length % 2048 == 0 && added.Length > overlay.Length, "whole sectors");
uint jump = BinaryPrimitives.ReadUInt32LittleEndian(added.AsSpan(0x100));
uint routine = Spyro2Overlay.Base + (uint)overlay.Length;
Check(jump == (0x08000000u | ((routine >> 2) & 0x03FFFFFF)), "the update's return jumps to the routine");
Check(BinaryPrimitives.ReadUInt32LittleEndian(added.AsSpan(overlay.Length + 0x18)) == 0x03E00008, "the routine ends with the game's jr ra");
Check(BinaryPrimitives.ReadUInt32LittleEndian(added.AsSpan(overlay.Length + 0x0C)) == (0x24040000u | 204), "a0 = the level's object count");
byte[] chained = Spyro2Powers.AddToOverlay(added, Ret, setList, objectives, 204);
Check(BinaryPrimitives.ReadUInt32LittleEndian(chained.AsSpan(added.Length + 0x18)) == jump, "after other code: its jump is kept and chained");
Check(Spyro2Powers.OverlayBytes(setList, objectives) < 1200, "about a kilobyte: " + Spyro2Powers.OverlayBytes(setList, objectives));

// ---- The checker with shrines and power-ups (Spyro 2's map).
var map = LogicMap.Load("spyro2");
var all = new PowerPlacement("shrine.wintertundra.superflame", "wintertundra", PowerKind.Superflame, true, new() { Counts = new() { ["orb"] = 64, ["talisman"] = 14, ["gem"] = 10000 } });
var half = new PowerPlacement("shrine.wintertundra.invincibility", "wintertundra", PowerKind.Invincibility, true, PowerRequirementKinds.Derive(PowerGame.Spyro2, Spyro2Powers.Totals(new()), 0.5));
var up = new PowerPlacement("powerup.glimmer.1", "glimmer", PowerKind.Superflame, false, Enemies: 3);
Check(PowerLogic.Problems(map, [all, half, up]).Count == 0, "everything shrine, half shrine and a Glimmer power-up can all be had: " + string.Join("; ", PowerLogic.Problems(map, [all, half, up])));
var never = new PowerPlacement("shrine.wintertundra.superfly", "wintertundra", PowerKind.Superfly, true, new() { Counts = new() { ["orb"] = 65 } });
Check(PowerLogic.Problems(map, [never]).Single().Contains("can never be had"), "65 orbs can never be had");
var with = PowerLogic.With(map, [all, up], out var left);
Check(left.Count == 0 && with.Items.Any(i => i.Id == "superflame") && with.Items.Any(i => i.Id == "superflame@glimmer"), "power items");
var nowhere = new PowerPlacement("x", "nolevel", PowerKind.Superfly, false);
PowerLogic.With(map, [nowhere], out left);
Check(left.Count == 1, "a level the map lacks is left out");
var st = new LogicState(true);
st.Add(new Dictionary<string, int> { ["superflame@glimmer"] = 1 });
Check(PowerLogic.Needs(PowerKind.Superflame, "glimmer").Met(st) && !PowerLogic.Needs(PowerKind.Superflame, "idolsprings").Met(st), "a power-up counts in its own level only");
st.Add(new Dictionary<string, int> { ["superflame"] = 1 });
Check(PowerLogic.Needs(PowerKind.Superflame, "idolsprings").Met(st), "for good counts everywhere");
var boxEdits = new Spyro2ImportEdits();
var box = Spyro2Powers.AddMetalBox(boxEdits, new(1, 2, 3), 0);
Check(box.SourceLevel == 6 && box.SourceIndex == 9 && Spyro2Powers.IsMetalBox(box) && Spyro2Powers.GateOf(box) is null && Spyro2Powers.Words(box) == Spyro2Powers.MetalBoxName, "the metal box: Sunny Beach's object 9, named");
var boxLock = new PowerPlacement("box.glimmer", "glimmer", PowerKind.Superflame, false) { Lock = true };
Check(PowerLogic.Problems(map, [up, boxLock]).Count == 0, "a metal box beside Glimmer's superflame power-up can be opened");
Check(PowerLogic.Problems(map, [boxLock]).Count == 0, "with no power-up, Dragon Shores' superflame for everything still opens it (late)");
var noReward = LogicChecker.Check(PowerLogic.With(map, [boxLock], out _), new LogicCheckOptions { Skip = new HashSet<string> { "dragonshores.superflame" } });
Check(!noReward.Got.Contains("box.glimmer"), "without any superflame the metal box can never be opened");
Check(PowerLogic.Problems(map, [all, boxLock]).Count == 0, "superflame for good opens it too");
Check(PowerShrineHomes.For(PowerGame.Spyro2).Level == 21 && PowerShrineHomes.For(PowerGame.Yotd).Level == 27 && PowerShrineHomes.For(PowerGame.Spyro1).Level == 70, "shrine homeworlds: Winter Tundra, Midnight Mountain, the sixth");
Check(PowerShrineHomes.Plan(PowerGame.Spyro2).Count == 3 && PowerShrineHomes.Plan(PowerGame.Spyro2)[^1] == (PowerKind.Superflame, 1.0), "Spyro 2's Random Game shrines: invincibility, superfly, superflame for everything");

// ---- Spyro the Dragon (Spyro1Powers): settings, the object's words, superflame for good in the executable, the update's code.
var s1gate = new Spyro1PowerSettings(false, 30, 3) { Creatures = [0xC2, 0x0A] };
Check(s1gate.Encode() == "gate;30;3;c=C2,A" && Spyro1PowerSettings.Decode(s1gate.Encode()) is { Shrine: false, Seconds: 30, Enemies: 3 } d1 && d1.Creatures.SequenceEqual([0xC2, 0x0A]), "Spyro 1 power-up settings round trip: " + s1gate.Encode());
var s1shrine = new Spyro1PowerSettings(true, 0, 0, new PowerNeeds { Counts = new() { ["dragon"] = 40, ["gem"] = 6000 } });
Check(Spyro1PowerSettings.Decode(s1shrine.Encode()) is { Shrine: true } d2 && d2.Needs!.Of("dragon") == 40 && d2.Needs.Of("gem") == 6000, "Spyro 1 shrine settings round trip: " + s1shrine.Encode());
Check(Spyro1PowerSettings.Decode("") is null && Spyro1PowerSettings.Decode("sign text") is null, "other text is no setting");
byte[] gp = Spyro1Powers.Props(s1gate);
Check(gp.Length == Spyro1Powers.PropsBytes && BinaryPrimitives.ReadUInt32LittleEndian(gp) == 0x50570000 && BinaryPrimitives.ReadInt32LittleEndian(gp.AsSpan(4)) == 1800 && BinaryPrimitives.ReadInt32LittleEndian(gp.AsSpan(8)) == 3, "Spyro 1 power-up words: magic, 1,800 ticks, 3 enemies");
Check(Spyro1Powers.CreatureClasses(gp).SequenceEqual([0xC2, 0x0A]), "creature classes from +0x18");
Spyro1Powers.AddMappedClasses(gp, [(0xC2, 0x1F0), (0x55, 0x1F1)]);
Check(Spyro1Powers.CreatureClasses(gp).SequenceEqual([0xC2, 0x0A, 0x1F0]), "a creature class given a number of its own in the level counts too");
byte[] sp = Spyro1Powers.Props(s1shrine);
Check(BinaryPrimitives.ReadUInt32LittleEndian(sp) == 0x50570100 && BinaryPrimitives.ReadInt32LittleEndian(sp.AsSpan(4)) == 40 && BinaryPrimitives.ReadInt32LittleEndian(sp.AsSpan(12)) == 6000, "Spyro 1 shrine words: dragons, eggs, gems, orbs");
Check(Spyro1Powers.PropsFromText(Spyro1Powers.GateId, ["gate;20;1;c=C2"]).AsSpan(0, 12).SequenceEqual(Spyro1Powers.Props(new(false, 20, 1)).AsSpan(0, 12)), "words from a saved text (Create BIN's reader)");
Check(Spyro1Powers.Placement(s1gate, 100, 200, 300).SpecialId == Spyro1Powers.GateId && Spyro1Powers.Placement(s1shrine, 0, 0, 0).SpecialId == Spyro1Powers.ShrineId, "placements");
Check(Spyro1Powers.IsClass(0x059) && Spyro1Powers.IsClass(0x067) && Spyro1Powers.IdForClass(0x067) == Spyro1Powers.ShrineId, "free classes 0x059 and 0x067");
Check(Spyro.Editor.Core.Universal.UniversalSpecialCatalog.SpecialIdForClass(0x059) == Spyro1Powers.GateId && Spyro.Editor.Core.Universal.UniversalSpecialCatalog.RequiresSpyro2Source(Spyro1Powers.ShrineId), "special catalog knows them (the Spyro 2 disc gives their look)");
// Superflame for good: a synthetic executable holding the USA words where the changes go.
byte[] exe = new byte[0x66000];
foreach (var (a, before, _) in Spyro1Powers.ForGoodPatches) BinaryPrimitives.WriteUInt32LittleEndian(exe.AsSpan((int)(a - 0x80010000 + 0x800)), before);
Check(!Spyro1Powers.ForGoodInstalled(exe), "not installed in the game's own executable");
Spyro1Powers.ApplyForExport(exe, [Spyro1Powers.GateId, null]);
Check(!Spyro1Powers.ForGoodInstalled(exe), "a power-up alone leaves the executable alone");
Spyro1Powers.ApplyForExport(exe, [Spyro1Powers.ShrineId]);
Check(Spyro1Powers.ForGoodInstalled(exe), "a shrine puts superflame for good in");
byte[] again = (byte[])exe.Clone(); Spyro1Powers.InstallForGood(again);
Check(again.AsSpan().SequenceEqual(exe), "installing again changes nothing");
byte[] other = new byte[0x66000];
bool refused = false; try { Spyro1Powers.InstallForGood(other); } catch (InvalidDataException) { refused = true; }
Check(refused, "an executable other than the USA game's is refused");
Check(Spyro1Powers.ForGoodPatches.Count == 22 && Spyro1Powers.ForGoodPatches.Select(p => p.Address).Distinct().Count() == 22, "22 words changed in place");
Check(Spyro1Powers.ForGoodPatches.Any(p => p.Address == 0x80048E98 && p.After == 0x04400006) && Spyro1Powers.ForGoodPatches.Any(p => p.Address == 0x800598BC && p.After == 0xA219000C), "the count-down skip and the save's byte");
foreach (var p in Spyro1Powers.ForGoodPatches)
    Check(!Spyro.Editor.Core.Exporting.NativeExecutableCaves.All.Any(c => p.Address >= c.Start && p.Address < c.End), $"0x{p.Address:X8} is in no feature's cave");
byte[] upd = Spyro.Editor.Core.Universal.UniversalSpecialBehaviors.PowerUpdateCode([Spyro1Powers.GateClass, Spyro1Powers.ShrineClass], 0x80090000);
Check(upd.Length is > 200 and < 1200, "the power update assembles: " + upd.Length + " bytes");
Check(Enumerable.Range(0, upd.Length / 4).Any(i => BinaryPrimitives.ReadUInt32LittleEndian(upd.AsSpan(4 * i)) == (0x0C000000u | (Spyro.Editor.Core.Universal.UniversalEggProgress.CountAddress >> 2 & 0x03FFFFFF))), "a shrine asks the inventory column's counter for orbs");
bool badClass = false; try { Spyro.Editor.Core.Universal.UniversalSpecialBehaviors.PowerUpdateCode([0x53], 0x80090000); } catch (InvalidDataException) { badClass = true; }
Check(badClass, "the power update refuses other classes");

// ---- Year of the Dragon (YotdPowers): settings, kinds, the program.
var yg = new YotdPowerSettings(PowerKind.Invincibility, false, 20, 2);
Check(YotdPowerSettings.Decode(yg.Encode()) == yg, "YOTD power-up settings round trip: " + yg.Encode());
var ys = new YotdPowerSettings(PowerKind.Superflame, true, 0, 0, new PowerNeeds { Counts = new() { ["gem"] = 20000, ["yotd-egg"] = 150 } });
Check(YotdPowerSettings.Decode(ys.Encode()) is { Shrine: true, Kind: PowerKind.Superflame } y2 && y2.Needs!.Of("yotd-egg") == 150, "YOTD shrine settings round trip: " + ys.Encode());
Check(ys.Words() == "Power shrine: Superflame for good, for 20,000 gems and 150 dragon eggs" && yg.Words().Contains("lit after 2 enemies"), "YOTD words: " + ys.Words());
Check(YotdPowers.Gate.Key == "spyro2:power-gate" && YotdPowers.Box.Key == "spyro1:power-chest" && YotdPowers.Box.Role == Spyro.Editor.Core.YearOfTheDragon.YotdForeignRole.Holder && Spyro.Editor.Core.YearOfTheDragon.YearOfTheDragonForeign.Find(YotdPowers.Shrine.Key) == YotdPowers.Shrine, "YOTD kinds found by key");
Check(YotdPowers.Code(PowerKind.Superflame) == 0 && YotdPowers.Code(PowerKind.Invincibility) == 1 && YotdPowers.Code(PowerKind.Superfly) == 2, "YOTD power numbers");
var ye = new Spyro.Editor.Core.YearOfTheDragon.YotdEdits();
var yMain = ye.For(new Spyro.Editor.Core.YearOfTheDragon.YearOfTheDragonArea(Spyro.Editor.Core.YearOfTheDragon.YearOfTheDragonLevels.All[1], 0));
YotdPowers.Add(yMain, new(PowerKind.Superfly, false, 25, 0), new(10, 10, 10));
Check(YotdPowers.Refusal(ye)?.Contains("Sunrise Spring") == true, "a superfly power-up in Sunny Villa is refused");
yMain.Foreign.Clear();
YotdPowers.Add(yMain, new(PowerKind.Superflame, false, 30, 0), new(10, 10, 10));
Check(YotdPowers.Refusal(ye)?.Contains("Midday Garden") == true, "a superflame power-up in Sunny Villa is refused");
yMain.Foreign.Clear();
YotdPowers.Add(yMain, yg, new(10, 10, 10)); YotdPowers.Add(yMain, ys, new(20, 10, 10));
Check(YotdPowers.Refusal(ye) is null && YotdPowers.All(ye).Count() == 2, "buildable");
var yBack = Spyro.Editor.Core.YearOfTheDragon.YotdEdits.FromJson(ye.ToJson());
Check(YotdPowers.All(yBack).Select(o => YotdPowers.SettingsOf(o.Object)!.Encode()).SequenceEqual([yg.Encode(), ys.Encode()]), "the edits file keeps the settings");
YotdPowers.Add(yMain, new(PowerKind.Superflame, true, 0, 0, new PowerNeeds { Counts = new() { ["gem"] = 20001 } }), new(30, 10, 10));
Check(YotdPowers.Refusal(ye)?.Contains("could never open") == true, "more gems than the game holds");
var (yw, yl) = Spyro.Editor.Core.Powers.YotdPowerCode.Program(0x80093000, [(66052, 21309, 12165, 1, 1200, 1)], [0xEE, 0xFD], [(27, 255, 1, 0), (27, 254, 0, 1)],
    [new() { Counts = new() { ["gem"] = 10 } }, new() { Counts = new() { ["gem"] = 20 } }], [], 0x8007A000, true, 0x8007B000);
Check(yw[0] == YotdPowers.Magic && yl.ContainsKey("UpdateGate") && yl.ContainsKey("UpdateShrine") && yl.ContainsKey("Keeper") && yl.ContainsKey("UpdateLock"), "the program's entries");
Check(yw.Length * 4 < 2048, "the program: under a sector, " + (yw.Length * 4) + " bytes");
Check(YotdPowers.SuperflameLevels.SetEquals([9, 22, 25, 36]) && YotdPowers.SuperflyLevels.SetEquals([0]), "the levels whose code has superflame, superfly's");
int k78 = (int)(yl["Keeper"] - 0x80093000) / 4;
Check(Enumerable.Range(k78, 200).Any(i => i < yw.Length && yw[i] == 0x03200008), "the keeper goes on to class 0x078's own code (jr t9)");

// ---- Year of the Dragon's metal chest and keeper, run.
Cpu YFresh() { var c = new Cpu(); c.Put(0x80093000, yw); c.Stubs[0x8007A000] = null; c.Stubs[0x8007B000] = null; return c; }
uint Lock(uint hits, Action<Cpu> set)
{
    var c = YFresh(); set(c); c.SetWord(0x80120018, hits | 0x400); c.Regs[4] = 0x80120000; c.Call(yl["UpdateLock"]);
    return c.Word(0x80120018);
}
Check(Lock(0x10000, _ => { }) == 0x400 && Lock(0x20000, _ => { }) == 0x400, "metal chest: plain flame and a plain charge bounce off");
Check(Lock(0x10000, c => c.SetWord(YotdPowers.SuperflameTime, 600)) == 0x20400, "metal chest: superflame breaks it (as a charge's hit)");
Check(Lock(0x10000, c => c.SetByte(YotdPowers.SuperflameFlag, 1)) == 0x20400, "metal chest: superflame for good breaks it");
Check(Lock(0x20000, c => c.SetWord(YotdPowers.InvincibleTime, 600)) == 0x20400 && Lock(0x20000, c => c.SetByte(YotdPowers.InvincibleFlag, 1)) == 0x20400, "metal chest: an invincible charge breaks it");
Check(Lock(0x10000, c => c.SetWord(YotdPowers.InvincibleTime, 600)) == 0x400, "metal chest: plain flame while invincible bounces off");
Cpu Keep(byte bits, uint model, byte flame = 0)
{
    var c = YFresh(); c.SetByte(YotdPowers.Bits + 32 * 27 + 31, bits); c.SetWord(YotdPowers.ModelTable + 4 * YotdPowers.FireballClass, model);
    c.SetByte(YotdPowers.SuperflameFlag, flame); c.Regs[4] = 0x80130000; c.Call(yl["Keeper"]); return c;
}
var kA = Keep(0xC0, 0x80150000);
Check(kA.Byte(YotdPowers.InvincibleFlag) == 1 && kA.Byte(YotdPowers.SuperflameFlag) == 1, "keeper: both shrines' powers kept where the fireball's model is loaded");
var kB = Keep(0xC0, 0, 1);
Check(kB.Byte(YotdPowers.InvincibleFlag) == 1 && kB.Byte(YotdPowers.SuperflameFlag) == 0, "keeper: superflame for good rests where the area has no fireball model");
Check(Keep(0, 0x80150000).Byte(YotdPowers.InvincibleFlag) == 0, "keeper: nothing without the shrines' saved bits");

GuestRoomChecks();
PlacesChecks();
Console.WriteLine(failed == 0 ? $"POWERS_FREE_OK checks={checks}" : $"POWERS_FREE_FAILED {failed} of {checks}");
return failed == 0 ? 0 : 1;

// Where a Random Game's power-ups go: a corridor of 120 squares by 9 with three creatures on it.
// A full Spyro 2 level gives up brought things for its power-up, never what counts.
void GuestRoomChecks()
{
    static Spyro2LevelEdits Full(bool plain)
    {
        var edits = new Spyro2LevelEdits { FromSpyro1 = new Spyro2Spyro1Edits() };
        var from = edits.FromSpyro1;
        int own = 40;
        void Put(int cls, string home, int n, int? gem, bool random = true, bool replaces = false, bool objective = false)
        {
            for (int k = 0; k < n; k++)
            {
                var o = from.Add(cls, home, new(100 * k, cls, 0), 0, gem);
                o.Random = random ? true : null; o.Replaces = replaces ? own++ : null; o.Objective = objective ? true : null;
            }
        }
        Put(0x053, "", 9, 1, replaces: true); Put(0x149, "townsquare", 5, 5, replaces: true); Put(0x186, "townsquare", 2, 10, replaces: true); Put(0x138, "drycanyon", 3, 2, replaces: true);
        if (plain) Put(0x0C2, "yotd:basket", 1, 5, replaces: true);
        Put(0x0AE, "townsquare", 1, 25, replaces: true); Put(0x0AD, "townsquare", 1, null, replaces: true);
        Put(0x19C, "darkhollow", 3, null); Put(0x0C1, "stonehill", 1, null); Put(0x0D5, "darkhollow", 2, null);
        Put(0x00A, "artisans", 1, null, random: false); Put(CrossoverBonus.Sign, "", 1, null); Put(Spyro2Objectives.EggId, "", 2, null, objective: true);
        return edits;
    }
    foreach (bool plain in new[] { true, false })
    {
        var edits = Full(plain);
        var before = edits.FromSpyro1!.Objects.Select(o => (o.Id, o.Class, o.GemValue, o.Replaces)).ToList();
        var steps = Spyro2GuestRoom.Steps(edits);
        int creatures = before.Where(o => o.Class is 0x19C or 0x0C1 or 0x0D5 && Spyro2Spyro1Catalog.Find(o.Class)?.Role is Spyro2Spyro1Role.Enemy or Spyro2Spyro1Role.Fodder).Select(o => o.Class).Distinct().Count();
        Check(steps.Take(2).All(s => s.ChestFrom is not null) && steps[0].Ids.Count == 2 && steps[1].Ids.Count == 3 && steps[^1].ChestFrom is not null && steps[^1].Ids.Count == 5
            && steps.Count(s => s.ChestFrom is null) == creatures / 2, "a full level gives up the rarest kinds of chest first, then creatures, the most frequent chest last");
        int gone = steps.Sum(s => Spyro2GuestRoom.Give(edits, s));
        var after = edits.FromSpyro1.Objects;
        Check(after.Sum(o => o.GemValue ?? 0) == before.Sum(o => o.GemValue ?? 0) && before.Where(o => o.Replaces is not null).All(o => after.Any(a => a.Id == o.Id && a.GemValue == o.GemValue && a.Replaces == o.Replaces)), "every gem it had is still there");
        Check(after.Count == before.Count - gone && new[] { 0x0AE, 0x0AD, 0x00A, CrossoverBonus.Sign, Spyro2Objectives.EggId }.All(c => after.Any(o => o.Class == c)), "a locked chest and its key, signs, eggs and what the player put there stay");
        Check(after.Where(o => o.Class == Spyro2GuestRoom.PlainChest).All(o => o.SourceLevel == (plain ? "yotd:basket" : "artisans")) && !after.Any(o => o.Class is 0x149 or 0x186 or 0x138), "the chests become the level's own plain kind");
    }
    var few = new Spyro2LevelEdits { FromSpyro1 = new Spyro2Spyro1Edits() };
    few.FromSpyro1.Add(0x186, "townsquare", default, 0, 5).Random = true;
    Check(Spyro2GuestRoom.Steps(few).Count == 0 && Spyro2GuestRoom.Steps(new Spyro2LevelEdits()).Count == 0, "one kind of chest alone would free nothing");
}

void PlacesChecks()
{
    const float c = 32;
    List<PowerPlaces.Cell> way = [];
    for (int x = 0; x < 120; x++)
        for (int y = 0; y < 9; y++)
            way.Add(new(new((x + 0.5f) * c, (y + 0.5f) * c, 100), x / 119.0, y is > 1 and < 7));
    Vector3f start = way[4].At;
    Vector3f[] foes = [new(900, 144, 100), new(1500, 144, 100), new(3600, 144, 100)];
    bool all = true, past = true, ahead = true, clear = true, seeds = false;
    Vector3f? before = null;
    for (int seed = 0; seed < 40; seed++)
    {
        if (PowerPlaces.Find(way, foes, [start, .. foes], 2, new Random(seed)) is not var (gate, chest)) { all = false; continue; }
        double depth = gate.X / (120 * c);
        past &= gate.X > 1500 && depth is >= PowerPlaces.First and <= PowerPlaces.Last + 0.02;
        float apart = MathF.Sqrt((gate.X - chest.X) * (gate.X - chest.X) + (gate.Y - chest.Y) * (gate.Y - chest.Y));
        ahead &= chest.X > gate.X && apart is >= PowerPlaces.ChestNearest and <= PowerPlaces.ChestFarthest;
        clear &= foes.All(f => MathF.Abs(f.X - gate.X) + MathF.Abs(f.Y - gate.Y) >= PowerPlaces.Room && MathF.Abs(f.X - chest.X) + MathF.Abs(f.Y - chest.Y) >= PowerPlaces.Room);
        seeds |= before is { } b && b != gate; before = gate;
    }
    Check(all && past, "a power-up stands in the middle of the way, past as many creatures as it waits for");
    Check(ahead, "its chest stands farther along, in reach and in sight");
    Check(clear && seeds, "both keep clear of what stands there, and each seed has a place of its own");
    Check(PowerPlaces.Find([.. way.Where(w => w.At.X is < 1600 or > 1700 && w.At.X < 1860)], foes, [start], 2, new Random(1)) is null, "a level with no room past the creatures has no power-up");
    var gap = way.Where(w => (int)(w.At.X / c) % 6 != 0).ToList();
    Check(PowerPlaces.Find(gap, [], [start], 0, new Random(1)) is null, "no chest across a gap");
    Check(PowerPlaces.Find(way, foes, [start, .. foes], 2, new Random(1), p => true) is null, "a doorway's approach is kept clear");
    Check(PowerPlaces.Facing(new(0, 0, 0), new(300, 0, 0)) == 0 && PowerPlaces.Facing(new(0, 0, 0), new(0, 300, 0)) == 64 && PowerPlaces.Facing(new(100, 100, 0), new(-200, 100, 0)) == 128 && PowerPlaces.Facing(new(0, 300, 0), new(0, 0, 0)) == 192, "a power-up faces the chest it is for");
    Check(PowerPlaces.BoxGem([(new(0, 0, 0), 25), (new(900, 0, 0), 10), (new(300, 0, 0), 10), (new(10, 0, 0), 2)], new(0, 0, 0)) == 2 &&
        PowerPlaces.BoxGem([(new(0, 0, 0), 25), (new(9, 0, 0), 1), (new(90, 0, 0), 2)], new(0, 0, 0)) == 2 && PowerPlaces.BoxGem([(new(0, 0, 0), 25)], new(0, 0, 0)) is null,
        "a chest holds the nearest of the level's own loose gems worth 10, 5, 2 or 1");
    string sources = AppContext.BaseDirectory;
    while (!Directory.Exists(Path.Combine(sources, "src", "Spyro.Editor.App"))) sources = Path.GetDirectoryName(sources)!;
    string spyro1Loop = File.ReadAllText(Path.Combine(sources, "src", "Spyro.Editor.App", "Views", "MainWindow.Spyro1Powers.cs"));
    Check(spyro1Loop.Contains("chest.Count == 0 || given == null || error != null") && spyro1Loop.Contains("if (given != null) given.IsRemoved = false;"),
        "Spyro the Dragon's chest takes its gem from the level, or there is no power-up");
    Check(PowerPlaces.Wanted(0) == 0 && PowerPlaces.Wanted(1) == 1 && PowerPlaces.Wanted(11) == 4 && PowerPlaces.Wanted(21) == 7, "one level in three has a power-up");
    // A shelf a step too high all along the middle of the way: a power-up on its edge has no run-up, one farther in has.
    List<PowerPlaces.Cell> shelf = [.. way.Select(w => w.At.X < 1700 ? w with { At = w.At with { Z = w.At.Z - 60 } } : w)];
    Check(Enumerable.Range(1, 12).All(s => PowerPlaces.Find(shelf, foes, [start, .. foes], 2, new Random(s)) is not var (g, c) || g.X < 1700 || g.X - PowerPlaces.RunUp * (c.X - g.X) / MathF.Sqrt((c.X - g.X) * (c.X - g.X) + (c.Y - g.Y) * (c.Y - g.Y)) >= 1690), "Spyro runs up to a power-up on level floor");
    foreach (var game in Enum.GetValues<PowerGame>())
        Check(!PowerPlaces.HasUse(game, PowerKind.Superfly) && PowerPlaces.HasUse(game, PowerKind.Superflame), $"{game}: superflame has something to break, superfly nothing to reach");
    Check(!PowerPlaces.HasUse(PowerGame.Spyro2, PowerKind.Invincibility) && PowerPlaces.HasUse(PowerGame.Yotd, PowerKind.Invincibility) && PowerPlaces.HasUse(PowerGame.Spyro2, PowerKind.Supercharge), "invincibility breaks Year of the Dragon's chest only, a supercharge Spyro 2's box");
}
