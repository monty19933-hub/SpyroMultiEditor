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
    internal sealed record Fit(SceneryPiece Piece, DoorwayShape Shape, double Scale, double Axis, double U, double D)
    {
        /// <summary>How wide (over the lower half) and how high the way through under the arch is.</summary>
        public (double Width, double Height) Clear { get; init; }
        /// <summary>The opening cut to the arch for a doorway of Spyro the Dragon (units, its bottom middle at 0, 0;
        /// <see cref="RealArches.Cut"/>); null: none is hidden in the stone all round, and the doorway keeps <see cref="Shape"/>.</summary>
        public IReadOnlyList<(double U, double V)>? Cut { get; init; }
    }

    /// <summary>How far the arch's stone near the ground reaches from the middle of its opening, the farther side, and out from the
    /// doorway's plane.</summary>
    internal static (double Across, double Along) Foot(Fit fit)
    {
        double ax = SpyroPlanner.Cos(fit.Axis), ay = SpyroPlanner.Sin(fit.Axis);
        var low = fit.Piece.Faces.SelectMany(f => f.Corners).Where(c => c.Z < 40).ToList();
        return low.Count == 0 ? default : (low.Max(c => Math.Abs(-ay * c.X + ax * c.Y - fit.U)), low.Max(c => Math.Abs(ax * c.X + ay * c.Y - fit.D)));
    }

    /// <summary>How far behind the middle of the arch a sequel's opening goes: past the far edge of the stone the way under it runs between.
    /// (The games paint a face by how far its middle is, the sky by the middle of the opening: in the middle of the arch, as until
    /// 2026-12-25, and at its far edge, the sky was painted over the low pieces of the stone's inner sides, which ended in steps. The
    /// games' own frames have one tall face to a side.)</summary>
    internal static float Behind(Fit fit)
    {
        double ax = SpyroPlanner.Cos(fit.Axis), ay = SpyroPlanner.Sin(fit.Axis), back = 0;
        foreach (var c in fit.Piece.Faces.SelectMany(f => f.Corners))
            if (c.Z > 24 && c.Z < fit.Clear.Height + Sink + 12 && Math.Abs(-ay * c.X + ax * c.Y - fit.U) < fit.Clear.Width / 2 + 16)
                back = Math.Max(back, ax * c.X + ay * c.Y - fit.D);
        return (float)Math.Clamp(back + Past, 0, DoorCourt.HalfDepth - 16);
    }

    /// <summary>The opening's place past the arch's far edge, and how much wider and higher than the way through it is there, so that no
    /// gap shows beside it from aside: never more than half the stone that hides it.</summary>
    internal const double Past = 12;
    internal static (float Wide, float High) Larger(Fit fit) =>
        ((float)Math.Clamp((Foot(fit).Across - fit.Clear.Width / 2) / 2, 0, Past), (float)Math.Clamp((fit.Piece.Height - Sink - fit.Clear.Height) / 2, 0, Past));

    /// <summary>The arch for a sequel's doorway: made narrower or wider and lower or higher, so that the way under it is as wide and
    /// as high as the release's doorway; null: it would be stretched out of its shape, or stand too wide.</summary>
    internal static Fit? Sized(Fit fit, (double Width, double Height) door)
    {
        double wide = door.Width / fit.Clear.Width, high = door.Height / fit.Clear.Height;
        if (wide is < 0.35 or > 1.8 || high is < 0.35 or > 1.8 || wide / high is < 0.6 or > 1.67 || fit.Piece.Height * high > MostHeight) return null;
        double deep = Math.Clamp((wide + high) / 2, 0.6, 1.1), ax = SpyroPlanner.Cos(fit.Axis), ay = SpyroPlanner.Sin(fit.Axis);
        Vector3f At(Vector3f c)
        {
            double u = (-ay * c.X + ax * c.Y) * wide, d = (ax * c.X + ay * c.Y) * deep;
            return new((float)(-ay * u + ax * d), (float)(ax * u + ay * d), c.Z <= Sink ? c.Z : (float)(Sink + (c.Z - Sink) * high));
        }
        var faces = fit.Piece.Faces.Select(f => f with { Corners = [.. f.Corners.Select(At)] }).ToArray();
        if (faces.SelectMany(f => f.Corners).Max(c => Math.Abs(-ay * c.X + ax * c.Y - fit.U * wide)) > MostHalfWidth) return null;
        return fit with
        {
            Piece = fit.Piece with { Faces = faces, Height = (float)(fit.Piece.Height * high), Radius = faces.SelectMany(f => f.Corners).Max(c => MathF.Sqrt(c.X * c.X + c.Y * c.Y)) },
            Shape = fit.Shape with { Opening = [.. fit.Shape.Opening.Select(o => (o.U * wide, o.V * high))] }, U = fit.U * wide, D = fit.D * deep, Clear = door,
        };
    }

    /// <summary>How far an arch's foot is let into the ground (as a house's), and the measuring grid's cell.</summary>
    public const double Sink = 6, Cell = 6;
    /// <summary>An arch no deeper than this (a tunnel is not a doorway), no wider either side of its opening's middle than
    /// the floor the plan keeps clear beside a doorway (<see cref="SpyroPlanner"/>: 250), no taller than a tower.</summary>
    public const double MostDepth = 300, MostHalfWidth = 250, MostHeight = 760;

    private static readonly ConcurrentDictionary<string, Fit?> Measured = new(StringComparer.Ordinal);

    /// <summary>The doorway opening an arch holds (null: it is no arch Spyro can walk through, or none of the shapes fits
    /// it at a size the Doorways tool allows, or the shape would leave much of the arch's opening unfilled).</summary>
    /// <param name="five">For a doorway of Spyro 2's or Year of the Dragon's homeworlds: an opening of five points
    /// (<see cref="DoorwayShapes.Five"/>).</param>
    public static Fit? Measure(SceneryPiece piece, bool five = false) => Measured.GetOrAdd(five ? piece.Id + "/five" : piece.Id, _ => MeasureNow(piece, five));

    /// <summary>Whether Spyro can walk through the arch (anything else than an arch counts as it is). Sunrise Spring's is shut with a wooden
    /// door: stood in a room it looked like a way on, with an orb behind it that he reached only round its side.</summary>
    public static bool Leads(SceneryPiece piece) => piece.Kind != SceneryKind.Arch || Measure(piece) != null || Measure(piece, five: true) != null;

    private static Fit? MeasureNow(SceneryPiece piece, bool five)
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
            if (Across(piece, axis, five) is not { } fit) continue;
            double area = fit.Shape.Width * fit.Shape.Height * fit.Scale * fit.Scale;
            if (area > bestArea) { best = fit; bestArea = area; }
        }
        return best;
    }

    private static Fit? Across(SceneryPiece piece, double axis, bool five)
    {
        double ax = SpyroPlanner.Cos(axis), ay = SpyroPlanner.Sin(axis), px = -ay, py = ax;
        var corners = piece.Faces.Select(f => f.Corners.Select(c => (U: c.X * px + c.Y * py, D: c.X * ax + c.Y * ay, Z: (double)c.Z)).ToArray()).ToList();
        var all = corners.SelectMany(c => c).ToList();
        double d0 = all.Min(c => c.D), d1 = all.Max(c => c.D);
        if (d1 - d0 > MostDepth) return null;
        double u0 = all.Min(c => c.U) - 2 * Cell, u1 = all.Max(c => c.U) + 2 * Cell, top = all.Max(c => c.Z) + Cell;
        int nu = (int)Math.Ceiling((u1 - u0) / Cell) + 1, nz = (int)Math.Ceiling(top / Cell) + 1;
        if (nu < 8 || nz < 8 || nu * nz > 400_000) return null;
        var solid = Solid(corners, u0, nu, nz, Cell);
        // The clear space under the arch: from a little over the ground at its middle, walled in all round but the ground.
        int row = (int)Math.Ceiling((Sink + 14) / Cell);
        double mid = all.Average(c => c.U);
        int seed = -1;
        for (int off = 0; off * Cell <= 90 && seed < 0; off++)
            foreach (int i in new[] { (int)((mid - u0) / Cell) + off, (int)((mid - u0) / Cell) - off })
                if (i > 0 && i < nu - 1 && row < nz && !solid[i, row]) { seed = i; break; }
        if (seed < 0 || Walled(solid, seed, row) is not { } clear) return null;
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
        if (five) return Five(piece, axis, solid, clear, u0, middle, row) is { } own ? new Fit(piece, own.Shape, 1, axis, middle, (d0 + d1) / 2) { Clear = own.Clear } : null;
        int clearCells = 0;
        for (int i = 0; i < nu; i++) for (int k = (int)Math.Ceiling(Sink / Cell); k < nz; k++) if (clear[i, k]) clearCells++;
        DoorwayShape? shape = null;
        double scale = 0, area = 0;
        foreach (var candidate in five ? DoorwayShapes.Five : DoorwayShapes.All)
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
        return new Fit(piece, shape, scale, axis, middle, (d0 + d1) / 2) { Cut = Cut(corners, u0, u1, top, middle) ?? Cut(solid, clear, u0, middle, Cell) };
    }

    /// <summary>The arch seen along its way through, in cells of <paramref name="cell"/> units: every face, and every edge (a face seen
    /// edge on still stands in the way).</summary>
    private static bool[,] Solid(List<(double U, double D, double Z)[]> corners, double u0, int nu, int nz, double cell)
    {
        var solid = new bool[nu, nz];
        void Mark(double u, double z)
        {
            int i = (int)Math.Floor((u - u0) / cell), k = (int)Math.Floor(z / cell);
            if (i >= 0 && i < nu && k >= 0 && k < nz) solid[i, k] = true;
        }
        foreach (var face in corners)
        {
            for (int e = 0; e < face.Length; e++)
            {
                var a = face[e]; var b = face[(e + 1) % face.Length];
                int steps = (int)Math.Ceiling(Math.Max(Math.Abs(b.U - a.U), Math.Abs(b.Z - a.Z)) / (cell / 2)) + 1;
                for (int s = 0; s <= steps; s++) Mark(a.U + (b.U - a.U) * s / steps, a.Z + (b.Z - a.Z) * s / steps);
            }
            for (int t = 1; t + 1 < face.Length; t++)
            {
                var a = face[0]; var b = face[t]; var c = face[t + 1];
                double lu = Math.Min(a.U, Math.Min(b.U, c.U)), hu = Math.Max(a.U, Math.Max(b.U, c.U)), lz = Math.Min(a.Z, Math.Min(b.Z, c.Z)), hz = Math.Max(a.Z, Math.Max(b.Z, c.Z));
                for (int i = Math.Max(0, (int)Math.Floor((lu - u0) / cell)); i < nu && u0 + i * cell <= hu; i++)
                    for (int k = Math.Max(0, (int)Math.Floor(lz / cell)); k < nz && k * cell <= hz; k++)
                        if (Inside(u0 + (i + 0.5) * cell, (k + 0.5) * cell, a, b, c)) solid[i, k] = true;
            }
        }
        return solid;
    }

    /// <summary>The clear space round a cell; null: it goes on past the arch's sides or over its top (open, no arch).</summary>
    private static bool[,]? Walled(bool[,] solid, int seed, int row)
    {
        int nu = solid.GetLength(0), nz = solid.GetLength(1);
        var clear = new bool[nu, nz];
        var stack = new Stack<(int, int)>();
        stack.Push((seed, row)); clear[seed, row] = true;
        while (stack.Count > 0)
        {
            var (i, k) = stack.Pop();
            if (i == 0 || i == nu - 1 || k == nz - 1) return null;
            foreach (var (di, dk) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                int a = i + di, b = k + dk;
                if (b < 0 || clear[a, b] || solid[a, b]) continue;
                clear[a, b] = true; stack.Push((a, b));
            }
        }
        return clear;
    }

    /// <summary><see cref="Cut(bool[,], bool[,], double, double, double)"/> measured finely, so the sky's edges lie close behind the
    /// stone's; null too where the stone has cracks the coarser grid closes.</summary>
    private static IReadOnlyList<(double U, double V)>? Cut(List<(double U, double D, double Z)[]> corners, double u0, double u1, double top, double middle)
    {
        const double fine = 2;
        int nu = (int)Math.Ceiling((u1 - u0) / fine) + 1, nz = (int)Math.Ceiling(top / fine) + 1, seed = (int)((middle - u0) / fine), row = (int)Math.Ceiling((Sink + 14) / fine);
        var solid = Solid(corners, u0, nu, nz, fine);
        return seed <= 0 || seed >= nu - 1 || row >= nz || solid[seed, row] || Walled(solid, seed, row) is not { } clear ? null : Cut(solid, clear, u0, middle, fine);
    }

    /// <summary>The opening cut to an arch (owner's homeworlds, 2026-12-23: the biggest of the tool's shapes that fits inside left
    /// the level showing between the sky and the stone): round all of the arch's clear space with its edges in the stone, where
    /// the stone hides them; of at most the ten points a record of Spyro the Dragon holds, and convex. Null: the stone is too
    /// thin somewhere.</summary>
    private static IReadOnlyList<(double U, double V)>? Cut(bool[,] solid, bool[,] clear, double u0, double middle, double cell)
    {
        int nu = clear.GetLength(0), nz = clear.GetLength(1), low = (int)Math.Ceiling(Sink / cell);
        // Row by row over the ground: where the clear space ends on each side, and how far the stone beside it goes without a break.
        List<(double V, double Left, double Right)> open = [];
        List<(double Left, double Right)> stone = [];
        for (int k = low; k < nz; k++)
        {
            int first = -1, last = -1;
            for (int i = 0; i < nu; i++) if (clear[i, k]) { if (first < 0) first = i; last = i; }
            int left = first, right = last;
            if (first < 0)
            {
                left = right = (int)Math.Floor((middle - u0) / cell);
                if (!solid[left, k]) break;
            }
            else open.Add((k * cell - Sink, u0 + first * cell - middle, u0 + (last + 1) * cell - middle));
            while (left > 0 && (solid[left - 1, k] || clear[left - 1, k])) left--;
            while (right < nu - 1 && (solid[right + 1, k] || clear[right + 1, k])) right++;
            stone.Add((u0 + left * cell - middle, u0 + (right + 1) * cell - middle));
        }
        if (open.Count * cell < 48) return null;
        bool Hidden(IReadOnlyList<(double U, double V)> o)
        {
            for (int e = 0; e + 1 < o.Count; e++)
            {
                var (a, b) = (o[e], o[e + 1]);
                int steps = (int)Math.Ceiling(Math.Max(Math.Abs(b.U - a.U), Math.Abs(b.V - a.V)) / 2) + 1;
                for (int q = 0; q <= steps; q++)
                {
                    double u = a.U + (b.U - a.U) * q / steps, v = a.V + (b.V - a.V) * q / steps;
                    int k = (int)Math.Floor((v + Sink) / cell) - low;
                    if (k < 0 || k >= stone.Count || u < stone[k].Left || u > stone[k].Right) return false;
                }
            }
            return true;
        }
        // (The measuring grid's edge may lie a cell short of the stone's: over a cell in, where the stone allows it.)
        foreach (double tuck in new[] { cell + 2, cell, cell / 2 })
        {
            List<(double U, double V)> round = [(open[^1].Left, open[^1].V + cell + tuck), (open[^1].Right, open[^1].V + cell + tuck)];
            foreach (var r in open)
                foreach (double v in new[] { r.V, r.V + cell }) { round.Add((r.Left - tuck, v)); round.Add((r.Right + tuck, v)); }
            if (Fewer(Hull(round), DoorwayShapes.MaxOutlinePoints) is not { } cut) continue;
            cut = [.. cut.Select(p => (Math.Round(p.U, 1), Math.Max(0, Math.Round(p.V, 1))))];
            if (DoorwayShapes.Check(cut) == null && Hidden(cut)) return cut;
        }
        return null;
    }

    /// <summary>The convex outline round <paramref name="points"/>, from its bottom right up and over to its bottom left.</summary>
    private static List<(double U, double V)> Hull(IReadOnlyList<(double U, double V)> points)
    {
        static double Turn((double U, double V) a, (double U, double V) b, (double U, double V) c) => (b.U - a.U) * (c.V - b.V) - (b.V - a.V) * (c.U - b.U);
        List<(double U, double V)> Half(IEnumerable<(double U, double V)> way)
        {
            List<(double U, double V)> h = [];
            foreach (var p in way)
            {
                while (h.Count > 1 && Turn(h[^2], h[^1], p) <= 1e-9) h.RemoveAt(h.Count - 1);
                h.Add(p);
            }
            return h;
        }
        var sorted = points.Distinct().OrderBy(p => p.U).ThenBy(p => p.V).ToList();
        var under = Half(sorted); var over = Half(sorted.AsEnumerable().Reverse());
        List<(double U, double V)> all = [.. under.Take(under.Count - 1), .. over.Take(over.Count - 1)];
        int from = Enumerable.Range(0, all.Count).OrderBy(i => all[i].V).ThenByDescending(i => all[i].U).First();
        return [.. all.Skip(from), .. all.Take(from)];
    }

    /// <summary>The outline with sides taken out until it has at most <paramref name="most"/> points and no side shorter than a cell:
    /// each time the one whose neighbours, drawn on until they meet, add the least (so all that was inside stays inside). The
    /// floor stays. Null: it cannot be done.</summary>
    private static List<(double U, double V)>? Fewer(List<(double U, double V)> outline, int most)
    {
        var o = outline;
        while (true)
        {
            int n = o.Count;
            bool Short(int i) => Math.Sqrt(Math.Pow(o[i + 1].U - o[i].U, 2) + Math.Pow(o[i + 1].V - o[i].V, 2)) < Cell;
            if (n <= most && !Enumerable.Range(0, n - 1).Any(Short)) return o;
            (double Cost, int Side, (double U, double V) Meet)? best = null;
            for (int i = 0; i < n - 1 && n > 4; i++)
            {
                if (n <= most && !Short(i)) continue;
                var (a, b, c, d) = (o[(i + n - 1) % n], o[i], o[i + 1], o[(i + 2) % n]);
                double pu = b.U - a.U, pv = b.V - a.V, qu = c.U - d.U, qv = c.V - d.V, cross = pu * qv - pv * qu;
                if (Math.Abs(cross) < 1e-9) continue;
                double t = ((c.U - b.U) * qv - (c.V - b.V) * qu) / cross, s = ((c.U - b.U) * pv - (c.V - b.V) * pu) / cross;
                if (t <= 0 || s <= 0) continue;
                (double U, double V) meet = (b.U + pu * t, b.V + pv * t);
                double cost = Math.Abs((c.U - b.U) * (meet.V - b.V) - (c.V - b.V) * (meet.U - b.U)) / 2;
                if (best is not { } x || cost < x.Cost) best = (cost, i, meet);
            }
            if (best is not { } take) return n <= most ? o : null;
            List<(double U, double V)> next = [.. o];
            next[take.Side] = take.Meet; next.RemoveAt(take.Side + 1);
            o = next;
        }
    }

    /// <summary>The five-point opening made for an arch, for a sequel's doorway record: the smallest that covers the arch's clear
    /// space with its edges inside the stone, so nothing of the level is seen between stone and sky; null: the arch is too
    /// thin for that somewhere.</summary>
    private static (DoorwayShape Shape, (double, double) Clear)? Five(SceneryPiece piece, double axis, bool[,] solid, bool[,] clear, double u0, double middle, int row)
    {
        int nu = clear.GetLength(0), nz = clear.GetLength(1), low = (int)Math.Ceiling(Sink / Cell);
        // By height over the ground: how far the clear space reaches from the middle (the farther side), and how far the stone
        // beside it does without a break (the nearer side).
        List<(double V, double Clear, double Stone, double Near)> rows = [];
        for (int k = low; k < nz; k++)
        {
            int first = -1, last = -1;
            for (int i = 0; i < nu; i++) if (clear[i, k]) { if (first < 0) first = i; last = i; }
            int left = first, right = last;
            if (first < 0)
            {
                left = right = (int)Math.Floor((middle - u0) / Cell);
                if (!solid[left, k]) break;
            }
            while (left > 0 && (solid[left - 1, k] || clear[left - 1, k])) left--;
            while (right < nu - 1 && (solid[right + 1, k] || clear[right + 1, k])) right++;
            rows.Add(((k + 0.5) * Cell - Sink, first < 0 ? 0 : Math.Max(middle - (u0 + first * Cell), u0 + (last + 1) * Cell - middle), Math.Min(middle - (u0 + left * Cell), u0 + (right + 1) * Cell - middle),
                first < 0 ? 0 : Math.Min(middle - (u0 + first * Cell), u0 + (last + 1) * Cell - middle)));
        }
        if (rows.Count < 8) return null;
        double tall = rows.Where(r => r.Clear > 0).Select(r => r.V).DefaultIfEmpty(0).Max() + Cell / 2, wide = rows.Max(r => r.Clear);
        double near = 2 * rows.Where(r => r.V <= 0.55 * tall).Min(r => r.Near);
        if (tall < 60 || near < 48) return null;
        (double Foot, double Side, double SideHeight, double Top)? best = null;
        double bestArea = double.MaxValue;
        for (double top = tall; top <= Math.Min(tall + 48, rows[^1].V); top += Cell)
            for (double sideHeight = Math.Round(tall * 0.3 / Cell) * Cell; sideHeight <= top - Cell; sideHeight += Cell)
                for (double side = Math.Max(24, wide - 12); side <= wide + 48; side += Cell)
                    for (double foot = Math.Max(24, side - 60); foot <= side + 30; foot += Cell)
                    {
                        double area = (foot + side) * sideHeight + side * (top - sideHeight);
                        if (area >= bestArea) continue;
                        bool fits = true;
                        foreach (var (v, open, stone, _) in rows)
                        {
                            double half = v <= sideHeight ? foot + (side - foot) * v / sideHeight : v >= top ? 0 : side * (top - v) / (top - sideHeight);
                            if (half >= open + Tucked || open == 0 && (half == 0 || half <= stone)) { if (half <= stone - 1 || half == 0) continue; }
                            fits = false; break;
                        }
                        if (fits) { best = (foot, side, sideHeight, top); bestArea = area; }
                    }
        if (best is not { } b) return null;
        (double, double)[] opening = [(b.Foot, 0), (b.Side, b.SideHeight), (0, b.Top), (-b.Side, b.SideHeight), (-b.Foot, 0)];
        return DoorwayShapes.Check(opening) != null ? null : (DoorwayShapes.GableGate with { Id = "five-arch", Name = "Arch", Opening = opening }, (near, tall));
    }

    /// <summary>How far a five-point opening's edges lie inside an arch's stone at least.</summary>
    private const double Tucked = 2;

    /// <summary>The arch let into the ground until the front and the back of both its legs reach it (Misty Bog's stood on blocks
    /// that are no part of it: its legs ended in the air); null: they are too far up. An arch whose legs do is as it was.</summary>
    internal static SceneryPiece? Footed(SceneryPiece piece)
    {
        if ((Measure(piece) ?? Measure(piece, true)) is not { } fit) return piece;
        double ax = SpyroPlanner.Cos(fit.Axis), ay = SpyroPlanner.Sin(fit.Axis);
        var foot = new Dictionary<(bool Front, bool Right), double>();
        foreach (var f in piece.Faces)
        {
            var a = f.Corners[0]; var b = f.Corners[1]; var c = f.Corners[2];
            double nx = (b.Y - a.Y) * (double)(c.Z - a.Z) - (b.Z - a.Z) * (double)(c.Y - a.Y), ny = (b.Z - a.Z) * (double)(c.X - a.X) - (b.X - a.X) * (double)(c.Z - a.Z), nz = (b.X - a.X) * (double)(c.Y - a.Y) - (b.Y - a.Y) * (double)(c.X - a.X);
            double l = Math.Sqrt(nx * nx + ny * ny + nz * nz), along = l < 1e-6 ? 0 : (nx * ax + ny * ay) / l;
            if (Math.Abs(along) < 0.4) continue;
            double u = f.Corners.Average(p => -ay * p.X + ax * p.Y) - fit.U, d = f.Corners.Average(p => ax * p.X + ay * p.Y) - fit.D;
            var key = (d < 0, u > 0);
            foot[key] = Math.Min(foot.GetValueOrDefault(key, double.MaxValue), f.Corners.Min(p => p.Z));
        }
        if (foot.Count < 4) return piece;
        double up = foot.Values.Max();
        if (up <= Sink) return piece;
        if (up > 0.3 * piece.Height) return null;
        return piece with { Id = piece.Id + "~foot", Height = piece.Height - (float)up, Faces = [.. piece.Faces.Select(f => f with { Corners = [.. f.Corners.Select(p => p with { Z = p.Z - (float)up })] })] };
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
