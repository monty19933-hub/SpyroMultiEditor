using System.Text.Json;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;

internal static partial class PlacesLab
{
    /// <summary><c>--layout &lt;cache&gt; &lt;repo&gt; &lt;out folder&gt; &lt;seed&gt; &lt;level ids of Spyro the Dragon&gt;...</c>: how the random objects of a made
    /// level lie on its floor, before (a) and with (b) the layout in pieces (SetPieces), one JSON each: the floor's cells and the objects.</summary>
    public static int Layout(string[] a)
    {
        string cache = a[1], folder = Path.GetFullPath(a[3]); Directory.CreateDirectory(folder); long seed = long.Parse(a[4]);
        var catalog = LevelCatalog.Load(a[2]); var library = SceneryLibrary.Load(SceneryLibrary.FolderIn(cache))!; var looks = RandomLevelCases.Looks()!; var source = RandomLevelCases.LookSource();
        var game = new RandomGameOptions { Seed = seed, Looks = LookGames.AllGames };
        var deal = RandomGameDeal.Deal(game, [.. RandomGameSlots.SpyroTheDragon.Select(l => (l.LevelId, RandomGamePlanner.LevelOptions(game, l)))], looks);
        Parallel.ForEach(a.Skip(5).Select(int.Parse), new ParallelOptions { MaxDegreeOfParallelism = 5 }, id =>
        {
            var slot = RandomGameSlots.SpyroTheDragon.First(l => l.LevelId == id);
            var options = deal.Single(d => d.Place == id).Options with { SceneryFrom = SceneryFrom.AllGames };
            RandomLevelResult made;
            var carriers = new PictureCarriers([.. Enumerable.Range(0, 200).Select(k => (9999, k))], Path.Combine(folder, "pictures" + id));
            try { made = RandomLevelGenerator.Generate(options, catalog, carriers, compile: false, source: source, scenery: library, looks: looks); }
            catch (InvalidDataException e) { Console.WriteLine($"{id}: refused, {e.Message}"); return; }
            foreach (bool off in new[] { true, false })
            {
                SetPieces.Off = off;
                var watch = System.Diagnostics.Stopwatch.StartNew();
                var plan = RandomLevelCases.Scatter(made.Scene, seed + id, slot.Treasure, LevelDifficulty.Medium);
                long ms = watch.ElapsedMilliseconds;
                var floor = ScenePieces.Floor(made.Scene); var start = made.Scene.Spawn; var survey = floor.Survey(start, requireReturn: true);
                List<object[]> cells = [];
                foreach (var (x, y) in floor.AllCells())
                {
                    var here = floor.FloorsIn(x, y).ToList();
                    for (int i = 0; i < here.Count; i++) cells.Add([x, y, i, (int)here[i].Z, (int)here[i].Ground, survey.Walk.GetValueOrDefault(new Spyro2ScatterFloor.Place(x, y, i), -1), here[i].Steep ? 1 : 0, floor.Blocked(x, y, here[i].Z) ? 1 : 0, -1]);
                }
                string Role(LevelScatter.Kind kind) => kind == LevelScatter.Kind.Enemy ? "Enemy" : LevelScatter.Chests.Contains(kind) ? "Holder" : kind == LevelScatter.Kind.Animal ? "Fodder" : "Other";
                var things = plan.Items.Select(i => new { i = 0, c = (int)i.Kind, n = i.Kind.ToString(), r = Role(i.Kind), x = i.Position.X, y = i.Position.Y, z = i.Position.Z, g = i.Reward, h = i.Yaw / 16, q = -1 })
                    .Concat(plan.Gems.Select(g => new { i = 0, c = 1, n = "gem", r = "Gem", x = g.Position.X, y = g.Position.Y, z = g.Position.Z, g = g.Value, h = 0, q = -1 })).ToList();
                File.WriteAllText(Path.Combine(folder, $"{(off ? "a" : "b")}s{id}.json"), JsonSerializer.Serialize(new { level = slot.Name, start = new[] { start.X, start.Y, start.Z }, far = survey.Far, cells, objs = things, rooms = Array.Empty<object>() }));
                Console.WriteLine($"{id} {(off ? "before" : "now   ")} {slot.Name}: {ms} ms, {plan.Gems.Count} gems, {plan.Items.Count(i => Role(i.Kind) == "Holder")} chests, {plan.Items.Count(i => i.Kind == LevelScatter.Kind.Enemy)} enemies; {SetPieces.LastFailure}{string.Join(" | ", plan.Notes)}{(off ? "" : "\n     " + SetPieces.LastPieces)}");
            }
        });
        SetPieces.Off = false;
        return 0;
    }
}
