using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Generation;

/// <summary>Lets the land meet a place at the height of its floor. In its own level a ramp or a court may stand over a chasm: its side walls
/// lean out and run on down, and its edge, seen from above, is the foot of them. The land made round it began down there too and left a
/// trench hundreds of units deep between the ramp and the hill, which Spyro fell into and never left. Such an edge is raised to the
/// floor beside it, with a ledge from it in to the wall.</summary>
internal static class PlaceRaise
{
    /// <summary>How far under the floor beside it an edge has to be, and how far out from the wall at most.</summary>
    private const double Deep = 40, Wide = 240;
    /// <summary>Tests only: the edges stay at the walls' feet.</summary>
    [ThreadStatic] internal static bool RuleOff;

    public static RealPlace Of(RealPlace place)
    {
        var rim = place.Rim; int n = rim.Length;
        if (RuleOff || n < 3 || !rim.Any(r => r.At.Z < r.FloorZ - Deep)) return place;
        // (Not the squares laid when it was cut: the ledge goes on under them to the wall.)
        var ground = new PlaceTraps.Ground(place.Faces.Where(f => f.Solid && f.Picture >= 0).Select(f => new CutFace(f.Corners, 0, [], f.TwoSided, f.FrontReversed, true)));
        double Area() { double all = 0; for (int k = 0; k < n; k++) { var (p, q) = (rim[k].At, rim[(k + 1) % n].At); all += p.X * (double)q.Y - q.X * (double)p.Y; } return all; }
        double round = Area() >= 0 ? 1 : -1; var opens = new HashSet<int>();
        foreach (var o in place.Openings) for (int k = o.From; ; k = (k + 1) % n) { opens.Add(k); if (k == o.To) break; }
        var to = (PlaceRim[])rim.Clone(); var inner = new Vector3f?[n]; var into = new (double X, double Y)[n];
        // How far in from a point the place itself begins at a height: its wall, or its floor.
        double? In(double x, double y, double h, double dx, double dy)
        {
            for (double d = 0; d < Wide; d += 4) if (ground.Wall(x + dx * d, y + dy * d, h - 3, dx * 4, dy * 4) || ground.Under(x + dx * d, y + dy * d, h + 34) is { } z && z > h - 30) return d;
            return null;
        }
        for (int k = 0; k < n; k++)
        {
            var r = rim[k]; double h = Math.Round(r.FloorZ - 2.0); if (r.At.Z >= r.FloorZ - Deep || opens.Contains(k)) continue;
            // Straight in from the edge there: between the two sides that meet.
            var (a, b) = (rim[(k + n - 1) % n].At, rim[(k + 1) % n].At); double sx = 0, sy = 0;
            foreach (var (p, q) in new[] { (a, r.At), (r.At, b) }) { double ex = q.X - p.X, ey = q.Y - p.Y, el = Math.Sqrt(ex * ex + ey * ey); if (el < 0.5) continue; sx -= round * ey / el; sy += round * ex / el; }
            double len = Math.Sqrt(sx * sx + sy * sy); if (len < 0.1) continue; sx /= len; sy /= len;
            var on = In(r.At.X, r.At.Y, h, sx, sy); into[k] = (sx, sy);
            if (on is not { } far) continue;
            to[k] = r with { At = r.At with { Z = (float)h }, Top = (float)Math.Max(r.Top, h) }; inner[k] = new((float)Math.Round(r.At.X + sx * (far + 6)), (float)Math.Round(r.At.Y + sy * (far + 6)), (float)h);
        }
        if (inner.All(p => p == null)) return place;
        var faces = place.Faces.ToList();
        for (int k = 0; k < n; k++)
        {
            int m = (k + 1) % n; if (inner[k] == null && inner[m] == null) continue;
            // (At the end of a raised stretch the ledge runs to the corner that was right as it was.)
            Vector3f End(int at, int other) => rim[at].At with { Z = to[other].At.Z };
            var (p, q) = (inner[k] ?? End(k, m), inner[m] ?? End(m, k)); var (s, t) = (inner[k] == null ? p : to[k].At, inner[m] == null ? q : to[m].At);
            if ((inner[k] == null || inner[m] == null) && rim[inner[k] == null ? k : m].At.Z < to[inner[k] == null ? m : k].At.Z - Deep) continue;
            // The wall between two corners need not run straight: its line followed in short steps.
            List<Vector3f> line = [p]; double length = Math.Sqrt(Math.Pow(t.X - s.X, 2) + Math.Pow(t.Y - s.Y, 2)); int steps = inner[k] == null || inner[m] == null ? 1 : Math.Max(1, (int)Math.Round(length / 40));
            for (int i = 1; i < steps; i++)
            {
                double u = i / (double)steps, x = s.X + (t.X - s.X) * u, y = s.Y + (t.Y - s.Y) * u, h = s.Z + (t.Z - s.Z) * u, dx = into[k].X + (into[m].X - into[k].X) * u, dy = into[k].Y + (into[m].Y - into[k].Y) * u, len = Math.Sqrt(dx * dx + dy * dy);
                if (len > 0.1 && In(x, y, h, dx / len, dy / len) is { } far) line.Add(new((float)Math.Round(x + dx / len * (far + 6)), (float)Math.Round(y + dy / len * (far + 6)), (float)Math.Round(h)));
            }
            line.Add(q); int half = line.Count / 2; var parts = new List<Vector3f[]>();
            if (line.Count == 2) parts.AddRange(Round([p, s, t, q]));
            else { for (int i = 1; i < line.Count; i++) parts.Add([line[i - 1], i <= half ? s : t, line[i]]); parts.Add([line[half], s, t]); }
            foreach (var c in parts)
            {
                if (c.Distinct().Count() < c.Length || SceneryCutter.Area(c) < 12) continue;
                faces.Add(new(c, -1 - PlaceDealer.AsLevel - (int)SurfaceRole.Ground, [.. c.Select(_ => new ColorRgba(128, 128, 128))], false, SceneryCutter.Up(c, false) < 0, true));
            }
        }
        return place.With(Kerbs(place, faces, inner, to), to);
    }

    /// <summary>A kerb that ended at the drop is a loose strip of stone once ground goes on past it: along a raised edge it, and the ledge,
    /// are the ground they meet.</summary>
    private static List<SceneryFace> Kerbs(RealPlace place, List<SceneryFace> faces, Vector3f?[] inner, PlaceRim[] rim)
    {
        static (double, double, double) Key(Vector3f v) => (Math.Round(v.X), Math.Round(v.Y), Math.Round(v.Z));
        static bool Flat(SceneryFace f) => Math.Abs(SceneryCutter.Up(f.Corners, f.FrontReversed)) > 0.7;
        int n = rim.Length; bool Natural(SceneryFace f) => f.Picture >= 0 && place.Roles.GetValueOrDefault(f.Picture) is TextureRole.Ground;
        double Off(Vector3f c) { double best = double.MaxValue; for (int k = 0; k < n; k++) if (inner[k] is { } a) best = Math.Min(best, inner[(k + 1) % n] is { } b ? SpyroPlanner.SegmentDistance(c.X, c.Y, a.X, a.Y, b.X, b.Y) : Math.Sqrt((c.X - a.X) * (double)(c.X - a.X) + (c.Y - a.Y) * (double)(c.Y - a.Y))); return best; }
        var ground = new Dictionary<(double, double, double), (int Picture, ColorRgba Paint)>();
        foreach (var f in place.Faces) if (Flat(f) && f.Solid && Natural(f)) for (int k = 0; k < f.Corners.Length; k++) ground.TryAdd(Key(f.Corners[k]), (f.Picture, f.Paint[k]));
        if (ground.Count == 0) return faces;
        SceneryFace As(SceneryFace f, int picture) => f with { Picture = picture, Paint = [.. f.Corners.Select(c => ground.Where(g => g.Value.Picture == picture).MinBy(g => Math.Pow(g.Key.Item1 - c.X, 2) + Math.Pow(g.Key.Item2 - c.Y, 2) + 4 * Math.Pow(g.Key.Item3 - c.Z, 2)).Value.Paint)] };
        for (int f = 0; f < place.Faces.Count; f++)
        {
            var c = faces[f]; if (c.Picture < 0 || !c.Solid || !Flat(c) || Natural(c) || c.Corners.Max(v => v.Z) - c.Corners.Min(v => v.Z) > 24) continue;
            // (Two of its corners on the edge, another on the ground.)
            if (c.Corners.Count(v => Off(v) < 40) < 2 || c.Corners.Select(v => ground.TryGetValue(Key(v), out var g) ? g.Picture : -1).Where(p => p >= 0).GroupBy(p => p).OrderByDescending(g => g.Count()).FirstOrDefault() is not { } next) continue;
            faces[f] = As(c, next.Key);
        }
        for (int f = place.Faces.Count; f < faces.Count; f++)
        {
            double x = faces[f].Corners.Average(v => v.X), y = faces[f].Corners.Average(v => v.Y), z = faces[f].Corners.Average(v => v.Z);
            var near = ground.MinBy(g => Math.Pow(g.Key.Item1 - x, 2) + Math.Pow(g.Key.Item2 - y, 2) + 4 * Math.Pow(g.Key.Item3 - z, 2));
            if (Math.Pow(near.Key.Item1 - x, 2) + Math.Pow(near.Key.Item2 - y, 2) < 300 * 300 && Math.Abs(near.Key.Item3 - z) < 60) faces[f] = As(faces[f], near.Value.Picture);
        }
        return faces;
    }

    /// <summary>Four corners as one face when they go round one way, else as the two triangles that do.</summary>
    private static IEnumerable<Vector3f[]> Round(Vector3f[] c)
    {
        c = [.. c.Where((v, k) => v != c[(k + 1) % c.Length])]; if (c.Length < 3) yield break; if (c.Length == 3) { yield return c; yield break; }
        static double Turn(Vector3f a, Vector3f b, Vector3f d) => (b.X - a.X) * (double)(d.Y - a.Y) - (b.Y - a.Y) * (double)(d.X - a.X);
        var turns = Enumerable.Range(0, 4).Select(k => Math.Sign(Turn(c[k], c[(k + 1) % 4], c[(k + 2) % 4]))).ToArray();
        if (turns.All(t => t >= 0) || turns.All(t => t <= 0)) { yield return c; yield break; }
        Vector3f[][] one = [[c[0], c[1], c[2]], [c[0], c[2], c[3]]], two = [[c[1], c[2], c[3]], [c[1], c[3], c[0]]];
        foreach (var t in Math.Sign(Turn(one[0][0], one[0][1], one[0][2])) == Math.Sign(Turn(one[1][0], one[1][1], one[1][2])) ? one : two) yield return t;
    }
}
