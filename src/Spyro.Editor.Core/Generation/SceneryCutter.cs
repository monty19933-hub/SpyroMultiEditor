using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Generation;

/// <summary>A face of a level as the scenery cutter reads it: corners in a built level's order (in the level's own
/// coordinates), its picture (an index the caller gives), corner colours, sides, and whether Spyro bumps into it.</summary>
internal sealed record CutFace(Vector3f[] Corners, int Picture, ColorRgba[] Paint, bool TwoSided, bool FrontReversed, bool Solid)
{
    /// <summary><see cref="AuthoredSurface.Order"/>, as its own level has it.</summary>
    public int Order { get; init; }
}

/// <summary>A piece cut out of a level: its faces about its foot (the middle of what stands on the ground across, its
/// lowest point up), its measures and where its foot stood in its level; <see cref="Signature"/> tells copies apart.</summary>
internal sealed record CutPiece(List<CutFace> Faces, float Radius, float Height, float Trunk, Vector3f At, string Signature)
{
    public int Copies { get; init; } = 1;
    /// <summary>The way its front looks (towards the open floor round it in its level; null: open all round), and its
    /// footprint's half width across that way and half depth along it.</summary>
    public float? Front { get; init; }
    public float HalfWidth { get; init; }
    public float HalfDepth { get; init; }
}

/// <summary>What the cutter takes as a piece: how many faces, how wide, how tall, how much of it may be floor, how big its
/// faces may be on average. <see cref="Small"/>: trees, rocks, lamps and the like (as before buildings came in);
/// <see cref="Structures"/>: buildings (houses, huts, castles, temples, windmills, bridges), kept only where they are
/// bigger than <see cref="Small"/> takes (smaller ones it has already cut).</summary>
internal sealed record CutRules(int MinFaces, int MaxFaces, float MaxSpan, float MinHeight, double MaxFloor, double MaxMeanArea, bool OnlyBigger)
{
    public static readonly CutRules Small = new(SceneryCutter.MinFaces, SceneryCutter.MaxFaces, SceneryCutter.MaxSpan, SceneryCutter.MinHeight, 0.3, 200 * 200, false);
    public static readonly CutRules Structures = new(12, 520, 1800, 150, 0.5, 300 * 300, true);
}

/// <summary>Cuts the free-standing pieces out of a level's faces (<see cref="LevelProps.Extract"/>'s way, for every level of
/// both games): faces that are not floor, joined corner to corner, with the floor faces that lie wholly on them (a
/// tower's top, a crown's top); a group that is small enough across, tall enough, not mostly floor and standing on the
/// level's floor is a piece. Copies of one piece (same faces, pictures and size) are kept once.</summary>
internal static partial class SceneryCutter
{
    public const int MinFaces = 6, MaxFaces = 160;
    public const float MaxSpan = 620, MinHeight = 60, MinSide = 30;
    /// <summary>Two pictures belong together this much or more for their faces to be joined in a welded group.</summary>
    public const double JoinAffinity = 0.12;
    /// <summary>The last cut level's picture affinity (for the lab).</summary>
    [ThreadStatic] internal static Func<int, int, double>? Affinity;

    /// <summary>How much a face looks up (its normal's height over its length; negative for a face that looks down).</summary>
    public static double Up(Vector3f[] p, bool reversed)
    {
        double nx = 0, ny = 0, nz = 0;
        for (int k = 0; k < p.Length; k++)
        {
            var a = p[k]; var b = p[(k + 1) % p.Length];
            nx += (a.Y - b.Y) * (double)(a.Z + b.Z); ny += (a.Z - b.Z) * (double)(a.X + b.X); nz += (a.X - b.X) * (double)(a.Y + b.Y);
        }
        double len = Math.Sqrt(nx * nx + ny * ny + nz * nz);
        return len <= 0 ? 0 : (reversed ? -nz : nz) / len;
    }

    /// <summary>The face's area (its outline's, projected flat on its own plane).</summary>
    public static double Area(Vector3f[] p)
    {
        double nx = 0, ny = 0, nz = 0;
        for (int i = 1; i + 1 < p.Length; i++)
        {
            double ax = p[i].X - p[0].X, ay = p[i].Y - p[0].Y, az = p[i].Z - p[0].Z, bx = p[i + 1].X - p[0].X, by = p[i + 1].Y - p[0].Y, bz = p[i + 1].Z - p[0].Z;
            nx += ay * bz - az * by; ny += az * bx - ax * bz; nz += ax * by - ay * bx;
        }
        return Math.Sqrt(nx * nx + ny * ny + nz * nz) / 2;
    }

    /// <summary>The level's pieces. <paramref name="usable"/>: pictures a built level can carry (a piece with any other
    /// is left out). <paramref name="upSign"/>: 1 when the level's faces look up as <see cref="Up"/> reads them, -1 when its
    /// game winds them the other way. <paramref name="why"/>: told why each group that is not a piece was turned down.</summary>
    /// <remarks>Most of a level's things are welded into its land (a tree's trunk shares corners with the bank it stands
    /// on), so the land's own faces join everything into one group. A group too big to be a thing is cut again without
    /// the level's land pictures: the ones that cover much of its floor or much of the level.</remarks>
    public static List<CutPiece> Cut(IReadOnlyList<CutFace> faces, Func<int, bool> usable, int upSign = 1, Action<string>? why = null, CutRules? rules = null)
    {
        rules ??= CutRules.Small;
        int n = faces.Count;
        var up = new double[n];
        var area = new double[n];
        var floor = new bool[n];
        for (int i = 0; i < n; i++) { up[i] = upSign * Up(faces[i].Corners, faces[i].FrontReversed); floor[i] = up[i] >= 0.72; area[i] = Area(faces[i].Corners); }
        // The land's pictures: those that cover much of the level's floor, or much of the level.
        double floorArea = 0, allArea = 0;
        var pictureFloor = new Dictionary<int, double>(); var pictureArea = new Dictionary<int, double>();
        for (int i = 0; i < n; i++)
        {
            int p = faces[i].Picture;
            pictureArea[p] = pictureArea.GetValueOrDefault(p) + area[i]; allArea += area[i];
            if (floor[i]) { pictureFloor[p] = pictureFloor.GetValueOrDefault(p) + area[i]; floorArea += area[i]; }
        }
        bool Land(int p) => pictureFloor.GetValueOrDefault(p) >= 0.02 * floorArea || pictureArea.GetValueOrDefault(p) >= 0.04 * allArea;
        bool Ground(int p) => pictureFloor.GetValueOrDefault(p) >= 0.005 * floorArea;
        static (int, int, int) Key(Vector3f v) => ((int)MathF.Round(v.X), (int)MathF.Round(v.Y), (int)MathF.Round(v.Z));
        // Groups of faces (not floor) joined corner to corner, among those <paramref name="take"/> lets in.
        List<List<int>> Join(IEnumerable<int> take, Func<int, int, bool>? may = null)
        {
            var parent = new Dictionary<int, int>();
            int Find(int a) { while (parent[a] != a) { parent[a] = parent[parent[a]]; a = parent[a]; } return a; }
            var owner = new Dictionary<(int, int, int), List<int>>();
            foreach (int i in take)
            {
                parent[i] = i;
                foreach (var v in faces[i].Corners)
                {
                    var key = Key(v);
                    if (!owner.TryGetValue(key, out var others)) owner[key] = others = [];
                    foreach (int other in others)
                    {
                        if (may != null && !may(i, other)) continue;
                        int a = Find(i), b = Find(other); if (a != b) parent[Math.Max(a, b)] = Math.Min(a, b);
                    }
                    others.Add(i);
                }
            }
            var groups = new SortedDictionary<int, List<int>>();
            foreach (int i in parent.Keys.Order())
            {
                int root = Find(i);
                if (!groups.TryGetValue(root, out var list)) groups[root] = list = [];
                list.Add(i);
            }
            return [.. groups.Values];
        }
        // How much two pictures belong together: how often their faces touch, against how much each touches anything
        // (bark and leaves touch each other most; bark touches the ground a little, the ground touches everything).
        var touching = new Dictionary<(int, int), double>();
        var touches = new Dictionary<int, double>();
        {
            var at = new Dictionary<(int, int, int), List<int>>();
            for (int i = 0; i < n; i++)
                foreach (var v in faces[i].Corners)
                {
                    var key = Key(v);
                    if (!at.TryGetValue(key, out var l)) at[key] = l = [];
                    if (l.Count == 0 || l[^1] != i) l.Add(i);
                }
            var pairs = new HashSet<(int, int)>();
            foreach (var l in at.Values)
                for (int a = 0; a < l.Count; a++)
                    for (int b = a + 1; b < l.Count; b++)
                    {
                        int i = Math.Min(l[a], l[b]), j = Math.Max(l[a], l[b]);
                        if (!pairs.Add((i, j))) continue;
                        int pi = faces[i].Picture, pj = faces[j].Picture;
                        if (pi == pj) continue;
                        var key = (Math.Min(pi, pj), Math.Max(pi, pj));
                        touching[key] = touching.GetValueOrDefault(key) + 1;
                        touches[pi] = touches.GetValueOrDefault(pi) + 1; touches[pj] = touches.GetValueOrDefault(pj) + 1;
                    }
        }
        double Together(int a, int b) => a == b ? 1 : touching.GetValueOrDefault((Math.Min(a, b), Math.Max(a, b))) / Math.Sqrt(Math.Max(1, touches.GetValueOrDefault(a)) * Math.Max(1, touches.GetValueOrDefault(b)));
        Affinity = Together;
        var candidates = new List<List<int>>();
        foreach (var group in Join(Enumerable.Range(0, n).Where(i => !floor[i])))
        {
            if (group.Count <= rules.MaxFaces) { candidates.Add(group); continue; }
            // Too big to be a thing (the land with things welded into it): the same again without the land's own
            // pictures, joining faces of two pictures only where those belong together.
            candidates.AddRange(Join(group.Where(i => !Land(faces[i].Picture)), (i, j) => Together(faces[i].Picture, faces[j].Picture) >= JoinAffinity));
        }
        // The floor faces that lie wholly on a group's corners (a tower's top, a crown's top) go with it; the rest are the
        // level's floor, on a grid, for "does it stand on the ground".
        var cornerOf = new Dictionary<(int, int, int), int>();
        for (int g = 0; g < candidates.Count; g++)
            foreach (int i in candidates[g])
                foreach (var v in faces[i].Corners) cornerOf.TryAdd(Key(v), g);
        var onGroup = new HashSet<int>();
        for (int i = 0; i < n; i++)
        {
            if (!floor[i]) continue;
            int at = -1; bool whole = true;
            foreach (var v in faces[i].Corners)
            {
                if (!cornerOf.TryGetValue(Key(v), out int g) || at >= 0 && g != at) { whole = false; break; }
                at = g;
            }
            if (!whole || at < 0) continue;
            // A big group's floor of the land's own picture is the land, not the thing's top.
            if (candidates[at].Count > rules.MaxFaces || Land(faces[i].Picture) && candidates[at].Any(j => Land(faces[j].Picture)) == false && area[i] > 160 * 160) continue;
            candidates[at].Add(i); onGroup.Add(i);
        }
        // A cap of upward faces closing a piece's top (a cone's tip, a dome): faces sharing an edge with a piece whose
        // other corners only such faces of the same piece have (the ground round a trunk's foot has other faces there).
        var users = new Dictionary<(int, int, int), List<int>>();
        for (int i = 0; i < n; i++) foreach (var v in faces[i].Corners) { if (!users.TryGetValue(Key(v), out var l)) users[Key(v)] = l = []; if (l.Count == 0 || l[^1] != i) l.Add(i); }
        int? CapOf(int i)
        {
            if (!floor[i] || onGroup.Contains(i)) return null;
            var on = faces[i].Corners.Where(v => cornerOf.ContainsKey(Key(v))).Select(v => cornerOf[Key(v)]).ToList();
            if (on.Count < 2 || on.Distinct().Count() != 1 || candidates[on[0]].Count > rules.MaxFaces) return null;
            int free = faces[i].Corners.Count(v => !cornerOf.ContainsKey(Key(v)));
            return free is 1 or 2 ? on[0] : null;
        }
        var caps = new List<(int Face, int Group)>();
        for (int i = 0; i < n; i++)
        {
            if (CapOf(i) is not int g) continue;
            bool closed = faces[i].Corners.Where(v => !cornerOf.ContainsKey(Key(v))).All(v => users[Key(v)].All(j => CapOf(j) == g));
            if (closed) caps.Add((i, g));
        }
        foreach (var (i, g) in caps) { candidates[g].Add(i); onGroup.Add(i); }
        const int Cell = 128;
        var ground = new Dictionary<(int, int), List<int>>();
        for (int i = 0; i < n; i++)
        {
            if (!floor[i] || onGroup.Contains(i) || !Ground(faces[i].Picture)) continue;
            var p = faces[i].Corners;
            for (int gx = (int)MathF.Floor(p.Min(v => v.X) / Cell); gx <= (int)MathF.Floor(p.Max(v => v.X) / Cell); gx++)
                for (int gy = (int)MathF.Floor(p.Min(v => v.Y) / Cell); gy <= (int)MathF.Floor(p.Max(v => v.Y) / Cell); gy++)
                {
                    if (!ground.TryGetValue((gx, gy), out var l)) ground[(gx, gy)] = l = [];
                    l.Add(i);
                }
        }
        double? GroundAt(double x, double y, double near)
        {
            if (!ground.TryGetValue(((int)Math.Floor(x / Cell), (int)Math.Floor(y / Cell)), out var list)) return null;
            double? best = null;
            foreach (int i in list)
            {
                var p = faces[i].Corners;
                for (int k = 1; k + 1 < p.Length; k++)
                {
                    var (a, b, c) = (p[0], p[k], p[k + 1]);
                    double det = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
                    if (Math.Abs(det) < 1e-6) continue;
                    double l1 = ((b.X - x) * (c.Y - y) - (b.Y - y) * (c.X - x)) / det, l2 = ((c.X - x) * (a.Y - y) - (c.Y - y) * (a.X - x)) / det, l3 = 1 - l1 - l2;
                    if (l1 < -1e-4 || l2 < -1e-4 || l3 < -1e-4) continue;
                    double z = l1 * a.Z + l2 * b.Z + l3 * c.Z;
                    if (best == null || Math.Abs(z - near) < Math.Abs(best.Value - near)) best = z;
                }
            }
            return best;
        }
        var pieces = new List<CutPiece>();
        var copies = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var list in candidates.OrderBy(c => c.Min()))
        {
            list.Sort();
            string Where() { var cs = list.SelectMany(i => faces[i].Corners).ToList(); return $"{list.Count} faces at {cs.Min(v => v.X):0},{cs.Min(v => v.Y):0},{cs.Min(v => v.Z):0} .. {cs.Max(v => v.X):0},{cs.Max(v => v.Y):0},{cs.Max(v => v.Z):0} pictures {string.Join(",", list.Select(i => faces[i].Picture).Distinct().Order())}"; }
            if (list.Count < rules.MinFaces || list.Count > rules.MaxFaces) { if (list.Count >= rules.MinFaces) why?.Invoke("too many faces: " + Where()); continue; }
            if (list.Count(i => floor[i]) > rules.MaxFloor * list.Count) { why?.Invoke("mostly floor: " + Where()); continue; }
            if (!list.All(i => usable(faces[i].Picture))) { why?.Invoke("pictures: " + Where()); continue; }
            var corners = list.SelectMany(i => faces[i].Corners).ToList();
            float x0 = corners.Min(v => v.X), x1 = corners.Max(v => v.X), y0 = corners.Min(v => v.Y), y1 = corners.Max(v => v.Y), z0 = corners.Min(v => v.Z), z1 = corners.Max(v => v.Z);
            float h = z1 - z0;
            if (Math.Max(x1 - x0, y1 - y0) > rules.MaxSpan || h < rules.MinHeight || Math.Min(x1 - x0, y1 - y0) < MinSide) { why?.Invoke("size: " + Where()); continue; }
            // A building is kept only where it is bigger than the small pieces' cut takes (that cut has the rest).
            if (rules.OnlyBigger && list.Count <= MaxFaces && Math.Max(x1 - x0, y1 - y0) <= MaxSpan) continue;
            // What stands on the ground: the corners in its lowest part; its middle is the piece's foot.
            var foot = corners.Where(v => v.Z <= z0 + Math.Max(12, 0.08 * h)).ToList();
            float fx = foot.Average(v => v.X), fy = foot.Average(v => v.Y);
            // It stands on the level's ground: there is land floor at its foot's height under one of its foot's corners
            // (or under its middle), not a roof on a house's walls, a thing hung on a wall or a ceiling, or floating.
            bool stands = foot.Append(new Vector3f(fx, fy, z0)).Any(v => GroundAt(v.X, v.Y, z0) is double g && g <= z0 + 40 && g >= z0 - 60);
            if (!stands) { why?.Invoke("not on the floor: " + Where()); continue; }
            // Mostly big faces: a stretch of the land's banks or walls, not a thing.
            double meanArea = list.Average(i => area[i]);
            if (meanArea > rules.MaxMeanArea) { why?.Invoke("big faces: " + Where()); continue; }
            var lower = corners.Where(v => v.Z <= z0 + 0.15 * h).ToList();
            float trunk = lower.Max(v => MathF.Sqrt((v.X - fx) * (v.X - fx) + (v.Y - fy) * (v.Y - fy)));
            float radius = corners.Max(v => MathF.Sqrt((v.X - fx) * (v.X - fx) + (v.Y - fy) * (v.Y - fy)));
            var moved = list.Select(i => faces[i] with { Corners = [.. faces[i].Corners.Select(v => new Vector3f(MathF.Round(v.X - fx), MathF.Round(v.Y - fy), MathF.Round(v.Z - z0)))] }).ToList();
            // Copies of the same thing: the same number of faces, the same pictures, the same size (turned any way).
            string signature = $"{list.Count}:{string.Join(",", moved.Select(f => f.Picture).Order())}:{MathF.Round(h / 8)}:{MathF.Round(radius / 8)}";
            // Copies are counted (a piece its level has many of is that level's own kind of tree or rock) and kept once.
            if (copies.TryGetValue(signature, out int c)) { copies[signature] = c + 1; continue; }
            copies[signature] = 1;
            // Its front: the way the level's floor at its foot's height runs on from it (a house's door looks onto the
            // square, its back to the bank); null where the floor runs on all round it about alike.
            double sx = 0, sy = 0, total = 0;
            for (int k = 0; k < 16; k++)
            {
                double angle = k * Math.PI / 8, ux = Math.Cos(angle), uy = Math.Sin(angle);
                int open = 0;
                foreach (double d in new[] { 40.0, 120, 200, 300, 420 })
                    if (GroundAt(fx + ux * (radius + d), fy + uy * (radius + d), z0) is double g && Math.Abs(g - z0) <= 40) open++;
                sx += ux * open; sy += uy * open; total += open;
            }
            float? front = total > 0 && Math.Sqrt(sx * sx + sy * sy) >= 0.15 * total ? (float)Math.Atan2(sy, sx) : null;
            // Its footprint across and along that way (along x when it has none).
            double fa = front ?? 0, cfa = Math.Cos(fa), sfa = Math.Sin(fa);
            float depth = moved.SelectMany(f => f.Corners).Max(v => (float)Math.Abs(v.X * cfa + v.Y * sfa));
            float width = moved.SelectMany(f => f.Corners).Max(v => (float)Math.Abs(-v.X * sfa + v.Y * cfa));
            pieces.Add(new(moved, radius, h, trunk, new(fx, fy, z0), signature) { Front = front, HalfWidth = width, HalfDepth = depth });
        }
        return [.. pieces.Select(p => p with { Copies = copies[p.Signature] })];
    }
}

/// <summary>Sorts a piece by what it is and the looks it suits: its shape (how wide it is low down, how wide up high and
/// where, how tall, how long across, whether it has an opening under it) and its pictures' colours under their paint
/// (leaves green, bark and wood brown, stone grey, snow white, crystals bright and deep, flames warm, sand pale).</summary>
internal static class SceneryClassifier
{
    /// <summary>A piece's measures: its radius, height, how wide it is low down (<see cref="Rb"/>), up high (<see cref="Rc"/>,
    /// the widest above a third of its height) and at the top (<see cref="Rt"/>), where it is widest (<see cref="Zc"/>, a
    /// share of its height), how long it is across (<see cref="Aspect"/>); its colours' shares (all of it, its lower third
    /// and its upper half); how much of it is upright or flat; how open it is (<see cref="Open"/>: the length of its edges
    /// above its foot that only one of its faces has, against all its edges: a cut-off strip of a wall is open, a tree or
    /// a rock closed); whether it has an opening under it.</summary>
    internal sealed record Measures(float R, float H, float Rb, float Rc, float Zc, float Rt, float Aspect,
        Colours All, Colours Low, Colours High, double Vertical, double Flat, double Open, int Faces, int Pictures, bool Hole);

    /// <summary>Shares of a part's area by colour (under the faces' paint, as the game draws them).</summary>
    internal sealed record Colours(double Leaves, double Bark, double Stone, double Snow, double Bright, double Warm, double Sand, double Dark)
    {
        public double Rocky => Stone + Bark + Sand + Dark;
    }

    private static int Hue(double r, double g, double b, out double sat, out double val)
    {
        double hi = Math.Max(r, Math.Max(g, b)), lo = Math.Min(r, Math.Min(g, b));
        sat = hi <= 0 ? 0 : (hi - lo) / hi; val = hi;
        if (hi - lo < 1e-6) return -1;
        double h = hi == r ? 60 * ((g - b) / (hi - lo) % 6) : hi == g ? 60 * ((b - r) / (hi - lo) + 2) : 60 * ((r - g) / (hi - lo) + 4);
        return (int)((h + 360) % 360);
    }

    /// <summary>What a colour is: 0 leaves (green, olive), 1 bark or wood (brown), 2 stone (grey), 3 snow (white), 4 bright
    /// (deep blue, purple, pink, cyan: crystals, magic), 5 warm (flame yellow and orange), 6 sand, 7 dark.</summary>
    private static int Class(double r, double g, double b)
    {
        int hue = Hue(r, g, b, out double sat, out double val);
        if (val <= 46) return 7;
        if (sat <= 0.16) return val >= 170 ? 3 : 2;
        if (hue is >= 62 and < 170) return sat >= 0.75 && val >= 200 && hue >= 100 ? 4 : 0;
        if (hue is >= 170 and < 330) return sat >= 0.35 && val >= 110 ? 4 : 2;
        if (hue is >= 40 and < 62) return sat >= 0.55 && val >= 150 ? 5 : val >= 150 ? 6 : 0;
        // Reds, oranges and browns.
        if (sat >= 0.6 && val >= 190 && g >= 0.45 * r) return 5;
        if (val >= 160 && sat <= 0.5) return 6;
        return 1;
    }

    public static Measures Measure(CutPiece piece, Func<int, ColorRgba> average)
    {
        var faces = piece.Faces;
        float h = Math.Max(1, piece.Height);
        var corners = faces.SelectMany(f => f.Corners).ToList();
        float R(Vector3f v) => MathF.Sqrt(v.X * v.X + v.Y * v.Y);
        float Max(Func<Vector3f, bool> where) => corners.Where(where).Select(R).DefaultIfEmpty(0).Max();
        float rb = Max(v => v.Z <= 0.15f * h), rc = Max(v => v.Z >= 0.33f * h), rt = Max(v => v.Z >= 0.88f * h);
        var widest = corners.MaxBy(R);
        float zc = widest.Z / h;
        // How long it is across: the footprint's long side over its short side, along its own main way.
        double mx = corners.Average(v => v.X), my = corners.Average(v => v.Y), sxx = 0, sxy = 0, syy = 0;
        foreach (var v in corners) { sxx += (v.X - mx) * (v.X - mx); sxy += (v.X - mx) * (v.Y - my); syy += (v.Y - my) * (v.Y - my); }
        double angle = 0.5 * Math.Atan2(2 * sxy, sxx - syy), ux = Math.Cos(angle), uy = Math.Sin(angle);
        double a0 = corners.Min(v => v.X * ux + v.Y * uy), a1 = corners.Max(v => v.X * ux + v.Y * uy), b0 = corners.Min(v => -v.X * uy + v.Y * ux), b1 = corners.Max(v => -v.X * uy + v.Y * ux);
        float aspect = (float)((a1 - a0) / Math.Max(8, b1 - b0));
        var all = new double[8]; var low = new double[8]; var high = new double[8];
        double total = 0, totalLow = 0, totalHigh = 0, vertical = 0, flat = 0;
        foreach (var f in faces)
        {
            double area = SceneryCutter.Area(f.Corners);
            if (area <= 0) continue;
            var t = average(f.Picture);
            double pr = f.Paint.Average(c => c.R), pg = f.Paint.Average(c => c.G), pb = f.Paint.Average(c => c.B);
            int k = Class(Math.Min(255, t.R * pr / 128), Math.Min(255, t.G * pg / 128), Math.Min(255, t.B * pb / 128));
            double z = f.Corners.Average(c => c.Z);
            all[k] += area; total += area;
            if (z <= 0.35 * h) { low[k] += area; totalLow += area; }
            if (z >= 0.5 * h) { high[k] += area; totalHigh += area; }
            double up = Math.Abs(SceneryCutter.Up(f.Corners, f.FrontReversed));
            if (up < 0.3) vertical += area; else if (up >= 0.85) flat += area;
        }
        static Colours C(double[] a, double t) { t = Math.Max(t, 1); return new(a[0] / t, a[1] / t, a[2] / t, a[3] / t, a[4] / t, a[5] / t, a[6] / t, a[7] / t); }
        // Open edges: an edge only one face has (leaves drawn from both sides do not count), above the foot.
        var edges = new Dictionary<((int, int, int), (int, int, int)), int>();
        static (int, int, int) K(Vector3f v) => ((int)MathF.Round(v.X), (int)MathF.Round(v.Y), (int)MathF.Round(v.Z));
        foreach (var f in faces)
            for (int i = 0; i < f.Corners.Length; i++)
            {
                var a = K(f.Corners[i]); var b = K(f.Corners[(i + 1) % f.Corners.Length]);
                var key = a.CompareTo(b) < 0 ? (a, b) : (b, a);
                edges[key] = edges.GetValueOrDefault(key) + (f.TwoSided ? 2 : 1);
            }
        double edgeLength = 0, openLength = 0;
        foreach (var ((a, b), count) in edges)
        {
            double len = Math.Sqrt((double)(a.Item1 - b.Item1) * (a.Item1 - b.Item1) + (double)(a.Item2 - b.Item2) * (a.Item2 - b.Item2) + (double)(a.Item3 - b.Item3) * (a.Item3 - b.Item3));
            edgeLength += len;
            if (count == 1 && Math.Min(a.Item3, b.Item3) > 0.15 * h) openLength += len;
        }
        // An opening under it: its middle (across its long way) has nothing in its lower third, but faces over it.
        bool hole = false;
        if (a1 - a0 >= 160)
        {
            double mid = (a0 + a1) / 2, half = (a1 - a0) * 0.12;
            var middle = corners.Where(v => Math.Abs(v.X * ux + v.Y * uy - mid) <= half).ToList();
            hole = middle.Count > 0 && middle.All(v => v.Z >= 0.4 * h) && corners.Count(v => v.Z <= 0.1 * h) >= 4;
        }
        return new(piece.Radius, h, rb, Math.Max(rc, 1), zc, rt, aspect, C(all, total), C(low, totalLow), C(high, totalHigh),
            vertical / Math.Max(total, 1), flat / Math.Max(total, 1), openLength / Math.Max(edgeLength, 1), faces.Count, faces.Select(f => f.Picture).Distinct().Count(), hole);
    }

    /// <summary>A piece too open to stand as a thing: a cut-off strip of a wall, a ring, a lone face.</summary>
    public static bool Fragment(Measures m) => m.Open > 0.22 || m.Faces < 6;

    public static SceneryKind Kind(Measures m)
    {
        var a = m.All; var hi = m.High; var lo = m.Low;
        bool trunk = m.Rb <= 0.6f * m.Rc && m.Zc >= 0.35f;
        double crown = hi.Leaves + (hi.Snow > 0.15 ? hi.Snow : 0);
        if (m.Hole && m.R >= 100 && m.H >= 140 && a.Leaves < 0.4) return SceneryKind.Arch;
        // Trees by their shape first (a trunk under a wider crown), then by their leaves.
        if (crown >= 0.35 && m.Rb <= 0.35f * m.Rc && m.Zc >= 0.72f && m.H >= 1.5f * m.R && lo.Leaves < 0.5) return SceneryKind.Palm;
        if (crown >= 0.3 && m.Rt <= 0.3f * m.Rc && m.Zc <= 0.55f && m.H >= 1.4f * m.R && a.Bright < 0.3 && (m.Rb <= 0.5f * m.Rc || lo.Leaves >= 0.4)) return SceneryKind.Pine;
        if (crown >= 0.3 && trunk && lo.Leaves < 0.6 && a.Bright < 0.35) return SceneryKind.Tree;
        if (a.Bright >= 0.45) return SceneryKind.Crystal;
        if (a.Warm >= 0.06 && m.H >= 1.8f * m.R && m.R <= 110) return SceneryKind.Lamp;
        if (a.Leaves >= 0.5 && m.H <= 2.2f * m.R && m.Aspect < 2.5f) return SceneryKind.Bush;
        if (a.Bark + a.Dark >= 0.5 && a.Leaves < 0.15 && m.H >= 1.3f * m.R && trunk && m.Faces >= 10) return SceneryKind.DeadTree;
        if (m.Aspect >= 3f && m.H <= 260) return SceneryKind.Fence;
        if (m.H >= 260 && m.R >= 70 && m.Vertical >= 0.45 && m.Rb >= 0.7f * m.Rc) return SceneryKind.Tower;
        if (m.Faces <= 24 && m.H <= 200 && m.Vertical + m.Flat >= 0.9 && a.Bark + a.Sand >= 0.4) return SceneryKind.Crate;
        if (m.R <= 60 && m.H >= 2.5f * m.R && m.H <= 320) return SceneryKind.Fence;
        // A roof: a few faces of one picture rising from its widest edge to a point (a house's, its walls left in the land).
        bool roof = m.Pictures == 1 && m.Faces <= 16 && m.Zc <= 0.1f && m.Rt <= 0.15f * m.Rc && m.H <= 1.3f * m.R;
        if (a.Rocky + a.Snow >= 0.55 && m.H <= 2.6f * m.R && m.Rb >= 0.5f * m.Rc && m.Vertical < 0.8 && !roof) return SceneryKind.Rock;
        if (m.H >= 140) return SceneryKind.Statue;
        return SceneryKind.Other;
    }

    /// <summary>What a building no one has looked at yet most likely is (for the lab's sheets): tall and narrow a tower,
    /// open under its middle an arch, else a house.</summary>
    public static SceneryKind BuildingKind(Measures m) => m.Hole ? SceneryKind.Arch : m.H >= 2.2f * m.R ? SceneryKind.Tower : m.R >= 500 ? SceneryKind.Castle : SceneryKind.House;

    /// <summary>The looks of the games' levels: what each suits.</summary>
    public static SceneryLook LevelLook(SceneryGame game, string level) =>
        (game switch { SceneryGame.SpyroTheDragon => Spyro1Looks, SceneryGame.Spyro2 => Spyro2Looks, _ => YearOfTheDragonLooks }).GetValueOrDefault(level, SceneryLook.None);

    private const SceneryLook G = SceneryLook.Grassy, S = SceneryLook.Snowy, D = SceneryLook.Dark, De = SceneryLook.Desert, C = SceneryLook.Castle, Se = SceneryLook.Seaside, M = SceneryLook.Magical;
    private static readonly Dictionary<string, SceneryLook> Spyro1Looks = new(StringComparer.OrdinalIgnoreCase)
    {
        ["artisans"] = G | C, ["stonehill"] = G, ["darkhollow"] = D | C, ["townsquare"] = G | C, ["toasty"] = G, ["sunnyflight"] = G | Se,
        ["peacekeepers"] = De, ["drycanyon"] = De, ["clifftown"] = Se | C, ["icecavern"] = S, ["doctorshemp"] = De | C, ["nightflight"] = D,
        ["magiccrafters"] = M | G, ["alpineridge"] = G, ["highcaves"] = C | D, ["wizardpeak"] = M | C, ["blowhard"] = G | M, ["crystalflight"] = M,
        ["beastmakers"] = D, ["terracevillage"] = D | G, ["mistybog"] = D, ["treetops"] = G, ["metalhead"] = D, ["wildflight"] = De,
        ["dreamweavers"] = M, ["darkpassage"] = D | C, ["loftycastle"] = C | M, ["hauntedtowers"] = D | C, ["jacques"] = M, ["icyflight"] = S,
        ["gnastysworld"] = Se | D, ["gnorccove"] = Se | D, ["twilightharbor"] = Se | D, ["gnastygnorc"] = D, ["gnastysloot"] = M,
    };
    private static readonly Dictionary<string, SceneryLook> Spyro2Looks = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Summer Forest"] = G | C, ["Glimmer"] = D | M, ["Idol Springs"] = Se | G, ["Colossus"] = S | C, ["Hurricos"] = D, ["Aquaria Towers"] = Se,
        ["Sunny Beach"] = Se, ["Ocean Speedway"] = Se, ["Crush's Dungeon"] = D | C, ["Autumn Plains"] = G | C, ["Skelos Badlands"] = De,
        ["Crystal Glacier"] = S, ["Breeze Harbor"] = Se, ["Zephyr"] = G, ["Metro Speedway"] = C, ["Scorch"] = De, ["Shady Oasis"] = De,
        ["Magma Cone"] = D | De, ["Fracture Hills"] = G, ["Icy Speedway"] = S, ["Gulp's Overlook"] = G | C, ["Winter Tundra"] = S | C,
        ["Mystic Marsh"] = D | M, ["Cloud Temples"] = M | C, ["Canyon Speedway"] = De, ["Robotica Farms"] = D, ["Metropolis"] = D,
        ["Dragon Shores"] = Se | M, ["Ripto's Arena"] = C | M,
    };
    private static readonly Dictionary<string, SceneryLook> YearOfTheDragonLooks = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Sunrise Spring Home"] = G | C, ["Sunny Villa"] = G | Se, ["Cloud Spires"] = M | C, ["Molten Crater"] = De | D, ["Seashell Shore"] = Se,
        ["Sheila's Alp"] = G, ["Crawdad Farm"] = D, ["Midday Garden Home"] = G | M, ["Icy Peak"] = S, ["Enchanted Towers"] = M | C,
        ["Spooky Swamp"] = D, ["Bamboo Terrace"] = G, ["Sgt. Byrd's Base"] = G | C, ["Spider Town"] = D, ["Evening Lake Home"] = D | Se,
        ["Frozen Altars"] = S | C, ["Lost Fleet"] = Se | D, ["Fireworks Factory"] = D | C, ["Charmed Ridge"] = G | C, ["Bentley's Outpost"] = S,
        ["Starfish Reef"] = Se, ["Midnight Mountain Home"] = D | M, ["Crystal Islands"] = M, ["Desert Ruins"] = De, ["Haunted Tomb"] = D | De,
        ["Dino Mines"] = De | D, ["Agent 9's Lab"] = D,
    };

    /// <summary>The looks a piece suits: its level's, and snowy when it is snow-covered.</summary>
    public static SceneryLook Look(SceneryLook level, Measures m) => level | (m.All.Snow >= 0.25 || m.High.Snow >= 0.35 ? SceneryLook.Snowy : SceneryLook.None);
}
