using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Generation;

internal sealed partial class TerrainMesher
{
    /// <summary>Why a place's ground could not be sewn (for the lab).</summary>
    public List<string> PlaceTrouble { get; } = [];

    /// <summary>The sheet's cells beyond the land (levels with places only).</summary>
    private List<int[]>? _voids;

    /// <summary>Small gaps shut in between the lands of parts that lie side by side become land (levels of places have parts close
    /// together all round; from their high floors the gaps showed sky), and so do narrow notches of the land's outer edge.</summary>
    private void Gaps()
    {
        if (_voids is not { Count: > 0 } voids) return;
        Notches(voids);
        var edges = new Dictionary<(int, int), List<int>>();
        for (int f = 0; f < voids.Count; f++)
            for (int k = 0; k < voids[f].Length; k++)
            {
                int a = voids[f][k], b = voids[f][(k + 1) % voids[f].Length]; var key = a < b ? (a, b) : (b, a);
                if (!edges.TryGetValue(key, out var l)) edges[key] = l = [];
                l.Add(f);
            }
        // (An edge on the sheet's own border belongs to one cell only, as one against the land does: told apart by the land's.)
        var land = new HashSet<(int, int)>();
        foreach (var (_, v) in _faces) for (int k = 0; k < v.Length; k++) { int a = v[k], b = v[(k + 1) % v.Length]; land.Add(a < b ? (a, b) : (b, a)); }
        var seen = new bool[voids.Count];
        for (int s = 0; s < voids.Count; s++)
        {
            if (seen[s]) continue;
            var part = new List<int> { s }; seen[s] = true; bool open = false; double area = 0;
            for (int at = 0; at < part.Count; at++)
            {
                var v = voids[part[at]];
                for (int k = 2; k < v.Length; k++) area += Cross(v[0], v[k - 1], v[k]) / 2;
                for (int k = 0; k < v.Length; k++)
                {
                    int a = v[k], b = v[(k + 1) % v.Length]; var key = a < b ? (a, b) : (b, a);
                    if (edges[key].Count == 1 && !land.Contains(key)) open = true;
                    foreach (int g in edges[key]) if (!seen[g]) { seen[g] = true; part.Add(g); }
                }
            }
            if (!open && area < 900_000) foreach (int f in part) _faces.Add((TerrainPlan.Enclosure, voids[f]));
        }
    }

    /// <summary>Beyond the land's outer edge, where no round of <see cref="Notch"/> finds room: land.</summary>
    private void Notches(List<int[]> voids)
    {
        (double X, double Y) Middle(int[] v) => (v.Average(k => _x[k]), v.Average(k => _y[k]));
        const int G = 256; (int, int) Key(double x, double y) => ((int)Math.Floor(x / G), (int)Math.Floor(y / G));
        // The land's edge: corners that both land and void use.
        var used = new HashSet<int>(_faces.SelectMany(f => f.V)); var edge = new Dictionary<(int, int), List<(double X, double Y)>>();
        foreach (int k in voids.SelectMany(v => v).Distinct()) if (used.Contains(k)) { var key = Key(_x[k], _y[k]); if (!edge.TryGetValue(key, out var l)) edge[key] = l = []; l.Add((_x[k], _y[k])); }
        double Nearest(double x, double y, Dictionary<(int, int), List<(double X, double Y)>> of, int rings)
        {
            var (gx, gy) = Key(x, y); double best = double.MaxValue;
            for (int i = gx - rings; i <= gx + rings; i++) for (int j = gy - rings; j <= gy + rings; j++)
                if (of.TryGetValue((i, j), out var l)) foreach (var p in l) best = Math.Min(best, (p.X - x) * (p.X - x) + (p.Y - y) * (p.Y - y));
            return Math.Sqrt(best);
        }
        var room = new Dictionary<(int, int), List<(double X, double Y)>>(); var middles = voids.Select(Middle).ToArray();
        // (Near the sheet's own border there is room beyond it.)
        double x0 = _x.Min() + Notch + 70, x1 = _x.Max() - Notch - 70, y0 = _y.Min() + Notch + 70, y1 = _y.Max() - Notch - 70;
        foreach (var (x, y) in middles) if (Nearest(x, y, edge, 2) >= Notch) { var key = Key(x, y); if (!room.TryGetValue(key, out var l)) room[key] = l = []; l.Add((x, y)); }
        var left = new List<int[]>();
        for (int f = 0; f < voids.Count; f++)
            if (voids[f].All(k => _x[k] > x0 && _y[k] > y0 && _x[k] < x1 && _y[k] < y1) && Nearest(middles[f].X, middles[f].Y, room, 2) > Notch + 70) _faces.Add((TerrainPlan.Enclosure, voids[f]));
            else left.Add(voids[f]);
        voids.Clear(); voids.AddRange(left);
    }

    private const double Notch = 230;

    /// <summary>Each place's part of the sheet made one piece without holes: land shut in by it (a notch of its edge, closed by
    /// the seam's width) becomes its, and a scrap of it apart from the rest becomes land.</summary>
    private void PlacePockets()
    {
        if (_plan.Zones.All(z => z.Place == null)) return;
        Gaps();
        var edges = new Dictionary<(int, int), List<int>>();
        for (int f = 0; f < _faces.Count; f++)
        {
            var v = _faces[f].V;
            for (int k = 0; k < v.Length; k++)
            {
                int a = v[k], b = v[(k + 1) % v.Length]; var key = a < b ? (a, b) : (b, a);
                if (!edges.TryGetValue(key, out var l)) edges[key] = l = [];
                l.Add(f);
            }
        }
        var near = new List<int>[_faces.Count];
        for (int f = 0; f < near.Length; f++) near[f] = [];
        foreach (var l in edges.Values) if (l.Count == 2) { near[l[0]].Add(l[1]); near[l[1]].Add(l[0]); }
        foreach (var zone in _plan.Zones)
        {
            if (zone.Place == null) continue;
            foreach (bool mine in new[] { true, false })
            {
                var seen = new bool[_faces.Count]; var parts = new List<List<int>>();
                for (int f = 0; f < _faces.Count; f++)
                {
                    if (seen[f] || _faces[f].Layer == zone.Id != mine) continue;
                    var part = new List<int> { f }; seen[f] = true;
                    for (int at = 0; at < part.Count; at++) foreach (int g in near[part[at]]) if (!seen[g] && _faces[g].Layer == zone.Id == mine) { seen[g] = true; part.Add(g); }
                    parts.Add(part);
                }
                if (parts.Count < 2) continue;
                int most = parts.Max(p => p.Count); bool kept = false;
                foreach (var part in parts)
                {
                    if (!kept && part.Count == most) { kept = true; continue; }
                    // (Not a way's or a room's floor: that is a fault of the plan.)
                    if (!mine && part.Any(f => _faces[f].Layer >= 0)) continue;
                    foreach (int f in part) _faces[f] = (mine ? TerrainPlan.Enclosure : zone.Id, _faces[f].V);
                }
            }
        }
    }

    /// <summary>The ground between the sheet and a place of the games' own: the sheet's edge round the place's zone, walked
    /// round, joined corner to corner to the place's own edge. At each opening a way comes to, floor runs from the way to the
    /// opening; between them the land comes to the place's walls. Where the sheet stands at two heights at a corner (a
    /// cliff beside a way) an upright face fills the step, so no crack is left.</summary>
    private void PlaceSeam(TerrainZone zone, PlacedPlace place, Dictionary<(int, int), List<(int Face, int A, int B)>> edges)
    {
        void No(string why) => PlaceTrouble.Add($"{place.Place.Id}: {why}");
        // The sheet's edges against the zone, the zone on their left (so round it counter-clockwise): each with the layer outside it.
        var next = new Dictionary<int, List<(int B, int Layer)>>();
        foreach (var list in edges.Values)
        {
            if (list.Count != 2) continue;
            int l0 = _faces[list[0].Face].Layer, l1 = _faces[list[1].Face].Layer;
            if ((l0 == zone.Id) == (l1 == zone.Id)) continue;
            var (face, a, b) = l0 == zone.Id ? list[0] : list[1];
            if (!next.TryGetValue(a, out var l)) next[a] = l = [];
            l.Add((b, l0 == zone.Id ? l1 : l0));
        }
        if (next.Values.Sum(l => l.Count) < 3) { No("no ground round it"); return; }
        List<(int A, int B, int Layer)>? loop = null; double most = 0;
        while (next.Count > 0)
        {
            int start = next.Keys.Min(), at = start;
            var walk = new List<(int A, int B, int Layer)>();
            while (next.TryGetValue(at, out var outs))
            {
                // (Where the zone touches itself at a corner: the way that keeps furthest out.)
                int pick = 0;
                if (outs.Count > 1 && walk.Count > 0)
                {
                    var (p, _, _) = walk[^1];
                    double heading = Math.Atan2(_y[at] - _y[p], _x[at] - _x[p]), least = double.MaxValue;
                    for (int k = 0; k < outs.Count; k++)
                    {
                        double turn = Math.Atan2(_y[outs[k].B] - _y[at], _x[outs[k].B] - _x[at]) - heading;
                        while (turn <= -Math.PI) turn += 2 * Math.PI; while (turn > Math.PI) turn -= 2 * Math.PI;
                        if (turn < least) { least = turn; pick = k; }
                    }
                }
                var to = outs[pick]; outs.RemoveAt(pick); if (outs.Count == 0) next.Remove(at);
                walk.Add((at, to.B, to.Layer)); at = to.B;
                if (at == start) break;
            }
            if (at != start) { No("its ground's edge is open"); return; }
            double area = walk.Sum(e => _x[e.A] * _y[e.B] - _x[e.B] * _y[e.A]) / 2;
            if (area > most) { most = area; loop = walk; }
            else if (Math.Abs(area) > 1) { No("land inside it"); return; }
        }
        if (loop == null) { No("no edge round it"); return; }
        int n = loop.Count;
        var rim = place.Rim; int m = rim.Length;
        (double X, double Y) O(int k) => (_x[loop[(k % n + n) % n].A], _y[loop[(k % n + n) % n].A]);
        (double X, double Y) I(int k) => (rim[(k % m + m) % m].At.X, rim[(k % m + m) % m].At.Y);
        // (The sheet's edge has to lie outside the place's.)
        var edge = place.Edge;
        for (int k = 0; k < n; k++) if (TerrainHull.Distance(edge, O(k).X, O(k).Y) <= 0.5) { No($"the ground's edge runs into it at {O(k).X:0},{O(k).Y:0}"); return; }
        // The stretch of the edge each way comes in over.
        bool Solid(int layer) => layer == TerrainPlan.Fill || layer >= 0;
        var runs = new List<(int From, int Count, int A, int B, int Layer)>();
        foreach (var (opening, ways) in place.Used)
        {
            int at = Enumerable.Range(0, n).FirstOrDefault(k => ways.Contains(loop[k].Layer), -1);
            if (at < 0) { No($"no way comes to opening {opening}"); return; }
            int from = at, count = 1;
            while (count < n && Solid(loop[(from - 1 + n) % n].Layer)) { from = (from - 1 + n) % n; count++; }
            while (count < n && Solid(loop[(from + count) % n].Layer)) count++;
            if (count >= n) { No("floor all round it"); return; }
            if (Enumerable.Range(0, n).Any(k => ways.Contains(loop[k].Layer) && (k - from + n) % n >= count)) { No($"the way to opening {opening} meets it twice"); return; }
            var o = place.Place.Openings[opening];
            var (a, b) = place.Mirror ? (place.Corner(o.To), place.Corner(o.From)) : (o.From, o.To);
            runs.Add((from, count, a, b, loop[at].Layer));
        }
        if (runs.Count == 0) { No("no way comes to it"); return; }
        runs = [.. runs.OrderBy(r => r.A)];
        // Round the place in the same order.
        for (int k = 0; k < runs.Count; k++)
        {
            var (r, q) = (runs[k], runs[(k + 1) % runs.Count]);
            if (runs.Count > 1 && r.From == q.From) { No("two ways come in as one"); return; }
        }
        if (runs.Count > 2)
        {
            int first = runs[0].From; int last = -1;
            foreach (var r in runs) { int at = (r.From - first + n) % n; if (at <= last) { No("the ways come in out of order"); return; } last = at; }
        }
        double Z(int k, bool start) { var e = loop[(k % n + n) % n]; return start ? _z[e.A][e.Layer] : _z[e.B][e.Layer]; }
        bool Clear((double X, double Y) a, (double X, double Y) b)
        {
            for (int k = 0; k < n; k++) if (Crosses(a, b, O(k), O(k + 1))) return false;
            for (int k = 0; k < m; k++) if (Crosses(a, b, I(k), I(k + 1))) return false;
            return true;
        }
        // The line from each end of a way's stretch to the opening's corner there (or the nearest further along that is in sight).
        var joints = new List<(int P, int Q, int A, int B, int Layer, int From, int To)>();
        foreach (var r in runs)
        {
            int p = r.From, q = r.From + r.Count, wide = (r.B - r.A + m) % m;
            int a = -1, b = -1;
            // Out of sight of each other (its edge bends in front of the opening): the joint moves in along the opening or along the
            // way's own edge, as little as will do; what the way gives up is land's.
            var pairs = Enumerable.Range(0, Math.Max(1, wide)).SelectMany(s => Enumerable.Range(0, Math.Max(1, (r.Count + 1) / 2)).Select(t => (S: s, T: t))).OrderBy(c => c.S + c.T).ThenBy(c => c.T).ToList();
            foreach (var (s, t) in pairs) if (Clear(O(p + t), I(r.A + s))) { a = r.A + s; p += t; break; }
            foreach (var (s, t) in pairs) if (q - t > p && r.A + wide - s > a && Clear(O(q - t), I(r.A + wide - s))) { b = r.A + wide - s; q -= t; break; }
            if (a < 0 || b < 0 || b <= a) { No($"opening {string.Join(",", place.Used.Select(u => u.Opening))} (its corners {r.A % m} to {r.B % m}) is out of sight of its way"); return; }
            joints.Add((p, q, a, b, r.Layer, r.A, r.A + wide));
        }
        // (Where the land is held up by walls it keeps its height to the place's own tops, and to its openings' jambs.)
        bool cliff = _plan.Kind == EnclosureKind.Cliff;
        // (An opening's corners a joint moved in past are land's: as high as the jamb they moved from.)
        var jamb = new Dictionary<int, double>();
        if (cliff) foreach (var j in joints) { for (int s = j.From + 1; s <= j.A; s++) jamb[s % m] = rim[j.From % m].Top; for (int s = j.B; s < j.To; s++) jamb[s % m] = rim[j.To % m].Top; }
        double Land(int k) { k = (k % m + m) % m; return !cliff ? rim[k].At.Z : jamb.TryGetValue(k, out double top) ? Math.Max(top, rim[k].Top) : rim[k].Top; }
        var made = new List<TerrainPiece>();
        var laid = new List<(Vector3f[] Corners, bool Upright, int Layer)>();
        int ground = joints[0].Layer;
        bool Fill(List<(double X, double Y, double Before, double After)> ring, int layer)
        {
            var points = ring.Select(p => (p.X, p.Y)).ToList();
            if (Clip(points) is not { } tris) return false;
            foreach (var (corners, upright) in Stand(ring, tris)) laid.Add((corners, upright, layer));
            return true;
        }
        for (int k = 0; k < joints.Count; k++)
        {
            var j = joints[k]; var g = joints[(k + 1) % joints.Count];
            // The floor from the way to the opening.
            var ring = new List<(double, double, double, double)>();
            for (int s = j.P; s <= j.Q; s++) { var p = O(s); double before = s == j.P ? Z(s, true) : Z(s - 1, false), after = s == j.Q ? before : Z(s, true); ring.Add((p.X, p.Y, before, after)); }
            for (int s = j.B; s >= j.A; s--) { var p = rim[s % m].At; ring.Add((p.X, p.Y, p.Z, p.Z)); }
            if (!Fill(ring, j.Layer)) { No("the floor to an opening could not be filled"); return; }
            // The land from this way round to the next.
            ring = [];
            int to = g.P; while (to <= j.Q) to += n; if (to - j.Q >= n + 1) to -= n;
            for (int s = j.Q; s <= to; s++) { var p = O(s); double after = s == to ? Z(s - 1, false) : Z(s, true), before = s == j.Q ? after : Z(s - 1, false); ring.Add((p.X, p.Y, before, after)); }
            int back = g.A; while (back <= j.B) back += m; if (back - j.B > m) back -= m;
            for (int s = back; s >= j.B; s--) { var p = rim[s % m].At; double z = Land(s); ring.Add((p.X, p.Y, z, z)); }
            if (!Fill(ring, TerrainPlan.Enclosure)) { No("the land round it could not be filled"); return; }
            // Where the land stands over (or under) the way at the joints.
            foreach (var (s, corner, land) in new[] { (j.P, j.A, Z(j.P - 1, false)), (j.Q, j.B, Z(j.Q, true)) })
            {
                double way = s == j.P ? Z(s, true) : Z(s - 1, false);
                if (Math.Abs(land - way) < 1) continue;
                var p = O(s); var i = rim[corner % m].At;
                Vector3f high = new((float)Math.Round(p.X), (float)Math.Round(p.Y), (float)Math.Round(Math.Max(land, way))), low = high with { Z = (float)Math.Round(Math.Min(land, way)) };
                // Seen from the lower side.
                bool fromWay = land > way == (s == j.P);
                double top = Land(corner);
                if (Environment.GetEnvironmentVariable("SPYRO_RANDOM_LEVEL_DEBUG") == "joints") Console.Error.WriteLine($"joint {place.Place.Name} {(s == j.P ? "in" : "out")}: way {p.X:0},{p.Y:0},{way:0} land {land:0} to jamb {i.X:0},{i.Y:0},{i.Z:0} top {top:0}; round it {string.Join(" ", Enumerable.Range(-3, 7).Select(d => { var r = rim[((corner + d) % m + m) % m]; return $"{r.At.X - i.X:0},{r.At.Y - i.Y:0}:{r.At.Z - i.Z:0}/{r.Top - i.Z:0}{(r.Floor ? "f" : "")}"; }))}");
                if (cliff && land > way + 1 && top > i.Z + 1)
                {
                    // A wall as the way's own are, from the way's corner to the opening's jamb.
                    int parts = Math.Max(1, (int)Math.Round(Math.Sqrt((p.X - i.X) * (p.X - i.X) + (p.Y - i.Y) * (p.Y - i.Y)) / 170));
                    Vector3f On(int part, bool up) { double t = part / (double)parts; return new((float)Math.Round(p.X + (i.X - p.X) * t), (float)Math.Round(p.Y + (i.Y - p.Y) * t), (float)Math.Round(up ? land + (top - land) * t : way + (i.Z - way) * t)); }
                    for (int part = 0; part < parts; part++)
                    {
                        var (x, y) = s == j.P ? (part + 1, part) : (part, part + 1);
                        WallPart(j.Layer, TerrainPlan.Enclosure, On(x, false), On(y, false), On(x, true), On(y, true));
                    }
                    // On along the opening to its jamb, where the way's corner does not see it.
                    var (k0, k1) = s == j.P ? (j.From, j.A) : (j.B, j.To);
                    for (int e = k0; e < k1; e++)
                    {
                        Vector3f u = rim[e % m].At, v = rim[(e + 1) % m].At; double tu = Land(e), tv = Land(e + 1);
                        if (tu > u.Z + 1 && tv > v.Z + 1 && (u.X != v.X || u.Y != v.Y)) WallPart(j.Layer, TerrainPlan.Enclosure, u, v, u with { Z = (float)Math.Round(tu) }, v with { Z = (float)Math.Round(tv) });
                    }
                    continue;
                }
                Vector3f[] c = fromWay ? [high, low, i] : [low, high, i];
                if (Clean(c, _plan.WallRole(j.Layer, TerrainPlan.Enclosure, true, 200), [.. c.Select(v => WallLight(v.Z >= high.Z - 1 ? 1 : 0, v))], null, TerrainPlan.Enclosure, true) is { } wall) made.Add(wall with { Natural = true, TwoSided = true });
            }
        }
        // Land no higher than the floor it lies beside is floor, as far as it goes on from it.
        static ((float, float, float), (float, float, float)) Side(Vector3f a, Vector3f b)
        {
            (float, float, float) p = (a.X, a.Y, a.Z), q = (b.X, b.Y, b.Z);
            return p.CompareTo(q) < 0 ? (p, q) : (q, p);
        }
        var floor = new HashSet<((float, float, float), (float, float, float))>();
        void Floor(Vector3f[] c) { for (int i = 0; i < c.Length; i++) floor.Add(Side(c[i], c[(i + 1) % c.Length])); }
        foreach (var (c, upright, layer) in laid) if (!upright && layer != TerrainPlan.Enclosure) Floor(c);
        for (int k = 0; k < n; k++)
            if (Solid(loop[k].Layer)) { var (a, b) = (O(k), O(k + 1)); Floor([new((float)Math.Round(a.X), (float)Math.Round(a.Y), (float)Math.Round(Z(k, true))), new((float)Math.Round(b.X), (float)Math.Round(b.Y), (float)Math.Round(Z(k, false)))]); }
        for (bool more = true; more;)
        {
            more = false;
            for (int t = 0; t < laid.Count; t++)
            {
                var (c, upright, layer) = laid[t];
                if (upright || layer != TerrainPlan.Enclosure || Up(c) < 0.9 || c.Any(p => Math.Abs(p.Z - place.FloorNear(p.X, p.Y)) > 40)) continue;
                if (!Enumerable.Range(0, c.Length).Any(i => floor.Contains(Side(c[i], c[(i + 1) % c.Length])))) continue;
                laid[t] = (c, false, ground); Floor(c); more = true;
            }
        }
        foreach (var (corners, upright, of) in laid)
        {
            double cx = corners.Average(p => p.X), cy = corners.Average(p => p.Y), up = Up(corners);
            bool wall = upright || of == TerrainPlan.Enclosure && _plan.Kind == EnclosureKind.Cliff && up < 0.5;
            var role = wall ? _plan.WallRole(ground, TerrainPlan.Enclosure, true, 200) : _plan.Role(of, cx, cy, up);
            var light = corners.Select(p => wall ? WallLight(0.75, p) : _plan.Light(of, p.X, p.Y)).ToArray();
            if (Clean(corners, role, light, null, of, wall) is { } piece)
                made.Add(piece with { Natural = of == TerrainPlan.Enclosure });
        }
        Aprons(zone, place, ground, made);
        Pieces.AddRange(made);
        Sewn.Add(zone.Id);
    }

    /// <summary>Where a place's walls stand further in than their tops (its edge is what is seen from above), the ground beside
    /// it goes on under them to their foot, so no sky shows below them.</summary>
    private void Aprons(TerrainZone zone, PlacedPlace place, int ground, List<TerrainPiece> made)
    {
        var rim = place.Rim; int m = rim.Length;
        var tris = place.Pieces(zone.Id).SelectMany(p => Enumerable.Range(1, p.Corners.Length - 2).Select(i => (A: p.Corners[0], B: p.Corners[i], C: p.Corners[i + 1]))).ToArray();
        // How far in from an edge's corner the first of its faces stands, at the ground's height there.
        double In(int k)
        {
            var (p, c, q) = (rim[(k + m - 1) % m].At, rim[k].At, rim[(k + 1) % m].At);
            double ax = c.X - p.X, ay = c.Y - p.Y, bx = q.X - c.X, by = q.Y - c.Y, la = Math.Max(1e-6, Math.Sqrt(ax * ax + ay * ay)), lb = Math.Max(1e-6, Math.Sqrt(bx * bx + by * by));
            double nx = -(ay / la + by / lb), ny = ax / la + bx / lb, l = Math.Sqrt(nx * nx + ny * ny);
            if (l < 0.2) return -1;
            nx /= l; ny /= l;
            double best = double.MaxValue;
            foreach (double up in new[] { 2.0, 14 })
                foreach (var (a, b, d) in tris)
                {
                    // (Where the level line in from the corner meets the face.)
                    double z = c.Z + up;
                    if (Math.Min(a.Z, Math.Min(b.Z, d.Z)) > z || Math.Max(a.Z, Math.Max(b.Z, d.Z)) < z) continue;
                    var cut = new List<(double X, double Y)>();
                    foreach (var (s, e) in new[] { (a, b), (b, d), (d, a) })
                        if (s.Z <= z != e.Z <= z) { double u = (z - s.Z) / (e.Z - s.Z); cut.Add((s.X + (e.X - s.X) * u, s.Y + (e.Y - s.Y) * u)); }
                    if (cut.Count != 2) continue;
                    double ex = cut[1].X - cut[0].X, ey = cut[1].Y - cut[0].Y, det = nx * ey - ny * ex;
                    if (Math.Abs(det) < 1e-9) continue;
                    double ox = cut[0].X - c.X, oy = cut[0].Y - c.Y, along = (ox * ey - oy * ex) / det, across = (ox * ny - oy * nx) / det;
                    if (across is >= -0.02 and <= 1.02 && along >= -3) best = Math.Min(best, Math.Max(0, along));
                }
            return best <= 170 ? best : -1;
        }
        (double X, double Y) Inward(int k, double by)
        {
            var (p, c, q) = (rim[(k + m - 1) % m].At, rim[k].At, rim[(k + 1) % m].At);
            double ax = c.X - p.X, ay = c.Y - p.Y, bx = q.X - c.X, dy = q.Y - c.Y, la = Math.Max(1e-6, Math.Sqrt(ax * ax + ay * ay)), lb = Math.Max(1e-6, Math.Sqrt(bx * bx + dy * dy));
            double nx = -(ay / la + dy / lb), ny = ax / la + bx / lb, l = Math.Sqrt(nx * nx + ny * ny);
            return (c.X + nx / l * by, c.Y + ny / l * by);
        }
        var depth = Enumerable.Range(0, m).Select(In).ToArray();
        for (int k = 0; k < m; k++)
        {
            int j = (k + 1) % m;
            if (rim[k].Floor || Math.Max(depth[k], depth[j]) < 10) continue;
            double a = depth[k] < 0 ? depth[j] : depth[k], b = depth[j] < 0 ? depth[k] : depth[j];
            if (depth[k] < 0 && Dist(rim[k], rim[j]) > 200 || depth[j] < 0 && Dist(rim[k], rim[j]) > 200) continue;
            var (ax, ay) = Inward(k, a + 5); var (bx, by) = Inward(j, b + 5);
            Vector3f p = rim[k].At, q = rim[j].At, pi = new((float)Math.Round(ax), (float)Math.Round(ay), p.Z), qi = new((float)Math.Round(bx), (float)Math.Round(by), q.Z);
            bool low = Math.Abs(p.Z - rim[k].FloorZ) < 40 && Math.Abs(q.Z - rim[j].FloorZ) < 40;
            int of = low ? ground : TerrainPlan.Enclosure;
            foreach (var c in new Vector3f[][] { [p, q, qi], [p, qi, pi] })
            {
                if (c.Distinct().Count() < 3 || SpyroStructures.Degenerate(c) || Up(c) < 0.2) continue;
                double cx = c.Average(v => v.X), cy = c.Average(v => v.Y);
                if (Clean(c, _plan.Role(of, cx, cy, Up(c)), [.. c.Select(v => 0.8 * _plan.Light(of, v.X, v.Y))], null, of, false) is { } piece)
                    made.Add(piece with { Natural = of == TerrainPlan.Enclosure });
            }
        }
        static double Dist(PlaceRim a, PlaceRim b) => Math.Sqrt((a.At.X - b.At.X) * (a.At.X - b.At.X) + (a.At.Y - b.At.Y) * (a.At.Y - b.At.Y));
    }

    private static double Cross((double X, double Y) a, (double X, double Y) b, (double X, double Y) c) => (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
    private static bool Crosses((double X, double Y) a, (double X, double Y) b, (double X, double Y) c, (double X, double Y) d)
    {
        if (a == c || a == d || b == c || b == d) return false;
        double d1 = Cross(c, d, a), d2 = Cross(c, d, b), d3 = Cross(a, b, c), d4 = Cross(a, b, d);
        return (d1 >= 0 && d2 <= 0 || d1 <= 0 && d2 >= 0) && (d3 >= 0 && d4 <= 0 || d3 <= 0 && d4 >= 0);
    }

    /// <summary>A flat ring (counter-clockwise) cut into triangles, the best shaped first; null when its edges cross.</summary>
    internal static List<(int A, int B, int C)>? Clip(IReadOnlyList<(double X, double Y)> ring)
    {
        var left = Enumerable.Range(0, ring.Count).ToList();
        var tris = new List<(int, int, int)>();
        while (left.Count > 3)
        {
            int best = -1; double shape = 0;
            for (int k = 0; k < left.Count; k++)
            {
                int a = left[(k - 1 + left.Count) % left.Count], b = left[k], c = left[(k + 1) % left.Count];
                double area = Cross(ring[a], ring[b], ring[c]);
                if (area <= 1e-6) continue;
                static double L((double X, double Y) p, (double X, double Y) q) => (p.X - q.X) * (p.X - q.X) + (p.Y - q.Y) * (p.Y - q.Y);
                double s = area / (L(ring[a], ring[b]) + L(ring[b], ring[c]) + L(ring[c], ring[a]));
                if (s <= shape) continue;
                bool ear = true;
                foreach (int p in left)
                {
                    if (p == a || p == b || p == c || ring[p] == ring[a] || ring[p] == ring[b] || ring[p] == ring[c]) continue;
                    if (Cross(ring[a], ring[b], ring[p]) >= 0 && Cross(ring[b], ring[c], ring[p]) >= 0 && Cross(ring[c], ring[a], ring[p]) >= 0) { ear = false; break; }
                }
                if (ear) { best = k; shape = s; }
            }
            if (best >= 0) { tris.Add((left[(best - 1 + left.Count) % left.Count], left[best], left[(best + 1) % left.Count])); left.RemoveAt(best); continue; }
            // No ear: a corner on a straight line goes without a triangle.
            int flat = left.FindIndex(b => { int k = left.IndexOf(b); return Math.Abs(Cross(ring[left[(k - 1 + left.Count) % left.Count]], ring[b], ring[left[(k + 1) % left.Count]])) <= 1e-6; });
            if (flat < 0) return null;
            left.RemoveAt(flat);
        }
        if (left.Count == 3 && Cross(ring[left[0]], ring[left[1]], ring[left[2]]) > 1e-6) tris.Add((left[0], left[1], left[2]));
        return tris;
    }

    /// <summary>A ring's triangles with their heights. A corner with one height before it and another after it gets an upright
    /// triangle between the faces on its one side and on its other.</summary>
    private static IEnumerable<(Vector3f[] Corners, bool Upright)> Stand(List<(double X, double Y, double Before, double After)> ring, List<(int A, int B, int C)> tris)
    {
        int n = ring.Count;
        var z = new Dictionary<(int Tri, int Corner), double>();
        var extra = new List<(int Corner, int Other, double OtherZ)>();
        Vector3f V(int k, double h) => new((float)Math.Round(ring[k].X), (float)Math.Round(ring[k].Y), (float)Math.Round(h));
        for (int k = 0; k < n; k++)
        {
            if (Math.Abs(ring[k].Before - ring[k].After) < 1) continue;
            // The triangles round the corner in order, from the edge after it to the edge before it.
            var around = new List<int>(); int edge = (k + 1) % n;
            var mine = Enumerable.Range(0, tris.Count).Where(t => tris[t].A == k || tris[t].B == k || tris[t].C == k).ToList();
            while (mine.Count > 0)
            {
                int t = mine.FindIndex(t => Next(tris[t], k) == edge);
                if (t < 0) break;
                around.Add(mine[t]); edge = Last(tris[mine[t]], k); mine.RemoveAt(t);
            }
            if (around.Count == 0) continue;
            int half = around.Count / 2;
            for (int i = 0; i < around.Count; i++) z[(around[i], k)] = i < half ? ring[k].After : ring[k].Before;
            int other = Next(tris[around[half]], k);
            extra.Add((k, other, ring[other].After));
        }
        for (int t = 0; t < tris.Count; t++)
        {
            var (a, b, c) = tris[t];
            double H(int k) => z.TryGetValue((t, k), out double h) ? h : ring[k].After;
            yield return ([V(a, H(a)), V(b, H(b)), V(c, H(c))], false);
        }
        foreach (var (k, other, h) in extra)
        {
            // (The side after the corner lies on the left of the line out from it.)
            Vector3f before = V(k, ring[k].Before), after = V(k, ring[k].After), far = V(other, h);
            yield return (ring[k].Before > ring[k].After ? [before, after, far] : [before, after, far], true);
        }
        static int Next((int A, int B, int C) t, int k) => t.A == k ? t.B : t.B == k ? t.C : t.A;
        static int Last((int A, int B, int C) t, int k) => t.A == k ? t.C : t.B == k ? t.A : t.B;
    }
}
