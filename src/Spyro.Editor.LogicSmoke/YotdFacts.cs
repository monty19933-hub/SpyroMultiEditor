using System.Text.Json.Nodes;
using Spyro.Editor.Core.Logic;

/// <summary>Year of the Dragon's map against what the game itself asks (measured on the USA Rev 1 disc: the homeworld
/// doorway markers, the Moneybags price table at exe 0x80066F84, Bianca's and the Super Bonus Round's checks; and in the
/// private emulator: a payment, Rocky's doorway, the balloon to Buzz).</summary>
static class YotdFacts
{
    public static void Check(Action<bool, string> check)
    {
        if (!LogicMap.Shipped.Contains("yotd")) return;
        var map = LogicMap.Load("yotd");
        LogicNeed Need(string json) => LogicNeed.Parse(JsonNode.Parse(json), "yotd facts");
        LogicNeed Gate(string key) => map.Connections.FirstOrDefault(c => c.Key == key)?.Needs ?? LogicNeed.Never("no such gate " + key);
        int Price(string id) => map.Costs.FirstOrDefault(c => c.Id == id)?.Gems ?? -1;
        (string Door, int Eggs)[] doors = [("sunrisespring>moltencrater", 10), ("sunrisespring>seashellshore", 14), ("sunrisespring>mushroomspeedway", 20),
            ("middaygarden>spookyswamp", 25), ("middaygarden>bambooterrace", 30), ("middaygarden>countryspeedway", 36), ("eveninglake>fireworksfactory", 50),
            ("eveninglake>charmedridge", 58), ("eveninglake>honeyspeedway", 65), ("midnightmountain>hauntedtomb", 70), ("midnightmountain>dinomines", 80),
            ("midnightmountain>harborspeedway", 90)];
        check(doors.All(d => Gate(d.Door) == LogicNeed.Item("egg", d.Eggs)), "YOTD: the egg doorways ask what their markers ask (10, 14, 20, 25, 30, 36, 50, 58, 65, 70, 80, 90)");
        check(Gate("sunrisespring>sheilasalp") == Need("{\"event\":\"sheila_freed\"}") && Gate("middaygarden>sgtbyrdsbase") == Need("{\"event\":\"byrd_freed\"}")
            && Gate("eveninglake>bentleysoutpost") == Need("{\"event\":\"bentley_freed\"}") && Gate("midnightmountain>agent9slab") == Need("{\"event\":\"agent9_freed\"}"),
            "YOTD: the friends' doorways open when Moneybags is paid");
        check(map.Connections.Count(c => c.Kind == "doorway") == 25 && map.Connections.Where(c => c.Kind == "doorway").All(c => c.TwoWay), "YOTD: 25 homeworld doorways, all two-way");
        check(Gate("midnightmountain>sorceressslair") == LogicNeed.Item("egg", 100), "YOTD: Bianca's portal to the Sorceress asks for 100 eggs (0x800799DC)");
        check(Gate("midnightmountain>superbonusround") == Need("{\"all\":[{\"count\":{\"item\":\"egg\",\"n\":149}},{\"gemsFound\":15000},{\"event\":\"moneybags_refunded\"}]}"),
            "YOTD: the Super Bonus Round asks for 149 eggs and 15,000 gems (in hand: every payment back from the chase)");
        int[] prices = [Price("cloudspires.moneybags.bellows"), Price("spookyswamp.moneybags.door"), Price("sunrisespring.moneybags.sheila"), Price("icypeak.moneybags.rink"),
            Price("moltencrater.moneybags.thieves"), Price("charmedridge.moneybags.steps"), Price("middaygarden.moneybags.byrd"), Price("eveninglake.moneybags.bentley"),
            Price("desertruins.moneybags.tomb"), Price("midnightmountain.moneybags.agent9"), Price("frozenaltars.moneybags.hockey"), Price("crystalislands.moneybags.bridge")];
        check(prices.SequenceEqual([200, 500, 300, 500, 300, 600, 700, 1000, 800, 1300, 800, 1000]), "YOTD: Moneybags' twelve prices in the table's order (0x80066F84): " + string.Join(",", prices));
        check(map.Costs.Sum(c => c.Gems) == 8000 && map.PaymentsReduceGems, "YOTD: 8,000 gems paid in all, taken from the gems in hand");
        check(map.Items.Single(i => i.Id == "egg").Total == 150 && map.Items.Single(i => i.Id == "gem").Total == 20000 && map.Locations.Count(l => l.Kind == "egg") == 150
            && map.Locations.Where(l => l.Kind == "egg").All(l => l.Task != null && l.ReliesOn.Count > 0), "YOTD: 150 eggs (each with its task and what it relies on), 20,000 gems");
        var r = LogicChecker.Check(map);
        check(r.Goal("buzz")!.Step < r.Goal("spike")!.Step && r.Goal("spike")!.Step < r.Goal("scorch")!.Step && r.Goal("scorch")!.Step <= r.Goal("ending")!.Step
            && r.Goal("ending")!.Step < r.Goal("bonus")!.Step && r.Goal("everything")!.Met, "YOTD: Buzz, Spike, Scorch, the Sorceress, then the Super Bonus Round; everything can be had");
        var noSheila = LogicChecker.Check(map, new LogicCheckOptions { NeverPay = new HashSet<string> { "sunrisespring.moneybags.sheila" } });
        check(!noSheila.Goal("buzz")!.Met, "YOTD: without freeing Sheila the balloon never flies (Sheila's Alp's first egg brings the fifth helper)");
        var noBellows = LogicChecker.Check(map, new LogicCheckOptions { NeverPay = new HashSet<string> { "cloudspires.moneybags.bellows" } });
        check(!noBellows.Goal("buzz")!.Met, "YOTD: without Cloud Spires' bellows (200) its first egg is never got and the balloon never flies");
        var noChase = LogicChecker.Check(map, new LogicCheckOptions { Skip = new HashSet<string> { "midnightmountain.moneybagschase" } });
        check(noChase.Goal("ending")!.Met && !noChase.Goal("bonus")!.Met, "YOTD: without the Moneybags chase the game ends but the Super Bonus Round stays shut");
        check(map.Cutscenes.Count >= 20 && map.Cutscenes.All(c => c.Handling is "keep" or "keep-and-move" or "keep-ground" or "skip-open-same"), "YOTD: every scene in the inventory has a handling");
    }
}
