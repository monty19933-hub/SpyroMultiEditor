using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Primitives;

static partial class PlacesLab
{
    /// <summary><c>--places-traps &lt;scene.json&gt;...</c>: where Spyro can fall in a finished level and not come back (<see cref="PlaceTraps"/>).</summary>
    public static int Traps(string[] a)
    {
        foreach (string file in a[1..])
        {
            var scene = SceneDocument.Read(file); var clock = System.Diagnostics.Stopwatch.StartNew();
            var faces = scene.Surfaces.Where(s => s.Vertices.Length >= 3 && !s.NoCollision && s.Kind == null).Select(s => new CutFace(s.Vertices, 0, [], s.TwoSided, s.FrontReversed, true)).ToList();
            var traps = PlaceTraps.Find(faces, scene.Spawn); var spots = PlaceTraps.Spots(traps);
            Console.WriteLine($"{Path.GetFileName(file)}: {scene.Name}, {traps.Count} ways into {spots.Count} traps, {clock.Elapsed.TotalSeconds:0.0} s");
            foreach (var (t, ways) in spots.Take(12)) Console.WriteLine($"   {ways,3} ways: from {t.Lip.X:0},{t.Lip.Y:0},{t.Lip.Z:0} down to {t.Bed.X:0},{t.Bed.Y:0},{t.Bed.Z:0}, room {t.Room}");
        }
        return 0;
    }
}
