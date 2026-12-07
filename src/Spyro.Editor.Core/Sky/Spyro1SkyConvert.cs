using System.Buffers.Binary;
using Spyro.Editor.Core.Exporting;

namespace Spyro.Editor.Core.Sky;

/// <summary>What <see cref="Spyro1SkyConvert.ToSpyro2"/> made: the block (Spyro 2's and Year of the Dragon's sky layout), its
/// parts, how many drawing layers the sky's overlapping triangles needed, its triangles (after any were halved), how many
/// were halved, and the widest part (degrees from its middle to its farthest corner).</summary>
public sealed record Spyro1SkyConversion(byte[] Block, int Parts, int Layers, int Triangles, int Halved, double WidestPart, int Heads);

/// <summary>Turns a Spyro the Dragon sky into the sky layout of Spyro 2 and Year of the Dragon (<see cref="Spyro2.Spyro2Sky"/>),
/// so the other two games can show Spyro the Dragon's skies. Both games draw a sky as untextured triangles with a colour at
/// each corner, round the camera, 1,024 units away, in the same camera axes (VX = −Y, VY = −Z, VZ = X of the world), so
/// every corner keeps its exact position and colour; only the packing differs:
/// <list type="bullet">
/// <item>Spyro the Dragon (USA 0x8004EBA8): parts of up to 256 corners and colours, each triangle 8 bytes, a part culled when
/// its centre's depth is not more than its radius;</item>
/// <item>Spyro 2 / Year of the Dragon (Spyro 2 USA 0x80029170, Year of the Dragon 0x8001C3FC; the same code): at most 64 parts
/// (one visibility byte each at 0x1F8003C0), each at most 240 corners (their screen points fill the scratchpad below those
/// bytes) and 127 colours (7-bit indices; 0x800683F0's 512 bytes take a part's colours through the distance fade), corners
/// packed into 32 bits (11 bits across, 11 deep, 10 up from the part's origin), triangles as strips (a head word: three
/// colours, the first corner and up to 7 more triangles; then 16-bit entries: a corner, a colour and whether the strip turns);
/// a part is drawn while its centre lies within its own reach plus 45 degrees of the view (the header's +4 is
/// 1,024 × cos(reach + 45°), measured: every part of the 36 Spyro 2 and 40 Year of the Dragon skies, to one unit).</item>
/// </list>
/// Parts are kept within <see cref="MaxReach"/> (22.5°) of their middle, so a drawn part never has a corner behind the camera;
/// a triangle wider than that is halved along its longest side, and so is every triangle sharing that side, so the sky has no
/// cracks. Spyro the Dragon draws later triangles over earlier ones: where triangles overlap, the later one goes into a later
/// drawing layer, and each layer's parts are drawn after the earlier layers', so the sky looks the same.</summary>
public static class Spyro1SkyConvert
{
    public const int MaxParts = 64, MaxVertices = 240, MaxColours = 127, MaxExtras = 7;
    /// <summary>The most triangles a sky may have (after halving) before it is refused: Spyro the Dragon's own have at most
    /// 4,278 (Tree Tops), the sky importer makes at most 4,000.</summary>
    public const int MaxTriangles = 12000;
    /// <summary>The widest a part may reach from its middle (degrees): within 45° + reach of the view it is drawn, and then
    /// all its corners must lie in front of the camera (reach + 45° + reach ≤ 90°).</summary>
    public const double MaxReach = 25;
    /// <summary>The radius of the other games' skies (and Spyro the Dragon's).</summary>
    public const int Radius = 1024;

    private readonly record struct Corner(int X, int Y, int Z);      // camera axes: X = VX, Y = VY, Z = VZ
    private readonly record struct Colour(byte R, byte G, byte B);
    private sealed record Tri(Corner A, Corner B, Corner C, Colour CA, Colour CB, Colour CC, int Order)
    {
        public Corner this[int k] => k == 0 ? A : k == 1 ? B : C;
        public Colour Col(int k) => k == 0 ? CA : k == 1 ? CB : CC;
    }

    /// <summary>A Spyro the Dragon sky block (as the level keeps it, or a .sky file's block) in Spyro 2's layout. Throws
    /// <see cref="InvalidDataException"/> when it is not a sky or can't be packed into 64 parts.</summary>
    public static Spyro1SkyConversion ToSpyro2(byte[] spyro1Block)
    {
        if (!Spyro1SkyBlockAnalyzer.IsValidStandaloneSkyBlock(spyro1Block)) throw new InvalidDataException("This is not a Spyro the Dragon sky.");
        var triangles = Read(spyro1Block);
        if (triangles.Count == 0) throw new InvalidDataException("This Spyro the Dragon sky has no triangles.");
        int colours = triangles.SelectMany(t => new[] { t.CA, t.CB, t.CC }).Distinct().Count();
        if (colours > MaxParts * MaxColours)
            throw new InvalidDataException($"This Spyro the Dragon sky has {colours:N0} colours; Spyro 2's sky layout holds at most {MaxParts * MaxColours:N0} ({MaxParts} parts of {MaxColours}).");
        int before = triangles.Count;
        triangles = HalveWide(triangles);
        if (triangles.Count > MaxTriangles)
            throw new InvalidDataException($"This Spyro the Dragon sky has too many triangles for Spyro 2's sky layout ({triangles.Count:N0}; the games' own have at most about 4,300).");
        int halved = triangles.Count - before;
        var (layer, pairs) = Layers(triangles);
        int layers = layer.Length == 0 ? 0 : layer.Max() + 1;
        // Parts cover the sky whatever the layers; where an overlapping pair falls in two parts, the part with the earlier
        // triangle is drawn first (and a part draws its triangles layer by layer). Should that be impossible, each layer is
        // covered on its own and drawn after the one before.
        var parts = Order(triangles, Cover(triangles, [.. Enumerable.Range(0, triangles.Count)]), pairs, layer);
        if (parts.Count > MaxParts)
            throw new InvalidDataException($"This Spyro the Dragon sky needs {parts.Count} parts in Spyro 2's sky layout, which draws at most {MaxParts}.");
        var background = new Colour(spyro1Block[4], spyro1Block[5], spyro1Block[6]);
        var (block, widest, heads) = Encode([.. parts.Select(p => p.Select(i => (triangles[i], layer[i])).ToList())], background);
        _ = Spyro2.Spyro2Sky.Decode(block);
        return new(block, parts.Count, layers, triangles.Count, halved, widest, heads);
    }

    // ---- reading Spyro the Dragon's sky (NativeSkyBuilder has the layout) ----

    private static List<Tri> Read(byte[] block)
    {
        int parts = BinaryPrimitives.ReadInt32LittleEndian(block.AsSpan(8));
        List<Tri> result = [];
        for (int p = 0; p < parts; p++)
        {
            int at = 4 + BinaryPrimitives.ReadInt32LittleEndian(block.AsSpan(12 + 4 * p));
            short S(int o) => BinaryPrimitives.ReadInt16LittleEndian(block.AsSpan(at + o));
            ushort U(int o) => BinaryPrimitives.ReadUInt16LittleEndian(block.AsSpan(at + o));
            int ox = S(8), oy = S(10), oz = S(14), vertices = U(12), count = U(16), colours = U(18);
            int vt = at + 24, ct = vt + 4 * vertices, pt = ct + 4 * colours;
            if (pt + 8 * count > block.Length) throw new InvalidDataException("This Spyro the Dragon sky ends inside a part.");
            Corner CornerAt(int offset)
            {
                uint w = BinaryPrimitives.ReadUInt32LittleEndian(block.AsSpan(vt + offset));
                return new(ox - (int)((w >> 10) & 0x7FF), oy - (int)(w & 0x3FF), oz + (int)(w >> 21));
            }
            Colour ColourAt(int offset) => new(block[ct + offset], block[ct + offset + 1], block[ct + offset + 2]);
            for (int t = 0; t < count; t++)
            {
                uint v = BinaryPrimitives.ReadUInt32LittleEndian(block.AsSpan(pt + 8 * t));
                uint c = BinaryPrimitives.ReadUInt32LittleEndian(block.AsSpan(pt + 8 * t + 4));
                int v0 = (int)(v & 0x3FC), v1 = (int)((v >> 10) & 0x3FC), v2 = (int)(v >> 20);
                int c0 = (int)(c & 0x3FC), c1 = (int)((c >> 10) & 0x3FC), c2 = (int)(c >> 20);
                if (v0 >= 4 * vertices || v1 >= 4 * vertices || v2 >= 4 * vertices || c0 >= 4 * colours || c1 >= 4 * colours || c2 >= 4 * colours)
                    throw new InvalidDataException("A Spyro the Dragon sky triangle names a corner or colour its part does not have.");
                var tri = new Tri(CornerAt(v0), CornerAt(v1), CornerAt(v2), ColourAt(c0), ColourAt(c1), ColourAt(c2), result.Count);
                if (tri.A == tri.B || tri.B == tri.C || tri.A == tri.C) continue;   // a line: draws nothing
                result.Add(tri);
            }
        }
        return result;
    }

    // ---- directions ----

    private static (double X, double Y, double Z) Dir(Corner c)
    {
        double l = Math.Sqrt((double)c.X * c.X + (double)c.Y * c.Y + (double)c.Z * c.Z);
        return l > 0 ? (c.X / l, c.Y / l, c.Z / l) : (0, 0, 1);
    }

    private static double Dot((double X, double Y, double Z) a, (double X, double Y, double Z) b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;

    private static (double X, double Y, double Z) Norm((double X, double Y, double Z) a)
    {
        double l = Math.Sqrt(Dot(a, a));
        return l > 0 ? (a.X / l, a.Y / l, a.Z / l) : (0, 0, 1);
    }

    /// <summary>Close to the narrowest cone round the directions: its middle and its reach (radians).</summary>
    private static ((double X, double Y, double Z) Middle, double Reach) Cone(IReadOnlyList<(double X, double Y, double Z)> dirs)
    {
        double sx = 0, sy = 0, sz = 0;
        foreach (var d in dirs) { sx += d.X; sy += d.Y; sz += d.Z; }
        var c = Norm((sx, sy, sz));
        // Bădoiu–Clarkson: step towards the farthest direction by less each time.
        var best = c; double bestReach = Reach(c, dirs);
        for (int i = 1; i <= 60; i++)
        {
            var far = dirs.MinBy(d => Dot(d, c));
            double t = 1.0 / (i + 1);
            c = Norm((c.X + (far.X - c.X) * t, c.Y + (far.Y - c.Y) * t, c.Z + (far.Z - c.Z) * t));
            double r = Reach(c, dirs);
            if (r < bestReach) { best = c; bestReach = r; }
        }
        return (best, bestReach);
    }

    private static double Reach((double X, double Y, double Z) c, IReadOnlyList<(double X, double Y, double Z)> dirs) =>
        dirs.Count == 0 ? 0 : Math.Acos(Math.Clamp(dirs.Min(d => Dot(d, c)), -1, 1));

    private static double TriangleReach(Tri t) => Cone([Dir(t.A), Dir(t.B), Dir(t.C)]).Reach;

    // ---- halving triangles wider than a part may be ----

    private static Corner Mid(Corner a, Corner b) =>
        new((int)Math.Round((a.X + b.X) / 2.0, MidpointRounding.AwayFromZero), (int)Math.Round((a.Y + b.Y) / 2.0, MidpointRounding.AwayFromZero), (int)Math.Round((a.Z + b.Z) / 2.0, MidpointRounding.AwayFromZero));

    private static Colour Mid(Colour a, Colour b) => new((byte)((a.R + b.R + 1) / 2), (byte)((a.G + b.G + 1) / 2), (byte)((a.B + b.B + 1) / 2));

    private static (Corner, Corner) EdgeKey(Corner a, Corner b) =>
        (a.X, a.Y, a.Z).CompareTo((b.X, b.Y, b.Z)) <= 0 ? (a, b) : (b, a);

    /// <summary>Triangles reaching further than a part may are halved along their longest side; every triangle with that side
    /// is halved at the same point, so no crack opens between neighbours.</summary>
    private static List<Tri> HalveWide(List<Tri> triangles)
    {
        double limit = MaxReach * Math.PI / 180 * 0.98;
        for (int round = 0; round < 8; round++)
        {
            HashSet<(Corner, Corner)> marked = [];
            foreach (var t in triangles)
            {
                if (TriangleReach(t) <= limit) continue;
                var (a, b) = new[] { (t.A, t.B), (t.B, t.C), (t.C, t.A) }.MaxBy(e => Math.Acos(Math.Clamp(Dot(Dir(e.Item1), Dir(e.Item2)), -1, 1)));
                marked.Add(EdgeKey(a, b));
            }
            if (marked.Count == 0) return triangles;
            List<Tri> next = [];
            foreach (var t in triangles) Cut(t, marked, next);
            triangles = next;
            if (triangles.Count > MaxTriangles) return triangles;
        }
        return triangles;
    }

    private static void Cut(Tri t, HashSet<(Corner, Corner)> marked, List<Tri> into)
    {
        for (int k = 0; k < 3; k++)
        {
            Corner a = t[k], b = t[(k + 1) % 3], c = t[(k + 2) % 3];
            if (!marked.Contains(EdgeKey(a, b))) continue;
            Colour ca = t.Col(k), cb = t.Col((k + 1) % 3), cc = t.Col((k + 2) % 3);
            var m = Mid(a, b); var cm = Mid(ca, cb);
            Cut(new Tri(a, m, c, ca, cm, cc, t.Order), marked, into);
            Cut(new Tri(m, b, c, cm, cb, cc, t.Order), marked, into);
            return;
        }
        into.Add(t);
    }

    // ---- drawing layers: a triangle drawn over an earlier one it overlaps goes into a later layer ----

    /// <summary>Each triangle's drawing layer (one more than the latest layer of the earlier triangles it overlaps) and the
    /// overlapping pairs (earlier, later).</summary>
    private static (int[] Layer, List<(int Earlier, int Later)> Pairs) Layers(List<Tri> triangles)
    {
        int n = triangles.Count;
        var cones = triangles.Select(t => Cone([Dir(t.A), Dir(t.B), Dir(t.C)])).ToArray();
        int[] layer = new int[n];
        List<(int, int)> pairs = [];
        for (int j = 0; j < n; j++)
        {
            int l = 0;
            for (int i = 0; i < j; i++)
            {
                if (Dot(cones[i].Middle, cones[j].Middle) < Math.Cos(Math.Min(Math.PI, cones[i].Reach + cones[j].Reach + 1e-6))) continue;
                if (!Overlap(triangles[i], triangles[j], cones[i].Middle, cones[j].Middle)) continue;
                pairs.Add((i, j));
                l = Math.Max(l, layer[i] + 1);
            }
            layer[j] = l;
        }
        return (layer, pairs);
    }

    /// <summary>Whether two triangles cover some of the same sky (more than an edge or a corner): seen from the camera on a
    /// plane square to their middle, no side of either separates them.</summary>
    private static bool Overlap(Tri p, Tri q, (double X, double Y, double Z) mp, (double X, double Y, double Z) mq)
    {
        var m = Norm((mp.X + mq.X, mp.Y + mq.Y, mp.Z + mq.Z));
        var e1 = Norm(Math.Abs(m.X) < 0.9 ? Cross(m, (1, 0, 0)) : Cross(m, (0, 1, 0)));
        var e2 = Cross(m, e1);
        (double, double)[] Flat(Tri t)
        {
            var r = new (double, double)[3];
            for (int k = 0; k < 3; k++)
            {
                var d = Dir(t[k]);
                double depth = Dot(d, m);
                if (depth < 0.05) depth = 0.05;
                r[k] = (Dot(d, e1) / depth, Dot(d, e2) / depth);
            }
            return r;
        }
        var a = Flat(p); var b = Flat(q);
        double size = 0;
        foreach (var (x, y) in a.Concat(b)) size = Math.Max(size, Math.Max(Math.Abs(x), Math.Abs(y)));
        double eps = 1e-4 * Math.Max(size, 1e-3);
        return !Separates(a, b, eps) && !Separates(b, a, eps);
    }

    private static bool Separates((double X, double Y)[] a, (double X, double Y)[] b, double eps)
    {
        for (int k = 0; k < 3; k++)
        {
            var (x0, y0) = a[k]; var (x1, y1) = a[(k + 1) % 3];
            double nx = y1 - y0, ny = x0 - x1, len = Math.Sqrt(nx * nx + ny * ny);
            if (len < 1e-12) continue;
            nx /= len; ny /= len;
            double minA = double.MaxValue, maxA = double.MinValue, minB = double.MaxValue, maxB = double.MinValue;
            foreach (var (x, y) in a) { double d = x * nx + y * ny; minA = Math.Min(minA, d); maxA = Math.Max(maxA, d); }
            foreach (var (x, y) in b) { double d = x * nx + y * ny; minB = Math.Min(minB, d); maxB = Math.Max(maxB, d); }
            if (maxA <= minB + eps || maxB <= minA + eps) return true;
        }
        return false;
    }

    private static (double X, double Y, double Z) Cross((double X, double Y, double Z) a, (double X, double Y, double Z) b) =>
        (a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);

    // ---- parts ----

    private static bool Fits(List<Tri> group)
    {
        HashSet<Corner> corners = []; HashSet<Colour> colours = [];
        foreach (var t in group)
            for (int k = 0; k < 3; k++) { corners.Add(t[k]); colours.Add(t.Col(k)); }
        if (corners.Count > MaxVertices || colours.Count > MaxColours) return false;
        if (corners.Max(c => c.X) - corners.Min(c => c.X) > 2047 || corners.Max(c => c.Z) - corners.Min(c => c.Z) > 2047 || corners.Max(c => c.Y) - corners.Min(c => c.Y) > 1023) return false;
        return Cone([.. corners.Select(Dir)]).Reach <= MaxReach * Math.PI / 180 * 0.995;
    }

    /// <summary>Covers the triangles with parts, one cap at a time: from the triangle hardest to reach (the one with the fewest
    /// others near it), the cap round it holding the most triangles wholly within <see cref="MaxReach"/> of its middle (and
    /// within a part's corners and colours).</summary>
    private static List<List<int>> Cover(List<Tri> triangles, List<int> group)
    {
        List<List<int>> parts = [];
        double limit = MaxReach * Math.PI / 180 * 0.995, cosLimit = Math.Cos(limit), near = Math.Cos(2 * limit);
        int n = group.Count;
        var dirs = group.Select(i => new[] { Dir(triangles[i].A), Dir(triangles[i].B), Dir(triangles[i].C) }).ToArray();
        var cones = dirs.Select(d => Cone(d)).ToArray();
        // Each triangle's neighbours: those a part round it could hold too.
        var around = new List<int>[n];
        for (int i = 0; i < n; i++) around[i] = [];
        for (int i = 0; i < n; i++)
            for (int j = i; j < n; j++)
                if (Dot(cones[i].Middle, cones[j].Middle) >= near) { around[i].Add(j); if (j != i) around[j].Add(i); }
        bool[] done = new bool[n];
        int left = n;
        while (left > 0)
        {
            int seed = -1, fewest = int.MaxValue;
            for (int i = 0; i < n; i++)
            {
                if (done[i]) continue;
                int count = 0;
                foreach (int j in around[i]) if (!done[j]) count++;
                if (count < fewest) { fewest = count; seed = i; }
            }
            // Candidate middles round the seed: as far as the seed still fits, on rings.
            var m = cones[seed].Middle;
            double room = Math.Max(0, limit - cones[seed].Reach);
            var e1 = Norm(Math.Abs(m.X) < 0.9 ? Cross(m, (1, 0, 0)) : Cross(m, (0, 1, 0)));
            var e2 = Cross(m, e1);
            List<(double X, double Y, double Z)> candidates = [m];
            foreach (double f in new[] { 0.25, 0.5, 0.75, 1.0 })
            {
                double a = room * f, ca = Math.Cos(a), sa = Math.Sin(a);
                int steps = f <= 0.25 ? 6 : 12;
                for (int k = 0; k < steps; k++)
                {
                    double t = 2 * Math.PI * k / steps, ct = Math.Cos(t), st = Math.Sin(t);
                    candidates.Add(Norm((m.X * ca + (e1.X * ct + e2.X * st) * sa, m.Y * ca + (e1.Y * ct + e2.Y * st) * sa, m.Z * ca + (e1.Z * ct + e2.Z * st) * sa)));
                }
            }
            List<int> best = [];
            foreach (var c in candidates)
            {
                if (dirs[seed].Any(d => Dot(d, c) < cosLimit)) continue;
                var inside = around[seed].Where(i => !done[i] && dirs[i].All(d => Dot(d, c) >= cosLimit)).OrderByDescending(i => Dot(cones[i].Middle, c)).ToList();
                var taken = Take(triangles, inside, i => group[i]);
                if (taken.Count > best.Count) best = taken;
            }
            if (best.Count == 0) best = [seed];
            foreach (int i in best) done[i] = true;
            left -= best.Count;
            // The part as found may still be too wide for its corners' packing: then it is halved.
            Halve(triangles, [.. best.Select(i => group[i])], parts, 0);
        }
        return parts;
    }

    /// <summary>The parts in an order that draws every overlapping pair's earlier triangle first (a part draws its own layer by
    /// layer). Where parts would have to come before each other, a triangle is moved into its partner's part, or else a part
    /// holding several layers is cut into its first layer and the rest (parts of one layer each can always be ordered).</summary>
    private static List<List<int>> Order(List<Tri> triangles, List<List<int>> parts, List<(int Earlier, int Later)> pairs, int[] layer)
    {
        int[] partOf = new int[triangles.Count];
        for (int p = 0; p < parts.Count; p++) foreach (int i in parts[p]) partOf[i] = p;
        HashSet<int> moved = [];
        while (true)
        {
            var after = new HashSet<int>[parts.Count];
            int[] before = new int[parts.Count];
            for (int p = 0; p < parts.Count; p++) after[p] = [];
            foreach (var (s, t) in pairs)
                if (partOf[s] != partOf[t] && after[partOf[s]].Add(partOf[t])) before[partOf[t]]++;
            Queue<int> ready = new(Enumerable.Range(0, parts.Count).Where(p => before[p] == 0));
            List<int> order = [];
            while (ready.Count > 0)
            {
                int p = ready.Dequeue(); order.Add(p);
                foreach (int q in after[p]) if (--before[q] == 0) ready.Enqueue(q);
            }
            if (order.Count == parts.Count) return [.. order.Select(p => parts[p]).Where(p => p.Count > 0)];
            // A ring of parts that must each come first: join one pair of it into one part.
            var stuck = Enumerable.Range(0, parts.Count).Where(p => before[p] > 0).ToHashSet();
            bool fixedOne = false;
            foreach (var (s, t) in pairs)
            {
                int ps = partOf[s], pt = partOf[t];
                if (ps == pt || !stuck.Contains(ps) || !stuck.Contains(pt)) continue;
                foreach (var (mover, into) in new[] { (t, ps), (s, pt) })
                {
                    if (moved.Contains(mover) || !Fits([.. parts[into].Append(mover).Select(i => triangles[i])])) continue;
                    parts[partOf[mover]].Remove(mover);
                    parts[into].Add(mover);
                    partOf[mover] = into;
                    moved.Add(mover);
                    fixedOne = true;
                    break;
                }
                if (fixedOne) break;
            }
            if (fixedOne) continue;
            int cut = stuck.Where(p => parts[p].Select(i => layer[i]).Distinct().Count() > 1).OrderByDescending(p => parts[p].Count).DefaultIfEmpty(-1).First();
            if (cut < 0) throw new InvalidDataException("This Spyro the Dragon sky's overlapping triangles can't be put in an order Spyro 2 draws.");
            int first = parts[cut].Min(i => layer[i]);
            var rest = parts[cut].Where(i => layer[i] != first).ToList();
            parts[cut] = [.. parts[cut].Where(i => layer[i] == first)];
            foreach (int i in rest) partOf[i] = parts.Count;
            parts.Add(rest);
        }
    }

    /// <summary>As many of <paramref name="order"/> (nearest first) as one part's corners and colours allow.</summary>
    private static List<int> Take(List<Tri> triangles, List<int> order, Func<int, int> of)
    {
        HashSet<Corner> corners = []; HashSet<Colour> colours = [];
        List<int> taken = [];
        foreach (int i in order)
        {
            var t = triangles[of(i)];
            var newCorners = new HashSet<Corner> { t.A, t.B, t.C }; newCorners.ExceptWith(corners);
            var newColours = new HashSet<Colour> { t.CA, t.CB, t.CC }; newColours.ExceptWith(colours);
            if (corners.Count + newCorners.Count > MaxVertices || colours.Count + newColours.Count > MaxColours) continue;
            corners.UnionWith(newCorners); colours.UnionWith(newColours);
            taken.Add(i);
        }
        return taken;
    }

    /// <summary>Halves triangles (across the direction their middles spread most, at the median) until each half fits a part.</summary>
    private static void Halve(List<Tri> triangles, List<int> group, List<List<int>> parts, int depth)
    {
        if (group.Count == 0) return;
        if (Fits([.. group.Select(i => triangles[i])])) { parts.Add(group); return; }
        if (group.Count == 1 || depth > 40) throw new InvalidDataException("A Spyro the Dragon sky triangle is too wide for Spyro 2's sky layout.");
        var middles = group.Select(i => { var t = triangles[i]; return Norm((Dir(t.A).X + Dir(t.B).X + Dir(t.C).X, Dir(t.A).Y + Dir(t.B).Y + Dir(t.C).Y, Dir(t.A).Z + Dir(t.B).Z + Dir(t.C).Z)); }).ToArray();
        (double X, double Y, double Z)[] axes = [(1, 0, 0), (0, 1, 0), (0, 0, 1), Norm((1, 1, 0)), Norm((1, -1, 0)), Norm((1, 0, 1)), Norm((1, 0, -1)), Norm((0, 1, 1)), Norm((0, 1, -1))];
        var axis = axes.MaxBy(a => middles.Max(m => Dot(m, a)) - middles.Min(m => Dot(m, a)));
        var order = Enumerable.Range(0, group.Count).OrderBy(k => Dot(middles[k], axis)).ThenBy(k => group[k]).ToList();
        int half = group.Count / 2;
        Halve(triangles, [.. order.Take(half).Select(k => group[k])], parts, depth + 1);
        Halve(triangles, [.. order.Skip(half).Select(k => group[k])], parts, depth + 1);
    }

    // ---- writing ----

    private static (byte[] Block, double Widest, int Heads) Encode(List<List<(Tri Tri, int Layer)>> parts, Colour background)
    {
        List<byte[]> written = [];
        double widest = 0; int heads = 0;
        foreach (var part in parts)
        {
            var (bytes, reach, h) = EncodePart(part);
            written.Add(bytes); widest = Math.Max(widest, reach); heads += h;
        }
        int n = written.Count;
        int size = 12 + 4 * n + written.Sum(p => p.Length);
        byte[] block = new byte[size];
        BinaryPrimitives.WriteInt32LittleEndian(block, size);
        block[4] = background.R; block[5] = background.G; block[6] = background.B; block[7] = 0;
        BinaryPrimitives.WriteInt32LittleEndian(block.AsSpan(8), n);
        int at = 12 + 4 * n;
        for (int p = 0; p < n; p++)
        {
            BinaryPrimitives.WriteInt32LittleEndian(block.AsSpan(12 + 4 * p), at - 4);
            written[p].CopyTo(block, at);
            at += written[p].Length;
        }
        return (block, widest, heads);
    }

    private static (byte[] Bytes, double Reach, int Heads) EncodePart(List<(Tri Tri, int Layer)> part)
    {
        List<Corner> corners = []; Dictionary<Corner, int> cornerIndex = [];
        List<Colour> colours = []; Dictionary<Colour, int> colourIndex = [];
        int CornerOf(Corner c) { if (!cornerIndex.TryGetValue(c, out int i)) { i = corners.Count; corners.Add(c); cornerIndex[c] = i; } return i; }
        int ColourOf(Colour c) { if (!colourIndex.TryGetValue(c, out int i)) { i = colours.Count; colours.Add(c); colourIndex[c] = i; } return i; }
        // Each triangle as three (corner, colour) pairs, in local numbers.
        var tris = part.Select(x => (x.Layer, Corners: new[] { (CornerOf(x.Tri.A), ColourOf(x.Tri.CA)), (CornerOf(x.Tri.B), ColourOf(x.Tri.CB)), (CornerOf(x.Tri.C), ColourOf(x.Tri.CC)) })).ToList();
        if (corners.Count > MaxVertices || colours.Count > MaxColours) throw new InvalidDataException("A sky part holds too many corners or colours.");

        // The middle and reach (from the rounded middle and the corners as stored), and the culling value.
        var (middle, _) = Cone([.. corners.Select(Dir)]);
        short cx = (short)Math.Round(middle.X * Radius), cy = (short)Math.Round(middle.Y * Radius), cz = (short)Math.Round(middle.Z * Radius);
        var stored = Norm((cx, cy, cz));
        double reach = corners.Max(c => Math.Acos(Math.Clamp(Dot(Dir(c), stored), -1, 1)));
        short limit = (short)Math.Floor(Radius * Math.Cos(Math.Min(reach + Math.PI / 4, Math.PI / 2 - reach)) - 1);

        // The origin: corners lie at x = VZ − ox (11 bits), y = oy − VX (11 bits), z = oz − VY (10 bits).
        int ox = corners.Min(c => c.Z), oy = corners.Max(c => c.X), oz = corners.Max(c => c.Y);

        // Strips layer by layer: an overlapping pair's earlier triangle is drawn first.
        var strips = tris.Select(t => t.Layer).Distinct().Order().SelectMany(l => Strips([.. tris.Where(t => t.Layer == l).Select(t => t.Corners)])).ToList();
        int headBytes = 4 * strips.Count, streamBytes = strips.Sum(s => 2 + 2 * s.Extras.Count);
        int length = 0x14 + 4 * corners.Count + 4 * colours.Count + headBytes + streamBytes;
        byte[] b = new byte[(length + 3) & ~3];
        void S16(int at, int v) => BinaryPrimitives.WriteInt16LittleEndian(b.AsSpan(at), checked((short)v));
        S16(0, cx); S16(2, cy); S16(4, limit); S16(6, cz);
        S16(8, oy); S16(10, oz); b[12] = (byte)corners.Count; b[13] = (byte)colours.Count; S16(14, ox);
        BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(16), checked((ushort)streamBytes));
        BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(18), checked((ushort)headBytes));
        int w = 0x14;
        foreach (var c in corners)
        {
            uint x = (uint)(c.Z - ox), y = (uint)(oy - c.X), z = (uint)(oz - c.Y);
            if (x > 0x7FF || y > 0x7FF || z > 0x3FF) throw new InvalidDataException("A sky part is too wide for its corners' packing.");
            BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(w), (x << 21) | (y << 10) | z); w += 4;
        }
        foreach (var c in colours) { b[w] = c.R; b[w + 1] = c.G; b[w + 2] = c.B; b[w + 3] = 0x30; w += 4; }
        int stream = w + headBytes;
        foreach (var s in strips)
        {
            var (a, ca) = s.First; var (bb, cb) = s.Second; var (c, cc) = s.Third;
            uint head = (uint)s.Extras.Count | (uint)ca << 3 | (uint)cb << 10 | (uint)cc << 17 | (uint)a << 24;
            BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(w), head); w += 4;
            BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(stream), (ushort)(bb | c << 8)); stream += 2;
            foreach (var (v, col, turn) in s.Extras)
            {
                BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(stream), (ushort)(v | col << 8 | (turn ? 0x8000 : 0))); stream += 2;
            }
        }
        return (b, reach * 180 / Math.PI, strips.Count);
    }

    private sealed record Strip((int V, int C) First, (int V, int C) Second, (int V, int C) Third, List<(int V, int C, bool Turn)> Extras);

    /// <summary>The part's triangles as the game's strips: a head draws (first, second, third); each further entry draws the
    /// strip's edge with a new corner, the edge starting as (first, second) and becoming (new, the edge's first) where the
    /// entry turns, else (new, the edge's second) (Spyro 2 USA 0x8002941C).</summary>
    private static List<Strip> Strips(List<(int V, int C)[]> tris)
    {
        bool[] used = new bool[tris.Count];
        var byEdge = new Dictionary<((int, int), (int, int)), List<int>>();
        static ((int, int), (int, int)) Key((int V, int C) p, (int V, int C) q) => p.CompareTo(q) <= 0 ? (p, q) : (q, p);
        for (int i = 0; i < tris.Count; i++)
            for (int k = 0; k < 3; k++)
            {
                var key = Key(tris[i][k], tris[i][(k + 1) % 3]);
                if (!byEdge.TryGetValue(key, out var list)) byEdge[key] = list = [];
                list.Add(i);
            }
        (int Index, (int V, int C) Third)? Next((int V, int C) p, (int V, int C) q, HashSet<int> taken)
        {
            if (!byEdge.TryGetValue(Key(p, q), out var list)) return null;
            foreach (int i in list)
            {
                if (used[i] || taken.Contains(i)) continue;
                var t = tris[i];
                var third = t.First(x => x != p && x != q);
                return (i, third);
            }
            return null;
        }
        List<Strip> strips = [];
        for (int seed = 0; seed < tris.Count; seed++)
        {
            if (used[seed]) continue;
            var t = tris[seed];
            (int[] Perm, List<(int Index, (int V, int C) Corner, bool Turn)> Chain) best = ([0, 1, 2], []);
            foreach (int[] perm in new[] { new[] { 0, 1, 2 }, [1, 2, 0], [2, 0, 1], [1, 0, 2], [0, 2, 1], [2, 1, 0] })
            {
                var chain = new List<(int, (int V, int C), bool)>();
                var taken = new HashSet<int> { seed };
                var p = t[perm[0]]; var q = t[perm[1]];
                while (chain.Count < MaxExtras && Next(p, q, taken) is { } next)
                {
                    taken.Add(next.Index);
                    // Turn when the edge kept with the edge's first corner leads on further.
                    bool turn = Next(next.Third, p, taken) != null && Next(next.Third, q, taken) == null;
                    chain.Add((next.Index, next.Third, turn));
                    q = turn ? p : q;
                    p = next.Third;
                }
                if (chain.Count > best.Chain.Count) best = (perm, chain);
                if (best.Chain.Count == MaxExtras) break;
            }
            used[seed] = true;
            foreach (var (index, _, _) in best.Chain) used[index] = true;
            var extras = best.Chain.Select((x, k) => (x.Corner.V, x.Corner.C, k + 1 < best.Chain.Count && x.Turn)).ToList();
            strips.Add(new(t[best.Perm[0]], t[best.Perm[1]], t[best.Perm[2]], extras));
        }
        return strips;
    }
}
