using Spyro.Editor.Core.Editing;
using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Generation;

/// <summary>The side paths and climbs planned as landmarks in a generated level. Placement still checks the actual collision floor.</summary>
public static class RewardLandmarks
{
    // The native scene moves Spyro away from the statue. A
    // reachable centre by itself says nothing about a ledge, pond or terrace at that mark.
    // Rank general clearance first. Native rescues also check the exact mark and opening view.
    public static int StageRoom(Vector3f at, Func<float, float, bool> floor)
    {
        int clear = 0;
        foreach (var (dx, dy) in StageRays)
        {
            if (floor(at.X + dx * 90, at.Y + dy * 90) &&
                floor(at.X + dx * 166, at.Y + dy * 166) &&
                floor(at.X + dx * 208, at.Y + dy * 208)) clear++;
        }
        return clear;
    }

    private static readonly (float X, float Y)[] StageRays =
        [.. Enumerable.Range(0, 16).Select(i => ((float)Math.Cos(i * Math.PI / 8), (float)Math.Sin(i * Math.PI / 8)))];

    public static List<DesignSpot>? FromScene(SceneDocument scene)
    {
        var sites = scene.Design?.Where(s => s.Kind is "end" or "nook" or "top").ToList();
        return sites is { Count: > 0 } ? sites : null;
    }

    /// <summary>How closely a reachable floor point matches a planned reward site on the same layer.</summary>
    public static float Proximity(IReadOnlyList<DesignSpot>? sites, Vector3f at)
    {
        if (sites is null) return 0;
        const float radius = 144;
        float best = 0;
        foreach (var site in sites)
        {
            if (MathF.Abs(at.Z - site.At.Z) > 40) continue;
            float dx = at.X - site.At.X, dy = at.Y - site.At.Y;
            float near = 1 - (dx * dx + dy * dy) / (radius * radius);
            best = MathF.Max(best, near);
        }
        return best;
    }
}
