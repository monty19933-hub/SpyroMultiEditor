using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;

/// <summary><c>--rim-walls &lt;scene.json&gt;...</c>: the invisible walls at the outer edge of saved levels, made or not made before
/// (<see cref="RimWalls"/>); with RIM_SAVE the levels are written there with them.</summary>
internal static class RimLab
{
    public static int Run(string[] args)
    {
        foreach (string path in args.Skip(1))
        {
            var scene = System.Text.Json.JsonSerializer.Deserialize<SceneDocument>(File.ReadAllText(path))!; var watch = System.Diagnostics.Stopwatch.StartNew();
            var before = (scene.CollisionFaces ?? []).Select(f => f.Vertices).ToList();
            var walls = RimWalls.Find([.. scene.Surfaces.Where(s => !s.NoCollision).Select(s => (s.Vertices, RimWalls.Harms(s.Kind), RimWalls.IsLoose(s.Group)))], before, scene.Spawn); long ms = watch.ElapsedMilliseconds;
            var again = RimWalls.Last; RimWalls.Matched = []; RimWalls.Unmatched = []; RimWalls.Find([.. scene.Surfaces.Where(s => !s.NoCollision).Select(s => (s.Vertices, RimWalls.Harms(s.Kind), RimWalls.IsLoose(s.Group)))], [.. before, .. walls.Select(w => w.Vertices)], scene.Spawn);
            Console.WriteLine($"RIM {Path.GetFileName(path),-34} {scene.Name,-18} walls {walls.Count,4} over {again.Length,6:0}; ways out {again.Ways,5}, by no edge {again.Unmatched,3}; by a walk {walls.Count(w => w.Edge == 1)}, a jump {walls.Count(w => w.Edge == 2)}, a glide {walls.Count(w => w.Edge == 3)}; squares reached {again.Reached,6}; {ms} ms; with them: ways out {RimWalls.Last.Ways}, by no edge {RimWalls.Last.Unmatched}" +
                (Environment.GetEnvironmentVariable("RIM_SHOW") != null ? "; " + Spots("by an edge", RimWalls.Matched) + Spots("by none", RimWalls.Unmatched) : ""));
            if (Environment.GetEnvironmentVariable("RIM_SAVE") is { } folder)
                File.WriteAllText(Path.Combine(folder, Path.GetFileName(path)), System.Text.Json.JsonSerializer.Serialize(scene with { CollisionFaces = before.Count + walls.Count == 0 ? null : [.. scene.CollisionFaces ?? [], .. walls] }));
        }
        return 0;
        static string Spots(string what, List<Spyro.Editor.Core.Primitives.Vector3f> at) => at.Count == 0 ? "" : $" {what}: " + string.Join(" ", at.Where((_, k) => k % Math.Max(1, at.Count / 8) == 0).Select(p => $"{p.X:0},{p.Y:0},{p.Z:0}"));
    }
}
