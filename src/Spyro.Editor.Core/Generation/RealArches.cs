using System.Collections.Concurrent;
using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Generation;

/// <summary>The games' own arches as a homeworld's doorways: an arch cut out of one of the three games' levels
/// (<see cref="SceneryKind.Arch"/>, reviewed) stands round each doorway, and the doorway's opening (the outline the game
/// draws the destination's sky inside, at most ten points and convex: <see cref="DoorwayShapes"/>) is the biggest of the
/// doorway shapes that fits inside the arch's own opening. The arch's way through is measured from its faces: the
/// thin way across its footprint, and under it the clear space walled in by its legs and its top.</summary>
internal static class RealArches
{
    /// <summary>An arch measured for a doorway: the shape and size of the opening that fits it, the way through it (radians,
    /// in the piece's own coordinates), and where the opening's bottom middle lies across and along that way.</summary>
    internal sealed record Fit(SceneryPiece Piece, DoorwayShape Shape, double Scale, double Axis, double U, double D);

    /// <summary>How far an arch's foot is let into the ground (as a house's), and the measuring grid's cell.</summary>
    public const double Sink = 6, Cell = 6;
    /// <summary>An arch no deeper than this (a tunnel is not a doorway), no wider either side of its opening's middle than
    /// the floor the plan keeps clear beside a doorway (<see cref="SpyroPlanner"/>: 250), no taller than a tower.</summary>
    public const double MostDepth = 300, MostHalfWidth = 250, MostHeight = 760;

    private static readonly ConcurrentDictionary<string, Fit?> Measured = new(StringComparer.Ordinal);

    /// <summary>The doorway opening an arch holds (null: it is no arch Spyro can walk through, or none of the shapes fits
    /// it at a size the Doorways tool allows, or the shape would leave much of the arch's opening unfilled).</summary>
    public static Fit? Measure(SceneryPiece piece) => Measured.GetOrAdd(piece.Id, _ => MeasureNow(piece));

    private static Fit? MeasureNow(SceneryPiece piece)
    {
        if (piece.Kind != SceneryKind.Arch || piece.Faces.Count == 0 || piece.Height > MostHeight) return null;
        var points = piece.Faces.SelectMany(f => f.Corners).ToList();
        double mx = points.Average(p => p.X), my = points.Average(p => p.Y);
        double sxx = points.Sum(p => (p.X - mx) * (p.X - mx)), syy = points.Sum(p => (p.Y - my) * (p.Y - my)), sxy = points.Sum(p => (p.X - mx) * (p.Y - my));
        double major = 0.5 * Math.Atan2(2 * sxy, sxx - syy);
        Fit? best = null;
        double bestArea = 0;
        // The way through is the thin way across the footprint as a rule; a squarer arch is tried both ways.
        foreach (double axis in new[] { major + Math.PI / 2, major })
        {
            if (Across(piece, axis) is not { } fit) continue;
            double area = fit.Shape.Width * fit.Shape.Height * fit.Scale * fit.Scale;
            if (area > bestArea) { best = fit; bestArea = area; }
        }
        return best;
    }

    private static Fit? Across(SceneryPiece piece, double axis)
    {
        double ax = SpyroPlanner.Cos(axis), ay = SpyroPlanner.Sin(axis), px = -ay, py = ax;
        var corners = piece.Faces.Select(f => f.Corners.Select(c => (U: c.X * px + c.Y * py, D: c.X * ax + c.Y * ay, Z: (double)c.Z)).ToArray()).ToList();
        var all = corners.SelectMany(c => c).ToList();
        double d0 = all.Min(c => c.D), d1 = all.Max(c => c.D);
        if (d1 - d0 > MostDepth) return null;
        double u0 = all.Min(c => c.U) - 2 * Cell, u1 = all.Max(c => c.U) + 2 * Cell, top = all.Max(c => c.Z) + Cell;
        int nu = (int)Math.Ceiling((u1 - u0) / Cell) + 1, nz = (int)Math.Ceiling(top / Cell) + 1;
        if (nu < 8 || nz < 8 || nu * nz > 400_000) return null;
        var solid = new bool[nu, nz];
        // Every face seen along the way through, and every edge (a face seen edge on still stands in the way).
        void Mark(double u, double z)
        {
            int i = (int)Math.Floor((u - u0) / Cell), k = (int)Math.Floor(z / Cell);
            if (i >= 0 && i < nu && k >= 0 && k < nz) solid[i, k] = true;
        }
        foreach (var face in corners)
        {
            for (int e = 0; e < face.Length; e++)
            {
                var a = face[e]; var b = face[(e + 1) % face.Length];
                int steps = (int)Math.Ceiling(Math.Max(Math.Abs(b.U - a.U), Math.Abs(b.Z - a.Z)) / (Cell / 2)) + 1;
                for (int s = 0; s <= steps; s++) Mark(a.U + (b.U - a.U) * s / steps, a.Z + (b.Z - a.Z) * s / steps);
            }
            for (int t = 1; t + 1 < face.Length; t++)
            {
                var a = face[0]; var b = face[t]; var c = face[t + 1];
                double lu = Math.Min(a.U, Math.Min(b.U, c.U)), hu = Math.Max(a.U, Math.Max(b.U, c.U)), lz = Math.Min(a.Z, Math.Min(b.Z, c.Z)), hz = Math.Max(a.Z, Math.Max(b.Z, c.Z));
                for (int i = Math.Max(0, (int)Math.Floor((lu - u0) / Cell)); i < nu && u0 + i * Cell <= hu; i++)
                    for (int k = Math.Max(0, (int)Math.Floor(lz / Cell)); k < nz && k * Cell <= hz; k++)
                        if (Inside(u0 + (i + 0.5) * Cell, (k + 0.5) * Cell, a, b, c)) solid[i, k] = true;
            }
        }
        // The clear space under the arch: from a little over the ground at its middle, walled in all round but the ground.
        int row = (int)Math.Ceiling((Sink + 14) / Cell);
        double mid = all.Average(c => c.U);
        int seed = -1;
        for (int off = 0; off * Cell <= 90 && seed < 0; off++)
            foreach (int i in new[] { (int)((mid - u0) / Cell) + off, (int)((mid - u0) / Cell) - off })
                if (i > 0 && i < nu - 1 && row < nz && !solid[i, row]) { seed = i; break; }
        if (seed < 0) return null;
        var clear = new bool[nu, nz];
        var stack = new Stack<(int, int)>();
        stack.Push((seed, row)); clear[seed, row] = true;
        while (stack.Count > 0)
        {
            var (i, k) = stack.Pop();
            // Out past the arch's sides or over its top: open, no arch.
            if (i == 0 || i == nu - 1 || k == nz - 1) return null;
            foreach (var (di, dk) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                int a = i + di, b = k + dk;
                if (b < 0 || clear[a, b] || solid[a, b]) continue;
                clear[a, b] = true; stack.Push((a, b));
            }
        }
        // Its middle: halfway across the clear space a little over the ground.
        int left = seed, right = seed;
        while (left > 0 && clear[left - 1, row]) left--;
        while (right < nu - 1 && clear[right + 1, row]) right++;
        double middle = u0 + (left + right + 1) * Cell / 2;
        if (Math.Max(middle - all.Min(c => c.U), all.Max(c => c.U) - middle) > MostHalfWidth) return null;
        // Clear with a cell to spare all round.
        bool Open(double u, double z)
        {
            int i = (int)Math.Floor((u - u0) / Cell), k = (int)Math.Floor(z / Cell);
            for (int di = -1; di <= 1; di++)
                for (int dk = -1; dk <= 1; dk++)
                {
                    int a = i + di, b = k + dk;
                    if (b < 0) continue;
                    if (a < 0 || a >= nu || b >= nz || !clear[a, b]) return false;
                }
            return true;
        }
        int clearCells = 0;
        for (int i = 0; i < nu; i++) for (int k = (int)Math.Ceiling(Sink / Cell); k < nz; k++) if (clear[i, k]) clearCells++;
        DoorwayShape? shape = null;
        double scale = 0, area = 0;
        foreach (var candidate in DoorwayShapes.All)
        {
            bool Fits(double s)
            {
                var o = DoorwayShapes.Opening(candidate, s);
                for (int e = 0; e < o.Count; e++)
                {
                    var a = o[e]; var b = o[(e + 1) % o.Count];
                    for (int q = 0; q < 8; q++)
                        if (!Open(middle + a.U + (b.U - a.U) * q / 8, Sink + 2 + a.V + (b.V - a.V) * q / 8)) return false;
                }
                return true;
            }
            if (!Fits(DoorwayShapes.MinScale)) continue;
            double lo = DoorwayShapes.MinScale, hi = DoorwayShapes.MaxScale;
            if (Fits(hi)) lo = hi;
            else for (int k = 0; k < 14; k++) { double m = (lo + hi) / 2; if (Fits(m)) lo = m; else hi = m; }
            // In steps of a twentieth, as the Doorways tool's sizes are (down, so it still fits).
            double s0 = Math.Floor(lo * 20 + 1e-9) / 20;
            if (s0 < DoorwayShapes.MinScale - 1e-9) continue;
            double got = candidate.Width * candidate.Height * s0 * s0;
            if (got > area) { shape = candidate; scale = s0; area = got; }
        }
        // The opening fills most of the arch's: no wide strip of the level beside the sky.
        if (shape == null || area < 0.42 * clearCells * Cell * Cell) return null;
        return new Fit(piece, shape, scale, axis, middle, (d0 + d1) / 2);
    }

    private static bool Inside(double u, double z, (double U, double D, double Z) a, (double U, double D, double Z) b, (double U, double D, double Z) c)
    {
        double Side((double U, double D, double Z) p, (double U, double D, double Z) q) => (q.U - p.U) * (z - p.Z) - (q.Z - p.Z) * (u - p.U);
        double s1 = Side(a, b), s2 = Side(b, c), s3 = Side(c, a);
        return s1 >= 0 && s2 >= 0 && s3 >= 0 || s1 <= 0 && s2 <= 0 && s3 <= 0;
    }

    /// <summary>The arch stood round a doorway whose opening's bottom middle is at (x, y) on <paramref name="ground"/>, Spyro
    /// walking in along (dx, dy): its way through along his, its opening's middle on the doorway's.</summary>
    public static IEnumerable<TerrainPiece> Stand(Fit fit, double x, double y, double ground, double dx, double dy, string group)
    {
        double angle = Math.Atan2(dy, dx) - fit.Axis;
        double ax = SpyroPlanner.Cos(fit.Axis), ay = SpyroPlanner.Sin(fit.Axis);
        // The piece's own point that goes on the doorway: across its way through by U, along it by D.
        double lx = -ay * fit.U + ax * fit.D, ly = ax * fit.U + ay * fit.D;
        double c = SpyroPlanner.Cos(angle), s = SpyroPlanner.Sin(angle);
        return SpyroStructures.PlaceReal(fit.Piece, x - (lx * c - ly * s), y - (lx * s + ly * c), ground, angle, Sink, group);
    }
}
