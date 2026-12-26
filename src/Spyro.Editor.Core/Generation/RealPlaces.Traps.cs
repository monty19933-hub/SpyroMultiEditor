using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Generation;

/// <summary>Finds where Spyro can step or hop off the ground he walks on and never comes back: he falls, slides down what is steep, and
/// where he comes to rest nothing he can walk or jump to leads to the rest of the level. (A place's side wall that stood over a chasm in
/// its own level ran on down behind the hill made round it, and left a trench 400 deep beside a ramp.)</summary>
internal static class PlaceTraps
{
    /// <param name="Lip">Where he leaves the ground.</param>
    /// <param name="Bed">Where he comes to rest.</param>
    /// <param name="Room">How much ground he can walk on from there (points about 32 apart, 3000 at most): a few in a trench, many where
    /// he only came down to another part of the level by a way this does not know (a whirlwind, a glide, a door).</param>
    public readonly record struct Trap(Vector3f Lip, Vector3f Bed, int Room)
    {
        /// <summary>What he falls on first, straight below where he left the ground.</summary>
        public Vector3f Over { get; init; }
    }

    /// <summary>How high he jumps (a little under what was measured), and the fall from which he does not simply hop back.</summary>
    private const double Jump = 76, Fall = 84;

    /// <summary>Tests only: only ground right where he lands counts.</summary>
    [ThreadStatic] internal static bool RuleOff;

    public static List<Trap> Find(IReadOnlyList<CutFace> faces, Vector3f start)
    {
        var traps = new List<Trap>(); var solid = faces.Where(f => f.Solid).ToList(); if (solid.Count == 0) return traps;
        var find = new PlaceFinder(new() { Game = SceneryGame.SpyroTheDragon, Level = "", Name = "", Index = 0, Entry = 0, Faces = solid, UpSign = 1, Usable = _ => true, Pixels = _ => null }, rooms: false, floors: false);
        find.Floors(); var on = find.Walk(n => SceneryCutter.Up(solid[find.Nodes[n].Face].Corners, solid[find.Nodes[n].Face].FrontReversed) < PlaceWalk.WalkUp);
        int from = -1; double best = 300;
        for (int n = 0; n < on.Length; n++) if (on[n] != null) { var p = find.Pos(n); double d = Math.Abs(p.X - start.X) + Math.Abs(p.Y - start.Y) + Math.Abs(p.Z - start.Z); if (d < best) { best = d; from = n; } }
        if (from < 0) return traps;
        var there = new bool[on.Length]; there[from] = true; var queue = new Queue<int>([from]);
        while (queue.TryDequeue(out int q)) foreach (int m in on[q]!) if (!there[m]) { there[m] = true; queue.Enqueue(m); }
        // Points Spyro stands on, by where they are.
        const int G = 128; var by = new Dictionary<(int, int), List<int>>(); static (int, int) Key(double x, double y) => ((int)Math.Floor(x / G), (int)Math.Floor(y / G));
        for (int n = 0; n < on.Length; n++) if (on[n] != null) { var p = find.Pos(n); var k = Key(p.X, p.Y); if (!by.TryGetValue(k, out var l)) by[k] = l = []; l.Add(n); }
        IEnumerable<int> Around(double x, double y, double within)
        {
            var (i0, j0) = Key(x - within, y - within); var (i1, j1) = Key(x + within, y + within);
            for (int i = i0; i <= i1; i++) for (int j = j0; j <= j1; j++) foreach (int n in by.GetValueOrDefault((i, j)) ?? []) { var p = find.Pos(n); if ((p.X - x) * (p.X - x) + (p.Y - y) * (p.Y - y) <= within * within) yield return n; }
        }
        var land = new Ground(solid);
        // Whether he comes back from where he rests: by walking, with a hop up at the end of it.
        var known = new Dictionary<(int, int, int), int>();
        // (-1: he does; else how much ground he has.)
        int Back(double x, double y, double z)
        {
            var key = ((int)Math.Floor(x / 24), (int)Math.Floor(y / 24), (int)Math.Floor(z / 24)); if (known.TryGetValue(key, out int k)) return k;
            bool Hop(double hx, double hy, double hz) => Around(hx, hy, 72).Any(n => there[n] && find.Pos(n).Z - hz <= Jump && hz - find.Pos(n).Z < 400);
            bool yes = Hop(x, y, z); var seen = new HashSet<int>(); var walk = new Queue<int>();
            // (He comes down at the foot of a wall, where the points he walks on keep clear of it: he walks out to them over open ground.)
            bool Open(double tx, double ty)
            {
                double dx = tx - x, dy = ty - y, far = Math.Sqrt(dx * dx + dy * dy), h = z; int steps = (int)Math.Ceiling(far / 12);
                if (land.Wall(x, y, z + 30, dx, dy) || land.Wall(x, y, z + 60, dx, dy)) return false;
                for (int k = 1; k <= steps; k++) { if (land.Under(x + dx * k / steps, y + dy * k / steps, h + 24) is not { } g || g < h - 40) return false; h = g; }
                return true;
            }
            if (!yes) foreach (int n in Around(x, y, RuleOff ? 40 : 128)) { var p = find.Pos(n); if (Math.Abs(p.Z - z) < 40 && ((p.X - x) * (p.X - x) + (p.Y - y) * (p.Y - y) < 1600 || Open(p.X, p.Y)) && seen.Add(n)) walk.Enqueue(n); }
            while (!yes && seen.Count < 3000 && walk.TryDequeue(out int n))
            {
                var p = find.Pos(n); if (there[n] || Hop(p.X, p.Y, p.Z)) { yes = true; break; }
                foreach (int m in on[n]!) if (seen.Add(m)) walk.Enqueue(m);
            }
            // (Ground as wide as that is a part of the level by itself: its own checks judge it.)
            return known[key] = yes || seen.Count >= 3000 ? -1 : seen.Count;
        }
        for (int n = 0; n < on.Length; n++)
        {
            if (!there[n]) continue; var p = find.Pos(n);
            for (int k = 0; k < 8; k++)
            {
                double dx = 52 * Math.Cos(k * Math.PI / 4), dy = 52 * Math.Sin(k * Math.PI / 4), x = p.X + dx, y = p.Y + dy;
                if (land.Under(x, y, p.Z + 100) is not { } z || p.Z - z < Fall) continue;
                bool step = !land.Wall(p.X, p.Y, p.Z + 30, dx, dy) && !land.Wall(p.X, p.Y, p.Z + 70, dx, dy);
                if (!step && (land.Wall(p.X, p.Y, p.Z + 95, dx, dy) || land.Wall(p.X, p.Y, p.Z + 140, dx, dy))) continue;
                // Down what is steep, to where nothing beside him is lower.
                var over = new Vector3f((float)x, (float)y, (float)z);
                for (int slide = 0; slide < 160; slide++)
                {
                    double low = z - 16 * 0.36, lx = 0, ly = 0;
                    for (int q = 0; q < 12; q++)
                    {
                        double qx = 16 * Math.Cos(q * Math.PI / 6), qy = 16 * Math.Sin(q * Math.PI / 6);
                        if (land.Under(x + qx, y + qy, z + 30) is { } h && h < low && !land.Wall(x, y, z + 32, qx, qy)) { low = h; lx = qx; ly = qy; }
                    }
                    if (lx == 0 && ly == 0) break; x += lx; y += ly; z = low;
                }
                if (Back(x, y, z) is >= 0 and int room) traps.Add(new(new((float)p.X, (float)p.Y, (float)p.Z), new((float)x, (float)y, (float)z), room) { Over = over });
            }
        }
        return traps;
    }

    /// <summary>The traps, those with a lip within 160 of another's being one: the most ways in first.</summary>
    public static List<(Trap At, int Ways)> Spots(List<Trap> traps)
    {
        var told = new List<(Trap At, int Ways)>();
        foreach (var q in traps)
        {
            int k = told.FindIndex(t => Math.Abs(t.At.Lip.X - q.Lip.X) + Math.Abs(t.At.Lip.Y - q.Lip.Y) < 160);
            if (k < 0) told.Add((q, 1)); else told[k] = (told[k].At, told[k].Ways + 1);
        }
        return [.. told.OrderByDescending(t => t.Ways)];
    }

    /// <summary>Lays ground over the small pits by the places that Spyro would never leave, between the corners of the ground round them:
    /// where two lands and a place's wall meet, a corner between them stayed open, with a steep face under it (80 wide and 290 deep in a
    /// Dark Passage of temple terraces). A pit wider than 200 or so is a part of the level and left as it is.</summary>
    /// <returns>How many pieces were laid.</returns>
    public static int Lid(List<TerrainPiece> pieces, Vector3f start, Func<int, double, double, double> light, Func<double, double, bool> beside)
    {
        int laid = 0;
        for (int round = 0; round < 4; round++)
        {
            var solid = pieces.Where(p => p.Collides && p.Kind == null).Select(p => new CutFace(p.Corners, 0, [], p.TwoSided, p.FrontReversed, true)).ToList();
            var traps = Find(solid, start).Where(t => beside(t.Lip.X, t.Lip.Y)).ToList(); if (traps.Count == 0) break;
            var land = new Ground(solid); var shut = new List<List<Vector3f>>(); int before = laid;
            foreach (var trap in traps)
            {
                if (shut.Any(s => PlaceGaps.Away([.. s], trap.Over.X, trap.Over.Y) < 8) || Cover(land, solid, trap) is not { } lid) continue;
                shut.Add(lid); var (role, layer) = PlaceGaps.Like(pieces, lid.Average(v => v.X), lid.Average(v => v.Y), lid.Average(v => v.Z));
                for (int k = 1; k + 1 < lid.Count; k++)
                {
                    bool four = k + 2 < lid.Count && lid.Max(v => v.Z) - lid.Min(v => v.Z) < 2;
                    Vector3f[] c = four ? [lid[0], lid[k], lid[k + 1], lid[k + 2]] : [lid[0], lid[k], lid[k + 1]]; if (four) k++;
                    if (TerrainMesher.Clean(c, role, [.. c.Select(v => light(layer, v.X, v.Y))], null, layer, false) is { } piece) { pieces.Add(piece with { Natural = role == SurfaceRole.Ground, Patch = true }); laid++; }
                }
            }
            if (laid == before) break;
        }
        return laid;
    }

    /// <summary>The edge of ground that shuts a pit, counter-clockwise from above (null: it is no small, closed one).</summary>
    private static List<Vector3f>? Cover(Ground land, List<CutFace> solid, Trap trap)
    {
        const int S = 6, Most = 1100; double z = trap.Lip.Z;
        bool Open(int i, int j) => land.Under(i * S, j * S, z + 20) is not { } h || h < z - 20;
        var first = ((int)Math.Round(trap.Over.X / S), (int)Math.Round(trap.Over.Y / S)); if (!Open(first.Item1, first.Item2)) return null;
        var pit = new HashSet<(int I, int J)> { first }; var on = new Queue<(int I, int J)>([first]);
        while (on.TryDequeue(out var c))
            foreach (var (x, y) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                var next = (c.I + x, c.J + y); if (pit.Contains(next) || !Open(next.Item1, next.Item2)) continue;
                if (land.Wall(c.I * S, c.J * S, z + 10, x * S, y * S) || land.Wall(c.I * S, c.J * S, z - 10, x * S, y * S)) continue;
                pit.Add(next); on.Enqueue(next); if (pit.Count > Most) return null;
            }
        // Between the corners of the ground round it, so that they meet; where there are none, to the pit's own edge, a little lower.
        // (A steep face that goes down into it says where it ends in a sharp corner, where it is not deep yet.)
        double l = pit.Min(p => p.I) * S - 48, r = pit.Max(p => p.I) * S + 48, b = pit.Min(p => p.J) * S - 48, t = pit.Max(p => p.J) * S + 48;
        var corners = solid.SelectMany(f => f.Corners.Select(v => (At: v, Near: f.Corners.Min(q => q.Z) < z - 20 ? 48 : 14))).Where(v => Math.Abs(v.At.Z - z) < 24 && v.At.X > l && v.At.X < r && v.At.Y > b && v.At.Y < t).Distinct()
            .Where(v => pit.Any(p => Math.Abs(p.I * S - v.At.X) <= v.Near && Math.Abs(p.J * S - v.At.Y) <= v.Near)).Select(v => v.At).Distinct().ToList();
        var edge = Hull(corners);
        if (edge.Count < 3 || pit.Any(p => PlaceGaps.Away([.. edge], p.I * S, p.J * S) > 5))
            edge = Hull([.. corners, .. pit.SelectMany(p => new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) }.Select(q => new Vector3f(p.I * S + q.Item1 * 5, p.J * S + q.Item2 * 5, (float)Math.Round(z - 2))))]);
        // (One that winds round a corner would lie over the ground beside it.)
        return edge.Count >= 3 && SceneryCutter.Area([.. edge]) < 1.4 * pit.Count * S * S + 900 ? edge : null;
    }

    private static List<Vector3f> Hull(List<Vector3f> points)
    {
        var all = points.OrderBy(v => v.X).ThenBy(v => v.Y).ThenByDescending(v => v.Z).DistinctBy(v => (v.X, v.Y)).ToList(); if (all.Count < 3) return all;
        static double Turn(Vector3f a, Vector3f b, Vector3f c) => (b.X - a.X) * (double)(c.Y - a.Y) - (b.Y - a.Y) * (double)(c.X - a.X);
        List<Vector3f> Half(IEnumerable<Vector3f> run)
        {
            var side = new List<Vector3f>();
            foreach (var v in run) { while (side.Count > 1 && Turn(side[^2], side[^1], v) <= 1) side.RemoveAt(side.Count - 1); side.Add(v); }
            side.RemoveAt(side.Count - 1); return side;
        }
        return [.. Half(all), .. Half(Enumerable.Reverse(all))];
    }

    /// <summary>The traps by the places of a finished level (<see cref="Spots"/>).</summary>
    public static List<(Trap At, int Ways)> Beside(List<TerrainPiece> pieces, TerrainPlan plan, Vector3f start) =>
        Spots([.. Find([.. pieces.Where(p => p.Collides && p.Kind == null).Select(p => new CutFace(p.Corners, 0, [], p.TwoSided, p.FrontReversed, true))], start).Where(t => plan.Zones.Any(z => z.Place != null && z.Place.Sdf(t.Lip.X, t.Lip.Y) < 260))]);

    /// <summary>What is solid, by where it is.</summary>
    internal sealed class Ground
    {
        private const int G = 128; private readonly Dictionary<(int, int), List<(Vector3f A, Vector3f B, Vector3f C)>> _cells = [];
        public Ground(IEnumerable<CutFace> solid)
        {
            foreach (var f in solid) for (int t = 2; t < f.Corners.Length; t++)
            {
                var (a, b, c) = (f.Corners[0], f.Corners[t - 1], f.Corners[t]);
                for (int i = (int)Math.Floor(Math.Min(a.X, Math.Min(b.X, c.X)) / G); i <= (int)Math.Floor(Math.Max(a.X, Math.Max(b.X, c.X)) / G); i++)
                    for (int j = (int)Math.Floor(Math.Min(a.Y, Math.Min(b.Y, c.Y)) / G); j <= (int)Math.Floor(Math.Max(a.Y, Math.Max(b.Y, c.Y)) / G); j++)
                    { if (!_cells.TryGetValue((i, j), out var l)) _cells[(i, j)] = l = []; l.Add((a, b, c)); }
            }
        }
        private List<(Vector3f A, Vector3f B, Vector3f C)> Of(double x, double y) => _cells.GetValueOrDefault(((int)Math.Floor(x / G), (int)Math.Floor(y / G))) ?? [];
        /// <summary>The highest of it at a point under a height.</summary>
        public double? Under(double x, double y, double z)
        {
            double best = double.MinValue;
            foreach (var (a, b, c) in Of(x, y))
            {
                double det = (b.X - a.X) * (double)(c.Y - a.Y) - (b.Y - a.Y) * (double)(c.X - a.X); if (Math.Abs(det) < 1e-6) continue;
                double u = ((x - a.X) * (c.Y - a.Y) - (y - a.Y) * (c.X - a.X)) / det, v = ((b.X - a.X) * (y - a.Y) - (b.Y - a.Y) * (x - a.X)) / det;
                if (u < -0.001 || v < -0.001 || u + v > 1.001) continue;
                double h = a.Z + u * (b.Z - a.Z) + v * (c.Z - a.Z); if (h <= z && h > best) best = h;
            }
            return best == double.MinValue ? null : best;
        }
        public bool Wall(double x, double y, double z, double dx, double dy)
        {
            foreach (var (a, b, c) in Of(x, y)) if (PlacePits.Hits(a, b, c, x, y, z, dx, dy, 0)) return true;
            foreach (var (a, b, c) in Of(x + dx, y + dy)) if (PlacePits.Hits(a, b, c, x, y, z, dx, dy, 0)) return true;
            return false;
        }
        /// <summary>How far a level line runs from a point until it meets something (null: farther than <paramref name="far"/>).</summary>
        public double? Reach(double x, double y, double z, double dx, double dy, double far)
        {
            double len = Math.Sqrt(dx * dx + dy * dy); dx /= len; dy /= len;
            for (double d = 0; d < far; d += 4) if (Wall(x + dx * d, y + dy * d, z, dx * 4, dy * 4)) return d + 2;
            return null;
        }
    }
}
