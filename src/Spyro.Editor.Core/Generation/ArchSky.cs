using Spyro.Editor.Core.Editing;

namespace Spyro.Editor.Core.Generation;

/// <summary>Where the sky in one of the games' own arches ends: on the far edge of the arch's innermost stone, cut to it. The games paint
/// a face by how far its middle is and the sky by the middle of its opening, so where the two cover one another the stone's edge gets steps;
/// where one ends as the other begins, as in the games' own doorways, it cannot (<see cref="DoorwayShapes.SkyEdge"/> says it for the made
/// frames). An arch may be a tunnel, or narrow in front and wide behind, so its stone is measured as it stands in the level.</summary>
internal static class ArchSky
{
    /// <summary>The sky's outline (across and up from the middle of the doorway's foot, anticlockwise from the bottom right as the record has
    /// it) and how far behind the doorway's middle it stands. Null: the stone round the doorway could not be measured.</summary>
    /// <param name="stone">The level's faces: across, along the way in, up from the doorway's foot.</param>
    /// <param name="opening">The doorway's opening, about as large as the way through.</param>
    /// <param name="past">How far past the stone's edge the outline reaches.</param>
    /// <param name="points">The most points the outline may have, and with <paramref name="exactly"/> the number it must have.</param>
    internal static (double Back, IReadOnlyList<(double U, double V)> Outline)? Measure(IEnumerable<(double U, double D, double V)[]> stone,
        IReadOnlyList<(double U, double V)> opening, int points, bool exactly = false, float past = DoorwayShapes.SkyEdge)
    {
        const double Deep = RealArches.MostDepth / 2 + 6, Slack = 1.5, Low = 8;
        double half = opening.Max(p => Math.Abs(p.U)), top = opening.Max(p => p.V);
        // (The arch's own faces: wholly near the doorway; not the ground, and nothing that stands across the way through.)
        var faces = stone.Where(v => v.Length >= 3 && v.All(p => Math.Abs(p.D) <= Deep && Math.Abs(p.U) <= half + 170) && v.Max(p => p.V) > Low + 4
            && !Crosses(v, 0.4 * half, 12, 0.5 * top)).ToList();
        if (faces.Count < 6) return null;
        List<(double U, double V, double D)> edge = [];
        // The innermost stone beside the way through, up to under its top; then the lowest over it, between those.
        if (Nearest(faces, p => p.U, 0.01, p => p.V, 0.4 * top, top + 48) is not { } middle) return null;
        double[] last = [0, 0];
        foreach (int side in new[] { 1, -1 })
        {
            int found = 0;
            for (double v = Low; ; v = Math.Min(v + 6, middle.At - 1))
            {
                if (Nearest(faces, p => p.V, v, p => side * p.U, 0, half + 24) is { } beside)
                {
                    edge.Add((side * beside.At, v, beside.D)); last[side > 0 ? 0 : 1] = beside.At;
                    if (found++ == 0) edge.Add((side * beside.At, 0, beside.D));
                }
                if (v >= middle.At - 1) break;
            }
            if (found < 5) return null;
        }
        for (int k = -7; k <= 7; k++)
            if (k * half / 8 is var u && u < last[0] && u > -last[1] && Nearest(faces, p => p.U, u, p => p.V, 0.4 * top, top + 48) is { } over) edge.Add((u, over.At, over.D));
        var chain = Hull(edge);
        if (chain.Count < 4 || chain[0].U < 0.5 * half || chain[^1].U > -0.5 * half || chain[0].U > half + 24 || chain[^1].U < -half - 24) return null;
        // How far behind the stone at that outline ends: where most of it does.
        var ends = edge.Where(e => Off(chain, (e.U, e.V)) < 3).Select(e => e.D).Order().ToList();
        if (ends.Count < 6) return null;
        double back = ends[ends.Count / 2];
        chain = Wider(chain, past);
        // (A side of a few units would be drawn a few pixels long, and turned by their rounding: it would cut the sky.)
        while (chain.Count > 4 && Fewer(chain, 1.5, _ => true)) { }
        // (A corner that reaches past the way through is hidden by the stone in front of it, or there is none.)
        var front = faces.Where(v => v.Min(p => p.D) < back + 2).ToList();
        while (chain.Count > points) if (!Fewer(chain, 60, p => front.Any(v => Covers(v, p.U, Math.Max(p.V, 3))))) return null;
        while (exactly && chain.Count < points) More(chain);
        return DoorwayShapes.Check([.. chain]) == null ? (back, chain) : null;

        // The smallest value along one line through the faces (at `where` == at) from `from` to `to`, and how far back the stone there reaches.
        static (double At, double D)? Nearest(List<(double U, double D, double V)[]> faces, Func<(double U, double D, double V), double> where, double at,
            Func<(double U, double D, double V), double> value, double from, double to)
        {
            double best = double.MaxValue; List<(double Value, double D)> hits = [];
            foreach (var v in faces)
            {
                int first = hits.Count;
                for (int i = 0; i < v.Length; i++)
                {
                    var a = v[i]; var b = v[(i + 1) % v.Length]; double wa = where(a) - at, wb = where(b) - at;
                    if (wa > 0 == wb > 0 && wa != 0) continue;
                    double t = wa == wb ? 0 : wa / (wa - wb);
                    if (t is < 0 or > 1) continue;
                    hits.Add((value(a) + (value(b) - value(a)) * t, a.D + (b.D - a.D) * t));
                }
                // (A face that reaches over the start of the line begins there.)
                if (hits.Count - first >= 2 && hits.Skip(first).Min(h => h.Value) < from && hits.Skip(first).Max(h => h.Value) > from)
                {
                    var (lo, hi) = (hits.Skip(first).MinBy(h => h.Value), hits.Skip(first).MaxBy(h => h.Value));
                    hits.Add((from, lo.D + (hi.D - lo.D) * (from - lo.Value) / (hi.Value - lo.Value)));
                }
            }
            hits.RemoveAll(h => h.Value < from || h.Value > to);
            if (hits.Count == 0) return null;
            best = hits.Min(h => h.Value);
            return (best, hits.Where(h => h.Value <= best + Slack).Max(h => h.D));
        }
    }

    /// <summary>Does a face stand in the way through (no farther across than <paramref name="across"/>, between two heights)?</summary>
    private static bool Crosses((double U, double D, double V)[] v, double across, double low, double high)
    {
        for (int t = 1; t + 1 < v.Length; t++)
            for (int i = 0; i <= 8; i++)
                for (int j = 0; i + j <= 8; j++)
                {
                    double a = i / 8.0, b = j / 8.0, u = v[0].U + a * (v[t].U - v[0].U) + b * (v[t + 1].U - v[0].U), h = v[0].V + a * (v[t].V - v[0].V) + b * (v[t + 1].V - v[0].V);
                    if (Math.Abs(u) < across && h > low && h < high) return true;
                }
        return false;
    }

    /// <summary>Does a face cover a place, seen from the front?</summary>
    private static bool Covers((double U, double D, double V)[] v, double u, double h)
    {
        bool inside = false;
        for (int i = 0, j = v.Length - 1; i < v.Length; j = i++)
            if (v[i].V > h != v[j].V > h && u < (v[j].U - v[i].U) * (h - v[i].V) / (v[j].V - v[i].V) + v[i].U) inside = !inside;
        return inside;
    }

    /// <summary>The convex outline of the points, from the right foot over the top to the left one (both on the floor).</summary>
    private static List<(double U, double V)> Hull(IEnumerable<(double U, double V, double D)> of)
    {
        var p = of.Select(e => (e.U, e.V)).Distinct().OrderBy(e => e.U).ThenBy(e => e.V).ToList();
        List<(double U, double V)> Half(IEnumerable<(double U, double V)> way)
        {
            List<(double U, double V)> line = [];
            foreach (var q in way)
            {
                // (A corner that stands out less than a fiftieth of the way across is none.)
                while (line.Count >= 2 && Turn(line[^2], line[^1], q) <= (line[^1].V <= 0 ? 0 : 0.02 * Far(line[^2], q))) line.RemoveAt(line.Count - 1);
                line.Add(q);
            }
            return line;
        }
        var round = Half(p); round.RemoveAt(round.Count - 1);
        var over = Half(Enumerable.Reverse(p)); over.RemoveAt(over.Count - 1);
        round.AddRange(over);
        int foot = Enumerable.Range(0, round.Count).Where(i => round[i].V <= 0).DefaultIfEmpty(-1).MaxBy(i => i < 0 ? double.MinValue : round[i].U);
        if (foot < 0) return [];
        List<(double U, double V)> chain = [.. round.Skip(foot), .. round.Take(foot)];
        return chain;
    }

    private static double Turn((double U, double V) a, (double U, double V) b, (double U, double V) c) => (b.U - a.U) * (c.V - b.V) - (b.V - a.V) * (c.U - b.U);
    private static double Far((double U, double V) a, (double U, double V) b) => Math.Sqrt((a.U - b.U) * (a.U - b.U) + (a.V - b.V) * (a.V - b.V));

    /// <summary>How far a point lies from the outline's nearest side.</summary>
    private static double Off(List<(double U, double V)> chain, (double U, double V) p) => Enumerable.Range(0, chain.Count - 1).Min(i =>
    {
        var (a, b) = (chain[i], chain[i + 1]); double l = Far(a, b);
        double t = l < 1e-6 ? 0 : Math.Clamp(((p.U - a.U) * (b.U - a.U) + (p.V - a.V) * (b.V - a.V)) / (l * l), 0, 1);
        return Far(p, (a.U + (b.U - a.U) * t, a.V + (b.V - a.V) * t));
    });

    private static (double U, double V)? Meet((double U, double V) a, (double U, double V) b, (double U, double V) c, (double U, double V) d)
    {
        double rx = b.U - a.U, ry = b.V - a.V, sx = d.U - c.U, sy = d.V - c.V, k = rx * sy - ry * sx;
        if (Math.Abs(k) < 1e-6 * Far(a, b) * Far(c, d)) return null;
        double t = ((c.U - a.U) * sy - (c.V - a.V) * sx) / k;
        return (a.U + rx * t, a.V + ry * t);
    }

    /// <summary>Every side but the floor's moved outwards by <paramref name="by"/>.</summary>
    private static List<(double U, double V)> Wider(List<(double U, double V)> chain, double by)
    {
        var sides = Enumerable.Range(0, chain.Count - 1).Select(i =>
        {
            var (a, b) = (chain[i], chain[i + 1]); double l = Far(a, b), nu = (b.V - a.V) / l * by, nv = -(b.U - a.U) / l * by;
            return (A: (U: a.U + nu, V: a.V + nv), B: (U: b.U + nu, V: b.V + nv));
        }).ToList();
        List<(double U, double V)> result = [Meet(sides[0].A, sides[0].B, (0, 0), (1, 0)) ?? chain[0]];
        for (int i = 0; i + 1 < sides.Count; i++) result.Add(Meet(sides[i].A, sides[i].B, sides[i + 1].A, sides[i + 1].B) ?? sides[i].B);
        result.Add(Meet(sides[^1].A, sides[^1].B, (0, 0), (1, 0)) ?? chain[^1]);
        return result;
    }

    /// <summary>One side fewer: the one whose neighbours, drawn on until they meet, reach the least past it, and no more than
    /// <paramref name="most"/>, to a place where they may (<paramref name="hidden"/>).</summary>
    private static bool Fewer(List<(double U, double V)> chain, double most, Func<(double U, double V), bool> hidden)
    {
        int best = -1; (double U, double V) at = default; double least = double.MaxValue;
        for (int i = 0; i + 1 < chain.Count; i++)
        {
            var before = i == 0 ? (A: (U: 0.0, V: 0.0), B: (U: 1.0, V: 0.0)) : (A: chain[i - 1], B: chain[i]);
            var after = i + 2 >= chain.Count ? (A: (U: 0.0, V: 0.0), B: (U: 1.0, V: 0.0)) : (A: chain[i + 1], B: chain[i + 2]);
            if (Meet(before.A, before.B, after.A, after.B) is not { } meet) continue;
            double l = Far(chain[i], chain[i + 1]), past = l < 1e-6 ? 0 : -Turn(chain[i], chain[i + 1], meet) / l;
            if (past < -0.01 || past >= least || past > most || !hidden(meet)) continue;
            (best, at, least) = (i, meet, past);
        }
        if (best < 0) return false;
        chain[best] = at; chain.RemoveAt(best + 1);
        return true;
    }

    /// <summary>One point more, in the middle of the longest side, a little outwards (the games ask for a corner at each).</summary>
    private static void More(List<(double U, double V)> chain)
    {
        int i = Enumerable.Range(0, chain.Count - 1).MaxBy(k => Far(chain[k], chain[k + 1]));
        var (a, b) = (chain[i], chain[i + 1]); double l = Far(a, b);
        chain.Insert(i + 1, ((a.U + b.U) / 2 + (b.V - a.V) / l * 0.75, (a.V + b.V) / 2 - (b.U - a.U) / l * 0.75));
    }
}
