using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Levels;
using Spyro.Editor.Core.Primitives;

/// <summary>A made level's solid faces as Spyro meets them: where he can stand, walk and jump to from the start, and where that
/// ground ends over nothing.</summary>
internal sealed class FallWalk
{
    public const int Cell = 40;
    private readonly record struct Node(int X, int Y, float Z, float Up);
    private readonly List<Node> _nodes = []; private readonly Dictionary<(int, int), List<int>> _at = [];
    private readonly List<(Vector3f A, Vector3f B, Vector3f C)> _walls = []; private readonly Dictionary<(int, int), List<int>> _wallAt = [];
    /// <summary>Where Spyro can step off over nothing, and how much ground he reaches.</summary>
    public List<Vector3f> Falls { get; } = []; public int Reached { get; private set; }
    /// <summary>Small holes: no ground at a point with ground all round it, reached.</summary>
    public List<Vector3f> Holes { get; } = [];

    public FallWalk(SceneDocument scene, double steepest)
    {
        foreach (var f in scene.Surfaces)
        {
            if (f.NoCollision) continue;
            double up = Math.Abs(SceneryCutter.Up(f.Vertices, f.FrontReversed)); bool faces = SceneryCutter.Up(f.Vertices, f.FrontReversed) > 0;
            for (int k = 2; k < f.Vertices.Length; k++)
            {
                var (a, b, c) = (f.Vertices[0], f.Vertices[k - 1], f.Vertices[k]);
                if (up < 0.5)
                {
                    int i = _walls.Count; _walls.Add((a, b, c));
                    for (int x = (int)Math.Floor(Math.Min(a.X, Math.Min(b.X, c.X)) / 200); x <= (int)Math.Floor(Math.Max(a.X, Math.Max(b.X, c.X)) / 200); x++)
                        for (int y = (int)Math.Floor(Math.Min(a.Y, Math.Min(b.Y, c.Y)) / 200); y <= (int)Math.Floor(Math.Max(a.Y, Math.Max(b.Y, c.Y)) / 200); y++)
                        { if (!_wallAt.TryGetValue((x, y), out var l)) _wallAt[(x, y)] = l = []; l.Add(i); }
                }
                if (up < 0.02 || !faces && !f.TwoSided) continue;
                double det = (b.X - a.X) * (double)(c.Y - a.Y) - (b.Y - a.Y) * (double)(c.X - a.X);
                if (Math.Abs(det) < 1e-6) continue;
                for (int x = (int)Math.Ceiling(Math.Min(a.X, Math.Min(b.X, c.X)) / Cell); x * Cell <= Math.Max(a.X, Math.Max(b.X, c.X)); x++)
                    for (int y = (int)Math.Ceiling(Math.Min(a.Y, Math.Min(b.Y, c.Y)) / Cell); y * Cell <= Math.Max(a.Y, Math.Max(b.Y, c.Y)); y++)
                    {
                        double px = x * Cell + 0.37, py = y * Cell + 0.61;
                        double u = ((px - a.X) * (c.Y - a.Y) - (py - a.Y) * (c.X - a.X)) / det, v = ((b.X - a.X) * (py - a.Y) - (b.Y - a.Y) * (px - a.X)) / det;
                        if (u < -1e-3 || v < -1e-3 || u + v > 1.002) continue;
                        float z = (float)(a.Z + u * (b.Z - a.Z) + v * (c.Z - a.Z));
                        if (!_at.TryGetValue((x, y), out var l)) _at[(x, y)] = l = [];
                        if (l.Any(i => Math.Abs(_nodes[i].Z - z) < 3)) continue;
                        l.Add(_nodes.Count); _nodes.Add(new(x, y, z, (float)up));
                    }
            }
        }
        var seen = new bool[_nodes.Count]; var queue = new Queue<int>();
        int start = Enumerable.Range(0, _nodes.Count).MinBy(i => Math.Pow(_nodes[i].X * Cell - scene.Spawn.X, 2) + Math.Pow(_nodes[i].Y * Cell - scene.Spawn.Y, 2) + 4 * Math.Pow(_nodes[i].Z - scene.Spawn.Z + 22, 2));
        seen[start] = true; queue.Enqueue(start);
        while (queue.TryDequeue(out int n))
        {
            var p = _nodes[n]; Reached++;
            for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++)
            {
                if (dx == 0 && dy == 0) continue;
                double d = Cell * Math.Sqrt(dx * dx + dy * dy);
                var there = _at.GetValueOrDefault((p.X + dx, p.Y + dy));
                bool ground = there != null && there.Any(i => _nodes[i].Z <= p.Z + 64);
                if (!ground)
                {
                    // (Two steps on too: a hair's gap in the grid is none.)
                    if (there == null && !Blocked(p, p.X + dx, p.Y + dy, p.Z)) (_at.ContainsKey((p.X + 2 * dx, p.Y + 2 * dy)) ? Holes : Falls).Add(new((p.X + dx) * Cell, (p.Y + dy) * Cell, p.Z));
                    continue;
                }
                // Down: what he comes to first; up: a slope he can walk or charge, or a ledge he can jump to and stand on.
                foreach (int i in there!)
                {
                    if (seen[i]) continue;
                    var q = _nodes[i]; double rise = q.Z - p.Z;
                    if (rise > 64 || rise > 0 && q.Up < steepest) continue;
                    if (rise < 0 && there.Any(j => _nodes[j].Z <= p.Z + 20 && _nodes[j].Z > q.Z + 60)) continue;
                    if (Blocked(p, q.X, q.Y, Math.Max(p.Z, q.Z))) continue;
                    seen[i] = true; queue.Enqueue(i);
                }
            }
        }
    }

    private bool Blocked(Node p, int x, int y, float z)
    {
        double ax = p.X * Cell + 0.37, ay = p.Y * Cell + 0.61, bx = x * Cell + 0.37, by = y * Cell + 0.61;
        for (int gx = (int)Math.Floor(Math.Min(ax, bx) / 200); gx <= (int)Math.Floor(Math.Max(ax, bx) / 200); gx++) for (int gy = (int)Math.Floor(Math.Min(ay, by) / 200); gy <= (int)Math.Floor(Math.Max(ay, by) / 200); gy++)
        {
            if (!_wallAt.TryGetValue((gx, gy), out var l)) continue;
            foreach (int i in l) foreach (double up in new[] { 24.0, 50 })
            {
                var (a, b, c) = _walls[i]; double h = z + up;
                double nx = (b.Y - a.Y) * (double)(c.Z - a.Z) - (b.Z - a.Z) * (double)(c.Y - a.Y), ny = (b.Z - a.Z) * (double)(c.X - a.X) - (b.X - a.X) * (double)(c.Z - a.Z), nz = (b.X - a.X) * (double)(c.Y - a.Y) - (b.Y - a.Y) * (double)(c.X - a.X);
                double s0 = (ax - a.X) * nx + (ay - a.Y) * ny + (h - a.Z) * nz, s1 = (bx - a.X) * nx + (by - a.Y) * ny + (h - a.Z) * nz;
                if (s0 * s1 > 0 || s0 == s1) continue;
                double t = s0 / (s0 - s1), px = ax + (bx - ax) * t, py = ay + (by - ay) * t;
                bool In(Vector3f o, Vector3f e) { double cx = (e.Y - o.Y) * (h - o.Z) - (e.Z - o.Z) * (py - o.Y), cy = (e.Z - o.Z) * (px - o.X) - (e.X - o.X) * (h - o.Z), cz = (e.X - o.X) * (py - o.Y) - (e.Y - o.Y) * (px - o.X); return cx * nx + cy * ny + cz * nz >= -1e-6; }
                if (In(a, b) && In(b, c) && In(c, a)) return true;
            }
        }
        return false;
    }

    /// <summary>The spots gathered: one for each group within <paramref name="near"/>, with how many.</summary>
    public static List<(Vector3f At, int Count)> Gathered(List<Vector3f> spots, double near = 260)
    {
        var groups = new List<(Vector3f At, int Count)>();
        foreach (var s in spots)
        {
            int g = groups.FindIndex(g => Math.Pow(g.At.X - s.X, 2) + Math.Pow(g.At.Y - s.Y, 2) < near * near);
            if (g < 0) groups.Add((s, 1)); else groups[g] = (groups[g].At, groups[g].Count + 1);
        }
        return groups;
    }
}

internal static partial class PlacesLab
{
    /// <summary><c>--places-falls &lt;cache&gt; &lt;s1&gt; &lt;s2&gt; &lt;s3&gt; &lt;repo&gt; &lt;ignored&gt; [levels] [none]</c>: small levels, each with one kept place in turn (or none): what of the ground's
    /// edge Spyro gets to, at two measures of what he climbs.</summary>
    public static int FallsOf(string[] a)
    {
        var catalog = LevelCatalog.Load(a[5]); var library = SceneryLibrary.Load(SceneryLibrary.FolderIn(a[1]))!; var looks = RandomLevelCases.Looks()!;
        var themes = LevelThemes.All.Concat(looks.Spyro2).Concat(looks.Yotd).DistinctBy(t => t.Key).ToList();
        string wanted = a.Length > 7 ? a[7] : ""; bool none = a.Length > 8 && a[8] == "none"; int bad = 0, levels = 0;
        foreach (var (place, index) in library.Places.Select((p, i) => (p, i)).Where(p => wanted.Split('/') is [var x, var y] ? p.i % int.Parse(y) == int.Parse(x) : wanted.Split(',').Contains($"{p.i}")))
        {
            string look = themes.MinBy(t => PlaceDealer.Apart(place, library, t))!.Key;
            RandomLevelResult? result = null;
            for (int seed = 1; seed <= 3 && (result == null || !none && result.Report.Places.Count == 0); seed++)
                try { result = RandomLevelGenerator.Generate(new() { Seed = seed, Style = LevelStyle.Valley, Size = LevelSize.Small, Theme = look, GivenPlaces = none ? null : new([place]) }, catalog, new([.. Enumerable.Range(0, 200).Select(k => (9999, k))], Path.GetTempPath()), compile: false, source: RandomLevelCases.LookSource(), scenery: library, looks: looks); }
                catch (InvalidDataException) { }
            if (result == null || !none && result.Report.Places.Count == 0) continue;
            levels++;
            string line = $"{index}\t{(none ? look : place.Id)}";
            bool any = false;
            foreach (double steep in new[] { 0.9, 0.77 })
            {
                var walk = new FallWalk(result.Scene, steep);
                var at = none ? new Vector3f(0, 0, 0) : result.Report.Places[0].At; double r = none ? 0 : place.Radius + 500;
                string Of(List<Vector3f> spots) => string.Join(" ", FallWalk.Gathered(spots).OrderByDescending(g => g.Count).Take(5).Select(g => $"{g.At.X:0},{g.At.Y:0},{g.At.Z:0}x{g.Count}{(!none && Math.Pow(g.At.X - at.X, 2) + Math.Pow(g.At.Y - at.Y, 2) < r * r ? "*" : "")}"));
                line += $"\t[{steep}] ground {walk.Reached} falls {walk.Falls.Count}: {Of(walk.Falls)} holes {walk.Holes.Count}: {Of(walk.Holes)}";
                any |= walk.Falls.Count + walk.Holes.Count > 0;
            }
            if (any) bad++;
            Console.WriteLine(line);
        }
        Console.WriteLine($"{bad} of {levels} levels with an edge Spyro gets to");
        return 0;
    }
}
