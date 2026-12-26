using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Generation;

/// <summary>Which buildings may stand on open ground, and how deep (2026-12-22: a hut of Fracture Hills stood on a castle's
/// cobbles on the bare underside its own level keeps in the earth). Every reviewed building, statue and arch was looked at
/// from a little below (<see cref="LeftOut"/>), and what the eye misses from one side is measured from all round
/// (<see cref="Bare"/>).</summary>
internal static class SceneryStanding
{
    /// <summary>Pieces cut from a wall, a cliff or a roof: an open back, no foot of their own, or an underside nobody was to
    /// see, too much of it to mend. They stand nowhere.</summary>
    internal static readonly HashSet<string> LeftOut = new(StringComparer.Ordinal)
    {
        "s1:artisans:b5", "s1:darkpassage:27", "s1:darkpassage:b3", "s1:doctorshemp:8", "s1:townsquare:b0", "s1:townsquare:b3", "s2:02:b0", "s2:03:b0", "s2:03:b1",
        "s2:03:b7", "s2:03:b8", "s2:09:23", "s2:12:b1", "s2:21:b6", "s2:23:b2", "s2:24:1", "s2:25:1", "s2:25:13",
        "s2:25:b8", "s3:01:16", "s3:04:b0", "s3:04:b1", "s3:04:b14", "s3:04:b2", "s3:04:b7", "s3:10:b3", "s3:11:b2",
        "s3:11:b3", "s3:13:2", "s3:15:b4", "s3:18:b6", "s3:21:b1", "s3:31:b1", "s3:31:b2", "s3:31:b5", "s3:33:5",
    };

    /// <summary>Pieces that are whole once both sides of their walls are drawn: a gate, a hut or a keep cut from a cliff or a
    /// wall, whose far side nobody was to see. Each was looked at from six sides so. Only backs that can be seen are drawn.</summary>
    private static readonly HashSet<string> BothSides = new(StringComparer.Ordinal)
    {
        "s1:metalhead:26", "s1:metalhead:3", "s1:metalhead:6", "s1:treetops:4", "s1:artisans:b9", "s1:peacekeepers:b1", "s1:terracevillage:1", "s1:artisans:7", "s1:loftycastle:4",
        "s1:gnastysworld:0", "s1:peacekeepers:11", "s2:09:21", "s2:14:b3", "s2:21:1", "s2:21:12", "s2:13:b4", "s2:18:b5", "s2:18:b4",
        "s2:09:4", "s2:09:b0", "s2:24:3", "s2:02:27", "s3:00:12", "s3:00:14", "s3:09:15", "s3:18:b13", "s3:24:14",
        "s3:24:15", "s3:24:17", "s3:27:4", "s3:04:13", "s3:03:17", "s3:09:6", "s3:27:12", "s3:30:0", "s3:31:0",
        "s3:04:b6", "s3:29:0", "s3:01:22", "s3:19:12", "s3:09:2", "s3:28:b2", "s3:00:3", "s3:09:16",
    };
    /// <summary>Round rooms, tunnels and tents made to be seen from within: turned round (and both sides drawn) they are buildings.</summary>
    private static readonly HashSet<string> InsideOut = new(StringComparer.Ordinal)
    {
        "s1:icyflight:2", "s1:artisans:12", "s1:metalhead:16", "s2:16:19", "s3:01:13", "s3:03:13", "s3:11:b0", "s3:27:14", "s3:11:12",
        "s3:31:b6",
    };
    /// <summary>Pieces that stand in a bowl or on a cone of their own, and how deep it belongs under the ground.</summary>
    private static readonly Dictionary<string, float> Bowls = new(StringComparer.Ordinal) { ["s3:28:b2"] = 252 };

    /// <summary>A piece with the sides it lacks: see <see cref="BothSides"/> and <see cref="InsideOut"/>; any other as it is.</summary>
    public static SceneryPiece Mended(SceneryPiece piece)
    {
        string id = piece.Id.Split('~')[0]; bool turned = InsideOut.Contains(id);
        if (!LevelPaint.On || !turned && !BothSides.Contains(id) || piece.Faces.All(f => f.TwoSided)) return piece;
        var round = turned ? piece with { Faces = [.. piece.Faces.Select(f => f with { FrontReversed = !f.FrontReversed })] } : piece;
        var backs = _backs.GetOrAdd((piece.Id, piece.Faces.Count), _ => Backs(round));
        return round with { Faces = [.. round.Faces.Select((f, i) => f.TwoSided || !backs.Contains(i) ? f : f with { TwoSided = true })] };
    }

    /// <summary>The most of a building's outline, from any side, that may be bare: a hair of a doorway's far side, not a wall that
    /// is missing.</summary>
    internal const double MostBare = 0.2, MostBareRock = 0.5;

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<(string, int, int), double> _bare = new();
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<(string, int), HashSet<int>> _backs = new();

    /// <summary>Whether a piece may stand where Spyro walks all round it.</summary>
    public static bool Free(SceneryPiece piece) => !LevelPaint.On || piece.Kind is SceneryKind.Bridge
        || !LeftOut.Contains(piece.Id.Split('~')[0]) && Bare(piece) <= (piece.Building || piece.Kind == SceneryKind.Statue ? MostBare : MostBareRock);

    /// <summary>How much of a piece's outline shows only the inside of a one-sided face, from the worst of twelve sides, seen
    /// from about Spyro's height: the wall there is missing (a tower cut from a castle, whose roof then floats in the air) or
    /// was made to be seen from within (a round room).</summary>
    public static double Bare(SceneryPiece piece) => _bare.GetOrAdd((piece.Id, piece.Faces.Count, piece.Faces.Count(f => f.TwoSided)), _ =>
    {
        double worst = 0;
        foreach (int[] shows in Sides(piece, 12, [4], 22))
        {
            int all = shows.Count(b => b != 0), bare = shows.Count(b => b < 0 && !piece.Faces[-b - 1].TwoSided);
            if (all > 0) worst = Math.Max(worst, bare / (double)all);
        }
        return worst;
    });

    /// <summary>The faces whose back can be seen: from all round at Spyro's height and from above, and, when there is a way
    /// into the piece, from inside it. The game draws a back for nothing where nobody can see it.</summary>
    private static HashSet<int> Backs(SceneryPiece piece)
    {
        var seen = new HashSet<int>();
        foreach (int[] shows in Sides(piece, 24, [4, 20, 45], 44))
            foreach (int at in shows)
                if (at < 0) seen.Add(-at - 1);
        // Inside: the middle at Spyro's height, and whether a level look from there gets out anywhere.
        float foot = piece.Faces.SelectMany(f => f.Corners).Min(v => v.Z);
        var middle = new Vector3f(0, 0, foot + 60);
        bool Hits(double dx, double dy)
        {
            foreach (var f in piece.Faces)
                for (int t = 1; t + 1 < f.Corners.Length; t++)
                    if (Meets(middle, dx, dy, f.Corners[0], f.Corners[t], f.Corners[t + 1])) return true;
            return false;
        }
        int hit = Enumerable.Range(0, 48).Count(k => Hits(Math.Cos(k * Math.PI / 24), Math.Sin(k * Math.PI / 24)));
        if (hit is > 24 and < 48)
            for (int i = 0; i < piece.Faces.Count; i++)
            {
                var c = piece.Faces[i].Corners; double facing = 0;
                for (int t = 1; t + 1 < c.Length; t++)
                {
                    double ax = c[t].X - c[0].X, ay = c[t].Y - c[0].Y, az = c[t].Z - c[0].Z, bx = c[t + 1].X - c[0].X, by = c[t + 1].Y - c[0].Y, bz = c[t + 1].Z - c[0].Z;
                    facing += (ay * bz - az * by) * (middle.X - c[0].X) + (az * bx - ax * bz) * (middle.Y - c[0].Y) + (ax * by - ay * bx) * (middle.Z - c[0].Z);
                }
                if (facing > 0 == piece.Faces[i].FrontReversed) seen.Add(i);
            }
        return seen;
    }

    private static bool Meets(Vector3f from, double dx, double dy, Vector3f a, Vector3f b, Vector3f c)
    {
        double ux = b.X - a.X, uy = b.Y - a.Y, uz = b.Z - a.Z, vx = c.X - a.X, vy = c.Y - a.Y, vz = c.Z - a.Z, hx = dy * vz, hy = -dx * vz, hz = dx * vy - dy * vx;
        double det = ux * hx + uy * hy + uz * hz; if (Math.Abs(det) < 1e-9) return false;
        double sx = from.X - a.X, sy = from.Y - a.Y, sz = from.Z - a.Z, u = (sx * hx + sy * hy + sz * hz) / det; if (u is < 0 or > 1) return false;
        double qx = sy * uz - sz * uy, qy = sz * ux - sx * uz, qz = sx * uy - sy * ux, w = (dx * qx + dy * qy) / det; if (w < 0 || u + w > 1) return false;
        return (vx * qx + vy * qy + vz * qz) / det > 0;
    }

    /// <summary>What is in front in each of <paramref name="cells"/> x cells of the piece's outline, from so many sides and
    /// from so many degrees above level: the face's number + 1, less than 0 when it is the face's back; 0 is nothing.</summary>
    private static IEnumerable<int[]> Sides(SceneryPiece piece, int sides, double[] tilts, int cells)
    {
        double r = Math.Max(1, piece.Faces.SelectMany(f => f.Corners).Max(v => Math.Sqrt((double)v.X * v.X + (double)v.Y * v.Y)));
        var depth = new double[cells * cells]; var shows = new int[cells * cells];
        foreach (double tilt in tilts)
            for (int side = 0; side < sides; side++)
            {
                double a = side * 2 * Math.PI / sides, down = tilt * Math.PI / 180, dx = -Math.Cos(a) * Math.Cos(down), dy = -Math.Sin(a) * Math.Cos(down), dz = -Math.Sin(down);
                double sx = dy, sy = -dx, sl = Math.Sqrt(sx * sx + sy * sy); sx /= sl; sy /= sl;
                double ux = sy * dz, uy = -sx * dz, uz = sx * dy - sy * dx;
                (double X, double Y, double Z) See(Vector3f v) => (v.X * sx + v.Y * sy, v.X * ux + v.Y * uy + v.Z * uz, v.X * dx + v.Y * dy + v.Z * dz);
                double low = double.MaxValue, high = double.MinValue;
                foreach (var f in piece.Faces) foreach (var v in f.Corners) { double y = See(v).Y; low = Math.Min(low, y); high = Math.Max(high, y); }
                Array.Fill(depth, double.MaxValue); Array.Clear(shows);
                for (int n = 0; n < piece.Faces.Count; n++)
                {
                    var c = piece.Faces[n].Corners.Select(See).ToArray();
                    for (int t = 1; t + 1 < c.Length; t++)
                    {
                        var (p, q, s) = (c[0], c[t], c[t + 1]); double area = (q.Y - s.Y) * (p.X - s.X) + (s.X - q.X) * (p.Y - s.Y);
                        if (Math.Abs(area) < 1e-6) continue;
                        // (A front is wound anticlockwise from outside; across the screen to the right and up it.)
                        bool front = area > 0 != piece.Faces[n].FrontReversed;
                        int i0 = Math.Max(0, (int)((Math.Min(p.X, Math.Min(q.X, s.X)) + r) / (2 * r) * cells) - 1), i1 = Math.Min(cells - 1, (int)((Math.Max(p.X, Math.Max(q.X, s.X)) + r) / (2 * r) * cells) + 1);
                        for (int i = i0; i <= i1; i++)
                            for (int j = 0; j < cells; j++)
                            {
                                double x = -r + 2 * r * (i + 0.5) / cells, y = low + (high - low) * (j + 0.5) / cells;
                                double wp = ((q.Y - s.Y) * (x - s.X) + (s.X - q.X) * (y - s.Y)) / area, wq = ((s.Y - p.Y) * (x - s.X) + (p.X - s.X) * (y - s.Y)) / area, ws = 1 - wp - wq;
                                if (wp < 0 || wq < 0 || ws < 0) continue;
                                double z = wp * p.Z + wq * q.Z + ws * s.Z; int at = i * cells + j;
                                if (z < depth[at]) { depth[at] = z; shows[at] = front ? n + 1 : -n - 1; }
                            }
                    }
                }
                yield return shows;
            }
    }

    /// <summary>The most of its height a building may sink.</summary>
    private const double Deepest = 0.13;

    /// <summary>A building set into the ground as deep as its own level has it: the bottom edge of one cut from a slope is
    /// uneven (one side would hang in the air), and some widen from a narrower ring that belongs under the ground. Faces
    /// that would lie wholly under it are left away.</summary>
    public static SceneryPiece Grounded(SceneryPiece piece)
    {
        if (!LevelPaint.On || !piece.Building || piece.Kind is SceneryKind.Arch or SceneryKind.Bridge || piece.Faces.Count == 0) return piece;
        float foot = piece.Faces.SelectMany(f => f.Corners).Min(v => v.Z), most = (float)(Deepest * piece.Height), deep = Bowls.TryGetValue(piece.Id.Split('~')[0], out float bowl) ? bowl : Math.Max(Rim(piece, foot, most), Ring(piece, foot, most));
        if (deep <= 4) return piece;
        var faces = piece.Faces.Where(f => f.Corners.Max(v => v.Z) > foot + deep + 2)
            .Select(f => f with { Corners = [.. f.Corners.Select(v => new Vector3f(v.X, v.Y, v.Z - deep))] }).ToList();
        return piece with { Faces = faces, Height = piece.Height - deep };
    }

    /// <summary>How far up the open bottom edge reaches (level or slanting edges of one face only, near the foot).</summary>
    private static float Rim(SceneryPiece piece, float foot, float most)
    {
        var edges = new Dictionary<(Vector3f, Vector3f), int>();
        foreach (var f in piece.Faces)
            for (int i = 0; i < f.Corners.Length; i++)
            {
                var (a, b) = (f.Corners[i], f.Corners[(i + 1) % f.Corners.Length]);
                if (a == b) continue;
                var key = (a.X, a.Y, a.Z).CompareTo((b.X, b.Y, b.Z)) < 0 ? (a, b) : (b, a);
                edges[key] = edges.GetValueOrDefault(key) + 1;
            }
        float up = 0;
        foreach (var ((a, b), n) in edges)
        {
            float top = Math.Max(a.Z, b.Z) - foot, rise = Math.Abs(a.Z - b.Z), along = MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
            if (n == 1 && top <= most && rise <= along) up = Math.Max(up, top);
        }
        return up;
    }

    /// <summary>The height of a lowest ring of faces that widens all round (0: none).</summary>
    private static float Ring(SceneryPiece piece, float foot, float most)
    {
        static double Out(Vector3f v) => Math.Sqrt((double)v.X * v.X + (double)v.Y * v.Y);
        var corners = piece.Faces.SelectMany(f => f.Corners).Distinct().ToList();
        double narrow = corners.Where(v => v.Z <= foot + 3).Max(Out);
        foreach (float z in corners.Select(v => v.Z).Distinct().Where(z => z > foot + 3 && z <= foot + most).Order())
        {
            if (piece.Faces.Any(f => f.Corners.Min(v => v.Z) < z - 2 && f.Corners.Max(v => v.Z) > z + 2)) continue;
            return corners.Where(v => Math.Abs(v.Z - z) <= 2).Min(Out) > 1.06 * narrow ? z - foot : 0;
        }
        return 0;
    }
}
