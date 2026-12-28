using System.Text.Json;
using Spyro.Editor.Core.Music;
using Spyro.Editor.Core.Spyro2;
using Spyro.Editor.Core.YearOfTheDragon;

/// <summary>New objectives (YearOfTheDragonTasks) put into the levels of a made game, and that game built: what somebody asks for in each
/// level, how long the choosing takes and what it costs the level's memory. The player's discs are only read.</summary>
static class TasksLab
{
    public static int Run(string yotd, string s1, string catalog, string s2, string editsPath, long seed, string output, string levels)
    {
        var edits = YotdEdits.Read(editsPath);
        edits.Discs = new(s1, s2);
        var sources = ForeignLab.Sources(s1, catalog, s2);
        var disc = new YearOfTheDragonDisc(yotd);
        var only = levels == "all" ? null : levels.Split(',').Select(int.Parse).ToHashSet();
        foreach (var level in YearOfTheDragonLevels.All.Where(l => edits.Find(l.Index, 0)?.NewGround is { IsEmpty: false } && (only is null || only.Contains(l.Index))))
        {
            var main = edits.Find(level.Index, 0)!;
            main.NewGround!.Tasks = null;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var before = YearOfTheDragonExport.Preview(disc, level, edits.OfLevel(level.Index), sources);
            var (tasks, lying) = YearOfTheDragonTasks.Eggs(level, main, before.Entry);
            var chosen = YearOfTheDragonTasks.Choose(disc, level, main, before, seed + level.Index, YearOfTheDragonTerrainCompiler.FallHeight(disc.Executable(), level));
            Console.WriteLine($"{level.Index} {level.Name}: eggs of old tasks [{string.Join(",", tasks)}], lying [{string.Join(",", lying)}]; {chosen.Count} chosen in {watch.ElapsedMilliseconds} ms");
            foreach (var (task, id) in chosen)
            {
                YearOfTheDragonTasks.Give(main, task);
                var cast = YearOfTheDragonTasks.Cast(disc, level, main.NewGround.Tasks);
                string words = $"  {id}: {cast.First(c => c.Task == task).Name} ({task.Position.X:F0},{task.Position.Y:F0},{task.Position.Z:F0} facing {task.Heading}) {YearOfTheDragonTasks.Words(task, cast)}, words {task.Words}";
                try
                {
                    var with = YearOfTheDragonExport.Preview(disc, level, edits.OfLevel(level.Index), sources);
                    Console.WriteLine($"{words}; memory {before.MemoryRoom - before.MemoryGrowth:N0} -> {with.MemoryRoom - with.MemoryGrowth:N0}");
                }
                catch (InvalidDataException e) { YearOfTheDragonTasks.TakeBack(main, task); Console.WriteLine($"{words}; TAKEN BACK: {e.Message}"); }
            }
            foreach (var c in YearOfTheDragonTasks.Cast(disc, level, main.NewGround.Tasks).Where(c => c.Part > 0)) Console.WriteLine($"    {c.Name} at {c.Position.X:F0},{c.Position.Y:F0},{c.Position.Z:F0} facing {c.Heading}");
        }
        edits.Write(output + ".json");
        var built = YearOfTheDragonExport.Build(yotd, edits, output, sources);
        Console.WriteLine($"TASKS_LAB_OK built {built.BinPath}");
        return 0;
    }
}
