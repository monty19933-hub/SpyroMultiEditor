using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Exporting;

/// <summary>The simpler copy of a level's ground that the games draw from afar, made for all of its parts together (2026-12-22, two
/// helpers' versions in one). Each part used to be made simpler alone, its corners merged on a grid of its own: where two parts meet
/// the same corner went to two places, and the sky showed through distant walls in slits from their top to the floor. Here an edge is
/// folded, one end onto the other, in every part that has it: what met still meets, and every corner left is one the ground has.</summary>
/// <remarks>The fold that changes the ground least goes first: the squared distance from the planes that met at the corner, times their
/// area (Garland and Heckbert's quadrics; a loose edge, such as a wall's top, holds its line too), more for moving out of the surface
/// (a tower's shaft must not grow to its ledge), a little for a change of colour, much for closing a thing's open foot (a tree's trunk would
/// stand on its tip), and much for a face it would turn over. A corner never
/// leaves the box of a part that has it (parts keep their corners from their own box), and never moves where a part that keeps the copy
/// it has holds it.</remarks>
internal static class DistantGround
{
    /// <summary>Every part alone, on its grid, as before 2026-12-22 (a check's failing case).</summary>
    internal static bool Off { get; set; }
    internal static double Loose = 20, Outward = 2, Colour = 0.02, Shared = 1, Closed = 20;

    /// <summary>One part of the ground: its corners, their colours and its faces' corners in order. <paramref name="Needs"/>: it cannot
    /// be drawn whole from afar; <paramref name="MostFaces"/>: at most so many of its faces then.</summary>
    internal sealed record Part(IReadOnlyList<Vector3f> Points, IReadOnlyList<(float R, float G, float B)> Colours, IReadOnlyList<int[]> Faces, bool Needs, int MostFaces = int.MaxValue);
    /// <summary>A part's simpler copy. <paramref name="From"/>: which of the part's faces each of its faces was.</summary>
    internal sealed record Copy(List<Vector3f> Points, List<(float R, float G, float B)> Colours, List<int[]> Faces, List<int> From);

    /// <summary>What a far table takes of the words the near data's start reaches over (one colour a corner).</summary>
    internal static int Words(int corners, int faces) => 2 * corners + 2 * faces;

    /// <summary>For each part its simpler copy (null: it stays as it is), so that a part that needs one has at most
    /// <paramref name="corners"/> corners, <paramref name="words"/> words and its own number of faces, and all parts together at most
    /// <paramref name="mostFaces"/> faces and <paramref name="mostWords"/> words, as far as there is a fold left. <c>Fits</c> is false for
    /// a part that could not be made that small.</summary>
    /// <param name="still">Corners that may not move: those of parts that keep the copy they have.</param>
    internal static (Copy? Copy, bool Fits)[] Merge(IReadOnlyList<Part> parts, int corners, int words, IEnumerable<Vector3f>? still = null, int mostFaces = int.MaxValue, int mostWords = int.MaxValue)
    {
        // Corners of the whole level, by place.
        var ids = new Dictionary<Vector3f, int>(); var place = new List<Vector3f>(); var at = new List<(double X, double Y, double Z)>(); var sums = new List<(double R, double G, double B, int N)>();
        var own = new Dictionary<(int Part, int Corner), (float R, float G, float B)>();
        var faces = new List<int[]?>(); var home = new List<int>(); var from = new List<int>(); var live = new int[parts.Count]; var kept = new int[parts.Count];
        var low = new (double X, double Y, double Z)[parts.Count]; var high = new (double X, double Y, double Z)[parts.Count];
        for (int p = 0; p < parts.Count; p++)
        {
            var part = parts[p]; var local = new int[part.Points.Count]; (low[p], high[p]) = ((1e9, 1e9, 1e9), (-1e9, -1e9, -1e9));
            for (int i = 0; i < local.Length; i++)
            {
                var v = part.Points[i]; var c = part.Colours[i];
                if (!ids.TryGetValue(v, out int id)) { ids[v] = id = at.Count; place.Add(v); at.Add((v.X, v.Y, v.Z)); sums.Add(default); }
                local[i] = id; own.TryAdd((p, id), c); var s = sums[id]; sums[id] = (s.R + c.R, s.G + c.G, s.B + c.B, s.N + 1);
                low[p] = (Math.Min(low[p].X, v.X), Math.Min(low[p].Y, v.Y), Math.Min(low[p].Z, v.Z)); high[p] = (Math.Max(high[p].X, v.X), Math.Max(high[p].Y, v.Y), Math.Max(high[p].Z, v.Z));
            }
            for (int f = 0; f < part.Faces.Count; f++)
                if (Ring(part.Faces[f].Select(i => local[i])) is { } ring) { faces.Add(ring); home.Add(p); from.Add(f); live[p]++; }
        }
        int n = at.Count; (double R, double G, double B)[] colour = [.. sums.Select(s => (s.R / s.N, s.G / s.N, s.B / s.N))];
        var pinned = new bool[n]; if (still != null) foreach (var v in still) if (ids.TryGetValue(v, out int id)) pinned[id] = true;
        var of = new List<int>[n]; for (int i = 0; i < n; i++) of[i] = [];
        var uses = new Dictionary<(int Part, int Corner), int>(); // (how many of a part's faces have a corner)
        void Use(int p, int corner, int by)
        {
            int before = uses.GetValueOrDefault((p, corner)); uses[(p, corner)] = before + by;
            if (before == 0 && by > 0) kept[p]++; else if (before > 0 && before + by == 0) kept[p]--;
        }
        var beside = new Dictionary<(int, int), int>(); static (int, int) Edge(int a, int b) => a < b ? (a, b) : (b, a);
        for (int f = 0; f < faces.Count; f++)
            for (int i = 0; i < faces[f]!.Length; i++)
            {
                int a = faces[f]![i]; of[a].Add(f); Use(home[f], a, 1);
                var e = Edge(a, faces[f]![(i + 1) % faces[f]!.Length]); beside[e] = beside.GetValueOrDefault(e) + 1;
            }
        // Twice a face's area along the side it shows; with a corner left out, or one moved.
        (double X, double Y, double Z) Lies(int[] ring, int skip = -1, int u = -1, int v = -1)
        {
            double x = 0, y = 0, z = 0; (double X, double Y, double Z) first = default, last = default; int seen = 0;
            foreach (int i in ring)
            {
                if (i == skip) continue;
                var p = at[i == u ? v : i];
                if (seen == 0) first = p;
                else if (seen > 1)
                {
                    double ax = last.X - first.X, ay = last.Y - first.Y, az = last.Z - first.Z, bx = p.X - first.X, by = p.Y - first.Y, bz = p.Z - first.Z;
                    x += ay * bz - az * by; y += az * bx - ax * bz; z += ax * by - ay * bx;
                }
                last = p; seen++;
            }
            return (x, y, z);
        }
        static double Long((double X, double Y, double Z) a) => Math.Sqrt(a.X * a.X + a.Y * a.Y + a.Z * a.Z);
        // What each corner holds on to: the planes of its faces and of the loose edges at it.
        var hold = new double[n][]; for (int v = 0; v < n; v++) hold[v] = new double[10];
        void Hold(int v, double a, double b, double c, double d, double w)
        {
            var q = hold[v]; q[0] += w * a * a; q[1] += w * a * b; q[2] += w * a * c; q[3] += w * a * d; q[4] += w * b * b; q[5] += w * b * c; q[6] += w * b * d; q[7] += w * c * c; q[8] += w * c * d; q[9] += w * d * d;
        }
        double Held(int u, int v)
        {
            var q = hold[u]; var (x, y, z) = at[v];
            return Math.Max(0, q[0] * x * x + 2 * q[1] * x * y + 2 * q[2] * x * z + 2 * q[3] * x + q[4] * y * y + 2 * q[5] * y * z + 2 * q[6] * y + q[7] * z * z + 2 * q[8] * z + q[9]);
        }
        foreach (var f in faces)
        {
            var ring = f!; var l = Lies(ring); double twice = Long(l); if (twice < 1e-9) continue;
            for (int t = 2; t < ring.Length; t++) // (a four-cornered face is rarely flat: each half its own plane)
            {
                int[] half = [ring[0], ring[t - 1], ring[t]]; var h = Lies(half); double area = Long(h); if (area < 1e-9) continue;
                h = (h.X / area, h.Y / area, h.Z / area); var o = at[ring[0]];
                foreach (int v in half) Hold(v, h.X, h.Y, h.Z, -(h.X * o.X + h.Y * o.Y + h.Z * o.Z), area / 2);
            }
            l = (l.X / twice, l.Y / twice, l.Z / twice);
            for (int i = 0; i < ring.Length; i++)
            {
                var (a, b) = (ring[i], ring[(i + 1) % ring.Length]); if (beside[Edge(a, b)] != 1) continue;
                var (s, t) = (at[a], at[b]); double ex = t.X - s.X, ey = t.Y - s.Y, ez = t.Z - s.Z, e = ex * ex + ey * ey + ez * ez;
                double x = ey * l.Z - ez * l.Y, y = ez * l.X - ex * l.Z, z = ex * l.Y - ey * l.X, m = Math.Sqrt(x * x + y * y + z * z); if (m < 1e-9) continue;
                (x, y, z) = (x / m, y / m, z / m); double d = -(x * s.X + y * s.Y + z * s.Z);
                Hold(a, x, y, z, d, Loose * e); Hold(b, x, y, z, d, Loose * e);
            }
        }
        // How many faces have a side between two corners; and whether folding u onto v closes the open ring of three both are on.
        int Beside(int a, int b)
        {
            int count = 0;
            foreach (int f in of[a]) { var ring = faces[f]!; int i = Array.IndexOf(ring, a); if (ring[(i + 1) % ring.Length] == b || ring[(i + ring.Length - 1) % ring.Length] == b) count++; }
            return count;
        }
        bool Closes(int u, int v)
        {
            if (Beside(u, v) != 1) return false;
            foreach (int f in of[u])
            {
                var ring = faces[f]!; int i = Array.IndexOf(ring, u);
                for (int side = 1; side < ring.Length; side += Math.Max(1, ring.Length - 2))
                    if (ring[(i + side) % ring.Length] is var w && w != v && Beside(u, w) == 1 && Beside(v, w) == 1) return true;
            }
            return false;
        }
        double? Cost(int u, int v) // (null: not possible)
        {
            if (pinned[u]) return null;
            var w = at[v]; var o = at[u]; double cost = Held(u, v) + Held(v, v), area = 0, turned = 0; int first = -1; bool several = false;
            foreach (int f in of[u])
            {
                var (l, h) = (low[home[f]], high[home[f]]); if (first < 0) first = home[f]; else several |= first != home[f];
                if (w.X < l.X || w.Y < l.Y || w.Z < l.Z || w.X > h.X || w.Y > h.Y || w.Z > h.Z) return null;
                var ring = faces[f]!; int i = Array.IndexOf(ring, u), j = Array.IndexOf(ring, v);
                if (j >= 0 && Math.Abs(i - j) == 2) return null;
                var before = Lies(ring); double a = Long(before); area += a / 2;
                if (j >= 0 && ring.Length == 3) continue;
                var after = j >= 0 ? Lies(ring, skip: u) : Lies(ring, u: u, v: v); double b = Long(after);
                if (a > 1e-9 && (before.X * (w.X - o.X) + before.Y * (w.Y - o.Y) + before.Z * (w.Z - o.Z)) / a is > 0 and var beyond) cost += Outward * a / 2 * beyond * beyond;
                if (b < 1e-9 || a > 1e-9 && before.X * after.X + before.Y * after.Y + before.Z * after.Z < 0.2 * a * b) turned++;
            }
            double r = colour[u].R - colour[v].R, g = colour[u].G - colour[v].G, k = colour[u].B - colour[v].B;
            cost += Colour * area * (r * r + g * g + k * k);
            if (Closed > 1 && Closes(u, v)) cost *= Closed;
            for (; turned > 0; turned--) cost = cost * 4 + area * 400 + 1e4;
            return several ? Shared * cost : cost;
        }
        var turn = new int[n]; var queue = new PriorityQueue<(int U, int V, int A, int B), (double, int, int)>();
        void Offer(int u)
        {
            var near = new SortedSet<int>();
            foreach (int f in of[u]) { var ring = faces[f]!; int i = Array.IndexOf(ring, u); near.Add(ring[(i + 1) % ring.Length]); near.Add(ring[(i + ring.Length - 1) % ring.Length]); }
            foreach (int v in near)
            {
                if (Cost(u, v) is { } to) queue.Enqueue((u, v, turn[u], turn[v]), (to, u, v));
                if (Cost(v, u) is { } back) queue.Enqueue((v, u, turn[v], turn[u]), (back, v, u));
            }
        }
        var changed = new bool[parts.Count];
        bool Over(int p) => (parts[p].Needs || changed[p]) && (kept[p] > corners || Words(kept[p], live[p]) > words || live[p] > parts[p].MostFaces);
        int over = 0; var isOver = new bool[parts.Count]; int allFaces = live.Sum(), allWords = Enumerable.Range(0, parts.Count).Sum(p => Words(kept[p], live[p]));
        void Look(int p) { bool now = Over(p); if (now != isOver[p]) { isOver[p] = now; over += now ? 1 : -1; } }
        for (int p = 0; p < parts.Count; p++) Look(p);
        for (int v = 0; v < n; v++) if (of[v].Count > 0) Offer(v);
        // The cheapest folds first: those that bring a part nearer its limit, then any while there is too much in all.
        var aside = new List<(int U, int V, int A, int B)>();
        for (bool each = true; ;)
        {
            if (each && over == 0)
            {
                each = false; if (allFaces <= mostFaces && allWords <= mostWords) break;
                foreach (var f in aside) if (f.A == turn[f.U] && f.B == turn[f.V] && of[f.U].Count > 0 && of[f.V].Count > 0 && Cost(f.U, f.V) is { } again) queue.Enqueue(f, (again, f.U, f.V));
            }
            if (!each && over == 0 && allFaces <= mostFaces && allWords <= mostWords) break;
            if (!queue.TryDequeue(out var fold, out _)) break;
            var (u, v, a, b) = fold; if (a != turn[u] || b != turn[v] || of[u].Count == 0 || of[v].Count == 0) continue;
            int[] both = [.. of[u].Where(f => Array.IndexOf(faces[f]!, v) >= 0)]; if (both.Length == 0) continue;
            if (each && !both.Any(f => isOver[home[f]])) { aside.Add(fold); continue; }
            // (Never a part with nothing left: the first game's far pass would run on past its table.)
            if (both.Where(f => faces[f]!.Length == 3).GroupBy(f => home[f]).Any(g => live[g.Key] - g.Count() < 1)) continue;
            var touched = new SortedSet<int> { v }; var seen = new SortedSet<int>();
            foreach (int f in of[u].ToArray())
            {
                int p = home[f]; if (seen.Add(p)) { allFaces -= live[p]; allWords -= Words(kept[p], live[p]); }
                var old = faces[f]!; touched.UnionWith(old); foreach (int i in old) Use(p, i, -1);
                var ring = Ring(old.Select(i => i == u ? v : i));
                if (ring != null && live[p] > 1 && of[v].Any(o => o != f && home[o] == p && Same(faces[o]!, ring))) ring = null;
                if (ring != null) { faces[f] = ring; foreach (int i in ring) Use(p, i, 1); if (!of[v].Contains(f)) of[v].Add(f); }
                else { foreach (int i in old) of[i].Remove(f); faces[f] = null; live[p]--; }
                changed[p] = true;
            }
            foreach (int p in seen) { allFaces += live[p]; allWords += Words(kept[p], live[p]); Look(p); }
            of[u].Clear(); touched.Remove(u); turn[u]++;
            for (int i = 0; i < 10; i++) hold[v][i] += hold[u][i];
            foreach (int i in touched) turn[i]++;
            foreach (int i in touched) if (of[i].Count > 0) Offer(i);
        }
        var result = new (Copy?, bool)[parts.Count]; var number = new Dictionary<int, int>[parts.Count]; var copies = new Copy?[parts.Count];
        for (int p = 0; p < parts.Count; p++) { result[p] = (null, !isOver[p]); if (changed[p] && !isOver[p]) { copies[p] = new([], [], [], []); number[p] = []; } }
        for (int f = 0; f < faces.Count; f++)
        {
            if (faces[f] is not { } ring || copies[home[f]] is not { } copy) continue;
            foreach (int i in ring)
                if (number[home[f]].TryAdd(i, copy.Points.Count))
                {
                    copy.Points.Add(place[i]);
                    copy.Colours.Add(own.TryGetValue((home[f], i), out var c) ? c : ((float)colour[i].R, (float)colour[i].G, (float)colour[i].B));
                }
            copy.Faces.Add([.. ring.Select(i => number[home[f]][i])]); copy.From.Add(from[f]);
        }
        for (int p = 0; p < parts.Count; p++) if (copies[p] != null) result[p] = (copies[p], true);
        return result;
    }

    /// <summary>Whether two faces have the same corners in the same turn (one over the other, both showing the same side).</summary>
    private static bool Same(int[] a, int[] b)
    {
        int at = a.Length == b.Length ? Array.IndexOf(b, a[0]) : -1; if (at < 0) return false;
        for (int i = 1; i < a.Length; i++) if (a[i] != b[(at + i) % b.Length]) return false;
        return true;
    }

    /// <summary>A face's corners without those that fell together; null when no face is left of it.</summary>
    private static int[]? Ring(IEnumerable<int> corners)
    {
        var r = new List<int>(); foreach (int i in corners) if (r.Count == 0 || r[^1] != i) r.Add(i);
        if (r.Count > 1 && r[0] == r[^1]) r.RemoveAt(r.Count - 1);
        return r.Count < 3 || r.Distinct().Count() != r.Count ? null : [.. r];
    }
}
