using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Generation;

/// <summary>Cuts a whole room out of a real level (<see cref="PlaceDefinition"/>): the floor of its rooms up to and a little
/// past its narrow places, everything that stands round and faces that floor, and the edge the made land joins.</summary>
internal static class PlaceCutter
{
    public sealed record Result(List<int> Faces, List<Edge> Outline, List<PlaceOpening> Openings, PlaceRim[] Rim, double Base, (double X, double Y) Middle, bool[] InSet, List<int> Nodes);
    /// <summary>One edge of the outline, counter-clockwise: its corners across, the lowest floor's and the highest edge's
    /// height at each, whether the place's floor ends in it with nothing standing on it, and whether its level's floor goes on.</summary>
    public readonly record struct Edge((int X, int Y) A, (int X, int Y) B, double TopA, double TopB, double FloorA, double FloorB, bool Floor, bool On);

    public static Result? Cut(PlaceFinder find, PlaceDefinition def, Action<string>? why = null)
    {
        var level = find.Level;
        var set = new bool[find.Nodes.Count];
        var rooms = new HashSet<int>();
        foreach (var (x, y, z) in def.Rooms)
        {
            int n = find.NodeAt(x, y, z);
            if (n < 0) { why?.Invoke($"no floor at {x},{y},{z}"); return null; }
            rooms.Add(find.Region[n]);
        }
        var nodes = new List<int>();
        for (int n = 0; n < set.Length; n++) if (rooms.Contains(find.Region[n])) { set[n] = true; nodes.Add(n); }
        double floorZ = Median(nodes.Select(n => (double)find.Nodes[n].Z));
        // A little past the narrow places, over the floor that goes on.
        var past = new Dictionary<int, double>();
        var queue = new PriorityQueue<int, double>();
        foreach (int n in nodes) if (find.Near[n].Any(m => !set[m])) { past[n] = 0; queue.Enqueue(n, 0); }
        while (queue.TryDequeue(out int n, out double d))
        {
            if (d > past[n]) continue;
            foreach (int m in find.Near[n])
                if (!rooms.Contains(find.Region[m]) && d + PlaceFinder.Cell <= def.Past && (!past.TryGetValue(m, out double e) || d + PlaceFinder.Cell < e)) { past[m] = d + PlaceFinder.Cell; queue.Enqueue(m, past[m]); }
        }
        foreach (int n in past.Keys.Order()) if (!set[n]) { set[n] = true; nodes.Add(n); }
        // Every face by the floor it stands on or looks at: a floor face by the floor points on it, any other by the
        // floor nearest the point in front of it.
        var on = new Dictionary<int, (int In, int Out)>();
        for (int n = 0; n < set.Length; n++) { var c = on.GetValueOrDefault(find.Nodes[n].Face); on[find.Nodes[n].Face] = set[n] ? (c.In + 1, c.Out) : (c.In, c.Out + 1); }
        var inSet = new bool[level.Faces.Count];
        int reach = (int)Math.Ceiling(def.Reach / PlaceFinder.Cell);
        for (int f = 0; f < level.Faces.Count; f++)
        {
            var face = level.Faces[f];
            var c = face.Corners;
            double x = c.Average(p => p.X), y = c.Average(p => p.Y), z = c.Average(p => p.Z), lo = c.Min(p => p.Z), hi = c.Max(p => p.Z);
            if (def.Top > 0 && z > floorZ + def.Top || def.Without.Any(w => (x - w.X) * (x - w.X) + (y - w.Y) * (y - w.Y) < w.R * (double)w.R)) continue;
            if (on.TryGetValue(f, out var count) && count.In + count.Out >= 2) { inSet[f] = count.In >= count.Out; continue; }
            var (nx, ny, nz) = Front(face, level.UpSign);
            // From a little in front of the face: the nearest floor, the floors at other heights counted farther.
            double qx = x + 30 * nx, qy = y + 30 * ny;
            int ci = (int)((qx - find.X0) / PlaceFinder.Cell), cj = (int)((qy - find.Y0) / PlaceFinder.Cell);
            double best = def.Reach; bool mine = false;
            for (int ring = 0; ring <= reach && ring * PlaceFinder.Cell - PlaceFinder.Cell <= best; ring++)
                for (int j = cj - ring; j <= cj + ring; j++)
                    for (int i = ci - ring; i <= ci + ring; i += Math.Abs(j - cj) == ring ? 1 : Math.Max(1, 2 * ring))
                        foreach (int n in find.At(i, j))
                        {
                            var p = find.Pos(n);
                            // A floor above the face, or far under its foot, is not what it belongs to.
                            double up = Math.Max(0, p.Z - hi - 40), down = Math.Max(0, lo - p.Z - 300);
                            double d = Math.Sqrt((p.X - qx) * (p.X - qx) + (p.Y - qy) * (p.Y - qy)) + 2 * up + 0.5 * down;
                            // (What the floor point is behind: a wall's back.)
                            if (nx * (p.X - x) + ny * (p.Y - y) + nz * (p.Z + 60 - z) < -40 && !face.TwoSided) d += 200;
                            if (d < best || d == best && set[n]) { best = d; mine = set[n]; }
                        }
            inSet[f] = mine && best < def.Reach;
        }
        var kept = Enumerable.Range(0, level.Faces.Count).Where(f => inSet[f]).ToList();
        if (kept.Count < 12) { why?.Invoke("too few faces"); return null; }
        // Floor its rooms shut in but another room's points claimed (a corner behind a pillar, the foot of a wall): the level's own
        // faces there are the place's too, until nothing is open inside it.
        for (int pass = 0; pass < 6; pass++)
        {
            var more = Fill(level, kept, inSet, find, set, def, floorZ);
            if (more.Count == 0) break;
            foreach (int f in more) inSet[f] = true;
            kept = Enumerable.Range(0, level.Faces.Count).Where(f => inSet[f]).ToList();
        }
        foreach (int f in Loose(level, kept, find, set, floorZ)) inSet[f] = false;
        kept = kept.Where(f => inSet[f]).ToList();
        var walk = Outline(level, kept, inSet, out string? wrong);
        if (walk == null) { why?.Invoke(wrong ?? "no outline"); return null; }
        var middle = (X: (walk.Min(e => (double)e.A.X) + walk.Max(e => (double)e.A.X)) / 2, Y: (walk.Min(e => (double)e.A.Y) + walk.Max(e => (double)e.A.Y)) / 2);
        var (rim, openings) = Rim(walk, find, nodes, def);
        if (def.Kind != PlaceKind.Hall && Tops(level, inSet, on.Keys, [.. walk.Select(e => ((double)e.A.X, (double)e.A.Y))], def, floorZ) is { Count: > 0 } tops)
        {
            why?.Invoke($"{tops.Count} faces of its buildings' tops taken too");
            foreach (int f in tops) inSet[f] = true;
            kept = [.. kept, .. tops];
        }
        return new(kept, walk, openings, rim, floorZ, middle, inSet, nodes);
    }

    /// <summary>The level's faces that close the gaps shut in by what is kept, seen from above: at every open spot the one that looks up
    /// nearest the height of the place's floor there.</summary>
    private static HashSet<int> Fill(PlaceLevel level, List<int> kept, bool[] inSet, PlaceFinder find, bool[] set, PlaceDefinition def, double floorZ)
    {
        const double cell = 8;
        double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
        foreach (int f in kept) foreach (var c in level.Faces[f].Corners) { x0 = Math.Min(x0, c.X); x1 = Math.Max(x1, c.X); y0 = Math.Min(y0, c.Y); y1 = Math.Max(y1, c.Y); }
        x0 -= 2 * cell; y0 -= 2 * cell;
        int nx = (int)((x1 - x0) / cell) + 4, ny = (int)((y1 - y0) / cell) + 4;
        // Every spot a face lies over, with its height there.
        void Over(Vector3f[] c, Action<int, double> each)
        {
            for (int t = 2; t < c.Length; t++)
            {
                var (a, b, d) = (c[0], c[t - 1], c[t]);
                double area = (b.X - a.X) * (double)(d.Y - a.Y) - (b.Y - a.Y) * (double)(d.X - a.X); if (Math.Abs(area) < 1) continue;
                int i0 = Math.Max(0, (int)((Math.Min(a.X, Math.Min(b.X, d.X)) - x0) / cell)), i1 = Math.Min(nx - 1, (int)((Math.Max(a.X, Math.Max(b.X, d.X)) - x0) / cell) + 1);
                int j0 = Math.Max(0, (int)((Math.Min(a.Y, Math.Min(b.Y, d.Y)) - y0) / cell)), j1 = Math.Min(ny - 1, (int)((Math.Max(a.Y, Math.Max(b.Y, d.Y)) - y0) / cell) + 1);
                for (int j = j0; j <= j1; j++)
                    for (int i = i0; i <= i1; i++)
                    {
                        double x = x0 + i * cell, y = y0 + j * cell;
                        double w = ((b.X - a.X) * (y - a.Y) - (b.Y - a.Y) * (x - a.X)) / area, v = ((x - a.X) * (d.Y - a.Y) - (y - a.Y) * (d.X - a.X)) / area;
                        if (w < -0.001 || v < -0.001 || w + v > 1.001) continue;
                        each(j * nx + i, a.Z + v * (b.Z - a.Z) + w * (d.Z - a.Z));
                    }
            }
        }
        bool Shows(int f, double least) => level.UpSign * SceneryCutter.Up(level.Faces[f].Corners, level.Faces[f].FrontReversed) > least || level.Faces[f].TwoSided;
        var on = new bool[nx * ny];
        foreach (int f in kept) if (Shows(f, 0.02)) Over(level.Faces[f].Corners, (at, _) => on[at] = true);
        // Open ground joined to the outside is outside.
        var outside = new bool[nx * ny]; var queue = new Queue<int>();
        void Go(int at) { if (!on[at] && !outside[at]) { outside[at] = true; queue.Enqueue(at); } }
        for (int i = 0; i < nx; i++) { Go(i); Go((ny - 1) * nx + i); }
        for (int j = 0; j < ny; j++) { Go(j * nx); Go(j * nx + nx - 1); }
        while (queue.TryDequeue(out int at))
        {
            int i = at % nx, j = at / nx;
            if (i > 0) Go(at - 1); if (i < nx - 1) Go(at + 1); if (j > 0) Go(at - nx); if (j < ny - 1) Go(at + nx);
        }
        var best = new Dictionary<int, (double Off, int Face)>();
        for (int f = 0; f < level.Faces.Count; f++)
        {
            if (inSet[f] || !Shows(f, 0.3)) continue;
            var c = level.Faces[f].Corners; double x = c.Average(p => p.X), y = c.Average(p => p.Y), z = c.Average(p => p.Z);
            if (def.Top > 0 && z > floorZ + def.Top || def.Without.Any(w => (x - w.X) * (x - w.X) + (y - w.Y) * (y - w.Y) < w.R * (double)w.R)) continue;
            if (c.Max(p => p.X) < x0 || c.Min(p => p.X) > x1 || c.Max(p => p.Y) < y0 || c.Min(p => p.Y) > y1) continue;
            Over(c, (at, h) =>
            {
                if (on[at] || outside[at]) return;
                double px = x0 + at % nx * cell, py = y0 + at / nx * cell, near = double.MaxValue, floor = floorZ;
                int ci = (int)((px - find.X0) / PlaceFinder.Cell), cj = (int)((py - find.Y0) / PlaceFinder.Cell);
                for (int j = cj - 3; j <= cj + 3; j++) for (int i = ci - 3; i <= ci + 3; i++) foreach (int n in find.At(i, j))
                {
                    if (!set[n]) continue;
                    var p = find.Pos(n); double d = (p.X - px) * (p.X - px) + (p.Y - py) * (p.Y - py);
                    if (d < near) { near = d; floor = p.Z; }
                }
                double off = Math.Abs(h - floor);
                if (!best.TryGetValue(at, out var b) || off < b.Off || off == b.Off && f < b.Face) best[at] = (off, f);
            });
        }
        return [.. best.Values.Select(b => b.Face)];
    }

    /// <summary>The rest of the buildings that stand in it: from every built face taken well above the floor, the built faces that go on from
    /// its edges (the tiles over a gate's eaves, a tower's far side and its cap), as long as they are up in the air and over the place
    /// or close by it. A roof is nearer another room's floor than this one's, so the floors alone leave it out.</summary>
    private static List<int> Tops(PlaceLevel level, bool[] inSet, IEnumerable<int> floors, (double, double)[] outline, PlaceDefinition def, double floorZ)
    {
        const double low = 110, beside = 140;
        static (int, int, int) K(Vector3f v) => ((int)MathF.Round(v.X), (int)MathF.Round(v.Y), (int)MathF.Round(v.Z));
        var walked = floors.ToHashSet();
        bool Built(int f) => TextureRoles.RoleOf(level.RoleKey, level.Faces[f].Picture) is TextureRole.Roof or TextureRole.Trim or TextureRole.Wall or TextureRole.Wood or TextureRole.Feature or TextureRole.Piece;
        bool Takes(int f)
        {
            var c = level.Faces[f].Corners; double x = c.Average(p => p.X), y = c.Average(p => p.Y);
            return !walked.Contains(f) && c.Min(p => p.Z) > floorZ + low && (def.Top <= 0 || c.Average(p => p.Z) <= floorZ + def.Top) && Built(f)
                && !def.Without.Any(w => (x - w.X) * (x - w.X) + (y - w.Y) * (y - w.Y) < w.R * (double)w.R) && TerrainHull.Distance(outline, x, y) < beside;
        }
        var sides = new Dictionary<((int, int, int), (int, int, int)), List<int>>();
        IEnumerable<((int, int, int), (int, int, int))> Sides(int f)
        {
            var c = level.Faces[f].Corners;
            for (int k = 0; k < c.Length; k++) { var (a, b) = (K(c[k]), K(c[(k + 1) % c.Length])); if (a != b) yield return a.CompareTo(b) < 0 ? (a, b) : (b, a); }
        }
        var open = new List<int>(); int most = 0;
        for (int f = 0; f < level.Faces.Count; f++)
        {
            if (inSet[f]) { most++; if (level.Faces[f].Corners.Max(p => p.Z) > floorZ + low && Built(f)) open.Add(f); }
            else if (!Takes(f)) continue;
            foreach (var side in Sides(f)) (sides.TryGetValue(side, out var of) ? of : sides[side] = []).Add(f);
        }
        var got = new List<int>(); var seen = open.ToHashSet(); var queue = new Queue<int>(open);
        while (queue.TryDequeue(out int f) && got.Count < 0.4 * most)
            foreach (var side in Sides(f)) foreach (int o in sides.GetValueOrDefault(side) ?? []) if (!inSet[o] && seen.Add(o)) { got.Add(o); queue.Enqueue(o); }
        return got;
    }

    /// <summary>What hangs in the air once the rest of its building is left behind (a spire without its tower): faces joined corner to
    /// corner that neither reach down to the floor nor touch anything that does.</summary>
    private static List<int> Loose(PlaceLevel level, List<int> kept, PlaceFinder find, bool[] set, double floorZ)
    {
        var parent = Enumerable.Range(0, kept.Count).ToArray();
        int Find(int a) { while (parent[a] != a) { parent[a] = parent[parent[a]]; a = parent[a]; } return a; }
        var corner = new Dictionary<(int, int, int), int>();
        for (int k = 0; k < kept.Count; k++)
            foreach (var c in level.Faces[kept[k]].Corners)
            {
                var key = ((int)MathF.Round(c.X), (int)MathF.Round(c.Y), (int)MathF.Round(c.Z));
                if (corner.TryGetValue(key, out int other)) parent[Find(k)] = Find(other); else corner[key] = k;
            }
        var parts = Enumerable.Range(0, kept.Count).GroupBy(Find).Select(g => g.Select(k => kept[k]).ToList()).ToList();
        if (parts.Count < 2) return [];
        double Floor(double x, double y)
        {
            double near = double.MaxValue, floor = floorZ;
            int ci = (int)((x - find.X0) / PlaceFinder.Cell), cj = (int)((y - find.Y0) / PlaceFinder.Cell);
            for (int j = cj - 8; j <= cj + 8; j++) for (int i = ci - 8; i <= ci + 8; i++) foreach (int n in find.At(i, j))
            {
                if (!set[n]) continue;
                var p = find.Pos(n); double d = (p.X - x) * (p.X - x) + (p.Y - y) * (p.Y - y);
                if (d < near) { near = d; floor = p.Z; }
            }
            return floor;
        }
        var stands = parts.Select(part => part.Any(f => level.Faces[f].Corners.Any(c => c.Z < Floor(c.X, c.Y) + 60))).ToArray();
        // (Level by level: what touches something that stands, stands.)
        for (bool more = true; more;)
        {
            more = false;
            for (int k = 0; k < parts.Count; k++)
            {
                if (stands[k] || !Enumerable.Range(0, parts.Count).Any(o => stands[o] && Touch(parts[k], parts[o]))) continue;
                stands[k] = more = true;
            }
        }
        return [.. Enumerable.Range(0, parts.Count).Where(k => !stands[k]).SelectMany(k => parts[k])];

        bool Touch(List<int> a, List<int> b) => a.Any(f => b.Any(g => Near(level.Faces[f].Corners, level.Faces[g].Corners) || Near(level.Faces[g].Corners, level.Faces[f].Corners)));
        // A corner of the one on (within 14 of) the other's plane and inside its edges.
        static bool Near(Vector3f[] corners, Vector3f[] face)
        {
            const float gap = 14;
            for (int t = 2; t < face.Length; t++)
            {
                var (p, q, r) = (face[0], face[t - 1], face[t]);
                double ux = q.X - p.X, uy = q.Y - p.Y, uz = q.Z - p.Z, vx = r.X - p.X, vy = r.Y - p.Y, vz = r.Z - p.Z;
                double nx = uy * vz - uz * vy, ny = uz * vx - ux * vz, nz = ux * vy - uy * vx, len = Math.Sqrt(nx * nx + ny * ny + nz * nz);
                if (len < 1) continue;
                double uu = ux * ux + uy * uy + uz * uz, uv = ux * vx + uy * vy + uz * vz, vv = vx * vx + vy * vy + vz * vz, det = uu * vv - uv * uv;
                foreach (var c in corners)
                {
                    double wx = c.X - p.X, wy = c.Y - p.Y, wz = c.Z - p.Z;
                    if (Math.Abs(wx * nx + wy * ny + wz * nz) / len > gap) continue;
                    double wu = wx * ux + wy * uy + wz * uz, wv = wx * vx + wy * vy + wz * vz, s = (vv * wu - uv * wv) / det, m = (uu * wv - uv * wu) / det;
                    if (s >= -0.05 && m >= -0.05 && s + m <= 1.05) return true;
                }
            }
            return false;
        }
    }

    private static double Median(IEnumerable<double> v) { var s = v.Order().ToList(); return s.Count == 0 ? 0 : s[s.Count / 2]; }

    /// <summary>The way a face looks (unit).</summary>
    public static (double X, double Y, double Z) Front(CutFace f, int upSign)
    {
        double nx = 0, ny = 0, nz = 0; var p = f.Corners;
        for (int k = 0; k < p.Length; k++)
        {
            var a = p[k]; var b = p[(k + 1) % p.Length];
            nx += (a.Y - b.Y) * (double)(a.Z + b.Z); ny += (a.Z - b.Z) * (double)(a.X + b.X); nz += (a.X - b.X) * (double)(a.Y + b.Y);
        }
        double len = Math.Sqrt(nx * nx + ny * ny + nz * nz); if (len <= 0) return (0, 0, 0);
        double s = (f.FrontReversed ? -upSign : upSign) / len;
        return (nx * s, ny * s, nz * s);
    }

    private readonly record struct Side(Vector3f A, Vector3f B, bool Floor);

    /// <summary>The outline of what is kept as seen from above: every edge laid flat, cut where they cross, walked round the
    /// outside counter-clockwise.</summary>
    private static List<Edge>? Outline(PlaceLevel level, List<int> kept, bool[] inSet, out string? wrong)
    {
        wrong = null;
        static (int X, int Y) K(Vector3f v) => ((int)MathF.Round(v.X), (int)MathF.Round(v.Y));
        var sides = new List<Side>();
        foreach (int f in kept)
        {
            var c = level.Faces[f].Corners;
            bool floor = level.UpSign * SceneryCutter.Up(c, level.Faces[f].FrontReversed) >= 0.7;
            for (int k = 0; k < c.Length; k++) if (K(c[k]) != K(c[(k + 1) % c.Length])) sides.Add(new(c[k], c[(k + 1) % c.Length], floor));
        }
        // The level's floor beyond: its edges at their height.
        var beyond = new HashSet<((int, int, int), (int, int, int))>();
        static (int, int, int) K3(Vector3f v) => ((int)MathF.Round(v.X), (int)MathF.Round(v.Y), (int)MathF.Round(v.Z));
        for (int f = 0; f < level.Faces.Count; f++)
        {
            if (inSet[f]) continue;
            var c = level.Faces[f].Corners;
            if (level.UpSign * SceneryCutter.Up(c, level.Faces[f].FrontReversed) < 0.6) continue;
            for (int k = 0; k < c.Length; k++) { var (a, b) = (K3(c[k]), K3(c[(k + 1) % c.Length])); beyond.Add(a.CompareTo(b) < 0 ? (a, b) : (b, a)); }
        }
        // The flat lines, once each, and the points on them.
        var lines = new Dictionary<((int X, int Y) A, (int X, int Y) B), List<Side>>();
        foreach (var s in sides) { var (a, b) = (K(s.A), K(s.B)); var key = a.CompareTo(b) < 0 ? (a, b) : (b, a); if (!lines.TryGetValue(key, out var l)) lines[key] = l = []; l.Add(s); }
        var keys = lines.Keys.OrderBy(k => k).ToList();
        // Cut where they cross or a corner lies on them, in sixteenths of a unit, again until none does (a rounded crossing
        // may lie a hair on the other side of a third line).
        const int Fine = 16, G = 128 * Fine;
        var work = new Dictionary<((int X, int Y) A, (int X, int Y) B), HashSet<int>>();
        for (int i = 0; i < keys.Count; i++) work[((keys[i].A.X * Fine, keys[i].A.Y * Fine), (keys[i].B.X * Fine, keys[i].B.Y * Fine))] = [i];
        for (int pass = 0; pass < 8; pass++)
        {
            var now = work.Keys.OrderBy(k => k).ToList();
            var grid = new Dictionary<(int, int), List<int>>();
            for (int i = 0; i < now.Count; i++)
            {
                var (a, b) = now[i];
                for (int gx = Math.Min(a.X, b.X) / G; gx <= Math.Max(a.X, b.X) / G; gx++) for (int gy = Math.Min(a.Y, b.Y) / G; gy <= Math.Max(a.Y, b.Y) / G; gy++)
                    { if (!grid.TryGetValue((gx, gy), out var l)) grid[(gx, gy)] = l = []; l.Add(i); }
            }
            var cuts = new HashSet<(double T, (int X, int Y) P)>?[now.Count];
            // (The first pass joins a corner to a line within a unit of it, as the games' own rounding leaves them; later ones a hair.)
            double close = pass == 0 ? Fine * Fine : 2.0;
            void Touch(int i, (int X, int Y) p)
            {
                var (a, b) = now[i];
                if (p == a || p == b) return;
                double ex = b.X - a.X, ey = b.Y - a.Y, l2 = ex * ex + ey * ey, t = ((p.X - a.X) * ex + (p.Y - a.Y) * ey) / l2;
                if (t <= 0 || t >= 1) return;
                double dx = a.X + ex * t - p.X, dy = a.Y + ey * t - p.Y;
                if (dx * dx + dy * dy <= close) (cuts[i] ??= []).Add((t, p));
            }
            foreach (var cell in grid.OrderBy(g => g.Key).Select(g => g.Value))
                for (int p = 0; p < cell.Count; p++)
                    for (int q = p + 1; q < cell.Count; q++)
                    {
                        int i = cell[p], j = cell[q];
                        var (a, b) = now[i]; var (c, d) = now[j];
                        Touch(i, c); Touch(i, d); Touch(j, a); Touch(j, b);
                        double rx = b.X - a.X, ry = b.Y - a.Y, sx = d.X - c.X, sy = d.Y - c.Y, det = rx * sy - ry * sx;
                        if (Math.Abs(det) < 1e-9 || a == c || a == d || b == c || b == d) continue;
                        double t = ((c.X - a.X) * sy - (c.Y - a.Y) * sx) / det, u = ((c.X - a.X) * ry - (c.Y - a.Y) * rx) / det;
                        if (t <= 0 || t >= 1 || u <= 0 || u >= 1) continue;
                        var at = ((int)Math.Round(a.X + rx * t), (int)Math.Round(a.Y + ry * t));
                        (cuts[i] ??= []).Add((t, at)); (cuts[j] ??= []).Add((u, at));
                    }
            if (cuts.All(c => c == null)) break;
            var after = new Dictionary<((int X, int Y) A, (int X, int Y) B), HashSet<int>>();
            for (int i = 0; i < now.Count; i++)
            {
                var on = new List<(int X, int Y)> { now[i].A };
                foreach (var c in cuts[i]?.OrderBy(c => c.T).ThenBy(c => c.P) ?? Enumerable.Empty<(double T, (int X, int Y) P)>()) on.Add(c.P);
                on.Add(now[i].B);
                for (int k = 0; k + 1 < on.Count; k++)
                {
                    if (on[k] == on[k + 1]) continue;
                    var key = on[k].CompareTo(on[k + 1]) < 0 ? (on[k], on[k + 1]) : (on[k + 1], on[k]);
                    if (!after.TryGetValue(key, out var l)) after[key] = l = [];
                    l.UnionWith(work[now[i]]);
                }
            }
            work = after;
        }
        var next = new Dictionary<(int X, int Y), HashSet<(int X, int Y)>>();
        foreach (var (a, b) in work.Keys)
        {
            if (!next.TryGetValue(a, out var l)) next[a] = l = []; l.Add(b);
            if (!next.TryGetValue(b, out l)) next[b] = l = []; l.Add(a);
        }
        // Each joined piece of the drawing walked round its outside; the one that takes in most is the place.
        var seen = new HashSet<(int X, int Y)>();
        List<(int X, int Y)>? best = null; double bestArea = 0;
        foreach (var start in next.Keys.OrderBy(k => k))
        {
            if (!seen.Add(start)) continue;
            var stack = new Stack<(int X, int Y)>(); stack.Push(start); var group = new List<(int X, int Y)> { start };
            while (stack.Count > 0) foreach (var m in next[stack.Pop()]) if (seen.Add(m)) { stack.Push(m); group.Add(m); }
            if (group.Count < 4) continue;
            var loop = Walk(next, group.Min());
            if (loop == null) continue;
            loop = Clean(loop);
            double area = Area(loop);
            if (area > bestArea) { bestArea = area; best = loop; }
        }
        if (best == null || best.Count < 4) { wrong = "no outline"; return null; }
        // What each edge of it is.
        var result = new List<Edge>();
        for (int k = 0; k < best.Count; k++)
        {
            var a = best[k]; var b = best[(k + 1) % best.Count];
            var key = a.CompareTo(b) < 0 ? (a, b) : (b, a);
            double ta = double.MinValue, tb = double.MinValue, fa = double.MaxValue, fb = double.MaxValue; bool floor = false, on = false;
            foreach (int i in work.GetValueOrDefault(key)?.Order() ?? Enumerable.Empty<int>())
                foreach (var s in lines[keys[i]])
                {
                    double za = At(s, (a.X / (double)Fine, a.Y / (double)Fine)), zb = At(s, (b.X / (double)Fine, b.Y / (double)Fine));
                    if (za + zb > ta + tb) { ta = za; tb = zb; }
                    if (!s.Floor) continue;
                    if (za + zb < fa + fb) { fa = za; fb = zb; }
                    floor = true;
                    var (p, q) = (K3(s.A), K3(s.B));
                    if (beyond.Contains(p.CompareTo(q) < 0 ? (p, q) : (q, p))) on = true;
                }
            if (ta == double.MinValue) { ta = tb = 0; }
            // A floor's edge with something standing on it is a wall's.
            bool open = floor && ta - fa < 24 && tb - fb < 24;
            var (ra, rb) = (((int)Math.Round(a.X / (double)Fine), (int)Math.Round(a.Y / (double)Fine)), ((int)Math.Round(b.X / (double)Fine), (int)Math.Round(b.Y / (double)Fine)));
            if (ra != rb) result.Add(new(ra, rb, ta, tb, floor ? fa : ta, floor ? fb : tb, open, open && on));
        }
        return result;

        static double At(Side s, (double X, double Y) p)
        {
            double ex = s.B.X - s.A.X, ey = s.B.Y - s.A.Y, t = Math.Clamp(((p.X - s.A.X) * ex + (p.Y - s.A.Y) * ey) / (ex * ex + ey * ey), 0, 1);
            return s.A.Z + (s.B.Z - s.A.Z) * t;
        }
    }

    public static double Area(IReadOnlyList<(int X, int Y)> loop)
    {
        double sum = 0;
        for (int k = 0; k < loop.Count; k++) { var a = loop[k]; var b = loop[(k + 1) % loop.Count]; sum += (double)a.X * b.Y - (double)b.X * a.Y; }
        return sum / 2;
    }

    /// <summary>Round the outside of a flat drawing, counter-clockwise, from its leftmost corner: at every corner the way that
    /// turns most to the right.</summary>
    private static List<(int X, int Y)>? Walk(Dictionary<(int X, int Y), HashSet<(int X, int Y)>> next, (int X, int Y) start)
    {
        var loop = new List<(int X, int Y)>();
        var at = start; double heading = -Math.PI / 2; (int X, int Y)? first = null;
        for (int guard = 0; guard < 20000; guard++)
        {
            (int X, int Y)? to = null; double best = double.MaxValue; double turn = heading;
            foreach (var m in next[at].OrderBy(m => m))
            {
                double h = Math.Atan2(m.Y - at.Y, m.X - at.X);
                // The turn from straight back, clockwise first: smallest is the most to the right.
                double t = (h - (heading + Math.PI)) % (2 * Math.PI);
                if (t < 1e-9) t += 2 * Math.PI;
                // (Straight back only where there is no other way.)
                if (loop.Count > 0 && m == loop[^1]) t = 7;
                if (t < best) { best = t; to = m; turn = h; }
            }
            if (to is not { } go) return null;
            if (at == start && first != null && go == first) return loop;
            first ??= go;
            loop.Add(at); at = go; heading = turn;
        }
        return null;
    }

    /// <summary>Without spikes (out and back) and without the bits that hang on by one corner.</summary>
    private static List<(int X, int Y)> Clean(List<(int X, int Y)> loop)
    {
        bool changed = true;
        while (changed && loop.Count > 3)
        {
            changed = false;
            for (int k = 0; k < loop.Count && loop.Count > 3; k++)
            {
                var a = loop[(k + loop.Count - 1) % loop.Count]; var b = loop[k]; var c = loop[(k + 1) % loop.Count];
                if (a == c) { int i = k, j = (k + 1) % loop.Count; loop.RemoveAt(Math.Max(i, j)); loop.RemoveAt(Math.Min(i, j)); changed = true; k--; }
                else if (a == b) { loop.RemoveAt(k); changed = true; k--; }
            }
            var first = new Dictionary<(int X, int Y), int>();
            for (int k = 0; k < loop.Count; k++)
            {
                if (!first.TryGetValue(loop[k], out int j)) { first[loop[k]] = k; continue; }
                var inner = loop.GetRange(j, k - j); var outer = loop.GetRange(k, loop.Count - k).Concat(loop.GetRange(0, j)).ToList();
                loop = Area(inner) >= Area(outer) ? inner : outer;
                changed = true;
                break;
            }
        }
        return loop;
    }

    /// <summary>The edge the made land joins: the outline's corners. A floor's edge at its own height; the land behind a wall a
    /// little under the lower of the tops that meet there, no higher over the floor beside it than the definition's cap; where
    /// a wall meets a floor's edge (a jamb), the floor's height. And the openings: the stretches where the level's floor goes on.</summary>
    private static (PlaceRim[], List<PlaceOpening>) Rim(List<Edge> walk, PlaceFinder find, List<int> nodes, PlaceDefinition def)
    {
        int n = walk.Count;
        var rim = new PlaceRim[n];
        for (int k = 0; k < n; k++)
        {
            var e = walk[k]; var before = walk[(k + n - 1) % n];
            double best = double.MaxValue, floorZ = 0;
            foreach (int m in nodes)
            {
                var p = find.Pos(m);
                double d = (p.X - e.A.X) * (p.X - e.A.X) + (p.Y - e.A.Y) * (p.Y - e.A.Y);
                if (d < best) { best = d; floorZ = p.Z; }
            }
            double z = e.Floor && before.Floor ? Math.Min(e.FloorA, before.FloorB) : e.Floor ? e.FloorA : before.Floor ? before.FloorB
                : Math.Min(Math.Min(e.TopA, before.TopB) - 10, floorZ + def.Cap);
            double top = e.Floor && before.Floor ? z : Math.Max(z, Math.Min((e.Floor ? before.TopB : before.Floor ? e.TopA : Math.Min(e.TopA, before.TopB)) - 10, floorZ + def.Cap));
            rim[k] = new(new(e.A.X, e.A.Y, (float)Math.Round(z)), e.Floor, (float)floorZ, (float)Math.Round(top));
        }
        // The land runs along the edge as a steep bank does, down to the openings' floors: a wall beside an opening is held by the
        // hill it stands in, and its back is not seen from the way there.
        for (int pass = 0; pass < 2; pass++)
            foreach (int step in new[] { 1, -1 })
                for (int s = 0; s < 2 * n; s++)
                {
                    int k = ((step * s) % n + n) % n, b = ((k - step) % n + n) % n;
                    if (walk[k].Floor || walk[(k + n - 1) % n].Floor) continue;
                    double d = Math.Sqrt(Math.Pow(rim[k].At.X - rim[b].At.X, 2) + Math.Pow(rim[k].At.Y - rim[b].At.Y, 2)), most = rim[b].At.Z + 2.4 * d;
                    if (rim[k].At.Z > most && most >= rim[k].FloorZ - 40) rim[k] = rim[k] with { At = rim[k].At with { Z = (float)Math.Round(most) } };
                }
        // Runs of edges the level's floor goes on over; a short stretch of plain floor edge between two is part of the run.
        var on = walk.Select(e => e.On).ToArray();
        double Length(int k) => Math.Sqrt(Math.Pow(walk[k].B.X - walk[k].A.X, 2) + Math.Pow(walk[k].B.Y - walk[k].A.Y, 2));
        for (int k = 0; k < n; k++)
        {
            if (!on[k] || on[(k + 1) % n]) continue;
            double gap = 0; int count = 0;
            while (count < n && !on[(k + 1 + count) % n] && walk[(k + 1 + count) % n].Floor && gap < 120) { gap += Length((k + 1 + count) % n); count++; }
            if (gap < 120 && on[(k + 1 + count) % n]) for (int i = 0; i < count; i++) on[(k + 1 + i) % n] = true;
        }
        var openings = new List<PlaceOpening>();
        int from = Enumerable.Range(0, n).FirstOrDefault(k => !on[k] && on[(k + 1) % n], -1);
        if (from >= 0)
            for (int s = 1; s <= n; s++)
            {
                int start = (from + s) % n;
                if (!on[start]) continue;
                int count = 0;
                while (count < n && on[(start + count) % n]) count++;
                s += count;
                int end = (start + count) % n;
                var a = walk[start].A; var b = walk[end].A;
                double width = Math.Sqrt((b.X - a.X) * (double)(b.X - a.X) + (b.Y - a.Y) * (double)(b.Y - a.Y));
                if (width < 100) continue;
                // (Counter-clockwise: the outside is on the right.)
                double dx = (b.Y - a.Y) / width, dy = -(b.X - a.X) / width, mx = (a.X + b.X) / 2.0, my = (a.Y + b.Y) / 2.0;
                double z = Enumerable.Range(0, count + 1).Average(k => rim[(start + k) % n].At.Z);
                double front = Enumerable.Range(0, count + 1).Max(k => (walk[(start + k) % n].A.X - mx) * dx + (walk[(start + k) % n].A.Y - my) * dy);
                openings.Add(new(start, end, new((float)mx, (float)my, (float)z), (float)width, (float)dx, (float)dy, (float)front));
            }
        return (rim, openings);
    }

    /// <summary>A picture at 8 by 8, red, green, blue: enough to tell which look alike.</summary>
    private static byte[] Thumb(Rgba32[] pixels)
    {
        int size = (int)Math.Sqrt(pixels.Length), step = size / 8; var to = new byte[192];
        for (int j = 0; j < 8; j++) for (int i = 0; i < 8; i++)
        {
            int r = 0, g = 0, b = 0;
            for (int y = 0; y < step; y++) for (int x = 0; x < step; x++) { var p = pixels[(j * step + y) * size + i * step + x]; r += p.R; g += p.G; b += p.B; }
            int k = 3 * (j * 8 + i), n = step * step; to[k] = (byte)(r / n); to[k + 1] = (byte)(g / n); to[k + 2] = (byte)(b / n);
        }
        return to;
    }

    /// <summary>The cut as a place of the library: about a point of open floor near its middle, its pictures named by
    /// <paramref name="picture"/> (one a built level cannot carry: the place's own nearest in colour, by <paramref name="average"/>).</summary>
    public static RealPlace? Make(PlaceFinder find, PlaceDefinition def, Result cut, Func<int, int> picture, Func<int, ColorRgba> average, Action<string>? why = null)
    {
        var level = find.Level;
        // (Floor of its rooms outside its outline is under the new level's land.)
        var round = cut.Outline.Select(e => ((double)e.A.X, (double)e.A.Y)).ToArray();
        cut = cut with { Nodes = [.. cut.Nodes.Where(n => { var p = find.Pos(n); return TerrainHull.Distance(round, p.X, p.Y) < -4; })] };
        if (cut.Nodes.Count == 0) { why?.Invoke("no floor inside its outline"); return null; }
        // What its rooms show under their floors' edges and at their walls' feet, and the cut from above did not take.
        var floorEyes = new List<Vector3f>();
        foreach (int n in cut.Nodes.Where(n => find.Room[n] >= 40).OrderByDescending(n => find.Room[n]).ThenBy(n => n))
        {
            var p = find.Pos(n);
            if (floorEyes.Count < 26 && floorEyes.All(q => Math.Abs(q.X - p.X) + Math.Abs(q.Y - p.Y) + Math.Abs(q.Z - 120 - p.Z) > 380)) floorEyes.Add(new((float)p.X, (float)p.Y, (float)p.Z + 120));
        }
        var have = cut.Faces.ToHashSet(); bool Turned(CutFace f) => level.UpSign < 0 ? !f.FrontReversed : f.FrontReversed;
        var left = Enumerable.Range(0, level.Faces.Count).Where(f => !have.Contains(f) && level.Faces[f].Corners.All(c => TerrainHull.Distance(round, c.X, c.Y) < 6))
            .Select(f => (f, level.Faces[f].Corners, level.Faces[f].TwoSided, Turned(level.Faces[f]))).ToList();
        var behind = PlaceClose.Behind(cut.Faces.Select(f => (level.Faces[f].Corners, level.Faces[f].TwoSided, Turned(level.Faces[f]))), left, floorEyes);
        if (behind.Count > 0) { cut = cut with { Faces = [.. cut.Faces, .. behind.Order()] }; why?.Invoke($"{behind.Count} faces under its floors' edges taken too"); }
        double Over(int f) => level.Faces[f].Corners.Min(c => c.Z) - level.Faces[f].Corners.Max(c => cut.Rim.MinBy(r => (r.At.X - c.X) * (r.At.X - c.X) + (r.At.Y - c.Y) * (r.At.Y - c.Y)).At.Z);
        var stray = PlaceClose.Stray([.. level.Faces.Select(f => f.Corners)], cut.Faces, [.. level.Faces.Select(f => f.TwoSided)], [.. level.Faces.Select(Turned)], floorEyes,
            f => TextureRoles.RoleOf(level.RoleKey, level.Faces[f].Picture) is TextureRole.Rock or TextureRole.Ground or TextureRole.Unknown, Over);
        if (stray.Count > 0) { cut = cut with { Faces = [.. cut.Faces.Where(f => !stray.Contains(f))] }; why?.Invoke($"{stray.Count} faces of rock cut off from below left out"); }
        int middle = cut.Nodes.MaxBy(n => { var p = find.Pos(n); return find.Room[n] - 0.15 * Math.Sqrt(Math.Pow(p.X - cut.Middle.X, 2) + Math.Pow(p.Y - cut.Middle.Y, 2)); });
        var (ox, oy, _) = find.Pos(middle);
        ox = Math.Round(ox); oy = Math.Round(oy);
        Vector3f Local(Vector3f v) => new(v.X - (float)ox, v.Y - (float)oy, v.Z - (float)Math.Round(cut.Base));
        var usable = cut.Faces.Select(f => level.Faces[f].Picture).Distinct().Where(level.Usable).ToList();
        if (usable.Count == 0) { why?.Invoke("no texture a level can carry"); return null; }
        var stand = new Dictionary<int, int>();
        int Picture(int t)
        {
            if (stand.TryGetValue(t, out int to)) return to;
            if (level.Usable(t)) return stand[t] = picture(t);
            var a = average(t);
            return stand[t] = picture(usable.MinBy(u => { var b = average(u); return (a.R - b.R) * (a.R - b.R) + (a.G - b.G) * (a.G - b.G) + (a.B - b.B) * (a.B - b.B); }));
        }
        var thumbs = new Dictionary<int, byte[]>();
        foreach (int t in usable) if (level.Pixels(t) is { } p) thumbs[picture(t)] = Thumb(p);
        var outline = cut.Outline.Select(e => ((double)e.A.X, (double)e.A.Y)).ToArray();
        var faces = new List<SceneryFace>();
        foreach (int f in cut.Faces)
        {
            var face = level.Faces[f];
            var (nx, ny, nz) = Front(face, level.UpSign);
            double x = face.Corners.Average(c => c.X), y = face.Corners.Average(c => c.Y);
            // A wall at the place's edge whose back nothing covers is drawn from behind too: its level never showed it, a new
            // level may (from a hill, from the next place's tower).
            bool back = Math.Abs(nz) < 0.6 && TerrainHull.Distance(outline, x - 40 * nx, y - 40 * ny) > -30
                // (So is the underside of what hangs out over the edge: the land is joined to its rim.)
                || nz <= -0.6 && TerrainHull.Distance(outline, x, y) > -60;
            faces.Add(new(face.Corners.Select(Local).ToArray(), Picture(face.Picture), face.Paint, face.TwoSided || back, level.UpSign < 0 ? !face.FrontReversed : face.FrontReversed, face.Solid) { Order = face.Order });
        }
        // Water, lava or ooze on the floor: dry ground of the place's own (a place's floor is floor all over). Mostly liquid: no place.
        bool Wet(int t) => TextureRoles.RoleOf(level.RoleKey, t) == TextureRole.Liquid || TextureNature.LiquidOf($"{level.RoleKey}:{t}") != null;
        var walked = cut.Nodes.GroupBy(n => level.Faces[find.Nodes[n].Face].Picture).ToDictionary(g => g.Key, g => g.Count());
        int wet = walked.Where(w => Wet(w.Key)).Sum(w => w.Value);
        if (wet * 6 > cut.Nodes.Count) { why?.Invoke($"{100 * wet / cut.Nodes.Count}% of its floor is liquid"); return null; }
        if (cut.Faces.Any(f => Wet(level.Faces[f].Picture)) && walked.Where(w => !Wet(w.Key) && level.Usable(w.Key)).OrderByDescending(w => w.Value).ThenBy(w => w.Key).Select(w => (int?)w.Key).FirstOrDefault() is { } dry)
        {
            var paint = TextureCoherence.Mean(cut.Faces.Where(f => level.Faces[f].Picture == dry).SelectMany(f => level.Faces[f].Paint));
            for (int i = 0; i < cut.Faces.Count; i++)
                if (Wet(level.Faces[cut.Faces[i]].Picture) && SceneryCutter.Up(faces[i].Corners, faces[i].FrontReversed) > 0.7) faces[i] = faces[i] with { Picture = Picture(dry), Paint = [.. faces[i].Paint.Select(_ => paint)], Solid = true };
        }
        var points = cut.Nodes.Select(n => { var p = find.Pos(n); return Local(new((float)p.X, (float)p.Y, (float)p.Z)); }).ToList();
        var shown = usable.ToDictionary(picture, average);
        (faces, int sound, int laid) = PlaceGround.Hold(faces, [.. outline.Select(p => (p.Item1 - ox, p.Item2 - oy))], points, p => shown.GetValueOrDefault(p, new(128, 128, 128)));
        if (sound + laid > 0) why?.Invoke($"{sound} floor faces made solid, ground laid under {laid} cells");
        var roles = usable.ToDictionary(picture, t => TextureRoles.RoleOf(level.RoleKey, t));
        var rim = cut.Rim.Select(r => r with { At = Local(r.At), FloorZ = r.FloorZ - (float)Math.Round(cut.Base), Top = r.Top - (float)Math.Round(cut.Base) }).ToArray();
        // Which openings Spyro gets between: over the place's own floor, both ways.
        var mine = cut.Nodes.ToHashSet();
        var mouths = cut.Openings.Select(o => cut.Nodes.Where(n => { var p = find.Pos(n); return Math.Abs(p.Z - o.Middle.Z) < 70 && Math.Pow(p.X - o.Middle.X, 2) + Math.Pow(p.Y - o.Middle.Y, 2) < Math.Pow(Math.Max(90, 0.5 * o.Width), 2); }).ToList()).ToList();
        // (Uphill only over what he can walk: a steeper floor is a bank.)
        bool Steep(int n) { var f = level.Faces[find.Nodes[n].Face]; return level.UpSign * SceneryCutter.Up(f.Corners, f.FrontReversed) < PlaceWalk.WalkUp; }
        var walk = find.Walk(Steep);
        HashSet<int> Flood(IEnumerable<int> starts)
        {
            var seen = starts.Where(n => walk[n] != null).ToHashSet(); var queue = new Queue<int>(seen);
            while (queue.TryDequeue(out int n)) foreach (int m in walk[n]!) if (mine.Contains(m) && seen.Add(m)) queue.Enqueue(m);
            return seen;
        }
        // Openings that do not lead to the place's middle and back are none; nor are those a wall of the place stands across
        // (one he glides over in its own level). Where it stands across a part, the opening is what is left.
        var inner = Flood([middle]);
        var clear = cut.Openings.Select(o => PlaceGround.Clear(o with { Middle = Local(o.Middle) }, faces)).ToList();
        if (clear.Count(c => c == null) is > 0 and var shut) why?.Invoke($"{shut} of {mouths.Count} openings are walled across");
        var lead = Enumerable.Range(0, mouths.Count).Where(i => clear[i] != null && mouths[i].Any(inner.Contains) && Flood(mouths[i].Where(inner.Contains)).Contains(middle)).ToList();
        if (lead.Count < mouths.Count) why?.Invoke($"{mouths.Count - lead.Count} of {mouths.Count} openings lead nowhere");
        if (lead.Count == 0) return null;
        mouths = [.. lead.Select(i => mouths[i].Where(inner.Contains).ToList())]; var kept = lead.Select(i => clear[i]!).ToList();
        // Whole: its other gateways walled up, its missing backs drawn.
        var shut2 = PlaceClose.Walls(faces, rim, p => roles.GetValueOrDefault(p));
        faces.AddRange(shut2);
        if (shut2.Count > 0) why?.Invoke($"{shut2.Count} faces of wall close its other ways out");
        var tone = TextureCoherence.Mean(faces.Where(f => f.Picture >= 0 && f.Solid && SceneryCutter.Up(f.Corners, f.FrontReversed) > 0.7).SelectMany(f => f.Paint).DefaultIfEmpty(new(128, 128, 128)));
        int under = PlacePits.Lay(faces, [.. outline.Select(p => (p.Item1 - ox, p.Item2 - oy))], [new(0, 0, (float)(find.Pos(middle).Z - Math.Round(cut.Base)))], tone);
        if (under > 0) why?.Invoke($"ground laid under {under} more cells Spyro could fall through");
        List<Vector3f> stands = [.. floorEyes.Select(Local)];
        foreach (var o in kept) foreach (double out1 in new[] { 180.0, 420, 800 }) stands.Add(new((float)(o.Middle.X + (o.Front + out1) * o.Dx), (float)(o.Middle.Y + (o.Front + out1) * o.Dy), o.Middle.Z + 170));
        var both = PlaceClose.Backs(faces, stands);
        for (int f = 0; f < faces.Count; f++) if (both[f]) faces[f] = faces[f] with { TwoSided = true };
        if (both.Contains(true)) why?.Invoke($"{both.Count(b => b)} faces drawn from both sides");
        var floods = mouths.Select(m => Flood(m)).ToList();
        var through = mouths.Select((_, i) => mouths.Select((m, j) => i == j || m.Any(floods[i].Contains) && mouths[i].Any(floods[j].Contains)).ToArray()).ToArray();
        return new RealPlace
        {
            Id = $"{level.Key}:{def.Name}", Name = def.Name, Game = level.Game, Level = level.Level, LevelName = level.Name, Look = def.Look, Kind = def.Kind, Faces = faces, Thumbs = thumbs, Rim = rim,
            Averages = shown, Roles = roles,
            Openings = [.. kept], Through = through, At = new((float)ox, (float)oy, (float)cut.Base),
            Radius = rim.Max(r => MathF.Sqrt(r.At.X * r.At.X + r.At.Y * r.At.Y)),
            Floor = [.. cut.Nodes.Select(n => { var p = find.Pos(n); return (Local(new((float)p.X, (float)p.Y, (float)p.Z)), (float)find.Room[n]); })],
        };
    }
}
