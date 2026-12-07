using System.Diagnostics;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Logic;
using Spyro.Editor.Core.Objectives;

/// <summary><c>--project &lt;project folder&gt;</c> (read only): the game the project makes, as Create BIN's check sees it:
/// every level built in a place of the game counted from its saved objects (Spyro1RandomGameLogic.FromScene), against
/// what random-game.json says each got; the verdict, the route's steps, and how long reading and checking take.</summary>
static class ProjectLab
{
    public static int Run(string root)
    {
        var clock = Stopwatch.StartNew();
        List<Spyro1LogicPlace> places = [];
        foreach (var slot in RandomGameSlots.SpyroTheDragon)
        {
            string path = SceneDocumentStore.PathForTarget(root, slot.Key);
            if (File.Exists(path)) places.Add(Spyro1RandomGameLogic.FromScene(SceneDocument.Read(path), slot.LevelId));
        }
        double read = clock.Elapsed.TotalMilliseconds;
        var record = RandomGameRecord.Read(root);
        foreach (var p in places)
        {
            var m = record?.Made.FirstOrDefault(x => x.LevelId == p.LevelId);
            string vs = m == null ? "(not in the record)" : $"record: treasure {m.Treasure}, dragons {m.Dragons}, thieves {m.Thieves}, orbs {m.Orbs}, eggs {m.YotdEggs}, locked {m.LockedChest}, doorways {m.Doorways}, way out {m.Exit}" +
                (m.Treasure == p.Treasure && m.Dragons == p.Dragons && m.Thieves == p.Eggs && m.Orbs == p.Orbs && m.YotdEggs == p.YotdEggs && m.LockedChest == p.LockedChest ? " = the same" : " DIFFERS");
            Console.WriteLine($"{RandomGameSlots.Find(p.LevelId)!.Name}: treasure {p.Treasure}, dragons {p.Dragons}, thieves {p.Eggs}, orbs {p.Orbs}, eggs {p.YotdEggs}, locked {p.LockedChest}, doorways {(p.Doorways == null ? "-" : string.Join(",", p.Doorways))}, balloonist {p.Balloonist}; {vs}");
        }
        clock.Restart();
        var goal = File.Exists(ObjectiveEndGoal.PathFor(root)) ? ObjectiveEndGoal.Load(root) : ObjectiveEndGoal.Everything;
        var verdict = RandomGameLogic.Check(Spyro1RandomGameLogic.Build(places, goal, record?.Seed ?? 0), Spyro1RandomGameLogic.Rules);
        double check = clock.Elapsed.TotalMilliseconds;
        Console.WriteLine(verdict.Line);
        foreach (var s in verdict.Result.Steps) Console.WriteLine("  " + s.Describe(verdict.Game.Map));
        Console.WriteLine($"LOGIC_PROJECT places={places.Count} finishable={verdict.Finishable} steps={verdict.Steps} readMs={read:0} checkMs={check:0.0}");
        return verdict.Finishable ? 0 : 1;
    }
}
