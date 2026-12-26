using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Generation;

/// <summary>Holds up a cut place's floor: its level had collision of its own under some of it (a gate's sill, a step), and
/// nothing at all under roofs and arches that stand out over the place's edge.</summary>
internal static class PlaceGround
{
    private const int Cell = 32;

    /// <summary>The faces with every drawn floor beside the walked floor solid, and ground laid where there is none.</summary>
    /// <param name="faces">The place's, about its own point.</param>
    /// <param name="floor">Points Spyro stands on.</param>
    public static (List<SceneryFace> Faces, int MadeSolid, int Laid) Hold(List<SceneryFace> faces, (double X, double Y)[] outline, IReadOnlyList<Vector3f> floor, Func<int, ColorRgba> average)
    {
        static (int, int) Key(double x, double y) => ((int)Math.Floor(x / Cell), (int)Math.Floor(y / Cell));
        var at = new Dictionary<(int, int), List<Vector3f>>();
        foreach (var p in floor) { var k = Key(p.X, p.Y); if (!at.TryGetValue(k, out var l)) at[k] = l = []; l.Add(p); }
        // The faces that look up, over each cell's middle; the walls near each cell.
        var over = new Dictionary<(int, int), List<(double Z, int Face)>>(); var walls = new Dictionary<(int, int), HashSet<int>>();
        for (int f = 0; f < faces.Count; f++)
        {
            var c = faces[f].Corners; double up = SceneryCutter.Up(c, faces[f].FrontReversed);
            if (faces[f].Solid && Math.Abs(up) < 0.5)
                foreach (var (a, b) in c.Select((p, i) => (p, c[(i + 1) % c.Length])))
                    for (int s = 0, n = (int)(Math.Sqrt((b.X - a.X) * (double)(b.X - a.X) + (b.Y - a.Y) * (double)(b.Y - a.Y)) / 16) + 1; s <= n; s++)
                    { var k = Key(a.X + (b.X - a.X) * (double)s / n, a.Y + (b.Y - a.Y) * (double)s / n); if (!walls.TryGetValue(k, out var l)) walls[k] = l = []; l.Add(f); }
            if (up < 0.3) continue;
            for (int t = 1; t + 1 < c.Length; t++)
            {
                var (a, b, d) = (c[0], c[t], c[t + 1]);
                double det = (b.X - a.X) * (double)(d.Y - a.Y) - (b.Y - a.Y) * (double)(d.X - a.X);
                if (Math.Abs(det) < 1) continue;
                var (i0, j0) = Key(Math.Min(a.X, Math.Min(b.X, d.X)), Math.Min(a.Y, Math.Min(b.Y, d.Y))); var (i1, j1) = Key(Math.Max(a.X, Math.Max(b.X, d.X)), Math.Max(a.Y, Math.Max(b.Y, d.Y)));
                for (int i = i0; i <= i1; i++) for (int j = j0; j <= j1; j++)
                {
                    double x = (i + 0.5) * Cell, y = (j + 0.5) * Cell;
                    double u = ((x - a.X) * (d.Y - a.Y) - (y - a.Y) * (d.X - a.X)) / det, v = ((b.X - a.X) * (y - a.Y) - (b.Y - a.Y) * (x - a.X)) / det;
                    if (u < -1e-4 || v < -1e-4 || u + v > 1.0001) continue;
                    if (!over.TryGetValue((i, j), out var l)) over[(i, j)] = l = [];
                    l.Add((a.Z + u * (b.Z - a.Z) + v * (d.Z - a.Z), f));
                }
            }
        }
        bool Wall((int I, int J) from, (int I, int J) to, double z)
        {
            // (A wall between two cells: one that stands across the line at Spyro's height.)
            double ax = (from.I + 0.5) * Cell, ay = (from.J + 0.5) * Cell, bx = (to.I + 0.5) * Cell, by = (to.J + 0.5) * Cell;
            var near = new HashSet<int>();
            for (int i = Math.Min(from.I, to.I); i <= Math.Max(from.I, to.I); i++) for (int j = Math.Min(from.J, to.J); j <= Math.Max(from.J, to.J); j++) if (walls.TryGetValue((i, j), out var l)) near.UnionWith(l);
            foreach (int f in near)
            {
                var c = faces[f].Corners;
                if (c.Max(p => p.Z) < z + 34 || c.Min(p => p.Z) > z + 60) continue;
                for (int k = 0; k < c.Length; k++)
                {
                    var (p, q) = (c[k], c[(k + 1) % c.Length]);
                    double s1 = (bx - ax) * (p.Y - ay) - (by - ay) * (p.X - ax), s2 = (bx - ax) * (q.Y - ay) - (by - ay) * (q.X - ax), s3 = (q.X - p.X) * (double)(ay - p.Y) - (q.Y - p.Y) * (double)(ax - p.X), s4 = (q.X - p.X) * (double)(by - p.Y) - (q.Y - p.Y) * (double)(bx - p.X);
                    if (s1 * s2 < 0 && s3 * s4 < 0) return true;
                }
            }
            return false;
        }
        var solid = new HashSet<int>(); var bare = new Dictionary<(int I, int J), double>();
        int x0 = (int)Math.Floor(outline.Min(p => p.X) / Cell), x1 = (int)Math.Floor(outline.Max(p => p.X) / Cell), y0 = (int)Math.Floor(outline.Min(p => p.Y) / Cell), y1 = (int)Math.Floor(outline.Max(p => p.Y) / Cell);
        for (int i = x0; i <= x1; i++) for (int j = y0; j <= y1; j++)
        {
            if (at.ContainsKey((i, j)) || TerrainHull.Distance(outline, (i + 0.5) * Cell, (j + 0.5) * Cell) > 0) continue;
            // The floor nearest it that no wall shuts off.
            double z = 0, best = double.MaxValue;
            for (int a = i - 3; a <= i + 3; a++) for (int b = j - 3; b <= j + 3; b++)
                if (at.TryGetValue((a, b), out var l) && (a - i) * (a - i) + (b - j) * (b - j) is var d && d < best && !Wall((a, b), (i, j), l.Min(p => p.Z))) { best = d; z = l.Min(p => p.Z); }
            if (best == double.MaxValue) continue;
            var here = over.GetValueOrDefault((i, j));
            if (here != null && here.Any(h => faces[h.Face].Solid && h.Z < z + 70)) continue;
            var drawn = here?.Where(h => !faces[h.Face].Solid && h.Z > z - 60 && h.Z < z + 40).ToList();
            if (drawn is { Count: > 0 }) solid.Add(drawn.MaxBy(h => h.Z).Face); else bare[(i, j)] = z;
        }
        var made = faces.Select((f, i) => solid.Contains(i) ? f with { Solid = true } : f).ToList();
        // The bare cells in strips of one height, a little under the floor beside them and in under what stands round them.
        int laid = bare.Count;
        var tone = floor.Count == 0 ? new ColorRgba(128, 128, 128) : TextureCoherence.Mean(faces.Where(f => f.Picture >= 0 && f.Solid && SceneryCutter.Up(f.Corners, f.FrontReversed) > 0.7).SelectMany(f => f.Paint.Select(c => TextureCoherence.Drawn(average(f.Picture), c))).DefaultIfEmpty(new(128, 128, 128)));
        foreach (var start in bare.Keys.Order().ToList())
        {
            if (!bare.Remove(start, out double z)) continue;
            var (i, j) = start; int wide = 1, high = 1;
            while (wide < 6 && bare.TryGetValue((i + wide, j), out double o) && Math.Abs(o - z) < 6) bare.Remove((i + wide++, j));
            while (high < 6 && Enumerable.Range(0, wide).All(k => bare.TryGetValue((i + k, j + high), out double o) && Math.Abs(o - z) < 6)) { for (int k = 0; k < wide; k++) bare.Remove((i + k, j + high)); high++; }
            float l = i * Cell - 12, r = (i + wide) * Cell + 12, b = j * Cell - 12, t = (j + high) * Cell + 12, h = (float)Math.Round(z - 3);
            Vector3f[] c = [new(l, b, h), new(r, b, h), new(r, t, h), new(l, t, h)];
            bool reversed = SceneryCutter.Up(c, false) < 0;
            made.Add(new(c, -1 - (int)SurfaceRole.Ground, [tone, tone, tone, tone], false, reversed, true));
        }
        return (made, solid.Count, laid);
    }

    private static double Apart(Vector3f a, Vector3f b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y) + (a.Z - b.Z) * (a.Z - b.Z));
    /// <summary>The narrowest way through an opening that is one.</summary>
    private const int LeastClear = 110;

    /// <summary>An opening as wide as the place's own walls leave it, from outside its line to a little inside it: null when they
    /// stand across it.</summary>
    public static PlaceOpening? Clear(PlaceOpening o, IReadOnlyList<SceneryFace> faces)
    {
        const int step = 10;
        double half = o.Width / 2, out1 = Math.Max(0, (double)o.Front) + 60;
        int n = Math.Max(1, (int)Math.Ceiling(o.Width / step));
        var shut = new bool[n];
        foreach (var f in faces)
        {
            if (!f.Solid || Math.Abs(SceneryCutter.Up(f.Corners, f.FrontReversed)) > 0.55) continue;
            // (What stands in his way: from a step's height to over his head.)
            if (f.Corners.Max(c => c.Z) < o.Middle.Z + 34 || f.Corners.Min(c => c.Z) > o.Middle.Z + 100) continue;
            for (int t = 2; t < f.Corners.Length; t++)
            {
                var (a, b, c) = (f.Corners[0], f.Corners[t - 1], f.Corners[t]);
                double longest = Math.Max(Apart(a, b), Math.Max(Apart(b, c), Apart(c, a)));
                int m = Math.Clamp((int)(longest / 7) + 1, 1, 160);
                for (int i = 0; i <= m; i++)
                    for (int j = 0; j <= m - i; j++)
                    {
                        double u = i / (double)m, v = j / (double)m, w = 1 - u - v, z = a.Z * w + b.Z * u + c.Z * v - o.Middle.Z;
                        if (z < 34 || z > 100) continue;
                        double x = a.X * w + b.X * u + c.X * v - o.Middle.X, y = a.Y * w + b.Y * u + c.Y * v - o.Middle.Y;
                        double along = x * o.Dx + y * o.Dy, across = -x * o.Dy + y * o.Dx + half;
                        if (along < -90 || along > out1 || across < 0 || across >= o.Width) continue;
                        shut[Math.Min(n - 1, (int)(across / step))] = true;
                    }
            }
        }
        int best = 0, from = 0;
        for (int i = 0, run = 0; i < n; i++) { run = shut[i] ? 0 : run + 1; if (run > best) { best = run; from = i - run + 1; } }
        if (best == n) return o;
        if (best * step < LeastClear) return null;
        double middle = (from + best / 2.0) * step - half;
        return o with { Middle = new((float)(o.Middle.X - middle * o.Dy), (float)(o.Middle.Y + middle * o.Dx), o.Middle.Z), Width = best * step };
    }
}
