using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Generation;

/// <summary>Space used by a running actor, including the approach and any
/// return to an earlier waypoint. Other floors above or below it stay usable.</summary>
internal sealed class ChaseLanes
{
    private readonly List<(Vector3f From, Vector3f To)> _legs = [];

    internal void Add(Vector3f start, IReadOnlyList<Vector3f> points, int close = -1)
    {
        var from = start;
        foreach (var to in points)
        {
            _legs.Add((from, to));
            from = to;
        }
        if (close >= 0 && close < points.Count - 1) _legs.Add((from, points[close]));
    }

    internal bool Clear(Vector3f p, float radius)
    {
        foreach (var (a, b) in _legs)
        {
            if (p.X + radius <= Math.Min(a.X, b.X) || p.X - radius >= Math.Max(a.X, b.X) ||
                p.Y + radius <= Math.Min(a.Y, b.Y) || p.Y - radius >= Math.Max(a.Y, b.Y)) continue;
            float dx = b.X - a.X, dy = b.Y - a.Y, len2 = dx * dx + dy * dy;
            float x = p.X - a.X, y = p.Y - a.Y;
            float t = len2 == 0 ? 0 : Math.Clamp((x * dx + y * dy) / len2, 0, 1);
            if (MathF.Abs(p.Z - (a.Z + t * (b.Z - a.Z))) > 112) continue;
            x -= t * dx;
            y -= t * dy;
            if (x * x + y * y < radius * radius) return false;
        }
        return true;
    }
}
