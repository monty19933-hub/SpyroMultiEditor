using Spyro.Editor.Core.Primitives;

namespace Spyro.Editor.Core.Generation;

/// <summary>Rules shared by the two editors that fit measured groups onto the terrain.</summary>
internal static class EncounterLayout
{
    // U runs across an arrangement, V along it. Align the vector from the guards
    // to the treasure with Spyro's approach, including for a mirrored formation.
    internal static double Turn(IEnumerable<(char Kind, int U, int V)> members, bool mirror,
        Vector3f from, Vector3f at, bool path, double fallback)
    {
        double ex = 0, ey = 0, tx = 0, ty = 0;
        int foes = 0, treasure = 0, total = 0, gems = 0;
        int u0 = int.MaxValue, u1 = int.MinValue, v0 = int.MaxValue, v1 = int.MinValue;
        foreach (var (kind, u, v) in members)
        {
            total++;
            if (kind == 'E') { ex += v; ey += u; foes++; }
            if (kind is 'g' or 'V' or 'C' or 'B') { tx += v; ty += u; treasure++; }
            if (kind != 'g') continue;
            gems++;
            u0 = Math.Min(u0, u); u1 = Math.Max(u1, u);
            v0 = Math.Min(v0, v); v1 = Math.Max(v1, v);
        }
        if (from.X == at.X && from.Y == at.Y) return fallback;
        double axis = Math.Atan2(at.Y - from.Y, at.X - from.X);
        if (path && total == gems && gems > 1)
            return axis - (u1 - u0 > v1 - v0 ? Math.PI / 2 : 0);
        if (foes == 0 || treasure == 0) return fallback;
        double dx = tx / treasure - ex / foes, dy = ty / treasure - ey / foes;
        if (dx * dx + dy * dy < 64 * 64) return fallback;
        return axis - Math.Atan2(mirror ? -dy : dy, dx);
    }

    // A formation can curve around a corner, but every member must be linked to
    // the rest by short unobstructed steps. A solid wall must split the group.
    internal static bool Together<T>(List<(T, Vector3f)> sites, Func<Vector3f, Vector3f, bool> clear)
    {
        if (sites.Count < 2) return true;
        var reached = new bool[sites.Count];
        reached[0] = true;
        Queue<int> next = new();
        next.Enqueue(0);
        int count = 1;
        while (next.TryDequeue(out int i))
        {
            var at = sites[i].Item2;
            for (int j = 1; j < sites.Count; j++)
            {
                if (reached[j]) continue;
                var p = sites[j].Item2;
                float dx = p.X - at.X, dy = p.Y - at.Y;
                if (dx * dx + dy * dy > 420 * 420 || !clear(at, p)) continue;
                if (++count == sites.Count) return true;
                reached[j] = true;
                next.Enqueue(j);
            }
        }
        return false;
    }
}
