using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Generation;

/// <summary>A place stood in a new level: at a point, turned, and mirrored or not. The land round it comes to its edge
/// (<see cref="LandNear"/>); ways come to its openings at its floor's height (<see cref="FloorNear"/>).</summary>
internal sealed class PlacedPlace
{
    /// <summary>How far past a place's edge the sheet stops: the seam between is made of faces joining the two.</summary>
    public const double Margin = 110;
    /// <summary>How far out from its edge the land comes to the height behind its walls.</summary>
    public const double Blend = 420;

    public required RealPlace Place { get; init; }
    public double X, Y, Z, Angle;
    public bool Mirror { get; init; }
    /// <summary>The openings ways come to: the opening, and the zones of the way there.</summary>
    public readonly List<(int Opening, int[] Zones)> Used = [];

    private (double, double, double, double) _at = (double.NaN, 0, 0, 0);
    private PlaceRim[] _rim = [];
    private (double X, double Y)[] _edge = [], _plain = [];
    private double _x0, _y0, _x1, _y1;
    private Dictionary<(int, int), List<(double X, double Y, double Z)>> _floor = [];

    public Vector3f At(Vector3f v)
    {
        double c = SpyroPlanner.Cos(Angle), s = SpyroPlanner.Sin(Angle), x = Mirror ? -v.X : v.X;
        return new((float)Math.Round(X + x * c - v.Y * s), (float)Math.Round(Y + x * s + v.Y * c), (float)Math.Round(Z + v.Z));
    }
    public (double X, double Y) Way(double dx, double dy)
    {
        double c = SpyroPlanner.Cos(Angle), s = SpyroPlanner.Sin(Angle), x = Mirror ? -dx : dx;
        return (x * c - dy * s, x * s + dy * c);
    }
    /// <summary>A rim corner's number in <see cref="Rim"/> (a mirrored place's edge runs the other way round).</summary>
    public int Corner(int k) => Mirror ? Place.Rim.Length - 1 - k : k;

    private void Fresh()
    {
        if (_at == (X, Y, Z, Angle)) return;
        _at = (X, Y, Z, Angle);
        int n = Place.Rim.Length;
        _rim = new PlaceRim[n];
        for (int k = 0; k < n; k++)
        {
            var r = Place.Rim[k];
            // (The edge from a corner to the next: mirrored, the one that led to it.)
            bool floor = Mirror ? Place.Rim[(k + n - 1) % n].Floor : r.Floor;
            _rim[Corner(k)] = new(At(r.At), floor, (float)Math.Round(Z + r.FloorZ), (float)Math.Round(Z + r.Top));
        }
        _edge = [.. _rim.Select(r => ((double)r.At.X, (double)r.At.Y))];
        _plain = Plain(_edge, 10);
        _x0 = _edge.Min(p => p.X); _y0 = _edge.Min(p => p.Y); _x1 = _edge.Max(p => p.X); _y1 = _edge.Max(p => p.Y);
        _floor = [];
        foreach (var (at, _) in Place.Floor)
        {
            var p = At(at);
            var key = ((int)Math.Floor(p.X / 64), (int)Math.Floor(p.Y / 64));
            if (!_floor.TryGetValue(key, out var l)) _floor[key] = l = [];
            l.Add((p.X, p.Y, p.Z));
        }
    }

    /// <summary>The edge where the new level has it, counter-clockwise.</summary>
    public PlaceRim[] Rim { get { Fresh(); return _rim; } }
    public (double X, double Y)[] Edge { get { Fresh(); return _edge; } }
    /// <summary>The edge with its small steps left out (for measuring).</summary>
    public (double X, double Y)[] PlainEdge { get { Fresh(); return _plain; } }

    /// <summary>Signed distance from the edge (negative inside).</summary>
    public double Sdf(double x, double y)
    {
        Fresh();
        // (Far off, near enough: how far from the box round it.)
        double bx = Math.Max(Math.Max(_x0 - x, x - _x1), 0), by = Math.Max(Math.Max(_y0 - y, y - _y1), 0), far = Math.Sqrt(bx * bx + by * by);
        return far > 1500 ? far : TerrainHull.Distance(_plain, x, y);
    }

    /// <summary>The way into an opening where the new level has it: the middle of its line, the way out, its half width, its
    /// floor's height, and how far its floor reaches out past the line.</summary>
    public (double X, double Y, double Z, double Dx, double Dy, double Half, double Front) Opening(int k)
    {
        var o = Place.Openings[k];
        double c = SpyroPlanner.Cos(Angle), s = SpyroPlanner.Sin(Angle), mx = Mirror ? -o.Middle.X : o.Middle.X;
        var (dx, dy) = Way(o.Dx, o.Dy);
        return (X + mx * c - o.Middle.Y * s, Y + mx * s + o.Middle.Y * c, Z + o.Middle.Z, dx, dy, o.Width / 2, o.Front);
    }

    /// <summary>The place's floor beside a point outside it: its edge's floor heights weighted by nearness.</summary>
    public double FloorNear(double x, double y) => Near(x, y, r => r.FloorZ);
    /// <summary>The height the land comes to at the place's edge near a point.</summary>
    public double LandNear(double x, double y) => Near(x, y, r => r.At.Z);
    private double Near(double x, double y, Func<PlaceRim, double> of)
    {
        double sum = 0, weights = 0;
        foreach (var r in Rim)
        {
            double d2 = (r.At.X - x) * (r.At.X - x) + (r.At.Y - y) * (r.At.Y - y) + 400, w = 1 / (d2 * d2);
            sum += w * of(r); weights += w;
        }
        return weights <= 0 ? Z : sum / weights;
    }

    /// <summary>The floor at a point: inside, the floor there (the highest, where there are floors over each other); outside,
    /// the floor beside it.</summary>
    public double FloorAt(double x, double y)
    {
        Fresh();
        if (x < _x0 || y < _y0 || x > _x1 || y > _y1 || Sdf(x, y) > 0) return FloorNear(x, y);
        double best = 64 * 64, z = double.NaN;
        int cx = (int)Math.Floor(x / 64), cy = (int)Math.Floor(y / 64);
        for (int i = cx - 1; i <= cx + 1; i++)
            for (int j = cy - 1; j <= cy + 1; j++)
                foreach (var p in _floor.GetValueOrDefault((i, j)) ?? [])
                {
                    double d = (p.X - x) * (p.X - x) + (p.Y - y) * (p.Y - y);
                    if (d < best - 200 || d < best + 200 && !(p.Z <= z)) { best = Math.Min(best, d); z = p.Z; }
                }
        return double.IsNaN(z) ? FloorNear(x, y) : z;
    }

    /// <summary>The place's faces where the new level has them.</summary>
    /// <param name="zone">The zone it stands in (<see cref="TerrainPiece.Layer"/>).</param>
    public IEnumerable<TerrainPiece> Pieces(int zone)
    {
        foreach (var f in PlaceMouth.Faces(Place, [.. Used.Select(u => u.Opening).Distinct().Order()]))
        {
            var corners = f.Corners.Select(At).ToArray();
            if (corners.Distinct().Count() != corners.Length || SpyroStructures.Degenerate(corners)) continue;
            bool reversed = Mirror ? !f.FrontReversed : f.FrontReversed;
            bool wall = Math.Abs(SceneryCutter.Up(corners, reversed)) < 0.5;
            if (f.Picture < 0)
            {
                // (In one of the level's own textures: PlaceDealer.)
                int own = -1 - f.Picture; bool shadow = own >= PlaceDealer.AsLevel;
                yield return new TerrainPiece(corners, (SurfaceRole)(own % PlaceDealer.AsLevel), [.. corners.Select(_ => 0.5)], null, zone, wall)
                { Paint = f.Paint, Drawn = true, Shadow = shadow ? [.. f.Paint.Select(c => c.G / 128.0)] : null, TwoSided = f.TwoSided, FrontReversed = reversed, Collides = f.Solid, Natural = true, Order = f.Order };
                continue;
            }
            yield return new TerrainPiece(corners, wall ? SurfaceRole.Brick : SurfaceRole.Ground, [.. corners.Select(_ => 0.5)], null, zone, wall)
            { Scenery = f.Picture, Paint = f.Paint, TwoSided = f.TwoSided, FrontReversed = reversed, Collides = f.Solid, Order = f.Order };
        }
    }

    /// <summary>An outline with the corners that stand out from the line between their neighbours by no more than
    /// <paramref name="most"/> left out.</summary>
    internal static (double X, double Y)[] Plain((double X, double Y)[] edge, double most)
    {
        var keep = Enumerable.Repeat(true, edge.Length).ToArray();
        void Split(int a, int b)
        {
            double far = most; int at = -1;
            for (int k = a + 1; k < b; k++)
            {
                double d = SpyroPlanner.SegmentDistance(edge[k % edge.Length].X, edge[k % edge.Length].Y, edge[a % edge.Length].X, edge[a % edge.Length].Y, edge[b % edge.Length].X, edge[b % edge.Length].Y);
                if (d > far) { far = d; at = k; }
            }
            if (at < 0) { for (int k = a + 1; k < b; k++) keep[k % edge.Length] = false; return; }
            Split(a, at); Split(at, b);
        }
        int half = Enumerable.Range(0, edge.Length).MaxBy(k => Math.Pow(edge[k].X - edge[0].X, 2) + Math.Pow(edge[k].Y - edge[0].Y, 2));
        Split(0, half); Split(half, edge.Length);
        return [.. edge.Where((_, k) => keep[k])];
    }
}

/// <summary>The places a random level is to be laid out from, best first (<see cref="SpyroPlanner"/> takes them in turn).</summary>
internal sealed record PlaceDeal(IReadOnlyList<RealPlace> Places)
{
    public int Pictures => Places.SelectMany(p => p.Pictures).Distinct().Count();
    /// <summary>The joins of its places tried so far (<see cref="PlaceJoin.Of"/>; null: they do not go together there).</summary>
    public Dictionary<(RealPlace, int, RealPlace, int, bool, bool), RealPlace?> Joins { get; } = [];

    /// <summary>The places with no more than <paramref name="most"/> pictures between them: while there are more, the one that shows
    /// least and has a near likeness takes that one's place (how unlike they are times how much of it there is, least first).</summary>
    public PlaceDeal Folded(int most) => Folded(most, out _);

    /// <param name="lost">How much of what is seen of the places changes by it: the share of their faces whose picture goes, each by how
    /// unlike the one it gets is (0: nothing, 0.1: a tenth of them look like something else).</param>
    public PlaceDeal Folded(int most, out double lost)
    {
        lost = 0;
        var thumbs = new Dictionary<int, byte[]>(); var area = new SortedDictionary<int, double>();
        foreach (var p in Places)
        {
            foreach (var (k, t) in p.Thumbs) thumbs.TryAdd(k, t);
            foreach (var f in p.Faces) if (f.Picture >= 0) area[f.Picture] = area.GetValueOrDefault(f.Picture) + SceneryCutter.Area(f.Corners);
        }
        if (area.Count <= most) return this;
        var to = new Dictionary<int, int>(); var unlike = new Dictionary<(int, int), double>();
        double Unlike(int a, int b)
        {
            if (a > b) (a, b) = (b, a);
            if (unlike.TryGetValue((a, b), out double d)) return d;
            if (!thumbs.TryGetValue(a, out var p) || !thumbs.TryGetValue(b, out var q)) return unlike[(a, b)] = 1e6;
            double each = 0, r = 0, g = 0, l = 0;
            for (int k = 0; k < 192; k += 3)
            {
                double dr = p[k] - q[k], dg = p[k + 1] - q[k + 1], db = p[k + 2] - q[k + 2];
                each += dr * dr + dg * dg + db * db; r += dr; g += dg; l += db;
            }
            // (Colour as a whole counts most: the pattern is small from Spyro's camera.)
            return unlike[(a, b)] = Math.Sqrt(each / 64 + 3 * (r * r + g * g + l * l) / 4096);
        }
        double all = area.Values.Sum(), changed = 0; var whole = new Dictionary<int, double>(area);
        while (area.Count > most)
        {
            (double Cost, int From, int Into) least = (double.MaxValue, -1, -1);
            foreach (int a in area.Keys) foreach (int b in area.Keys)
            {
                if (a == b || area[a] > area[b]) continue;
                double cost = Unlike(a, b) * Math.Pow(area[a], 0.6);
                if (cost < least.Cost) least = (cost, a, b);
            }
            if (least.From < 0) break;
            area[least.Into] += area[least.From]; area.Remove(least.From);
            foreach (int k in to.Keys.ToList()) if (to[k] == least.From) to[k] = least.Into;
            to[least.From] = least.Into;
        }
        foreach (var (from, into) in to) changed += whole[from] * Math.Min(1, Unlike(from, into) / 90);
        lost = changed / Math.Max(1, all);
        // (The colour a face had is kept on its new picture, as far as paint can.)
        var averages = new Dictionary<int, ColorRgba>(); foreach (var p in Places) foreach (var (k, v) in p.Averages) averages.TryAdd(k, v);
        return new([.. Places.Select(p => p.With([.. p.Faces.Select(f => !to.TryGetValue(f.Picture, out int into) ? f
            : f with { Picture = into, Paint = averages.TryGetValue(f.Picture, out var was) && averages.TryGetValue(into, out var now) ? PlaceDealer.Shades([.. f.Paint.Select(c => TextureCoherence.Drawn(was, c))], now) : f.Paint })]))]);
    }
}
