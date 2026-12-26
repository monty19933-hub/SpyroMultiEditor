using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Generation;

/// <summary>Invisible walls where Spyro could leave a level over its outer edge. The land round a level is made too steep to climb, but
/// not everywhere: where a bank meets the sea or runs out low it is a ramp, and behind its top there is nothing (a lagoon level of
/// 2026-12-22: he walked up and out, and lost a life). From everything he reaches (walking, charging, jumping, gliding, falling) this
/// looks for the ways over an edge of the ground with nothing below it, and stands a wall there, higher than he jumps. An edge he does
/// not get to has none. Nothing is drawn for it. Levels of islands in the sky or the sea are left alone: there the open is meant.</summary>
public static class RimWalls
{
    /// <summary>The levels as they were made before 2026-12-22 (tests).</summary>
    [ThreadStatic] internal static bool RuleOff;

    /// <summary>What was found the last time: the walls' pieces, the ways out, those with no edge to stand a wall on.</summary>
    [ThreadStatic] internal static (int Walls, double Length, int Ways, int Unmatched, int Reached) Last;

    /// <summary>For the lab: where the ways out are, those by an edge and those by none.</summary>
    [ThreadStatic] internal static List<Vector3f>? Matched, Unmatched;

    private const double Cell = 24;
    /// <summary>The steepest he gets up by himself (charging he climbs 30 degrees and a part of 40).</summary>
    private const double Climb = 0.80;
    /// <summary>How level ground is that he stands on (what is steeper he slides down; steeper scenery, a trunk, is no ground at all).</summary>
    private const double Stand = 0.75;
    /// <summary>A held jump, a glide's fall for its length, and how much higher than that a wall stands.</summary>
    private const double Jump = 84, Glide = 3.3, Spare = 64;
    /// <summary>How far under the edge a wall begins, and its pieces' most height and length (the games hold 255 units).</summary>
    private const double Under = 24, Tall = 240, Long = 240;

    /// <summary>The level without the walls that matter least (first those only a glide leads over, then a jump, then a walk); null
    /// when it has none left. For a level that is too big with them: it keeps its size and its objects.</summary>
    public static SceneDocument? Fewer(SceneDocument scene)
    {
        if (scene.CollisionFaces?.Max(f => f.Edge) is not { } most) return null; var left = scene.CollisionFaces.Where(f => f.Edge != most).ToList();
        return scene with { CollisionFaces = left.Count > 0 ? left : null };
    }

    /// <summary>What a level compiles to, with fewer of these walls when it is refused with them.</summary>
    public static T Fit<T>(SceneDocument scene, Func<SceneDocument, T> compile)
    {
        while (true) try { return compile(scene); } catch (InvalidDataException) when (Fewer(scene) is { } fewer) { scene = fewer; }
    }

    /// <summary>Whether a face hurts or drowns him, so that he does not go on from it.</summary>
    public static bool Harms(AuthoredSurfaceKind? kind) => kind is { Type: 0 };

    /// <summary>Whether a face is of a piece of scenery stood in the level, which is no ground (a bridge is, and the platform a
    /// homeworld's doorway stands on: taken for scenery, it had a wall nobody sees all round its foot).</summary>
    public static bool IsLoose(string? group) => group != null && !group.StartsWith("bridge ", StringComparison.Ordinal) && !group.StartsWith(DoorCourt.GroupName, StringComparison.Ordinal);

    private readonly record struct Node(int Cell, float Z, float Up, bool Harm, bool Loose);

    /// <param name="solid">The level's solid faces: corners, whether it harms (<see cref="Harms"/>), whether it is scenery
    /// (<see cref="IsLoose"/>: a tree's crown over the edge is no ground beyond it).</param>
    /// <param name="hidden">Walls already there.</param>
    /// <returns>The walls, each with how he gets over its edge (<see cref="AuthoredCollisionFace.Edge"/>).</returns>
    public static List<AuthoredCollisionFace> Find(IReadOnlyList<(Vector3f[] Corners, bool Harm, bool Loose)> solid, IReadOnlyList<Vector3f[]> hidden, Vector3f start)
    {
        Last = default; var walls = new List<AuthoredCollisionFace>(); if (solid.Count == 0) return walls;
        double x0 = solid.Min(f => f.Corners.Min(v => v.X)) - 3 * Cell, y0 = solid.Min(f => f.Corners.Min(v => v.Y)) - 3 * Cell;
        int w = (int)((solid.Max(f => f.Corners.Max(v => v.X)) - x0) / Cell) + 4, h = (int)((solid.Max(f => f.Corners.Max(v => v.Y)) - y0) / Cell) + 4;
        int At(double x, double y) => Math.Clamp((int)((x - x0) / Cell), 0, w - 1) + w * Math.Clamp((int)((y - y0) / Cell), 0, h - 1);

        // The ground over each square's middle, floor over floor, and what stands upright in it.
        var over = new List<int>?[w * h]; var nodes = new List<Node>(); var upright = new List<(float Lo, float Hi)>?[w * h];
        foreach (var (corners, harm, loose) in solid)
            for (int t = 2; t < corners.Length; t++)
            {
                var (a, b, c) = (corners[0], corners[t - 1], corners[t]);
                double nx = (b.Y - a.Y) * (double)(c.Z - a.Z) - (b.Z - a.Z) * (double)(c.Y - a.Y), ny = (b.Z - a.Z) * (double)(c.X - a.X) - (b.X - a.X) * (double)(c.Z - a.Z), nz = (b.X - a.X) * (double)(c.Y - a.Y) - (b.Y - a.Y) * (double)(c.X - a.X);
                double n = Math.Sqrt(nx * nx + ny * ny + nz * nz); if (n < 1e-6) continue; float up = (float)(Math.Abs(nz) / n);
                if (up < 0.35) Upright(a, b, c);
                if (Math.Abs(nz) < 1e-6 || loose && up < Stand) continue;
                for (int j = Row(Math.Min(a.Y, Math.Min(b.Y, c.Y)), y0); j <= Row(Math.Max(a.Y, Math.Max(b.Y, c.Y)), y0); j++)
                    for (int i = Row(Math.Min(a.X, Math.Min(b.X, c.X)), x0); i <= Row(Math.Max(a.X, Math.Max(b.X, c.X)), x0); i++)
                    {
                        double x = x0 + (i + 0.5) * Cell, y = y0 + (j + 0.5) * Cell;
                        double u = ((x - a.X) * (c.Y - a.Y) - (y - a.Y) * (c.X - a.X)) / nz, v = ((b.X - a.X) * (y - a.Y) - (b.Y - a.Y) * (x - a.X)) / nz;
                        if (u < -0.001 || v < -0.001 || u + v > 1.001) continue;
                        float z = (float)(a.Z + u * (b.Z - a.Z) + v * (c.Z - a.Z)); var list = over[i + w * j] ??= [];
                        int same = list.FindIndex(k => Math.Abs(nodes[k].Z - z) < 6);
                        if (same < 0) { list.Add(nodes.Count); nodes.Add(new(i + w * j, z, up, harm, loose)); }
                        else if (nodes[list[same]] is var old && (z > old.Z || old.Harm && !harm)) nodes[list[same]] = new(old.Cell, z, up, harm, loose && old.Loose);
                    }
            }
        foreach (var f in hidden) for (int t = 2; t < f.Length; t++) Upright(f[0], f[t - 1], f[t]);

        // From the start: every step, hop, jump, glide and fall. A way that ends over nothing is a way out, at the height he has there.
        var edges = OuterEdges(solid);
        var top = new double[edges.Count]; Array.Fill(top, double.MinValue); var byCell = new Dictionary<int, List<int>>();
        for (int e = 0; e < edges.Count; e++)
        {
            var (a, b) = edges[e]; int steps = (int)Math.Ceiling(Flat(a, b) / 12);
            for (int k = 0; k <= steps; k++) { int c = At(a.X + (b.X - a.X) * k / steps, a.Y + (b.Y - a.Y) * k / steps); if (!byCell.TryGetValue(c, out var l)) byCell[c] = l = []; if (!l.Contains(e)) l.Add(e); }
        }
        var there = new bool[nodes.Count]; var queue = new Queue<int>(); int ways = 0, lost = 0, seen = 0; var out_ = new HashSet<(int, int)>(); var how = new int[edges.Count]; double fly = double.MaxValue; int by = 3;
        int first = -1; double best = double.MaxValue;
        for (int k = 0; k < nodes.Count; k++) { var (x, y) = Mid(nodes[k].Cell); double d = Math.Abs(x - start.X) + Math.Abs(y - start.Y) + Math.Abs(nodes[k].Z - start.Z); if (d < best && !nodes[k].Harm) { best = d; first = k; } }
        if (first < 0) return walls; Go();
        // (Again without a glide, and without a jump, to know which walls matter most: only where there is a way out at all.)
        var found = (ways, lost, seen); if (ways > 0) { (fly, by) = (170, 2); Go(); (fly, by) = (0, 1); Go(); } (ways, lost, seen) = found;
        void Go()
        {
            Array.Clear(there); Reach(first);
            while (queue.TryDequeue(out int k))
            {
                var from = nodes[k]; seen++; var (x, y) = Mid(from.Cell); int ci = from.Cell % w, cj = from.Cell / w;
                for (int dj = -1; dj <= 1; dj++) for (int di = -1; di <= 1; di++)
                {
                    if (di == 0 && dj == 0) continue; int c = ci + di + w * (cj + dj); double far = Cell * (di != 0 && dj != 0 ? 1.4142 : 1);
                    if (Stopped(from.Cell, c, from.Z + 20)) continue;
                    if (over[c] is not { } l) { Leave(from.Cell, c, from.Z); continue; }
                    int fall = -1;
                    foreach (int m in l)
                    {
                        double rise = nodes[m].Z - from.Z;
                        if (rise <= far * Climb + 1 && (from.Up >= Stand || rise <= 0)) { if (fall < 0 || nodes[m].Z > nodes[fall].Z) fall = m; }
                    }
                    if (fall >= 0) Reach(fall); else if (l.TrueForAll(m => nodes[m].Loose)) Leave(from.Cell, c, from.Z);
                }
                // (What is too steep to stand on he slides down, without a jump; harm and drowning end his way.)
                if (from.Up < Stand) continue;
                for (int r = 0; r < 32; r++)
                {
                    double cos = Math.Cos(r * Math.PI / 16), sin = Math.Sin(r * Math.PI / 16); int was = from.Cell;
                    for (double d = Cell; ; d += Cell * 0.75)
                    {
                        double z = from.Z + Jump - d / Glide; if (z < -200 || d > fly) break;
                        int i = (int)((x + cos * d - x0) / Cell), j = (int)((y + sin * d - y0) / Cell); if (i < 0 || j < 0 || i >= w || j >= h) break;
                        int c = i + w * j; if (c == was) continue; if (Stopped(was, c, z + 10)) break;
                        if (over[c] is not { } l) { Leave(was, c, z); break; }
                        int land = -1; bool higher = false;
                        foreach (int m in l) if (nodes[m].Z <= z) { if (land < 0 || nodes[m].Z > nodes[land].Z) land = m; } else if (nodes[m].Z < z + 60) higher = true;
                        if (land >= 0) Reach(land); else if (l.TrueForAll(m => nodes[m].Loose)) Leave(was, c, z); if (land < 0 || higher) break; was = c;
                    }
                }
            }

        }

        // The walls, along the edges he leaves by: short edges in a row are one wall, where it runs over their ground (never outside them).
        double length = 0; var open = Enumerable.Range(0, edges.Count).Where(e => top[e] != double.MinValue).ToList(); var after = open.GroupBy(e => edges[e].A).ToDictionary(g => g.Key, g => g.First()); var into = open.Select(e => edges[e].B).ToHashSet(); var done = new HashSet<int>();
        foreach (int start0 in open.OrderBy(e => into.Contains(edges[e].A) ? 1 : 0).ToList())
            for (int e = start0; !done.Contains(e);)
            {
                var run = new List<int> { e }; done.Add(e);
                while (after.TryGetValue(edges[run[^1]].B, out int next) && !done.Contains(next) && Straight(run, next)) { run.Add(next); done.Add(next); }
                Wall(edges[e].A, edges[run[^1]].B, run);
                if (!after.TryGetValue(edges[run[^1]].B, out e)) break;
            }
        bool Straight(List<int> run, int next)
        {
            var a = edges[run[0]].A; var b = edges[next].B; double flat = Flat(a, b); if (flat < 24 || flat > Long) return false;
            if (Math.Abs(edges[next].B.Z - a.Z) > 48) return false;
            foreach (int e in run) { var m = edges[e].B; double off = ((m.X - a.X) * (double)(b.Y - a.Y) - (m.Y - a.Y) * (double)(b.X - a.X)) / flat; if (off < -2 || off > 24 || Math.Abs(m.Z - a.Z) > 48) return false; }
            return true;
        }
        void Wall(Vector3f a, Vector3f b, List<int> run)
        {
            double flat = Flat(a, b); length += flat; int parts = Math.Max(1, (int)Math.Ceiling(flat / Long)); double edge = run.Min(e => how[e]), least = run.Min(e => Math.Min(edges[e].A.Z, edges[e].B.Z)), most = run.Max(e => Math.Max(edges[e].A.Z, edges[e].B.Z)), reach = run.Max(e => top[e]);
            for (int p = 0; p < parts; p++)
            {
                Vector3f On(int q) => q == 0 ? a : q == parts ? b : new((float)Math.Round(a.X + (b.X - a.X) * (double)q / parts), (float)Math.Round(a.Y + (b.Y - a.Y) * (double)q / parts), (float)Math.Round(a.Z + (b.Z - a.Z) * (double)q / parts));
                var l = On(p); var r = On(p + 1); double low = (parts == 1 ? least : Math.Min(l.Z, r.Z)) - Under, high = Math.Max(reach, (parts == 1 ? most : Math.Max(l.Z, r.Z)) + Jump) + Spare; int bands = (int)Math.Ceiling((high - low) / Tall);
                for (int k = 0; k < bands; k++)
                {
                    float z0 = (float)Math.Round(low + (high - low) * k / bands), z1 = (float)Math.Round(low + (high - low) * (k + 1) / bands);
                    walls.Add(new([l with { Z = z1 }, r with { Z = z1 }, r with { Z = z0 }, l with { Z = z0 }]) { Edge = z0 >= most + Jump + 24 ? 3 : (int)edge });
                }
            }
        }
        Last = (walls.Count, length, ways, lost, seen);
        return walls;

        int Row(double v, double from) => (int)Math.Floor((v - from) / Cell);
        (double X, double Y) Mid(int c) => (x0 + (c % w + 0.5) * Cell, y0 + (c / w + 0.5) * Cell);
        void Reach(int k) { if (there[k]) return; there[k] = true; if (!nodes[k].Harm) queue.Enqueue(k); }
        // An upright face stands in every square its foot line crosses.
        void Upright(Vector3f a, Vector3f b, Vector3f c)
        {
            float lo = Math.Min(a.Z, Math.Min(b.Z, c.Z)), hi = Math.Max(a.Z, Math.Max(b.Z, c.Z)); if (hi - lo < 24) return;
            var (p, q) = Flat(a, b) >= Flat(b, c) && Flat(a, b) >= Flat(a, c) ? (a, b) : Flat(b, c) >= Flat(a, c) ? (b, c) : (a, c); int steps = (int)Math.Ceiling(Flat(p, q) / 8) + 1;
            for (int k = 0; k <= steps; k++) { var list = upright[At(p.X + (q.X - p.X) * (double)k / steps, p.Y + (q.Y - p.Y) * (double)k / steps)] ??= []; if (!list.Contains((lo, hi))) list.Add((lo, hi)); }
        }
        bool Empty(int c) => over[c]?.TrueForAll(m => nodes[m].Loose) ?? true;
        // (Slantwise past a wall's corner: it stands in one of the two squares beside the step.)
        bool Stopped(int from, int to, double z)
        {
            bool In(int c) => upright[c]?.Any(u => z > u.Lo && z < u.Hi) ?? false;
            if (In(to) || Empty(to) && In(from)) return true;
            int di = to % w - from % w, dj = to / w - from / w; return di != 0 && dj != 0 && (Empty(to) ? In(from + di) || In(from + dj * w) : In(from + di) && In(from + dj * w));
        }
        void Leave(int from, int to, double z)
        {
            bool fresh = out_.Add((from, to)), any = false; int fi = from % w, fj = from / w, ti = to % w, tj = to / w;
            for (int j = Math.Min(fj, tj) - 1; j <= Math.Max(fj, tj) + 1; j++) for (int i = Math.Min(fi, ti) - 1; i <= Math.Max(fi, ti) + 1; i++)
            {
                if (i < 0 || j < 0 || i >= w || j >= h || !byCell.TryGetValue(i + w * j, out var l)) continue;
                foreach (int e in l) { any = true; if (by == 3 && z > top[e]) top[e] = z; if (top[e] != double.MinValue) how[e] = by; }
            }
            if (fresh) { ways++; if (!any) lost++; var (ox, oy) = Mid(to); (any ? Matched : Unmatched)?.Add(new((float)ox, (float)oy, (float)z)); }
        }
    }

    private static double Flat(Vector3f a, Vector3f b) => Math.Sqrt((b.X - a.X) * (double)(b.X - a.X) + (b.Y - a.Y) * (double)(b.Y - a.Y));

    /// <summary>The edges of the ground with nothing beyond them at any depth, in their own face's direction (counter-clockwise from above).
    /// A slit he runs over is none.</summary>
    private static List<(Vector3f A, Vector3f B)> OuterEdges(IReadOnlyList<(Vector3f[] Corners, bool Harm, bool Loose)> solid)
    {
        static double Turn(Vector3f[] c) { double s = 0; for (int k = 0; k < c.Length; k++) { var (p, q) = (c[k], c[(k + 1) % c.Length]); s += p.X * (double)q.Y - p.Y * (double)q.X; } return s; }
        const int G = 128; var by = new Dictionary<(int, int), List<Vector3f[]>>();
        foreach (var (f, _, _) in solid.Where(q => !q.Loose))
            for (int i = (int)Math.Floor(f.Min(v => v.X) / G); i <= (int)Math.Floor(f.Max(v => v.X) / G); i++) for (int j = (int)Math.Floor(f.Min(v => v.Y) / G); j <= (int)Math.Floor(f.Max(v => v.Y) / G); j++)
            { if (!by.TryGetValue((i, j), out var l)) by[(i, j)] = l = []; l.Add(f); }
        bool Any(double x, double y, double z, double drop)
        {
            foreach (var f in by.GetValueOrDefault(((int)Math.Floor(x / G), (int)Math.Floor(y / G))) ?? []) for (int t = 2; t < f.Length; t++)
            {
                var (a, b, c) = (f[0], f[t - 1], f[t]); double det = (b.X - a.X) * (double)(c.Y - a.Y) - (b.Y - a.Y) * (double)(c.X - a.X); if (Math.Abs(det) < 1e-6) continue;
                double u = ((x - a.X) * (c.Y - a.Y) - (y - a.Y) * (c.X - a.X)) / det, v = ((b.X - a.X) * (y - a.Y) - (b.Y - a.Y) * (x - a.X)) / det; if (u < -0.001 || v < -0.001 || u + v > 1.001) continue;
                double at = a.Z + u * (b.Z - a.Z) + v * (c.Z - a.Z); if (at > z - drop) return true;
            }
            return false;
        }
        var edges = new List<(Vector3f A, Vector3f B)>();
        foreach (var (f, _, loose) in solid)
        {
            double turn = Turn(f); if (Math.Abs(turn) < 60 || loose) continue;
            for (int k = 0; k < f.Length; k++)
            {
                var (a, b) = turn > 0 ? (f[k], f[(k + 1) % f.Length]) : (f[(k + 1) % f.Length], f[k]); double l = Flat(a, b); if (l < 2) continue;
                double ox = (b.Y - a.Y) / l, oy = -(b.X - a.X) / l; int steps = Math.Max(2, (int)Math.Ceiling(l / 12)), from = -1; bool slit = true;
                bool Beyond(double t, double o, double drop) => Any(a.X + (b.X - a.X) * t + ox * o, a.Y + (b.Y - a.Y) * t + oy * o, a.Z + (b.Z - a.Z) * t, drop);
                Vector3f On(double t) => t <= 0 ? a : t >= 1 ? b : new((float)Math.Round(a.X + (b.X - a.X) * t), (float)Math.Round(a.Y + (b.Y - a.Y) * t), (float)Math.Round(a.Z + (b.Z - a.Z) * t));
                // Only its open stretches, a little longer than they are, so that two walls meet where the edge bends inwards.
                for (int n = 0; n <= steps; n++)
                {
                    double t = (n + 0.5) / steps; bool open = n < steps && !Beyond(t, 12, double.MaxValue);
                    if (open) { if (from < 0) { from = n; slit = true; } slit = slit && (Beyond(t, 24, 60) || Beyond(t, 36, 60)); }
                    else if (from >= 0)
                    {
                        double t0 = from / (double)steps - 14 / l, t1 = n / (double)steps + 14 / l; if (t0 * l < 20) t0 = 0; if ((1 - t1) * l < 20) t1 = 1;
                        if (!slit && ((n - from) * l / steps > 20 || n - from == steps)) edges.Add((On(t0), On(t1))); from = -1;
                    }
                }
            }
        }
        // (Of two floors that end above each other, a sea and its bed, the upper one says where the wall stands.)
        return [.. edges.GroupBy(e => (e.A.X, e.A.Y, e.B.X, e.B.Y)).Select(g => g.MaxBy(e => e.A.Z + e.B.Z))];
    }
}
