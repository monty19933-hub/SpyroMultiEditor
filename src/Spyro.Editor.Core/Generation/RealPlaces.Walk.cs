using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Generation;

/// <summary>Walks a made level's finished ground, the games' own places in it as they stand, with what Spyro can do (up slopes of
/// about 22 degrees, ledges he jumps): the floor check of the plan does not see the places' own floors and the joins to them.</summary>
internal static class PlaceWalk
{
    /// <summary>The steepest floor Spyro walks up (<see cref="SceneryCutter.Up"/>): a little over his 22 degrees, as one coarse
    /// triangle of a gentle way may be.</summary>
    public const double WalkUp = 0.915;

    /// <summary>Which places and ways Spyro does not walk to from the start and back; none is what a level needs.</summary>
    /// <remarks>Walked twice, over points half a step apart: a strip only one of them finds is no way.</remarks>
    public static List<string> Blocked(PlannedLevel level, TerrainMesher mesh) => Blocked(level, mesh, 0) is { Count: > 0 } blocked ? blocked : Blocked(level, mesh, (float)PlaceFinder.Cell / 2);

    /// <summary>How many spots there are Spyro can step or hop to from where he walks with nothing under him (<see cref="PlacePits"/>).</summary>
    public static int Pits(PlannedLevel level, TerrainMesher mesh)
    {
        var faces = new List<CutFace>();
        foreach (var p in mesh.Pieces.Concat(level.Plan.Zones.Where(z => z.Place != null).SelectMany(z => z.Place!.Pieces(z.Id)))) if (p.Collides && p.Kind == null) faces.Add(new(p.Corners, 0, [], p.TwoSided, p.FrontReversed, true));
        return PlacePits.Spots(PlacePits.Find(faces, new((float)level.Start.X, (float)level.Start.Y, (float)level.Plan.Height(level.StartZone, level.Start.X, level.Start.Y)), out _)).Count;
    }

    private static List<string> Blocked(PlannedLevel level, TerrainMesher mesh, float aside)
    {
        var faces = new List<CutFace>();
        void Add(TerrainPiece p) { if (p.Collides && p.Kind == null) faces.Add(new(p.Corners, 0, [], p.TwoSided, p.FrontReversed, true)); }
        foreach (var p in mesh.Pieces) Add(p);
        foreach (var z in level.Plan.Zones) if (z.Place != null) foreach (var p in z.Place.Pieces(z.Id)) Add(p);
        var find = new PlaceFinder(new() { Game = SceneryGame.SpyroTheDragon, Level = "", Name = "", Index = 0, Entry = 0, Faces = faces, UpSign = 1, Usable = _ => true, Pixels = _ => null }, rooms: false, floors: false);
        find.X0 += aside; find.Y0 += aside; find.Floors();
        var on = find.Walk(n => SceneryCutter.Up(faces[find.Nodes[n].Face].Corners, faces[find.Nodes[n].Face].FrontReversed) < WalkUp);
        // (The nearest floor with room to stand.)
        int Near(double x, double y, double z)
        {
            int best = -1; double d = 200;
            for (int n = 0; n < on.Length; n++)
            {
                if (on[n] == null) continue;
                var p = find.Pos(n);
                double e = Math.Abs(p.X - x) + Math.Abs(p.Y - y) + 2 * Math.Abs(p.Z - z);
                if (e < d) { d = e; best = n; }
            }
            return best;
        }
        int start = Near(level.Start.X, level.Start.Y, level.Plan.Height(level.StartZone, level.Start.X, level.Start.Y));
        if (start < 0) return ["the start"];
        var from = new List<int>?[on.Length];
        for (int n = 0; n < on.Length; n++) if (on[n] != null) from[n] = [];
        for (int n = 0; n < on.Length; n++) if (on[n] is { } l) foreach (int m in l) from[m]!.Add(n);
        bool[] Flood(List<int>?[] next)
        {
            var seen = new bool[on.Length]; var queue = new Queue<int>(); seen[start] = true; queue.Enqueue(start);
            while (queue.TryDequeue(out int n)) foreach (int m in next[n]!) if (!seen[m]) { seen[m] = true; queue.Enqueue(m); }
            return seen;
        }
        var there = Flood(on); var home = Flood(from);
        var blocked = new List<string>();
        void Stop(string name, double x, double y, double z)
        {
            int n = Near(x, y, z);
            if (n >= 0 && there[n] && home[n]) return;
            blocked.Add($"{name} at {x:0},{y:0},{z:0} ({(n < 0 ? "no floor" : there[n] ? "no way back" : "not reached")})");
            if (n < 0 || Environment.GetEnvironmentVariable("SPYRO_RANDOM_LEVEL_DEBUG") != "places") return;
            // (Lab: where the walk there ends: along the way over single points of floor with the fewest it cannot take.)
            var ok = there[n] ? home : there;
            var far = new Dictionary<int, double> { [n] = 0 }; var back = new Dictionary<int, int>(); var queue = new PriorityQueue<int, double>(); queue.Enqueue(n, 0); int hit = -1;
            while (hit < 0 && queue.TryDequeue(out int q, out double d))
                foreach (int m in find.Near[q])
                {
                    double e = d + 0.001 + (on[q] == null || !on[q]!.Contains(m) || on[m]?.Contains(q) != true ? 1 : 0);
                    if (ok[m]) { back[m] = q; hit = m; break; }
                    if (!far.TryGetValue(m, out double o) || e < o) { far[m] = e; back[m] = q; queue.Enqueue(m, e); }
                }
            if (hit < 0) { Console.Error.WriteLine($"  stops: {name} shut off"); return; }
            var line = new List<int> { hit }; while (line[^1] != n) line.Add(back[line[^1]]);
            var bad = Enumerable.Range(1, line.Count - 1).Where(k => on[line[k]] == null || on[line[k - 1]]?.Contains(line[k]) != true).Select(k => line[k]).ToList();
            Console.Error.WriteLine($"  stops: {name} " + string.Join(" > ", bad.Take(6).Select(k => { var a = find.Pos(k); return $"{a.X:0},{a.Y:0},{a.Z:0} {(on[k] == null ? "narrow" : "steep")}"; })));
            if (bad.Count > 0 && Environment.GetEnvironmentVariable("PLACES_WALKDUMP") != null)
                for (int j = 5; j >= -5; j--) Console.Error.WriteLine("    " + string.Join(" ", Enumerable.Range(-6, 13).Select(i => { var at = find.At(find.Nodes[bad[0]].I + i, find.Nodes[bad[0]].J + j); return at.Count == 0 ? "   . " : $"{find.Nodes[at[^1]].Z,4:0}{(ok[at[^1]] ? " " : "-")}"; })));
        }
        foreach (var a in level.Areas) if (a.Place != null) Stop(a.Place.Place.Id, a.X, a.Y, a.Z);
        foreach (var l in level.Links.Take(level.Joins.Count(j => j.Way != null) * 2)) { Stop("a way", l.From.X, l.From.Y, l.From.Z); Stop("a way", l.To.X, l.To.Y, l.To.Z); }
        return blocked;
    }
}
