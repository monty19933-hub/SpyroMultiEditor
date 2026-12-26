using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Generation;

/// <summary>Leaves out made land that stands inside a real place's own wall: steep faces between corners of the place's edge, a few units
/// behind the wall. Nobody sees them, but the game sorts what it draws by how far it is, not by what hides what, and showed them as
/// dark splinters in the wall. The same goes for a slope farther behind that nobody can see over or past the wall.</summary>
internal static class PlaceHug
{
    /// <summary>How near the place's wall all of such a face is.</summary>
    private const double Near = 30;
    /// <summary>How far behind the place's edge a slope still sorts before its wall.</summary>
    private const double Behind = 200;
    /// <summary>Tests only: they stay.</summary>
    [ThreadStatic] internal static bool RuleOff;

    /// <returns>How many were left out, and how many stay because the sky would show without them from where Spyro walks.</returns>
    public static (int Dropped, int Kept) Drop(List<TerrainPiece> pieces, TerrainPlan plan, Vector3f start) => Drop(pieces, [.. plan.Zones.Where(z => z.Place != null).Select(z => (z.Id, z.Place!))], start);

    /// <param name="places">The places, and the layer their faces have.</param>
    public static (int Dropped, int Kept) Drop(List<TerrainPiece> pieces, IReadOnlyList<(int Id, PlacedPlace Place)> places, Vector3f start)
    {
        if (RuleOff) return default;
        var gone = new HashSet<int>(); var hidden = new HashSet<int>();
        foreach (var zone in places)
        {
            var rim = zone.Place.Rim.Select(r => ((int)Math.Round(r.At.X), (int)Math.Round(r.At.Y))).ToHashSet(); var walls = new List<(Vector3f A, Vector3f B, Vector3f C)>();
            foreach (var p in pieces) if (p.Layer == zone.Id && (p.Scenery != null || p.Drawn) && Math.Abs(SceneryCutter.Up(p.Corners, p.FrontReversed)) < 0.7) for (int t = 2; t < p.Corners.Length; t++) walls.Add((p.Corners[0], p.Corners[t - 1], p.Corners[t]));
            var edge = zone.Place.Edge;
            for (int k = 0; k < pieces.Count; k++)
            {
                var p = pieces[k]; if (p.Scenery != null || p.Drawn || p.Shadow != null || p.Texture != null || p.Group != null || p.Kind != null || p.Patch) continue;
                // (Too steep to walk on: what he can walk on stays, seen or not.)
                if (Math.Abs(SceneryCutter.Up(p.Corners, p.FrontReversed)) < 0.9 && p.Corners.Select(c => TerrainHull.Distance(edge, c.X, c.Y)).ToArray() is var away && away.Min() < 30 && away.Max() < Behind) hidden.Add(k);
                int on = p.Corners.Count(c => rim.Contains(((int)Math.Round(c.X), (int)Math.Round(c.Y)))); if (on == 0) continue;
                // (Land across the inside of a bend of its edge, through its walls into its court.)
                if (p.Corners.Max(c => c.Z) - p.Corners.Min(c => c.Z) > 12 && Points(p.Corners).Any(q => TerrainHull.Distance(edge, q.X, q.Y) < -12)) { gone.Add(k); continue; }
                if (on < p.Corners.Length) continue;
                if (Math.Abs(SceneryCutter.Up(p.Corners, p.FrontReversed)) > 0.7) continue;
                if (Points(p.Corners).All(q => walls.Any(w => Away(q, w.A, w.B, w.C) < Near))) gone.Add(k);
            }
        }
        if (gone.Count == 0 && hidden.Count == 0) return default;
        var stands = new List<Vector3f>(); PlacePits.Find(pieces.Where(p => p.Collides && p.Kind == null).Select(p => new CutFace(p.Corners, 0, [], p.TwoSided, p.FrontReversed, true)), start, out _, null, stands);
        hidden.ExceptWith(gone);
        if (hidden.Count > 0 && stands.Count > 0)
        {
            var seen = PlaceClose.Seen([.. pieces.Select(p => (p.Corners, p.TwoSided, p.FrontReversed))], stands);
            foreach (int k in hidden) if (!seen[k]) gone.Add(k);
        }
        int first = gone.Count;
        for (int round = 0; round < 3 && gone.Count > 0; round++)
        {
            var back = new HashSet<int>();
            foreach (var (eye, across, fall, far) in PlaceClose.Through([.. pieces.Where((_, k) => !gone.Contains(k)).Select(p => (p.Corners, p.TwoSided, p.FrontReversed))], stands))
                foreach (int k in gone)
                {
                    var c = pieces[k].Corners;
                    for (int t = 2; t < c.Length; t++) if (PlacePits.Hits(c[0], c[t - 1], c[t], eye.X, eye.Y, eye.Z, across.X * far, across.Y * far, fall * far)) { back.Add(k); break; }
                }
            if (back.Count == 0) break;
            gone.ExceptWith(back);
        }
        int at = 0; pieces.RemoveAll(_ => gone.Contains(at++));
        return (gone.Count, first - gone.Count);
    }

    private static IEnumerable<Vector3f> Points(Vector3f[] c)
    {
        yield return new(c.Average(v => v.X), c.Average(v => v.Y), c.Average(v => v.Z));
        for (int k = 0; k < c.Length; k++) { var (a, b) = (c[k], c[(k + 1) % c.Length]); yield return new((a.X + b.X) / 2, (a.Y + b.Y) / 2, (a.Z + b.Z) / 2); }
    }

    /// <summary>How far a point is from a triangle.</summary>
    internal static double Away(Vector3f p, Vector3f a, Vector3f b, Vector3f c)
    {
        static (double X, double Y, double Z) Sub(Vector3f u, Vector3f v) => (u.X - v.X, u.Y - v.Y, u.Z - v.Z);
        static double Dot((double X, double Y, double Z) u, (double X, double Y, double Z) v) => u.X * v.X + u.Y * v.Y + u.Z * v.Z;
        static (double X, double Y, double Z) Cross((double X, double Y, double Z) u, (double X, double Y, double Z) v) => (u.Y * v.Z - u.Z * v.Y, u.Z * v.X - u.X * v.Z, u.X * v.Y - u.Y * v.X);
        var n = Cross(Sub(b, a), Sub(c, a)); double nn = Dot(n, n);
        if (nn > 1e-6 && Dot(Cross(Sub(b, a), Sub(p, a)), n) >= 0 && Dot(Cross(Sub(c, b), Sub(p, b)), n) >= 0 && Dot(Cross(Sub(a, c), Sub(p, c)), n) >= 0) return Math.Abs(Dot(Sub(p, a), n)) / Math.Sqrt(nn);
        double best = double.MaxValue;
        foreach (var (u, v) in new[] { (a, b), (b, c), (c, a) })
        {
            var e = Sub(v, u); var w = Sub(p, u); double t = Math.Clamp(Dot(w, e) / Math.Max(1e-9, Dot(e, e)), 0, 1), x = w.X - e.X * t, y = w.Y - e.Y * t, z = w.Z - e.Z * t; best = Math.Min(best, x * x + y * y + z * z);
        }
        return Math.Sqrt(best);
    }
}
