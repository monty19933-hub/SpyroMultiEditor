namespace Spyro.Editor.Core.Spyro2ToSpyro1;

/// <summary>Spyro 2's moves put on Spyro the Dragon's own Spyro (deformation transfer): both are Spyros of nearly the same shape
/// and size (feet 368 and 371 model units under their origins), drawn from vertices that move frame by frame.
/// <list type="bullet">
/// <item>Their standing poses (each game's idle, first frame) are laid over each other: Spyro 2's moved and scaled to Spyro the
/// Dragon's (a few rounds of each vertex's nearest of the same part, <see cref="Align"/>).</item>
/// <item>Each of his vertices follows the few of Spyro 2's that lie nearest it in that pose (<see cref="Neighbours"/>), from the same
/// part (head, wing, the rest of the body and tail) and the same side (his legs never follow the other leg).</item>
/// <item>In each frame of a Spyro 2 move, those few have moved and turned: the vertex moves and turns with them (the turn that best
/// carries them from the standing pose to the frame's), keeping its own place among them. So his legs paddle, his body rolls,
/// his tail sweeps and his wings fold as Spyro 2's do, on his own body.</item>
/// </list></summary>
public sealed class Spyro2SwimRetarget
{
    /// <summary>A vertex's part: what it may follow.</summary>
    public enum Part { Body, Wing, Head }
    /// <summary>How many of Spyro 2's vertices each of his follows, and the distance (units) that softens the nearest's weight.</summary>
    public const int Neighbours = 6;
    public const double Soften = 6;
    /// <summary>Within this of his middle (y, units) a vertex may follow either side.</summary>
    public const double Middle = 10;

    private readonly (double X, double Y, double Z)[] _rest;
    private readonly (double X, double Y, double Z)[] _source;
    private readonly (int[] Index, double[] Weight)[] _follow;

    /// <summary>The scale and shift that lay Spyro 2's standing pose over his.</summary>
    public double Scale { get; }
    public (double X, double Y, double Z) Shift { get; }

    /// <param name="rest">His standing pose (whole: head at its neck, tail at its root), and any extra points to carry (after his
    /// vertices, with their parts).</param>
    /// <param name="restParts">Each point's part.</param>
    /// <param name="source">Spyro 2's standing pose.</param>
    /// <param name="sourceParts">Each of Spyro 2's vertices' part.</param>
    public Spyro2SwimRetarget(IReadOnlyList<(int X, int Y, int Z)> rest, IReadOnlyList<Part> restParts,
        IReadOnlyList<(int X, int Y, int Z)> source, IReadOnlyList<Part> sourceParts)
    {
        if (rest.Count != restParts.Count || source.Count != sourceParts.Count) throw new ArgumentException("Every point needs its part.");
        _rest = [.. rest.Select(p => ((double)p.X, (double)p.Y, (double)p.Z))];
        var src = source.Select(p => ((double)p.X, (double)p.Y, (double)p.Z)).ToArray();
        (Scale, Shift) = Align(_rest, restParts, src, sourceParts);
        _source = [.. src.Select(Place)];
        _follow = new (int[], double[])[_rest.Length];
        for (int i = 0; i < _rest.Length; i++)
        {
            var p = _rest[i];
            int side = Side(p.Y);
            var near = Enumerable.Range(0, _source.Length)
                .Where(j => sourceParts[j] == restParts[i] && (side == 0 || Side(_source[j].Y) != -side))
                .OrderBy(j => Dist2(p, _source[j])).Take(Neighbours).ToArray();
            if (near.Length < 3)
                near = [.. Enumerable.Range(0, _source.Length).OrderBy(j => Dist2(p, _source[j])).Take(Neighbours)];
            _follow[i] = (near, [.. near.Select(j => 1 / (Dist2(p, _source[j]) + Soften * Soften))]);
        }
    }

    private (double X, double Y, double Z) Place((double X, double Y, double Z) p) => (p.X * Scale + Shift.X, p.Y * Scale + Shift.Y, p.Z * Scale + Shift.Z);
    private static int Side(double y) => y > Middle ? 1 : y < -Middle ? -1 : 0;
    private static double Dist2((double X, double Y, double Z) a, (double X, double Y, double Z) b) =>
        (a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y) + (a.Z - b.Z) * (a.Z - b.Z);

    /// <summary>The scale and shift laying <paramref name="source"/> over <paramref name="rest"/>: rounds of matching each of his
    /// points to Spyro 2's nearest of the same part and fitting the two by least squares.</summary>
    private static (double, (double, double, double)) Align((double X, double Y, double Z)[] rest, IReadOnlyList<Part> restParts,
        (double X, double Y, double Z)[] source, IReadOnlyList<Part> sourceParts)
    {
        double s = 1, tx = 0, ty = 0, tz = 0;
        for (int round = 0; round < 8; round++)
        {
            var placed = source.Select(p => (p.X * s + tx, p.Y * s + ty, p.Z * s + tz)).ToArray();
            List<((double X, double Y, double Z) P, (double X, double Y, double Z) Q)> pairs = [];
            for (int i = 0; i < rest.Length; i++)
            {
                int best = -1; double bd = double.MaxValue;
                for (int j = 0; j < source.Length; j++)
                    if (sourceParts[j] == restParts[i] && Dist2(rest[i], placed[j]) < bd) { bd = Dist2(rest[i], placed[j]); best = j; }
                if (best >= 0) pairs.Add((rest[i], source[best]));
            }
            // Least squares p = s q + t.
            double n = pairs.Count, mpx = pairs.Average(x => x.P.X), mpy = pairs.Average(x => x.P.Y), mpz = pairs.Average(x => x.P.Z),
                mqx = pairs.Average(x => x.Q.X), mqy = pairs.Average(x => x.Q.Y), mqz = pairs.Average(x => x.Q.Z);
            double num = pairs.Sum(x => (x.P.X - mpx) * (x.Q.X - mqx) + (x.P.Y - mpy) * (x.Q.Y - mqy) + (x.P.Z - mpz) * (x.Q.Z - mqz));
            double den = pairs.Sum(x => (x.Q.X - mqx) * (x.Q.X - mqx) + (x.Q.Y - mqy) * (x.Q.Y - mqy) + (x.Q.Z - mqz) * (x.Q.Z - mqz));
            s = Math.Clamp(num / den, 0.8, 1.2);
            tx = mpx - s * mqx; ty = 0; tz = mpz - s * mqz;
            _ = n;
        }
        return (s, (tx, ty, tz));
    }

    /// <summary>His points in a frame of Spyro 2's (its whole vertices, his standing pose's order of points kept).</summary>
    public (int X, int Y, int Z)[] Frame(IReadOnlyList<(int X, int Y, int Z)> sourceFrame)
    {
        if (sourceFrame.Count != _source.Length) throw new ArgumentException("A frame of Spyro 2's has his standing pose's vertices.");
        var now = sourceFrame.Select(p => Place((p.X, p.Y, p.Z))).ToArray();
        var result = new (int X, int Y, int Z)[_rest.Length];
        for (int i = 0; i < _rest.Length; i++)
        {
            var (index, weight) = _follow[i];
            double wsum = weight.Sum();
            (double X, double Y, double Z) c0 = (0, 0, 0), c1 = (0, 0, 0);
            for (int k = 0; k < index.Length; k++)
            {
                var a = _source[index[k]]; var b = now[index[k]]; double w = weight[k] / wsum;
                c0 = (c0.X + a.X * w, c0.Y + a.Y * w, c0.Z + a.Z * w);
                c1 = (c1.X + b.X * w, c1.Y + b.Y * w, c1.Z + b.Z * w);
            }
            // The turn that best carries the neighbours (about their middle) from the standing pose to the frame's (Horn's
            // quaternion method).
            double sxx = 0, sxy = 0, sxz = 0, syx = 0, syy = 0, syz = 0, szx = 0, szy = 0, szz = 0;
            for (int k = 0; k < index.Length; k++)
            {
                var a = _source[index[k]]; var b = now[index[k]]; double w = weight[k] / wsum;
                double ax = a.X - c0.X, ay = a.Y - c0.Y, az = a.Z - c0.Z, bx = b.X - c1.X, by = b.Y - c1.Y, bz = b.Z - c1.Z;
                sxx += w * ax * bx; sxy += w * ax * by; sxz += w * ax * bz;
                syx += w * ay * bx; syy += w * ay * by; syz += w * ay * bz;
                szx += w * az * bx; szy += w * az * by; szz += w * az * bz;
            }
            double[,] n =
            {
                { sxx + syy + szz, syz - szy, szx - sxz, sxy - syx },
                { syz - szy, sxx - syy - szz, sxy + syx, szx + sxz },
                { szx - sxz, sxy + syx, -sxx + syy - szz, syz + szy },
                { sxy - syx, szx + sxz, syz + szy, -sxx - syy + szz },
            };
            var q = LargestEigenvector(n);
            var r = _rest[i];
            var d = (r.X - c0.X, r.Y - c0.Y, r.Z - c0.Z);
            var turned = Rotate(q, d);
            result[i] = ((int)Math.Round(c1.X + turned.Item1), (int)Math.Round(c1.Y + turned.Item2), (int)Math.Round(c1.Z + turned.Item3));
        }
        return result;
    }

    private static (double, double, double) Rotate(double[] q, (double X, double Y, double Z) v)
    {
        double w = q[0], x = q[1], y = q[2], z = q[3];
        double r00 = w * w + x * x - y * y - z * z, r01 = 2 * (x * y - w * z), r02 = 2 * (x * z + w * y);
        double r10 = 2 * (x * y + w * z), r11 = w * w - x * x + y * y - z * z, r12 = 2 * (y * z - w * x);
        double r20 = 2 * (x * z - w * y), r21 = 2 * (y * z + w * x), r22 = w * w - x * x - y * y + z * z;
        return (r00 * v.X + r01 * v.Y + r02 * v.Z, r10 * v.X + r11 * v.Y + r12 * v.Z, r20 * v.X + r21 * v.Y + r22 * v.Z);
    }

    /// <summary>The unit eigenvector of a symmetric 4x4 matrix's largest eigenvalue (Jacobi rotations).</summary>
    private static double[] LargestEigenvector(double[,] m)
    {
        var a = (double[,])m.Clone();
        var v = new double[4, 4];
        for (int i = 0; i < 4; i++) v[i, i] = 1;
        for (int sweep = 0; sweep < 50; sweep++)
        {
            double off = 0;
            for (int p = 0; p < 4; p++) for (int q = p + 1; q < 4; q++) off += a[p, q] * a[p, q];
            if (off < 1e-18) break;
            for (int p = 0; p < 4; p++)
                for (int q = p + 1; q < 4; q++)
                {
                    if (Math.Abs(a[p, q]) < 1e-30) continue;
                    double theta = (a[q, q] - a[p, p]) / (2 * a[p, q]);
                    double t = Math.Sign(theta) / (Math.Abs(theta) + Math.Sqrt(theta * theta + 1));
                    if (theta == 0) t = 1;
                    double c = 1 / Math.Sqrt(t * t + 1), s = t * c;
                    for (int k = 0; k < 4; k++)
                    {
                        double akp = a[k, p], akq = a[k, q];
                        a[k, p] = c * akp - s * akq; a[k, q] = s * akp + c * akq;
                    }
                    for (int k = 0; k < 4; k++)
                    {
                        double apk = a[p, k], aqk = a[q, k];
                        a[p, k] = c * apk - s * aqk; a[q, k] = s * apk + c * aqk;
                    }
                    for (int k = 0; k < 4; k++)
                    {
                        double vkp = v[k, p], vkq = v[k, q];
                        v[k, p] = c * vkp - s * vkq; v[k, q] = s * vkp + c * vkq;
                    }
                }
        }
        int best = 0;
        for (int i = 1; i < 4; i++) if (a[i, i] > a[best, best]) best = i;
        double[] e = [v[0, best], v[1, best], v[2, best], v[3, best]];
        double len = Math.Sqrt(e.Sum(x => x * x));
        return [.. e.Select(x => x / len)];
    }
}
