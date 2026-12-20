using Spyro.Editor.Core.Generation;
using Spyro.Editor.Core.Primitives;
using Spyro.Editor.Core.Universal;

namespace Spyro.Editor.Core.Editing;

/// <summary>A Spyro 1 egg thief's path relative to the thief, in editor units. Its
/// starting index and number of points stay with the original object.</summary>
public sealed record ThiefCourse(IReadOnlyList<Vector3f> Points, int First)
{
    public static ThiefCourse? Read(UniversalRowTemplate source) =>
        UniversalPropertyCoordinates.DefaultPath(source, 0, 0, 0) is { Count: > 0 } nodes
            ? new([.. nodes.Select(n => new Vector3f(n[0] / 16f, n[1] / 16f, n[2] / 16f))],
                UniversalPropertyCoordinates.CurrentNode(source))
            : null;

    internal static (Vector3f At, List<Vector3f> Route)? Fit(ThiefCourse? original, int count,
        IReadOnlyList<Vector3f> sites, double turn,
        LevelFill.FloorGrid grid, Func<Vector3f, Vector3f, bool> walk, Func<Vector3f, bool> clear)
    {
        if (count <= 0) return null;
        int first = original != null && original.First >= 0 && original.First < count ? original.First : 0;
        bool Lane(Vector3f a, Vector3f b)
        {
            float x = b.X - a.X, y = b.Y - a.Y, length = MathF.Sqrt(x * x + y * y);
            if (length < 1 || MathF.Abs(b.Z - a.Z) > MathF.Max(14, length * 0.32f) || !walk(a, b)) return false;
            float dx = -y * 32 / length, dy = x * 32 / length;
            foreach (int sign in new[] { 1, -1 })
            {
                var left = new Vector3f(a.X + sign * dx, a.Y + sign * dy, a.Z);
                var right = new Vector3f(b.X + sign * dx, b.Y + sign * dy, b.Z);
                if (!walk(left, right)) return false;
            }
            for (int d = 0; d < length; d += 64)
                if (!clear(new(a.X + d * x / length, a.Y + d * y / length, a.Z + d * (b.Z - a.Z) / length))) return false;
            return true;
        }

        List<Vector3f>? Project(Vector3f origin, IReadOnlyList<Vector3f> offsets, float scale, double angle)
        {
            float cos = (float)SpyroPlanner.Cos(angle) * scale, sin = (float)SpyroPlanner.Sin(angle) * scale;
            List<Vector3f> route = new(count);
            foreach (var p in offsets)
            {
                float x = MathF.Round((origin.X + p.X * cos - p.Y * sin) * 16) / 16;
                float y = MathF.Round((origin.Y + p.X * sin + p.Y * cos) * 16) / 16;
                if (grid.FloorNear(x, y, origin.Z + 20) is not { } z || MathF.Abs(origin.Z - z) > 48) return null;
                var to = new Vector3f(x, y, z);
                if (!clear(to)) return null;
                route.Add(to);
            }
            if (!Lane(origin, route[first])) return null;
            for (int i = 0; i < count && count > 1; i++)
                if (!Lane(route[i], route[(i + 1) % count])) return null;
            return route;
        }

        // Keep the original route whenever it fits at close to its real size.
        // Compare a smaller fit against the passage before trading one for the other.
        (Vector3f At, List<Vector3f> Route)? native = null;
        float target = 0;
        if (original != null && original.Points.Count == count)
        {
            // A single short dash is intentional in three of the game's twelve hunts.
            foreach (float scale in new[] { 1f, 0.8f, 0.65f, 0.5f, 0.4f, 0.32f })
            {
                foreach (var site in sites.Take(scale >= 0.65f ? 32 : 10))
                {
                    for (int k = 0; k < 12; k++)
                        if (Project(site, original.Points, scale, turn + k * Math.PI / 6) is { } fitted)
                        {
                            native = (site, fitted);
                            break;
                        }
                    if (native != null) break;
                }
                if (native != null) break;
            }
            if (count < 8 && native != null) return native;
            target = Length(original.Points);
            if (native is { } actual && Length(actual.Route) >= 0.79f * target) return actual;
        }

        // A long path often spans multiple rooms on its own map. In a smaller
        // clearing, keep a fast straight and two bends with room to cut inside.
        (Vector3f At, List<Vector3f> Route)? Oval()
        {
            foreach (var (length, width) in new (int, int)[] { (590,220), (445,190), (350,156), (275,140), (205,126), (165,106), (105,82), (78,70) })
            {
                if (count == 1 && length > 205) continue;
                var pattern = Enumerable.Range(0, count).Select(i =>
                {
                    double a = 2 * Math.PI * i / count;
                    return new Vector3f((float)SpyroPlanner.Cos(a) * length,
                        (float)(SpyroPlanner.Sin(a) + 0.16 * SpyroPlanner.Sin(a * 2)) * width, 0);
                }).ToArray();
                foreach (var site in sites.Take(12))
                    for (int k = 0; k < 8; k++)
                        if (Project(site, pattern, 1, turn + k * Math.PI / 8) is { } fitted) return (site, fitted);
            }
            return null;
        }
        var fallback = native ?? Oval();
        if (original == null || count < 8 || target < 2000) return fallback;
        float least = fallback is { } before ? Length(before.Route) * (native != null ? 1.10f : 1.03f) : 0;
        return Between(original, sites, grid, Lane, clear, target, least) ?? fallback;
    }

    private static float Distance(Vector3f a, Vector3f b) =>
        MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    private static float Length(IReadOnlyList<Vector3f> points) =>
        points.Select((p, k) => Distance(p, points[(k + 1) % points.Count])).Sum();

    // Pick a pair of open turning areas. Fit an outbound and a return line
    // through their shared passage, leaving the inside open for an interception.
    private static (Vector3f At, List<Vector3f> Route)? Between(ThiefCourse source, IReadOnlyList<Vector3f> sites,
        LevelFill.FloorGrid grid, Func<Vector3f, Vector3f, bool> lane, Func<Vector3f, bool> clear, float target, float least)
    {
        int count = source.Points.Count;
        // The thief's script advances one node at a time. Keep enough nodes
        // for both bends and cap the straight sections by the native spacing.
        int bend = count >= 12 ? 3 : 2, across = (count - 2 * bend) / 2;
        float limit = Math.Min(across * 670, (target - 700) * 0.5f);
        var pairs = from i in Enumerable.Range(0, sites.Count)
                    from j in Enumerable.Range(i + 1, sites.Count - i - 1)
                    let a = sites[i] let b = sites[j] let d = Distance(a, b)
                    where d >= 440 && d <= limit && MathF.Abs(a.Z - b.Z) < 0.28f * d
                    orderby Math.Abs(2 * d + 1100 - target)
                    select (a, b, d);
        foreach (var (a, b, d) in pairs.Take(1200))
        {
            float ux = (b.X - a.X) / d, uy = (b.Y - a.Y) / d;
            Vector3f? Sample(float along, float across)
            {
                float x = MathF.Round((a.X + along * ux - across * uy) * 16) / 16;
                float y = MathF.Round((a.Y + along * uy + across * ux) * 16) / 16;
                float z = a.Z + Math.Clamp(along / d, 0, 1) * (b.Z - a.Z);
                if (grid.FloorNear(x, y, z + 20) is not { } h || MathF.Abs(h - z) > 72) return null;
                var p = new Vector3f(x, y, h);
                return clear(p) ? p : null;
            }
            if (Sample(d / 2, 0) == null) continue;
            foreach (int radius in new[] { 208, 160, 120, 100 })
            {
                if (2 * d + 6 * radius > target * 1.08f || 2 * d + 6 * radius < least) continue;
                if (Sample(-radius, 0) == null || Sample(d + radius, 0) == null) continue;
                float narrow = Math.Min(radius * 0.78f, 108);
                if (Sample(d / 2, narrow) == null || Sample(d / 2, -narrow) == null) continue;
                List<Vector3f> points = new(count);
                bool Add(float along, float side)
                {
                    if (Sample(along, side) is not { } next) return false;
                    points.Add(next);
                    return true;
                }
                bool Side(bool back, int steps)
                {
                    float sign = back ? -1 : 1;
                    for (int i = 0; i < steps; ++i)
                    {
                        float t = i / (float)steps, width = radius - (radius - narrow) * 4 * t * (1 - t);
                        if (!Add(d * (back ? 1 - t : t), sign * width)) return false;
                    }
                    for (int i = 0; i < bend; i++)
                    {
                        double angle = Math.PI * i / bend;
                        if (!Add((back ? 0 : d) + sign * radius * (float)SpyroPlanner.Sin(angle),
                            sign * radius * (float)SpyroPlanner.Cos(angle))) return false;
                    }
                    return true;
                }
                if (!Side(false, across) || !Side(true, count - 2 * bend - across)) continue;
                if (Length(points) < least || !points.Select((p, k) => lane(p, points[(k + 1) % count])).All(ok => ok)) continue;
                // Put the thief just before its current waypoint, preserving the
                // native current-node index and avoiding a dash across the circle.
                int first = (uint)source.First < count ? source.First : 0;
                var start = points[0];
                var prev = points[^1];
                float portion = Math.Min(0.45f, 48 / Distance(prev, start));
                float x = MathF.Round((start.X + (prev.X - start.X) * portion) * 16) / 16;
                float y = MathF.Round((start.Y + (prev.Y - start.Y) * portion) * 16) / 16;
                if (grid.FloorNear(x, y, start.Z + 20) is not { } z) continue;
                var at = new Vector3f(x, y, z);
                if (!clear(at) || !lane(at, start)) continue;
                return (at, [.. points.Skip(count - first), .. points.Take(count - first)]);
            }
        }
        return null;
    }
}
