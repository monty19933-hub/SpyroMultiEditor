using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Generation;

/// <summary>Ground where the sky would show through the ground of a finished level: looked for from where Spyro walks, laid at the
/// height of the floor he walks on beside it and in that floor's own texture. (Not of any face beside it: pieces took their height
/// from the tops of walls and from each other, and climbed up steps and over a wall as squares in the air.)</summary>
internal static class PlaceGaps
{
    private const int Cell = 24, Most = 160;
    /// <summary>Tests only: the rule before, a piece at the height of any face beside it.</summary>
    [ThreadStatic] internal static bool RuleOff;
    /// <summary>The pieces of this thread's last <see cref="Mend"/>, and how many of them climb (<see cref="Climbs"/>).</summary>
    [ThreadStatic] internal static (int Laid, int Climbing) Last;

    /// <returns>How many pieces were laid.</returns>
    /// <param name="beside">Whether a point is near enough to a real place for the gap to be of its joining.</param>
    public static int Mend(List<TerrainPiece> pieces, Vector3f start, Func<int, double, double, double> light, Func<double, double, bool> beside)
    {
        int laid = 0; Last = default; var squares = new List<Vector3f[]>(); bool debug = Environment.GetEnvironmentVariable("SPYRO_RANDOM_LEVEL_DEBUG") == "places";
        var stands = new List<Vector3f>(); var floor = new List<Vector3f>();
        PlacePits.Find(pieces.Where(p => p.Collides && p.Kind == null).Select(p => new CutFace(p.Corners, 0, [], p.TwoSided, p.FrontReversed, true)), start, out _, null, stands, floor);
        var walked = floor.GroupBy(p => ((int)Math.Floor(p.X / Cell), (int)Math.Floor(p.Y / Cell))).ToDictionary(g => g.Key, g => g.Select(p => (double)p.Z).Distinct().ToArray());
        for (int round = 0; round < 6 && laid < Most; round++)
        {
            // What is seen from above in each cell.
            var tops = new Dictionary<(int, int), List<(double Z, int Piece)>>();
            for (int n = 0; n < pieces.Count; n++)
            {
                var p = pieces[n]; if (!p.TwoSided && SceneryCutter.Up(p.Corners, p.FrontReversed) < 0.05) continue;
                for (int t = 2; t < p.Corners.Length; t++) Cells(p.Corners[0], p.Corners[t - 1], p.Corners[t], (i, j, z) => { if (!tops.TryGetValue((i, j), out var l)) tops[(i, j)] = l = []; l.Add((z, n)); });
            }
            bool Has(int i, int j, double z) => tops.TryGetValue((i, j), out var l) && l.Any(t => t.Z < z + 14);
            double? By(int i, int j, double z, double off)
            {
                for (int r = 1; r <= 4; r++)
                {
                    double best = off, at = double.NaN;
                    for (int x = -r; x <= r; x++) for (int y = -r; y <= r; y++)
                        if (Math.Max(Math.Abs(x), Math.Abs(y)) == r && (RuleOff ? tops.TryGetValue((i + x, j + y), out var any) ? [.. any.Select(t => t.Z)] : null : walked.GetValueOrDefault((i + x, j + y))) is { } l) foreach (double tz in l) if (Math.Abs(tz - z) < best) { best = Math.Abs(tz - z); at = tz; }
                    if (!double.IsNaN(at)) return at;
                }
                return null;
            }
            var bare = new Dictionary<(int I, int J), double>();
            foreach (var (eye, fx, fy, far) in PlaceClose.Through([.. pieces.Select(p => (p.Corners, p.TwoSided, p.FrontReversed))], stands))
                for (double d = 20; d < far; d += 8)
                {
                    double x = eye.X + fx.X * d, y = eye.Y + fx.Y * d, z = eye.Z + fy * d;
                    int i = (int)Math.Floor(x / Cell), j = (int)Math.Floor(y / Cell);
                    if (bare.ContainsKey((i, j))) break;
                    if (!beside(x, y) || Has(i, j, z) || By(i, j, z, 12) is not { } h) continue;
                    bare[(i, j)] = Math.Round(h);
                    if (debug) Console.Error.WriteLine($"  seen {x:0},{y:0},{z:0} from {eye.X:0},{eye.Y:0},{eye.Z:0}");
                    break;
                }
            if (bare.Count == 0) break;
            // The rest of each gap: what lies between what was seen of it.
            var on = new Queue<(int I, int J, int Far)>(bare.Keys.Order().Select(k => (k.I, k.J, 0)));
            while (on.TryDequeue(out var c))
            {
                if (c.Far >= 5 || bare.Count > 1200) continue;
                foreach (var (x, y) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    var next = (I: c.I + x, J: c.J + y); double z = bare[(c.I, c.J)];
                    if (bare.ContainsKey(next) || Has(next.I, next.J, z) || !beside((next.I + 0.5) * Cell, (next.J + 0.5) * Cell)) continue;
                    bare[next] = By(next.I, next.J, z, 20) is { } h ? Math.Round(h) : z; on.Enqueue((next.I, next.J, c.Far + 1));
                }
            }
            foreach (var first in bare.Keys.Order().ToList())
            {
                if (laid >= Most) break;
                if (!bare.Remove(first, out double z)) continue;
                var (i, j) = first; int wide = 1, high = 1; double low = z;
                while (wide < 8 && bare.TryGetValue((i + wide, j), out double o) && Math.Abs(o - z) < 9) { low = Math.Min(low, o); bare.Remove((i + wide++, j)); }
                while (high < 8 && Enumerable.Range(0, wide).All(k => bare.TryGetValue((i + k, j + high), out double o) && Math.Abs(o - z) < 9)) { for (int k = 0; k < wide; k++) { low = Math.Min(low, bare[(i + k, j + high)]); bare.Remove((i + k, j + high)); } high++; }
                float l = i * Cell - 10, r = (i + wide) * Cell + 10, b = j * Cell - 10, t = (j + high) * Cell + 10, h = (float)Math.Round(low - 2);
                // (Under every floor it reaches beneath, not a few units over one of them.)
                if (!RuleOff)
                    for (int x = (int)Math.Floor(l / Cell); x <= (int)Math.Floor(r / Cell); x++) for (int y = (int)Math.Floor(b / Cell); y <= (int)Math.Floor(t / Cell); y++)
                        foreach (var top in tops.GetValueOrDefault((x, y)) ?? []) if (top.Z > h - 12 && top.Z < h + 14 && Level(pieces[top.Piece])) h = Math.Min(h, (float)Math.Floor(top.Z - 2));
                Vector3f[] c = [new(l, b, h), new(r, b, h), new(r, t, h), new(l, t, h)];
                if (!RuleOff && Climbs(c, squares, walked)) continue;
                var (role, layer) = Like(pieces, (l + r) / 2, (b + t) / 2, h);
                // Where a wall crosses it: cut along the wall, and only the parts something is open in.
                if (!RuleOff && Crossing(pieces, c) is { Count: > 0 } walls)
                {
                    var open = new List<(double X, double Y)>(); for (int x = i; x < i + wide; x++) for (int y = j; y < j + high; y++) open.Add(((x + 0.5) * Cell, (y + 0.5) * Cell));
                    foreach (var part in Within(c, open, walls))
                        if (TerrainMesher.Clean(part, role, [.. part.Select(v => light(layer, v.X, v.Y))], null, layer, false) is { } cut) { pieces.Add(cut with { Natural = role == SurfaceRole.Ground, Patch = true }); laid++; }
                    squares.Add(c); continue;
                }
                if (TerrainMesher.Clean(c, role, [.. c.Select(v => light(layer, v.X, v.Y))], null, layer, false) is { } piece) { squares.Add(c); pieces.Add(piece with { Natural = role == SurfaceRole.Ground, Patch = true }); laid++; if (Environment.GetEnvironmentVariable("SPYRO_RANDOM_LEVEL_DEBUG") == "places") Console.Error.WriteLine($"gap {round}: {l:0},{b:0},{h:0} {wide}x{high} {role}"); }
            }
        }
        Last = (laid, squares.Select((c, k) => Climbs(c, squares[..k], walked)).Count(on => on));
        return laid;
    }

    private static bool Level(TerrainPiece p) => SceneryCutter.Up(p.Corners, p.FrontReversed) > 0.7;

    /// <summary>Where walls stand in a square of ground: each one's line at the square's height, if it runs through at least half of it.</summary>
    internal static List<(double X, double Y, double Dx, double Dy)> Crossing(List<TerrainPiece> pieces, Vector3f[] square)
    {
        double l = square.Min(v => v.X), r = square.Max(v => v.X), b = square.Min(v => v.Y), t = square.Max(v => v.Y), z = square[0].Z + 3; var found = new List<(double, double, double, double)>();
        foreach (var p in pieces)
        {
            var c = p.Corners; if (p.Patch || Math.Abs(SceneryCutter.Up(c, p.FrontReversed)) > 0.7 || c.Max(v => v.Z) < z || c.Min(v => v.Z) > z || c.Max(v => v.X) < l || c.Min(v => v.X) > r || c.Max(v => v.Y) < b || c.Min(v => v.Y) > t) continue;
            var cut = new List<(double X, double Y)>();
            for (int k = 0; k < c.Length; k++)
            {
                var (u, v) = (c[k], c[(k + 1) % c.Length]); if (u.Z < z == v.Z < z) continue;
                double s = (z - u.Z) / (v.Z - u.Z); cut.Add((u.X + (v.X - u.X) * s, u.Y + (v.Y - u.Y) * s));
            }
            if (cut.Count < 2) continue;
            double dx = cut[1].X - cut[0].X, dy = cut[1].Y - cut[0].Y, len = Math.Sqrt(dx * dx + dy * dy); if (len < 4) continue; dx /= len; dy /= len;
            // (How much of its line within the square the wall stands on.)
            double from = double.MinValue, to = double.MaxValue;
            foreach (var (at, on, low, high) in new[] { (cut[0].X, dx, l, r), (cut[0].Y, dy, b, t) })
            {
                if (Math.Abs(on) < 1e-9) { if (at < low || at > high) { to = double.MinValue; } continue; }
                double p0 = (low - at) / on, p1 = (high - at) / on; from = Math.Max(from, Math.Min(p0, p1)); to = Math.Min(to, Math.Max(p0, p1));
            }
            if (to - from < 6 || Math.Min(to, len) - Math.Max(from, 0) < 0.5 * (to - from)) continue;
            found.Add((cut[0].X, cut[0].Y, dx, dy));
        }
        return found;
    }

    /// <summary>A square cut along walls: the parts with a point of <paramref name="open"/> in them, in faces of three or four corners.</summary>
    internal static List<Vector3f[]> Within(Vector3f[] square, IReadOnlyList<(double X, double Y)> open, List<(double X, double Y, double Dx, double Dy)> walls)
    {
        double z = square[0].Z; var parts = new List<(List<Vector3f> Edge, List<(double X, double Y)> Open)> { ([.. square], [.. open]) };
        foreach (var w in walls)
        {
            double Side(double x, double y) => w.Dx * (y - w.Y) - w.Dy * (x - w.X); var next = new List<(List<Vector3f>, List<(double, double)>)>();
            foreach (var (edge, inside) in parts)
                foreach (int sign in new[] { 1, -1 })
                {
                    // (A point right on the wall is of neither side alone: both keep it.)
                    var mine = inside.Where(o => sign * Side(o.X, o.Y) > -1).ToList(); if (mine.Count == 0) continue;
                    var left = new List<Vector3f>();
                    for (int k = 0; k < edge.Count; k++)
                    {
                        var (u, v) = (edge[k], edge[(k + 1) % edge.Count]); double p = sign * Side(u.X, u.Y), q = sign * Side(v.X, v.Y);
                        if (p >= 0) left.Add(u);
                        if (p >= 0 != q >= 0) { double s = p / (p - q); left.Add(new((float)Math.Round(u.X + (v.X - u.X) * s), (float)Math.Round(u.Y + (v.Y - u.Y) * s), (float)z)); }
                    }
                    left = [.. left.Where((v, k) => v != left[(k + 1) % left.Count])]; if (left.Count >= 3) next.Add((left, mine));
                }
            parts = next;
        }
        var faces = new List<Vector3f[]>();
        foreach (var (left, _) in parts) for (int k = 1; k + 1 < left.Count; k += 2) faces.Add(k + 2 < left.Count ? [left[0], left[k], left[k + 1], left[k + 2]] : [left[0], left[k], left[k + 1]]);
        return [.. faces.Where(f => f.Distinct().Count() == f.Length && SceneryCutter.Area(f) > 40)];
    }

    /// <summary>Whether a flat square of ground climbs: it lies over another one, or higher than any floor Spyro walks on round it (on
    /// the top of a wall, on steps, on a ledge nobody reaches). Squares reach 10 under what is beside them; that much may overlap.</summary>
    internal static bool Climbs(Vector3f[] square, IReadOnlyList<Vector3f[]> others, IReadOnlyDictionary<(int, int), double[]> walked)
    {
        static (float L, float B, float R, float T) Box(Vector3f[] c) => (c.Min(v => v.X) + 10.5f, c.Min(v => v.Y) + 10.5f, c.Max(v => v.X) - 10.5f, c.Max(v => v.Y) - 10.5f);
        var a = Box(square); float z = square[0].Z;
        foreach (var other in others)
        {
            var o = Box(other);
            if (Math.Abs(other[0].Z - z) < 300 && a.L < o.R && o.L < a.R && a.B < o.T && o.B < a.T) return true;
        }
        // (a gap is followed five cells out from where it was seen, and floor is looked for four from there)
        for (int i = (int)Math.Floor(a.L / Cell) - 9; i <= (int)Math.Floor(a.R / Cell) + 9; i++)
            for (int j = (int)Math.Floor(a.B / Cell) - 9; j <= (int)Math.Floor(a.T / Cell) + 9; j++)
                if (walked.TryGetValue((i, j), out var floors)) foreach (double f in floors) if (z <= f + 4 && z >= f - 40) return false;
        return true;
    }

    /// <summary>What the made floor nearest a point is of: its job and its zone.</summary>
    internal static (SurfaceRole Role, int Layer) Like(List<TerrainPiece> pieces, double x, double y, double z)
    {
        double best = 260; var found = (SurfaceRole.Ground, TerrainPlan.Enclosure);
        foreach (var p in pieces)
        {
            if (p.Scenery != null || p.Texture != null || p.Wall || p.Kind != null || p.Group != null || p.Role is not (SurfaceRole.Ground or SurfaceRole.GroundAlt or SurfaceRole.Path or SurfaceRole.Dirt or SurfaceRole.Sand or SurfaceRole.Paving)) continue;
            if (Math.Abs(p.Corners[0].Z - z) > 90 || SceneryCutter.Up(p.Corners, p.FrontReversed) < 0.7) continue;
            double d = Away(p.Corners, x, y) + (p.Shadow != null ? 160 : 0);
            if (d < best) { best = d; found = (p.Role, p.Shadow != null ? TerrainPlan.Enclosure : p.Layer); }
        }
        return found;
    }

    internal static double Away(Vector3f[] c, double x, double y)
    {
        double best = double.MaxValue; bool all = true, none = true;
        for (int k = 0; k < c.Length; k++)
        {
            var (a, b) = (c[k], c[(k + 1) % c.Length]);
            best = Math.Min(best, SpyroPlanner.SegmentDistance(x, y, a.X, a.Y, b.X, b.Y));
            if ((b.X - a.X) * (y - a.Y) - (b.Y - a.Y) * (x - a.X) >= 0) none = false; else all = false;
        }
        return all || none ? 0 : best;
    }

    /// <summary>The cells whose middle a triangle lies over, and its height there.</summary>
    private static void Cells(Vector3f a, Vector3f b, Vector3f c, Action<int, int, double> to)
    {
        double det = (b.X - a.X) * (double)(c.Y - a.Y) - (b.Y - a.Y) * (double)(c.X - a.X); if (Math.Abs(det) < 1e-6) return;
        for (int i = (int)Math.Floor(Math.Min(a.X, Math.Min(b.X, c.X)) / Cell); i <= (int)Math.Floor(Math.Max(a.X, Math.Max(b.X, c.X)) / Cell); i++)
            for (int j = (int)Math.Floor(Math.Min(a.Y, Math.Min(b.Y, c.Y)) / Cell); j <= (int)Math.Floor(Math.Max(a.Y, Math.Max(b.Y, c.Y)) / Cell); j++)
            {
                double x = (i + 0.5) * Cell, y = (j + 0.5) * Cell, u = ((x - a.X) * (c.Y - a.Y) - (y - a.Y) * (c.X - a.X)) / det, v = ((b.X - a.X) * (y - a.Y) - (b.Y - a.Y) * (x - a.X)) / det;
                if (u >= -0.001 && v >= -0.001 && u + v <= 1.001) to(i, j, a.Z + u * (b.Z - a.Z) + v * (c.Z - a.Z));
            }
    }
}
