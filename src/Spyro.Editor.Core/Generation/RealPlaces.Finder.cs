using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Generation;

/// <summary>The rooms of a real level: the floor Spyro walks on as a grid, how far each point of it is from a wall or a drop,
/// and the floor's parts told apart at its narrow places (doorways, gates, tunnel mouths, bridge heads). A reviewed place
/// (<see cref="PlaceTable"/>) names its rooms by a point in each.</summary>
internal sealed class PlaceFinder
{
    public const double Cell = 32;
    public readonly PlaceLevel Level;
    public double X0, Y0; public int Nx, Ny;
    public readonly record struct Node(int I, int J, float Z, int Face);
    public readonly List<Node> Nodes = [];
    public List<int>[] Near = [];
    public double[] Room = [];
    public int[] Region = [];
    public sealed class Part { public int Id; public List<int> Nodes = []; public double Peak; public int Top; public Dictionary<int, List<(int A, int B)>> Necks = []; }
    public readonly List<Part> Parts = [];
    private List<int>[] _at = [];

    /// <param name="rooms">False: only the floor and how it joins (<see cref="Near"/>).</param>
    public PlaceFinder(PlaceLevel level, double merge = 0.62, bool rooms = true, bool floors = true)
    {
        Level = level;
        X0 = level.Faces.Min(f => f.Corners.Min(c => c.X)) - 64; Y0 = level.Faces.Min(f => f.Corners.Min(c => c.Y)) - 64;
        Nx = (int)((level.Faces.Max(f => f.Corners.Max(c => c.X)) - X0) / Cell) + 3; Ny = (int)((level.Faces.Max(f => f.Corners.Max(c => c.Y)) - Y0) / Cell) + 3;
        if (floors) Floors();
        if (rooms) { Rooms(); Watershed(merge); }
    }

    public (double X, double Y, double Z) Pos(int n) => (X0 + (Nodes[n].I + 0.5) * Cell, Y0 + (Nodes[n].J + 0.5) * Cell, Nodes[n].Z);

    private static double Area2(Vector3f a, Vector3f b, double x, double y) => (b.X - a.X) * (y - a.Y) - (b.Y - a.Y) * (x - a.X);

    public void Floors()
    {
        var surfaces = new List<(float Z, int Face, bool Floor)>?[Nx * Ny];
        var blocks = new List<(float Lo, float Hi)>?[Nx * Ny];
        for (int f = 0; f < Level.Faces.Count; f++)
        {
            var face = Level.Faces[f];
            if (!face.Solid) continue;
            var c = face.Corners;
            double up = Level.UpSign * SceneryCutter.Up(c, face.FrontReversed);
            if (Math.Abs(up) < 0.55)
            {
                float lo = c.Min(p => p.Z), hi = c.Max(p => p.Z);
                if (hi - lo < 40) continue;
                for (int k = 0; k < c.Length; k++)
                {
                    var a = c[k]; var b = c[(k + 1) % c.Length];
                    double len = Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y));
                    int steps = Math.Max(1, (int)(len / 12));
                    for (int s = 0; s <= steps; s++)
                    {
                        int i = (int)((a.X + (b.X - a.X) * s / steps - X0) / Cell), j = (int)((a.Y + (b.Y - a.Y) * s / steps - Y0) / Cell);
                        var list = blocks[j * Nx + i] ??= [];
                        if (list.Count == 0 || list[^1] != (lo, hi)) list.Add((lo, hi));
                    }
                }
                continue;
            }
            for (int t = 1; t + 1 < c.Length; t++)
            {
                var (a, b, d) = (c[0], c[t], c[t + 1]);
                double det = Area2(a, b, d.X, d.Y);
                if (Math.Abs(det) < 1) continue;
                int i0 = (int)((Math.Min(a.X, Math.Min(b.X, d.X)) - X0) / Cell), i1 = (int)((Math.Max(a.X, Math.Max(b.X, d.X)) - X0) / Cell);
                int j0 = (int)((Math.Min(a.Y, Math.Min(b.Y, d.Y)) - Y0) / Cell), j1 = (int)((Math.Max(a.Y, Math.Max(b.Y, d.Y)) - Y0) / Cell);
                for (int j = j0; j <= j1; j++)
                    for (int i = i0; i <= i1; i++)
                    {
                        double x = X0 + (i + 0.5) * Cell, y = Y0 + (j + 0.5) * Cell;
                        double l1 = Area2(b, d, x, y) / det, l2 = Area2(d, a, x, y) / det, l3 = 1 - l1 - l2;
                        if (l1 < -1e-6 || l2 < -1e-6 || l3 < -1e-6) continue;
                        (surfaces[j * Nx + i] ??= []).Add(((float)(l1 * a.Z + l2 * b.Z + l3 * d.Z), f, up >= 0.7));
                    }
            }
        }
        _at = new List<int>[Nx * Ny];
        for (int k = 0; k < Nx * Ny; k++)
        {
            _at[k] = [];
            if (surfaces[k] is not { } list) continue;
            list.Sort((a, b) => a.Z.CompareTo(b.Z));
            for (int q = 0; q < list.Count; q++)
            {
                var (z, face, floor) = list[q];
                if (!floor || list.Skip(q + 1).Any(s => s.Z > z + 12 && s.Z < z + 100) || list.Skip(q + 1).Any(s => s.Floor && s.Z <= z + 12)) continue;
                if (blocks[k]?.Any(b => b.Hi > z + 66 && b.Lo < z + 90) == true) continue;
                _at[k].Add(Nodes.Count); Nodes.Add(new(k % Nx, k / Nx, z, face));
            }
        }
        Near = new List<int>[Nodes.Count];
        for (int n = 0; n < Nodes.Count; n++)
        {
            Near[n] = [];
            var p = Nodes[n];
            foreach (var (di, dj) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                int i = p.I + di, j = p.J + dj;
                if (i < 0 || j < 0 || i >= Nx || j >= Ny) continue;
                int best = -1; double d = 60;
                foreach (int m in _at[j * Nx + i]) if (Math.Abs(Nodes[m].Z - p.Z) < d) { d = Math.Abs(Nodes[m].Z - p.Z); best = m; }
                if (best >= 0) Near[n].Add(best);
            }
        }
    }

    /// <summary>How far each point is from the nearest edge of its floor (over the floor, straight steps and corners).</summary>
    public void Rooms()
    {
        Room = new double[Nodes.Count]; Array.Fill(Room, double.MaxValue);
        var queue = new PriorityQueue<int, double>();
        for (int n = 0; n < Nodes.Count; n++) if (Near[n].Count < 4) { Room[n] = Cell / 2; queue.Enqueue(n, Room[n]); }
        // From each edge point outwards, with the edge point each came from (true distances).
        var from = new int[Nodes.Count]; for (int n = 0; n < from.Length; n++) from[n] = n;
        while (queue.TryDequeue(out int n, out double d))
        {
            if (d > Room[n]) continue;
            foreach (int m in Near[n].SelectMany(q => Near[q].Append(q)).Distinct())
            {
                var (ax, ay, _) = Pos(from[n]); var (bx, by, _) = Pos(m);
                double e = Cell / 2 + Math.Sqrt((ax - bx) * (ax - bx) + (ay - by) * (ay - by));
                if (e < Room[m] - 1e-6) { Room[m] = e; from[m] = from[n]; queue.Enqueue(m, e); }
            }
        }
    }

    private void Watershed(double merge)
    {
        Region = new int[Nodes.Count]; Array.Fill(Region, -1);
        var parent = new List<int>(); var peak = new List<double>(); var size = new List<int>();
        int Find(int a) { while (parent[a] != a) { parent[a] = parent[parent[a]]; a = parent[a]; } return a; }
        foreach (int n in Enumerable.Range(0, Nodes.Count).OrderByDescending(n => Room[n]).ThenBy(n => n))
        {
            var round = Near[n].Where(m => Region[m] >= 0).Select(m => Find(Region[m])).Distinct().OrderByDescending(r => peak[r]).ToList();
            if (round.Count == 0) { Region[n] = parent.Count; parent.Add(parent.Count); peak.Add(Room[n]); size.Add(1); continue; }
            Region[n] = round[0]; size[round[0]]++;
            foreach (int r in round.Skip(1))
                if (Room[n] > merge * peak[r] || peak[r] < 110 || peak[r] - Room[n] < 40 || size[r] * Cell * Cell < 90_000) { parent[r] = round[0]; size[round[0]] += size[r]; }
        }
        var ids = new Dictionary<int, Part>();
        for (int n = 0; n < Nodes.Count; n++)
        {
            int r = Find(Region[n]);
            if (!ids.TryGetValue(r, out var part)) { ids[r] = part = new Part { Peak = peak[r] }; }
            part.Nodes.Add(n);
        }
        foreach (var part in ids.Values.OrderByDescending(p => p.Nodes.Count)) { part.Id = Parts.Count; Parts.Add(part); foreach (int n in part.Nodes) { Region[n] = part.Id; if (Room[n] >= part.Peak) part.Top = n; } }
        for (int n = 0; n < Nodes.Count; n++)
            foreach (int m in Near[n])
                if (Region[m] != Region[n])
                {
                    var part = Parts[Region[n]];
                    if (!part.Necks.TryGetValue(Region[m], out var list)) part.Necks[Region[m]] = list = [];
                    list.Add((n, m));
                }
    }

    /// <summary>Where Spyro walks from each point, with room for his body: a way must be two points wide (he is 44 across, a point is
    /// 32). A point stands for the square of itself and the ones to its right, up and across; null where there is none.</summary>
    /// <param name="steep">A floor he does not walk up.</param>
    public List<int>?[] Walk(Func<int, bool> steep)
    {
        int count = Nodes.Count;
        var hill = new bool[count]; for (int n = 0; n < count; n++) hill[n] = steep(n);
        int Step(int n, int di, int dj) { foreach (int m in Near[n]) if (Nodes[m].I == Nodes[n].I + di && Nodes[m].J == Nodes[n].J + dj) return m; return -1; }
        var right = new int[count]; var up = new int[count]; var over = new int[count];
        for (int n = 0; n < count; n++) { right[n] = Step(n, 1, 0); up[n] = Step(n, 0, 1); }
        for (int n = 0; n < count; n++) over[n] = right[n] >= 0 && up[n] >= 0 && up[right[n]] is >= 0 and var c && right[up[n]] == c ? c : -1;
        bool Climb(int a, int b) => !hill[b] || Nodes[b].Z <= Nodes[a].Z + 4;
        var walk = new List<int>?[count];
        for (int n = 0; n < count; n++) if (over[n] >= 0) walk[n] = [];
        for (int n = 0; n < count; n++)
        {
            if (over[n] < 0) continue;
            int r = right[n], u = up[n], c = over[n];
            if (over[r] >= 0) { if (Climb(r, right[r]) && Climb(c, over[r])) walk[n]!.Add(r); if (Climb(r, n) && Climb(c, u)) walk[r]!.Add(n); }
            if (over[u] >= 0) { if (Climb(u, up[u]) && Climb(c, over[u])) walk[n]!.Add(u); if (Climb(u, n) && Climb(c, r)) walk[u]!.Add(n); }
        }
        return walk;
    }

    /// <summary>The floor point nearest a place (of a room or, with <paramref name="only"/>, of those rooms), or -1.</summary>
    public int NodeAt(double x, double y, double z, double within = 160)
    {
        int best = -1; double d = within;
        int i0 = (int)((x - within - X0) / Cell), i1 = (int)((x + within - X0) / Cell), j0 = (int)((y - within - Y0) / Cell), j1 = (int)((y + within - Y0) / Cell);
        for (int j = Math.Max(0, j0); j <= Math.Min(Ny - 1, j1); j++)
            for (int i = Math.Max(0, i0); i <= Math.Min(Nx - 1, i1); i++)
                foreach (int n in _at[j * Nx + i])
                {
                    var p = Pos(n);
                    double e = Math.Sqrt((p.X - x) * (p.X - x) + (p.Y - y) * (p.Y - y) + (p.Z - z) * (p.Z - z));
                    if (e < d) { d = e; best = n; }
                }
        return best;
    }
    public IReadOnlyList<int> At(int i, int j) => i < 0 || j < 0 || i >= Nx || j >= Ny ? [] : _at[j * Nx + i];
}
