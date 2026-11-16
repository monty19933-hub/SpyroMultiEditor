using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;

namespace Spyro.Editor.Spyro2ScatterSmoke;

/// <summary>Manual commands on the user's disc (never in the gate).</summary>
internal static class Commands
{
    /// <summary>--arrange SPYRO2.bin LEVEL EDITS-IN|- EDITS-OUT SEED [keep=0.3] [enemies=arrange|keep|takeout] [fodder=...] [start-only]:
    /// Random objects on the level as the edits leave it; writes the edits, a map beside them and the checks' verdict.</summary>
    public static async Task<int> Arrange(string discPath, string levelName, string editsIn, string editsOut, long seed, string[] flags)
    {
        var disc = new Spyro2Disc(discPath);
        var level = Spyro2Levels.Find(levelName);
        editsOut = Path.GetFullPath(editsOut);
        var all = editsIn == "-" ? new Spyro2Edits() : Spyro2Edits.Read(editsIn);
        var edits = all.For(level);
        var options = new Spyro2ScatterOptions { Seed = seed };
        foreach (string f in flags)
        {
            string[] kv = f.Split('=');
            options = kv[0] switch
            {
                "keep" => options with { KeepTreasure = double.Parse(kv[1]) },
                "enemies" => options with { Enemies = Enum.Parse<Spyro2ScatterCreatures>(kv[1], true) },
                "fodder" => options with { Fodder = Enum.Parse<Spyro2ScatterCreatures>(kv[1], true) },
                "start-only" => options with { FromStartOnly = true },
                _ => throw new ArgumentException("unknown flag " + f),
            };
        }
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var result = Spyro2Scatter.Arrange(disc, level, edits, options);
        Console.WriteLine($"arranged in {watch.ElapsedMilliseconds} ms");
        foreach (var w in result.Words) Console.WriteLine("  " + w);
        result.ApplyTo(edits);
        all.Write(editsOut);
        var (data, write) = Spyro2Export.Preview(disc, level, edits);
        Console.WriteLine($"gems {write.Gems} of {write.ReleaseGems}; memory +{write.MemoryGrowth} of {write.MemoryRoom}");
        var survey = Spyro2ScatterFloor.From(data).Survey(data.Start);
        var placed = result.Placed.Select(p => p.Index).ToHashSet();
        await Spyro2ScatterMap.WriteAsync(Path.ChangeExtension(editsOut, ".map.png"), survey,
            data.Objects.Where(o => !o.Removed && o.Position.Z > 0).Select(o => (o.Position, Spyro2Classes.Colour(o), placed.Contains(o.Index) ? 2 : 1)));
        // Where each placed object went (for the emulator): index class x y z heading value kind-of-place group, and how far
        // a creature's own places (home, path) reach from it (editor units).
        var places = Spyro2ScatterPlaces.Of(level, Spyro2Levels.ReadEntry(disc, level));
        var release = Spyro2LevelData.Read(disc, level);
        float Reach(int i)
        {
            if (!places.TryGetValue(i, out var list)) return 0;
            var h = release.Objects[i].WorldPosition;
            return list.Max(q => MathF.Sqrt((q.X - h.X) * (float)(q.X - h.X) + (q.Y - h.Y) * (float)(q.Y - h.Y))) / 16;
        }
        File.WriteAllLines(Path.ChangeExtension(editsOut, ".placed.txt"), result.Placed.Select(p => $"{p.Index} {p.Class} {p.Position.X:0.##} {p.Position.Y:0.##} {p.Position.Z:0.##} {p.Heading} {p.GemValue?.ToString() ?? "-"} {p.At} {p.Group} {Reach(p.Index):0}"));
        File.WriteAllLines(Path.ChangeExtension(editsOut, ".words.txt"), result.Words);
        var problems = Spyro2Export.Check(disc, all);
        foreach (var p in problems) Console.WriteLine("PROBLEM: " + p);
        Console.WriteLine(problems.Count == 0 ? "ARRANGE_OK" : "ARRANGE_PROBLEMS");
        return problems.Count == 0 ? 0 : 1;
    }

    /// <summary>--build SPYRO2.bin EDITS OUT.bin: a playable image with the edits (for the emulator).</summary>
    public static int Build(string discPath, string editsPath, string outBin)
    {
        var result = Spyro2Export.Build(discPath, Spyro2Edits.Read(editsPath), outBin);
        foreach (var l in result.Levels)
            Console.WriteLine($"{l.Level.Name}: {l.PlacedObjects} placed, {l.AddedObjects} added, {l.RemovedObjects} removed, gems {l.Gems}/{l.ReleaseGems}, memory +{l.MemoryGrowth} of {l.MemoryRoom}");
        Console.WriteLine($"wrote {result.BinPath} ({result.SectorsWritten} sectors)");
        return 0;
    }
}
