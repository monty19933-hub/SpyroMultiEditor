using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Spyro2;

/// <summary>Fits the connected runs of a thief as one encounter. A waypoint being reachable
/// does not mean its approach is clear. Sample both edges of each segment as well.</summary>
internal sealed class ChaseGround(Spyro2ScatterSurvey survey, float fromStart, float halfWidth)
{
    internal sealed record Fit(Vector3f At, Vector3f Cargo, int Rotation, Vector3f[] Main, Vector3f[] Other);
    private readonly Spyro2ScatterFloor floor = survey.Floor;
    private readonly List<(Vector3f At, float Radius)> avoid = [];
    internal void Reserve(Vector3f p, float radius) => avoid.Add((p, radius));

    private static float D2(Vector3f a, Vector3f b) => (a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y);

    private bool Clear(Vector3f p)
    {
        if (D2(p, survey.Start) < fromStart * fromStart) return false;
        foreach (var (at, radius) in avoid)
            if (MathF.Abs(at.Z - p.Z) <= 96 && D2(at, p) < radius * radius) return false;
        return true;
    }

    private Vector3f? Snap(Vector3f p)
    {
        if (floor.Under(p, 48, 48) is not { } c || !survey.Reached(c) || !floor.IsPlain(c) || !floor.IsLevel(c)) return null;
        var at = p with { Z = floor.Point(c).Z };
        return !Clear(at) || floor.WallIn(c.X, c.Y, at.Z + 4, at.Z + 72) ? null : at;
    }

    internal bool Lane(Vector3f a, Vector3f b)
    {
        float d = MathF.Sqrt(D2(a, b));
        if (MathF.Abs(a.Z - b.Z) > MathF.Max(10, d * 0.4f)) return false;
        float nx = d < 0.25f ? halfWidth : (a.Y - b.Y) / d * halfWidth;
        float ny = d < 0.25f ? 0 : (b.X - a.X) / d * halfWidth;
        int n = Math.Max(1, (int)MathF.Ceiling(d / (Spyro2ScatterFloor.Cell / 2)));
        for (int k = 0; k <= n; k++)
        {
            float t = k / (float)n;
            var p = new Vector3f(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.Z + (b.Z - a.Z) * t);
            if (Snap(p) is not { } middle || MathF.Abs(middle.Z - p.Z) > 16
                || Snap(p with { X = p.X + nx, Y = p.Y + ny }) is not { } left || MathF.Abs(left.Z - middle.Z) > 20
                || Snap(p with { X = p.X - nx, Y = p.Y - ny }) is not { } right || MathF.Abs(right.Z - middle.Z) > 20) return false;
        }
        return true;
    }

    /// <summary>Keep branch order and the relative positions of junctions. Try long clearings
    /// in both orientations before making a shorter course. Depth is a preference, never a spawn override.</summary>
    internal Fit? Place(Vector3f start, Vector3f cargo, IReadOnlyList<Vector3f> main, int loop,
        IReadOnlyList<Vector3f> other, int branch, double depth, int firstTurn, bool compact,
        Func<IReadOnlyList<Vector3f>, IReadOnlyList<Vector3f>, bool>? extraClearance = null)
    {
        if (main.Count < 2 || other.Count == 0 || (uint)loop >= main.Count || (uint)branch >= other.Count) return null;
        var all = main.Concat(other).Append(start).Append(cargo).ToArray();
        float mx = (all.Min(p => p.X) + all.Max(p => p.X)) / 2, my = (all.Min(p => p.Y) + all.Max(p => p.Y)) / 2;
        var sites = survey.Order.Where(c => c.X % 2 == 0 && c.Y % 2 == 0 && Clear(floor.Point(c)) && survey.Openness(c) >= 4)
            .Select(c => (C: c, Room: floor.Openness(c, 16), Off: Math.Abs(survey.Depth(c) - depth)))
            .OrderByDescending(t => t.Room - 5 * t.Off)
            .DistinctBy(t => (t.C.X >> 2, t.C.Y >> 2, t.C.Layer)).Take(140).Select(t => floor.Point(t.C)).ToArray();
        if (sites.Length == 0) return null;

        // Reject impossible fits at the extremities before walking every leg.
        var ends = new[] { all.MinBy(p => p.X), all.MaxBy(p => p.X), all.MinBy(p => p.Y), all.MaxBy(p => p.Y) };
        (float X, float Y)[] scales = compact
            ? [(0.54f,0.34f),(0.34f,0.54f),(0.39f,0.39f),(0.41f,0.28f),(0.28f,0.41f),(0.31f,0.31f)]
            : [(1,1),(.83f,.83f),(.68f,.68f),(.67f,.48f),(.48f,.67f),(.51f,.51f),(.46f,.38f),(.38f,.46f),(.36f,.36f)];
        // Long double circuits need a smaller footprint. Keep their junction
        // and reward landing clear even at the most compact scale.
        if (compact && other.Count > 150)
            scales = [.. scales, (0.30f,0.24f),(0.24f,0.30f),(0.26f,0.26f),(0.23f,0.23f),(0.25f,0.18f),(0.18f,0.25f),(0.20f,0.20f),(0.18f,0.18f)];
        foreach (var (sx, sy) in scales)
        foreach (var center in sites)
        for (int k = 0; k < 8; k++)
        {
            int turn = (firstTurn + k) & 7;
            float radians = turn * MathF.PI / 4, cos = MathF.Cos(radians), sin = MathF.Sin(radians);
            Vector3f? Project(Vector3f p)
            {
                float x = (p.X - mx) * sx, y = (p.Y - my) * sy;
                // Quantize before checking the floor. Both games store sixteenths.
                return Snap(new(MathF.Round((center.X + x * cos - y * sin) * 16) / 16,
                    MathF.Round((center.Y + y * cos + x * sin) * 16) / 16, center.Z));
            }
            if (Project(start) is not { } at || Project(cargo) is not { } egg || !Clear(at) ||
                Project(ends[0]) == null || Project(ends[1]) == null || Project(ends[2]) == null || Project(ends[3]) == null) continue;
            Vector3f[]? Run(IReadOnlyList<Vector3f> points, int closing)
            {
                var fitted = new Vector3f[points.Count];
                for (int i = 0; i < points.Count; i++)
                {
                    if (Project(points[i]) is not { } next || !Lane(i == 0 ? at : fitted[i - 1], next)) return null;
                    fitted[i] = next;
                }
                return closing == points.Count - 1 || Lane(fitted[^1], fitted[closing]) ? fitted : null;
            }
            if (Run(main, loop) is { } a && Run(other, branch) is { } b && (extraClearance?.Invoke(a, b) ?? true))
                return new(at, egg, turn * 32, a, b);
        }
        return null;
    }
}
