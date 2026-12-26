using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Spyro2;

/// <summary>The platforms homeworlds' doorways stand on (<see cref="DoorCourt"/>): nearly every doorway has one, sewn to the ground
/// round it, reached from the start with a way back, and with no unseen wall about it (they had one until 2026-12-25: it was taken for
/// a piece of scenery over a hole); and the places Spyro comes back out onto are ones he can walk on from.</summary>
internal static class DoorCourtCases
{
    internal static void Run(LevelCatalog catalog, Action<bool, string> check)
    {
        check(!RimWalls.IsLoose(DoorCourt.GroupName + "12") && !RimWalls.IsLoose("bridge 3") && !RimWalls.IsLoose(null) && RimWalls.IsLoose("doorway arch 2") && RimWalls.IsLoose("tree 4"),
            "doorway platforms: ground to the walls at a level's edge, as bridges are; arches and trees are not");
        int doorways = 0, platforms = 0, cut = 0; List<string> open = [], walled = [], far = [];
        foreach (var (style, seed) in new[] { (LevelStyle.Valley, 8200L), (LevelStyle.Castle, 8201L), (LevelStyle.Canyon, 8202L), (LevelStyle.Caverns, 8203L) })
        {
            var made = RandomLevelGenerator.Generate(new RandomLevelOptions { Seed = seed, Style = style, Size = LevelSize.Medium, Theme = "artisans", Doorways = 7, ForGame = SceneryGame.Spyro2, HostLevel = "Summer Forest" }, catalog, compile: false);
            var scene = made.Scene; string where = $"{style} {seed}";
            var edges = new Dictionary<((int, int, int), (int, int, int)), int>();
            static (int, int, int) Key(Vector3f v) => ((int)MathF.Round(v.X), (int)MathF.Round(v.Y), (int)MathF.Round(v.Z));
            static ((int, int, int), (int, int, int)) Edge(Vector3f a, Vector3f b) { var (p, q) = (Key(a), Key(b)); return p.CompareTo(q) < 0 ? (p, q) : (q, p); }
            foreach (var f in scene.Surfaces.Where(f => !f.NoCollision))
                for (int k = 0; k < f.Vertices.Length; k++) { var e = Edge(f.Vertices[k], f.Vertices[(k + 1) % f.Vertices.Length]); edges[e] = edges.GetValueOrDefault(e) + 1; }
            var floor = ScenePieces.Floor(scene); var survey = floor.Survey(scene.Spawn, requireReturn: true);
            var groups = scene.Surfaces.Where(f => f.Group?.StartsWith(DoorCourt.GroupName, StringComparison.Ordinal) == true).GroupBy(f => f.Group!).ToList();
            platforms += groups.Count; doorways += made.Doorways.Count;
            foreach (var g in groups)
            {
                var corners = g.SelectMany(f => f.Vertices).ToList();
                float x = corners.Average(v => v.X), y = corners.Average(v => v.Y), top = corners.Max(v => v.Z), reach = corners.Max(v => MathF.Sqrt((v.X - x) * (v.X - x) + (v.Y - y) * (v.Y - y)));
                int loose = g.SelectMany(f => Enumerable.Range(0, f.Vertices.Length).Select(k => Edge(f.Vertices[k], f.Vertices[(k + 1) % f.Vertices.Length]))).Count(e => edges[e] == 1);
                if (loose > 0) open.Add($"{where} {g.Key}: {loose}");
                if ((scene.CollisionFaces ?? []).Any(w => w.Vertices.All(v => MathF.Abs(v.X - x) < reach * 0.8f && MathF.Abs(v.Y - y) < reach * 0.8f))) walled.Add($"{where} {g.Key}");
                if (made.Doorways.FirstOrDefault(d => MathF.Abs(d.Position.X - x) < 60 && MathF.Abs(d.Position.Y - y) < 60 && MathF.Abs(d.Position.Z - top) < 4) is not { } door) { cut++; continue; }
                var (fx, fy) = DoorwayShapes.Facing(door.Heading); // (into the doorway)
                foreach (float out_ in new[] { 60f, 330f })
                    if (floor.Under(new(door.Position.X - out_ * (float)fx, door.Position.Y - out_ * (float)fy, door.Position.Z + 8), 16, 96) is not { } cell || !survey.Reached(cell)) far.Add($"{where} {g.Key} at {out_:0}");
            }
        }
        check(platforms >= 0.8 * doorways && cut == 0, $"doorway platforms: nearly every doorway stands on one ({platforms} of {doorways}; {cut} with no doorway on them)");
        check(open.Count == 0, $"doorway platforms: no crack between one and the ground round it ({string.Join("; ", open)})");
        check(walled.Count == 0, $"doorway platforms: no unseen wall about one ({string.Join("; ", walled)})");
        check(far.Count == 0, $"doorway platforms: Spyro walks up to the doorway and back ({string.Join("; ", far)})");

        // Where Spyro comes back out: the game's own place, else straight in front, else a little farther or aside.
        var front = new Vector3f(170, 0, 24); List<Vector3f> asked = [];
        check(Spyro2Homeworlds.Reached(new(200, 30, 24), front, 0, _ => true) is ({ X: 200, Y: 30 }, true), "doorway returns: the game's own place where he can walk on from it");
        check(Spyro2Homeworlds.Reached(new(200, 30, 24), front, 0, p => { asked.Add(p); return p.X > 230 && MathF.Abs(p.Y) < 1; }) is ({ X: 250 } at, false) && MathF.Abs(at.Y) < 0.01f && asked[0].X == 200 && asked[1] == front, "doorway returns: else straight out in front, no farther than it has to be");
        check(Spyro2Homeworlds.Reached(new(200, 30, 24), front, Math.PI / 2, p => p.Y > 30 && p.X < 120) is ({ } side, false) && side.X < 120 && Spyro2Homeworlds.Reached(front, front, 0, _ => false) is null, "doorway returns: else a little to one side; nowhere to stand is said");
    }
}
