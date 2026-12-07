using Spyro.Editor.Core.Logic;

/// <summary>Spyro the Dragon's map against what the game itself asks (the balloonists, Gnasty's Loot).</summary>
static class Spyro1Facts
{
    public static void Check(Action<bool, string> check)
    {
        var map = LogicMap.Load("spyro1");
        LogicNeed Gate(string key) => map.Connections.First(c => c.Key == key).Needs;
        check(Gate("balloon:artisans>peacekeepers") == LogicNeed.Item("dragon", 10), "Spyro 1: Marco's balloon to Peace Keepers asks for 10 dragons");
        check(Gate("balloon:peacekeepers>magiccrafters") == new LogicGems(1200, true), "Spyro 1: Gosnold's balloon to Magic Crafters asks for 1,200 treasure found");
        check(Gate("balloon:magiccrafters>beastmakers") == LogicNeed.Item("egg", 5), "Spyro 1: Tuco's balloon to Beast Makers asks for 5 eggs");
        check(Gate("balloon:beastmakers>dreamweavers") == LogicNeed.Item("dragon", 50), "Spyro 1: Cray's balloon to Dream Weavers asks for 50 dragons");
        check(Gate("balloon:dreamweavers>gnastysworld") == new LogicGems(6000, true), "Spyro 1: Amos's balloon to Gnasty's World asks for 6,000 treasure found");
        check(map.Connections.Where(c => c.Kind == "balloon" && c.From != "artisans.start" && map.Connections.Any(f => f.Kind == "balloon" && f.To == c.From && f.From == c.To && !f.Needs.IsNothing)).All(c => c.Needs.IsNothing),
            "Spyro 1: every balloon back is free");
        check(Gate("gnastysworld>gnastysloot") == LogicNeed.All(LogicNeed.Item("dragon", 80), LogicNeed.Item("egg", 12), new LogicGems(12000, true)),
            "Spyro 1: the doorway to Gnasty's Loot asks for 80 dragons, 12 eggs and 12,000 treasure");
        check(map.Items.Single(i => i.Id == "dragon").Total == 80 && map.Items.Single(i => i.Id == "egg").Total == 12 && map.Items.Single(i => i.Id == "gem").Total == 14000,
            "Spyro 1: 80 dragons, 12 eggs, 14,000 treasure (12,000 + Gnasty's Loot's 2,000)");
        check(map.Connections.Where(c => c.Kind == "doorway").All(c => c.Needs.IsNothing && c.TwoWay), "Spyro 1: every level's doorway is open and two-way");
        check(map.Costs.Count == 0 && !map.PaymentsReduceGems, "Spyro 1: no prices");
        var r = LogicChecker.Check(map);
        int reachPk = r.Steps.First(s => s.NewRegions.Contains("peacekeepers.start")).Number;
        check(r.Steps.Where(s => s.Number < reachPk).Last().Has["dragon"] >= 10, "Spyro 1: the route reaches Peace Keepers once 10 dragons are rescued");
        check(r.Goal("loot")!.Step > r.Goal("gnastysworld")!.Step && r.Goal("ending")!.Met, "Spyro 1: Gnasty's Loot opens after Gnasty's World is reached; the ending is reached");
        var artisans = map.Locations.Where(l => l.Kind == "dragon" && map.Region(l.Region)!.Level is "artisans" or "stonehill" or "darkhollow" or "townsquare" or "toasty").Select(l => l.Id).ToHashSet();
        var without = LogicChecker.Check(map, new LogicCheckOptions { Skip = artisans });
        check(!without.Finishable && without.Blocks.Any(b => b.Id == "balloon:artisans>peacekeepers" && b.Missing == "10 dragons (has 0)"),
            "Spyro 1: without the first world's dragons the balloon stays shut (10 dragons, has 0)");
    }
}

/// <summary>Spyro 2's map against what the game itself asks (measured in the executable and the homeworlds' code).</summary>
static class Spyro2Facts
{
    public static void Check(Action<bool, string> check)
    {
        if (!LogicMap.Shipped.Contains("spyro2")) { check(false, "Spyro 2: the map is shipped"); return; }
        var map = LogicMap.Load("spyro2");
        LogicNeed Gate(string key) => map.Connections.FirstOrDefault(c => c.Key == key)?.Needs ?? LogicNeed.Never("no such gate " + key);
        int Price(string id) => map.Costs.FirstOrDefault(c => c.Id == id)?.Gems ?? -1;
        check(Gate("summerforest>crushsdungeon") == LogicNeed.Item("talisman", 6), "Spyro 2: the talisman door to Crush asks for 6 talismans (0x80067108 >= 6)");
        check(Gate("autumnplains>gulpsoverlook") == LogicNeed.Item("talisman", 14), "Spyro 2: Gulp's door asks for all 14 talismans");
        check(Gate("wintertundra>riptosarena") == LogicNeed.Item("orb", 40), "Spyro 2: Ripto's door asks for 40 orbs (0x8006702C >= 40)");
        check(Gate("summerforest>oceanspeedway") == LogicNeed.Item("orb", 3), "Spyro 2: Ocean Speedway's portal works with 3 orbs");
        check(Gate("autumnplains>metrospeedway") == LogicNeed.Item("orb", 6), "Spyro 2: Autumn Plains' secret whirlwind (to Metro Speedway) appears with 6 orbs");
        check(Gate("autumnplains>autumnplains.door") == LogicNeed.Item("orb", 8), "Spyro 2: the Professor's stuck door in Autumn Plains opens with 8 orbs");
        check(Gate("wintertundra>cloudtemples") == LogicNeed.Item("orb", 15) && Gate("wintertundra>metropolis") == LogicNeed.Item("orb", 25),
            "Spyro 2: the Professor's portals: Cloud Temples 15 orbs, Metropolis 25");
        check(Gate("dragonshores>dragonshores.park") == LogicNeed.All(LogicNeed.Item("orb", 55), new LogicGems(8000, true)), "Spyro 2: Dragon Shores' gatekeeper asks for 55 orbs and 8,000 gems found");
        int[] prices = [Price("glimmer.moneybags.bridge"), Price("summerforest.moneybags.swim"), Price("summerforest.moneybags.wall"), Price("aquariatowers.moneybags.sub"),
            Price("autumnplains.moneybags.climb"), Price("autumnplains.moneybags.zephyr"), Price("autumnplains.moneybags.icyspeedway"), Price("autumnplains.moneybags.castle"),
            Price("crystalglacier.moneybags.bridge"), Price("magmacone.moneybags.elevator"), Price("wintertundra.moneybags.canyonspeedway"), Price("wintertundra.moneybags.headbash")];
        check(prices.SequenceEqual([100, 500, 400, 100, 500, 400, 100, 400, 200, 200, 200, 1000]),
            "Spyro 2: Moneybags' twelve prices as the executable's table (0x80064670) gives them: " + string.Join(",", prices));
        check(map.Costs.Sum(c => c.Gems) == 4100 && map.PaymentsReduceGems, "Spyro 2: 4,100 gems paid in all, taken from the gems in hand");
        check(map.Items.Single(i => i.Id == "orb").Total == 64 && map.Items.Single(i => i.Id == "talisman").Total == 14 && map.Items.Single(i => i.Id == "gem").Total == 10000,
            "Spyro 2: 64 orbs, 14 talismans, 10,000 gems");
        var r = LogicChecker.Check(map);
        check(r.Goal("crush")!.Step < r.Goal("gulp")!.Step && r.Goal("gulp")!.Step < r.Goal("ending")!.Step && r.Goal("hundred")!.Met, "Spyro 2: Crush, then Gulp, then Ripto; 100% can be had");
        var noSwim = LogicChecker.Check(map, new LogicCheckOptions { NeverPay = new HashSet<string> { "summerforest.moneybags.swim" } });
        check(!noSwim.Finishable, "Spyro 2: without the swimming lesson the game cannot be finished");
        var noClimb = LogicChecker.Check(map, new LogicCheckOptions { NeverPay = new HashSet<string> { "autumnplains.moneybags.climb" } });
        check(!noClimb.Goal("hundred")!.Met, "Spyro 2: without climbing 100% cannot be had: " + noClimb.Goal("hundred")!.Missing);
        var noHeadbash = LogicChecker.Check(map, new LogicCheckOptions { NeverPay = new HashSet<string> { "wintertundra.moneybags.headbash" } });
        check(noHeadbash.Finishable && !noHeadbash.Goal("hundred")!.Met, "Spyro 2: without the headbash the game can be finished but not to 100%");
        check(map.Locations.Count(l => l.Kind == "orb") == 64 && map.Locations.Where(l => l.Kind == "orb").All(l => l.Task != null),
            "Spyro 2: every one of the 64 orbs has its task");
        check(map.Cutscenes.Count >= 20 && map.Cutscenes.All(c => c.Handling is "keep" or "keep-and-move" or "keep-ground" or "skip-open-same"),
            "Spyro 2: the cutscene inventory gives every scene a handling");
    }
}
